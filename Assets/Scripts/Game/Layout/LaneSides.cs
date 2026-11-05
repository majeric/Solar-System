using System.Collections.Generic;
using HumbleAbode;
using UnityEngine;

namespace Layout
{
	/// What stands where lanes meet, owned by one cell
	public enum CellFeatureKind : byte
	{
		Tree,
		Signpost,
		SolarArray,

		/// Marks a solar garden: EnergyGardens.Gather puts its panels in its place as the game reads the cell
		SolarGarden,
		WindTurbine,

		/// One panel of a solar garden, a sunflower: its stem, then its head's hub, with its petals and truss after Bench
		SolarStem,
		SolarHead,
		Bench,
		SolarPetal,
		SolarTruss,

		/// A farm's building and a patch of crop (FarmPlanner): species is the building's form, or the crop
		FarmBuilding,
		CropPatch,

		/// A settlement's building on its plot (TownPlanner): species is its number in TownForms.All
		TownBuilding,

		/// A village's earth house on its plot (TownPlanner, VillageComposer): species is its province's number in Provinces.Names
		VillageBuilding,

		/// An ancient site (AncientSites): species is its AncientForm, seed its own
		AncientSite,

		/// A plant of the open wild's planting (WildPlanting): species its plant, a tuft, a flower, heather, a stone
		WildPlant,

		/// A settlement's hero (Heroes): species its HeroForm, size its footprint, warmth the SpecialKind it is
		Hero,
	}

	/// One cell's side of one of its edges: what lines it (a hedge, a wall, a fence, or nothing) and the stretches it
	/// stands along, as fractions of the edge from its first corner to its next (gaps and open corners left out). Along a
	/// lane it stands back from the path on the cell's own side; between two fields with no lane it stands on the edge,
	/// owned by the lower-numbered cell
	public class EdgeSide
	{
		public EdgeKind kind;
		public List<Vector2> runs = new List<Vector2>();
	}

	/// A tree or a signpost where lanes meet, in its cell's frame, with the tree's species (LaneSides.Species) and the
	/// way it faces (radians from east)
	public class CellFeature
	{
		public CellFeatureKind kind;
		public Vector2 at;
		public byte species;
		public float facing;

		/// A panel's size: worked out as the game reads the cell, so not in the file
		public float scale = 1;

		/// A farm building's block (width, storeys, depth), the place's climate and its grain: the same
		public Vector3 size;
		public float warmth, wetness;
		public byte seed;
	}

	/// The lane's sides (Majeric, 2026-10-26): "A lane isn't intersecting hedges. It's a path between hedges on either
	/// side and the path is contiguous. There should also be gaps in the hedge that gives a traveller access to the cell.
	/// The hedge could also be a stone wall or a wooden fence. These border decorations between the cell and the path do
	/// not need to be perfectly contiguous and might only line the cell at corners and not the entire boundary. The path
	/// is what needs to be the contiguous part. Intersections might have a region appropriate single tree or a wooden
	/// sign post." Decided here, in the plan, for every cell's side of every edge; the builder only reads it
	public static class LaneSides
	{
		/// The trees a lane's meeting may have, by name of their graphs (Assets/GeometryNodes/Trees)
		public static readonly string[] Species =
		{
			"Acacia", "Palm", "Jacaranda", "Cypress", "Umbrella Pine", "Oak", "Beech", "Maple", "Spruce", "Larch", "Birch", "Willow", "Fruit Tree",
		};

		/// Each species' height (m), its graph being built a metre tall: a lone tree where lanes meet stands a little
		/// taller than the countryside's (World/Build/Countryside: umbrella pine 9, cypress 12-15, oak 9-12)
		public static readonly float[] Heights = { 9, 12, 10, 14, 10, 13, 14, 12, 16, 15, 12, 10, 6 };

		/// A border runs the whole edge this often, only at its corners this often, otherwise it's left open
		private const float Whole = 0.55f, CornersOnly = 0.3f;

		/// A corner piece is this long (m), a gap into the cell this wide (m)
		private const float CornerLeast = 12, CornerMost = 25, Gap = 4;

		/// Where a cell's border along an edge stands, in the cell's frame, from its start to its end: along a lane, set
		/// back from the path on the cell's own side; between two fields, on the edge. Kept short of the corners by as
		/// much, so a border never stands across another lane's path. The plan cuts its runs along this line (against
		/// the claims) and the builder builds along the same line
		public static bool BorderLine(CellPlan plan, int k, out Vector2 start, out Vector2 end)
		{
			float lane = plan.laneWidth > 0 ? plan.laneWidth : 4;
			Vector2 a = plan.corners[k];
			Vector2 b = plan.corners[(k + 1) % plan.corners.Length];
			Vector2 along = (b - a).normalized;
			Vector2 normal = new Vector2(-along.y, along.x);
			Vector2 inward = Vector2.Dot(-a, normal) >= 0 ? normal : -normal;
			bool isLane = plan.edges[k] == EdgeKind.Lane;
			float back = isLane ? lane / 2 + 0.8f : 0;
			float trim = isLane ? lane / 2 + 0.8f : 0.5f;
			start = a + inward * back + along * trim;
			end = b + inward * back - along * trim;
			return Vector2.Dot(end - start, along) > 1;
		}

		/// A tree's species for its climate: willow on wet ground, otherwise the band's own
		public static byte SpeciesFor(ClimateBand band, float wetness, System.Random random)
		{
			if (wetness > 0.75f && band != ClimateBand.Tropical && random.NextDouble() < 0.5)
			{
				return (byte)System.Array.IndexOf(Species, "Willow");
			}
			string[] pick = band switch
			{
				ClimateBand.Tropical => new[] { "Acacia", "Palm", "Jacaranda" },
				ClimateBand.Warm => new[] { "Cypress", "Umbrella Pine" },
				ClimateBand.Boreal or ClimateBand.Polar => new[] { "Spruce", "Larch", "Birch" },
				_ => new[] { "Oak", "Beech", "Maple" },
			};
			return (byte)System.Array.IndexOf(Species, pick[random.Next(pick.Length)]);
		}

		/// The stretches a border stands along: the whole edge, its two corners, or none; with a gap cut into a whole one
		/// when asked
		public static List<Vector2> Runs(float length, System.Random random, bool gap)
		{
			List<Vector2> runs = new List<Vector2>();
			double roll = random.NextDouble();
			if (roll < Whole)
			{
				if (gap && length > Gap * 3)
				{
					float at = Mathf.Lerp(0.3f, 0.7f, (float)random.NextDouble());
					float half = Gap / 2 / length;
					runs.Add(new Vector2(0, at - half));
					runs.Add(new Vector2(at + half, 1));
				}
				else
				{
					runs.Add(new Vector2(0, 1));
				}
			}
			else if (roll < Whole + CornersOnly)
			{
				float corner = Mathf.Min(0.45f, Mathf.Lerp(CornerLeast, CornerMost, (float)random.NextDouble()) / Mathf.Max(1, length));
				runs.Add(new Vector2(0, corner));
				runs.Add(new Vector2(1 - corner, 1));
			}
			return runs;
		}
	}
}
