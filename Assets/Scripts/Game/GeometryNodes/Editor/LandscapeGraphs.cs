using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The landscape's graphs, a hierarchy of graph assets (Majeric, 2026-10-01): the Landscape graph loads a graph per
	/// biome; each biome graph asks Terrain/Biome Cells for its ground and places what grows there by its own rules,
	/// loading plant graphs (Conifer, Broadleaf, Bush...) for the shapes. Every graph is an asset under
	/// Landscape/Graphs, so it can be opened, edited and reused on its own.
	public static partial class LandscapeGraphs
	{
		public const string Folder = LandscapeBuilder.Folder + "/Graphs";

		// Flat colours, Quaternius's middle ground
		private static readonly Color Wood = new(0.42f, 0.30f, 0.20f);
		private static readonly Color Autumn = new(0.86f, 0.46f, 0.16f);
		private static readonly Color Grass = new(0.46f, 0.64f, 0.28f);
		private static readonly Color DryGrass = new(0.74f, 0.70f, 0.44f);
		private static readonly Color Shrub = new(0.34f, 0.50f, 0.24f);
		private static readonly Color Olive = new(0.48f, 0.52f, 0.28f);
		private static readonly Color Stone = new(0.54f, 0.54f, 0.56f);
		private static readonly Color Lichen = new(0.58f, 0.60f, 0.50f);
		private static readonly Color IceBlue = new(0.84f, 0.92f, 0.98f);
		private static readonly Color Driftwood = new(0.66f, 0.60f, 0.52f);
		private static readonly Color[] Flowers = { new(0.95f, 0.82f, 0.25f), new(0.95f, 0.95f, 0.92f), new(0.64f, 0.44f, 0.80f) };

		private static readonly Dictionary<string, GeometryGraph> Kits = new();

		/// The tree species' graphs (Assets/GeometryNodes/Trees, TreeGraphs): unit height, Colour and Seed inputs
		private static readonly Dictionary<string, GeometryGraph> Trees = new();

		/// How far scatter keeps from the settlements' path centre lines and plot edges (m): the widest path's half
		/// width and a little more
		private const float KeepClearMargin = 3.5f;

		/// Makes (or remakes, keeping their asset ids) every graph; returns the top one
		public static GeometryGraph CreateAll()
		{
			Directory.CreateDirectory(Folder);
			Kits.Clear();
			WithLevels.Clear();
			Kits["Conifer"] = Kit("Conifer", (b, c) => Join(b,
				Prim(b, Cyl(b, 6, 0.035f, 0.25f), new Vector3(0, 0.125f, 0), Wood),
				Prim(b, Cone(b, 7, 0.24f, 0.5f), new Vector3(0, 0.42f, 0), c),
				Prim(b, Cone(b, 7, 0.17f, 0.4f), new Vector3(0, 0.66f, 0), c),
				Prim(b, Cone(b, 7, 0.1f, 0.3f), new Vector3(0, 0.86f, 0), c)));
			Kits["Broadleaf"] = Kit("Broadleaf", (b, c) => Join(b,
				Prim(b, Cyl(b, 6, 0.045f, 0.5f), new Vector3(0, 0.25f, 0), Wood),
				Prim(b, Ico(b, 0.3f), new Vector3(0, 0.68f, 0), c, new Vector3(1, 0.8f, 1)),
				Prim(b, Ico(b, 0.2f), new Vector3(0.16f, 0.78f, 0.06f), c),
				Prim(b, Ico(b, 0.18f), new Vector3(-0.14f, 0.74f, -0.08f), c)));
			Kits["Bush"] = Kit("Bush", (b, c) => Join(b,
				Prim(b, Ico(b, 0.5f), new Vector3(0, 0.32f, 0), c, new Vector3(1, 0.65f, 1)),
				Prim(b, Ico(b, 0.32f), new Vector3(0.3f, 0.25f, 0.1f), c)));
			Kits["Rock"] = Kit("Rock", (b, c) => Prim(b, Ico(b, 0.5f), new Vector3(0, 0.18f, 0), c, new Vector3(1, 0.62f, 0.82f)));
			Kits["Tuft"] = Kit("Tuft", (b, c) => Join(b,
				Prim(b, Cone(b, 4, 0.05f, 1f), new Vector3(0, 0.5f, 0), c),
				Prim(b, Cone(b, 4, 0.04f, 0.8f), new Vector3(0.06f, 0.4f, 0.03f), c, Vector3.one, new Vector3(0, 0, -14)),
				Prim(b, Cone(b, 4, 0.04f, 0.85f), new Vector3(-0.05f, 0.42f, -0.04f), c, Vector3.one, new Vector3(12, 0, 8))));
			Kits["Flower"] = Kit("Flower", (b, c) => Join(b,
				Prim(b, Cyl(b, 4, 0.012f, 0.5f), new Vector3(0, 0.25f, 0), Grass),
				Prim(b, Ico(b, 0.07f), new Vector3(0, 0.52f, 0), c)));
			Kits["Reeds"] = Kit("Reeds", (b, c) =>
			{
				List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
				for (int k = 0; k < 6; k++)
				{
					float a = k * 1.05f;
					Vector3 at = new Vector3(Mathf.Cos(a) * 0.12f * (k % 3), 0.7f, Mathf.Sin(a) * 0.12f * (k % 3));
					parts.Add(Prim(b, Cyl(b, 4, 0.015f, 1.4f - 0.08f * k), at, c, Vector3.one, new Vector3(4 * (k - 3), 0, 3 * (k % 2))));
				}

				parts.Add(Prim(b, Cyl(b, 5, 0.03f, 0.18f), new Vector3(0, 1.35f, 0), Wood));
				return Join(b, parts.ToArray());
			});
			Kits["Fruit Tree"] = Kit("Fruit Tree", (b, c) => Join(b,
				Prim(b, Cyl(b, 6, 0.05f, 0.42f), new Vector3(0, 0.21f, 0), Wood),
				Prim(b, Ico(b, 0.34f), new Vector3(0, 0.62f, 0), c, new Vector3(1, 0.7f, 1)),
				Prim(b, Ico(b, 0.05f), new Vector3(0.24f, 0.56f, 0.12f), new Color(0.82f, 0.18f, 0.14f)),
				Prim(b, Ico(b, 0.05f), new Vector3(-0.2f, 0.6f, 0.18f), new Color(0.82f, 0.18f, 0.14f)),
				Prim(b, Ico(b, 0.05f), new Vector3(0.05f, 0.5f, -0.27f), new Color(0.82f, 0.18f, 0.14f))));
			Trees.Clear();
			foreach (string species in TreeNode.Species)
			{
				GeometryGraph tree = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"Assets/GeometryNodes/Trees/{species}.asset"));
				if (tree == null)
				{
					throw new Exception($"No {species} tree graph: run Tools > Geometry Nodes > Create Tree Graphs");
				}
				// Each species with its levels (LodGraphs): full near, simpler from 80 m, a stand-in from 220 m
				Trees[species] = LodGraphs.TreeWithLevels(tree);
			}

			// Farm buildings at unit size: a barn with a planted vault roof, a greenhouse's glass vault on a white base
			Kits["Barn"] = Kit("Barn", (b, c) => Join(b,
				Prim(b, b.Node("Mesh/Cube").Set("Size", new Vector3(1, 0.5f, 0.6f)), new Vector3(0, 0.25f, 0), c),
				Prim(b, Cyl(b, 10, 0.34f, 1.04f), new Vector3(0, 0.5f, 0), Grass, new Vector3(0.55f, 1, 1), new Vector3(0, 0, 90)),
				Prim(b, b.Node("Mesh/Cube").Set("Size", new Vector3(0.2f, 0.3f, 0.02f)), new Vector3(0.2f, 0.15f, 0.305f), Wood)));
			// The base a hair (0.5 mm a side) narrower than the vault, so the vault's widest edge doesn't sit exactly on the
			// base's top edge (an edge four faces shared)
			Kits["Greenhouse"] = Kit("Greenhouse", (b, c) => Join(b,
				Prim(b, b.Node("Mesh/Cube").Set("Size", new Vector3(1, 0.1f, 0.499f)), new Vector3(0, 0.05f, 0), FloorsNode.White),
				Prim(b, Cyl(b, 12, 0.25f, 1), new Vector3(0, 0.1f, 0), c, new Vector3(1.2f, 1, 1), new Vector3(0, 0, 90))));

			Kits["Log"] = Kit("Log", (b, c) => Prim(b, Cyl(b, 7, 0.15f, 1.6f), new Vector3(0, 0.13f, 0), c, Vector3.one, new Vector3(0, 0, 90)));

			List<(string, GeometryGraph)> biomes = new List<(string, GeometryGraph)>
			{
				("Forest", Save("Forest", Forest)),
				("Grassland", Save("Grassland", Grassland)),
				("Meadow", Save("Meadow", Meadow)),
				("Scrub", Save("Scrub", Scrub)),
				("Orchard", Save("Orchard", Orchard)),
				("Farmland", Save("Farmland", Farmland)),
				("Marsh", Save("Marsh", Marsh)),
				("Beach", Save("Beach", Beach)),
				("Mountain", Save("Mountain", Mountain)),
				("Tundra", Save("Tundra", Tundra)),
				("Ice", Save("Ice", Ice)),
				("Waters", Save("Waters", Waters)),
			};
			List<(string, GeometryGraph)> places = Settlements();
			// The settlements first: their paths and plots, joined, are the ground every biome keeps its plants off
			return Save("Landscape", b =>
			{
				// Where each place stands: the Landscape graph's own inputs, wired to the places and the trails between them
				// (defaults: the map's sites, where the terrain made each place's ground)
				Dictionary<string, Vector2> sites = new Dictionary<string, Vector2>
				{
					["City"] = LandscapeMap.CityCentre, ["Town"] = LandscapeMap.TownCentre, ["Village"] = LandscapeMap.VillageCentre,
					["Ruins"] = LandscapeMap.RuinsSite, ["Stewardship"] = LandscapeMap.StewardshipSite,
				};
				foreach ((string place, Vector2 at) in sites)
				{
					b.Parameter(place + " Centre", ValueKind.Vector, new Vector3(at.x, 0, at.y), tooltip: $"Where the {place.ToLowerInvariant()} stands (map metres)");
				}
				GraphBuilder.NodeRef[] settled = places.Select(x => b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", x.Item2).FromInput(x.Item1 + " Centre", "Centre").Label(x.Item1))
					.ToArray();

				// Trails joining the places, each a gentle curve through a waypoint (round the south of the lake to the village)
				GraphBuilder.NodeRef Trail(string from, string to, Vector3 via) => b.Node("Curve/Quadratic Bezier").Set("Resolution", 32).Set("Middle", via)
					.FromInput(from + " Centre", "Start").FromInput(to + " Centre", "End").Label($"{from} to {to}");
				GraphBuilder.NodeRef trails = Join(b,
					Trail("City", "Town", new Vector3(670, 0, 380)),
					Trail("City", "Village", new Vector3(240, 0, 270)),
					Trail("City", "Stewardship", new Vector3(430, 0, 480)),
					Trail("Town", "Ruins", new Vector3(810, 0, 560))).Label("Trails");
				GraphBuilder.NodeRef trailDecks = b.Node("Geometry/Named Object").Set("Name", "Trails")
					.From(b.Node("Town/Way").Setting("Union", false).Set("Width", 2.6f).Set("Deck Height", 0.08f).Set("Colliders", false).From(trails, "Geometry", "Curve"), "Mesh", "Geometry");

				GraphBuilder.NodeRef keepClear = b.Node("Geometry/Join Geometry").Label("Keep clear: paths and plots");
				for (int i = 0; i < settled.Length; i++)
				{
					keepClear.From(settled[i], "Keep Clear", "Geometry " + (i + 1));
				}
				keepClear.From(trails, "Geometry", "Geometry " + (settled.Length + 1));
				// Every wild biome grows in the scope of Keep Clear (its Cells read it there rather than through an input) and the Trails
				GraphBuilder.NodeRef[] wild = biomes.Select(x => b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", x.Item2).Label(x.Item1)).ToArray();
				GraphBuilder.NodeRef wilds = Scoped(b, "Trails", trails, "Geometry", Scoped(b, "Keep Clear", keepClear, "Geometry", Join(b, wild).Label("The wild"), "Geometry"), "Geometry");
				b.Output(Join(b, settled.Append(wilds).Append(trailDecks).ToArray()));
			});
		}

		// ---- the biomes

		/// The landscape renderer's material slots (LandscapeBuilder sets them): plain, Lague-dappled plants, earthen
		/// stucco. Set Material picks one for a surface.
		public const int PlainMaterial = 0, PlantsMaterial = 1, EarthMaterial = 2;

		/// geometry, made in the scope of a geometry context value: name set to value for everything that makes it. Its
		/// readers depend only on its footprint in plan (keep-clear zones, trails), so kept results stay valid while that is
		/// unchanged (GroupResultCache)
		private static GraphBuilder.NodeRef Scoped(GraphBuilder b, string name, GraphBuilder.NodeRef value, string valuePort, GraphBuilder.NodeRef geometry,
			string geometryPort) =>
			b.Node("Group/Set Context").Set("Name", name).Setting("Type", "Geometry").Setting("Dependency", GroupResultCache.Footprint)
				.From(value, valuePort, "Value").From(geometry, geometryPort, "Geometry")
				.Label(name + " (in scope)");

		/// Points: a node and which of its outputs carries them ("Points", "Selection", "Inverted", "Trees"...)
		private readonly struct Pts
		{
			public readonly GraphBuilder.NodeRef Node;
			public readonly string Port;

			public Pts(GraphBuilder.NodeRef node, string port)
			{
				Node = node;
				Port = port;
			}
		}

		/// Kerr seeding grows the woods from a few first trees into stands; conifers up high, a mix below. The two
		/// oldest trees with room between them become the forest's heroes: giant elders in autumn colour, each in a
		/// clearing of its own
		private static void Forest(GraphBuilder b)
		{
			Pts cells = Cells(b, "Forest", 3.2f, 0.9f, 11);
			GraphBuilder.NodeRef gentle = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 34f).From(Attr(b, "slope"), "Attribute", "A");
			GraphBuilder.NodeRef kerr = b.Node("Terrain/Kerr Seeding").From(cells.Node, cells.Port, "Cells").From(gentle, "Result", "Can Grow")
				.Set("Initial Trees", 14).Set("Seed Radius", 8f).Set("Seed Strength", 0.12f).Set("Decay", 0.15f).Set("Target Cover", 0.55f).Set("Seed", 3).Label("Kerr seeding");
			// The elders: old trees, away from the map's edge and near a trail (the landscape gives the trails as context)
			GraphBuilder.NodeRef trails = b.Node("Group/Get Context").Set("Name", "Trails").Setting("Type", "Geometry").Label("Trails (from the landscape)");
			GraphBuilder.NodeRef score = b.Node("Point/Hero Score").From(kerr, "Trees", "Points").From(Attr(b, "age"), "Attribute", "Score").Set("Edge Distance", 80f)
				.From(trails, "Value", "Paths").Set("Path Distance", 60f).Label("Elder score: old, inland, near a trail");
			GraphBuilder.NodeRef picked = b.Node("Point/Pick Heroes").From(score, "Points", "Points").From(score, "Score", "Score").Set("Count", 2).Set("Spacing", 180f).Label("The elders");
			Pts heroes = new Pts(picked, "Heroes");
			// A clearing round each hero: no other tree within 12 m
			GraphBuilder.NodeRef near = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Points").From(picked, "Heroes", "Target");
			GraphBuilder.NodeRef crowding = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 12f).From(near, "Distance", "A");
			GraphBuilder.NodeRef cleared = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(picked, "Rest", "Geometry").From(crowding, "Result", "Selection").Label("Clearings");
			// One species to a wood: each Voronoi region draws its own, conifers up high, broadleaves below
			(Pts high, Pts low) = Split(b, new Pts(cleared, "Geometry"), "height", 58);
			(Pts points, string species)[] conifers = Mix(b, high, true, 5, "Pine", "Spruce", "Larch");
			(Pts points, string species)[] broadleaves = Mix(b, low, true, 6, "Oak", "Maple", "Birch", "Beech", "Poplar");
			GraphBuilder.NodeRef ageSize = b.Node("Utility/Map Range").Set("To Min", 0.65f).Set("To Max", 1.2f).From(Attr(b, "age"), "Attribute", "Value");
			b.Output(Join(b,
				Join(b, conifers.Select((x, i) => PlaceTree(b, x.points, x.species, 7, 11, 21 + i, ageSize)).ToArray()).Label("Conifer woods"),
				Join(b, broadleaves.Select((x, i) => PlaceTree(b, x.points, x.species, x.species == "Poplar" ? 9 : 7, x.species == "Poplar" ? 13 : 10, 31 + i, ageSize)).ToArray())
					.Label("Broadleaf woods"),
				PlaceTree(b, heroes, "Oak", 20, 22, 26, null, Autumn).Label("Hero: the elder oaks"),
				Understorey(b)));
		}

		/// Open grass: tufts, a few bushes and lone trees
		private static void Grassland(GraphBuilder b) => b.Output(Join(b,
			Place(b, Keep(b, Cells(b, "Grassland", 2.4f, 1, 31), 0.35f, 1), "Tuft", Grass, 0.5f, 0.9f, 32),
			Place(b, Keep(b, Cells(b, "Grassland", 12, 1, 33), 0.4f, 2), "Bush", Shrub, 1, 2, 34),
			PlaceWild(b, Keep(b, Cells(b, "Grassland", 5, 1, 37), 0.3f, 4), "Tussock", 0.5f, 0.9f, 38),
			MixedTrees(b, Keep(b, Cells(b, "Grassland", 28, 1, 35), 0.35f, 3), 7, 10, 36, "Cypress", "Umbrella Pine")));

		/// Meadow: grass and flowers, kept, with a boundary tree here and there
		private static void Meadow(GraphBuilder b)
		{
			Pts plants = Keep(b, Cells(b, "Meadow", 1.6f, 1, 41), 0.5f, 4);
			(Pts flowers, Pts grass) = Chance(b, plants, 0.4f, 6);
			(Pts yellow, Pts others) = Chance(b, flowers, 0.4f, 7);
			(Pts white, Pts purple) = Chance(b, others, 0.5f, 8);
			b.Output(Join(b,
				Place(b, grass, "Tuft", Grass, 0.45f, 0.8f, 42),
				Place(b, yellow, "Flower", Flowers[0], 0.6f, 0.9f, 43),
				Place(b, white, "Flower", Flowers[1], 0.6f, 0.9f, 44),
				Place(b, purple, "Flower", Flowers[2], 0.6f, 0.9f, 45),
				MixedTrees(b, Keep(b, Cells(b, "Meadow", 24, 1, 46), 0.25f, 9), 7, 10, 47, "Maple", "Oak", "Beech", "Jacaranda")));
		}

		/// Scrub: bushes in thickets (Kerr seeding again, tight), rocks between
		private static void Scrub(GraphBuilder b)
		{
			GraphBuilder.NodeRef gentle = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 36f).From(Attr(b, "slope"), "Attribute", "A");
			Pts cells = Cells(b, "Scrub", 2.2f, 0.9f, 51);
			GraphBuilder.NodeRef thickets = b.Node("Terrain/Kerr Seeding").From(cells.Node, cells.Port, "Cells").From(gentle, "Result", "Can Grow")
				.Set("Initial Trees", 30).Set("Seed Radius", 4f).Set("Seed Strength", 0.2f).Set("Decay", 0.3f).Set("Target Cover", 0.3f).Set("Seed", 5);
			b.Output(Join(b,
				Place(b, new Pts(thickets, "Trees"), "Bush", Olive, 1, 2.2f, 52),
				Place(b, Keep(b, Cells(b, "Scrub", 9, 1, 53), 0.3f, 10), "Rock", Stone, 0.6f, 1.6f, 54),
				PlaceTree(b, Keep(b, Cells(b, "Scrub", 26, 1, 55), 0.4f, 11), "Acacia", 6, 8, 56)));
		}

		/// An orchard planted in rows, gone a little wild: some trees gone, grass under the rest
		/// An orchard planted in rows, gone a little wild: one fruit to an orchard (apples, oranges, lemons or plums,
		/// by Voronoi region), some trees gone, grass under the rest
		private static void Orchard(GraphBuilder b)
		{
			Pts trees = Keep(b, Cells(b, "Orchard", 6, 0, 61), 0.8f, 11);
			(Pts applesOrOranges, Pts lemonsOrPlums) = RegionChance(b, trees, 0.5f, 65);
			(Pts apples, Pts oranges) = RegionChance(b, applesOrOranges, 0.5f, 66);
			(Pts lemons, Pts plums) = RegionChance(b, lemonsOrPlums, 0.5f, 67);
			b.Output(Join(b,
				PlaceTree(b, apples, "Fruit Tree", 3.6f, 4.6f, 62, fruit: TreeNode.AppleRed).Label("Apples"),
				PlaceTree(b, oranges, "Fruit Tree", 3.6f, 4.6f, 68, fruit: new Color(0.95f, 0.55f, 0.10f)).Label("Oranges"),
				PlaceTree(b, lemons, "Fruit Tree", 3.6f, 4.6f, 69, fruit: new Color(0.95f, 0.86f, 0.22f)).Label("Lemons"),
				PlaceTree(b, plums, "Fruit Tree", 3.6f, 4.6f, 70, fruit: new Color(0.42f, 0.18f, 0.44f)).Label("Plums"),
				Place(b, Keep(b, Cells(b, "Orchard", 2.5f, 1, 63), 0.3f, 12), "Tuft", Grass, 0.4f, 0.7f, 64)));
		}

		/// Fields, a patchwork: each Voronoi region's crop and row direction come from LandscapeMap.Field (the terrain
		/// shader draws the same fields' soil and rows); wheat, greens and lavender planted along the rows, ploughed and
		/// fallow fields left to the ground's colours; a barn or a greenhouse on each field
		private static void Farmland(GraphBuilder b)
		{
			Pts cells = Cells(b, "Farmland", 0.9f, 0, 121);
			GraphBuilder.NodeRef byX = b.Node("Utility/Compare").Setting("Operation", "Equal").Set("B", 1f).From(Attr(b, "rows along x"), "Attribute", "A");
			GraphBuilder.NodeRef direction = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(cells.Node, cells.Port, "Geometry").From(byX, "Result", "Selection");
			(Pts alongX, Pts alongZ) = (new Pts(direction, "Selection"), new Pts(direction, "Inverted"));
			Pts Rows(Pts points, string axis)
			{
				GraphBuilder.NodeRef position = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
				GraphBuilder.NodeRef across = b.Node("Utility/Math").Setting("Operation", "Divide").From(position, axis, "A").Set("B", LandscapeMap.RowSpacing);
				GraphBuilder.NodeRef phase = b.Node("Utility/Math").Setting("Operation", "Fraction").From(across, "Value", "A");
				GraphBuilder.NodeRef inRow = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 0.5f).From(phase, "Value", "A");
				GraphBuilder.NodeRef rows = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(points.Node, points.Port, "Geometry").From(inRow, "Result", "Selection")
					.Label("Rows along " + (axis == "Z" ? "x" : "z"));
				return new Pts(rows, "Selection");
			}

			Pts rowsX = Rows(alongX, "Z");
			Pts rowsZ = Rows(alongZ, "X");
			Pts planted = new Pts(b.Node("Geometry/Join Geometry").From(rowsX.Node, rowsX.Port, "Geometry 1").From(rowsZ.Node, rowsZ.Port, "Geometry 2"), "Geometry");
			Pts Crop(LandscapeMap.Crop crop)
			{
				GraphBuilder.NodeRef test = b.Node("Utility/Compare").Setting("Operation", "Equal").Set("B", (float)(int)crop).From(Attr(b, "crop"), "Attribute", "A");
				return new Pts(b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(planted.Node, planted.Port, "Geometry").From(test, "Result", "Selection")
					.Label(crop.ToString()), "Selection");
			}

			Pts wheat = Crop(LandscapeMap.Crop.Wheat);
			Pts greens = Crop(LandscapeMap.Crop.Greens);
			Pts lavender = Crop(LandscapeMap.Crop.Lavender);
			GraphBuilder.NodeRef crops = Join(b,
				PlaceWild(b, Crop(LandscapeMap.Crop.Pumpkins), "Pumpkin", 0.5f, 0.75f, 136),
				PlaceWild(b, Crop(LandscapeMap.Crop.Sunflowers), "Sunflower", 1.6f, 2.2f, 137),
				PlaceWild(b, Crop(LandscapeMap.Crop.Kale), "Kale", 0.4f, 0.6f, 138),
				PlaceWild(b, Crop(LandscapeMap.Crop.Tomatoes), "Tomato", 0.9f, 1.2f, 139)).Label("More crops");

			// A building to each field, well apart
			GraphBuilder.NodeRef farms = b.Node("Point/Pick Heroes").Set("Count", 40).Set("Spacing", 55f).From(cells.Node, cells.Port, "Points")
				.From(b.Node("Input/Random Value").Set("Seed", 127), "Value", "Score").Label("A building to a field");
			// A plot at each farm point (a 24 x 16 m face, turned at random), built on by the homes agent's graphs
			GraphBuilder.NodeRef square = b.Node("Mesh/Grid").Set("Size X", 24f).Set("Size Y", 16f).Set("Vertices X", 2).Set("Vertices Y", 2).Label("A farm plot");
			GraphBuilder.NodeRef turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(0, 360, 0)).Set("Seed", 129);
			GraphBuilder.NodeRef plots = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(farms, "Heroes", "Points").From(square, "Mesh", "Instance")
				.From(turn, "Value", "Rotation"), "Instances", "Geometry").Label("Farm plots");
			(Pts, Pts) Plots(Pts from, float share, int seed)
			{
				GraphBuilder.NodeRef pick = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", share).Set("Seed", seed);
				GraphBuilder.NodeRef node = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(from.Node, from.Port, "Geometry").From(pick, "Value", "Selection");
				return (new Pts(node, "Selection"), new Pts(node, "Inverted"));
			}

			(Pts barnPlots, Pts otherPlots) = Plots(new Pts(plots, "Geometry"), 0.4f, 128);
			(Pts glassPlots, Pts smallPlots) = Plots(otherPlots, 0.5f, 130);
			(Pts siloPlots, Pts shedPlots) = Plots(smallPlots, 0.5f, 131);
			GraphBuilder.NodeRef Farm(Pts where, string name) => b.Node("Group/For Each Region").Set("Graph", LodGraphs.BuildingWithLevels(HomesGraphs.Load(name)))
				.From(where.Node, where.Port, "Regions").Label(name + "s");
			b.Output(Join(b,
				Place(b, wheat, "Tuft", new Color(0.86f, 0.72f, 0.32f), 0.8f, 1.1f, 131),
				Place(b, greens, "Bush", new Color(0.32f, 0.56f, 0.30f), 0.35f, 0.5f, 132),
				Place(b, lavender, "Bush", new Color(0.56f, 0.44f, 0.74f), 0.5f, 0.7f, 133, null, 0.8f),
				Farm(barnPlots, "Barn"), Farm(glassPlots, "Greenhouse"), Farm(siloPlots, "Silo"), Farm(shedPlots, "Shed"),
				crops));
		}

		/// Under the woods: ferns, stumps, mossy logs and mossy rocks (the props' wild kits)
		private static GraphBuilder.NodeRef Understorey(GraphBuilder b)
		{
			Pts floor = Keep(b, Cells(b, "Forest", 5, 1, 27), 0.35f, 28);
			(Pts ferns, Pts rest) = Chance(b, floor, 0.5f, 29);
			(Pts stumps, Pts other) = Chance(b, rest, 0.3f, 30);
			(Pts logs, Pts rocks) = Chance(b, other, 0.45f, 31);
			return Join(b,
				PlaceWild(b, ferns, "Fern", 0.6f, 1.1f, 201),
				PlaceWild(b, stumps, "Stump", 0.4f, 0.8f, 202),
				PlaceWild(b, logs, "Mossy Log", 0.35f, 0.55f, 203),
				PlaceWild(b, rocks, "Mossy Rock", 0.5f, 1.4f, 204)).Label("Understorey");
		}

		/// Boats: a few sailboats out on the lake and the sea, sitting on the water's level
		private static void Waters(GraphBuilder b)
		{
			GraphBuilder.NodeRef Afloat(string biome, float spacing, float share, float level, int seed)
			{
				Pts cells = Keep(b, Cells(b, biome, spacing, 1, seed), share, seed + 1);
				GraphBuilder.NodeRef xz = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
				GraphBuilder.NodeRef onWater = b.Node("Utility/Combine XYZ").From(xz, "X", "X").Set("Y", level).From(xz, "Z", "Z");
				GraphBuilder.NodeRef floated = b.Node("Geometry/Set Position").From(cells.Node, cells.Port, "Geometry").From(onWater, "Vector", "Position").Label("On the water");
				return PlaceWild(b, new Pts(floated, "Geometry"), "Sailboat", 1, 1, seed + 2);
			}

			// Boathouses on the lake shore (the lake's hero), their fronts towards the water (a ring at the shore)
			GraphBuilder.NodeRef shore = b.Node("Geometry/Transform").Set("Translation", new Vector3(LandscapeMap.LakeCentre.x, 0, LandscapeMap.LakeCentre.y))
				.From(b.Node("Curve/Curve Circle").Set("Radius", LandscapeMap.LakeRadius).Set("Resolution", 48), "Curve", "Geometry").Label("The lake's edge");
			Pts near = Cells(b, "Marsh, Grassland, Meadow, Scrub, Beach", 6, 1, 147);
			GraphBuilder.NodeRef away = b.Node("Utility/Vector Math").Setting("Operation", "Distance").From(b.Node("Input/Position"), "Position", "A")
				.Set("B", new Vector3(LandscapeMap.LakeCentre.x, 0, LandscapeMap.LakeCentre.y));
			GraphBuilder.NodeRef inBand = b.Node("Utility/Boolean Math").From(b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", LandscapeMap.LakeRadius + 6).From(away, "Value", "A"), "Result", "A")
				.From(b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", LandscapeMap.LakeRadius + 22).From(away, "Value", "A"), "Result", "B");
			GraphBuilder.NodeRef banks = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(near.Node, near.Port, "Geometry").From(inBand, "Result", "Selection").Label("The banks");
			GraphBuilder.NodeRef spots = b.Node("Point/Pick Heroes").Set("Count", 2).Set("Spacing", 120f).From(banks, "Selection", "Points")
				.From(b.Node("Input/Random Value").Set("Seed", 148), "Value", "Score").Label("Hero: the boathouses");
			Vector3 lake = new Vector3(LandscapeMap.LakeCentre.x, LandscapeMap.LakeLevel, LandscapeMap.LakeCentre.y);

			// A waterfall from the mountainside to the lake's north shore
			Vector2 lip = new Vector2(LandscapeMap.LakeCentre.x + 10, LandscapeMap.LakeCentre.y + LandscapeMap.LakeRadius + 38);
			GraphBuilder.NodeRef fall = b.Node("Group/Node Group").Set("Graph", WaterGraph("Waterfall")).Set("Seed", 2)
				.Set("Start", new Vector3(lip.x, LandscapeMap.Height(lip.x, lip.y) + 1, lip.y))
				.Set("End", new Vector3(lip.x, LandscapeMap.LakeLevel, LandscapeMap.LakeCentre.y + LandscapeMap.LakeRadius - 4)).Set("Width", 7f).Label("Waterfall");

			// The lake's hero: a wooded island
			GraphBuilder.NodeRef island = b.Node("Geometry/Transform").Set("Translation", lake + new Vector3(22, 0, 8))
				.From(b.Node("Group/Node Group").Set("Graph", WaterGraph("Island")).Set("Seed", 3).Set("Radius", 16f), "Geometry", "Geometry").Label("Hero: the island");

			// The marsh's hero: a boardwalk out through the reeds on the lake's south-west
			GraphBuilder.NodeRef arc = b.Node("Geometry/Transform").Set("Translation", new Vector3(lake.x, 0, lake.z))
				.From(b.Node("Curve/Trim Curve").Set("Start", 0.56f).Set("End", 0.7f).From(b.Node("Curve/Curve Circle").Set("Radius", LandscapeMap.LakeRadius + 22).Set("Resolution", 64), "Curve", "Curve"),
					"Curve", "Geometry").Label("Through the marsh");
			GraphBuilder.NodeRef boardwalk = b.Node("Group/Node Group").Set("Graph", WaterGraph("Marsh Boardwalk")).Set("Seed", 4).Set("Height", 0.7f)
				.From(OnGround(b, arc, "Geometry", 2, "On the marsh"), "Geometry", "Curve").Label("Hero: the boardwalk");

			// Pebbles and moored boats round the lake's edge
			GraphBuilder.NodeRef edge = b.Node("Geometry/Transform").Set("Translation", new Vector3(lake.x, 0, lake.z))
				.From(b.Node("Curve/Curve Circle").Set("Radius", LandscapeMap.LakeRadius + 1).Set("Resolution", 72), "Curve", "Geometry");
			GraphBuilder.NodeRef pebbles = b.Node("Group/Node Group").Set("Graph", WaterGraph("Shore Pebbles")).Set("Seed", 5)
				.From(OnGround(b, edge, "Geometry", 3, "The lake's edge on the ground"), "Geometry", "Curve").Label("Shore pebbles");
			GraphBuilder.NodeRef moorings = b.Node("Geometry/Transform").Set("Translation", lake)
				.From(b.Node("Curve/Trim Curve").Set("Start", 0.05f).Set("End", 0.3f).From(b.Node("Curve/Curve Circle").Set("Radius", LandscapeMap.LakeRadius - 12).Set("Resolution", 48), "Curve", "Curve"),
					"Curve", "Geometry");
			GraphBuilder.NodeRef boats = b.Node("Group/Node Group").Set("Graph", WaterGraph("Moored Boats")).Set("Seed", 6).Set("Offset", 0f).Set("Spacing", 14f)
				.From(moorings, "Geometry", "Curve").Label("Moored boats");

			// Jetties out from the beach into the sea (running south)
			Pts beach = Keep(b, Cells(b, "Beach", 30, 1, 150), 1, 151);
			GraphBuilder.NodeRef jettySpots = b.Node("Point/Pick Heroes").Set("Count", 3).Set("Spacing", 180f).From(beach.Node, beach.Port, "Points")
				.From(b.Node("Input/Random Value").Set("Seed", 152), "Value", "Score").Label("Jetties");
			GraphBuilder.NodeRef xz = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			GraphBuilder.NodeRef atSea = b.Node("Geometry/Set Position").From(jettySpots, "Heroes", "Geometry")
				.From(b.Node("Utility/Combine XYZ").From(xz, "X", "X").Set("Y", LandscapeMap.SeaLevel).From(xz, "Z", "Z"), "Vector", "Position");
			GraphBuilder.NodeRef jetties = b.Node("Point/Instance on Points").From(atSea, "Geometry", "Points").Set("Rotation", new Vector3(0, 180, 0))
				.From(b.Node("Group/Node Group").Set("Graph", WaterGraph("Jetty")).Set("Seed", 7).Set("Length", 16f).Label("Jetty"), "Geometry", "Instance").Label("Jetties");

			b.Output(Join(b, Afloat("Lake", 70, 0.3f, LandscapeMap.LakeLevel, 141), Afloat("Sea", 120, 0.12f, LandscapeMap.SeaLevel, 144),
				Civic(b, PlotsAt(b, spots, "Heroes", 9.5f, 21, 149, "Boathouse plots"), "Geometry", "Boathouse", shore).Label("Boathouses"),
				fall, island, boardwalk, pebbles, boats, jetties));
		}

		/// Reed beds in clumps round the lake, a few willow-like trees
		private static void Marsh(GraphBuilder b)
		{
			Pts cells = Cells(b, "Marsh", 1.4f, 0.9f, 71);
			GraphBuilder.NodeRef beds = b.Node("Terrain/Kerr Seeding").From(cells.Node, cells.Port, "Cells")
				.Set("Initial Trees", 20).Set("Seed Radius", 3f).Set("Seed Strength", 0.2f).Set("Decay", 0.2f).Set("Target Cover", 0.45f).Set("Seed", 7);
			b.Output(Join(b,
				PlaceWild(b, new Pts(beds, "Trees"), "Reeds", 1f, 1.8f, 72),
				PlaceTree(b, Keep(b, Cells(b, "Marsh", 18, 1, 73), 0.3f, 13), "Willow", 6, 8, 74)));
		}

		/// Dune grass, driftwood and rocks along the shore
		private static void Beach(GraphBuilder b) => b.Output(Join(b,
			Place(b, Keep(b, Cells(b, "Beach", 3, 1, 81), 0.14f, 14), "Tuft", DryGrass, 0.4f, 0.8f, 82),
			Place(b, Keep(b, Cells(b, "Beach", 20, 1, 83), 0.18f, 15), "Log", Driftwood, 1, 2, 84),
			Place(b, Keep(b, Cells(b, "Beach", 14, 1, 85), 0.2f, 16), "Rock", Stone, 0.6f, 1.4f, 86),
			PlaceTree(b, Keep(b, Cells(b, "Beach", 16, 1, 87), 0.4f, 17), "Palm", 7, 10, 88).Label("Palms")));

		/// Boulders on the rock, dwarf conifers where it's gentle enough
		private static void Mountain(GraphBuilder b)
		{
			(Pts gentle, _) = Split(b, Cells(b, "Mountain", 10, 1, 93), "slope", 30, true);
			(Pts flat, _) = Split(b, Cells(b, "Mountain", 12, 1, 95), "slope", 14, true);
			GraphBuilder.NodeRef summit = b.Node("Point/Pick Heroes").Set("Count", 1).Set("Spacing", 200f).From(flat.Node, flat.Port, "Points").From(Attr(b, "height"), "Attribute", "Score")
				.Label("Hero: the highest gentle ground");
			GraphBuilder.NodeRef lookouts = b.Node("Point/Pick Heroes").Set("Count", 2).Set("Spacing", 180f).From(summit, "Rest", "Points").From(Attr(b, "height"), "Attribute", "Score")
				.Label("Two lookouts");
			b.Output(Join(b,
				Civic(b, PlotsAt(b, summit, "Heroes", 14, 16, 96, "Observatory plot"), "Geometry", "Observatory").Label("Hero: the observatory"),
				Civic(b, PlotsAt(b, lookouts, "Heroes", 11, 11, 97, "Lookout plots"), "Geometry", "Lookout"),
				PlaceWild(b, Keep(b, Cells(b, "Mountain", 6, 1, 91), 0.5f, 17), "Rock", 1, 3.5f, 92),
				MixedTrees(b, Keep(b, gentle, 0.35f, 18), 3, 5, 94, "Pine", "Larch")));
		}

		/// Low shrubs and lichened rocks
		private static void Tundra(GraphBuilder b) => b.Output(Join(b,
			Place(b, Keep(b, Cells(b, "Tundra", 3.5f, 1, 101), 0.4f, 19), "Bush", Olive, 0.5f, 1, 102, null, 0.5f),
			Place(b, Keep(b, Cells(b, "Tundra", 10, 1, 103), 0.3f, 20), "Rock", Lichen, 0.8f, 2, 104)));

		/// Ice: blue-white boulders in the snow
		private static void Ice(GraphBuilder b) => b.Output(Place(b, Keep(b, Cells(b, "Ice", 12, 1, 111), 0.25f, 21), "Rock", IceBlue, 1.5f, 4, 112), "Instances");

		// ---- building blocks

		/// A biome's ground as points, kept clear of the settlements' paths and plots (the graph's Keep Clear input,
		/// declared with the first call)
		private static Pts Cells(GraphBuilder b, string biomes, float spacing, float jitter, int seed)
		{
			GraphBuilder.NodeRef cells = b.Node("Terrain/Biome Cells").Set("Biomes", biomes).Set("Spacing", spacing).Set("Jitter", jitter).Set("Seed", seed).Label(biomes + " ground");
			return new Pts(b.Node("Region/Footprint Exclusion").Set("Margin", KeepClearMargin).From(cells, "Points", "Geometry")
				.From(b.Node("Group/Get Context").Set("Name", "Keep Clear").Setting("Type", "Geometry").Label("Keep clear (from the landscape)"), "Value", "Footprint")
				.Label("Off paths and plots"), "Geometry");
		}

		/// Points split by Voronoi region: whole regions go one way or the other (share of them picked)
		private static (Pts, Pts) RegionChance(GraphBuilder b, Pts points, float share, int seed)
		{
			GraphBuilder.NodeRef pick = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", share).Set("Seed", seed).From(Attr(b, "region"), "Attribute", "ID");
			GraphBuilder.NodeRef node = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(points.Node, points.Port, "Geometry").From(pick, "Value", "Selection");
			return (new Pts(node, "Selection"), new Pts(node, "Inverted"));
		}

		/// How many individuals (seeds) of each species a stand draws from: fewer repeats, at a prototype each
		private const int TreeVariants = 5;

		/// A tree species on the points (TreeVariants seeds of it), sized like Place; colour: the species' own
		/// unless given
		private static GraphBuilder.NodeRef PlaceTree(GraphBuilder b, Pts points, string species, float min, float max, int seed,
			GraphBuilder.NodeRef? sizeFactor = null, Color? colour = null, Color? fruit = null)
		{
			GraphBuilder.NodeRef Variant(Pts p, int treeSeed)
			{
				GraphBuilder.NodeRef shape = b.Node("Group/Node Group").Set("Graph", Trees[species]).Set("Seed", treeSeed).Label(species);
				if (colour.HasValue)
				{
					shape.Set("Colour", colour.Value);
				}
				if (fruit.HasValue)
				{
					shape.Set("Fruit Colour", fruit.Value);
				}
				return Stand(b, p, Dapple(b, shape, PlantsMaterial), min, max, seed + treeSeed, sizeFactor, 1);
			}

			// TreeVariants individuals of the species (each its own seed, so its own shape), the points shared evenly
			GraphBuilder.NodeRef[] variants = new GraphBuilder.NodeRef[TreeVariants];
			Pts rest = points;
			for (int i = 0; i < TreeVariants - 1; i++)
			{
				(Pts mine, Pts others) = Chance(b, rest, 1f / (TreeVariants - i), seed + 500 + i);
				variants[i] = Variant(mine, i + 1);
				rest = others;
			}

			variants[TreeVariants - 1] = Variant(rest, TreeVariants);
			return Join(b, variants);
		}

		/// The points shared evenly among species, tree by tree or (byRegion) a whole Voronoi region to each
		private static (Pts points, string species)[] Mix(GraphBuilder b, Pts points, bool byRegion, int seed, params string[] species)
		{
			(Pts, string)[] mix = new (Pts, string)[species.Length];
			Pts rest = points;
			for (int i = 0; i < species.Length - 1; i++)
			{
				float share = 1f / (species.Length - i);
				(Pts mine, Pts others) = byRegion ? RegionChance(b, rest, share, seed * 31 + i) : Chance(b, rest, share, seed * 31 + i);
				mix[i] = (mine, species[i]);
				rest = others;
			}

			mix[species.Length - 1] = (rest, species[species.Length - 1]);
			return mix;
		}

		/// Lone trees of several species, mixed tree by tree
		private static GraphBuilder.NodeRef MixedTrees(GraphBuilder b, Pts points, float min, float max, int seed, params string[] species) =>
			Join(b, Mix(b, points, false, seed, species).Select((x, i) => PlaceTree(b, x.points, x.species, min, max, seed + 100 * i)).ToArray());

		private static GraphBuilder.NodeRef Attr(GraphBuilder b, string name) => b.Node("Input/Named Attribute").Set("Name", name);

		/// The points a random share keeps
		private static Pts Keep(GraphBuilder b, Pts points, float share, int seed) => Chance(b, points, share, seed).Item1;

		/// Points split by chance: (the share picked, the rest)
		private static (Pts, Pts) Chance(GraphBuilder b, Pts points, float share, int seed)
		{
			GraphBuilder.NodeRef pick = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", share).Set("Seed", seed);
			GraphBuilder.NodeRef node = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(points.Node, points.Port, "Geometry").From(pick, "Value", "Selection");
			return (new Pts(node, "Selection"), new Pts(node, "Inverted"));
		}

		/// Points split by an attribute against a value: (above, below), or (below, above) when belowFirst
		private static (Pts, Pts) Split(GraphBuilder b, Pts points, string attribute, float value, bool belowFirst = false)
		{
			GraphBuilder.NodeRef test = b.Node("Utility/Compare").Setting("Operation", belowFirst ? "Less Than" : "Greater Than").Set("B", value).From(Attr(b, attribute), "Attribute", "A");
			GraphBuilder.NodeRef node = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(points.Node, points.Port, "Geometry").From(test, "Result", "Selection");
			return (new Pts(node, "Selection"), new Pts(node, "Inverted"));
		}

		/// A plant graph placed on the points: sized by a random height in [min, max] (times sizeFactor's "Result",
		/// when given), turned at random about the vertical; flatten squashes it (tundra shrubs)
		private static GraphBuilder.NodeRef Place(GraphBuilder b, Pts points, string kit, Color colour, float min, float max, int seed,
			GraphBuilder.NodeRef? sizeFactor = null, float flatten = 1)
		{
			GraphBuilder.NodeRef shape = b.Node("Group/Node Group").Set("Graph", Kits[kit]).Set("Colour", colour).Label(kit);
			int slot = kit == "Greenhouse" ? PlainMaterial : kit == "Barn" ? EarthMaterial : PlantsMaterial;
			return Stand(b, points, Dapple(b, shape, slot), min, max, seed, sizeFactor, flatten);
		}

		/// A shape on a material slot (Set Material), its "Geometry" out
		public static GraphBuilder.NodeRef Dapple(GraphBuilder b, GraphBuilder.NodeRef shape, int slot) =>
			b.Node("Mesh/Set Material").Set("Material Index", slot).From(shape, "Geometry", "Geometry");

		/// One of the props' graphs (PropGraphs: wild plants at unit height, props at real size) on the points: two seeds
		/// of it, half each, sized from min to max and turned at random
		private static GraphBuilder.NodeRef PlaceWild(GraphBuilder b, Pts points, string name, float min, float max, int seed)
		{
			(Pts first, Pts second) = Chance(b, points, 0.5f, seed + 500);
			GraphBuilder.NodeRef Variant(Pts p, int variant) =>
				Stand(b, p, b.Node("Group/Node Group").Set("Graph", PropGraphs.Load(name)).Set("Seed", variant).Label(name), min, max, seed + variant, null, 1);
			return Join(b, Variant(first, 1), Variant(second, 2)).Label(name);
		}

		/// A plot at each point: a width x depth face (a region for For Each Region), turned at random
		public static GraphBuilder.NodeRef PlotsAt(GraphBuilder b, GraphBuilder.NodeRef points, string port, float width, float depth, int seed, string label)
		{
			GraphBuilder.NodeRef face = b.Node("Mesh/Grid").Set("Size X", width).Set("Size Y", depth).Set("Vertices X", 2).Set("Vertices Y", 2).Label(label);
			GraphBuilder.NodeRef turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(0, 360, 0)).Set("Seed", seed);
			return b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(points, port, "Points").From(face, "Mesh", "Instance")
				.From(turn, "Value", "Rotation"), "Instances", "Geometry").Label(label);
		}

		/// One of the civic agent's building graphs (CivicGraphs) on each region, made if it isn't saved yet; paths, when
		/// given, are what its front faces
		public static GraphBuilder.NodeRef Civic(GraphBuilder b, GraphBuilder.NodeRef regions, string port, string name, GraphBuilder.NodeRef? paths = null,
			string pathsPort = "Geometry")
		{
			GeometryGraph graph = CivicGraphs.Load(name);
			if (graph == null)
			{
				CivicGraphs.CreateAll();
				graph = CivicGraphs.Load(name) ?? throw new Exception($"No civic graph {name}");
			}

			graph = LodGraphs.BuildingWithLevels(graph);

			GraphBuilder.NodeRef node = b.Node("Group/For Each Region").Set("Graph", graph).From(regions, port, "Regions").Label(name);
			if (paths.HasValue)
			{
				node.From(paths.Value, pathsPort, "Paths");
			}
			return node;
		}

		/// One of the content agent's graphs (CityGraphs, WaterGraphs), made if it isn't saved yet
		public static GeometryGraph CityGraph(string name)
		{
			GeometryGraph graph = CityGraphs.Load(name);
			if (graph != null)
			{
				return graph;
			}
			CityGraphs.CreateAll();
			return CityGraphs.Load(name) ?? throw new Exception($"No city graph {name}");
		}

		public static GeometryGraph WaterGraph(string name)
		{
			GeometryGraph graph = WaterGraphs.Load(name);
			if (graph != null)
			{
				return graph;
			}
			WaterGraphs.CreateAll();
			return WaterGraphs.Load(name) ?? throw new Exception($"No water graph {name}");
		}

		/// A curve laid on the ground: resampled every step metres and each point dropped onto the scene's colliders
		/// (the terrain), so what's swept along it (track, lanes, boardwalks) follows the ground
		public static GraphBuilder.NodeRef OnGround(GraphBuilder b, GraphBuilder.NodeRef curve, string port, float step, string label)
		{
			GraphBuilder.NodeRef points = b.Node("Curve/Resample Curve").Setting("Mode", "Length").Set("Length", step).From(curve, port, "Curve");
			GraphBuilder.NodeRef above = b.Node("Utility/Vector Math").Set("B", new Vector3(0, 300, 0)).From(b.Node("Input/Position"), "Position", "A");
			GraphBuilder.NodeRef cast = b.Node("Sample/Physics Raycast").Set("Ray Length", 600f).From(above, "Vector", "Source Position");
			return b.Node("Geometry/Set Position").From(points, "Curve", "Geometry").From(cast, "Hit Position", "Position").Label(label);
		}

		/// A graph instanced on points (as they are: their own rotation, no scaling), named for the graph
		public static GraphBuilder.NodeRef Copies(GraphBuilder b, GraphBuilder.NodeRef points, string port, GeometryGraph graph, string label, int seed = 1) =>
			b.Node("Point/Instance on Points").From(points, port, "Points")
				.From(b.Node("Group/Node Group").Set("Graph", graph).Set("Seed", seed).Label(graph.name), "Geometry", "Instance").Label(label);

		/// A prop on points that face their way (Along Way's): its own size, turned by the points' rotation
		public static GraphBuilder.NodeRef PlaceAlong(GraphBuilder b, GraphBuilder.NodeRef points, string port, string name, int seed = 1) =>
			b.Node("Point/Instance on Points").From(points, port, "Points")
				.From(b.Node("Group/Node Group").Set("Graph", PropGraphs.Load(name)).Set("Seed", seed).Label(name), "Geometry", "Instance").Label(name);

		/// A shape (a Node Group's Geometry) instanced on the points, sized and turned as Place describes
		private static GraphBuilder.NodeRef Stand(GraphBuilder b, Pts points, GraphBuilder.NodeRef shape, float min, float max, int seed,
			GraphBuilder.NodeRef? sizeFactor, float flatten)
		{
			GraphBuilder.NodeRef height = b.Node("Input/Random Value").Set("Min", min).Set("Max", max).Set("Seed", seed);
			if (sizeFactor.HasValue)
			{
				height = b.Node("Utility/Math").Setting("Operation", "Multiply").From(height, "Value", "A").From(sizeFactor.Value, "Result", "B");
			}
			GraphBuilder.NodeRef squash = b.Node("Utility/Math").Setting("Operation", "Multiply").From(height, "Value", "A").Set("B", flatten);
			GraphBuilder.NodeRef scale = b.Node("Utility/Combine XYZ").From(height, "Value", "X").From(squash, "Value", "Y").From(height, "Value", "Z");
			GraphBuilder.NodeRef turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(0, 360, 0)).Set("Seed", seed + 1000);
			return b.Node("Point/Instance on Points").From(points.Node, points.Port, "Points").From(shape, "Geometry", "Instance").From(scale, "Vector", "Scale").From(turn, "Value", "Rotation");
		}

		/// A plant graph: built at unit size (the placing scales it), painted with its Colour input
		private static GeometryGraph Kit(string name, Func<GraphBuilder, string, GraphBuilder.NodeRef> build) => Save(name, b =>
		{
			b.Parameter("Colour", ValueKind.Color, Color.green, tooltip: "The plant's main colour (leaves, needles, stone)");
			b.Output(build(b, "Colour"));
		});

		private static GeometryGraph Save(string name, Action<GraphBuilder> build) => GeometryNodesExamples.CreateGraphAt($"{Folder}/{name}.asset", build);

		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth) => b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth);
		private static GraphBuilder.NodeRef Cone(GraphBuilder b, int sides, float radius, float depth) => b.Node("Mesh/Cone").Set("Vertices", sides).Set("Radius Bottom", radius).Set("Radius Top", 0f).Set("Depth", depth);
		private static GraphBuilder.NodeRef Ico(GraphBuilder b, float radius) => b.Node("Mesh/Ico Sphere").Set("Radius", radius).Set("Subdivisions", 1);

		/// A primitive moved, scaled and turned, painted a colour or a colour input's name
		private static GraphBuilder.NodeRef Prim(GraphBuilder b, GraphBuilder.NodeRef mesh, Vector3 at, object colour, Vector3? scale = null, Vector3? rotation = null)
		{
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Translation", at).Set("Scale", scale ?? Vector3.one).Set("Rotation", rotation ?? Vector3.zero).From(mesh, "Mesh", "Geometry");
			GraphBuilder.NodeRef paint = b.Node("Mesh/Set Color").From(moved, "Geometry", "Geometry");
			if (colour is Color c)
			{
				paint.Set("Color", c);
			}
			else
			{
				paint.FromInput((string)colour, "Color");
			}
			return paint;
		}

		/// Joins any number of parts, in eights (Join Geometry has eight inputs)
		private static GraphBuilder.NodeRef Join(GraphBuilder b, params GraphBuilder.NodeRef[] parts)
		{
			if (parts.Length > 8)
			{
				List<GraphBuilder.NodeRef> groups = new List<GraphBuilder.NodeRef>();
				for (int i = 0; i < parts.Length; i += 8)
				{
					groups.Add(Join(b, parts.Skip(i).Take(8).ToArray()));
				}
				return Join(b, groups.ToArray());
			}

			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < parts.Length; i++)
			{
				join.From(parts[i], NodeRegistry.Create(parts[i].Data.type, parts[i].Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name, "Geometry " + (i + 1));
			}
			return join;
		}
	}
}
