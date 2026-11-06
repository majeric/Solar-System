using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GeometryNodes.Editor
{
	/// The tree species as graph hierarchies (Majeric, 2026-10-01: the landscape is built entirely by graphs that
	/// load graphs). Each species graph (Trees/&lt;Species&gt;.asset: Seed, Colour, unit height) composes small part
	/// graphs (Trees/Parts: Trunk, Limbs, Leaf Cluster, Leaf Clusters, Crown Shell, Disc Points, Conifer Tier,
	/// Frond, Strand, Unit Height) loaded as Node Groups, with the branching done in the graph: Repeat for a
	/// conifer's tiers, Instance on Points for clusters, limbs and fronds, Random Value from Seed for variation.
	/// Only small shape operations are C# nodes (Plant/Jagged Skirt, Plant/Leaflets). Also a lineup render.
	public static class TreeGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Trees";
		public const string PartsFolder = Folder + "/Parts";

		/// The lineup stands well away from the origin: GPU-instanced scatter drawn with Graphics.DrawMeshInstanced
		/// shows in every camera, even one limited to the lineup's scene
		private static readonly Vector3 Far = new(20000, 0, 0);

		private static readonly Dictionary<string, GeometryGraph> Parts = new();
		private static readonly Color Black = new(0, 0, 0, 1);
		private static readonly Color Sunny = new(0.86f, 0.92f, 0.42f);
		private static readonly Color Coconut = new(0.40f, 0.38f, 0.16f);

		/// Makes (or remakes, keeping their asset ids) the parts, then one graph per species
		[MenuItem("Tools/Geometry Nodes/Create Tree Graphs")]
		public static void CreateAll()
		{
			CreateParts();
			foreach (var species in TreeNode.Species)
			{
				Create(species);
			}

			AssetDatabase.SaveAssets();
		}

		public static GeometryGraph Load(string species) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{species}.asset"));
		public static GeometryGraph LoadPart(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{PartsFolder}/{name}.asset"));

		public static GeometryGraph Create(string species)
		{
			if (Parts.Count == 0 || Parts.Values.Any(p => p == null))
			{
				CreateParts();
			}

			return GeometryNodesExamples.CreateGraphAt($"{Folder}/{species}.asset", b =>
			{
				b.Parameter("Seed", ValueKind.Int, 1, 0, 100, hasRange: true, tooltip: "Grows a different individual");
				b.Parameter("Colour", ValueKind.Color, TreeNode.DefaultColour(species), tooltip: "The leaves' main colour; lighter and darker greens are made from it");
				if (species == "Fruit Tree")
				{
					b.Parameter("Fruit Colour", ValueKind.Color, TreeNode.AppleRed, tooltip: "Apples red, oranges orange, lemons yellow, plums purple");
				}

				if (species == "Jacaranda")
				{
					b.Parameter("Blossom Colour", ValueKind.Color, TreeNode.JacarandaPurple, tooltip: "The blossom that covers the crown");
				}

				var g = new G(b);
				var (wood, leaves) = species switch
				{
					"Pine" => Conifer(g, 8, 9, 0.26f, 0.05f, 0.3f, 0.6f, 12, 0.2f),
					"Spruce" => Conifer(g, 5, 6, 0.36f, 0.08f, 0.42f, 0.5f, 14, 0.26f),
					"Oak" => Broadleaf(g, Oak),
					"Maple" => Broadleaf(g, Maple),
					"Birch" => Broadleaf(g, Birch),
					"Willow" => Willow(g),
					"Cypress" => Cypress(g),
					"Acacia" => Acacia(g),
					"Palm" => Palm(g),
					"Poplar" => Broadleaf(g, Poplar),
					"Umbrella Pine" => UmbrellaPine(g),
					"Beech" => Beech(g),
					"Jacaranda" => Broadleaf(g, Jacaranda),
					"Larch" => Conifer(g, 6, 7, 0.27f, 0.05f, 0.25f, 0.35f, 8, 0.11f, 0.9f, "Larch"),
					_ => FruitTree(g),
				};

				// The whole tree, and its wood (trunk, limbs) and leaves (crowns, twigs, fronds, fruit) apart, all scaled
				// alike: LodGraphs.TreeWithLevels keeps the wood at every level and simplifies only the leaves
				var woodJoin = g.Join(wood.ToArray()).Label(LodGraphs.Wood);
				var leafJoin = g.Join(leaves.ToArray()).Label(LodGraphs.Leaves);
				var unit = g.Group("Unit Height", ("Geometry", g.Join(woodJoin, leafJoin)), ("Wood", woodJoin), ("Leaves", leafJoin));
				b.Output(unit);
				foreach (var name in new[] { LodGraphs.Wood, LodGraphs.Leaves })
				{
					b.Graph.AddOutput(name, ValueKind.Geometry);
					b.Link(unit, name, b.OutputNode, name);
				}
			});
		}

		// ---- Parts --------------------------------------------------------------------------------------------

		/// The part graphs, each saved in Trees/Parts and loaded by the species as a Node Group
		private static void CreateParts()
		{
			Directory.CreateDirectory(PartsFolder);
			Parts.Clear();
			Part("Unit Height", g =>
			{
				// Scaled about the ground so the top is at 1: the landscape places plant graphs at a random height.
				// Wood and Leaves (the tree's parts, for levels of detail) are scaled by the whole's factor
				g.B.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Wood", ValueKind.Geometry, null).Parameter("Leaves", ValueKind.Geometry, null);
				var box = g.N("Geometry/Bounding Box", ("Geometry", "Geometry"));
				var top = g.N("Utility/Separate XYZ", ("Vector", V.Of(box, "Max")));
				var k = g.Math("Divide", 1f, V.Of(top, "Y"));
				foreach (var name in new[] { "Wood", "Leaves" })
				{
					g.B.Graph.AddOutput(name, ValueKind.Geometry);
					g.B.Link(g.N("Geometry/Transform", ("Geometry", name), ("Scale", g.Vec(k, k, k))), "Geometry", g.B.OutputNode, name);
				}

				return g.N("Geometry/Transform", ("Geometry", "Geometry"), ("Scale", g.Vec(k, k, k)));
			});

			Part("Leaf Cluster", g =>
			{
				// An icosahedron (Detail 0: 20 faces, 1: 80) with each point pushed in or out at random, so the
				// facets catch the light unevenly; faces turned down painted a touch darker (the cluster's own shade)
				g.B.Parameter("Colour", ValueKind.Color, TreeNode.DefaultColour("Oak"))
					.Parameter("Size", ValueKind.Vector, new Vector3(0.2f, 0.18f, 0.2f))
					.Parameter("Detail", ValueKind.Int, 1, 0, 2, hasRange: true)
					.Parameter("Lumpiness", ValueKind.Float, 0.12f, 0, 0.5f, hasRange: true)
					.Parameter("Seed", ValueKind.Int, 0);
				var ico = g.N("Mesh/Ico Sphere", ("Radius", 1f), ("Subdivisions", "Detail"));
				var push = g.Random("Float", g.Math("Multiply", "Lumpiness", -1f), "Lumpiness", 1, true);
				var lumpy = g.N("Geometry/Set Position", ("Geometry", ico), ("Offset", V.Of(g.VMath("Scale", g.N("Input/Position"), scale: push), "Vector")));
				var sized = g.N("Geometry/Transform", ("Geometry", lumpy), ("Scale", "Size"));
				var facing = g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Normal")));
				var down = g.N("Utility/Map Range", ("Value", V.Of(facing, "Y")), ("From Min", 0.4f), ("From Max", -0.8f));
				var shade = g.Mix(0.78f, Black, "Colour");
				return g.N("Mesh/Set Color", ("Geometry", sized), ("Color", g.Mix(down, "Colour", shade))).Setting("Domain", "Face");
			});

			Part("Leaf Clusters", g =>
			{
				// Leaf clusters on points in three greens (shade, the colour, sunny), three shapes picked at random,
				// each turned and sized at random: a forest's worth of variety from three meshes
				g.B.Parameter("Points", ValueKind.Geometry, null)
					.Parameter("Colour", ValueKind.Color, TreeNode.DefaultColour("Oak"))
					.Parameter("Size", ValueKind.Vector, new Vector3(0.2f, 0.18f, 0.2f))
					.Parameter("Scale Min", ValueKind.Float, 0.8f).Parameter("Scale Max", ValueKind.Float, 1.15f)
					.Parameter("Detail", ValueKind.Int, 1, 0, 2, hasRange: true)
					.Parameter("Lumpiness", ValueKind.Float, 0.12f, 0, 0.5f, hasRange: true)
					.Parameter("Seed", ValueKind.Int, 0);
				var tones = new V[] { g.Mix(0.8f, Black, "Colour"), "Colour", g.Mix(0.25f, "Colour", Sunny) };
				var shapes = new List<V>();
				for (var k = 0; k < 3; k++)
				{
					var cluster = g.Group("Leaf Cluster", ("Colour", tones[k]), ("Size", "Size"), ("Detail", "Detail"), ("Lumpiness", "Lumpiness"), ("Seed", g.Math("Add", "Seed", 101f * (k + 1))));
					shapes.Add(g.N("Point/Instance on Points", ("Points", g.N("Mesh/Points", ("Count", 1))), ("Instance", cluster), ("Rotation", Vector3.zero)));
				}

				var size = g.Random("Float", "Scale Min", "Scale Max", 2, true);
				var placed = g.N("Point/Instance on Points", ("Points", "Points"), ("Instance", g.Join(shapes.ToArray())), ("Pick Instance", true),
					("Instance Index", g.Random("Int", 0f, 2f, 3, true)), ("Rotation", g.RandomVector(Vector3.zero, new Vector3(0, 360, 0), 4, true)), ("Scale", g.Vec(size, size, size)));
				return g.N("Point/Realize Instances", ("Geometry", placed));
			});

			Part("Crown Shell", g =>
			{
				// Points over the upper part of an ellipsoid's shell, spread by the golden angle from the top down to
				// Lowest (-1 is the bottom), a little in from the shell by up to Depth: where a crown's clusters sit
				g.B.Parameter("Count", ValueKind.Int, 12).Parameter("Centre", ValueKind.Vector, new Vector3(0, 0.6f, 0))
					.Parameter("Radii", ValueKind.Vector, new Vector3(0.5f, 0.3f, 0.5f)).Parameter("Lowest", ValueKind.Float, -0.4f)
					.Parameter("Depth", ValueKind.Float, 0.2f).Parameter("Seed", ValueKind.Int, 0);
				var i = g.N("Input/Index");
				var u = g.Math("Divide", g.Math("Add", i, 0.5f), "Count");
				var y0 = g.Math("Multiply Add", u, g.Math("Subtract", "Lowest", 1f), 1f);
				var y = g.N("Utility/Clamp", ("Value", g.Math("Add", y0, g.Random("Float", -0.1f, 0.1f, 1, true))), ("Min", -1f), ("Max", 1f));
				var ring = g.Math("Square Root", g.Math("Maximum", g.Math("Subtract", 1f, g.Math("Multiply", y, y)), 0f));
				var spin = g.Random("Float", 0f, 360f, 2, false);
				var a = g.Math("To Radians", g.Math("Add", g.Math("Multiply Add", i, 137.5f, spin), g.Random("Float", -20f, 20f, 3, true)));
				var dir = g.Vec(g.Math("Multiply", g.Math("Cosine", a), ring), y, g.Math("Multiply", g.Math("Sine", a), ring));
				var inward = g.Random("Float", g.Math("Subtract", 1f, "Depth"), 1f, 4, true);
				var at = g.VMath("Multiply Add", V.Of(g.VMath("Scale", dir, scale: inward), "Vector"), "Radii", "Centre");
				return g.N("Mesh/Points", ("Count", "Count"), ("Position", V.Of(at, "Vector")));
			});

			Part("Disc Points", g =>
			{
				// Points over a disc by the golden angle (even, whatever the count), at Height, sagging by Sag times
				// the radius squared towards the rim: an acacia's umbrella, a palm's bunch of coconuts
				g.B.Parameter("Count", ValueKind.Int, 10).Parameter("Radius", ValueKind.Float, 0.5f).Parameter("Height", ValueKind.Float, 0.8f)
					.Parameter("Sag", ValueKind.Float, 0f).Parameter("Jitter", ValueKind.Float, 0.015f).Parameter("Seed", ValueKind.Int, 0);
				var i = g.N("Input/Index");
				var r = g.Math("Multiply", g.Math("Square Root", g.Math("Divide", g.Math("Add", i, 0.5f), "Count")), "Radius");
				var a = g.Math("To Radians", g.Math("Multiply Add", i, 137.5f, g.Random("Float", 0f, 360f, 1, false)));
				var y = g.Math("Add", g.Math("Subtract", "Height", g.Math("Multiply", "Sag", g.Math("Multiply", r, r))),
					g.Random("Float", g.Math("Multiply", "Jitter", -1f), "Jitter", 2, true));
				var at = g.Vec(g.Math("Multiply", g.Math("Cosine", a), r), y, g.Math("Multiply", g.Math("Sine", a), r));
				return g.N("Mesh/Points", ("Count", "Count"), ("Position", at));
			});

			Part("Trunk", g =>
			{
				// A tapering trunk from just under the ground to Top, bowed sideways at its middle, with a flared foot
				g.B.Parameter("Top", ValueKind.Vector, new Vector3(0, 0.3f, 0)).Parameter("Base Radius", ValueKind.Float, 0.06f)
					.Parameter("Top Radius", ValueKind.Float, 0.045f).Parameter("Sides", ValueKind.Int, 6)
					.Parameter("Bow", ValueKind.Vector, Vector3.zero).Parameter("Flare", ValueKind.Float, 0.4f)
					.Parameter("Bark", ValueKind.Color, new Color(0.40f, 0.27f, 0.17f));
				var line = g.N("Curve/Curve Line", ("Start", new Vector3(0, -0.01f, 0)), ("End", "Top"), ("Resolution", 5));
				var t = V.Of(g.N("Input/Spline Parameter"), "Factor");
				var bow = g.VMath("Scale", "Bow", scale: g.Math("Sine", g.Math("Multiply", t, Mathf.PI)));
				var bowed = g.N("Geometry/Set Position", ("Geometry", line), ("Offset", V.Of(bow, "Vector")));
				var tapered = g.N("Curve/Set Curve Radius", ("Curve", V.Of(bowed, "Geometry")),
					("Radius", g.N("Utility/Map Range", ("Value", t), ("To Min", "Base Radius"), ("To Max", "Top Radius"))));
				var profile = g.N("Curve/Curve Circle", ("Resolution", "Sides"), ("Radius", 1f)).Setting("Plane", "XY");
				var tube = g.N("Curve/Curve to Mesh", ("Curve", tapered), ("Profile Curve", profile));
				var foot = g.N("Geometry/Transform", ("Translation", new Vector3(0, 0.02f, 0)), ("Geometry", g.N("Mesh/Cone", ("Vertices", "Sides"),
					("Radius Bottom", g.Math("Multiply", "Base Radius", g.Math("Add", "Flare", 1f))), ("Radius Top", "Base Radius"), ("Depth", 0.06f), ("Fill Caps", false))));
				return g.N("Mesh/Set Color", ("Geometry", g.Join(tube, foot)), ("Color", "Bark")).Setting("Domain", "Face");
			});

			Part("Limbs", g =>
			{
				// A tapering limb to every point, from From plus the point times Root Scale (0: all from one fork;
				// (0,1,0): each from the trunk below it), reaching Reach of the way
				g.B.Parameter("Points", ValueKind.Geometry, null).Parameter("From", ValueKind.Vector, new Vector3(0, 0.3f, 0))
					.Parameter("Root Scale", ValueKind.Vector, Vector3.zero).Parameter("Radius", ValueKind.Float, 0.02f)
					.Parameter("Reach", ValueKind.Float, 0.85f).Parameter("Taper", ValueKind.Float, 0.45f)
					.Parameter("Sides", ValueKind.Int, 5).Parameter("Bark", ValueKind.Color, new Color(0.40f, 0.27f, 0.17f));
				var limb = g.N("Geometry/Transform", ("Translation", new Vector3(0, 0.5f, 0)), ("Geometry", g.N("Mesh/Cone", ("Vertices", "Sides"),
					("Radius Bottom", 1f), ("Radius Top", "Taper"), ("Depth", 1f), ("Fill Caps", false))));
				var kept = g.N("Attribute/Store Named Attribute", ("Geometry", "Points"), ("Name", V.Text("target")), ("Value", g.N("Input/Position")))
					.Setting("Type", "Vector").Setting("Domain", "Point");
				var roots = g.N("Geometry/Set Position", ("Geometry", kept), ("Position", V.Of(g.VMath("Multiply Add", g.N("Input/Position"), "Root Scale", "From"), "Vector")));
				var target = g.N("Input/Named Attribute", ("Name", V.Text("target"))).Setting("Type", "Vector");
				var along = g.VMath("Subtract", V.Of(target, "Attribute"), g.N("Input/Position"));
				var length = g.Math("Multiply", V.Of(g.VMath("Length", V.Of(along, "Vector")), "Value"), "Reach");
				var turn = g.N("Utility/Align Rotation to Vector", ("Vector", V.Of(along, "Vector"))).Setting("Axis", "Y");
				var limbs = g.N("Point/Instance on Points", ("Points", roots), ("Instance", limb), ("Rotation", turn), ("Scale", g.Vec("Radius", length, "Radius")));
				return g.N("Mesh/Set Color", ("Geometry", g.N("Point/Realize Instances", ("Geometry", limbs))), ("Color", "Bark")).Setting("Domain", "Face");
			});

			Part("Conifer Tier", g =>
			{
				// One tier of a conifer, run by Repeat once per tier (Iteration counts up from the bottom): a Jagged
				// Skirt sized and lifted for its place, the lowest tips just above the ground, the top one a spike
				g.B.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0)
					.Parameter("Tiers", ValueKind.Int, 8).Parameter("Bottom Radius", ValueKind.Float, 0.26f).Parameter("Top Radius", ValueKind.Float, 0.05f)
					.Parameter("Droop", ValueKind.Float, 0.3f).Parameter("Notch", ValueKind.Float, 0.6f).Parameter("Points", ValueKind.Int, 12)
					.Parameter("Tier Height", ValueKind.Float, 0.2f).Parameter("Seed", ValueKind.Int, 0)
					.Parameter("Colour", ValueKind.Color, TreeNode.DefaultColour("Pine"));
				var t = g.Math("Divide", "Iteration", g.Math("Maximum", g.Math("Subtract", "Tiers", 1f), 1f));
				var first = g.Math("Add", 0.06f, g.Math("Multiply", 1.2f, g.Math("Multiply", "Droop", "Bottom Radius")));
				var span = g.Math("Subtract", g.Math("Subtract", 0.98f, g.Math("Multiply", "Tier Height", 0.9f)), first);
				var baseY = g.Math("Multiply Add", t, span, first);
				var last = g.N("Utility/Compare", ("A", "Iteration"), ("B", g.Math("Subtract", "Tiers", 1f))).Setting("Operation", "Greater Equal");
				var height = g.N("Utility/Switch", ("Switch", last), ("False", g.Math("Multiply", "Tier Height", g.Math("Multiply Add", t, -0.15f, 1f))),
					("True", g.Math("Subtract", 1f, baseY)));
				var seed = g.Math("Multiply Add", "Seed", 31f, "Iteration");
				var radius = g.Math("Multiply", g.N("Utility/Mix", ("Factor", g.Math("Power", t, 0.9f)), ("A", "Bottom Radius"), ("B", "Top Radius")),
					g.N("Input/Random Value", ("Min", 0.92f), ("Max", 1.08f), ("ID", g.N("Input/Index")), ("Seed", seed)));
				var points = g.Math("Maximum", 6f, g.Math("Subtract", "Points", g.Math("Floor", g.Math("Divide", "Iteration", 3f))));
				var colour = g.Mix(g.Math("Multiply", g.Math("Modulo", "Iteration", 2f), 0.35f), "Colour", g.Mix(0.78f, Black, "Colour"));
				var skirt = g.N("Plant/Jagged Skirt", ("Radius", radius), ("Height", V.Of(height, "Output")), ("Points", points), ("Droop", "Droop"),
					("Notch", "Notch"), ("Seed", seed), ("Colour", colour));
				return g.Join("Geometry", g.N("Geometry/Transform", ("Geometry", skirt), ("Translation", g.Vec(0f, baseY, 0f))));
			});

			Part("Frond", g =>
			{
				// A palm frond along +X: a rachis rising at Rise degrees and bending down under its weight, with
				// Plant/Leaflets either side
				g.B.Parameter("Length", ValueKind.Float, 0.55f).Parameter("Rise", ValueKind.Float, 40f).Parameter("Width", ValueKind.Float, 0.12f)
					.Parameter("Colour", ValueKind.Color, TreeNode.DefaultColour("Palm")).Parameter("Seed", ValueKind.Int, 0);
				var line = g.N("Curve/Curve Line", ("Start", Vector3.zero), ("End", new Vector3(1, 0, 0)), ("Resolution", 11));
				var s = g.Math("Multiply", V.Of(g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Position"))), "X"), "Length");
				var e = g.Math("To Radians", "Rise");
				var arc = g.Vec(g.Math("Multiply", s, g.Math("Cosine", e)), g.Math("Subtract", g.Math("Multiply", s, g.Math("Sine", e)), g.Math("Multiply", 1.6f, g.Math("Multiply", s, s))), 0f);
				var rachis = g.N("Geometry/Set Position", ("Geometry", line), ("Position", arc));
				return g.N("Plant/Leaflets", ("Curve", V.Of(rachis, "Geometry")), ("Width", "Width"), ("Seed", "Seed"), ("Colour", "Colour"));
			});

			Part("Strand", g =>
			{
				// A willow's hanging strand: a narrow four-sided blade, its top at the origin, Length long
				g.B.Parameter("Length", ValueKind.Float, 0.35f).Parameter("Width", ValueKind.Float, 0.06f);
				var blade = g.N("Mesh/Cone", ("Vertices", 4), ("Radius Top", 1f), ("Radius Bottom", 0f), ("Depth", 1f), ("Fill Caps", false));
				return g.N("Geometry/Transform", ("Geometry", g.N("Geometry/Transform", ("Geometry", blade), ("Translation", new Vector3(0, -0.5f, 0)))),
					("Scale", g.Vec("Width", "Length", g.Math("Multiply", "Width", 0.45f))));
			});
		}

		private static void Part(string name, Func<G, V> build)
		{
			Parts[name] = GeometryNodesExamples.CreateGraphAt($"{PartsFolder}/{name}.asset", b =>
			{
				var g = new G(b);
				var result = build(g);
				result.ToOutput(b);
			});
		}

		// ---- Species --------------------------------------------------------------------------------------------

		/// Pines, spruces and larches: a trunk under tiers of Jagged Skirts, stacked by Repeat. A larch's tiers are
		/// thin and sparse, so its trunk shows between them all the way up
		private static (List<V> Wood, List<V> Leaves) Conifer(G g, int tiersMin, int tiersMax, float bottom, float top, float droop, float notch, int points, float tierHeight,
			float trunkTop = 0.45f, string species = "Pine")
		{
			var tiers = g.Random("Int", (float)tiersMin, (float)tiersMax, 1, false);
			var trunk = g.Group("Trunk", ("Top", new Vector3(0, trunkTop, 0)), ("Base Radius", 0.034f), ("Top Radius", trunkTop > 0.6f ? 0.008f : 0.018f), ("Sides", 6),
				("Flare", 0.3f), ("Bark", Bark(species)));
			var stack = g.N("Group/Repeat").Set("Graph", Parts["Conifer Tier"]);
			g.Wire(stack, ("Iterations", tiers), ("Tiers", tiers), ("Bottom Radius", bottom), ("Top Radius", top), ("Droop", droop), ("Notch", notch),
				("Points", points), ("Tier Height", tierHeight), ("Seed", "Seed"), ("Colour", "Colour"));
			stack.Label("Tiers");
			return (new List<V> { trunk }, new List<V> { stack });
		}

		private struct Habit
		{
			public float ForkMin, ForkMax, Lean, BaseRadius, TopRadius, Flare, Bow;
			public int TrunkSides, Clusters, MainLimbs;
			public Vector3 Centre, Radii, Size, TwigRoot, TwigFrom;
			public float Lowest, Depth, Lumpiness, MainRadius, TwigRadius;
			public int Detail, TwigSides;
			public string Species, LeafColour;
			public Color? TwigBark;
		}

		private static readonly Habit Oak = new()
		{
			// Broad and spreading, much wider than tall, on a short trunk with five low, heavy limbs
			Species = "Oak", ForkMin = 0.22f, ForkMax = 0.27f, Lean = 0.03f, BaseRadius = 0.085f, TopRadius = 0.065f, TrunkSides = 7, Flare = 0.5f, Bow = 0.02f,
			Centre = new Vector3(0, 0.56f, 0), Radii = new Vector3(0.78f, 0.27f, 0.78f), Clusters = 14, Lowest = -0.3f, Depth = 0.15f,
			Size = new Vector3(0.2f, 0.15f, 0.2f), Detail = 1, Lumpiness = 0.13f, MainLimbs = 5, MainRadius = 0.05f, TwigRadius = 0.014f, TwigSides = 4,
		};

		private static readonly Habit Maple = new()
		{
			// A dense, taller oval: many smaller clusters packed close
			Species = "Maple", ForkMin = 0.26f, ForkMax = 0.3f, Lean = 0.015f, BaseRadius = 0.05f, TopRadius = 0.038f, TrunkSides = 6, Flare = 0.35f, Bow = 0.01f,
			Centre = new Vector3(0, 0.6f, 0), Radii = new Vector3(0.3f, 0.4f, 0.3f), Clusters = 15, Lowest = -0.75f, Depth = 0.1f,
			Size = new Vector3(0.14f, 0.14f, 0.14f), Detail = 1, Lumpiness = 0.1f, MainLimbs = 3, MainRadius = 0.03f, TwigRadius = 0.01f, TwigSides = 4,
		};

		/// Birch: no fork; one slender trunk to near the top, each cluster on a twig climbing from the trunk below it
		private static readonly Habit Birch = new()
		{
			// Narrow and airy: small, sparse, coarse clusters with the white trunk showing between them
			Species = "Birch", ForkMin = 0.88f, ForkMax = 0.92f, Lean = 0.02f, BaseRadius = 0.03f, TopRadius = 0.006f, TrunkSides = 6, Flare = 0.25f, Bow = 0.012f,
			Centre = new Vector3(0, 0.6f, 0), Radii = new Vector3(0.2f, 0.37f, 0.2f), Clusters = 16, Lowest = -0.8f, Depth = 0.35f,
			Size = new Vector3(0.075f, 0.085f, 0.075f), Detail = 0, Lumpiness = 0.2f, MainLimbs = 0, TwigRadius = 0.008f, TwigSides = 3,
			TwigRoot = new Vector3(0, 1, 0), TwigFrom = new Vector3(0, -0.12f, 0), TwigBark = new Color(0.30f, 0.26f, 0.22f),
		};

		private static readonly Habit WillowHabit = new()
		{
			Species = "Willow", ForkMin = 0.3f, ForkMax = 0.36f, Lean = 0.07f, BaseRadius = 0.06f, TopRadius = 0.045f, TrunkSides = 6, Flare = 0.45f, Bow = 0.04f,
			Centre = new Vector3(0, 0.68f, 0), Radii = new Vector3(0.52f, 0.25f, 0.52f), Clusters = 10, Lowest = -0.2f, Depth = 0.15f,
			Size = new Vector3(0.2f, 0.144f, 0.2f), Detail = 1, Lumpiness = 0.15f, MainLimbs = 4, MainRadius = 0.036f, TwigRadius = 0.011f, TwigSides = 4,
		};

		/// Poplar: a tall, light, narrow column of small fluttering clumps on twigs climbing from a grey trunk
		private static readonly Habit Poplar = new()
		{
			Species = "Poplar", ForkMin = 0.86f, ForkMax = 0.9f, Lean = 0.015f, BaseRadius = 0.034f, TopRadius = 0.008f, TrunkSides = 6, Flare = 0.25f, Bow = 0.008f,
			Centre = new Vector3(0, 0.57f, 0), Radii = new Vector3(0.14f, 0.42f, 0.14f), Clusters = 26, Lowest = -0.9f, Depth = 0.3f,
			Size = new Vector3(0.075f, 0.1f, 0.075f), Detail = 0, Lumpiness = 0.22f, MainLimbs = 0, TwigRadius = 0.007f, TwigSides = 3,
			TwigRoot = new Vector3(0, 1, 0), TwigFrom = new Vector3(0, -0.08f, 0),
		};

		/// Jacaranda: a low fork into a vase of limbs under a wide, flattish crown covered in blossom
		private static readonly Habit Jacaranda = new()
		{
			Species = "Jacaranda", ForkMin = 0.22f, ForkMax = 0.28f, Lean = 0.04f, BaseRadius = 0.05f, TopRadius = 0.04f, TrunkSides = 6, Flare = 0.4f, Bow = 0.03f,
			Centre = new Vector3(0, 0.66f, 0), Radii = new Vector3(0.6f, 0.26f, 0.6f), Clusters = 13, Lowest = -0.25f, Depth = 0.15f,
			Size = new Vector3(0.17f, 0.13f, 0.17f), Detail = 1, Lumpiness = 0.14f, MainLimbs = 5, MainRadius = 0.03f, TwigRadius = 0.01f, TwigSides = 4,
			LeafColour = "Blossom Colour",
		};

		private static readonly Habit FruitHabit = new()
		{
			Species = "Fruit Tree", ForkMin = 0.27f, ForkMax = 0.33f, Lean = 0.02f, BaseRadius = 0.05f, TopRadius = 0.038f, TrunkSides = 6, Flare = 0.35f, Bow = 0.015f,
			Centre = new Vector3(0, 0.6f, 0), Radii = new Vector3(0.42f, 0.3f, 0.42f), Clusters = 10, Lowest = -0.45f, Depth = 0.15f,
			Size = new Vector3(0.19f, 0.167f, 0.19f), Detail = 1, Lumpiness = 0.12f, MainLimbs = 3, MainRadius = 0.03f, TwigRadius = 0.01f, TwigSides = 4,
		};

		/// A broadleaf: a trunk to a fork, thick limbs out from it, a crown shell of leaf clusters each on a twig
		private static (List<V> Wood, List<V> Leaves) Broadleaf(G g, Habit h) => BroadleafParts(g, h, out _);

		/// The wood (trunk, limbs) and the leaves (clusters and the twigs hidden in them); clusters is the clusters alone
		private static (List<V> Wood, List<V> Leaves) BroadleafParts(G g, Habit h, out V clusters)
		{
			var fork = g.RandomVector(new Vector3(-h.Lean, h.ForkMin, -h.Lean), new Vector3(h.Lean, h.ForkMax, h.Lean), 1, false);
			var bow = g.RandomVector(new Vector3(-h.Bow, 0, -h.Bow), new Vector3(h.Bow, 0, h.Bow), 2, false);
			var trunk = g.Group("Trunk", ("Top", fork), ("Base Radius", h.BaseRadius), ("Top Radius", h.TopRadius), ("Sides", h.TrunkSides),
				("Bow", bow), ("Flare", h.Flare), ("Bark", Bark(h.Species)));
			if (h.Species == "Birch")
			{
				// White bark with dark marks
				trunk = g.N("Mesh/Set Color", ("Geometry", trunk), ("Selection", g.N("Input/Random Value", ("Probability", 0.3f), ("ID", g.N("Input/Index")),
					("Seed", g.Math("Add", "Seed", 9f))).Setting("Type", "Bool")), ("Color", new Color(0.16f, 0.15f, 0.14f))).Setting("Domain", "Face");
			}

			var spread = g.Random("Float", 0.93f, 1.07f, 3, false);
			var radii = V.Of(g.VMath("Scale", h.Radii, scale: spread), "Vector");
			var shell = g.Group("Crown Shell", ("Count", h.Clusters), ("Centre", h.Centre), ("Radii", radii), ("Lowest", h.Lowest), ("Depth", h.Depth),
				("Seed", "Seed")).Label("Crown");
			var bark = h.TwigBark ?? Bark(h.Species);
			var twigs = h.TwigRoot == Vector3.zero
				? g.Group("Limbs", ("Points", shell), ("From", fork), ("Radius", h.TwigRadius), ("Reach", 0.85f), ("Sides", h.TwigSides), ("Bark", bark)).Label("Twigs")
				: g.Group("Limbs", ("Points", shell), ("From", h.TwigFrom), ("Root Scale", h.TwigRoot), ("Radius", h.TwigRadius), ("Reach", 0.8f), ("Sides", h.TwigSides),
					("Taper", 0.45f), ("Bark", bark)).Label("Twigs");
			clusters = g.Group("Leaf Clusters", ("Points", shell), ("Colour", h.LeafColour ?? "Colour"), ("Size", h.Size), ("Detail", h.Detail), ("Lumpiness", h.Lumpiness),
				("Seed", "Seed")).Label("Leaves");
			var wood = new List<V> { trunk };
			if (h.MainLimbs > 0)
			{
				var ends = g.Group("Crown Shell", ("Count", h.MainLimbs), ("Centre", h.Centre), ("Radii", V.Of(g.VMath("Scale", radii, scale: 0.55f), "Vector")),
					("Lowest", 0f), ("Depth", 0f), ("Seed", g.Math("Add", "Seed", 5f))).Label("Limb ends");
				wood.Add(g.Group("Limbs", ("Points", ends), ("From", fork), ("Radius", h.MainRadius), ("Reach", 1f), ("Taper", 0.4f), ("Sides", 5),
					("Bark", Bark(h.Species))).Label("Limbs"));
			}

			var leaves = new List<V> { twigs, clusters };
			if (h.LeafColour != null)
			{
				// A few green clusters showing through the blossom
				var inner = g.Group("Crown Shell", ("Count", 4), ("Centre", h.Centre), ("Radii", V.Of(g.VMath("Scale", radii, scale: 0.6f), "Vector")),
					("Lowest", -0.6f), ("Depth", 0f), ("Seed", g.Math("Add", "Seed", 21f))).Label("Green");
				leaves.Add(g.Group("Leaf Clusters", ("Points", inner), ("Colour", "Colour"), ("Size", h.Size), ("Detail", 0), ("Lumpiness", h.Lumpiness),
					("Seed", g.Math("Add", "Seed", 23f))).Label("Green leaves"));
			}

			return (wood, leaves);
		}

		/// Umbrella (stone) pine: a bare trunk leaning up to a flat, layered canopy, short limbs fanning under it
		private static (List<V> Wood, List<V> Leaves) UmbrellaPine(G g)
		{
			var top = g.RandomVector(new Vector3(-0.13f, 0.74f, -0.13f), new Vector3(0.13f, 0.78f, 0.13f), 1, false);
			var trunk = g.Group("Trunk", ("Top", top), ("Base Radius", 0.04f), ("Top Radius", 0.026f), ("Sides", 6), ("Bow", g.RandomVector(new Vector3(-0.05f, 0, -0.05f),
				new Vector3(0.05f, 0, 0.05f), 2, false)), ("Flare", 0.35f), ("Bark", Bark("Umbrella Pine")));
			var lower = g.N("Geometry/Transform", ("Geometry", g.Group("Disc Points", ("Count", 9), ("Radius", 0.4f), ("Height", 0.02f), ("Sag", 0.15f), ("Seed", "Seed"))),
				("Translation", top));
			var upper = g.N("Geometry/Transform", ("Geometry", g.Group("Disc Points", ("Count", 4), ("Radius", 0.22f), ("Height", 0.08f), ("Seed", g.Math("Add", "Seed", 3f)))),
				("Translation", top));
			var limbs = g.Group("Limbs", ("Points", lower), ("From", V.Of(g.VMath("Subtract", top, new Vector3(0, 0.06f, 0)), "Vector")), ("Radius", 0.014f), ("Reach", 0.85f),
				("Taper", 0.5f), ("Sides", 4), ("Bark", Bark("Umbrella Pine"))).Label("Limbs");
			var canopy = g.Group("Leaf Clusters", ("Points", lower), ("Colour", "Colour"), ("Size", new Vector3(0.19f, 0.07f, 0.19f)), ("Scale Min", 0.9f), ("Scale Max", 1.12f),
				("Detail", 1), ("Lumpiness", 0.1f), ("Seed", "Seed")).Label("Canopy");
			var crown = g.Group("Leaf Clusters", ("Points", upper), ("Colour", g.Mix(0.2f, "Colour", Sunny)), ("Size", new Vector3(0.16f, 0.06f, 0.16f)), ("Scale Min", 0.9f),
				("Scale Max", 1.12f), ("Detail", 0), ("Lumpiness", 0.1f), ("Seed", g.Math("Add", "Seed", 7f))).Label("Top layer");
			return (new List<V> { trunk, limbs }, new List<V> { canopy, crown });
		}

		/// Beech: a grey trunk under a big smooth dome built of flat, cloud-like tiers, wide at the bottom
		private static (List<V> Wood, List<V> Leaves) Beech(G g)
		{
			var fork = g.RandomVector(new Vector3(-0.02f, 0.27f, -0.02f), new Vector3(0.02f, 0.31f, 0.02f), 1, false);
			var trunk = g.Group("Trunk", ("Top", fork), ("Base Radius", 0.06f), ("Top Radius", 0.05f), ("Sides", 7), ("Flare", 0.4f), ("Bark", Bark("Beech")));
			var tiers = new[] { (6, 0.46f, 0.44f), (4, 0.38f, 0.63f), (2, 0.18f, 0.8f) };
			var layers = new List<V>();
			for (var k = 0; k < tiers.Length; k++)
			{
				var (count, radius, height) = tiers[k];
				layers.Add(g.Group("Disc Points", ("Count", count), ("Radius", radius), ("Height", height), ("Sag", 0.2f), ("Seed", g.Math("Add", "Seed", 5f * k))));
			}

			var points = g.Join(layers.ToArray());
			var limbs = g.Group("Limbs", ("Points", layers[1]), ("From", fork), ("Radius", 0.032f), ("Reach", 0.9f), ("Taper", 0.4f), ("Sides", 5), ("Bark", Bark("Beech"))).Label("Limbs");
			var dome = g.Group("Leaf Clusters", ("Points", points), ("Colour", "Colour"), ("Size", new Vector3(0.25f, 0.12f, 0.25f)), ("Scale Min", 0.85f), ("Scale Max", 1.15f),
				("Detail", 1), ("Lumpiness", 0.08f), ("Seed", "Seed")).Label("Tiers");
			return (new List<V> { trunk, limbs }, new List<V> { dome });
		}

		/// Willow: a broadleaf with a low, wide dome and strands hanging in a curtain round its rim
		private static (List<V> Wood, List<V> Leaves) Willow(G g)
		{
			var (wood, parts) = BroadleafParts(g, WillowHabit, out _);
			foreach (var (radius, count, salt) in new[] { (0.47f, 36, 11), (0.27f, 16, 12) })
			{
				var ring = g.N("Curve/Curve to Points", ("Curve", g.N("Curve/Curve Circle", ("Resolution", count), ("Radius", radius))), ("Count", count)).Setting("Mode", "Evaluated");
				var tops = g.N("Geometry/Set Position", ("Geometry", ring), ("Offset", g.Vec(g.Random("Float", -0.05f, 0.05f, salt, true),
					g.Random("Float", 0.56f, 0.64f, salt + 10, true), g.Random("Float", -0.05f, 0.05f, salt + 20, true))));
				var tone = g.Mix(g.Random("Float", 0f, 1f, salt + 30, true), g.Mix(0.8f, Black, "Colour"), g.Mix(0.25f, "Colour", Sunny));
				var coloured = g.N("Attribute/Store Named Attribute", ("Geometry", tops), ("Name", V.Text("color")), ("Value", tone)).Setting("Type", "Color").Setting("Domain", "Point");
				var strands = g.N("Point/Instance on Points", ("Points", coloured),
					("Instance", g.Group("Strand", ("Length", 1f), ("Width", 0.06f))),
					("Rotation", g.RandomVector(Vector3.zero, new Vector3(0, 360, 0), salt + 40, true)),
					("Scale", g.Vec(1f, g.Random("Float", 0.24f, 0.46f, salt + 50, true), 1f)));
				parts.Add(g.N("Point/Realize Instances", ("Geometry", strands)).Label("Strands"));
			}

			return (wood, parts);
		}

		/// Fruit tree: an orchard broadleaf with fruit (small balls in Fruit Colour) on the clusters' lower sides
		private static (List<V> Wood, List<V> Leaves) FruitTree(G g)
		{
			var (wood, parts) = BroadleafParts(g, FruitHabit, out var leaves);
			var down = g.N("Utility/Compare", ("A", V.Of(g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Normal"))), "Y")), ("B", 0.1f)).Setting("Operation", "Less Than");
			var spots = g.N("Point/Distribute Points on Faces", ("Mesh", leaves), ("Selection", down), ("Density", g.Random("Float", 4f, 7f, 7, false)),
				("Seed", g.Math("Add", "Seed", 13f)));
			var fruit = g.Group("Leaf Cluster", ("Colour", "Fruit Colour"), ("Size", Vector3.one), ("Detail", 0), ("Lumpiness", 0.06f), ("Seed", "Seed")).Label("Fruit");
			var size = g.Random("Float", 0.034f, 0.042f, 8, true);
			var hung = g.N("Point/Instance on Points", ("Points", spots), ("Instance", fruit), ("Rotation", Vector3.zero), ("Scale", g.Vec(size, size, size)));
			parts.Add(g.N("Point/Realize Instances", ("Geometry", hung)).Label("Fruit"));
			return (wood, parts);
		}

		/// Cypress: a tall, narrow flame of foliage (a jittered column swept round a curve) tufted with small flames
		private static (List<V> Wood, List<V> Leaves) Cypress(G g)
		{
			var trunk = g.Group("Trunk", ("Top", new Vector3(0, 0.14f, 0)), ("Base Radius", 0.026f), ("Top Radius", 0.02f), ("Sides", 6), ("Flare", 0.3f), ("Bark", Bark("Cypress")));
			var widest = g.Random("Float", 0.108f, 0.132f, 1, false);
			var line = g.N("Curve/Curve Line", ("Start", new Vector3(0, 0.07f, 0)), ("End", new Vector3(0, 1, 0)), ("Resolution", 11));
			var t = V.Of(g.N("Input/Spline Parameter"), "Factor");
			var column = g.N("Curve/Curve to Mesh", ("Curve", g.N("Curve/Set Curve Radius", ("Curve", line), ("Radius", g.Math("Multiply", Profile(g, t), widest)))),
				("Profile Curve", g.N("Curve/Curve Circle", ("Resolution", 8), ("Radius", 1f)).Setting("Plane", "XY")), ("Fill Caps", true));
			var position = g.N("Input/Position");
			var radial = g.Vec(V.Of(g.N("Utility/Separate XYZ", ("Vector", position)), "X"), 0f, V.Of(g.N("Utility/Separate XYZ", ("Vector", position)), "Z"));
			var jittered = g.N("Geometry/Set Position", ("Geometry", column), ("Offset", V.Of(g.VMath("Scale", radial, scale: g.Random("Float", -0.18f, 0.15f, 2, true)), "Vector")));
			var painted = g.N("Mesh/Set Color", ("Geometry", jittered), ("Color", g.Mix(g.Random("Float", 0.45f, 1f, 3, true), g.Mix(0.78f, Black, "Colour"), "Colour")))
				.Setting("Domain", "Face");

			// Tufts: small flames standing out of the column, so it reads as foliage rather than a spindle
			var i = g.N("Input/Index");
			var u = g.Math("Add", 0.12f, g.Math("Multiply", 0.66f, g.Math("Divide", g.Math("Add", i, 0.5f), 9f)));
			var r = g.Math("Multiply", g.Math("Multiply", Profile(g, u), widest), 0.8f);
			var a = g.Math("To Radians", g.Math("Multiply Add", i, 137.5f, g.Random("Float", 0f, 360f, 4, false)));
			var spots = g.N("Mesh/Points", ("Count", 9), ("Position", g.Vec(g.Math("Multiply", g.Math("Cosine", a), r), g.Math("Multiply Add", u, 0.93f, 0.07f),
				g.Math("Multiply", g.Math("Sine", a), r))));
			var tufts = g.Group("Leaf Clusters", ("Points", spots), ("Colour", "Colour"), ("Size", new Vector3(0.05f, 0.14f, 0.05f)), ("Detail", 0), ("Lumpiness", 0.12f),
				("Seed", "Seed")).Label("Tufts");
			return (new List<V> { trunk }, new List<V> { painted, tufts });
		}

		/// The cypress's outline along t (0 bottom, 1 top): swelling over the lowest fifth, then narrowing to a point
		private static V Profile(G g, V t)
		{
			var low = g.Math("Add", 0.55f, g.Math("Multiply", 0.45f, g.Math("Divide", t, 0.22f)));
			var high = g.Math("Maximum", g.Math("Power", g.Math("Maximum", g.Math("Subtract", 1f, g.Math("Divide", g.Math("Subtract", t, 0.22f), 0.78f)), 0f), 0.75f), 0.004f);
			var lower = g.N("Utility/Compare", ("A", t), ("B", 0.22f)).Setting("Operation", "Less Than");
			return V.Of(g.N("Utility/Switch", ("Switch", lower), ("False", high), ("True", low)), "Output");
		}

		/// Acacia: a trunk forking low into limbs that fork again, under a flat, layered umbrella
		private static (List<V> Wood, List<V> Leaves) Acacia(G g)
		{
			var fork = g.RandomVector(new Vector3(-0.04f, 0.28f, -0.04f), new Vector3(0.04f, 0.34f, 0.04f), 1, false);
			var trunk = g.Group("Trunk", ("Top", fork), ("Base Radius", 0.048f), ("Top Radius", 0.04f), ("Sides", 6), ("Bow", g.RandomVector(new Vector3(-0.03f, 0, -0.03f),
				new Vector3(0.03f, 0, 0.03f), 2, false)), ("Flare", 0.4f), ("Bark", Bark("Acacia")));

			// The limbs' tips under the umbrella; each limb forks a little below it, the fork points pulled in
			var tips = g.N("Curve/Curve to Points", ("Curve", g.N("Geometry/Transform", ("Geometry", g.N("Curve/Curve Circle", ("Resolution", g.Random("Int", 4f, 6f, 3, false)),
				("Radius", 0.46f))), ("Translation", new Vector3(0, 0.76f, 0)), ("Rotation", g.Vec(0f, g.Random("Float", 0f, 360f, 4, false), 0f)))), ("Count", 6)).Setting("Mode", "Evaluated");
			var forks = g.N("Geometry/Set Position", ("Geometry", tips), ("Position", V.Of(g.VMath("Multiply Add", g.N("Input/Position"), new Vector3(0.6f, 0, 0.6f),
				new Vector3(0, 0.61f, 0)), "Vector")));
			var limbs = g.Group("Limbs", ("Points", forks), ("From", fork), ("Radius", 0.03f), ("Reach", 1f), ("Taper", 0.75f), ("Sides", 5), ("Bark", Bark("Acacia"))).Label("Limbs");
			var branches = g.Group("Limbs", ("Points", tips), ("From", new Vector3(0, 0.61f, 0)), ("Root Scale", new Vector3(0.6f, 0, 0.6f)), ("Radius", 0.02f), ("Reach", 1f),
				("Taper", 0.45f), ("Sides", 4), ("Bark", Bark("Acacia"))).Label("Branches");

			var lower = g.Group("Disc Points", ("Count", 11), ("Radius", 0.55f), ("Height", 0.8f), ("Sag", 0.18f), ("Seed", "Seed"));
			var upper = g.Group("Disc Points", ("Count", 5), ("Radius", 0.3f), ("Height", 0.86f), ("Seed", g.Math("Add", "Seed", 3f)));
			var umbrella = g.Group("Leaf Clusters", ("Points", lower), ("Colour", "Colour"), ("Size", new Vector3(0.215f, 0.097f, 0.215f)), ("Scale Min", 0.88f),
				("Scale Max", 1.12f), ("Detail", 1), ("Seed", "Seed")).Label("Umbrella");
			var crown = g.Group("Leaf Clusters", ("Points", upper), ("Colour", g.Mix(0.25f, "Colour", Sunny)), ("Size", new Vector3(0.175f, 0.07f, 0.175f)),
				("Scale Min", 0.88f), ("Scale Max", 1.12f), ("Detail", 0), ("Lumpiness", 0.1f), ("Seed", g.Math("Add", "Seed", 7f))).Label("Top layer");
			return (new List<V> { trunk, limbs, branches }, new List<V> { umbrella, crown });
		}

		/// Palm: a tall ringed trunk curving as it leans, a crown of arching fronds, a bunch of coconuts under them
		private static (List<V> Wood, List<V> Leaves) Palm(G g)
		{
			var lean = g.VMath("Scale", g.N("Utility/Vector Rotate", ("Vector", new Vector3(1, 0, 0)), ("Axis", Vector3.up),
				("Angle", g.Random("Float", 0f, 360f, 1, false))), scale: g.Random("Float", 0.06f, 0.17f, 2, false));
			var tall = g.Random("Float", 0.74f, 0.82f, 3, false);

			// The trunk: 9 rings, each a ledge (wider and darker at its foot) every fourth point up a 37-point curve,
			// leaning more towards the top
			var line = g.N("Curve/Curve Line", ("Start", new Vector3(0, -0.01f, 0)), ("End", g.Vec(0f, tall, 0f)), ("Resolution", 37));
			var param = g.N("Input/Spline Parameter");
			var t = V.Of(param, "Factor");
			var curved = g.N("Geometry/Set Position", ("Geometry", line), ("Offset", V.Of(g.VMath("Scale", V.Of(lean, "Vector"), scale: g.Math("Multiply", t, t)), "Vector")));
			var ledge = g.N("Utility/Compare", ("A", g.Math("Modulo", V.Of(param, "Index"), 4f)), ("B", 0f)).Setting("Operation", "Equal");
			var radius = g.Math("Multiply", g.N("Utility/Map Range", ("Value", t), ("To Min", 0.034f), ("To Max", 0.024f)),
				V.Of(g.N("Utility/Switch", ("Switch", ledge), ("False", 1f), ("True", 1.18f)), "Output"));
			var ringed = g.N("Curve/Set Curve Radius", ("Curve", V.Of(curved, "Geometry")), ("Radius", radius));
			var bands = g.N("Mesh/Set Color", ("Geometry", ringed), ("Color", V.Of(g.N("Utility/Switch", ("Switch", ledge), ("False", Bark("Palm")),
				("True", Bark("Palm") * 0.8f)).Setting("Type", "Color"), "Output"))).Setting("Domain", "Point");
			var trunk = g.N("Curve/Curve to Mesh", ("Curve", bands), ("Profile Curve", g.N("Curve/Curve Circle", ("Resolution", 7), ("Radius", 1f)).Setting("Plane", "XY")));

			var top = V.Of(g.VMath("Add", V.Of(lean, "Vector"), g.Vec(0f, tall, 0f)), "Vector");
			var bulb = g.N("Geometry/Transform", ("Geometry", g.Group("Leaf Cluster", ("Colour", g.Mix(0.5f, Bark("Palm"), g.Mix(0.8f, Black, "Colour"))),
				("Size", new Vector3(0.045f, 0.035f, 0.045f)), ("Detail", 0), ("Lumpiness", 0.1f), ("Seed", "Seed"))), ("Translation", top));

			// Coconuts: three to eight, round the top of the trunk under the fronds
			var nutSpots = g.N("Geometry/Transform", ("Geometry", g.Group("Disc Points", ("Count", g.Random("Int", 3f, 8f, 4, false)), ("Radius", 0.05f),
				("Height", -0.04f), ("Jitter", 0.015f), ("Seed", "Seed"))), ("Translation", top));
			var nut = g.Group("Leaf Cluster", ("Colour", Coconut), ("Size", Vector3.one), ("Detail", 0), ("Lumpiness", 0.06f), ("Seed", "Seed"));
			var nutSize = g.Random("Float", 0.024f, 0.03f, 5, true);
			var nuts = g.N("Point/Realize Instances", ("Geometry", g.N("Point/Instance on Points", ("Points", nutSpots), ("Instance", nut), ("Rotation", Vector3.zero),
				("Scale", g.Vec(nutSize, nutSize, nutSize))))).Label("Coconuts");

			// Fronds: two shapes (rising high and arching over, or spreading lower), alternated round the crown
			var high = g.Group("Frond", ("Length", 0.56f), ("Rise", 45f), ("Width", 0.12f), ("Colour", "Colour"), ("Seed", "Seed"));
			var low = g.Group("Frond", ("Length", 0.52f), ("Rise", 15f), ("Width", 0.12f), ("Colour", g.Mix(0.25f, "Colour", Sunny)), ("Seed", g.Math("Add", "Seed", 1f)));
			var shapes = g.Join(g.N("Point/Instance on Points", ("Points", g.N("Mesh/Points", ("Count", 1))), ("Instance", high), ("Rotation", Vector3.zero)),
				g.N("Point/Instance on Points", ("Points", g.N("Mesh/Points", ("Count", 1))), ("Instance", low), ("Rotation", Vector3.zero)));
			var count = g.Random("Int", 7f, 10f, 6, false);
			var i = g.N("Input/Index");
			var crownSpots = g.N("Mesh/Points", ("Count", count), ("Position", V.Of(g.VMath("Add", top, new Vector3(0, 0.01f, 0)), "Vector")));
			var turn = g.Math("Add", g.Math("Divide", g.Math("Multiply", i, 360f), count), g.Random("Float", -12f, 12f, 7, true));
			var fronds = g.N("Point/Instance on Points", ("Points", crownSpots), ("Instance", shapes), ("Pick Instance", true),
				("Instance Index", g.Math("Modulo", i, 2f)), ("Rotation", g.Vec(0f, turn, 0f)));
			return (new List<V> { trunk }, new List<V> { bulb, nuts, g.N("Point/Realize Instances", ("Geometry", fronds)).Label("Fronds") });
		}

		private static Color Bark(string species) => species switch
		{
			"Birch" => new Color(0.88f, 0.86f, 0.80f),
			"Acacia" => new Color(0.52f, 0.34f, 0.20f),
			"Oak" => new Color(0.46f, 0.31f, 0.19f),
			"Willow" => new Color(0.44f, 0.29f, 0.18f),
			"Palm" => new Color(0.52f, 0.45f, 0.36f),
			"Poplar" => new Color(0.58f, 0.56f, 0.50f),
			"Beech" => new Color(0.56f, 0.56f, 0.53f),
			"Umbrella Pine" => new Color(0.46f, 0.32f, 0.22f),
			"Larch" => new Color(0.42f, 0.30f, 0.22f),
			_ => new Color(0.40f, 0.27f, 0.17f),
		};

		// ---- Graph-building shorthand ---------------------------------------------------------------------------

		/// A value for a port: a constant, a graph input (by name), or a node's output (its first, or a named one)
		private readonly struct V
		{
			private readonly object _constant;
			private readonly string _input;
			private readonly GraphBuilder.NodeRef _node;
			private readonly string _port;

			private V(object constant, string input, GraphBuilder.NodeRef node, string port)
			{
				_constant = constant;
				_input = input;
				_node = node;
				_port = port;
			}

			public static implicit operator V(float f) => new(f, null, default, null);
			public static implicit operator V(int i) => new(i, null, default, null);
			public static implicit operator V(bool b) => new(b, null, default, null);
			public static implicit operator V(Vector3 v) => new(v, null, default, null);
			public static implicit operator V(Color c) => new(c, null, default, null);
			public static implicit operator V(string input) => new(null, input, default, null);
			public static implicit operator V(GraphBuilder.NodeRef n) => new(null, null, n, NodeRegistry.Create(n.Data.type, n.Data).Outputs[0].Name);
			public static V Of(GraphBuilder.NodeRef n, string port) => new(null, null, n, port);

			/// A text constant (a bare string means a graph input)
			public static V Text(string text) => new(text, null, default, null);


			public GraphBuilder.NodeRef To(GraphBuilder.NodeRef target, string port)
			{
				if (_port != null)
				{
					return target.From(_node, _port, port);
				}

				if (_input != null)
				{
					return target.FromInput(_input, port);
				}

				return _constant switch
				{
					float f => target.Set(port, f),
					int i => target.Set(port, i),
					bool b => target.Set(port, b),
					Vector3 v => target.Set(port, v),
					Color c => target.Set(port, c),
					string t => target.Set(port, t),
					_ => target,
				};
			}

			public void ToOutput(GraphBuilder b)
			{
				if (_port != null)
				{
					b.Output(_node, _port);
				}
			}
		}

		/// Node-making helpers for one graph
		private sealed class G
		{
			public readonly GraphBuilder B;
			public G(GraphBuilder b) => B = b;

			public GraphBuilder.NodeRef N(string type, params (string Port, V Value)[] inputs) => Wire(B.Node(type), inputs);

			public GraphBuilder.NodeRef Wire(GraphBuilder.NodeRef n, params (string Port, V Value)[] inputs)
			{
				foreach (var (port, value) in inputs)
				{
					value.To(n, port);
				}

				return n;
			}

			public GraphBuilder.NodeRef Math(string op, V a, V b = default, V c = default) =>
				N("Utility/Math", ("A", a), ("B", b), ("C", c)).Setting("Operation", op);

			public GraphBuilder.NodeRef VMath(string op, V a, V b = default, V c = default, V scale = default) =>
				N("Utility/Vector Math", ("A", a), ("B", b), ("C", c), ("Scale", scale)).Setting("Operation", op);

			public GraphBuilder.NodeRef Vec(V x, V y, V z) => N("Utility/Combine XYZ", ("X", x), ("Y", y), ("Z", z));

			public GraphBuilder.NodeRef Mix(V factor, V a, V b) => N("Utility/Mix", ("Factor", factor), ("A", a), ("B", b)).Setting("Type", "Color");

			/// A random value from the graph's Seed (salt picks which); per element varies by Index, otherwise one
			/// value for the whole graph. ID is always wired (an unconnected ID is ignored)
			public GraphBuilder.NodeRef Random(string type, V min, V max, int salt, bool perElement) =>
				N("Input/Random Value", ("Min", min), ("Max", max), ("ID", perElement ? N("Input/Index") : N("Input/Integer", ("Value", 0))),
					("Seed", Math("Add", "Seed", 101f * salt))).Setting("Type", type);

			public GraphBuilder.NodeRef RandomVector(Vector3 min, Vector3 max, int salt, bool perElement) =>
				N("Input/Random Value", ("Min Vector", min), ("Max Vector", max), ("ID", perElement ? N("Input/Index") : N("Input/Integer", ("Value", 0))),
					("Seed", Math("Add", "Seed", 101f * salt))).Setting("Type", "Vector");

			/// A part graph as a Node Group
			public GraphBuilder.NodeRef Group(string part, params (string Port, V Value)[] inputs) =>
				Wire(B.Node("Group/Node Group").Set("Graph", Parts[part]).Label(part), inputs);

			/// Joins any number of geometries, in eights (Join Geometry has eight inputs)
			public GraphBuilder.NodeRef Join(params V[] parts)
			{
				if (parts.Length > 8)
				{
					var groups = new List<V>();
					for (var i = 0; i < parts.Length; i += 8)
					{
						groups.Add(Join(parts.Skip(i).Take(8).ToArray()));
					}

					return Join(groups.ToArray());
				}

				var join = B.Node("Geometry/Join Geometry");
				for (var i = 0; i < parts.Length; i++)
				{
					parts[i].To(join, "Geometry " + (i + 1));
				}

				return join;
			}
		}

		// ---- Lineup render -------------------------------------------------------------------------------------

		/// Renders every species, seeds side by side at height metres, into one sheet (four species across, in
		/// TreeNode.Species' order, the reference sheet's eight first), in a temporary scene of its own with its own
		/// sun and camera, closed unsaved; the open scenes' lights are off meanwhile (they light every scene, however
		/// far off). Slow-ish (a second or two): run it from an editor job, not a bare eval.
		public static string RenderLineup(string path, int seeds = 3, float height = 10, int tileWidth = 800, int tileHeight = 520)
		{
			var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			var meshes = new List<Mesh>();
			var others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			try
			{
				foreach (var l in others)
				{
					l.enabled = false;
				}

				GameObject Make(string name)
				{
					var go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				var sun = Make("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.0f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(42, -35, 0);

				// Matt dark ground in the trees' own vertex-colour material (the default Lit plane mirrors the sky)
				var ground = new Mesh { name = "Lineup ground" };
				meshes.Add(ground);
				var g = 200f;
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				ground.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
				var dark = new Color(0.2f, 0.2f, 0.2f);
				ground.colors = new[] { dark, dark, dark, dark };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				var plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;

				var cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.17f, 0.17f, 0.18f);
				cam.fieldOfView = 34;
				cam.farClipPlane = 500;
				cam.scene = scene;
				var rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				var rows = (TreeNode.Species.Length + 3) / 4;
				var sheet = new Texture2D(tileWidth * 4, tileHeight * rows, TextureFormat.RGB24, false);
				var blank = new Color[sheet.width * sheet.height];
				for (var i = 0; i < blank.Length; i++)
				{
					blank[i] = cam.backgroundColor;
				}

				sheet.SetPixels(blank);
				var spacing = height * 1.45f;

				for (var s = 0; s < TreeNode.Species.Length; s++)
				{
					var species = TreeNode.Species[s];
					var graph = Load(species) ?? Create(species);
					var row = Make(species);
					row.transform.position = Far;
					for (var seed = 1; seed <= seeds; seed++)
					{
						var holder = Make($"{species} {seed}");
						holder.transform.SetParent(row.transform, false);
						holder.transform.localPosition = new Vector3((seed - (seeds + 1) * 0.5f) * spacing, 0, 0);
						holder.transform.localScale = Vector3.one * height;
						var output = graph.Build(new Dictionary<string, object> { ["Seed"] = seed });
						foreach (var part in output.Meshes)
						{
							meshes.Add(part.Mesh);
						}

						output.Build(holder.transform, null, colliders: false);
					}

					cam.transform.position = Far + new Vector3(0, height * 0.5f, -height * 4.6f);
					cam.transform.LookAt(Far + new Vector3(0, height * 0.45f, 0));
					cam.Render();
					RenderTexture.active = rt;
					sheet.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), (s % 4) * tileWidth, (rows - 1 - s / 4) * tileHeight);
					RenderTexture.active = null;
					Object.DestroyImmediate(row);
				}

				sheet.Apply();
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllBytes(path, sheet.EncodeToPNG());
				Object.DestroyImmediate(sheet);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
				return "ok " + path;
			}
			finally
			{
				foreach (var m in meshes)
				{
					Object.DestroyImmediate(m);
				}

				foreach (var l in others)
				{
					if (l != null)
					{
						l.enabled = true;
					}
				}

				EditorSceneManager.CloseScene(scene, true);
			}
		}

		/// A graph's structure as text: its nodes (Node Groups by the part they load) and, for each part it loads,
		/// the same one level down. For reports and for checking the hierarchy.
		public static string Describe(GeometryGraph graph, int depth = 0)
		{
			var text = new System.Text.StringBuilder();
			var pad = new string(' ', depth * 2);
			text.AppendLine($"{pad}{graph.name}: {graph.nodes.Count} nodes");
			foreach (var group in graph.nodes.GroupBy(n => n.type == "Group/Node Group" || n.type == "Group/Repeat" ? n.type + " " + (n.label ?? "") : n.type).OrderBy(x => x.Key))
			{
				text.AppendLine($"{pad}  {group.Count()} x {group.Key}");
			}

			if (depth < 2)
			{
				var loaded = graph.nodes.SelectMany(n => n.defaults).Select(d => d.obj as GeometryGraph).Where(p => p != null).Distinct();
				foreach (var part in loaded)
				{
					text.Append(Describe(part, depth + 1));
				}
			}

			return text.ToString();
		}
	}
}
