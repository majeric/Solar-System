using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// The landscape scales a plant kit to a random height, so the species graphs must be one metre tall
		private const int TreeTriangleBudget = 1500;

		private static MeshData TreeFromGraph(string species, int seed)
		{
			var graph = TreeGraphs.Load(species) ?? TreeGraphs.Create(species);
			var r = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = seed });
			Assert.IsTrue(r.Ok, species + ": " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, species + " made no mesh");
			return r.Geometry.Mesh;
		}

		[Test]
		public void EveryTreeSpeciesIsAUnitHighLowPolyTreeWithinItsBudget()
		{
			foreach (var species in TreeNode.Species)
			{
				for (var seed = 1; seed <= 3; seed++)
				{
					var m = TreeFromGraph(species, seed);
					var triangles = TreeWriter.Triangles(m);
					Assert.Greater(triangles, 200, $"{species} {seed}: too bare");
					Assert.LessOrEqual(triangles, TreeTriangleBudget, $"{species} {seed}: over budget");
					var g = new Geometry { Mesh = m };
					var bounds = g.Bounds();
					Assert.AreEqual(1f, bounds.max.y, 1e-3f, $"{species} {seed}: top");
					Assert.That(bounds.min.y, Is.InRange(-0.06f, 0.01f), $"{species} {seed}: stands on the ground");
					// The trunk's foot is at the origin (a palm may lean well away from it above)
					var foot = Vector3.zero;
					var feet = 0;
					foreach (var p in m.Positions)
					{
						if (p.y > 0.03f)
						{
							continue;
						}
						foot += p;
						feet++;
					}

					Assert.Greater(feet, 0, $"{species} {seed}: no trunk foot");
					Assert.Less(new Vector2(foot.x, foot.z).magnitude / feet, 0.03f, $"{species} {seed}: stands on the origin");
					Assert.Less(new Vector2(bounds.center.x, bounds.center.z).magnitude, 0.35f, $"{species} {seed}: roughly centred");
					var colours = m.FaceAttrs.Get("color")?.Colors();
					Assert.IsNotNull(colours, species + ": no colours");
					Assert.AreEqual(m.FaceCount, colours.Length);
					for (var f = 0; f < m.FaceCount; f++)
					{
						Assert.IsFalse(float.IsNaN(m.FaceNormal(f).x), $"{species} {seed}: degenerate face {f}");
					}
				}
			}
		}

		[Test]
		public void TreesAreTheSameForASeedAndDifferBetweenSeeds()
		{
			foreach (var species in TreeNode.Species)
			{
				var a = TreeFromGraph(species, 2);
				var again = TreeFromGraph(species, 2);
				var b = TreeFromGraph(species, 3);
				Assert.AreEqual(a.Positions, again.Positions, species + ": not repeatable");
				var differs = a.PointCount != b.PointCount;
				for (var i = 0; !differs && i < a.PointCount; i++)
				{
					differs = (a.Positions[i] - b.Positions[i]).sqrMagnitude > 1e-6f;
				}
				Assert.IsTrue(differs, species + ": seeds 2 and 3 grew the same tree");
			}
		}

		[Test]
		public void TreeShapesMatchTheirSpecies()
		{
			// Width over height, the average of three seeds: the silhouettes the reference sheet asks for
			float Ratio(string species)
			{
				var sum = 0f;
				for (var seed = 1; seed <= 3; seed++)
				{
					var size = new Geometry { Mesh = TreeFromGraph(species, seed) }.Bounds().size;
					sum += (size.x + size.z) * 0.5f / size.y;
				}

				return sum / 3;
			}

			Assert.Less(Ratio("Cypress"), 0.35f, "cypress is columnar");
			Assert.Less(Ratio("Pine"), Ratio("Spruce"), "pine is narrower than spruce");
			Assert.Less(Ratio("Birch"), 0.65f, "birch is narrow");
			Assert.Greater(Ratio("Oak"), 1.1f, "oak is broad");
			Assert.Greater(Ratio("Acacia"), 1.2f, "acacia is an umbrella");
			Assert.Greater(Ratio("Willow"), 1.1f, "willow is a wide dome");

			// Silhouettes, not only colours, tell the broadleaves apart (Majeric: "a stronger variety of trees")
			Assert.Greater(Ratio("Oak"), Ratio("Maple") + 0.3f, "oak spreads far wider than maple");
			Assert.Greater(Ratio("Maple"), Ratio("Birch") + 0.1f, "maple is fuller than birch");
			Assert.Less(Ratio("Poplar"), 0.45f, "poplar is a column");
			Assert.Greater(Ratio("Beech"), 1f, "beech is a big dome");
			Assert.Greater(Ratio("Jacaranda"), 1.1f, "jacaranda spreads");
			Assert.Less(Ratio("Larch"), Ratio("Spruce"), "larch is slimmer than spruce");
			// The umbrella pine's canopy sits on top of a bare trunk
			var umbrella = TreeFromGraph("Umbrella Pine", 1);
			var shades = umbrella.FaceAttrs.Get("color").Colors();
			for (var f = 0; f < umbrella.FaceCount; f++)
			{
				if (shades[f].g > shades[f].r * 1.15f)
				{
					Assert.Greater(umbrella.FaceCentre(f).y, 0.6f, "a leaf low on the umbrella pine's trunk");
				}
			}

			// The oak shows its trunk: no leaves below a quarter of its height
			var oak = TreeFromGraph("Oak", 1);
			var colours = oak.FaceAttrs.Get("color").Colors();
			for (var f = 0; f < oak.FaceCount; f++)
			{
				var c = colours[f];
				if (c.g > c.r * 1.15f)
				{
					Assert.Greater(oak.FaceCentre(f).y, 0.25f, "a leaf face low on the oak's trunk");
				}
			}
		}

		[Test]
		public void TreeColourInputPaintsTheLeavesNotTheBark()
		{
			var graph = TreeGraphs.Load("Maple") ?? TreeGraphs.Create("Maple");
			var red = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = 1, ["Colour"] = new Color(0.8f, 0.2f, 0.1f) }).Geometry.Mesh;
			var colours = red.FaceAttrs.Get("color").Colors();
			int reds = 0, browns = 0;
			foreach (var c in colours)
			{
				if (c.r > c.g * 2)
				{
					reds++;
				}
				else if (c.r > c.g && c.g > c.b)
				{
					browns++;
				}
			}

			Assert.Greater(reds, colours.Length / 2, "autumn leaves");
			Assert.Greater(browns, 20, "the bark keeps its colour");
		}

		/// Faces whose colour is a shade of the given colour (shading and variation scale all three channels alike)
		private static int FacesOfHue(MeshData m, Color hue)
		{
			var n = 0;
			foreach (var c in m.FaceAttrs.Get("color").Colors())
			{
				var k = c.g / Mathf.Max(hue.g, 1e-4f);
				if (Mathf.Abs(c.r - hue.r * k) < 0.01f && Mathf.Abs(c.b - hue.b * k) < 0.01f)
				{
					n++;
				}
			}

			return n;
		}

		[Test]
		public void PalmHasCoconutsUnderItsFrondsOnARingedTrunk()
		{
			for (var seed = 1; seed <= 5; seed++)
			{
				var m = TreeFromGraph("Palm", seed);
				// Coconuts are icosahedra of twenty faces in their own brown-green
				var nuts = FacesOfHue(m, new Color(0.40f, 0.38f, 0.16f));
				Assert.AreEqual(0, nuts % 20, $"seed {seed}: whole coconuts");
				Assert.That(nuts / 20, Is.InRange(3, 8), $"seed {seed}: a bunch of three to eight coconuts");

				// The trunk rings: alternate darker ledges up the trunk
				var bark = new Color(0.52f, 0.45f, 0.36f);
				Assert.GreaterOrEqual(FacesOfHue(m, bark), 9 * 2 * 7, $"seed {seed}: a ringed trunk");
				var size = new Geometry { Mesh = m }.Bounds().size;
				Assert.Greater((size.x + size.z) * 0.5f, 0.6f, $"seed {seed}: fronds spread wide");
			}
		}

		[Test]
		public void FruitTreeBearsFruitInItsOwnColourAndSeedsVaryTheCrop()
		{
			var graph = TreeGraphs.Load("Fruit Tree") ?? TreeGraphs.Create("Fruit Tree");
			var plum = new Color(0.36f, 0.12f, 0.42f);
			var crops = new HashSet<int>();
			for (var seed = 1; seed <= 5; seed++)
			{
				var m = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = seed, ["Fruit Colour"] = plum }).Geometry.Mesh;
				var fruit = FacesOfHue(m, plum);
				Assert.AreEqual(0, fruit % 20, $"seed {seed}: whole fruit");
				Assert.That(fruit / 20, Is.InRange(5, 25), $"seed {seed}: fruit count");
				crops.Add(fruit / 20);
				var green = 0;
				foreach (var c in m.FaceAttrs.Get("color").Colors())
				{
					if (c.g > c.r * 1.2f && c.g > c.b * 1.5f)
					{
						green++;
					}
				}
				Assert.Greater(green, 500, $"seed {seed}: the leaves keep their green");
			}

			Assert.Greater(crops.Count, 1, "seeds give different crops");
			var apples = TreeFromGraph("Fruit Tree", 1);
			Assert.Greater(FacesOfHue(apples, TreeNode.AppleRed), 0, "apple red by default");
			var size = new Geometry { Mesh = apples }.Bounds().size;
			Assert.That((size.x + size.z) * 0.5f / size.y, Is.InRange(0.7f, 1.3f), "a rounded orchard tree");
		}

		[Test]
		public void TreeSpeciesAreGraphsOfPartsNotOneNode()
		{
			// Majeric: the landscape is built by graphs that load graphs; a species is parts composed in a graph
			foreach (var species in TreeNode.Species)
			{
				var graph = TreeGraphs.Load(species) ?? TreeGraphs.Create(species);
				Assert.IsFalse(graph.nodes.Exists(n => n.type == "Plant/Tree"), species + " still uses Plant/Tree");
				var groups = graph.nodes.FindAll(n => n.type == "Group/Node Group" || n.type == "Group/Repeat");
				Assert.GreaterOrEqual(groups.Count, 3, species + ": too few parts");
				foreach (var group in groups)
				{
					var part = group.GetDefault("Graph")?.obj as GeometryGraph;
					Assert.IsNotNull(part, $"{species}: a Node Group with no graph");
					Assert.IsTrue(UnityEditor.AssetDatabase.GetAssetPath(part).StartsWith(TreeGraphs.PartsFolder), $"{species}: {part.name} isn't a shared part");
				}
			}

			Assert.IsTrue((TreeGraphs.Load("Pine")).nodes.Exists(n => n.type == "Group/Repeat"), "a pine's tiers come from Repeat");
		}

		[Test]
		public void JaggedSkirtAndLeafletsMakeTheirFacets()
		{
			var skirt = Run(b => b.Output(b.Node("Plant/Jagged Skirt").Set("Points", 9).Set("Radius", 0.3f).Set("Height", 0.2f).Set("Droop", 0.4f), "Mesh")).Geometry;
			Assert.AreEqual(9 * 6, skirt.Mesh.FaceCount, "six facets per tip");
			Assert.Less(skirt.Bounds().min.y, 0, "the tips droop below the tier's foot");
			Assert.AreEqual(0.2f, skirt.Bounds().max.y, 1e-4f, "apex at Height");

			var frond = Run(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", new Vector3(1, 0, 0)).Set("Resolution", 6);
				b.Output(b.Node("Plant/Leaflets").From(line, "Curve", "Curve").Set("Width", 0.2f), "Mesh");
			}).Geometry.Mesh;
			Assert.AreEqual(5 * 2 * 2, frond.FaceCount, "a leaflet each side of each step, both faces drawn");
			var up = 0;
			for (var f = 0; f < frond.FaceCount; f++)
			{
				if (frond.FaceNormal(f).y > 0)
				{
					up++;
				}
			}
			Assert.AreEqual(frond.FaceCount / 2, up, "half face up, half face down");
		}

		[Test]
		public void JacarandaBlossomTakesItsColour()
		{
			var graph = TreeGraphs.Load("Jacaranda") ?? TreeGraphs.Create("Jacaranda");
			var blue = new Color(0.2f, 0.3f, 0.9f);
			var m = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = 1, ["Blossom Colour"] = blue }).Geometry.Mesh;
			Assert.Greater(FacesOfHue(m, blue), m.FaceCount / 3, "blossom covers the crown");
			var green = 0;
			foreach (var c in m.FaceAttrs.Get("color").Colors())
			{
				if (c.g > c.r * 1.2f && c.g > c.b * 1.5f)
				{
					green++;
				}
			}
			Assert.Greater(green, 20, "some green leaves show through");
		}

		[Test]
		public void TreeWoodAndLeavesTogetherAreTheWholeTree()
		{
			// LodGraphs.TreeWithLevels keeps the Wood at every level and simplifies the Leaves: the two must be the
			// tree, split, at the same scale
			foreach (var species in TreeNode.Species)
			{
				var graph = TreeGraphs.Load(species) ?? TreeGraphs.Create(species);
				var r = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = 2 });
				Assert.IsTrue(r.Ok, species + ": " + string.Join("; ", r.Errors));
				var whole = r.Geometry.Mesh;
				var wood = (r.Outputs[LodGraphs.Wood] as Geometry)?.Mesh;
				var leaves = (r.Outputs[LodGraphs.Leaves] as Geometry)?.Mesh;
				Assert.IsNotNull(wood, species + ": no wood");
				Assert.IsNotNull(leaves, species + ": no leaves");
				Assert.AreEqual(whole.FaceCount, wood.FaceCount + leaves.FaceCount, species + ": wood and leaves aren't the whole tree");
				Assert.AreEqual(TreeWriter.Triangles(whole), TreeWriter.Triangles(wood) + TreeWriter.Triangles(leaves), species + ": triangles");
				var all = new Geometry { Mesh = whole }.Bounds();
				var trunk = new Geometry { Mesh = wood }.Bounds();
				var crown = new Geometry { Mesh = leaves }.Bounds();
				Assert.AreEqual(all.max.y, Mathf.Max(trunk.max.y, crown.max.y), 1e-4f, species + ": parts scaled as the whole");
				Assert.AreEqual(all.min.y, Mathf.Min(trunk.min.y, crown.min.y), 1e-4f, species + ": parts scaled as the whole");
				Assert.Less(trunk.min.y, 0.01f, species + ": the wood stands on the ground");
			}
		}
	}
}
