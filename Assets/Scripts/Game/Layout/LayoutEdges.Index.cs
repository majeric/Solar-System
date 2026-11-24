using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// A cell's height index (docs/cell-loading-plan.md, "Cells: a height index, not layers"): one list of what the cell
	/// holds, tallest first, made on the worker that reads its plan, before anything is built. Paths, lanes, strips, join
	/// tiles and the ways' crossings are not in it: they stay with the ground (Majeric, 2026-11-20)
	public partial class LayoutEdges
	{
		/// What an entry of the index stands for: one or more of the plan's features (a building, a tree; a field's crop
		/// patches, a kind of wild plant, a solar flower's parts), or one run of wall, hedge or fence
		public enum EntryKind
		{
			Features,
			Run,
		}

		/// One thing a cell holds, or a group built as one. Its range is the one number that decides both drawing and
		/// building (LayoutTiles.RangeOf of its height; LayoutTiles.PaintedReach at most for crops and wild plants), and
		/// the list is in the order of it, then of height: so whatever passes the window's rule is always the top of the list
		public struct Entry
		{
			public EntryKind kind;
			public string what;

			/// How far it stands above its ground (m; HeightTable.Unknown where nothing has measured it), and how far it is drawn (m)
			public float height, range;

			/// Features: where its features' numbers start among Prepared.entryFeatures, and how many, in the plan's order.
			/// Run: its piece's number among Prepared.pieces, and one
			public int first, count;

			/// Whether it holds a city's sky tower (the skyline's stand-in waits for it), and whether its tiles are a group
			/// of their own (a solar flower: what follows the sun finds its tiles by their group)
			public bool tower, ownGroup;

			/// The height it reads as (m): what the loader's least height for a cell is set against (CellLoader.LeastHeight
			/// is the least range over LayoutTiles.RangePerMetre), so that crops, drawn less far than they stand, wait their turn
			public float Reads => range / LayoutTiles.RangePerMetre;
		}

		/// How far a border's run stands (m), by its kind, as its materials are drawn (WallMaterials and the others)
		private static float RunHeight(EdgeKind kind) => kind == EdgeKind.Fence ? FenceHeight : kind == EdgeKind.Wall ? WallHeight : HedgeHeight;

		/// Whether a feature is a building composed of a kit's parts (a village's, a town's or a city's), and whether of the village's kit
		internal static bool IsComposed(CellFeature feature, out bool village)
		{
			village = feature.kind == CellFeatureKind.VillageBuilding;
			return village || feature.kind == CellFeatureKind.TownBuilding && Heliopause.GeometryNodes.TownForms.All[feature.species].Composed;
		}

		/// A composed building's parts into a list, and its height (m). Pure arithmetic on its feature, so the index asks
		/// it on the worker for the height alone, and the build again for the parts
		internal static float Compose(CellFeature feature, bool village, List<Heliopause.GeometryNodes.TownPiece> into)
		{
			return village
				// (a town's or a city's building beyond the house, from the same kit: TownPlanner.Grown, CityComposer)
				? feature.size.y >= 2
					? Heliopause.GeometryNodes.CityComposer.Compose(Heliopause.GeometryNodes.Provinces.Names[feature.species], (Heliopause.GeometryNodes.CityComposer.Form)((int)feature.size.y - 2), feature.size.x, feature.size.z, feature.seed, feature.warmth, feature.wetness, into, feature.scale)
					: Heliopause.GeometryNodes.VillageComposer.Compose(Heliopause.GeometryNodes.Provinces.Names[feature.species], feature.size.x, feature.size.z, feature.seed, feature.warmth, feature.wetness, into)
				: Heliopause.GeometryNodes.TownComposer.Compose(Heliopause.GeometryNodes.TownForms.All[feature.species].Name, feature.size.x, feature.size.z, (int)feature.size.y, feature.seed, into);
		}

		/// A feature's label in the hierarchy, by its number in the plan: its variant and its seeds hang on it (FeatureKey),
		/// so it never changes with the order things are built in
		internal static string FeatureLabel(CellFeature feature, int f) => $"{FeatureName(feature)} {f + 1}";

		/// Whether a feature is one of very many alike, each only a matrix: a field's crop or a wild plant (a greenhouse,
		/// though a crop's species, is a building of its own)
		private static bool IsPlanting(CellFeature feature) =>
			feature.kind == CellFeatureKind.WildPlant || feature.kind == CellFeatureKind.CropPatch && feature.species < (byte)FieldCrop.Greenhouse;

		/// How tall a kind of feature stands as placed (m): the one number its kit is drawn by (LayoutTiles.AddKit) and its
		/// entry built by. Its bake's height at the kind's own scale: a tree's species' height (its graph is a metre tall,
		/// as Feature scales it); a crop's or wild plant's largest planting, as its patches differ in size and one kit draws
		/// them all; anything else's own scale. HeightTable.Unknown where no bake measures it
		private static float KindHeight(CellFeature feature, string graphName, string key, int variant)
		{
			float scale = feature.kind == CellFeatureKind.Tree ? LaneSides.Heights[feature.species] * (0.9f + 0.1f * variant)
				: feature.kind == CellFeatureKind.WildPlant ? WildPlanting.TallestScale(feature.species)
				: feature.kind == CellFeatureKind.CropPatch ? FarmPlanner.TallestScale((FieldCrop)feature.species)
				: feature.scale;
			return HeightTable.Top(graphName, key) * scale;
		}

		/// Whether a feature's kit is drawn as part of something larger, and the furthest its kind is drawn whatever its
		/// size (0: its own range): what BuildFeature tells the tiles, kept here so the index reads the same
		private static bool KitPart(CellFeature feature) =>
			feature.kind is CellFeatureKind.SolarStem or CellFeatureKind.SolarHead or CellFeatureKind.SolarPetal or CellFeatureKind.SolarTruss;

		private static float KitMost(CellFeature feature) => feature.kind is CellFeatureKind.CropPatch or CellFeatureKind.WildPlant ? LayoutTiles.PaintedReach : 0;

		/// The index of a cell laid out by Prepare: every run of wall, hedge and fence an entry at its kind's height, every
		/// feature an entry at its own, but that a crop's patches are one entry (the plan doesn't say which field a patch is
		/// in, so a cell's patches of one crop are), a kind of wild plant's are one, and a solar flower's stem, hub, petals
		/// and truss are one. Heights from what is known before building: a tree's species, a composed building's composer,
		/// the bakes' measured bounds for the rest (HeightTable). Sorted furthest drawn first, then tallest, then as the
		/// cell was built before (runs, then features in the plan's order), so the same cell always gives the same list
		private static void Index(Prepared prepared)
		{
			CellPlan plan = prepared.plan;
			List<Entry> entries = new List<Entry>();
			List<List<int>> members = new List<List<int>>();
			for (int p = 0; p < prepared.pieces.Count; p++)
			{
				(string what, EdgeKind kind, int _, int _, float _) = prepared.pieces[p];
				if (kind == EdgeKind.Lane)
				{
					continue;
				}

				float height = RunHeight(kind);
				entries.Add(new Entry { kind = EntryKind.Run, what = what, height = height, range = LayoutTiles.RangeOf(height), first = p, count = 1 });
				members.Add(null);
			}

			Dictionary<(CellFeatureKind kind, int species), int> plantings = new Dictionary<(CellFeatureKind, int), int>();
			Dictionary<Vector2, int> flowersAt = new Dictionary<Vector2, int>();
			Dictionary<(CellFeatureKind kind, int species, int seed), float> plantTops = new Dictionary<(CellFeatureKind, int, int), float>();
			List<Heliopause.GeometryNodes.TownPiece> scratch = new List<Heliopause.GeometryNodes.TownPiece>();
			for (int f = 0; f < plan.features.Count; f++)
			{
				CellFeature feature = plan.features[f];
				bool planting = IsPlanting(feature), flower = feature.kind == CellFeatureKind.SolarStem || Moves(feature.kind);
				bool composed = IsComposed(feature, out bool village);
				float height;
				if (composed)
				{
					scratch.Clear();
					height = Compose(feature, village, scratch);
				}
				else if (Moves(feature.kind))
				{
					// (a flower's head stands on its stem, whose height is the flower's)
					height = 0;
				}
				else if (planting)
				{
					// (thousands to a cell, a few kinds: each kind's height asked once)
					if (!plantTops.TryGetValue((feature.kind, feature.species, feature.seed), out height))
					{
						string plantKey = FeatureKey(feature, "", out string plantGraph, out int plantVariant);
						plantTops[(feature.kind, feature.species, feature.seed)] = height = KindHeight(feature, plantGraph, plantKey, plantVariant);
					}
				}
				else
				{
					string key = FeatureKey(feature, FeatureLabel(feature, f), out string graphName, out int variant);
					height = KindHeight(feature, graphName, key, variant);
				}

				int entry = -1;
				if (planting && plantings.TryGetValue((feature.kind, feature.species), out int sown))
				{
					entry = sown;
				}
				else if (flower && flowersAt.TryGetValue(feature.at, out int stands))
				{
					entry = stands;
				}

				if (entry < 0)
				{
					entry = entries.Count;
					string what = planting ? feature.kind == CellFeatureKind.CropPatch ? $"{(FieldCrop)feature.species} Patches" : $"{WildPlanting.NameOf(feature.species)} Planting"
						: flower ? $"Solar Flower {f + 1}" : FeatureLabel(feature, f);
					entries.Add(new Entry { kind = EntryKind.Features, what = what });
					members.Add(new List<int>());
					if (planting)
					{
						plantings[(feature.kind, feature.species)] = entry;
					}
					else if (flower)
					{
						flowersAt[feature.at] = entry;
					}
				}

				Entry grown = entries[entry];
				grown.height = Mathf.Max(grown.height, height);
				grown.tower |= composed && IsSkyTower(feature, village);
				grown.ownGroup |= flower;
				// (the tiles' own rule for how far a kind is drawn, with what BuildFeature tells them of the kind: a crop or a
				// wild plant to PaintedReach at most unless it stands large, as an orchard's trees do; a flower and a composed
				// building as large things whatever a part of them measures)
				grown.range = Mathf.Max(grown.range, LayoutTiles.ReachOf(height, flower || composed || KitPart(feature), KitMost(feature)));
				entries[entry] = grown;
				members[entry].Add(f);
			}

			// Furthest drawn first, then tallest; equal ones in the order made (a sort alone would not keep it)
			int[] order = new int[entries.Count];
			for (int i = 0; i < order.Length; i++)
			{
				order[i] = i;
			}

			System.Array.Sort(order, (a, b) =>
			{
				int byRange = entries[b].range.CompareTo(entries[a].range);
				int byHeight = byRange != 0 ? byRange : entries[b].height.CompareTo(entries[a].height);
				return byHeight != 0 ? byHeight : a.CompareTo(b);
			});
			prepared.entries = new List<Entry>(entries.Count);
			List<int> entryFeatures = new List<int>(plan.features.Count);
			foreach (int i in order)
			{
				Entry entry = entries[i];
				if (entry.kind == EntryKind.Features)
				{
					entry.first = entryFeatures.Count;
					entry.count = members[i].Count;
					entryFeatures.AddRange(members[i]);
				}

				prepared.entries.Add(entry);
			}

			prepared.entryFeatures = entryFeatures.ToArray();
		}
	}
}
