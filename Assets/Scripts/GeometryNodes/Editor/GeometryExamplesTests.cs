using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// The land-use nodes and the examples added with them: the building showcases, the stewardship post, the
	/// abandoned town and Hill Town's mix of forms
	public partial class GeometryNodesTests
	{
		/// Far from the open scene's own colliders, where a test lays its own ground
		private static readonly Vector3 ExamplesFar = new(-9000, 9000, 9000);

		/// A flat ground collider top at ExamplesFar's height (tilted by slope degrees about z), destroyed by the caller
		private static GameObject ExamplesGround(float slope = 0)
		{
			var go = new GameObject("Examples test ground");
			var box = go.AddComponent<BoxCollider>();
			box.size = new Vector3(200, 1, 200);
			box.center = new Vector3(0, -0.5f, 0);
			go.transform.SetPositionAndRotation(ExamplesFar, Quaternion.Euler(0, 0, slope));
			Physics.SyncTransforms();
			return go;
		}

		private static List<Vector3> RandomSeeds(int count, float half, int seed)
		{
			var list = new List<Vector3>();
			for (var i = 0; i < count; i++) list.Add(new Vector3(GeoRandom.Range(i, seed, -half, half), 0, GeoRandom.Range(i, seed, -half, half, 1)));
			return list;
		}

		private static float AreaSpread(List<Vector3> seeds, List<Vector2> boundary)
		{
			var cells = VoronoiRegionsNode.Cells(seeds, boundary, 0, 0, out _);
			var areas = Enumerable.Range(0, cells.FaceCount).Select(f => RegionOps.SignedArea(RegionOps.FacePolygon(cells, f))).ToList();
			var mean = areas.Average();
			return Mathf.Sqrt(areas.Select(a => (a - mean) * (a - mean)).Average()) / mean;
		}

		[Test]
		public void ExamplesRenderStandsItsSceneApartWithTheOtherScenesLightsOff()
		{
			// The other scene's light first: a new scene becomes the active one, where new objects go
			var elsewhere = new GameObject("Examples render test light", typeof(Light));
			var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
			try
			{
				var root = new GameObject("Examples render test root");
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
				root.transform.position = new Vector3(1, 2, 3);
				var own = new GameObject("Examples render test sun", typeof(Light));
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(own, scene);
				// SetApart switches off every other open scene's lights, the main scene's sun included: put them back
				// even if an assert fails. A failed run once left the open LargeSolarSystem with its sun and its
				// shadow caster off, and the whole game unlit (2026-10-04)
				var restore = GeometryNodesExamples.SetApart(scene, GeometryNodesExamples.RenderOffset);
				var restored = false;
				try
				{
					AssertNear(new Vector3(1, 2, 3) + GeometryNodesExamples.RenderOffset, root.transform.position, 1e-3f, "the scene's roots stand off");
					Assert.IsFalse(elsewhere.GetComponent<Light>().enabled, "another scene's light is off");
					Assert.IsTrue(own.GetComponent<Light>().enabled, "its own sun still shines");
					restore();
					restored = true;
				}
				finally
				{
					if (!restored) restore();
				}

				AssertNear(new Vector3(1, 2, 3), root.transform.position, 1e-3f, "and back after");
				Assert.IsTrue(elsewhere.GetComponent<Light>().enabled, "the other scene's light back on");
			}
			finally
			{
				Object.DestroyImmediate(elsewhere);
				UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
			}
		}

		[Test]
		public void LloydRelaxSpreadsCellsEvenly()
		{
			var boundary = new List<Vector2> { new(-20, -20), new(20, -20), new(20, 20), new(-20, 20) };
			var seeds = RandomSeeds(60, 20, 5);
			var before = AreaSpread(seeds, boundary);
			for (var i = 0; i < 5; i++) LloydRelaxNode.Step(seeds, boundary, 0);
			var after = AreaSpread(seeds, boundary);
			Debug.Log($"Lloyd relax: cell area spread {before:0.00} -> {after:0.00}");
			Assert.Less(after, before * 0.5f, "the cells even out");
			Assert.IsTrue(seeds.All(p => Mathf.Abs(p.x) <= 20 && Mathf.Abs(p.z) <= 20), "the points stay inside");

			// Through the node: the same points, their count and attributes kept
			var b = GraphBuilder.New();
			try
			{
				var where = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-20, 0, -20)).Set("Max Vector", new Vector3(20, 0, 20));
				var points = b.Node("Mesh/Points").Set("Count", 60).From(where, "Value", "Position");
				var tagged = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Point").Set("Name", "tag").Set("Value", 7).From(points, "Points", "Geometry");
				b.Output(b.Node("Region/Lloyd Relax").Set("Boundary Size", new Vector3(40, 0, 40)).Set("Iterations", 5).From(tagged, "Geometry", "Points"), "Points");
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(60, r.Geometry.Count(Domain.Point));
				Assert.IsTrue(r.Geometry.Attributes(Domain.Point).Get("tag").Ints().All(v => v == 7), "attributes kept");
				Assert.Less(AreaSpread(r.Geometry.Positions(Domain.Point).ToList(), boundary), before * 0.5f);
			}
			finally { GeometryGraph.Free(b.Graph); }
		}

		[Test]
		public void LandUseGrowsJoinedBandsOutFromTheCentre()
		{
			var boundary = new List<Vector2> { new(-30, -30), new(30, -30), new(30, 30), new(-30, 30) };
			var seeds = RandomSeeds(120, 30, 9);
			for (var i = 0; i < 4; i++) LloydRelaxNode.Step(seeds, boundary, 0);
			var cells = VoronoiRegionsNode.Cells(seeds, boundary, 0, 0, out _);
			var polys = Enumerable.Range(0, cells.FaceCount).Select(f => RegionOps.FacePolygon(cells, f)).ToArray();
			var shares = new[] { 0.15f, 0.3f, 0.3f, 0.25f };
			var use = LandUseNode.Grow(polys, 4, shares, new Vector3(5, 0, -5), 0.5f, 0.5f, 3);
			var n = polys.Length;
			Assert.IsTrue(use.All(u => u >= 0 && u < 4), "every cell tagged");
			for (var u = 0; u < 3; u++) Assert.AreEqual(Mathf.RoundToInt(shares[u] * n), use.Count(x => x == u), 0.01f, "use " + u + "'s share");

			// The city holds the cell nearest the centre, and each use is one joined patch
			var centres = polys.Select(LloydRelaxNode.Centroid).ToArray();
			var nearest = Enumerable.Range(0, n).OrderBy(f => (centres[f] - new Vector2(5, -5)).sqrMagnitude).First();
			Assert.AreEqual(0, use[nearest]);
			var neighbours = LandUseNode.Neighbours(polys, 0.5f);
			Assert.IsTrue(neighbours.All(l => l.Count >= 2), "Voronoi cells have neighbours");
			// (the last use takes the leftovers, which may be in pieces)
			for (var u = 0; u < 3; u++)
			{
				var mine = Enumerable.Range(0, n).Where(f => use[f] == u).ToList();
				var seen = new HashSet<int> { mine[0] };
				var queue = new Queue<int>(seen);
				while (queue.Count > 0)
					foreach (var m in neighbours[queue.Dequeue()])
						if (use[m] == u && seen.Add(m)) queue.Enqueue(m);
				Assert.AreEqual(mine.Count, seen.Count, $"use {u} is one joined patch");
			}

			// Bands: each use further out on average than the one before
			var mean = Enumerable.Range(0, 4).Select(u => Enumerable.Range(0, n).Where(f => use[f] == u).Average(f => (centres[f] - new Vector2(5, -5)).magnitude)).ToArray();
			for (var u = 1; u < 4; u++) Assert.Greater(mean[u], mean[u - 1], "use " + u + " lies outside use " + (u - 1));

			// Cells with paths between them (a gap) are still neighbours
			var gapped = VoronoiRegionsNode.Cells(seeds, boundary, 1f, 0, out _);
			var gappedPolys = Enumerable.Range(0, gapped.FaceCount).Select(f => RegionOps.FacePolygon(gapped, f)).ToArray();
			Assert.Greater(LandUseNode.Neighbours(gappedPolys, 1.5f).Sum(l => l.Count), neighbours.Sum(l => l.Count) * 0.8f, "neighbours across 1 m paths");
		}

		[Test]
		public void LandUseExampleTagsEveryCellAndColoursThem()
		{
			var r = Run(ExampleGraphs.LandUse);
			var regions = ((Geometry)r.Outputs["Regions"]).Mesh;
			Assert.AreEqual(70, regions.FaceCount);
			var use = regions.FaceAttrs.Get(LandUseNode.UseAttribute).Ints();
			Assert.AreEqual(Mathf.RoundToInt(0.12f * 70), use.Count(u => u == 0), "the city's share");
			var colours = regions.FaceAttrs.Get("color").Colors();
			for (var f = 0; f < use.Length; f++) Assert.AreEqual(LandUseNode.Colours[new[] { "City", "Suburb", "Farmland", "Forest" }[use[f]]], colours[f]);
			Assert.Greater(r.Geometry.Count(Domain.Instance), 20, "city blocks and forest trees");
		}

		[Test]
		public void AbandonedTownHasMeadowRuinsDarkWindowsAndFewLights()
		{
			var ground = ExamplesGround();
			var b = GraphBuilder.New();
			try
			{
				ExampleGraphs.AbandonedTown(b);
				var r = b.Graph.Evaluate(null, Matrix4x4.Translate(ExamplesFar));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var plots = ((Geometry)r.Outputs["Plots"]).Mesh;
				Assert.GreaterOrEqual(plots.FaceCount, 6, "a town's worth of plots");

				// A few lights: some posts lit, most dark
				var lamps = ((Geometry)r.Outputs["Lamps"]).Count(Domain.Point);
				var lights = r.Geometry.AllLights().Count;
				Assert.GreaterOrEqual(lights, 1);
				Assert.Less(lights, lamps, "most lamps dead");

				// Dark windows, no bright glass, and ruins' stone
				var colours = r.Geometry.Mesh.FaceAttrs.Get("color").Colors();
				Assert.IsTrue(colours.Contains(DoorsNode.DarkGlass), "dark windows");
				Assert.IsFalse(colours.Contains(FloorsNode.Glass), "no lit glass");
				// Every fourth plot a ruin: walls on it, but no white floor slabs
				var ids = plots.FaceAttrs.Get("region").Ints();
				var mesh = r.Geometry.Mesh;
				var ruins = 0;
				for (var f = 0; f < plots.FaceCount; f++)
				{
					if (ids[f] % 4 != 1) continue;
					var plot = RegionOps.FacePolygon(plots, f);
					var on = Enumerable.Range(0, mesh.FaceCount).Where(g => RegionOps.Contains(plot, new Vector2(mesh.FaceCentre(g).x, mesh.FaceCentre(g).z))).ToList();
					Assert.Greater(on.Count, 0, "walls on ruin plot " + f);
					Assert.IsFalse(on.Any(g => colours[g] == FloorsNode.White), "no floors on ruin plot " + f);
					ruins++;
				}

				Assert.Greater(ruins, 0, "a house gone to ruin");

				// The meadow: plenty of it, none on the lanes or the plots
				var meadow = ((Geometry)r.Outputs["Meadow"]).Positions(Domain.Instance);
				Assert.Greater(meadow.Length, 500);
				var lanes = new[] { "-24,0,-6; -8,0,-3; 8,0,-6; 24,0,-3", "3,0,-5; 5,0,8; 2,0,24" }.Select(Polyline).ToArray();
				foreach (var p in meadow)
				{
					var q = new Vector2(p.x, p.z);
					foreach (var lane in lanes)
						for (var i = 0; i + 1 < lane.Count; i++) Assert.Greater(Mathf.Sqrt(RegionOps.SegmentDistanceSq(q, lane[i], lane[i + 1])), 2.3f, "meadow off the lanes");
					for (var f = 0; f < plots.FaceCount; f++) Assert.IsFalse(RegionOps.Contains(RegionOps.FacePolygon(plots, f), q), "meadow off the plots");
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
			var c = s.Split(',').Select(v => float.Parse(v.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
			return new Vector2(c[0], c[2]);
		}).ToList();

		[Test]
		public void StewardshipPostHasALitDoorItsKitsAndAClearing()
		{
			var ground = ExamplesGround();
			var mast = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(LandmarkGraphs.Folder + "/Weather Mast.asset");
			var station = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(LandmarkGraphs.Folder + "/Seed Station.asset");
			var b = GraphBuilder.New();
			try
			{
				ExampleGraphs.StewardshipPost(b, mast, station);
				var r = b.Graph.Evaluate(null, Matrix4x4.Translate(ExamplesFar));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));

				// The lamp over the door: in front of the villa (its front at z = 3.75), at head height over the path
				var door = r.Geometry.AllLights().Where(l => Mathf.Abs(l.Position.x - 2) < 4 && l.Position.z < 4.5f && l.Position.z > 2).ToList();
				Assert.AreEqual(1, door.Count, "one lamp at the villa's door: " + string.Join(", ", r.Geometry.AllLights().Select(l => l.Position)));
				Assert.AreEqual(3.3f, door[0].Position.y, 0.6f, "over the door");

				// The clearing: oaks round it, none within it or at the mast's foot
				var trees = ((Geometry)r.Outputs["Trees"]).Positions(Domain.Point);
				Assert.Greater(trees.Length, 15);
				foreach (var t in trees)
				{
					Assert.Greater(new Vector2(t.x, t.z).magnitude, ExampleGraphs.StewardshipClearing - 0.01f, "outside the clearing");
					Assert.Greater((t - ExampleGraphs.StewardshipMast).magnitude, 9 - 0.01f, "clear of the mast");
				}

				if (mast == null) Assert.Inconclusive("Create Landmark Graphs hasn't made the Weather Mast");
				Assert.Greater(r.Geometry.Bounds().max.y, 20, "the weather mast, the hero, stands over everything");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				Object.DestroyImmediate(ground);
			}
		}

		private static int[] HillForms(GameObject ground, int seeds, float width = 7, float depth = 6.5f)
		{
			var forms = new int[seeds];
			var house = ExampleGraphs.HillHouse();
			try
			{
				for (var s = 0; s < seeds; s++)
				{
					var r = house.Evaluate(new Dictionary<string, object>
					{
						["Region"] = HomesGraphs.Plot(Vector3.zero, width, depth), ["Seed"] = s,
						["Paths"] = HomesGraphs.PathLine(new Vector3(-20, 0, -6), new Vector3(20, 0, -6)),
					}, Matrix4x4.Translate(ExamplesFar));
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					var form = r.Geometry.Mesh.FaceAttrs.Get("form").Ints();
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
			var flat = ExamplesGround();
			try
			{
				var forms = HillForms(flat, 16);
				Debug.Log("Hill Town forms on the flat: " + string.Join(",", forms));
				foreach (var form in new[] { ExampleGraphs.HillTower, ExampleGraphs.HillCurvedBlock, ExampleGraphs.HillVilla })
					Assert.Contains(form, forms, "every form turns up");
			}
			finally { Object.DestroyImmediate(flat); }

			// 14 degrees across a 7 m plot rises 1.7 m: a villa, whatever the seed
			var slope = ExamplesGround(14);
			try
			{
				Assert.IsTrue(HillForms(slope, 6).All(f => f == ExampleGraphs.HillVilla), "villas on the slope");
			}
			finally { Object.DestroyImmediate(slope); }
		}

		[Test]
		public void ShowcasesFitTheirPlotsAndRefuseRowsThatDont()
		{
			foreach (var (name, build) in GeometryNodesExamples.Buildings)
			{
				var b = GraphBuilder.New();
				try { build(b); }
				catch (System.Exception e) { Assert.Fail($"{name}: {e.Message}"); }
				finally { GeometryGraph.Free(b.Graph); }
			}

			// Plots without buildings: one region each, inside the 50 m plot, with their seeds
			var plots = new[] { new ExampleGraphs.ShowcasePlot("A", null, new Vector2(20, 10), 3), new ExampleGraphs.ShowcasePlot("B", null, new Vector2(24, 12), 4) };
			var r = Run(g => ExampleGraphs.BuildingShowcase(g, plots, new[] { new ExampleGraphs.ShowcasePlot("C", null, new Vector2(40, 30), 5) }));
			var mesh = ((Geometry)r.Outputs["Plots"]).Mesh;
			Assert.AreEqual(3, mesh.FaceCount);
			Assert.AreEqual(new[] { 3, 4, 5 }, mesh.FaceAttrs.Get("region").Ints());
			Assert.IsTrue(mesh.Positions.All(p => Mathf.Abs(p.x) <= 25 && Mathf.Abs(p.z) <= 25));
			var refused = GraphBuilder.New();
			try
			{
				Assert.Throws<System.ArgumentException>(() => ExampleGraphs.BuildingShowcase(refused, new[] { new ExampleGraphs.ShowcasePlot("Wide", null, new Vector2(52, 10)) }));
				Assert.Throws<System.ArgumentException>(() => ExampleGraphs.BuildingShowcase(refused, new[] { plots[0] }, new[] { new ExampleGraphs.ShowcasePlot("Deep", null, new Vector2(10, 40)) }));
			}
			finally { GeometryGraph.Free(refused.Graph); }
		}
	}
}
