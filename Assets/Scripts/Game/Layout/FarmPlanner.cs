using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// What a parcel grows: the Landscape scene's crops, in its order (LandscapeMap.Crop), so its plants and its ground's colours
	/// (CropRows.hlsl) are the same. Ploughed soil and fallow grass grow nothing
	public enum FieldCrop : byte
	{
		Ploughed,
		Greens,
		Wheat,
		Lavender,
		Fallow,
		Pumpkins,
		Sunflowers,
		Kale,
		Tomatoes,

		/// Not a parcel's crop: a glasshouse standing among a field's rows, as in the Landscape scene, planted as its crops are
		Greenhouse,

		/// Fruit trees in rows on grass, as the Landscape scene's orchards: the parcel by a farmstead (FarmPlanner.Orchard)
		Orchard,

		/// A house yard's ground (HouseYards), not a crop: mown lawn, and swept gravel. Drawn with no rows (FarmPlan.TintAt)
		Lawn,
		Gravel,
	}

	/// One field of a cell, in the cell's frame: an outline, the way its rows run, and what it grows
	public class FieldParcel
	{
		public Vector2[] corners;
		public Vector2 along;
		public FieldCrop crop;
	}

	/// A farmstead's yard: clear ground, swept and empty, levelled into the slope (LayoutGround), and the way out to its lane. It's
	/// square to its buildings and hedged, a farmyard rather than a hole in the fields; radius is the room its platform takes
	public class FarmYard
	{
		public Vector2 centre;
		public float radius;

		/// Along its lane and in from it, and half its side (m)
		public Vector2 along, inward;
		public float half;

		/// Half the side of the square its hedge runs round (m), a little out from the yard
		public float Hedged => half + FarmPlanner.HedgeOut;

		/// How far out of the hedged square a point is (m), less than nothing inside it
		public float Outside(Vector2 p)
		{
			Vector2 d = p - centre;
			return Mathf.Max(Mathf.Abs(Vector2.Dot(d, along)), Mathf.Abs(Vector2.Dot(d, inward))) - Hedged;
		}

		/// The yard's level (m), where its way meets the lane, and that edge and how far along it
		public float level;
		public Vector2 gate;
		public int edge;
		public float share;

		/// Where its track starts, at the yard's front, facing the lane
		public Vector2 TrackStart => centre - inward * (half - 1);
	}

	/// What a farmed cell holds beyond its features, worked out as the game reads the cell. Not in the file
	public class FarmPlan
	{
		public readonly List<FieldParcel> parcels = new List<FieldParcel>();

		/// The hedges, walls or fences between parcels, each a straight run
		public readonly List<(Vector2 a, Vector2 b, EdgeKind kind)> borders = new List<(Vector2, Vector2, EdgeKind)>();

		public readonly List<FarmYard> yards = new List<FarmYard>();

		/// Each greenhouse in the fields: its middle, the way it runs, and half its length and width (m)
		public readonly List<(Vector2 centre, Vector2 along, float halfLength, float halfWidth)> greenhouses = new List<(Vector2, Vector2, float, float)>();

		/// How far each point of a grid over the cell is from ground where no plant may grow (m; ClearanceAt), and the grid's corner,
		/// size and spacing
		private float[] clearance;
		private Vector2 clearFrom;
		private int clearX, clearY;
		private const float ClearStep = 2, ClearMost = 30;

		/// Works out the clearance map from the claims (ClaimRules): ground a plant may not stand on has none, and every other point the
		/// distance to the nearest such ground (a two-pass chamfer over the grid), as far as ClearMost
		public void Clear(CellPlan plan, ClaimRules rules)
		{
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			clearFrom = low;
			clearX = Mathf.CeilToInt((high.x - low.x) / ClearStep) + 1;
			clearY = Mathf.CeilToInt((high.y - low.y) / ClearStep) + 1;
			clearance = new float[clearX * clearY];
			for (int j = 0; j < clearY; j++)
			{
				for (int i = 0; i < clearX; i++)
				{
					Vector2 p = low + new Vector2(i, j) * ClearStep;
					clearance[i + j * clearX] = WorldStreets.Inside(plan.corners, p) && !rules.Allows(plan, p, Occupant.Plant) ? 0 : ClearMost;
				}
			}
			float diagonal = ClearStep * Mathf.Sqrt(2);
			for (int j = 0; j < clearY; j++)
			{
				for (int i = 0; i < clearX; i++)
				{
					float d = clearance[i + j * clearX];
					d = i > 0 ? Mathf.Min(d, clearance[i - 1 + j * clearX] + ClearStep) : d;
					d = j > 0 ? Mathf.Min(d, clearance[i + (j - 1) * clearX] + ClearStep) : d;
					d = i > 0 && j > 0 ? Mathf.Min(d, clearance[i - 1 + (j - 1) * clearX] + diagonal) : d;
					d = i < clearX - 1 && j > 0 ? Mathf.Min(d, clearance[i + 1 + (j - 1) * clearX] + diagonal) : d;
					clearance[i + j * clearX] = d;
				}
			}
			for (int j = clearY - 1; j >= 0; j--)
			{
				for (int i = clearX - 1; i >= 0; i--)
				{
					float d = clearance[i + j * clearX];
					d = i < clearX - 1 ? Mathf.Min(d, clearance[i + 1 + j * clearX] + ClearStep) : d;
					d = j < clearY - 1 ? Mathf.Min(d, clearance[i + (j + 1) * clearX] + ClearStep) : d;
					d = i < clearX - 1 && j < clearY - 1 ? Mathf.Min(d, clearance[i + 1 + (j + 1) * clearX] + diagonal) : d;
					d = i > 0 && j < clearY - 1 ? Mathf.Min(d, clearance[i - 1 + (j + 1) * clearX] + diagonal) : d;
					clearance[i + j * clearX] = d;
				}
			}
		}

		/// How far a point is from ground no plant may grow on (m, from the clearance map, between its points); ClearMost without one
		public float ClearanceAt(Vector2 p)
		{
			if (clearance == null)
			{
				return ClearMost;
			}
			Vector2 g = (p - clearFrom) / ClearStep;
			int i = Mathf.Clamp(Mathf.FloorToInt(g.x), 0, clearX - 2), j = Mathf.Clamp(Mathf.FloorToInt(g.y), 0, clearY - 2);
			float u = Mathf.Clamp01(g.x - i), v = Mathf.Clamp01(g.y - j);
			float a = Mathf.Lerp(clearance[i + j * clearX], clearance[i + 1 + j * clearX], u);
			float b = Mathf.Lerp(clearance[i + (j + 1) * clearX], clearance[i + 1 + (j + 1) * clearX], u);
			return Mathf.Lerp(a, b, v);
		}

		/// How far a point is from the nearest track's edge (m); infinite with no track
		public float FromTrack(Vector2 p)
		{
			float nearest = float.PositiveInfinity;
			foreach (FarmYard yard in yards)
			{
				nearest = Mathf.Min(nearest, ClaimRules.Distance(p, yard.TrackStart, yard.gate, out float _) - FarmPlanner.TrackWidth / 2);
			}
			return nearest;
		}

		public bool InYard(Vector2 p)
		{
			foreach (FarmYard yard in yards)
			{
				if (yard.Outside(p) < 0)
				{
					return true;
				}
			}
			return false;
		}

		/// What the fine ground carries at a point (LayoutCellGround, CropRows.hlsl): the crop of the nearest parcel, how far in from
		/// the field's edge the point lies (m), whether it has rows, and its place across them. Ground vertices hold it, so it reads
		/// as far as the fine ground does with no draw of its own, and the distance keeps a field's edge straight between them
		public Vector4 TintAt(Vector2 p)
		{
			FieldParcel nearest = null;
			float inside = float.NegativeInfinity;
			foreach (FieldParcel parcel in parcels)
			{
				float from = WorldStreets.FromEdge(parcel.corners, p);
				from = WorldStreets.Inside(parcel.corners, p) ? from : -from;
				if (from > inside)
				{
					inside = from;
					nearest = parcel;
				}
			}
			if (nearest == null)
			{
				return Vector4.zero;
			}
			foreach (FarmYard yard in yards)
			{
				inside = Mathf.Min(inside, yard.Outside(p));
			}
			inside = Mathf.Min(inside, FromTrack(p) - TrackVerge);
			// (and a metre short of ground the claims keep plants off: a lake, a river's channel, a railway's earthworks)
			inside = Mathf.Min(inside, ClearanceAt(p) - ClearStep / 2);
			Vector2 across = new Vector2(-nearest.along.y, nearest.along.x);
			// (an orchard stands on grass: the ground draws it as fallow; a yard's lawn and gravel follow the crops in CropRows.hlsl's tables)
			int ground = nearest.crop switch
			{
				FieldCrop.Orchard => (int)FieldCrop.Fallow,
				FieldCrop.Lawn => 9,
				FieldCrop.Gravel => 10,
				_ => (int)nearest.crop,
			};
			return new Vector4(ground, Mathf.Clamp(inside, -EdgeReach, EdgeReach), 1, Vector2.Dot(p, across) / FarmPlanner.RowSpacing);
		}

		/// As far as the distance to a field's edge is kept (m): only near it does it matter
		private const float EdgeReach = 4;

		/// The grass kept either side of a track (m)
		public const float TrackVerge = 1;
	}

	/// Farmed cells (Majeric, 2026-11-02): a cell contains a farm or two and doesn't fill with one, fields grade out from the
	/// settlement, hedges and walls are wanted, and it stays clean with nothing lying about. Planned as the game reads the cell, as
	/// Energy gardens are, so nothing is cut again. Parcels are split in two over and over, the usual way with land
	/// (Vanegas et al. 2012), with no two cells alike and every parcel inside its cell, so stream order means nothing. The buildings are
	/// each province's own, the ring's its short list (FarmForms), the house style's farm building where a place has neither. Both worlds, through the plans alone
	public static class FarmPlanner
	{
		/// The share of cells holding a farmstead (Majeric, 2026-11-02: about 60%), and of those holding a second
		private const float FarmShare = 0.6f, SecondFarm = 0.125f;

		/// How far apart rows stand (m), as the Landscape scene's: the plants stand on the first half of each, its crop strip, and
		/// the ground draws the same rows
		public const float RowSpacing = 2.8f;

		/// How far apart an orchard's rows stand (m), as the Landscape scene's orchard trees do, and how far from the yard's middle it
		/// is planted: a house orchard, the rest of its parcel left to grass
		private const float OrchardRows = 6.5f, OrchardReach = 48;

		/// How far parcels keep from the cell's edges (m): the verge inside its hedge
		private const float Verge = 7;

		/// The most parcels near a place and out in the country, and the ground each needs at the least (m2)
		private const int NearParcels = 8, FarParcels = 4;
		private const float ParcelArea = 1500;

		/// A yard's track's width, and how wide a gate its border leaves (m)
		public const float TrackWidth = 3;

		/// A yard's side for the room its platform takes, and how far out from the yard its hedge runs (m)
		private const float YardSide = 0.75f;
		public const float HedgeOut = 1.5f;

		private const float GateGap = 6;

		/// The most crop plants a cell draws, and how far short of its parcel's edge a row ends (m), inside the hedge
		private const int MostPlants = 14000;
		private const float RowEnd = 1.5f;

		/// Ground that falls less than this (rise over run) has no contour to follow, so rows take the parcel's long side
		private const float LeastFall = 0.03f;

		/// The least room a yard's bank has past the yard, so that it stays inside the cell (m)
		private const float YardBank = 5;

		/// The spots tried along a lane, and how far in from it past the yard's own room (m)
		private static readonly float[] AlongLane = { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f };
		private static readonly float[] InFromLane = { 6, 14, 24 };

		/// How far a border's gate is across (m), and the shortest run worth laying
		private const float GateWidth = 5, ShortestBorder = 8;

		private const int Salt = 300;

		internal static float Hash(int cell, int salt, int index = 0) => WoodStands.Hash(cell, Salt + salt, index);

		/// Whether a cell is farmed: all the farmed land on both worlds (Majeric, 2026-11-04: "All farmed land (fields, orchards,
		/// terraces, pasture and rough pasture)"), each reading as its use. The terraces wait for their stepped strips; the gardens
		/// belong to their settlement
		private static bool Farmed(CellPlan plan) => plan.use is LandUse.Fields or LandUse.Orchards or LandUse.Pasture or LandUse.RoughPasture;

		/// The most parcels a use is split into and the least ground each takes (m2) as a share of the fields', and the share of its
		/// cells holding a farmstead: the land grading out from the settlements, worked fields, then pasture, then rough pasture in
		/// fewer, bigger enclosures with fewer farms
		private static (int most, float area, float share) Grain(LandUse use) => use switch
		{
			LandUse.Pasture => (3, 3, FarmShare),
			LandUse.RoughPasture => (2, 6, FarmShare * 0.4f),
			_ => (NearParcels, 1, FarmShare),
		};

		/// A crop's plant, its size (m, at least and at most) and how far apart it stands along a row: the Landscape scene's own
		/// (LandscapeGraphs.Farmland), its graphs reused. Ploughed and fallow ground has none
		private static readonly Dictionary<FieldCrop, (string graph, float low, float high, float apart)> Plants = new Dictionary<FieldCrop, (string, float, float, float)>
		{
			[FieldCrop.Greens] = ("Landscape/Graphs/Bush", 0.35f, 0.5f, 0.9f), [FieldCrop.Wheat] = ("Landscape/Graphs/Tuft", 0.8f, 1.1f, 0.45f),
			[FieldCrop.Lavender] = ("Landscape/Graphs/Bush", 0.5f, 0.7f, 0.9f), [FieldCrop.Pumpkins] = ("Wild/Pumpkin", 0.5f, 0.75f, 1.6f),
			[FieldCrop.Sunflowers] = ("Wild/Sunflower", 1.6f, 2.2f, 0.9f), [FieldCrop.Kale] = ("Wild/Kale", 0.4f, 0.6f, 1.1f),
			[FieldCrop.Tomatoes] = ("Wild/Tomato", 0.9f, 1.2f, 0.9f), [FieldCrop.Orchard] = ("Trees/Fruit Tree", 3.6f, 4.6f, 6),
		};

		/// A crop's plant, for the recipe planner (RecipeFarms): its size at the least and the most and how far apart it stands along a
		/// row; false for ground that grows none
		internal static bool PlantOf(FieldCrop crop, out float low, out float high, out float apart)
		{
			bool planted = Plants.TryGetValue(crop, out (string graph, float low, float high, float apart) plant);
			low = plant.low;
			high = plant.high;
			apart = plant.apart;
			return planted;
		}

		/// Whether a crop's plant is one of the Landscape scene's plant kits, which it draws wholly in its dappled plants material (its
		/// Dapple); the props' plants (Wild) pick their materials part by part
		public static bool Dappled(FieldCrop crop) => Plants.TryGetValue(crop, out (string graph, float, float, float) plant) && !plant.graph.StartsWith("Wild/");

		/// The largest a crop's plant is planted (its scale; 1 for what isn't a planted crop): the one size a kind is built
		/// and drawn by, as its patches differ (LayoutEdges' height index)
		public static float TallestScale(FieldCrop crop) => Plants.TryGetValue(crop, out (string, float low, float high, float) plant) ? plant.high : 1;

		/// The fruit an orchard grows, the Landscape scene's four: apples and plums where it's cool, oranges and lemons where it's warm
		public static Color FruitColour(int fruit) => fruit == 1 ? new Color(0.42f, 0.18f, 0.44f) : fruit == 2 ? new Color(0.95f, 0.55f, 0.10f) : fruit == 3 ? new Color(0.95f, 0.86f, 0.22f) : global::GeometryNodes.TreeNode.AppleRed;

		/// A crop's plant's graph, under Assets/GeometryNodes
		public static string CropGraph(FieldCrop crop) => crop == FieldCrop.Greenhouse ? "World/Crops/Field Greenhouse" :
			Plants.TryGetValue(crop, out (string graph, float, float, float) plant) ? plant.graph : "Landscape/Graphs/Bush";

		/// The colour a Landscape kit's plant takes (Bush and Tuft have a Colour input), as LandscapeGraphs.Farmland gives it
		public static Color PlantColour(FieldCrop crop) => crop == FieldCrop.Wheat ? new Color(0.86f, 0.72f, 0.32f) : crop == FieldCrop.Lavender ? new Color(0.56f, 0.44f, 0.74f) : new Color(0.32f, 0.56f, 0.30f);

		/// A building's graph, under Assets/GeometryNodes: its form's, or where none is chosen the house style's farm building (OutbuildingGraphs:
		/// a house given 10 m of Farm Block's height or more, a working building under; Farm Block itself retired)
		public static string BuildingGraph(int species) => species > 0 ? $"World/{FarmForms.All[species - 1].Province}/Farm/{FarmForms.All[species - 1].Name}" : "World/Crops/Farm Building";

		/// A farmed cell's plan, or null for any other. reader: for the neighbours; the caller locks it if it's shared
		public static FarmPlan Of(CellPack.Reader reader, ISurface surface, int cell)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				return RecipeFarms.Of(reader, surface, cell);
			}
			lock (reader)
			{
				CellPlan plan = reader.Read(cell);
				// (a village's cell has its houses' yards: their lawn, gravel and beds are drawn in the ground as a field's rows are)
				return Farmed(plan) ? Lay(plan, reader, false) : HouseYards.Ground(plan);
			}
		}

		/// Lays out a cell as the game reads it, however many readers read it: always the same for the same plan
		public static void Gather(CellPlan plan, CellPack.Reader reader)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				RecipeFarms.Gather(plan, reader);
				return;
			}
			if (Farmed(plan))
			{
				plan.farm = Lay(plan, reader, true);
			}
		}

		/// A farmed cell's yards as its spots, for what plants in the cell without its fields (WoodSeeding), so a wood spreading into
		/// rough pasture keeps out of the farmyard; nothing for any other cell
		public static void Yards(CellPlan plan)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				RecipeFarms.Yards(plan);
				return;
			}
			if (!Farmed(plan))
			{
				return;
			}
			FarmPlan farm = new FarmPlan();
			Farmsteads(plan, farm, RulesFor(plan.surface), HeightsFor(plan.surface), false);
			foreach (FarmYard yard in farm.yards)
			{
				plan.spots.Add(new CellSpot { kind = ClaimKind.LandingPad, centre = yard.centre, radius = yard.half, level = yard.level });
			}
		}

		/// The yards' levels as ground edits, for LayoutGround: each flat out to its yard's edge and blended back to the ground past
		/// that. A farmstead on a slope stands on a platform cut into the hill, the spoil taking up the fall on its low side. A
		/// greenhouse in the worked fields the same, on a level bed of its own (Majeric, 2026-11-06: "it might be the greenhouses")
		public static List<PadEdit> YardPads(CellPack.Reader reader, ISurface surface, float padFlat)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				return RecipeFarms.YardPads(reader, surface, padFlat);
			}
			List<PadEdit> pads = new List<PadEdit>();
			for (int cell = 0; cell < reader.Count; cell++)
			{
				CellPlan plan = reader.Read(cell);
				if (!Farmed(plan))
				{
					continue;
				}
				// (the farmsteads alone, a yard's place doesn't hang on its fields; the worked fields' whole plan for their greenhouse)
				FarmPlan farm = new FarmPlan();
				if (plan.use == LandUse.Fields)
				{
					farm = Lay(plan, reader, false);
				}
				else
				{
					Farmsteads(plan, farm, RulesFor(plan.surface), HeightsFor(plan.surface), false);
				}
				foreach ((Vector2 centre, Vector2 along, float halfLength, float halfWidth) glass in farm.greenhouses)
				{
					pads.Add(GlassPad(plan, HeightsFor(plan.surface), glass, padFlat));
				}
				foreach (FarmYard yard in farm.yards)
				{
					// (flat out to the yard's corners, where its buildings stand, not only its sides: buildings and yard on one level)
					float flat = Mathf.Max(yard.radius, yard.half * Mathf.Sqrt(2)) + 1;
					float reach = Mathf.Max(flat + 1, Mathf.Min((yard.radius + 2) / padFlat, WorldStreets.FromEdge(plan.corners, yard.centre)));
					pads.Add(new PadEdit { centre = plan.ToWorld(yard.centre), radius = reach, flat = flat, height = yard.level });
				}
			}
			return pads;
		}

		/// A greenhouse's bed as a ground edit: level at the mean of the ground under its middle and corners, flat out to its corners
		/// and blended back past them, so neither end stands in the air or in the hill
		internal static PadEdit GlassPad(CellPlan plan, WorldHeights heights, (Vector2 centre, Vector2 along, float halfLength, float halfWidth) glass, float padFlat)
		{
			Vector2 across = new Vector2(-glass.along.y, glass.along.x);
			float sum = heights.HeightAt(plan.ToWorld(glass.centre));
			for (int k = 0; k < 4; k++)
			{
				Vector2 corner = glass.centre + glass.along * (k < 2 ? glass.halfLength : -glass.halfLength) + across * (k % 2 == 0 ? glass.halfWidth : -glass.halfWidth);
				sum += heights.HeightAt(plan.ToWorld(corner));
			}
			float flat = new Vector2(glass.halfLength, glass.halfWidth).magnitude;
			float reach = Mathf.Max(flat + 1, Mathf.Min((flat + 2) / padFlat, WorldStreets.FromEdge(plan.corners, glass.centre)));
			return new PadEdit { centre = plan.ToWorld(glass.centre), radius = reach, flat = flat, height = sum / 5 };
		}

		private static FarmPlan Lay(CellPlan plan, CellPack.Reader reader, bool features)
		{
			ClaimRules rules = RulesFor(plan.surface);
			WorldHeights heights = HeightsFor(plan.surface);
			FarmPlan farm = new FarmPlan();
			Farmsteads(plan, farm, rules, heights, features);
			foreach (FarmYard yard in farm.yards)
			{
				plan.spots.Add(new CellSpot { kind = ClaimKind.LandingPad, centre = yard.centre, radius = yard.half, level = yard.level });
			}
			Parcels(plan, farm, rules, heights, reader);
			// (the clearance map only for the ground's rows, and only where something in the cell keeps plants off: the lanes on its
			// edges are past the parcels' verge)
			if (!features && (plan.pieces.Count > 0 || plan.tiles.Count > 0 || plan.crossings.Count > 0 || plan.spots.Exists(spot => spot.kind != ClaimKind.LandingPad)))
			{
				farm.Clear(plan, rules);
			}
			YardHedges(plan, farm, rules);
			// (a greenhouse and a house orchard are the worked fields'; an orchard cell is all fruit trees, a pasture all grass)
			if (plan.use == LandUse.Fields)
			{
				Greenhouse(plan, farm, rules, features);
				Orchard(plan, farm);
			}
			if (features)
			{
				Crops(plan, farm, rules);
			}
			return farm;
		}

		private static readonly object RulesLock = new object();
		private static readonly Dictionary<string, ClaimRules> Rules = new Dictionary<string, ClaimRules>();

		private static readonly Dictionary<string, WorldHeights> Grounds = new Dictionary<string, WorldHeights>();

		private static string Body(ISurface surface) => surface == SphereSurface.Instance ? "Humble Abode" : "Fair Weather";

		/// The natural ground, read the first time a farm wants it, to choose its spot and follow its slope
		internal static WorldHeights HeightsFor(ISurface surface)
		{
			string body = Body(surface);
			lock (RulesLock)
			{
				if (!Grounds.TryGetValue(body, out WorldHeights heights))
				{
					heights = WorldHeights.FromBytes(System.IO.File.ReadAllBytes(GameAssets.Data($"Assets/Generated/Layout/{body} Heights.bytes")));
					Grounds[body] = heights;
				}
				return heights;
			}
		}

		internal static ClaimRules RulesFor(ISurface surface)
		{
			string body = Body(surface);
			lock (RulesLock)
			{
				if (!Rules.TryGetValue(body, out ClaimRules rules))
				{
					rules = ClaimRules.Load(body);
					rules.Excludes(ClaimKind.Lane, false, Occupant.Tree);
					Rules[body] = rules;
				}
				return rules;
			}
		}

		/// The edges a cell's farm can open on: its lanes, or its longest edge if it has none
		internal static List<int> Gates(CellPlan plan)
		{
			List<int> gates = new List<int>();
			int count = plan.corners.Length, longest = 0;
			for (int k = 0; k < count; k++)
			{
				if (plan.edges[k] == EdgeKind.Lane)
				{
					gates.Add(k);
				}
				longest = (plan.corners[(k + 1) % count] - plan.corners[k]).sqrMagnitude > (plan.corners[(longest + 1) % count] - plan.corners[longest]).sqrMagnitude ? k : longest;
			}
			if (gates.Count == 0)
			{
				gates.Add(longest);
			}
			return gates;
		}

		/// A farmstead or two, each on the best of the spots along its lanes that has room: the flattest, near its lane, the hill at
		/// its back so the house looks down to the lane, as farms stand on their platforms. The house stands at the back of an
		/// empty yard facing the lane, the working buildings down its sides (Steading), the yard as deep as they need
		private static void Farmsteads(CellPlan plan, FarmPlan farm, ClaimRules rules, WorldHeights heights, bool features)
		{
			// (the other cells are worked from a farmstead in another: their fields alone)
			int wanted = Hash(plan.cell, 3) >= Grain(plan.use).share ? 0 : Hash(plan.cell, 1) < SecondFarm ? 2 : 1;
			Forms(plan, out (int species, Vector3 size) house, out List<(int species, Vector3 size)> working, out (int species, Vector3 size)? barn);
			float room = Mathf.Max(12 + house.size.z * 0.6f, YardNeeds(house, working, barn) / YardSide);
			List<int> gates = Gates(plan);
			int count = plan.corners.Length;
			for (int n = 0; n < wanted; n++)
			{
				float lowest = float.PositiveInfinity;
				FarmYard best = null;
				Vector2 bestIn = Vector2.zero, bestAlong = Vector2.zero;
				foreach (int gate in gates)
				{
					Vector2 a = plan.corners[gate], b = plan.corners[(gate + 1) % count];
					Vector2 along = (b - a).normalized;
					Vector2 inward = new Vector2(-along.y, along.x);
					inward = Vector2.Dot(-a, inward) < 0 ? -inward : inward;
					foreach (float share in AlongLane)
					{
						foreach (float depth in InFromLane)
						{
							Vector2 gatePoint = Vector2.Lerp(a, b, share);
							Vector2 centre = gatePoint + inward * (room + depth);
							if (!EnergyGardens.Fits(plan, centre, room + YardBank, rules) || !ClearOfOtherYards(farm, centre, room))
							{
								continue;
							}
							float cost = Seat(plan, heights, centre, room, inward, out float level) + depth * 0.02f + Hash(plan.cell, 2, Mathf.RoundToInt(share * 100 + depth)) * 0.01f;
							if (cost < lowest && Clear(plan, rules, centre, along, room * YardSide + HedgeOut, room * YardSide + HedgeOut))
							{
								lowest = cost;
								best = new FarmYard
								{
									centre = centre, radius = room, level = level, gate = gatePoint, edge = gate, share = share, along = along, inward = inward, half = room * YardSide,
								};
								bestIn = inward;
								bestAlong = along;
							}
						}
					}
				}
				if (best == null)
				{
					return;
				}
				farm.yards.Add(best);
				if (features)
				{
					Steading(plan, best.centre, best.half, bestIn, bestAlong, house, working, barn, n);
					Gateway(plan, best);
				}
			}
		}

		/// Whether a rectangle (a yard's hedged square, a greenhouse's bed) is clear of everything a building keeps off, a river's
		/// channel and banks and a railway's earthworks above all: those edit the ground after the yard or bed is levelled
		/// (WorldGroundEdits.Edited), so one crossing it cut a gully under its buildings (Majeric, 2026-11-06: barns "floating in the
		/// air"). Nine points let a river slip between them; this looks every few metres, closer than the narrowest claim is wide
		internal static bool Clear(CellPlan plan, ClaimRules rules, Vector2 centre, Vector2 along, float halfAlong, float halfAcross)
		{
			Vector2 across = new Vector2(-along.y, along.x);
			int n = Mathf.CeilToInt(2 * halfAlong / YardLook), m = Mathf.CeilToInt(2 * halfAcross / YardLook);
			for (int i = 0; i <= n; i++)
			{
				for (int j = 0; j <= m; j++)
				{
					Vector2 p = centre + along * (halfAlong * (2f * i / n - 1)) + across * (halfAcross * (2f * j / m - 1));
					if (!rules.Allows(plan, p, Occupant.Building))
					{
						return false;
					}
				}
			}
			return true;
		}

		/// How far apart Clear looks (m): a claim at least this wide times the square root of two (a narrow stream's channel and
		/// its banks, 9 m) holds one of its points, at any angle
		private const float YardLook = 4;

		/// Half the Landscape Farmland's greenhouse (Field Greenhouse: a 20 by 8 m ribbed vault and the bed round it) along and across
		/// with a metre to spare, and the room it keeps from the yard and the track (m)
		private const float GlassHalfLength = 12.2f, GlassHalfWidth = 6.2f, GlassRoom = 6;

		/// A greenhouse in the field nearest each farm's first yard, as in the Landscape scene: as near the yard as it fits wholly
		/// inside a cropped parcel, running with the rows. The rows are then cut round it (Runs). A cell with no yard (the ring's
		/// small garden cells) has its greenhouse by its lane instead
		internal static void Greenhouse(CellPlan plan, FarmPlan farm, ClaimRules rules, bool features)
		{
			FarmYard yard = farm.yards.Count > 0 ? farm.yards[0] : null;
			int gate = Gates(plan)[0];
			Vector2 anchor = yard != null ? yard.centre : (plan.corners[gate] + plan.corners[(gate + 1) % plan.corners.Length]) / 2;
			float halfLength = GlassHalfLength, halfWidth = GlassHalfWidth;
			float diagonal = Mathf.Sqrt(halfLength * halfLength + halfWidth * halfWidth);
			FieldParcel best = null;
			Vector2 bestAt = Vector2.zero;
			float nearest = float.PositiveInfinity;
			foreach (FieldParcel parcel in farm.parcels)
			{
				if (parcel.crop == FieldCrop.Fallow || parcel.crop == FieldCrop.Ploughed)
				{
					continue;
				}
				Vector2 middle = Centre(new List<Vector2>(parcel.corners));
				for (int k = 0; k <= 10; k++)
				{
					Vector2 at = Vector2.Lerp(anchor, middle, k / 10f);
					float distance = (at - anchor).magnitude;
					if (distance < nearest && WorldStreets.Inside(parcel.corners, at) && WorldStreets.FromEdge(parcel.corners, at) >= diagonal &&
					    (yard == null || yard.Outside(at) > diagonal + GlassRoom) && farm.FromTrack(at) > diagonal + 2 && GlassFits(plan, rules, at, parcel.along))
					{
						nearest = distance;
						best = parcel;
						bestAt = at;
					}
				}
			}
			if (best == null)
			{
				return;
			}
			farm.greenhouses.Add((bestAt, best.along, halfLength, halfWidth));
			if (features)
			{
				// (the kit's vault runs along its x: turned so that x runs with the rows)
				Vector2 across = new Vector2(-best.along.y, best.along.x);
				plan.features.Add(new CellFeature { kind = CellFeatureKind.CropPatch, at = bestAt, facing = Mathf.Atan2(across.y, across.x), species = (byte)FieldCrop.Greenhouse, scale = 1 });
			}
		}

		/// The fruit a cell's orchards grow (FruitColour), or none where it's too cold for fruit
		internal static int Fruit(CellPlan plan)
		{
			bool either = Hash(plan.cell, 40) < 0.5f;
			switch (plan.band)
			{
				case HumbleAbode.ClimateBand.Polar:
					return -1;
				case HumbleAbode.ClimateBand.Boreal:
					return 0;
				case HumbleAbode.ClimateBand.Temperate:
					return either ? 0 : 1;
				case HumbleAbode.ClimateBand.Warm:
					return either ? 2 : 3;
				default:
					return 2;
			}
		}

		/// An orchard by the farmstead, as the Landscape scene has its orchards by its farms: the parcel nearest the first yard that
		/// doesn't hold the greenhouse, where there are fields enough besides and anything fruits
		private static void Orchard(CellPlan plan, FarmPlan farm)
		{
			if (farm.yards.Count == 0 || farm.parcels.Count < 3 || Fruit(plan) < 0)
			{
				return;
			}
			FieldParcel orchard = null;
			float nearest = float.PositiveInfinity;
			foreach (FieldParcel parcel in farm.parcels)
			{
				bool glass = false;
				foreach ((Vector2 centre, Vector2, float, float) house in farm.greenhouses)
				{
					glass |= WorldStreets.Inside(parcel.corners, house.centre);
				}
				float distance = (Centre(new List<Vector2>(parcel.corners)) - farm.yards[0].centre).magnitude;
				if (!glass && distance < nearest)
				{
					nearest = distance;
					orchard = parcel;
				}
			}
			if (orchard != null)
			{
				orchard.crop = FieldCrop.Orchard;
			}
		}

		/// Whether a greenhouse running along a way fits at a point: its whole bed on ground a building may stand on (a river or a
		/// railway beside it reaches in from its side, not only under its middle)
		private static bool GlassFits(CellPlan plan, ClaimRules rules, Vector2 at, Vector2 along) => Clear(plan, rules, at, along, GlassHalfLength, GlassHalfWidth);

		/// A hedge round each yard, a little out from it, with the gate its track leaves by: the fields meet the farmyard along it
		internal static void YardHedges(CellPlan plan, FarmPlan farm, ClaimRules rules)
		{
			EdgeKind kind = BorderKind(plan);
			foreach (FarmYard yard in farm.yards)
			{
				float side = yard.Hedged;
				Vector2[] corners =
				{
					yard.centre + (yard.along + yard.inward) * side, yard.centre + (-yard.along + yard.inward) * side, yard.centre + (-yard.along - yard.inward) * side,
					yard.centre + (yard.along - yard.inward) * side,
				};
				for (int k = 0; k < 4; k++)
				{
					Vector2 a = corners[k], b = corners[(k + 1) % 4];
					float length = (b - a).magnitude, runStart = -1;
					int steps = Mathf.CeilToInt(length / 2);
					for (int s = 0; s <= steps; s++)
					{
						Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
						bool clear = s < steps && farm.FromTrack(p) > FarmPlan.TrackVerge && WorldStreets.Inside(plan.corners, p) && rules.Allows(plan, p, Occupant.Border);
						if (clear && runStart < 0)
						{
							runStart = s / (float)steps;
						}
						else if (!clear && runStart >= 0)
						{
							if ((s / (float)steps - runStart) * length >= ShortestBorder)
							{
								farm.borders.Add((Vector2.Lerp(a, b, runStart), p, kind));
							}
							runStart = -1;
						}
					}
				}
			}
		}

		/// A gate in the cell's own border where a yard's track reaches the lane
		internal static void Gateway(CellPlan plan, FarmYard yard)
		{
			EdgeSide side = plan.sides?[yard.edge];
			if (side == null)
			{
				return;
			}
			float half = GateGap / 2 / (plan.corners[(yard.edge + 1) % plan.corners.Length] - plan.corners[yard.edge]).magnitude;
			List<Vector2> runs = new List<Vector2>();
			foreach (Vector2 run in side.runs)
			{
				if (run.x < yard.share - half)
				{
					runs.Add(new Vector2(run.x, Mathf.Min(run.y, yard.share - half)));
				}
				if (run.y > yard.share + half)
				{
					runs.Add(new Vector2(Mathf.Max(run.x, yard.share + half), run.y));
				}
			}
			side.runs = runs;
		}

		/// How badly a spot sits: how far the ground falls across it, half as much again if the hill is in front of the house and
		/// not behind it. level: the height to cut and fill the yard to, the ground's middle there
		internal static float Seat(CellPlan plan, WorldHeights heights, Vector2 centre, float room, Vector2 inward, out float level)
		{
			const int Round = 8;
			float here = heights.HeightAt(plan.ToWorld(centre));
			float low = here, high = here, sum = here;
			Vector2 uphill = Vector2.zero;
			for (int k = 0; k < Round; k++)
			{
				Vector2 way = new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4));
				float height = heights.HeightAt(plan.ToWorld(centre + way * room));
				low = Mathf.Min(low, height);
				high = Mathf.Max(high, height);
				sum += height;
				uphill += way * (height - here);
			}
			level = sum / (Round + 1);
			return (high - low) * (Vector2.Dot(uphill, inward) < 0 ? 1.5f : 1);
		}

		/// How far a second farmstead keeps from the first beyond their platforms (m): a field's width between them, not a hedge
		private const float FarmsApart = 50;

		private static bool ClearOfOtherYards(FarmPlan farm, Vector2 centre, float room)
		{
			foreach (FarmYard yard in farm.yards)
			{
				if ((yard.centre - centre).magnitude < yard.radius + room + FarmsApart)
				{
					return false;
				}
			}
			return true;
		}

		/// The buildings of one farmstead round its yard: the house at the back, the province's own working buildings down each
		/// side, and the barn every province shares (Majeric, 2026-11-03) on a free side or in front of the shorter of the two
		internal static void Steading(CellPlan plan, Vector2 centre, float half, Vector2 inward, Vector2 along, (int species, Vector3 size) house, List<(int species, Vector3 size)> working, (int species, Vector3 size)? barn, int number)
		{
			float back = half - house.size.z / 2 - 1;
			Building(plan, house, centre + inward * back, -inward, number);
			float top = back - house.size.z / 2 - 1;
			for (int k = 0; k < working.Count && k < 2; k++)
			{
				Beside(plan, centre, half, inward, along, top, working[k], k, number + k + 1);
			}
			if (barn.HasValue)
			{
				int side = BarnSide(working);
				Beside(plan, centre, half, inward, along, side < working.Count ? top - working[side].size.x - 1 : top, barn.Value, side, number + 3);
			}
		}

		/// A working building down one side of the yard (0 or 1), its end nearest the house at top (m in from the yard's middle)
		private static void Beside(CellPlan plan, Vector2 centre, float half, Vector2 inward, Vector2 along, float top, (int species, Vector3 size) form, int k, int number)
		{
			float side = k == 0 ? -1 : 1;
			float out1 = half - form.size.z / 2 - 1;
			Building(plan, form, centre + along * (side * out1) + inward * (top - form.size.x / 2), along * -side, number);
		}

		/// The side the shared barn takes: a free one, or the one whose own building is shorter
		private static int BarnSide(List<(int species, Vector3 size)> working) => working.Count < 2 ? working.Count : working[0].size.x <= working[1].size.x ? 0 : 1;

		/// Half the side of the yard its buildings need: the house, then each side's buildings end to end with a metre between and
		/// a metre to the yard's edge (m)
		internal static float YardNeeds((int species, Vector3 size) house, List<(int species, Vector3 size)> working, (int species, Vector3 size)? barn)
		{
			float[] sides = new float[2];
			for (int k = 0; k < working.Count && k < 2; k++)
			{
				sides[k] = working[k].size.x + 1;
			}
			if (barn.HasValue)
			{
				sides[BarnSide(working)] += barn.Value.size.x + 1;
			}
			return (house.size.z + 2 + Mathf.Max(sides[0], sides[1])) / 2;
		}

		internal static void Building(CellPlan plan, (int species, Vector3 size) form, Vector2 at, Vector2 facing, int number)
		{
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.FarmBuilding, at = at, facing = Mathf.Atan2(facing.y, facing.x), species = (byte)form.species, size = form.size, warmth = Warmth(plan),
				wetness = plan.surface == SphereSurface.Instance ? Bucket(plan.wetness) : FarmForms.RingWetness, seed = (byte)((plan.cell + number) % 3),
			});
		}

		private static float Warmth(CellPlan plan)
		{
			if (plan.surface != SphereSurface.Instance)
			{
				return FarmForms.RingWarmth;
			}
			switch (plan.band)
			{
				case HumbleAbode.ClimateBand.Polar:
				case HumbleAbode.ClimateBand.Boreal:
					return 0.2f;
				case HumbleAbode.ClimateBand.Temperate:
					return 0.5f;
				default:
					return 0.8f;
			}
		}

		/// Warmth and wetness in three steps, so a province's buildings make few kits
		private static float Bucket(float value) => value < 0.34f ? 0.2f : value < 0.67f ? 0.5f : 0.8f;

		/// A cell's farmhouse, its province's own working buildings and the barn every province shares (the first of the shared
		/// forms: the greenhouse stands in the fields instead); or the house style's farm building at about their size
		internal static void Forms(CellPlan plan, out (int species, Vector3 size) house, out List<(int species, Vector3 size)> working, out (int species, Vector3 size)? barn)
		{
			working = new List<(int, Vector3)>();
			barn = null;
			bool planet = plan.surface == SphereSurface.Instance;
			string province = planet ? Provinces.Of(plan.region, plan.seed.normalized) : null;
			List<FarmForm> houses = planet ? FarmForms.Of(province, FarmRole.Farmhouse) : FarmForms.OnRing(FarmRole.Farmhouse);
			if (houses.Count == 0)
			{
				house = (0, new Vector3(12, 6, 9));
				working.Add((0, new Vector3(9, 4, 6)));
				working.Add((0, new Vector3(6, 4, 5)));
				return;
			}
			house = Form(houses[0]);
			foreach (FarmForm form in planet ? FarmForms.Of(province, FarmRole.Working) : FarmForms.OnRing(FarmRole.Working))
			{
				if (form.Province != FarmForms.Anywhere)
				{
					working.Add(Form(form));
				}
				else if (!barn.HasValue)
				{
					barn = Form(form);
				}
			}
			// (the ring's cells are a third the size of the planet's: a farmstead there keeps its shortest building of its own, beside the barn)
			if (!planet && working.Count > 1)
			{
				working.Sort((a, b) => a.size.x.CompareTo(b.size.x));
				working.RemoveRange(1, working.Count - 1);
			}
		}

		private static (int species, Vector3 size) Form(FarmForm form) => (System.Array.IndexOf(FarmForms.All, form) + 1, new Vector3(form.Width, form.Storeys, form.Depth));

		/// The cell's parcels: its outline, kept in from the edges, split in two across its longer side until there are enough,
		/// small near a place and large out in the country. Each cut is a border, kept off the claims and the yards, with a gate
		private static void Parcels(CellPlan plan, FarmPlan farm, ClaimRules rules, WorldHeights heights, CellPack.Reader reader)
		{
			Vector2 lane = Contour(plan, heights, Vector2.zero, (plan.corners[1] - plan.corners[0]).normalized);
			List<Vector2> outline = new List<Vector2>(plan.corners);
			for (int k = 0; k < plan.corners.Length; k++)
			{
				Vector2 a = plan.corners[k], b = plan.corners[(k + 1) % plan.corners.Length];
				Vector2 inward = new Vector2(-(b - a).y, (b - a).x).normalized;
				if (Vector2.Dot(-a, inward) < 0)
				{
					inward = -inward;
				}
				outline = Clip(outline, a + inward * Verge, inward);
			}
			float area = Area(outline);
			(int most, float share, float _) = Grain(plan.use);
			int wanted = Mathf.Clamp(Mathf.Min(NearPlace(plan, reader) ? NearParcels : FarParcels, Mathf.FloorToInt(area / (ParcelArea * share)), most), 1, NearParcels);
			List<List<Vector2>> pieces = new List<List<Vector2>> { outline };
			// (rough pasture walled, as the hill country is)
			EdgeKind kind = plan.use == LandUse.RoughPasture ? EdgeKind.Wall : BorderKind(plan);
			for (int n = 1; n < wanted; n++)
			{
				int largest = 0;
				for (int i = 1; i < pieces.Count; i++)
				{
					largest = Area(pieces[i]) > Area(pieces[largest]) ? i : largest;
				}
				List<Vector2> piece = pieces[largest];
				Vector2 across = new Vector2(-lane.y, lane.x);
				Vector2 cut = Extent(piece, lane) >= Extent(piece, across) ? lane : across;
				Vector2 middle = Centre(piece) + cut * (Extent(piece, cut) * 0.18f * (Hash(plan.cell, 10, n) - 0.5f) * 2);
				List<Vector2> first = Clip(piece, middle, cut), second = Clip(piece, middle, -cut);
				if (first.Count < 3 || second.Count < 3)
				{
					continue;
				}
				pieces[largest] = first;
				pieces.Add(second);
				Border(plan, farm, rules, first, middle, cut, kind, n);
			}
			for (int i = 0; i < pieces.Count; i++)
			{
				Vector2 across = new Vector2(-lane.y, lane.x);
				Vector2 middle = Centre(pieces[i]);
				Vector2 along = Contour(plan, heights, middle, Extent(pieces[i], lane) >= Extent(pieces[i], across) ? lane : across);
				farm.parcels.Add(new FieldParcel { corners = pieces[i].ToArray(), along = along, crop = Crop(plan, i) });
			}
		}

		/// The way the contour runs at a point, as plough rows follow it so that rain stays on the field; instead where the ground is
		/// nearly flat
		internal static Vector2 Contour(CellPlan plan, WorldHeights heights, Vector2 at, Vector2 instead)
		{
			const float Reach = 30;
			float east = heights.HeightAt(plan.ToWorld(at + Vector2.right * Reach)) - heights.HeightAt(plan.ToWorld(at - Vector2.right * Reach));
			float north = heights.HeightAt(plan.ToWorld(at + Vector2.up * Reach)) - heights.HeightAt(plan.ToWorld(at - Vector2.up * Reach));
			Vector2 fall = new Vector2(east, north) / (2 * Reach);
			return fall.magnitude < LeastFall ? instead : new Vector2(-fall.y, fall.x).normalized;
		}

		/// Whether a cell lies right beside a place's edge: gardens or the place itself next door
		internal static bool NearPlace(CellPlan plan, CellPack.Reader reader)
		{
			foreach (int neighbour in plan.neighbours)
			{
				LandUse use = reader.Read(neighbour).use;
				if (use == LandUse.Settlement || use == LandUse.Gardens)
				{
					return true;
				}
			}
			return false;
		}

		/// The boundary a cell's own edges use most: a hedge if they say nothing
		internal static EdgeKind BorderKind(CellPlan plan)
		{
			int hedges = 0, walls = 0, fences = 0;
			foreach (EdgeKind edge in plan.edges)
			{
				hedges += edge == EdgeKind.Hedge ? 1 : 0;
				walls += edge == EdgeKind.Wall ? 1 : 0;
				fences += edge == EdgeKind.Fence ? 1 : 0;
			}
			return walls > hedges && walls >= fences ? EdgeKind.Wall : fences > hedges ? EdgeKind.Fence : EdgeKind.Hedge;
		}

		/// A cut along a piece's edge: the stretches clear of claims and yards, with a gate left in the longest
		internal static void Border(CellPlan plan, FarmPlan farm, ClaimRules rules, List<Vector2> piece, Vector2 middle, Vector2 cut, EdgeKind kind, int number)
		{
			Vector2 start = Vector2.zero, end = Vector2.zero;
			int found = 0;
			foreach (Vector2 corner in piece)
			{
				if (Mathf.Abs(Vector2.Dot(corner - middle, cut)) < 0.01f)
				{
					end = start;
					start = corner;
					found++;
				}
			}
			if (found < 2)
			{
				return;
			}
			float length = (end - start).magnitude;
			int steps = Mathf.CeilToInt(length / 2);
			float runStart = -1, gateAt = Mathf.Lerp(0.3f, 0.7f, Hash(plan.cell, 11, number)) * length;
			for (int s = 0; s <= steps; s++)
			{
				float at = length * s / steps;
				Vector2 p = Vector2.Lerp(start, end, s / (float)steps);
				bool clear = s < steps && !farm.InYard(p) && farm.FromTrack(p) > FarmPlan.TrackVerge && Mathf.Abs(at - gateAt) > GateWidth / 2 && rules.Allows(plan, p, Occupant.Border);
				if (clear && runStart < 0)
				{
					runStart = at;
				}
				else if (!clear && runStart >= 0)
				{
					if (at - runStart >= ShortestBorder)
					{
						farm.borders.Add((Vector2.Lerp(start, end, runStart / length), Vector2.Lerp(start, end, at / length), kind));
					}
					runStart = -1;
				}
			}
		}

		/// The crops each climate grows, the Landscape scene's: greens and kale where it's cold, wheat and sunflowers where it's warm
		private static readonly Dictionary<HumbleAbode.ClimateBand, FieldCrop[]> Grown = new Dictionary<HumbleAbode.ClimateBand, FieldCrop[]>
		{
			[HumbleAbode.ClimateBand.Polar] = new[] { FieldCrop.Greens, FieldCrop.Kale, FieldCrop.Fallow },
			[HumbleAbode.ClimateBand.Boreal] = new[] { FieldCrop.Greens, FieldCrop.Kale, FieldCrop.Ploughed, FieldCrop.Fallow },
			[HumbleAbode.ClimateBand.Temperate] = new[] { FieldCrop.Greens, FieldCrop.Kale, FieldCrop.Wheat, FieldCrop.Pumpkins, FieldCrop.Lavender, FieldCrop.Ploughed },
			[HumbleAbode.ClimateBand.Warm] = new[] { FieldCrop.Tomatoes, FieldCrop.Sunflowers, FieldCrop.Wheat, FieldCrop.Lavender, FieldCrop.Greens },
			[HumbleAbode.ClimateBand.Tropical] = new[] { FieldCrop.Pumpkins, FieldCrop.Tomatoes, FieldCrop.Greens, FieldCrop.Kale },
		};

		/// What a parcel grows, by the climate, neighbouring parcels unlike where the climate allows
		private static FieldCrop Crop(CellPlan plan, int parcel)
		{
			// (an orchard where fruit grows, a pasture's grass is the fallow ground's, with no rows)
			if (plan.use == LandUse.Orchards && Fruit(plan) >= 0)
			{
				return FieldCrop.Orchard;
			}
			if (plan.use != LandUse.Fields)
			{
				return FieldCrop.Fallow;
			}
			FieldCrop[] grown = Grown.TryGetValue(plan.band, out FieldCrop[] crops) ? crops : Grown[HumbleAbode.ClimateBand.Temperate];
			return grown[(int)(Hash(plan.cell, 20, parcel) * grown.Length + parcel) % grown.Length];
		}

		/// The crop's plants, one by one, as the Landscape scene plants them: a line down the middle of each row's crop strip, a
		/// plant every so far along it and a little out of line, each its own size and turn, cut to the field's edge, the yards and
		/// the tracks. Clear of claims
		private static void Crops(CellPlan plan, FarmPlan farm, ClaimRules rules)
		{
			int plants = 0;
			foreach (FieldParcel parcel in farm.parcels)
			{
				if (!Plants.TryGetValue(parcel.crop, out (string graph, float low, float high, float apart) plant))
				{
					continue;
				}
				Vector2 across = new Vector2(-parcel.along.y, parcel.along.x);
				float low = float.PositiveInfinity, high = float.NegativeInfinity;
				foreach (Vector2 corner in parcel.corners)
				{
					low = Mathf.Min(low, Vector2.Dot(corner, across));
					high = Mathf.Max(high, Vector2.Dot(corner, across));
				}
				float spacing = parcel.crop == FieldCrop.Orchard ? OrchardRows : RowSpacing;
				int fruit = Fruit(plan);
				for (int i = Mathf.FloorToInt(low / spacing); i * spacing <= high; i++)
				{
					// (the crop strip is the first half of the row: its middle a quarter of the way across)
					float x = (i + 0.25f) * spacing;
					foreach ((float start, float end) in Runs(farm, parcel, across, x))
					{
						for (float s = start; s <= end && plants < MostPlants; s += plant.apart)
						{
							int number = plants;
							// (an orchard is planted true, in line both ways)
							float wobble = parcel.crop == FieldCrop.Orchard ? 0.05f : 0.3f;
							Vector2 at = across * (x + (Hash(plan.cell, 30, number) - 0.5f) * 0.3f) + parcel.along * (s + (Hash(plan.cell, 31, number) - 0.5f) * plant.apart * wobble);
							if (!rules.Allows(plan, at, Occupant.Plant) || parcel.crop == FieldCrop.Orchard && plan.use == LandUse.Fields && (at - farm.yards[0].centre).magnitude > OrchardReach)
							{
								continue;
							}
							plan.features.Add(new CellFeature
							{
								kind = CellFeatureKind.CropPatch, at = at, facing = Hash(plan.cell, 32, number) * Mathf.PI * 2, species = (byte)parcel.crop,
								scale = Mathf.Lerp(plant.low, plant.high, Hash(plan.cell, 33, number)),
								// (an orchard's trees all bear the cell's fruit, which their seed carries: FruitColour)
								seed = (byte)(parcel.crop == FieldCrop.Orchard ? fruit : Hash(plan.cell, 34, number) < 0.5f ? 0 : 1),
							});
							plants++;
						}
					}
				}
			}
		}

		/// The runs of a row across its parcel at x across it (m along it): its span in the parcel short of the edge, less each yard
		/// and track it crosses and the room round them
		internal static List<(float start, float end)> Runs(FarmPlan farm, FieldParcel parcel, Vector2 across, float x)
		{
			List<(float, float)> runs = new List<(float, float)>();
			Vector2 line = across * x;
			if (!Span(parcel.corners, line, parcel.along, out float start, out float end) || end - start < 2 * RowEnd + 1)
			{
				return runs;
			}
			runs.Add((start + RowEnd, end - RowEnd));
			// (an orchard tree's crown is about 2.5 m across its trunk: it keeps that much more room)
			float clear = RowEnd + (parcel.crop == FieldCrop.Orchard ? 2.5f : 0);
			foreach (FarmYard yard in farm.yards)
			{
				Cut(runs, line, parcel.along, yard.centre, yard.along, yard.Hedged + clear, yard.inward, yard.Hedged + clear);
				Vector2 way = yard.gate - yard.TrackStart;
				Vector2 middle = (yard.gate + yard.TrackStart) / 2;
				Cut(runs, line, parcel.along, middle, way.normalized, way.magnitude / 2 + clear, new Vector2(-way.normalized.y, way.normalized.x), TrackWidth / 2 + FarmPlan.TrackVerge + clear);
			}
			foreach ((Vector2 centre, Vector2 along, float halfLength, float halfWidth) in farm.greenhouses)
			{
				Cut(runs, line, parcel.along, centre, along, halfLength + clear, new Vector2(-along.y, along.x), halfWidth + clear);
			}
			runs.RemoveAll(run => run.Item2 - run.Item1 < 1);
			return runs;
		}

		/// Takes out of the runs along a line what lies inside a rectangle (its centre, two axes and half its side along each)
		private static void Cut(List<(float start, float end)> runs, Vector2 point, Vector2 along, Vector2 centre, Vector2 u, float hu, Vector2 v, float hv)
		{
			float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
			foreach ((Vector2 axis, float half) in new[] { (u, hu), (v, hv) })
			{
				float at = Vector2.Dot(point - centre, axis), rate = Vector2.Dot(along, axis);
				if (Mathf.Abs(rate) < 1e-6f)
				{
					if (Mathf.Abs(at) > half)
					{
						return;
					}
					continue;
				}
				float a = (-half - at) / rate, b = (half - at) / rate;
				enter = Mathf.Max(enter, Mathf.Min(a, b));
				leave = Mathf.Min(leave, Mathf.Max(a, b));
			}
			if (enter >= leave)
			{
				return;
			}
			for (int i = runs.Count - 1; i >= 0; i--)
			{
				(float start, float end) = runs[i];
				if (end <= enter || start >= leave)
				{
					continue;
				}
				runs.RemoveAt(i);
				if (start < enter)
				{
					runs.Add((start, enter));
				}
				if (end > leave)
				{
					runs.Add((leave, end));
				}
			}
		}

		/// Where a line through a convex outline goes in and out, in metres along it from its point
		private static bool Span(Vector2[] polygon, Vector2 point, Vector2 along, out float start, out float end)
		{
			start = float.PositiveInfinity;
			end = float.NegativeInfinity;
			Vector2 normal = new Vector2(-along.y, along.x);
			for (int k = 0; k < polygon.Length; k++)
			{
				Vector2 a = polygon[k], b = polygon[(k + 1) % polygon.Length];
				float da = Vector2.Dot(a - point, normal), db = Vector2.Dot(b - point, normal);
				if (da >= 0 != db >= 0)
				{
					float at = Vector2.Dot(Vector2.Lerp(a, b, da / (da - db)) - point, along);
					start = Mathf.Min(start, at);
					end = Mathf.Max(end, at);
				}
			}
			return end > start;
		}

		/// The part of a convex outline on the side of a line that normal points to
		internal static List<Vector2> Clip(List<Vector2> polygon, Vector2 point, Vector2 normal)
		{
			List<Vector2> kept = new List<Vector2>();
			for (int k = 0; k < polygon.Count; k++)
			{
				Vector2 a = polygon[k], b = polygon[(k + 1) % polygon.Count];
				float da = Vector2.Dot(a - point, normal), db = Vector2.Dot(b - point, normal);
				if (da >= 0)
				{
					kept.Add(a);
				}
				if (da >= 0 != db >= 0)
				{
					kept.Add(Vector2.Lerp(a, b, da / (da - db)));
				}
			}
			return kept;
		}

		internal static float Area(List<Vector2> polygon)
		{
			float sum = 0;
			for (int k = 0; k < polygon.Count; k++)
			{
				Vector2 a = polygon[k], b = polygon[(k + 1) % polygon.Count];
				sum += a.x * b.y - b.x * a.y;
			}
			return Mathf.Abs(sum) / 2;
		}

		internal static Vector2 Centre(List<Vector2> polygon)
		{
			Vector2 sum = Vector2.zero;
			foreach (Vector2 point in polygon)
			{
				sum += point;
			}
			return sum / Mathf.Max(1, polygon.Count);
		}

		/// How wide an outline is in a direction
		internal static float Extent(List<Vector2> polygon, Vector2 direction)
		{
			float low = float.PositiveInfinity, high = float.NegativeInfinity;
			foreach (Vector2 point in polygon)
			{
				float along = Vector2.Dot(point, direction);
				low = Mathf.Min(low, along);
				high = Mathf.Max(high, along);
			}
			return high - low;
		}
	}
}
