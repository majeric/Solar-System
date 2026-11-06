using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// Bushes of many styles as graphs (Majeric, 2026-10-07: "I think we need more bush types"), for Humble Abode's
	/// wild: a broadleaf shrub, hazel, holly, hawthorn, gorse, juniper, heather, arctic willow, lavender, thornbush,
	/// a tropical understorey (banana and heliconia) and bramble. Each is built from the tree graphs' shared parts
	/// (Leaf Clusters, Crown Shell, Disc Points, Limbs, Trunk, Strand, Conifer Tier, Unit Height), stands with its foot
	/// on y = 0 and its top at y = 1 (the wild scales it to its height), has a Seed and a Colour input and, where a
	/// second colour leads, an accent input (flowers, berries, catkins). Low poly (under BudgetTriangles), flat
	/// shaded, vertex coloured. BushPrototypeBaker (Humble Abode's editor code) bakes them into the instance library.
	public static class BushGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Bushes";

		/// Every bush's triangles at most (the CC0 bushes are about this; the wild scatters thousands)
		public const int BudgetTriangles = 600;

		public static readonly string[] Styles =
		{
			"Broadleaf Shrub", "Hazel", "Holly", "Hawthorn", "Gorse", "Juniper", "Heather", "Arctic Willow", "Lavender", "Thornbush",
			"Tropical Understorey", "Bramble",
		};

		/// The accent input each style has (flowers, berries, catkins), with its default; styles not listed have none
		public static readonly Dictionary<string, (string Input, Color Colour)> Accents = new()
		{
			["Hazel"] = ("Catkin Colour", new Color(0.86f, 0.82f, 0.42f)),
			["Holly"] = ("Berry Colour", new Color(0.80f, 0.08f, 0.06f)),
			["Hawthorn"] = ("Blossom Colour", new Color(0.97f, 0.95f, 0.90f)),
			["Gorse"] = ("Flower Colour", new Color(0.98f, 0.80f, 0.10f)),
			["Heather"] = ("Flower Colour", new Color(0.66f, 0.38f, 0.66f)),
			["Arctic Willow"] = ("Catkin Colour", new Color(0.92f, 0.90f, 0.76f)),
			["Lavender"] = ("Flower Colour", new Color(0.50f, 0.40f, 0.78f)),
			["Tropical Understorey"] = ("Flower Colour", new Color(0.92f, 0.32f, 0.10f)),
			["Bramble"] = ("Berry Colour", new Color(0.22f, 0.08f, 0.20f)),
		};

		/// Each style's leaf colour (the Colour input's default)
		public static readonly Dictionary<string, Color> Leaves = new()
		{
			["Broadleaf Shrub"] = new Color(0.34f, 0.54f, 0.20f),
			["Hazel"] = new Color(0.42f, 0.60f, 0.22f),
			["Holly"] = new Color(0.12f, 0.30f, 0.15f),
			["Hawthorn"] = new Color(0.30f, 0.50f, 0.20f),
			["Gorse"] = new Color(0.22f, 0.36f, 0.16f),
			["Juniper"] = new Color(0.22f, 0.38f, 0.33f),
			["Heather"] = new Color(0.32f, 0.38f, 0.22f),
			["Arctic Willow"] = new Color(0.52f, 0.60f, 0.44f),
			["Lavender"] = new Color(0.50f, 0.58f, 0.46f),
			["Thornbush"] = new Color(0.50f, 0.52f, 0.26f),
			["Tropical Understorey"] = new Color(0.36f, 0.62f, 0.20f),
			["Bramble"] = new Color(0.26f, 0.44f, 0.18f),
		};

		/// How tall each is shown on the render sheet (m): about its height in the wild
		public static readonly Dictionary<string, float> ShownHeight = new()
		{
			["Broadleaf Shrub"] = 1.4f, ["Hazel"] = 2.2f, ["Holly"] = 1.8f, ["Hawthorn"] = 1.8f, ["Gorse"] = 1.3f, ["Juniper"] = 1.6f,
			["Heather"] = 0.5f, ["Arctic Willow"] = 0.4f, ["Lavender"] = 0.7f, ["Thornbush"] = 1.6f, ["Tropical Understorey"] = 2.2f, ["Bramble"] = 1.2f,
		};

		private static readonly Color Black = new(0, 0, 0, 1);
		private static readonly Color Sunny = new(0.86f, 0.92f, 0.42f);
		// Wood and stems: alpha 0, so the leaves' dapple passes them by (LeafDapple)
		private static readonly Color Bark = new(0.40f, 0.30f, 0.21f, 0);
		private static readonly Color Cane = new(0.45f, 0.24f, 0.22f, 0);
		private static readonly Color Pseudostem = new(0.44f, 0.46f, 0.24f, 0);

		/// True while CreateAll saves assets; false builds every graph in memory (tests, renders of unsaved code)
		private static bool _save;

		[MenuItem("Tools/Geometry Nodes/Create Bush Graphs")]
		public static void CreateAllMenu()
		{
			Dictionary<string, GeometryGraph> made = CreateAll();
			Debug.Log($"Made {made.Count} bush graphs in {Folder}");
		}

		/// Makes (or remakes, keeping their asset ids) every bush graph; save false builds them in memory only.
		/// Returns them by style.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				Directory.CreateDirectory(Folder);
			}
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			foreach (string style in Styles)
			{
				all[style] = Make(style);
			}
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		public static GeometryGraph Load(string style) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{style}.asset"));

		private static GeometryGraph Make(string style)
		{
			void Build(GraphBuilder b)
			{
				b.Parameter("Seed", ValueKind.Int, 1, 0, 100, hasRange: true, tooltip: "Grows a different bush");
				b.Parameter("Colour", ValueKind.Color, Leaves[style], tooltip: "The leaves' main colour; lighter and darker greens are made from it");
				if (Accents.TryGetValue(style, out (string Input, Color Colour) accent))
				{
					b.Parameter(accent.Input, ValueKind.Color, accent.Colour, tooltip: "The flowers', berries' or catkins' colour");
				}
				G g = new G(b);
				List<V> parts = style switch
				{
					"Broadleaf Shrub" => BroadleafShrub(g),
					"Hazel" => Hazel(g),
					"Holly" => Holly(g),
					"Hawthorn" => Hawthorn(g),
					"Gorse" => Gorse(g),
					"Juniper" => Juniper(g),
					"Heather" => Heather(g),
					"Arctic Willow" => ArcticWillow(g),
					"Lavender" => Lavender(g),
					"Thornbush" => Thornbush(g),
					"Tropical Understorey" => TropicalUnderstorey(g),
					_ => Bramble(g),
				};
				Finish(g, parts);
			}

			if (_save)
			{
				return GeometryNodesExamples.CreateGraphAt($"{Folder}/{style}.asset", Build);
			}
			GraphBuilder fresh = GraphBuilder.New(style);
			fresh.Graph.hideFlags = HideFlags.DontSave;
			Build(fresh);
			return fresh.Graph;
		}

		// ---- Styles -------------------------------------------------------------------------------------------

		/// A rounded broadleaf shrub (privet, box, laurel): a dome of big leaf clusters on a few short stems
		private static List<V> BroadleafShrub(G g)
		{
			V ends = g.Shell(4, new Vector3(0, 0.45f, 0), new Vector3(0.35f, 0.25f, 0.35f), 0, 0, 1).Label("Stem ends");
			V stems = g.Stems(ends, new Vector3(0, 0.02f, 0), Vector3.zero, 0.035f, 0.8f, 0.4f, Bark);
			V shell = g.Shell(6, new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.33f, 0.5f), -0.6f, 0.15f, 2);
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.3f, 0.25f, 0.3f), 1, 0.12f, 3).Label("Leaves");
			return new List<V> { stems, leaves };
		}

		/// Hazel: a vase of slender stems from one stool, open between them, small clusters up their tops and pale
		/// catkins hanging from the twigs
		private static List<V> Hazel(G g)
		{
			V tips = g.Shell(7, new Vector3(0, 0.62f, 0), new Vector3(0.45f, 0.35f, 0.45f), -0.1f, 0.1f, 1).Label("Stem tips");
			V stems = g.Stems(tips, Vector3.zero, new Vector3(0.15f, 0, 0.15f), 0.022f, 0.95f, 0.35f, Bark);
			V shell = g.Shell(12, new Vector3(0, 0.62f, 0), new Vector3(0.5f, 0.36f, 0.5f), -0.35f, 0.25f, 2);
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.17f, 0.13f, 0.17f), 0, 0.15f, 3).Label("Leaves");
			V hang = g.Shell(8, new Vector3(0, 0.6f, 0), new Vector3(0.48f, 0.34f, 0.48f), -0.5f, 0, 4);
			V catkins = g.Spikes(hang, "Catkin Colour", 0.09f, 0.13f, 0.03f, false, 5).Label("Catkins");
			return new List<V> { stems, leaves, catkins };
		}

		/// Holly: a dense, dark, upright cone of spiky (very lumpy) clusters on a short trunk, red berries over it
		private static List<V> Holly(G g)
		{
			V trunk = g.Trunk(new Vector3(0, 0.2f, 0), 0.035f, 0.028f, Bark);
			V outer = g.Shell(9, new Vector3(0, 0.55f, 0), new Vector3(0.36f, 0.5f, 0.36f), -0.75f, 0.2f, 1);
			V inner = g.Shell(5, new Vector3(0, 0.5f, 0), new Vector3(0.24f, 0.38f, 0.24f), -0.6f, 0.1f, 2);
			V leaves = g.Clusters(g.Join(outer, inner), "Colour", new Vector3(0.24f, 0.24f, 0.24f), 0, 0.35f, 3).Label("Leaves");
			V spots = g.Shell(7, new Vector3(0, 0.55f, 0), new Vector3(0.38f, 0.5f, 0.38f), -0.5f, 0, 4);
			V berries = g.Dots(spots, "Berry Colour", 0.035f, 0.045f, 5).Label("Berries");
			return new List<V> { trunk, leaves, berries };
		}

		/// Hawthorn (and blackthorn): a wide, dense thicket of tangled stems under flattened clusters, frothed
		/// with blossom over the top
		private static List<V> Hawthorn(G g)
		{
			V ends = g.Shell(6, new Vector3(0, 0.5f, 0), new Vector3(0.6f, 0.35f, 0.6f), -0.3f, 0.2f, 1).Label("Stem ends");
			V stems = g.Stems(ends, new Vector3(0, 0.03f, 0), new Vector3(-0.4f, 0, -0.4f), 0.025f, 0.9f, 0.4f, Bark);
			V shell = g.Shell(10, new Vector3(0, 0.5f, 0), new Vector3(0.68f, 0.36f, 0.68f), -0.6f, 0.2f, 2);
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.24f, 0.18f, 0.24f), 0, 0.2f, 3).Label("Leaves");
			V tops = g.Shell(12, new Vector3(0, 0.52f, 0), new Vector3(0.7f, 0.4f, 0.7f), -0.2f, 0, 4);
			V blossom = g.Clusters(tops, "Blossom Colour", new Vector3(0.08f, 0.06f, 0.08f), 0, 0.2f, 5).Label("Blossom");
			return new List<V> { stems, leaves, blossom };
		}

		/// Gorse (and broom): a mound of small, very spiky dark clusters studded with yellow flowers
		private static List<V> Gorse(G g)
		{
			V shell = g.Shell(12, new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.45f, 0.6f), -0.65f, 0.2f, 1);
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.2f, 0.2f, 0.2f), 0, 0.5f, 2).Label("Spines");
			V tops = g.Shell(14, new Vector3(0, 0.47f, 0), new Vector3(0.62f, 0.47f, 0.62f), -0.3f, 0, 3);
			V flowers = g.Clusters(tops, "Flower Colour", new Vector3(0.07f, 0.06f, 0.07f), 0, 0.2f, 4).Label("Flowers");
			return new List<V> { leaves, flowers };
		}

		/// Juniper: a columnar dark blue-green spire of jagged tiers (the conifers' tier, stacked by Repeat) on a stub
		/// of trunk
		private static List<V> Juniper(G g)
		{
			V trunk = g.Trunk(new Vector3(0, 0.1f, 0), 0.03f, 0.024f, Bark);
			GraphBuilder.NodeRef tiers = g.Random("Int", 5f, 6f, 1, false);
			GraphBuilder.NodeRef stack = g.B.Node("Group/Repeat").Set("Graph", G.Part("Conifer Tier")).Label("Tiers");
			g.Wire(stack, ("Iterations", tiers), ("Tiers", tiers), ("Bottom Radius", 0.2f), ("Top Radius", 0.06f), ("Droop", 0.2f), ("Notch", 0.5f),
				("Points", 8), ("Tier Height", 0.32f), ("Seed", "Seed"), ("Colour", "Colour"));
			return new List<V> { trunk, stack };
		}

		/// Heather (and heath): a low, wide mound of dark clusters under a cap of small purple flower clusters
		private static List<V> Heather(G g)
		{
			V shell = g.Shell(9, new Vector3(0, 0.3f, 0), new Vector3(0.85f, 0.4f, 0.85f), -0.5f, 0.15f, 1);
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.3f, 0.2f, 0.3f), 0, 0.25f, 2).Label("Leaves");
			V tops = g.Shell(16, new Vector3(0, 0.34f, 0), new Vector3(0.88f, 0.45f, 0.88f), 0, 0, 3);
			V flowers = g.Clusters(tops, "Flower Colour", new Vector3(0.12f, 0.08f, 0.12f), 0, 0.2f, 4).Label("Flowers");
			return new List<V> { leaves, flowers };
		}

		/// Arctic (dwarf) willow: a mat of stems creeping out from the root under flat grey-green clusters, silky
		/// catkins standing up from it
		private static List<V> ArcticWillow(G g)
		{
			V ends = g.Disc(6, 0.6f, 0.16f, 0.1f, 0.02f, 1).Label("Stem ends");
			V stems = g.Stems(ends, new Vector3(0, 0.03f, 0), Vector3.zero, 0.025f, 0.95f, 0.4f, Bark);
			V spots = g.Disc(11, 0.62f, 0.24f, 0.12f, 0.04f, 2);
			V leaves = g.Clusters(spots, "Colour", new Vector3(0.22f, 0.11f, 0.22f), 0, 0.15f, 3).Label("Leaves");
			V stand = g.Disc(8, 0.5f, 0.3f, 0.1f, 0.02f, 4);
			V catkins = g.Spikes(stand, "Catkin Colour", 0.1f, 0.15f, 0.045f, true, 5).Label("Catkins");
			return new List<V> { stems, leaves, catkins };
		}

		/// Lavender (and rosemary, the maquis): a grey-green cushion bristling with upright purple flower spikes
		private static List<V> Lavender(G g)
		{
			V shell = g.Shell(7, new Vector3(0, 0.22f, 0), new Vector3(0.45f, 0.22f, 0.45f), -0.5f, 0.1f, 1);
			V cushion = g.Clusters(shell, "Colour", new Vector3(0.22f, 0.16f, 0.22f), 0, 0.15f, 2).Label("Cushion");
			V tops = g.Shell(26, new Vector3(0, 0.3f, 0), new Vector3(0.42f, 0.3f, 0.42f), 0.15f, 0, 3);
			V spikes = g.Spikes(tops, "Flower Colour", 0.3f, 0.45f, 0.035f, true, 4).Label("Flower spikes");
			return new List<V> { cushion, spikes };
		}

		/// Thornbush (dry acacia scrub): bare stems fanning up from the root to a flat, sparse, olive top, the wood
		/// showing beneath
		private static List<V> Thornbush(G g)
		{
			V ends = g.Disc(6, 0.55f, 0.72f, 0.1f, 0.03f, 1).Label("Stem ends");
			V stems = g.Stems(ends, new Vector3(0, 0.02f, 0), new Vector3(0.15f, 0, 0.15f), 0.025f, 1, 0.4f, Bark);
			V lower = g.Disc(9, 0.7f, 0.8f, 0.15f, 0.02f, 2);
			V top = g.Clusters(lower, "Colour", new Vector3(0.26f, 0.1f, 0.26f), 0, 0.12f, 3).Label("Top");
			V upper = g.Disc(4, 0.35f, 0.86f, 0, 0.02f, 4);
			V crown = g.Clusters(upper, g.Mix(0.25f, "Colour", Sunny), new Vector3(0.22f, 0.08f, 0.22f), 0, 0.1f, 5).Label("Top layer");
			return new List<V> { stems, top, crown };
		}

		/// Tropical understorey (banana, heliconia): broad paddle leaves leaning out of a short green pseudostem,
		/// a few upright red-orange flower spikes among them
		private static List<V> TropicalUnderstorey(G g)
		{
			V stem = g.Trunk(new Vector3(0, 0.22f, 0), 0.045f, 0.035f, Pseudostem);
			V paddle = g.N("Geometry/Transform", ("Geometry", g.Cluster("Colour", new Vector3(0.12f, 0.5f, 0.03f), 0.05f, 1)), ("Translation", new Vector3(0, 0.48f, 0)));
			V sunny = g.N("Geometry/Transform", ("Geometry", g.Cluster(g.Mix(0.3f, "Colour", Sunny), new Vector3(0.12f, 0.46f, 0.03f), 0.05f, 2)),
				("Translation", new Vector3(0, 0.44f, 0)));
			V shapes = g.Join(g.Single(paddle), g.Single(sunny));
			V spots = g.N("Mesh/Points", ("Count", g.Random("Int", 6f, 8f, 3, false)), ("Position", new Vector3(0, 0.12f, 0)));
			GraphBuilder.NodeRef i = g.N("Input/Index");
			V tilt = g.Random("Float", 18f, 55f, 4, true);
			V heading = g.Math("Add", g.Math("Multiply", i, 137.5f), g.Random("Float", -15f, 15f, 5, true));
			V size = g.Random("Float", 0.75f, 1.1f, 6, true);
			V leaves = g.N("Point/Realize Instances", ("Geometry", g.N("Point/Instance on Points", ("Points", spots), ("Instance", shapes), ("Pick Instance", true),
				("Instance Index", g.Math("Modulo", i, 2f)), ("Rotation", g.Vec(tilt, heading, 0f)), ("Scale", g.Vec(size, size, size))))).Label("Leaves");
			V flowerSpots = g.Disc(3, 0.12f, 0.32f, 0, 0.03f, 7);
			V flower = g.Cluster("Flower Colour", new Vector3(0.05f, 0.17f, 0.05f), 0.25f, 8);
			V flowers = g.N("Point/Realize Instances", ("Geometry", g.N("Point/Instance on Points", ("Points", flowerSpots), ("Instance", flower),
				("Rotation", Vector3.zero)))).Label("Flowers");
			return new List<V> { stem, leaves, flowers };
		}

		/// Bramble: arching canes rooting again at their tips, leaf clusters along them and dark berries
		private static List<V> Bramble(G g)
		{
			GraphBuilder.NodeRef line = g.N("Curve/Curve Line", ("Start", Vector3.zero), ("End", new Vector3(1, 0, 0)), ("Resolution", 6));
			V x = V.Of(g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Position"))), "X");
			V arch = g.Vec(g.Math("Multiply", x, 0.85f), g.Math("Multiply", g.Math("Multiply", x, g.Math("Subtract", 1f, x)), 2.2f), 0f);
			GraphBuilder.NodeRef arched = g.N("Geometry/Set Position", ("Geometry", line), ("Position", arch));
			GraphBuilder.NodeRef thin = g.N("Curve/Set Curve Radius", ("Curve", V.Of(arched, "Geometry")), ("Radius", 0.016f));
			GraphBuilder.NodeRef profile = g.N("Curve/Curve Circle", ("Resolution", 3), ("Radius", 1f)).Setting("Plane", "XY");
			GraphBuilder.NodeRef cane = g.N("Mesh/Set Color", ("Geometry", g.N("Curve/Curve to Mesh", ("Curve", thin), ("Profile Curve", profile))), ("Color", Cane))
				.Setting("Domain", "Face");
			V roots = g.N("Mesh/Points", ("Count", g.Random("Int", 5f, 7f, 1, false)));
			GraphBuilder.NodeRef i = g.N("Input/Index");
			V heading = g.Math("Add", g.Math("Multiply", i, 137.5f), g.Random("Float", -15f, 15f, 2, true));
			V size = g.Random("Float", 0.75f, 1.1f, 3, true);
			V canes = g.N("Point/Realize Instances", ("Geometry", g.N("Point/Instance on Points", ("Points", roots), ("Instance", cane),
				("Rotation", g.Vec(0f, heading, 0f)), ("Scale", g.Vec(size, size, size))))).Label("Canes");
			V shell = g.Shell(8, new Vector3(0, 0.36f, 0), new Vector3(0.6f, 0.26f, 0.6f), -0.5f, 0.15f, 4);
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.2f, 0.14f, 0.2f), 0, 0.2f, 5).Label("Leaves");
			V spots = g.Shell(8, new Vector3(0, 0.36f, 0), new Vector3(0.62f, 0.28f, 0.62f), -0.4f, 0, 6);
			V berries = g.Dots(spots, "Berry Colour", 0.03f, 0.04f, 7).Label("Berries");
			return new List<V> { canes, leaves, berries };
		}

		/// The parts joined, set down with their lowest point on y = 0, then scaled to unit height about the ground
		private static void Finish(G g, List<V> parts)
		{
			GraphBuilder.NodeRef joined = g.Join(parts.ToArray()).Label("Bush");
			GraphBuilder.NodeRef box = g.N("Geometry/Bounding Box", ("Geometry", joined));
			V low = V.Of(g.N("Utility/Separate XYZ", ("Vector", V.Of(box, "Min"))), "Y");
			GraphBuilder.NodeRef settled = g.N("Geometry/Transform", ("Geometry", joined), ("Translation", g.Vec(0f, g.Math("Multiply", low, -1f), 0f))).Label("Foot on the ground");
			GraphBuilder.NodeRef unit = g.Wire(g.B.Node("Group/Node Group").Set("Graph", G.Part("Unit Height")), ("Geometry", settled)).Label("Unit Height");
			V.Of(unit, "Geometry").ToOutput(g.B);
		}

		// ---- Baking -------------------------------------------------------------------------------------------

		/// A bush as one vertex-coloured, flat-shaded mesh at unit height (foot at the origin), for instancing
		public static Mesh BakeNear(GeometryGraph graph, int seed, string name)
		{
			GraphResult result = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = seed });
			if (!result.Ok)
			{
				throw new InvalidOperationException($"{graph.name} {seed}: " + string.Join("; ", result.Errors));
			}
			List<GeometryOutput.MeshPart> parts = GeometryOutput.ToMeshes(result.Geometry.Mesh);
			CombineInstance[] combine = parts.Select(p => new CombineInstance { mesh = p.Mesh, transform = Matrix4x4.identity }).ToArray();
			Mesh mesh = new Mesh { name = name };
			mesh.CombineMeshes(combine, true, true);
			foreach (GeometryOutput.MeshPart part in parts)
			{
				Object.DestroyImmediate(part.Mesh);
			}
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A far-away stand-in for a bush: a six-sided dome over its footprint in its mean colour, darker
		/// underneath, a few dozen triangles
		public static Mesh BakeFar(Mesh near, string name)
		{
			Bounds b = near.bounds;
			Color mean = MeanColour(near);
			Vector3 centre = new Vector3(b.center.x, 0, b.center.z);
			float height = b.max.y;
			float radius = Mathf.Max(b.extents.x, b.extents.z) * 0.9f;
			const int sides = 6;
			Vector3 Ring(float y, float r, int k) => centre + new Vector3(Mathf.Cos(k * Mathf.PI * 2 / sides) * r, y, Mathf.Sin(k * Mathf.PI * 2 / sides) * r);

			List<Vector3> vertices = new List<Vector3>();
			List<Color> colours = new List<Color>();
			List<int> triangles = new List<int>();
			void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color c)
			{
				int k = vertices.Count;
				vertices.AddRange(new[] { p0, p1, p2, p3 });
				colours.AddRange(new[] { c, c, c, c });
				triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
			}

			float[] ys = { 0, height * 0.4f, height * 0.8f, height };
			float[] rs = { radius * 0.7f, radius, radius * 0.7f, 0.01f };
			float[] shade = { 0.78f, 0.92f, 1 };
			for (int band = 0; band < 3; band++)
			{
				for (int k = 0; k < sides; k++)
				{
					Quad(Ring(ys[band], rs[band], k), Ring(ys[band + 1], rs[band + 1], k), Ring(ys[band + 1], rs[band + 1], k + 1), Ring(ys[band], rs[band], k + 1),
						mean * shade[band]);
				}
			}

			Mesh mesh = new Mesh { name = name };
			mesh.SetVertices(vertices);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		/// The mean of a mesh's vertex colours, weighted by its triangles' areas
		public static Color MeanColour(Mesh mesh)
		{
			Vector3[] v = mesh.vertices;
			Color[] c = mesh.colors;
			int[] t = mesh.triangles;
			Color sum = Color.clear;
			float total = 0;
			for (int k = 0; k + 2 < t.Length; k += 3)
			{
				float area = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]).magnitude;
				Color face = c.Length == v.Length ? (c[t[k]] + c[t[k + 1]] + c[t[k + 2]]) / 3 : Color.white;
				sum += face * area;
				total += area;
			}
			Color mean = total > 0 ? sum / total : Color.white;
			mean.a = 1;
			return mean;
		}

		// ---- Render sheet -------------------------------------------------------------------------------------

		/// The sheet stands well away from the origin, out of everything else's way
		private static readonly Vector3 Far = new(20000, 0, -20000);

		/// Renders each style (three seeds side by side at its shown height) into its own picture in folder, in a
		/// temporary scene with its own sun and camera, the open scenes' lights off meanwhile, closed unsaved. Builds
		/// the graphs in memory from this code. Run it from an editor job. Returns the pictures' paths.
		public static List<string> RenderTiles(string folder, int seeds = 3, int tileWidth = 640, int tileHeight = 420)
		{
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			List<string> written = new List<string>();
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			try
			{
				foreach (Light l in others)
				{
					l.enabled = false;
				}
				GameObject MakeObject(string name)
				{
					GameObject go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				Light sun = MakeObject("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.0f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(40, 200, 0);

				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				const float size = 600;
				ground.vertices = new[] { new Vector3(-size, 0, -size), new Vector3(-size, 0, size), new Vector3(size, 0, size), new Vector3(size, 0, -size) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				Color grass = new Color(0.46f, 0.58f, 0.32f);
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = MakeObject("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;

				Camera cam = MakeObject("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 30;
				cam.farClipPlane = 1000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				Texture2D tile = new Texture2D(tileWidth, tileHeight, TextureFormat.RGB24, false);
				Directory.CreateDirectory(folder);

				foreach (string style in Styles)
				{
					GameObject row = MakeObject(style);
					row.transform.position = Far;
					List<GameObject> holders = new List<GameObject>();
					float width = 0;
					for (int seed = 1; seed <= seeds; seed++)
					{
						GameObject holder = MakeObject($"{style} {seed}");
						holder.transform.SetParent(row.transform, false);
						holder.transform.localScale = Vector3.one * ShownHeight[style];
						GeometryOutput output = graphs[style].Build(new Dictionary<string, object> { ["Seed"] = seed });
						output.Build(holder.transform, null, colliders: false);
						foreach (MeshFilter filter in holder.GetComponentsInChildren<MeshFilter>())
						{
							meshes.Add(filter.sharedMesh);
						}
						holders.Add(holder);
						Vector3 extent = Measure(holder).size;
						width = Mathf.Max(width, Mathf.Max(extent.x, extent.z));
					}
					for (int i = 0; i < holders.Count; i++)
					{
						holders[i].transform.localPosition = new Vector3((i - (holders.Count - 1) * 0.5f) * width * 1.15f, 0, 0);
					}

					Bounds bounds = Measure(row);
					float reach = Mathf.Max(bounds.extents.x / cam.aspect, bounds.extents.y * 1.3f, bounds.extents.z / cam.aspect);
					float distance = reach / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f + bounds.extents.z;
					cam.transform.position = bounds.center + new Vector3(0.35f, 0.4f, 1).normalized * distance;
					cam.transform.LookAt(bounds.center);
					cam.Render();
					RenderTexture.active = rt;
					tile.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), 0, 0);
					tile.Apply();
					RenderTexture.active = null;
					string path = Path.Combine(folder, style + ".png");
					File.WriteAllBytes(path, tile.EncodeToPNG());
					written.Add(path);
					Object.DestroyImmediate(row);
				}

				Object.DestroyImmediate(tile);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
				return written;
			}
			finally
			{
				foreach (Mesh m in meshes)
				{
					if (m != null)
					{
						Object.DestroyImmediate(m);
					}
				}
				foreach (Light l in others)
				{
					if (l != null)
					{
						l.enabled = true;
					}
				}
				foreach (GeometryGraph graph in graphs.Values)
				{
					Object.DestroyImmediate(graph);
				}
				EditorSceneManager.CloseScene(scene, true);
			}
		}

		private static Bounds Measure(GameObject root)
		{
			Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
			if (renderers.Length == 0)
			{
				return new Bounds(root.transform.position, Vector3.zero);
			}
			Bounds bounds = renderers[0].bounds;
			foreach (Renderer r in renderers)
			{
				bounds.Encapsulate(r.bounds);
			}
			return bounds;
		}

		// ---- Graph-building shorthand (as in TreeGraphs) -------------------------------------------------------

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

			/// The node behind this value (for labelling)
			public V Label(string label)
			{
				_node.Label(label);
				return this;
			}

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

		/// Node-making helpers for one graph, and the bush building blocks
		private sealed class G
		{
			public readonly GraphBuilder B;
			public G(GraphBuilder b) => B = b;

			private static readonly Dictionary<string, GeometryGraph> Parts = new();

			/// One of the tree graphs' shared parts (Assets/GeometryNodes/Trees/Parts)
			public static GeometryGraph Part(string name)
			{
				if (!Parts.TryGetValue(name, out GeometryGraph part) || part == null)
				{
					part = TreeGraphs.LoadPart(name);
					if (part == null)
					{
						throw new InvalidOperationException($"The tree part {name} is missing: run Tools > Geometry Nodes > Create Tree Graphs");
					}
					Parts[name] = part;
				}
				return part;
			}

			public GraphBuilder.NodeRef N(string type, params (string Port, V Value)[] inputs) => Wire(B.Node(type), inputs);

			public GraphBuilder.NodeRef Wire(GraphBuilder.NodeRef n, params (string Port, V Value)[] inputs)
			{
				foreach ((string port, V value) in inputs)
				{
					value.To(n, port);
				}
				return n;
			}

			public GraphBuilder.NodeRef Math(string op, V a, V b = default, V c = default) =>
				N("Utility/Math", ("A", a), ("B", b), ("C", c)).Setting("Operation", op);

			public GraphBuilder.NodeRef Vec(V x, V y, V z) => N("Utility/Combine XYZ", ("X", x), ("Y", y), ("Z", z));

			public GraphBuilder.NodeRef Mix(V factor, V a, V b) => N("Utility/Mix", ("Factor", factor), ("A", a), ("B", b)).Setting("Type", "Color");

			/// A random value from the graph's Seed (salt picks which); per element varies by Index, otherwise one
			/// value for the whole graph
			public GraphBuilder.NodeRef Random(string type, V min, V max, int salt, bool perElement) =>
				N("Input/Random Value", ("Min", min), ("Max", max), ("ID", perElement ? N("Input/Index") : N("Input/Integer", ("Value", 0))),
					("Seed", Math("Add", "Seed", 101f * salt))).Setting("Type", type);

			/// A part graph as a Node Group
			public GraphBuilder.NodeRef Group(string part, params (string Port, V Value)[] inputs) =>
				Wire(B.Node("Group/Node Group").Set("Graph", Part(part)).Label(part), inputs);

			/// Joins any number of geometries, in eights (Join Geometry has eight inputs)
			public GraphBuilder.NodeRef Join(params V[] parts)
			{
				if (parts.Length > 8)
				{
					List<V> groups = new List<V>();
					for (int i = 0; i < parts.Length; i += 8)
					{
						groups.Add(Join(parts.Skip(i).Take(8).ToArray()));
					}
					return Join(groups.ToArray());
				}
				GraphBuilder.NodeRef join = B.Node("Geometry/Join Geometry");
				for (int i = 0; i < parts.Length; i++)
				{
					parts[i].To(join, "Geometry " + (i + 1));
				}
				return join;
			}

			/// Points over the upper part of an ellipsoid's shell (Crown Shell): where clusters, flowers or stem ends sit
			public GraphBuilder.NodeRef Shell(int count, Vector3 centre, Vector3 radii, float lowest, float depth, int salt) =>
				Group("Crown Shell", ("Count", count), ("Centre", centre), ("Radii", radii), ("Lowest", lowest), ("Depth", depth), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// Points over a disc (Disc Points) at a height, sagging towards the rim
			public GraphBuilder.NodeRef Disc(int count, float radius, float height, float sag, float jitter, int salt) =>
				Group("Disc Points", ("Count", count), ("Radius", radius), ("Height", height), ("Sag", sag), ("Jitter", jitter), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// Leaf clusters in three tones on the points (Leaf Clusters); detail 0 is 20 triangles each, 1 is 80
			public GraphBuilder.NodeRef Clusters(V points, V colour, Vector3 size, int detail, float lumpiness, int salt) =>
				Group("Leaf Clusters", ("Points", points), ("Colour", colour), ("Size", size), ("Scale Min", 0.85f), ("Scale Max", 1.15f), ("Detail", detail),
					("Lumpiness", lumpiness), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// One leaf cluster (20 triangles), centred on the origin
			public GraphBuilder.NodeRef Cluster(V colour, Vector3 size, float lumpiness, int salt) =>
				Group("Leaf Cluster", ("Colour", colour), ("Size", size), ("Detail", 0), ("Lumpiness", lumpiness), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// Stems (Limbs) to every point from From plus the point times Root Scale
			public GraphBuilder.NodeRef Stems(V points, Vector3 from, Vector3 rootScale, float radius, float reach, float taper, Color bark) =>
				Group("Limbs", ("Points", points), ("From", from), ("Root Scale", rootScale), ("Radius", radius), ("Reach", reach), ("Taper", taper), ("Sides", 4),
					("Bark", bark)).Label("Stems");

			/// A short trunk or pseudostem (Trunk) from the ground to top
			public GraphBuilder.NodeRef Trunk(Vector3 top, float baseRadius, float topRadius, Color bark) =>
				Group("Trunk", ("Top", top), ("Base Radius", baseRadius), ("Top Radius", topRadius), ("Sides", 5), ("Flare", 0.3f), ("Bark", bark)).Label("Stem");

			/// Small round fruit (berries) on the points, each a leaf cluster of the colour sized between min and max
			public GraphBuilder.NodeRef Dots(V points, V colour, float min, float max, int salt)
			{
				GraphBuilder.NodeRef dot = Group("Leaf Cluster", ("Colour", colour), ("Size", Vector3.one), ("Detail", 0), ("Lumpiness", 0.06f), ("Seed", Math("Add", "Seed", 7f * salt)));
				GraphBuilder.NodeRef size = Random("Float", min, max, salt, true);
				return N("Point/Realize Instances", ("Geometry", N("Point/Instance on Points", ("Points", points), ("Instance", dot), ("Rotation", Vector3.zero),
					("Scale", Vec(size, size, size)))));
			}

			/// Narrow four-sided blades (Strand) on the points, standing up (flower spikes) or hanging (catkins), each
			/// a little lighter or darker than the colour, between min and max long
			public GraphBuilder.NodeRef Spikes(V points, V colour, float min, float max, float width, bool upright, int salt)
			{
				GraphBuilder.NodeRef tone = Mix(Random("Float", 0f, 1f, salt, true), Mix(0.8f, Black, colour), Mix(0.25f, colour, Color.white));
				GraphBuilder.NodeRef coloured = N("Attribute/Store Named Attribute", ("Geometry", points), ("Name", V.Text("color")), ("Value", tone))
					.Setting("Type", "Color").Setting("Domain", "Point");
				GraphBuilder.NodeRef lean = Random("Float", -12f, 12f, salt + 1, true);
				GraphBuilder.NodeRef heading = Random("Float", 0f, 360f, salt + 2, true);
				V rotation = Vec(upright ? (V)Math("Add", lean, 180f) : lean, heading, 0f);
				GraphBuilder.NodeRef length = Random("Float", min, max, salt + 3, true);
				GraphBuilder.NodeRef blades = N("Point/Instance on Points", ("Points", coloured), ("Instance", Group("Strand", ("Length", 1f), ("Width", width))),
					("Rotation", rotation), ("Scale", Vec(1f, length, 1f)));
				return N("Point/Realize Instances", ("Geometry", blades));
			}

			/// One shape on a single point, ready to be one of several instances to pick from
			public GraphBuilder.NodeRef Single(V shape) =>
				N("Point/Instance on Points", ("Points", N("Mesh/Points", ("Count", 1))), ("Instance", shape), ("Rotation", Vector3.zero));
		}
	}
}
