using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// What an ancient site is built as: its kind (WorldSpecialPlaces' Ruin, Temple, StandingStones or Gantry), the ground it
	/// stands in choosing among the old ruin graphs (by climate, Majeric, 2026-10-31)
	public enum AncientForm : byte
	{
		/// The Landscape scene's ruins: foundations, tower stumps, a colonnade, walls and rubble (Landmarks/Ruin Site)
		RuinSite,

		/// A ruined castle, on the high cold ground (Hill Castle)
		Castle,

		/// A stepped temple pyramid (Step Pyramid)
		Pyramid,

		/// A ring of standing stones (Landmarks/Standing Stones)
		Stones,

		/// A rusted launch gantry on its cracked pad, by the coast (Launch Gantry)
		Gantry,
	}

	/// The ancient sites the layout plans (WorldSpecialPlaces), built in their cells as the game reads them: each a ruin graph drawn
	/// as one of the tiles' kinds (a CellFeature of kind AncientSite), on a pad levelled into the ground under it (LayoutGround), so
	/// it stands square on the slope. A site is its cell's hero and keeps to the middle of it; its claim (WorldClaims, 30 m) keeps
	/// the woods' trees off it, so they grow round it, and leaves the grass, the shrubs and the rocks to overgrow it
	public static class AncientSites
	{
		/// Each form's graph and its flat (m): the pad is level out to flat, and blends back to the ground beyond it
		private static readonly (string graph, float flat)[] Forms =
		{
			("Assets/GeometryNodes/Landmarks/Ruin Site.asset", 26),
			("Assets/Resources/HumbleAbode/Ruins/Hill Castle.asset", 20),
			("Assets/Resources/HumbleAbode/Ruins/Step Pyramid.asset", 21),
			("Assets/GeometryNodes/Landmarks/Standing Stones.asset", 10),
			("Assets/Resources/HumbleAbode/Ruins/Launch Gantry.asset", 26),
		};

		/// The widest flat, which the planner holds every site to (Sound), the most the ground may rise and fall across it (m), and how
		/// far over the sea all of it must stand
		private const float Widest = 26, MostRelief = 40, OverSea = 2;

		/// How far out a form's pad is level (m)
		public static float Flat(AncientForm form) => Forms[(int)form].flat;

		/// The form's graph, as GameAssets loads it
		public static string GraphPath(AncientForm form) => Forms[(int)form].graph;

		/// What a form is called in the hierarchy
		public static string Name(AncientForm form) => form switch
		{
			AncientForm.RuinSite => "Ruins",
			AncientForm.Castle => "Ruined Castle",
			AncientForm.Pyramid => "Step Pyramid",
			AncientForm.Stones => "Standing Stones",
			_ => "Launch Gantry",
		};

		/// A form's graph's inputs, sized to sit inside the site's claim: everything on flat ground at the graph's origin (the pad is
		/// levelled under it; no rays cast for the ground)
		public static Dictionary<string, object> Inputs(AncientForm form, int seed)
		{
			Dictionary<string, object> inputs = new Dictionary<string, object> { ["Seed"] = seed };
			switch (form)
			{
				case AncientForm.RuinSite:
					inputs["Size"] = 50f;
					inputs["Ground Layers"] = 0;
					break;
				case AncientForm.Castle:
					inputs["Radius"] = 15f;
					inputs["Wall Height"] = 6f;
					inputs["Keep Height"] = 14f;
					break;
				case AncientForm.Pyramid:
					inputs["Height"] = 14f;
					inputs["Base"] = 28f;
					inputs["Tiers"] = 5;
					break;
				case AncientForm.Gantry:
					inputs["Height"] = 40f;
					inputs["Pad Size"] = 36f;
					inputs["Crawlerway"] = 0f;
					break;
			}
			return inputs;
		}

		/// A site's form: a ruin in the cold and on the fells and crags is a castle, elsewhere the Landscape's ruins
		public static AncientForm FormOf(SpecialKind kind, CellPlan plan)
		{
			switch (kind)
			{
				case SpecialKind.Temple:
					return AncientForm.Pyramid;
				case SpecialKind.StandingStones:
					return AncientForm.Stones;
				case SpecialKind.Gantry:
					return AncientForm.Gantry;
			}
			bool high = plan.cover is Cover.Fell or Cover.Heath or Cover.Tundra or Cover.Crag || plan.band is HumbleAbode.ClimateBand.Boreal or HumbleAbode.ClimateBand.Polar;
			return high ? AncientForm.Castle : AncientForm.RuinSite;
		}

		/// Puts the cell's ancient site in its plan as a feature at its place, turned its own way, as the game reads the cell
		public static void Gather(CellPlan plan)
		{
			foreach (CellSpecial special in plan.specials)
			{
				if (!WorldSpecialPlaces.IsAncient(special.kind))
				{
					continue;
				}
				uint hash = Hash(plan.cell);
				AncientForm form = FormOf(special.kind, plan);
				float facing = (hash & 0xffff) / 65536f * Mathf.PI * 2;
				plan.features.Add(new CellFeature
				{
					kind = CellFeatureKind.AncientSite, at = special.at, species = (byte)form, facing = facing, seed = (byte)(hash >> 16),
				});
				// (a gantry with its builders' shed beside its pad, not alone)
				if (form == AncientForm.Gantry)
				{
					Heroes.Shed(plan, special.at, Forms[(int)form].flat + 6, facing);
				}
			}
		}

		/// The ancient sites' pads as ground edits, for LayoutGround: each level at the mean of the natural ground over it, flat out
		/// to its form's flat and blended back to the ground by its reach, cut into the slope on its high side and built up on its low
		public static List<PadEdit> Pads(CellPack.Reader reader, ISurface surface, string bodyName)
		{
			List<PadEdit> pads = new List<PadEdit>();
			string path = GameAssets.Data($"Assets/Generated/Layout/{bodyName} Special Places.bytes");
			if (!System.IO.File.Exists(path))
			{
				return pads;
			}
			WorldSpecialPlaces places = WorldSpecialPlaces.FromBytes(System.IO.File.ReadAllBytes(path));
			WorldHeights heights = FarmPlanner.HeightsFor(surface);
			foreach (SpecialPlace place in places.Places)
			{
				if (!WorldSpecialPlaces.IsAncient(place.kind))
				{
					continue;
				}
				CellPlan plan = reader.Read(place.cell);
				foreach (CellSpecial special in plan.specials)
				{
					if (special.kind != place.kind)
					{
						continue;
					}
					float flat = Forms[(int)FormOf(special.kind, plan)].flat;
					float[] ground = Ground(p => heights.HeightAt(p), plan.surface, plan.ToWorld(special.at), flat);
					float level = 0, relief = 0;
					foreach (float h in ground)
					{
						level += h / ground.Length;
					}
					foreach (float h in ground)
					{
						relief = Mathf.Max(relief, Mathf.Abs(h - level));
					}
					// (the banks as wide as the cut or the fill is deep, more or less, so a site on a slope stands on a terrace, not in a pit)
					pads.Add(new PadEdit { centre = plan.ToWorld(special.at), radius = flat + Mathf.Clamp(relief * 1.2f, 10, 30), flat = flat, height = level });
				}
			}
			return pads;
		}

		/// Whether a cell's seed will take any ancient site, for the planner (WorldSpecialPlaces): its widest flat all on dry land, over
		/// the sea, and no steeper than a terrace can be cut into
		public static bool Sound(System.Func<Vector3, float> heightAt, ISurface surface, Vector3 seed, float sea)
		{
			float[] ground = Ground(heightAt, surface, seed, Widest);
			float low = Mathf.Min(ground), high = Mathf.Max(ground);
			return low > sea + OverSea && high - low <= MostRelief;
		}

		/// The natural ground at a site's middle and sixteen points round it at a distance (m)
		private static float[] Ground(System.Func<Vector3, float> heightAt, ISurface surface, Vector3 centre, float distance)
		{
			float[] ground = new float[17];
			ground[0] = heightAt(centre);
			for (int k = 0; k < 16; k++)
			{
				float angle = k * Mathf.PI / 8;
				ground[k + 1] = heightAt(surface.ToWorld(centre, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance));
			}
			return ground;
		}

		/// A number from the cell, the same in every run
		private static uint Hash(int cell)
		{
			uint h = (uint)cell * 2654435761u;
			h ^= h >> 15;
			h *= 2246822519u;
			return h ^ (h >> 13);
		}
	}
}
