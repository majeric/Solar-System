using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using static GeometryNodes.Editor.GeometryNodesTests;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// The game's examples: land use, the abandoned town, the stewardship post, Hill Town's mix of forms, the building
	/// showcases; the graph layout on the forest and the town; buildings' levels of detail
	public partial class HeliopauseNodesTests
	{
		/// Far from the open scene's own colliders, where a test lays its own ground
		private static readonly Vector3 ExamplesFar = new(-9000, 9000, 9000);

		/// A flat ground collider top at ExamplesFar's height (tilted by slope degrees about z), destroyed by the caller
		private static GameObject ExamplesGround(float slope = 0)
		{
			GameObject go = new GameObject("Examples test ground");
			BoxCollider box = go.AddComponent<BoxCollider>();
			box.size = new Vector3(200, 1, 200);
			box.center = new Vector3(0, -0.5f, 0);
			go.transform.SetPositionAndRotation(ExamplesFar, Quaternion.Euler(0, 0, slope));
			Physics.SyncTransforms();
			return go;
		}

		[Test]
		public void LandUseGrowsJoinedBandsOutFromTheCentre()
		{
			List<Vector2> boundary = new List<Vector2> { new(-30, -30), new(30, -30), new(30, 30), new(-30, 30) };
			List<Vector3> seeds = RandomSeeds(120, 30, 9);
			for (int i = 0; i < 4; i++)
			{
				LloydRelaxNode.Step(seeds, boundary, 0);
			}
			MeshData cells = VoronoiRegionsNode.Cells(seeds, boundary, 0, 0, out _);
			List<Vector2>[] polys = Enumerable.Range(0, cells.FaceCount).Select(f => RegionOps.FacePolygon(cells, f)).ToArray();
			float[] shares = new[] { 0.15f, 0.3f, 0.3f, 0.25f };
			int[] use = LandUseNode.Grow(polys, 4, shares, new Vector3(5, 0, -5), 0.5f, 0.5f, 3);
			int n = polys.Length;
			Assert.IsTrue(use.All(u => u >= 0 && u < 4), "every cell tagged");
			for (int u = 0; u < 3; u++)
			{
				Assert.AreEqual(Mathf.RoundToInt(shares[u] * n), use.Count(x => x == u), 0.01f, "use " + u + "'s share");
			}

			// The city holds the cell nearest the centre, and each use is one joined patch
			Vector2[] centres = polys.Select(LloydRelaxNode.Centroid).ToArray();
			int nearest = Enumerable.Range(0, n).OrderBy(f => (centres[f] - new Vector2(5, -5)).sqrMagnitude).First();
			Assert.AreEqual(0, use[nearest]);
			List<int>[] neighbours = LandUseNode.Neighbours(polys, 0.5f);
			Assert.IsTrue(neighbours.All(l => l.Count >= 2), "Voronoi cells have neighbours");
			// (the last use takes the leftovers, which may be in pieces)
			for (int u = 0; u < 3; u++)
			{
				List<int> mine = Enumerable.Range(0, n).Where(f => use[f] == u).ToList();
				HashSet<int> seen = new HashSet<int> { mine[0] };
				Queue<int> queue = new Queue<int>(seen);
				while (queue.Count > 0)
				{
					foreach (int m in neighbours[queue.Dequeue()])
					{
						if (use[m] == u && seen.Add(m))
						{
							queue.Enqueue(m);
						}
					}
				}
				Assert.AreEqual(mine.Count, seen.Count, $"use {u} is one joined patch");
			}

			// Bands: each use further out on average than the one before
			float[] mean = Enumerable.Range(0, 4).Select(u => Enumerable.Range(0, n).Where(f => use[f] == u).Average(f => (centres[f] - new Vector2(5, -5)).magnitude)).ToArray();
			for (int u = 1; u < 4; u++)
			{
				Assert.Greater(mean[u], mean[u - 1], "use " + u + " lies outside use " + (u - 1));
			}

			// Cells with paths between them (a gap) are still neighbours
			MeshData gapped = VoronoiRegionsNode.Cells(seeds, boundary, 1f, 0, out _);
			List<Vector2>[] gappedPolys = Enumerable.Range(0, gapped.FaceCount).Select(f => RegionOps.FacePolygon(gapped, f)).ToArray();
			Assert.Greater(LandUseNode.Neighbours(gappedPolys, 1.5f).Sum(l => l.Count), neighbours.Sum(l => l.Count) * 0.8f, "neighbours across 1 m paths");
		}

		[Test]
		public void LandUseExampleTagsEveryCellAndColoursThem()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.LandUse);
			MeshData regions = ((Geometry)r.Outputs["Regions"]).Mesh;
			Assert.AreEqual(70, regions.FaceCount);
			int[] use = regions.FaceAttrs.Get(LandUseNode.UseAttribute).Ints();
			Assert.AreEqual(Mathf.RoundToInt(0.12f * 70), use.Count(u => u == 0), "the city's share");
			Color[] colours = regions.FaceAttrs.Get("color").Colors();
			for (int f = 0; f < use.Length; f++)
			{
				Assert.AreEqual(LandUseNode.Colours[new[] { "City", "Suburb", "Farmland", "Forest" }[use[f]]], colours[f]);
			}
			Assert.Greater(r.Geometry.Count(Domain.Instance), 20, "city blocks and forest trees");
		}

		[Test]
		public void AbandonedTownHasMeadowRuinsDarkWindowsAndFewLights()
		{
			GameObject ground = ExamplesGround();
			GraphBuilder b = GraphBuilder.New();
			try
			{
				HeliopauseExampleGraphs.AbandonedTown(b);
				GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(ExamplesFar));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				MeshData plots = ((Geometry)r.Outputs["Plots"]).Mesh;
				Assert.GreaterOrEqual(plots.FaceCount, 6, "a town's worth of plots");

				// A few lights: some posts lit, most dark
				int lamps = ((Geometry)r.Outputs["Lamps"]).Count(Domain.Point);
				int lights = r.Geometry.AllLights().Count;
				Assert.GreaterOrEqual(lights, 1);
				Assert.Less(lights, lamps, "most lamps dead");

				// Dark windows, no bright glass, and ruins' stone
				Color[] colours = r.Geometry.Mesh.FaceAttrs.Get("color").Colors();
				Assert.IsTrue(colours.Contains(DoorsNode.DarkGlass), "dark windows");
				Assert.IsFalse(colours.Contains(FloorsNode.Glass), "no lit glass");
				// Every fourth plot a ruin: walls on it, but no white floor slabs
				int[] ids = plots.FaceAttrs.Get("region").Ints();
				MeshData mesh = r.Geometry.Mesh;
				int ruins = 0;
				for (int f = 0; f < plots.FaceCount; f++)
				{
					if (ids[f] % 4 != 1)
					{
						continue;
					}
					List<Vector2> plot = RegionOps.FacePolygon(plots, f);
					List<int> on = Enumerable.Range(0, mesh.FaceCount).Where(g => RegionOps.Contains(plot, new Vector2(mesh.FaceCentre(g).x, mesh.FaceCentre(g).z))).ToList();
					Assert.Greater(on.Count, 0, "walls on ruin plot " + f);
					Assert.IsFalse(on.Any(g => colours[g] == FloorsNode.White), "no floors on ruin plot " + f);
					ruins++;
				}

				Assert.Greater(ruins, 0, "a house gone to ruin");

				// The meadow: plenty of it, none on the lanes or the plots
				Vector3[] meadow = ((Geometry)r.Outputs["Meadow"]).Positions(Domain.Instance);
				Assert.Greater(meadow.Length, 500);
				List<Vector2>[] lanes = new[] { "-24,0,-6; -8,0,-3; 8,0,-6; 24,0,-3", "3,0,-5; 5,0,8; 2,0,24" }.Select(Polyline).ToArray();
				foreach (Vector3 p in meadow)
				{
					Vector2 q = new Vector2(p.x, p.z);
					foreach (List<Vector2> lane in lanes)
					{
						for (int i = 0; i + 1 < lane.Count; i++)
						{
							Assert.Greater(Mathf.Sqrt(RegionOps.SegmentDistanceSq(q, lane[i], lane[i + 1])), 2.3f, "meadow off the lanes");
						}
					}
					for (int f = 0; f < plots.FaceCount; f++)
					{
						Assert.IsFalse(RegionOps.Contains(RegionOps.FacePolygon(plots, f), q), "meadow off the plots");
					}
				}
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				Object.DestroyImmediate(ground);
			}
		}

		private static List<Vector2> Polyline(string points) => points.Split(';').Select(s =>
		{
			float[] c = s.Split(',').Select(v => float.Parse(v.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
			return new Vector2(c[0], c[2]);
		}).ToList();

		[Test]
		public void StewardshipPostHasALitDoorItsKitsAndAClearing()
		{
			GameObject ground = ExamplesGround();
			GeometryGraph mast = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(LandmarkGraphs.Folder + "/Weather Mast.asset");
			GeometryGraph station = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(LandmarkGraphs.Folder + "/Seed Station.asset");
			GraphBuilder b = GraphBuilder.New();
			try
			{
				HeliopauseExampleGraphs.StewardshipPost(b, mast, station);
				GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(ExamplesFar));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));

				// The lamp over the door: in front of the villa (its front at z = 3.75), at head height over the path
				List<PointLightData> door = r.Geometry.AllLights().Where(l => Mathf.Abs(l.Position.x - 2) < 4 && l.Position.z < 4.5f && l.Position.z > 2).ToList();
				Assert.AreEqual(1, door.Count, "one lamp at the villa's door: " + string.Join(", ", r.Geometry.AllLights().Select(l => l.Position)));
				Assert.AreEqual(3.3f, door[0].Position.y, 0.6f, "over the door");

				// The clearing: oaks round it, none within it or at the mast's foot
				Vector3[] trees = ((Geometry)r.Outputs["Trees"]).Positions(Domain.Point);
				Assert.Greater(trees.Length, 15);
				foreach (Vector3 t in trees)
				{
					Assert.Greater(new Vector2(t.x, t.z).magnitude, HeliopauseExampleGraphs.StewardshipClearing - 0.01f, "outside the clearing");
					Assert.Greater((t - HeliopauseExampleGraphs.StewardshipMast).magnitude, 9 - 0.01f, "clear of the mast");
				}

				if (mast == null)
				{
					Assert.Inconclusive("Create Landmark Graphs hasn't made the Weather Mast");
				}
				Assert.Greater(r.Geometry.Bounds().max.y, 20, "the weather mast, the hero, stands over everything");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				Object.DestroyImmediate(ground);
			}
		}

		private static int[] HillForms(int seeds, float width = 7, float depth = 6.5f)
		{
			int[] forms = new int[seeds];
			GeometryGraph house = HeliopauseExampleGraphs.HillHouse();
			try
			{
				for (int s = 0; s < seeds; s++)
				{
					GraphResult r = house.Evaluate(new Dictionary<string, object>
					{
						["Region"] = HomesGraphs.Plot(Vector3.zero, width, depth), ["Seed"] = s,
						["Paths"] = HomesGraphs.PathLine(new Vector3(-20, 0, -6), new Vector3(20, 0, -6)),
					}, Matrix4x4.Translate(ExamplesFar));
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					int[] form = r.Geometry.Mesh.FaceAttrs.Get("form").Ints();
					Assert.IsTrue(form.All(f => f == form[0]), "one form per plot");
					forms[s] = form[0];
				}
			}
			finally { GeometryGraph.Free(house); }

			return forms;
		}

		[Test]
		public void HillTownMixesVillasCurvedBlocksAndTowersWithVillasOnSlopes()
		{
			GameObject flat = ExamplesGround();
			try
			{
				int[] forms = HillForms(16);
				Debug.Log("Hill Town forms on the flat: " + string.Join(",", forms));
				foreach (int form in new[] { HeliopauseExampleGraphs.HillTower, HeliopauseExampleGraphs.HillCurvedBlock, HeliopauseExampleGraphs.HillVilla })
				{
					Assert.Contains(form, forms, "every form turns up");
				}
			}
			finally { Object.DestroyImmediate(flat); }

			// 14 degrees across a 7 m plot rises 1.7 m: a villa, whatever the seed
			GameObject slope = ExamplesGround(14);
			try
			{
				Assert.IsTrue(HillForms(6).All(f => f == HeliopauseExampleGraphs.HillVilla), "villas on the slope");
			}
			finally { Object.DestroyImmediate(slope); }
		}

		[Test]
		public void ShowcasesFitTheirPlotsAndRefuseRowsThatDont()
		{
			foreach ((string name, Action<GraphBuilder> build) in HeliopauseExamples.Buildings)
			{
				GraphBuilder b = GraphBuilder.New();
				try { build(b); }
				catch (Exception e) { Assert.Fail($"{name}: {e.Message}"); }
				finally { GeometryGraph.Free(b.Graph); }
			}

			// Plots without buildings: one region each, inside the 50 m plot, with their seeds
			HeliopauseExampleGraphs.ShowcasePlot[] plots = new[] { new HeliopauseExampleGraphs.ShowcasePlot("A", null, new Vector2(20, 10), 3), new HeliopauseExampleGraphs.ShowcasePlot("B", null, new Vector2(24, 12), 4) };
			GraphResult r = Run(g => HeliopauseExampleGraphs.BuildingShowcase(g, plots, new[] { new HeliopauseExampleGraphs.ShowcasePlot("C", null, new Vector2(40, 30), 5) }));
			MeshData mesh = ((Geometry)r.Outputs["Plots"]).Mesh;
			Assert.AreEqual(3, mesh.FaceCount);
			Assert.AreEqual(new[] { 3, 4, 5 }, mesh.FaceAttrs.Get("region").Ints());
			Assert.IsTrue(mesh.Positions.All(p => Mathf.Abs(p.x) <= 25 && Mathf.Abs(p.z) <= 25));
			GraphBuilder refused = GraphBuilder.New();
			try
			{
				Assert.Throws<ArgumentException>(() => HeliopauseExampleGraphs.BuildingShowcase(refused, new[] { new HeliopauseExampleGraphs.ShowcasePlot("Wide", null, new Vector2(52, 10)) }));
				Assert.Throws<ArgumentException>(() => HeliopauseExampleGraphs.BuildingShowcase(refused, new[] { plots[0] }, new[] { new HeliopauseExampleGraphs.ShowcasePlot("Deep", null, new Vector2(10, 40)) }));
			}
			finally { GeometryGraph.Free(refused.Graph); }
		}

		[Test]
		public void LayoutRunsLeftToRightWithoutOverlapsAndCutsCrossings()
		{
			foreach ((string name, Action<GraphBuilder> build) in new (string, Action<GraphBuilder>)[] { ("Kerr Forest", HeliopauseExampleGraphs.KerrForest), ("Hill Town", HeliopauseExampleGraphs.HillTown), ("Scatter on Hills", ExampleGraphs.ScatterOnHills) })
			{
				GraphBuilder b = GraphBuilder.New(name);
				try
				{
					build(b);
					GeometryGraph g = b.Graph;
					GeometryNodesExamples.LayoutByDepth(g);
					int before = Crossings(g);
					GeometryGraphLayout.Layout(g);
					int after = Crossings(g);
					Assert.LessOrEqual(after, before, name + ": fewer crossing links than the old layout");
					foreach (LinkData l in g.links)
					{
						Assert.Less(g.Node(l.fromNode).position.x, g.Node(l.toNode).position.x, $"{name}: every link runs left to right");
					}
					List<Rect> boxes = g.nodes.Select(n => Box(g, n)).ToList();
					for (int i = 0; i < boxes.Count; i++)
					{
						for (int j = i + 1; j < boxes.Count; j++)
					{
						Assert.IsFalse(boxes[i].Overlaps(boxes[j]), $"{name}: {g.nodes[i].type} and {g.nodes[j].type} overlap");
					}
					}
					NodeData output = g.FindNode(GroupOutputNode.Path);
					Assert.AreEqual(g.nodes.Max(n => n.position.x), output.position.x, name + ": the output on the right");
					NodeData input = g.FindNode(GroupInputNode.Path);
					if (input != null && g.links.Any(l => l.fromNode == input.id))
					{
						Assert.AreEqual(g.nodes.Min(n => n.position.x), input.position.x, name + ": the inputs on the left");
					}
					Debug.Log($"{name}: {before} crossings before, {after} after");
				}
				finally { Object.DestroyImmediate(b.Graph); }
			}
		}

		[Test]
		public void LayingOutASelectionMovesOnlyItWhereItStood()
		{
			GraphBuilder b = GraphBuilder.New("Selection");
			try
			{
				HeliopauseExampleGraphs.KerrForest(b);
				GeometryGraph g = b.Graph;
				GeometryNodesExamples.LayoutByDepth(g);
				List<int> chosen = g.nodes.Take(5).Select(n => n.id).ToList();
				Dictionary<int, Vector2> others = g.nodes.Where(n => !chosen.Contains(n.id)).ToDictionary(n => n.id, n => n.position);
				Vector2 corner = new Vector2(chosen.Min(id => g.Node(id).position.x), chosen.Min(id => g.Node(id).position.y));
				GeometryGraphLayout.Layout(g, chosen);
				foreach (KeyValuePair<int, Vector2> kv in others)
				{
					Assert.AreEqual(kv.Value, g.Node(kv.Key).position, "an unselected node stayed put");
				}
				Assert.AreEqual(corner, new Vector2(chosen.Min(id => g.Node(id).position.x), chosen.Min(id => g.Node(id).position.y)), "laid out where it stood");
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void BuildingsGetASimplerShellAndAMassingBlock()
		{
			StringBuilder report = new StringBuilder();
			int tested = 0;
			foreach (GeometryGraph building in new[] { HomesGraphs.Load("Farmhouse"), HomesGraphs.Load("Mid-Rise"), TownGraphs.Load("Shop House") })
			{
				if (building == null)
				{
					continue;
				}
				GraphBuilder b = GraphBuilder.New(building.name + " levels");
				try
				{
					LodGraphs.BuildBuildingWithLevels(b, building);
					foreach (GraphParameter input in building.inputs)
					{
						Assert.IsNotNull(b.Graph.Input(input.name), $"{building.name}: {input.name} passes through");
					}
					foreach (GraphParameter output in building.outputs)
					{
						Assert.IsTrue(b.Graph.outputs.Exists(o => o.name == output.name), $"{building.name}: {output.name} passes through");
					}
					GraphResult r = b.Graph.Evaluate();
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					MeshData m = r.Geometry.Mesh;
					int[] triangles = new int[3];
					float[] low = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
					int[] levels = m.FaceAttrs.Get(Geometry.LevelAttribute).Ints();
					for (int f = 0; f < m.FaceCount; f++)
					{
						triangles[levels[f]] += Mathf.Max(0, m.FaceSize[f] - 2);
						for (int i = 0; i < m.FaceSize[f]; i++)
						{
							low[levels[f]] = Mathf.Min(low[levels[f]], m.Positions[m.Corner(f, i)].y);
						}
					}

					report.Append($"{building.name}: {triangles[0]} near, {triangles[1]} middle, {triangles[2]} far triangles; ");
					Assert.Less(triangles[1], triangles[0], building.name + ": the middle level is simpler");
					Assert.Less(triangles[2], triangles[1], building.name + ": the far level simpler still");
					Assert.AreEqual(low[0], low[2], LodGraphs.BuildingFarCell * 0.5f + 1e-3f, building.name + ": the far block stands where the building does");
					Assert.AreEqual(new LodDistances(LodGraphs.BuildingMiddleDistance, LodGraphs.BuildingFarDistance, 0), r.Geometry.LodSets.Values.Single());
					tested++;
				}
				finally
				{
					GeometryGraph.Free(b.Graph);
				}
			}

			Debug.Log(report.ToString());
			Assert.Greater(tested, 0, "found building graphs to test");
		}
	}
}
