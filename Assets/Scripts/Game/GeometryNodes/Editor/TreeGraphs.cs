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
	/// Regional tree species for Humble Abode's wild (Majeric, 2026-10-07: "I should be able to fly over and say 'Oh,
	/// that's X region'"; "Yes, build new trees"): each a silhouette you'd know from the air, built from the package's
	/// tree parts (Trunk, Limbs, Leaf Clusters, Crown Shell, Disc Points, Conifer Tier, Unit Height). Each stands with
	/// its foot on y = 0 and its top at y = 1 (the wild scales it to its height), has a Seed and a Colour input and,
	/// where a second colour leads, an accent input. Low poly (under BudgetTriangles), flat shaded, vertex coloured.
	/// TreePrototypeBaker (Humble Abode's editor code) bakes them into the instance library. Named WildTreeGraphs, not
	/// TreeGraphs, so the package's TreeGraphs (which BushGraphs loads parts from) isn't hidden in this namespace.
	public static class WildTreeGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Wild Trees";

		/// Every tree's triangles at most (the CC0 trees are 1,700 to 2,900; the wild draws hundreds near the camera)
		public const int BudgetTriangles = 2000;

		/// A far stand-in's triangles at most (the CC0 trees' are 36 to 60)
		public const int FarBudgetTriangles = 80;

		public const string Prefix = "WildTree_";

		public static readonly string[] Styles =
		{
			"Maple", "Autumn Maple", "Copper Beech", "Larch", "Italian Cypress", "Olive", "Acacia", "Baobab", "Kapok", "Blue Spruce", "Krummholz",
		};

		/// A tree prototype's name: WildTree_ and the style without spaces, then the seed (nothing in WildPalette's
		/// table starts so, so its colours aren't mistaken for the CC0 pack's)
		public static string PrototypeName(string style, int seed) => $"{Prefix}{style.Replace(" ", "")}_{seed}";

		/// The accent input each style has, with its default; styles not listed have none
		public static readonly Dictionary<string, (string Input, Color Colour)> Accents = new()
		{
			["Maple"] = ("Second Colour", new Color(0.46f, 0.62f, 0.20f)),
			["Autumn Maple"] = ("Second Colour", new Color(0.94f, 0.48f, 0.08f)),
			["Olive"] = ("Silver Colour", new Color(0.64f, 0.69f, 0.60f)),
			["Krummholz"] = ("Snow Colour", new Color(0.90f, 0.93f, 0.97f)),
		};

		/// Each style's leaf colour (the Colour input's default): final colours, saturated for the planet's real sun
		public static readonly Dictionary<string, Color> Leaves = new()
		{
			["Maple"] = new Color(0.30f, 0.56f, 0.18f),
			["Autumn Maple"] = new Color(0.80f, 0.20f, 0.07f),
			["Copper Beech"] = new Color(0.38f, 0.12f, 0.14f),
			["Larch"] = new Color(0.86f, 0.62f, 0.16f),
			["Italian Cypress"] = new Color(0.11f, 0.26f, 0.14f),
			["Olive"] = new Color(0.44f, 0.54f, 0.48f),
			["Acacia"] = new Color(0.40f, 0.50f, 0.18f),
			["Baobab"] = new Color(0.38f, 0.55f, 0.20f),
			["Kapok"] = new Color(0.24f, 0.48f, 0.17f),
			["Blue Spruce"] = new Color(0.38f, 0.52f, 0.57f),
			["Krummholz"] = new Color(0.16f, 0.32f, 0.22f),
		};

		/// How tall each is shown on the render sheet (m): about its height in the wild
		public static readonly Dictionary<string, float> ShownHeight = new()
		{
			["Maple"] = 12, ["Autumn Maple"] = 12, ["Copper Beech"] = 16, ["Larch"] = 18, ["Italian Cypress"] = 15, ["Olive"] = 6, ["Acacia"] = 8,
			["Baobab"] = 14, ["Kapok"] = 34, ["Blue Spruce"] = 16, ["Krummholz"] = 3,
		};

		/// The trunk collider's radius as a fraction of the tree's height (InstancePrototypes.Prototype.trunkRadius)
		public static readonly Dictionary<string, float> TrunkRadius = new()
		{
			["Maple"] = 0.035f, ["Autumn Maple"] = 0.035f, ["Copper Beech"] = 0.04f, ["Larch"] = 0.02f, ["Italian Cypress"] = 0.03f, ["Olive"] = 0.07f,
			["Acacia"] = 0.035f, ["Baobab"] = 0.15f, ["Kapok"] = 0.025f, ["Blue Spruce"] = 0.025f, ["Krummholz"] = 0.06f,
		};

		private static readonly Color Black = new(0, 0, 0, 1);
		private static readonly Color Sunny = new(0.86f, 0.92f, 0.42f);

		/// The copper beech's sunlit leaves (the shared clusters' yellow-green highlight turned its purple to tan)
		private static readonly Color CopperLight = new(0.62f, 0.24f, 0.20f);

		/// The olive's sunlit leaves: silvery (the shared clusters' yellow-green read, to WildPalette, as the CC0 pack's leaf green)
		private static readonly Color OliveLight = new(0.70f, 0.76f, 0.70f);

		/// Bark per style, alpha 0 so the leaves' dapple passes it by (no plain greys or shades of the CC0 pack's colours: WildPalette would recolour them; the baker checks)
		private static Color Bark(string style) => style switch
		{
			"Copper Beech" => new Color(0.52f, 0.50f, 0.45f, 0),
			"Larch" => new Color(0.42f, 0.30f, 0.22f, 0),
			"Italian Cypress" => new Color(0.40f, 0.26f, 0.17f, 0),
			"Olive" => new Color(0.45f, 0.40f, 0.32f, 0),
			"Acacia" => new Color(0.48f, 0.33f, 0.20f, 0),
			"Baobab" => new Color(0.58f, 0.48f, 0.40f, 0),
			"Kapok" => new Color(0.56f, 0.52f, 0.42f, 0),
			"Blue Spruce" => new Color(0.38f, 0.26f, 0.18f, 0),
			"Krummholz" => new Color(0.36f, 0.24f, 0.16f, 0),
			_ => new Color(0.40f, 0.27f, 0.17f, 0),
		};

		/// True while CreateAll saves assets; false builds every graph in memory (tests, bakes, renders of unsaved code)
		private static bool _save;

		[MenuItem("Tools/Geometry Nodes/Create Wild Tree Graphs")]
		public static void CreateAllMenu()
		{
			Dictionary<string, GeometryGraph> made = CreateAll();
			Debug.Log($"Made {made.Count} wild tree graphs in {Folder}");
		}

		/// Makes (or remakes, keeping their asset ids) every tree graph; save false builds them in memory only.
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

		private static GeometryGraph Make(string style)
		{
			void Build(GraphBuilder b)
			{
				b.Parameter("Seed", ValueKind.Int, 1, 0, 100, hasRange: true, tooltip: "Grows a different tree");
				b.Parameter("Colour", ValueKind.Color, Leaves[style], tooltip: "The leaves' main colour; lighter and darker shades are made from it");
				if (Accents.TryGetValue(style, out (string Input, Color Colour) accent))
				{
					b.Parameter(accent.Input, ValueKind.Color, accent.Colour, tooltip: "The second colour: other leaves, silver undersides or snow");
				}
				G g = new G(b);
				List<V> parts = style switch
				{
					"Maple" => Maple(g, Bark(style)),
					"Autumn Maple" => Maple(g, Bark(style)),
					"Copper Beech" => CopperBeech(g, Bark(style)),
					"Larch" => Conifer(g, Bark(style), 9, 10, 0.21f, 0.04f, 0.28f, 0.35f, 10, 0.1f, 0.92f),
					"Italian Cypress" => Cypress(g, Bark(style)),
					"Olive" => Olive(g, Bark(style)),
					"Acacia" => Acacia(g, Bark(style)),
					"Baobab" => Baobab(g, Bark(style)),
					"Kapok" => Kapok(g, Bark(style)),
					"Blue Spruce" => Conifer(g, Bark(style), 8, 9, 0.33f, 0.04f, 0.36f, 0.5f, 14, 0.22f, 0.45f),
					_ => Krummholz(g, Bark(style)),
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

		// ---- Species ------------------------------------------------------------------------------------------

		/// Maple: a round, dense crown of many clusters on a short trunk, two leaf colours mixed through it (greens, or
		/// scarlet and orange in autumn)
		private static List<V> Maple(G g, Color bark)
		{
			GraphBuilder.NodeRef fork = g.RandomVector(new Vector3(-0.015f, 0.27f, -0.015f), new Vector3(0.015f, 0.31f, 0.015f), 1, false);
			GraphBuilder.NodeRef bow = g.RandomVector(new Vector3(-0.01f, 0, -0.01f), new Vector3(0.01f, 0, 0.01f), 2, false);
			V trunk = g.Trunk(fork, 0.05f, 0.038f, 6, bow, 0.35f, bark);
			V radii = V.Of(g.VMath("Scale", new Vector3(0.4f, 0.36f, 0.4f), scale: g.Random("Float", 0.94f, 1.06f, 3, false)), "Vector");
			Vector3 centre = new Vector3(0, 0.6f, 0);
			V shell = g.Shell(13, centre, radii, -0.7f, 0.12f, 4).Label("Crown");
			V inner = g.Shell(6, centre, V.Of(g.VMath("Scale", radii, scale: 0.9f), "Vector"), -0.6f, 0.1f, 5).Label("Second crown");
			V ends = g.Shell(4, centre, V.Of(g.VMath("Scale", radii, scale: 0.55f), "Vector"), 0, 0, 6).Label("Limb ends");
			V limbs = g.Stems(ends, fork, Vector3.zero, 0.03f, 1, 0.4f, 5, bark).Label("Limbs");
			V twigs = g.Stems(shell, fork, Vector3.zero, 0.01f, 0.85f, 0.45f, 3, bark).Label("Twigs");
			V leaves = g.Clusters(shell, "Colour", new Vector3(0.17f, 0.16f, 0.17f), 1, 0.1f, 7).Label("Leaves");
			V second = g.Clusters(inner, "Second Colour", new Vector3(0.16f, 0.15f, 0.16f), 1, 0.1f, 8).Label("Second leaves");
			return new List<V> { trunk, limbs, twigs, leaves, second };
		}

		/// Copper beech: a smooth grey trunk under a big low dome of flat, cloud-like tiers in deep purple-red, wide at
		/// the bottom
		private static List<V> CopperBeech(G g, Color bark)
		{
			GraphBuilder.NodeRef fork = g.RandomVector(new Vector3(-0.02f, 0.24f, -0.02f), new Vector3(0.02f, 0.28f, 0.02f), 1, false);
			V trunk = g.Trunk(fork, 0.065f, 0.05f, 7, Vector3.zero, 0.45f, bark);
			(int Count, float Radius, float Height)[] tiers = { (8, 0.5f, 0.36f), (6, 0.42f, 0.56f), (4, 0.27f, 0.74f), (1, 0.04f, 0.86f) };
			List<V> layers = new List<V>();
			for (int k = 0; k < tiers.Length; k++)
			{
				(int count, float radius, float height) = tiers[k];
				layers.Add(g.Disc(count, radius, height, 0.25f, 0.02f, 2 + k));
			}
			V limbs = g.Stems(layers[1], fork, Vector3.zero, 0.034f, 0.9f, 0.4f, 5, bark).Label("Limbs");
			V dome = g.TonedClusters(g.Join(layers.ToArray()), "Colour", CopperLight, new Vector3(0.25f, 0.15f, 0.25f), 1, 0.09f, 7).Label("Dome");
			return new List<V> { trunk, limbs, dome };
		}

		/// Conifers (larch, blue spruce): a trunk under tiers of Jagged Skirts stacked by Repeat. A larch's tiers are
		/// thin and sparse, its trunk showing all the way up; a spruce's are deep and dense, a full cone
		private static List<V> Conifer(G g, Color bark, int tiersMin, int tiersMax, float bottom, float top, float droop, float notch, int points, float tierHeight,
			float trunkTop)
		{
			V trunk = g.Trunk(new Vector3(0, trunkTop, 0), 0.032f, trunkTop > 0.6f ? 0.008f : 0.018f, 6, Vector3.zero, 0.3f, bark);
			return new List<V> { trunk, g.Tiers(tiersMin, tiersMax, bottom, top, droop, notch, points, tierHeight) };
		}

		/// Italian cypress: a tall, very narrow dark flame (a jittered column swept round a curve) tufted with small flames
		private static List<V> Cypress(G g, Color bark)
		{
			V trunk = g.Trunk(new Vector3(0, 0.1f, 0), 0.022f, 0.018f, 6, Vector3.zero, 0.3f, bark);
			GraphBuilder.NodeRef widest = g.Random("Float", 0.06f, 0.07f, 1, false);
			GraphBuilder.NodeRef line = g.N("Curve/Curve Line", ("Start", new Vector3(0, 0.05f, 0)), ("End", new Vector3(0, 1, 0)), ("Resolution", 13));
			V t = V.Of(g.N("Input/Spline Parameter"), "Factor");
			GraphBuilder.NodeRef column = g.N("Curve/Curve to Mesh", ("Curve", g.N("Curve/Set Curve Radius", ("Curve", line), ("Radius", g.Math("Multiply", Profile(g, t), widest)))),
				("Profile Curve", g.N("Curve/Curve Circle", ("Resolution", 8), ("Radius", 1f)).Setting("Plane", "XY")), ("Fill Caps", true));
			GraphBuilder.NodeRef position = g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Position")));
			GraphBuilder.NodeRef radial = g.Vec(V.Of(position, "X"), 0f, V.Of(position, "Z"));
			GraphBuilder.NodeRef jittered = g.N("Geometry/Set Position", ("Geometry", column),
				("Offset", V.Of(g.VMath("Scale", radial, scale: g.Random("Float", -0.18f, 0.15f, 2, true)), "Vector")));
			V flame = g.N("Mesh/Set Color", ("Geometry", jittered), ("Color", g.Mix(g.Random("Float", 0.45f, 1f, 3, true), g.Mix(0.75f, Black, "Colour"), "Colour")))
				.Setting("Domain", "Face").Label("Flame");

			// Tufts: small flames standing out of the column, so it reads as foliage rather than a spindle
			GraphBuilder.NodeRef i = g.N("Input/Index");
			GraphBuilder.NodeRef u = g.Math("Add", 0.1f, g.Math("Multiply", 0.72f, g.Math("Divide", g.Math("Add", i, 0.5f), 12f)));
			GraphBuilder.NodeRef r = g.Math("Multiply", g.Math("Multiply", Profile(g, u), widest), 0.85f);
			GraphBuilder.NodeRef a = g.Math("To Radians", g.Math("Multiply Add", i, 137.5f, g.Random("Float", 0f, 360f, 4, false)));
			GraphBuilder.NodeRef spots = g.N("Mesh/Points", ("Count", 12), ("Position", g.Vec(g.Math("Multiply", g.Math("Cosine", a), r), g.Math("Multiply Add", u, 0.95f, 0.05f),
				g.Math("Multiply", g.Math("Sine", a), r))));
			V tufts = g.Clusters(spots, "Colour", new Vector3(0.035f, 0.12f, 0.035f), 0, 0.12f, 5).Label("Tufts");
			return new List<V> { trunk, flame, tufts };
		}

		/// The cypress's outline along t (0 bottom, 1 top): swelling over the lowest fifth, then narrowing to a point
		private static V Profile(G g, V t)
		{
			GraphBuilder.NodeRef low = g.Math("Add", 0.55f, g.Math("Multiply", 0.45f, g.Math("Divide", t, 0.22f)));
			GraphBuilder.NodeRef high = g.Math("Maximum", g.Math("Power", g.Math("Maximum", g.Math("Subtract", 1f, g.Math("Divide", g.Math("Subtract", t, 0.22f), 0.78f)), 0f), 0.75f),
				0.004f);
			GraphBuilder.NodeRef lower = g.N("Utility/Compare", ("A", t), ("B", 0.22f)).Setting("Operation", "Less Than");
			return V.Of(g.N("Utility/Switch", ("Switch", lower), ("False", high), ("True", low)), "Output");
		}

		/// Olive: two gnarled stems twisting apart from one root, a low, wide, open crown of grey-green clusters with
		/// silvery ones among them
		private static List<V> Olive(G g, Color bark)
		{
			GraphBuilder.NodeRef topA = g.RandomVector(new Vector3(0.04f, 0.3f, -0.02f), new Vector3(0.1f, 0.36f, 0.04f), 1, false);
			GraphBuilder.NodeRef topB = g.RandomVector(new Vector3(-0.1f, 0.28f, -0.06f), new Vector3(-0.04f, 0.34f, 0.02f), 2, false);
			V stemA = g.Trunk(topA, 0.05f, 0.032f, 5, g.RandomVector(new Vector3(-0.08f, 0, -0.08f), new Vector3(0.08f, 0, 0.08f), 3, false), 0.7f, bark);
			V stemB = g.Trunk(topB, 0.045f, 0.03f, 5, g.RandomVector(new Vector3(-0.08f, 0, -0.08f), new Vector3(0.08f, 0, 0.08f), 4, false), 0.7f, bark);
			V ends = g.Shell(5, new Vector3(0, 0.58f, 0), new Vector3(0.32f, 0.15f, 0.32f), 0, 0, 5).Label("Limb ends");
			V limbs = g.Stems(ends, new Vector3(0, 0.32f, 0), Vector3.zero, 0.025f, 1, 0.5f, 4, bark).Label("Limbs");
			V shell = g.Shell(10, new Vector3(0, 0.6f, 0), new Vector3(0.55f, 0.26f, 0.55f), -0.45f, 0.35f, 6).Label("Crown");
			V leaves = g.TonedClusters(shell, "Colour", OliveLight, new Vector3(0.17f, 0.11f, 0.17f), 1, 0.18f, 7).Label("Leaves");
			V glints = g.Shell(12, new Vector3(0, 0.62f, 0), new Vector3(0.58f, 0.28f, 0.58f), -0.35f, 0.2f, 8);
			V silver = g.Clusters(glints, "Silver Colour", new Vector3(0.09f, 0.06f, 0.09f), 0, 0.2f, 9).Label("Silver leaves");
			return new List<V> { stemA, stemB, limbs, leaves, silver };
		}

		/// Acacia: a trunk forking low into two limbs, each forking again into three branches under a wide, flat,
		/// layered umbrella
		private static List<V> Acacia(G g, Color bark)
		{
			GraphBuilder.NodeRef fork = g.RandomVector(new Vector3(-0.04f, 0.24f, -0.04f), new Vector3(0.04f, 0.3f, 0.04f), 1, false);
			V trunk = g.Trunk(fork, 0.045f, 0.036f, 6, g.RandomVector(new Vector3(-0.03f, 0, -0.03f), new Vector3(0.03f, 0, 0.03f), 2, false), 0.4f, bark);
			GraphBuilder.NodeRef spin = g.Random("Float", 0f, 360f, 3, false);
			V MainAt(V degrees)
			{
				GraphBuilder.NodeRef a = g.Math("To Radians", degrees);
				return g.Vec(g.Math("Multiply", g.Math("Cosine", a), 0.17f), 0.52f, g.Math("Multiply", g.Math("Sine", a), 0.17f));
			}
			GraphBuilder.NodeRef mains = g.N("Mesh/Points", ("Count", 2), ("Position", MainAt(g.Math("Multiply Add", g.N("Input/Index"), 180f, spin))));
			List<V> wood = new List<V> { trunk, g.Stems(mains, fork, Vector3.zero, 0.03f, 1, 0.7f, 5, bark).Label("Limbs") };
			for (int side = 0; side < 2; side++)
			{
				GraphBuilder.NodeRef heading = g.Math("Add", spin, 180f * side);
				GraphBuilder.NodeRef i = g.N("Input/Index");
				GraphBuilder.NodeRef a = g.Math("To Radians", g.Math("Add", g.Math("Multiply Add", g.Math("Subtract", i, 1f), 45f, heading), g.Random("Float", -12f, 12f, 4 + side, true)));
				GraphBuilder.NodeRef r = g.Random("Float", 0.4f, 0.52f, 6 + side, true);
				GraphBuilder.NodeRef tips = g.N("Mesh/Points", ("Count", 3), ("Position", g.Vec(g.Math("Multiply", g.Math("Cosine", a), r), g.Random("Float", 0.78f, 0.82f, 8 + side, true),
					g.Math("Multiply", g.Math("Sine", a), r))));
				wood.Add(g.Stems(tips, MainAt(heading), Vector3.zero, 0.02f, 1, 0.5f, 4, bark).Label("Branches"));
			}
			V lower = g.Disc(13, 0.62f, 0.84f, 0.06f, 0.015f, 10);
			V upper = g.Disc(6, 0.36f, 0.89f, 0, 0.01f, 11);
			V umbrella = g.Clusters(lower, "Colour", new Vector3(0.22f, 0.075f, 0.22f), 1, 0.08f, 12).Label("Umbrella");
			V crown = g.Clusters(upper, g.Mix(0.25f, "Colour", Sunny), new Vector3(0.18f, 0.055f, 0.18f), 0, 0.1f, 13).Label("Top layer");
			wood.Add(umbrella);
			wood.Add(crown);
			return wood;
		}

		/// Baobab: a fat bottle of a trunk (swelling, then narrowing to a neck), thick stubby limbs rising from its top,
		/// small tufts of leaves at their ends
		private static List<V> Baobab(G g, Color bark)
		{
			GraphBuilder.NodeRef line = g.N("Curve/Curve Line", ("Start", new Vector3(0, -0.01f, 0)), ("End", new Vector3(0, 0.62f, 0)), ("Resolution", 8));
			V t = V.Of(g.N("Input/Spline Parameter"), "Factor");
			GraphBuilder.NodeRef girth = g.Random("Float", 0.14f, 0.16f, 1, false);
			// r = girth (1 + 0.25 sin(pi t) - 0.55 t^2): widest a third of the way up, half as wide at the neck
			GraphBuilder.NodeRef shape = g.Math("Subtract", g.Math("Add", 1f, g.Math("Multiply", 0.25f, g.Math("Sine", g.Math("Multiply", t, Mathf.PI)))),
				g.Math("Multiply", 0.55f, g.Math("Multiply", t, t)));
			GraphBuilder.NodeRef bottle = g.N("Curve/Set Curve Radius", ("Curve", line), ("Radius", g.Math("Multiply", shape, girth)));
			GraphBuilder.NodeRef tube = g.N("Curve/Curve to Mesh", ("Curve", bottle), ("Profile Curve", g.N("Curve/Curve Circle", ("Resolution", 8), ("Radius", 1f)).Setting("Plane", "XY")),
				("Fill Caps", true));
			V trunk = g.N("Mesh/Set Color", ("Geometry", tube), ("Color", bark)).Setting("Domain", "Face").Label("Bottle trunk");
			V ends = g.Disc(7, 0.3f, 0.86f, -0.4f, 0.03f, 2).Label("Limb ends");
			V limbs = g.Stems(ends, new Vector3(0, 0.56f, 0), Vector3.zero, 0.032f, 1, 0.35f, 5, bark).Label("Limbs");
			V tufts = g.Clusters(ends, "Colour", new Vector3(0.1f, 0.07f, 0.1f), 1, 0.15f, 3).Label("Leaves");
			V small = g.Clusters(g.Disc(10, 0.34f, 0.9f, -0.3f, 0.04f, 4), "Colour", new Vector3(0.07f, 0.05f, 0.07f), 0, 0.2f, 5).Label("Small leaves");
			return new List<V> { trunk, limbs, tufts, small };
		}

		/// Kapok (a rainforest emergent): buttress fins at the foot of a tall, bare, pale trunk, limbs spreading at the
		/// top into a broad, high, layered crown
		private static List<V> Kapok(G g, Color bark)
		{
			GraphBuilder.NodeRef top = g.RandomVector(new Vector3(-0.02f, 0.72f, -0.02f), new Vector3(0.02f, 0.75f, 0.02f), 1, false);
			V trunk = g.Trunk(top, 0.034f, 0.022f, 6, g.RandomVector(new Vector3(-0.015f, 0, -0.015f), new Vector3(0.015f, 0, 0.015f), 2, false), 0.2f, bark);

			// Buttresses: thin four-sided fins across the trunk's foot, three of them, six fins in all
			GraphBuilder.NodeRef fin = g.N("Geometry/Transform", ("Geometry", g.N("Mesh/Cone", ("Vertices", 4), ("Radius Top", 0f), ("Radius Bottom", 1f), ("Depth", 1f),
				("Fill Caps", false))), ("Translation", new Vector3(0, 0.5f, 0)));
			GraphBuilder.NodeRef spots = g.N("Mesh/Points", ("Count", 3));
			GraphBuilder.NodeRef turn = g.Math("Multiply Add", g.N("Input/Index"), 60f, g.Random("Float", 0f, 40f, 3, false));
			GraphBuilder.NodeRef placed = g.N("Point/Instance on Points", ("Points", spots), ("Instance", fin), ("Rotation", g.Vec(0f, turn, 0f)),
				("Scale", g.Vec(g.Random("Float", 0.1f, 0.13f, 4, true), g.Random("Float", 0.14f, 0.19f, 5, true), 0.012f)));
			V buttresses = g.N("Mesh/Set Color", ("Geometry", g.N("Point/Realize Instances", ("Geometry", placed))), ("Color", bark)).Setting("Domain", "Face").Label("Buttresses");

			Vector3 centre = new Vector3(0, 0.87f, 0);
			V ends = g.Shell(5, centre, new Vector3(0.2f, 0.08f, 0.2f), 0, 0, 6).Label("Limb ends");
			V limbs = g.Stems(ends, top, Vector3.zero, 0.022f, 1, 0.45f, 5, bark).Label("Limbs");
			V shell = g.Shell(14, centre, new Vector3(0.32f, 0.13f, 0.32f), -0.25f, 0.12f, 7).Label("Crown");
			V crown = g.Clusters(shell, "Colour", new Vector3(0.17f, 0.1f, 0.17f), 1, 0.1f, 8).Label("Leaves");
			V upper = g.Disc(5, 0.18f, 0.97f, 0, 0.01f, 9);
			V topLayer = g.Clusters(upper, g.Mix(0.2f, "Colour", Sunny), new Vector3(0.14f, 0.08f, 0.14f), 0, 0.12f, 10).Label("Top layer");
			return new List<V> { trunk, buttresses, limbs, crown, topLayer };
		}

		/// Krummholz: a stunted spruce at the tree line, bent downwind (+x) and flagged (its windward side cut short),
		/// snow lying on its upper faces
		private static List<V> Krummholz(G g, Color bark)
		{
			V trunk = g.Trunk(new Vector3(0, 0.5f, 0), 0.04f, 0.02f, 5, Vector3.zero, 0.3f, bark);
			GraphBuilder.NodeRef tree = g.Join(trunk, g.Tiers(3, 4, 0.42f, 0.08f, 0.5f, 0.6f, 10, 0.34f));
			GraphBuilder.NodeRef p = g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Position")));
			V x = V.Of(p, "X");
			V y = V.Of(p, "Y");
			GraphBuilder.NodeRef windward = g.N("Utility/Compare", ("A", x), ("B", 0f)).Setting("Operation", "Less Than");
			GraphBuilder.NodeRef flagged = g.N("Utility/Switch", ("Switch", windward), ("False", g.Math("Multiply", x, 1.15f)), ("True", g.Math("Multiply", x, 0.25f)));
			GraphBuilder.NodeRef bent = g.Math("Add", V.Of(flagged, "Output"), g.Math("Multiply", 0.3f, g.Math("Multiply", y, y)));
			GraphBuilder.NodeRef moved = g.N("Geometry/Set Position", ("Geometry", tree), ("Position", g.Vec(bent, g.Math("Multiply", y, 0.75f), g.Math("Multiply", V.Of(p, "Z"), 0.75f))));
			GraphBuilder.NodeRef upward = g.Math("Add", V.Of(g.N("Utility/Separate XYZ", ("Vector", g.N("Input/Normal"))), "Y"), g.Random("Float", -0.25f, 0.25f, 9, true));
			GraphBuilder.NodeRef lying = g.N("Utility/Compare", ("A", upward), ("B", 0.4f)).Setting("Operation", "Greater Than");
			V snowy = g.N("Mesh/Set Color", ("Geometry", moved), ("Selection", lying), ("Color", "Snow Colour")).Setting("Domain", "Face").Label("Snow");
			return new List<V> { snowy };
		}

		/// The parts joined, set down with their lowest point on y = 0, then scaled to unit height about the ground
		private static void Finish(G g, List<V> parts)
		{
			GraphBuilder.NodeRef joined = g.Join(parts.ToArray()).Label("Tree");
			GraphBuilder.NodeRef box = g.N("Geometry/Bounding Box", ("Geometry", joined));
			V low = V.Of(g.N("Utility/Separate XYZ", ("Vector", V.Of(box, "Min"))), "Y");
			GraphBuilder.NodeRef settled = g.N("Geometry/Transform", ("Geometry", joined), ("Translation", g.Vec(0f, g.Math("Multiply", low, -1f), 0f))).Label("Foot on the ground");
			GraphBuilder.NodeRef unit = g.Wire(g.B.Node("Group/Node Group").Set("Graph", G.Part("Unit Height")), ("Geometry", settled)).Label("Unit Height");
			V.Of(unit, "Geometry").ToOutput(g.B);
		}

		// ---- Baking -------------------------------------------------------------------------------------------

		/// A tree as one vertex-coloured, flat-shaded mesh at unit height (foot at the origin), for instancing
		public static Mesh BakeNear(GeometryGraph graph, int seed, string name) => BushGraphs.BakeNear(graph, seed, name);

		/// Rings of the far stand-in, from the ground to the top
		private const int FarRings = 7;

		private const int FarSides = 6;

		/// A far-away stand-in that keeps the tree's silhouette: a six-sided lathe through seven rings, each ring as
		/// wide as the tree at its height (about the mean of the tree there, so a bent tree stays bent) and each band
		/// in the mean colour of the tree's faces in it, capped at the top; 78 triangles
		public static Mesh BakeFar(Mesh near, string name)
		{
			Vector3[] v = near.vertices;
			Color[] c = near.colors;
			int[] t = near.triangles;
			float height = near.bounds.max.y;
			float step = height / (FarRings - 1);
			Vector3[] centres = new Vector3[FarRings];
			float[] radii = new float[FarRings];
			for (int k = 0; k < FarRings; k++)
			{
				float y = k * step;
				Vector2 sum = Vector2.zero;
				int count = 0;
				foreach (Vector3 p in v)
				{
					if (Mathf.Abs(p.y - y) <= step * 0.5f)
					{
						sum += new Vector2(p.x, p.z);
						count++;
					}
				}
				Vector2 mid = count > 0 ? sum / count : Vector2.zero;
				centres[k] = new Vector3(mid.x, y, mid.y);
				float r = 0;
				foreach (Vector3 p in v)
				{
					if (Mathf.Abs(p.y - y) <= step * 0.5f)
					{
						r = Mathf.Max(r, new Vector2(p.x - mid.x, p.z - mid.y).magnitude);
					}
				}
				radii[k] = Mathf.Max(0.005f, r * 0.9f);
			}

			// Each band's colour: the area-weighted mean of the faces whose middles lie in it
			Color[] sums = new Color[FarRings - 1];
			float[] areas = new float[FarRings - 1];
			Color mean = BushGraphs.MeanColour(near);
			for (int k = 0; k + 2 < t.Length; k += 3)
			{
				Vector3 a = v[t[k]], b = v[t[k + 1]], d = v[t[k + 2]];
				float area = Vector3.Cross(b - a, d - a).magnitude;
				int band = Mathf.Clamp((int)((a.y + b.y + d.y) / 3 / step), 0, FarRings - 2);
				Color face = c.Length == v.Length ? (c[t[k]] + c[t[k + 1]] + c[t[k + 2]]) / 3 : mean;
				sums[band] += face * area;
				areas[band] += area;
			}

			List<Vector3> vertices = new List<Vector3>();
			List<Color> colours = new List<Color>();
			List<int> triangles = new List<int>();
			Vector3 Ring(int ring, int side)
			{
				float a = side * Mathf.PI * 2 / FarSides;
				return centres[ring] + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radii[ring];
			}
			void Face(Color colour, params Vector3[] corners)
			{
				int first = vertices.Count;
				vertices.AddRange(corners);
				for (int k = 0; k < corners.Length; k++)
				{
					colours.Add(colour);
				}
				for (int k = 1; k + 1 < corners.Length; k++)
				{
					triangles.AddRange(new[] { first, first + k, first + k + 1 });
				}
			}

			for (int band = 0; band < FarRings - 1; band++)
			{
				Color colour = areas[band] > 0 ? sums[band] / areas[band] : mean;
				colour.a = colour.a >= 0.5f ? 1 : 0;
				for (int side = 0; side < FarSides; side++)
				{
					Face(colour, Ring(band, side), Ring(band + 1, side), Ring(band + 1, side + 1), Ring(band, side + 1));
				}
			}
			Color topColour = areas[FarRings - 2] > 0 ? sums[FarRings - 2] / areas[FarRings - 2] : mean;
			topColour.a = 1;
			Vector3 apex = centres[FarRings - 1];
			for (int side = 0; side < FarSides; side++)
			{
				Face(topColour, Ring(FarRings - 1, side), apex, Ring(FarRings - 1, side + 1));
			}

			Mesh mesh = new Mesh { name = name };
			mesh.SetVertices(vertices);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		// ---- Render sheet -------------------------------------------------------------------------------------

		/// The sheet stands well away from the origin, out of everything else's way
		private static readonly Vector3 Far = new(-20000, 0, 20000);

		/// Renders every style side by side at its shown height (one seed, a common scale) in a row, into one picture,
		/// in a temporary scene with its own sun and camera, the open scenes' lights off meanwhile, closed unsaved.
		/// Also writes each style's label and its middle across the picture (0 to 1) beside it in a .txt, for
		/// labelling. Builds the graphs in memory from this code. Run it from an editor job. With sameHeight, every tree
		/// is shown that tall instead (for a close look at the small ones).
		public static string RenderLineup(string path, int seed = 1, int width = 3200, int height = 900, float sameHeight = 0)
		{
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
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
				const float size = 1500;
				ground.vertices = new[] { new Vector3(-size, 0, -size), new Vector3(-size, 0, size), new Vector3(size, 0, size), new Vector3(size, 0, -size) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				Color grass = new Color(0.46f, 0.58f, 0.32f);
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = MakeObject("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;

				GameObject row = MakeObject("Lineup");
				row.transform.position = Far;
				float x = 0;
				List<(string Style, float Centre)> placed = new List<(string, float)>();
				foreach (string style in Styles)
				{
					GameObject holder = MakeObject(style);
					holder.transform.SetParent(row.transform, false);
					holder.transform.localScale = Vector3.one * Shown(style, sameHeight);
					GeometryOutput output = graphs[style].Build(new Dictionary<string, object> { ["Seed"] = seed });
					output.Build(holder.transform, null, colliders: false);
					foreach (MeshFilter filter in holder.GetComponentsInChildren<MeshFilter>())
					{
						meshes.Add(filter.sharedMesh);
					}
					Bounds b = Measure(holder);
					float half = b.extents.x;
					holder.transform.localPosition = new Vector3(x + half - (b.center.x - holder.transform.position.x), 0, 0);
					placed.Add((style, x + half));
					x += half * 2 + 3;
				}
				foreach (Transform child in row.transform)
				{
					child.localPosition -= new Vector3(x * 0.5f, 0, 0);
				}

				Camera cam = MakeObject("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 20;
				cam.farClipPlane = 3000;
				cam.scene = scene;
				cam.aspect = (float)width / height;
				Bounds all = Measure(row);
				float reach = Mathf.Max(all.extents.x / cam.aspect, all.extents.y);
				float distance = reach / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f + all.extents.z;
				cam.transform.position = all.center + new Vector3(0, 0.12f, 1).normalized * distance;
				cam.transform.LookAt(all.center);
				RenderTexture rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				cam.Render();
				RenderTexture.active = rt;
				Texture2D picture = new Texture2D(width, height, TextureFormat.RGB24, false);
				picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
				picture.Apply();
				RenderTexture.active = null;
				Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
				File.WriteAllBytes(path, picture.EncodeToPNG());
				List<string> labels = new List<string>();
				foreach ((string style, float centre) in placed)
				{
					Vector3 world = row.transform.position + new Vector3(centre - x * 0.5f, 0, 0);
					labels.Add($"{style} ({Shown(style, sameHeight):0} m)\t{cam.WorldToViewportPoint(world).x:F4}");
				}
				File.WriteAllLines(Path.ChangeExtension(path, ".txt"), labels);
				Object.DestroyImmediate(picture);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
				return path;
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

		private static float Shown(string style, float sameHeight) => sameHeight > 0 ? sameHeight : ShownHeight[style];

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

		// ---- Graph-building shorthand (as in BushGraphs) -------------------------------------------------------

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

		/// Node-making helpers for one graph, and the tree building blocks
		private sealed class G
		{
			public readonly GraphBuilder B;
			public G(GraphBuilder b) => B = b;

			private static readonly Dictionary<string, GeometryGraph> Parts = new();

			/// One of the package's tree parts (Assets/GeometryNodes/Trees/Parts)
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

			public GraphBuilder.NodeRef VMath(string op, V a, V b = default, V c = default, V scale = default) =>
				N("Utility/Vector Math", ("A", a), ("B", b), ("C", c), ("Scale", scale)).Setting("Operation", op);

			public GraphBuilder.NodeRef Vec(V x, V y, V z) => N("Utility/Combine XYZ", ("X", x), ("Y", y), ("Z", z));

			public GraphBuilder.NodeRef Mix(V factor, V a, V b) => N("Utility/Mix", ("Factor", factor), ("A", a), ("B", b)).Setting("Type", "Color");

			/// A random value from the graph's Seed (salt picks which); per element varies by Index, otherwise one
			/// value for the whole graph
			public GraphBuilder.NodeRef Random(string type, V min, V max, int salt, bool perElement) =>
				N("Input/Random Value", ("Min", min), ("Max", max), ("ID", perElement ? N("Input/Index") : N("Input/Integer", ("Value", 0))),
					("Seed", Math("Add", "Seed", 101f * salt))).Setting("Type", type);

			public GraphBuilder.NodeRef RandomVector(Vector3 min, Vector3 max, int salt, bool perElement) =>
				N("Input/Random Value", ("Min Vector", min), ("Max Vector", max), ("ID", perElement ? N("Input/Index") : N("Input/Integer", ("Value", 0))),
					("Seed", Math("Add", "Seed", 101f * salt))).Setting("Type", "Vector");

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

			/// Points over the upper part of an ellipsoid's shell (Crown Shell): where clusters or limb ends sit
			public GraphBuilder.NodeRef Shell(int count, Vector3 centre, V radii, float lowest, float depth, int salt) =>
				Group("Crown Shell", ("Count", count), ("Centre", centre), ("Radii", radii), ("Lowest", lowest), ("Depth", depth), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// Points over a disc (Disc Points) at a height, sagging towards the rim (rising, for a negative sag)
			public GraphBuilder.NodeRef Disc(int count, float radius, float height, float sag, float jitter, int salt) =>
				Group("Disc Points", ("Count", count), ("Radius", radius), ("Height", height), ("Sag", sag), ("Jitter", jitter), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// Leaf clusters in three tones on the points (Leaf Clusters); detail 0 is 20 triangles each, 1 is 80
			public GraphBuilder.NodeRef Clusters(V points, V colour, Vector3 size, int detail, float lumpiness, int salt) =>
				Group("Leaf Clusters", ("Points", points), ("Colour", colour), ("Size", size), ("Scale Min", 0.85f), ("Scale Max", 1.15f), ("Detail", detail),
					("Lumpiness", lumpiness), ("Seed", Math("Add", "Seed", 7f * salt)));

			/// Leaf clusters like Clusters but in tones of our own: the shade, the colour, and the colour half way to
			/// light (where the shared clusters' sunny yellow-green would spoil a purple or blue crown)
			public GraphBuilder.NodeRef TonedClusters(V points, V colour, V light, Vector3 size, int detail, float lumpiness, int salt)
			{
				V[] tones = { Mix(0.8f, Black, colour), colour, Mix(0.5f, colour, light) };
				List<V> shapes = new List<V>();
				for (int k = 0; k < tones.Length; k++)
				{
					GraphBuilder.NodeRef cluster = Group("Leaf Cluster", ("Colour", tones[k]), ("Size", size), ("Detail", detail), ("Lumpiness", lumpiness),
						("Seed", Math("Add", "Seed", 7f * salt + 101f * (k + 1))));
					shapes.Add(N("Point/Instance on Points", ("Points", N("Mesh/Points", ("Count", 1))), ("Instance", cluster), ("Rotation", Vector3.zero)));
				}
				GraphBuilder.NodeRef scale = Random("Float", 0.85f, 1.15f, salt, true);
				GraphBuilder.NodeRef placed = N("Point/Instance on Points", ("Points", points), ("Instance", Join(shapes.ToArray())), ("Pick Instance", true),
					("Instance Index", Random("Int", 0f, 2f, salt + 1, true)), ("Rotation", RandomVector(Vector3.zero, new Vector3(0, 360, 0), salt + 2, true)),
					("Scale", Vec(scale, scale, scale)));
				return N("Point/Realize Instances", ("Geometry", placed));
			}

			/// Limbs to every point from From plus the point times Root Scale
			public GraphBuilder.NodeRef Stems(V points, V from, Vector3 rootScale, float radius, float reach, float taper, int sides, Color bark) =>
				Group("Limbs", ("Points", points), ("From", from), ("Root Scale", rootScale), ("Radius", radius), ("Reach", reach), ("Taper", taper), ("Sides", sides),
					("Bark", bark));

			/// A trunk (Trunk) from just under the ground to top, bowed sideways at its middle, with a flared foot
			public GraphBuilder.NodeRef Trunk(V top, float baseRadius, float topRadius, int sides, V bow, float flare, Color bark) =>
				Group("Trunk", ("Top", top), ("Base Radius", baseRadius), ("Top Radius", topRadius), ("Sides", sides), ("Bow", bow), ("Flare", flare), ("Bark", bark))
					.Label("Trunk");

			/// A conifer's tiers (Conifer Tier stacked by Repeat), a random count between min and max
			public GraphBuilder.NodeRef Tiers(int min, int max, float bottom, float top, float droop, float notch, int points, float tierHeight)
			{
				GraphBuilder.NodeRef tiers = Random("Int", (float)min, (float)max, 11, false);
				GraphBuilder.NodeRef stack = B.Node("Group/Repeat").Set("Graph", Part("Conifer Tier")).Label("Tiers");
				return Wire(stack, ("Iterations", tiers), ("Tiers", tiers), ("Bottom Radius", bottom), ("Top Radius", top), ("Droop", droop), ("Notch", notch),
					("Points", points), ("Tier Height", tierHeight), ("Seed", "Seed"), ("Colour", "Colour"));
			}
		}
	}
}
