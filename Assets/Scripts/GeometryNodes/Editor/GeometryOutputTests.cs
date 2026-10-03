using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// The output's shape: big meshes cut into tiles, copies inside copies kept as copies, levels shared by every level
	/// (All Levels), and buildings given levels
	public partial class GeometryNodesTests
	{
		private static int TriangleCount(IEnumerable<GeometryOutput.MeshPart> parts) => parts.Sum(p => p.Mesh.triangles.Length / 3);

		[Test]
		public void AllLevelsGoesIntoEveryLevelGiven()
		{
			var shared = Run(b => b.Output(b.Node("Mesh/Cylinder").Set("Vertices", 6), "Mesh")).Geometry.Mesh.FaceCount;
			var r = Run(b => b.Output(CubeLevels(b).From(b.Node("Mesh/Cylinder").Set("Vertices", 6), "Mesh", "All Levels")));
			var counts = FacesByLevel(r.Geometry.Mesh);
			Assert.AreEqual(6 + shared, counts[0], "the cube and the shared part near");
			Assert.AreEqual(20 + shared, counts[1], "the ball and the shared part middle");
			Assert.Greater(counts[2], shared, "the cone and the shared part far");
			Assert.AreEqual(0, counts[3]);

			// A level linked to nothing but empty geometry is the shared part alone (a building's bare shell); a level not
			// linked at all still never shows
			var bare = Run(b => b.Output(b.Node("Geometry/Level of Detail")
				.From(b.Node("Mesh/Cube"), "Mesh", "Near")
				.From(b.Node("Mesh/Points").Set("Count", 0), "Points", "Middle")
				.From(b.Node("Mesh/Cylinder").Set("Vertices", 6), "Mesh", "All Levels")
				.Set("Middle Distance", 40f)));
			counts = FacesByLevel(bare.Geometry.Mesh);
			Assert.AreEqual(6 + shared, counts[0]);
			Assert.AreEqual(shared, counts[1], "the shared part alone from 40 m");
			Assert.AreEqual(0, counts[2]);
			Assert.AreEqual(new LodDistances(40, 0, 0), bare.Geometry.LodSets.Values.Single());
		}

		[Test]
		public void ATreeThatOutputsItsWoodKeepsItAtEveryLevel()
		{
			// A stand-in species: a six-sided trunk as Wood, a ball of leaves as Leaves, both as Geometry
			var species = GraphBuilder.New("Oak");
			var b = GraphBuilder.New("Oak levels");
			try
			{
				var trunk = species.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.05f).Set("Depth", 0.4f);
				var leaves = species.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.7f, 0))
					.From(species.Node("Mesh/Ico Sphere").Set("Radius", 0.3f).Set("Subdivisions", 2), "Mesh", "Geometry");
				species.Parameter("Seed", ValueKind.Int, 1);
				species.Graph.AddOutput(LodGraphs.Wood, ValueKind.Geometry);
				species.Graph.AddOutput(LodGraphs.Leaves, ValueKind.Geometry);
				species.Output(species.Node("Geometry/Join Geometry").From(trunk, "Mesh", "Geometry 1").From(leaves, "Geometry", "Geometry 2"))
					.Output(trunk, "Mesh", LodGraphs.Wood).Output(leaves, "Geometry", LodGraphs.Leaves);
				var wood = species.Graph.Evaluate().Outputs[LodGraphs.Wood] as Geometry;
				var woodFaces = wood.Mesh.FaceCount;
				var leafFaces = ((Geometry)species.Graph.Evaluate().Outputs[LodGraphs.Leaves]).Mesh.FaceCount;

				LodGraphs.BuildTreeWithLevels(b, species.Graph);
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var counts = FacesByLevel(r.Geometry.Mesh);
				Assert.AreEqual(woodFaces + leafFaces, counts[0], "the trunk and the leaves near");
				Assert.Greater(counts[1], woodFaces, "the trunk and simplified leaves");
				Assert.Less(counts[1], counts[0]);
				Assert.AreEqual(woodFaces + 20, counts[2], "the trunk and a twenty-faced crown far, no stick of its own");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(species.Graph);
			}
		}

		[Test]
		public void BuildingsGetASimplerShellAndAMassingBlock()
		{
			var report = new System.Text.StringBuilder();
			var tested = 0;
			foreach (var building in new[] { HomesGraphs.Load("Farmhouse"), HomesGraphs.Load("Mid-Rise"), TownGraphs.Load("Shop House") })
			{
				if (building == null) continue;
				var b = GraphBuilder.New(building.name + " levels");
				try
				{
					LodGraphs.BuildBuildingWithLevels(b, building);
					foreach (var input in building.inputs) Assert.IsNotNull(b.Graph.Input(input.name), $"{building.name}: {input.name} passes through");
					foreach (var output in building.outputs) Assert.IsTrue(b.Graph.outputs.Exists(o => o.name == output.name), $"{building.name}: {output.name} passes through");
					var r = b.Graph.Evaluate();
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					var m = r.Geometry.Mesh;
					var triangles = new int[3];
					var low = new[] { float.MaxValue, float.MaxValue, float.MaxValue };
					var levels = m.FaceAttrs.Get(Geometry.LevelAttribute).Ints();
					for (var f = 0; f < m.FaceCount; f++)
					{
						triangles[levels[f]] += Mathf.Max(0, m.FaceSize[f] - 2);
						for (var i = 0; i < m.FaceSize[f]; i++) low[levels[f]] = Mathf.Min(low[levels[f]], m.Positions[m.Corner(f, i)].y);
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

		/// A grid of ground size metres across with a cube villa in its middle (a named object), as a place's surfaces
		private static GraphResult TiledPlace(float size) => Run(b =>
		{
			var ground = b.Node("Mesh/Grid").Set("Size X", size).Set("Size Y", size).Set("Vertices X", 21).Set("Vertices Y", 21);
			var surfaces = b.Node("Geometry/Named Object").Set("Name", "City/Core/Surfaces").From(ground, "Mesh", "Geometry");
			var loose = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, -1, 0)).From(ground, "Mesh", "Geometry");
			var villa = b.Node("Geometry/Named Object").Set("Name", "City/Core/Villa").From(b.Node("Mesh/Cube").Set("Size", new Vector3(10, 6, 10)), "Mesh", "Geometry");
			b.Output(b.Node("Geometry/Join Geometry").From(surfaces, "Geometry", "Geometry 1").From(loose, "Geometry", "Geometry 2").From(villa, "Geometry", "Geometry 3"));
		});

		[Test]
		public void BigMeshesAreCutIntoTilesAndSmallOnesStayWhole()
		{
			var r = TiledPlace(500);
			var o = GeometryOutput.From(r);
			var whole = GeometryOutput.From(r, tileSize: 0);
			Assert.AreEqual(whole.Triangles, o.Triangles, "every triangle kept");
			// 500 m from -250 to 250: tiles -2 to 1 each way
			Assert.AreEqual(16, o.Meshes.Count, "the loose ground in 16 tiles");
			Assert.IsTrue(o.Meshes.All(p => p.Tile != null));
			Assert.AreEqual(TriangleCount(whole.Meshes), TriangleCount(o.Meshes));
			var surfaces = o.Objects.Single(x => x.Name == "City/Core/Surfaces");
			Assert.AreEqual(16, surfaces.Meshes.Select(p => p.Tile).Distinct().Count(), "the place's surfaces in tiles too");
			var villa = o.Objects.Single(x => x.Name == "City/Core/Villa");
			Assert.IsTrue(villa.Meshes.All(p => p.Tile == null), "a building stays whole");
			foreach (var part in o.Meshes)
			{
				var b = part.Mesh.bounds;
				Assert.LessOrEqual(Mathf.Max(b.size.x, b.size.z), GeometryOutput.DefaultTileSize + 25.01f, "a tile and the edge of a face across");
			}

			// Built: "Plain surfaces (tile -2, -2)" loose, "Surfaces (tile 1, 1)" in the place
			var parent = new GameObject("Tiles");
			try
			{
				o.Build(parent.transform, null);
				Assert.IsNotNull(parent.transform.Find("Plain surfaces (tile -2, -2)"));
				var place = parent.transform.Find("City/Core/Surfaces");
				Assert.AreEqual(16, place.childCount);
				Assert.IsNotNull(place.Find("Surfaces (tile 1, 1)")?.GetComponent<MeshFilter>());
				Assert.IsNotNull(parent.transform.Find("City/Core/Villa").GetComponent<MeshFilter>(), "the villa is one object as before");
			}
			finally
			{
				Object.DestroyImmediate(parent);
			}

			// Under one and a half tiles across: whole
			var small = GeometryOutput.From(TiledPlace(150));
			Assert.IsTrue(small.Meshes.All(p => p.Tile == null));
			Assert.AreEqual(1, small.Meshes.Count);
		}

		[Test]
		public void AWidePlacementsInstancedBatchesAreCutByTile()
		{
			var b = GraphBuilder.New("Wide");
			var go = new GameObject("Wide");
			try
			{
				// 480 m from -240 to 240: tiles -2 to 1 each way
				var grid = b.Node("Mesh/Grid").Set("Size X", 480f).Set("Size Y", 480f).Set("Vertices X", 20).Set("Vertices Y", 20);
				var points = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
				b.Output(b.Node("Point/Instance on Points").From(points, "Points", "Points").From(b.Node("Mesh/Cube"), "Mesh", "Instance"), "Instances");
				var r = go.AddComponent<GeometryGraphRenderer>();
				r.graph = b.Graph;
				r.realiseInstances = false;
				r.gpuInstancing = true;
				r.Rebuild();
				Assert.AreEqual(16, r.LiveBatches.Count, "a batch per tile");
				Assert.AreEqual(400, r.LiveBatches.Sum(x => x.matrices.Count));
				Assert.AreEqual(1, r.LiveBatches.Select(x => x.mesh).Distinct().Count(), "one mesh shared");
				foreach (var batch in r.LiveBatches)
				{
					Assert.LessOrEqual(Mathf.Max(batch.bounds.size.x, batch.bounds.size.z), GeometryOutput.DefaultTileSize + 1.01f);
					foreach (var m in batch.matrices) Assert.IsTrue(batch.bounds.Contains(m.GetColumn(3)));
				}

				Assert.IsNotNull(go.transform.Find("GN Wide/Cube (400 copies)")?.GetComponent<InstancedCopies>(), "still one holder for the placement");
			}
			finally
			{
				Object.DestroyImmediate(go);
				GeometryGraph.Free(b.Graph);
			}
		}

		/// count points in a row along x, spacing apart
		private static GraphBuilder.NodeRef Row(GraphBuilder b, int count, float spacing)
		{
			var x = b.Node("Utility/Math").Setting("Operation", "Multiply").From(b.Node("Input/Index"), "Index", "A").Set("B", spacing);
			return b.Node("Geometry/Set Position").From(b.Node("Mesh/Points").Set("Count", count), "Points", "Geometry")
				.From(b.Node("Utility/Combine XYZ").From(x, "Value", "X"), "Vector", "Position");
		}

		[Test]
		public void CopiesInsideCopiesKeepTheirOwnPlacement()
		{
			// A farm: a cube house and two barns (cones, copies), placed three times 40 m apart
			var farm = GraphBuilder.New("Farm");
			var b = GraphBuilder.New("Farmland");
			try
			{
				var barn = farm.Node("Mesh/Set Color").Set("Color", Color.red).From(farm.Node("Mesh/Cone"), "Mesh", "Geometry").Label("Barn");
				var barns = farm.Node("Point/Instance on Points").From(Row(farm, 2, 10), "Geometry", "Points").From(barn, "Geometry", "Instance")
					.Set("Rotation", Vector3.zero);
				var house = farm.Node("Mesh/Set Color").Set("Color", Color.white).From(farm.Node("Mesh/Cube"), "Mesh", "Geometry");
				farm.Output(farm.Node("Geometry/Join Geometry").From(house, "Geometry", "Geometry 1").From(barns, "Instances", "Geometry 2"));

				var farms = b.Node("Point/Instance on Points").From(Row(b, 3, 40), "Geometry", "Points")
					.From(b.Node("Group/Node Group").Set("Graph", farm.Graph).Label("Farm"), "Geometry", "Instance").Set("Rotation", Vector3.zero);
				b.Output(farms, "Instances");
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));

				var o = GeometryOutput.From(r, false);
				var houses = o.Instances.Where(i => i.Placement == "Farm").ToList();
				var barnCopies = o.Instances.Where(i => i.Placement == "Farm/Barn").ToList();
				Assert.AreEqual(3, houses.Count, "three farms");
				Assert.AreEqual(24, houses[0].Mesh.vertexCount, "a farm's mesh is its house alone, the barns not realised into it");
				Assert.AreEqual(6, barnCopies.Count, "two barns a farm, as copies of their own");
				Assert.AreEqual(1, barnCopies.Select(i => i.Mesh).Distinct().Count(), "one barn mesh for all");
				CollectionAssert.AreEquivalent(new[] { 0f, 10f, 40f, 50f, 80f, 90f }, barnCopies.Select(i => i.Transform.m03).ToArray(), "placed by the farm's transform times their own");
				Assert.AreEqual(6, o.PlacementCopies["Farm/Barn"]);

				// Built as objects: the barns under their place, numbered
				var parent = new GameObject("Farmland");
				try
				{
					o.Build(parent.transform, null);
					Assert.IsNotNull(parent.transform.Find("Farm/Barn 6"));
					Assert.IsNotNull(parent.transform.Find("Farm 3"));
				}
				finally
				{
					Object.DestroyImmediate(parent);
				}

				// Realised (the renderer's default), everything is one mesh as before
				var realised = GeometryOutput.From(r);
				Assert.AreEqual(0, realised.Instances.Count);
				Assert.AreEqual(3 * 12 + 6 * (barnCopies[0].Mesh.triangles.Length / 3), realised.Triangles, "the same triangles");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(farm.Graph);
			}
		}

		[Test]
		public void RealisingKeepsTheGraphsOfNamedObjects()
		{
			// A named object beside some copies, realised (the renderer's default): it still knows the graph that made it
			var b = GraphBuilder.New("Source");
			try
			{
				var named = b.Node("Geometry/Named Object").Set("Name", "Hall").From(b.Node("Mesh/Cube"), "Mesh", "Geometry");
				var copies = b.Node("Point/Instance on Points").From(Row(b, 2, 5), "Geometry", "Points").From(b.Node("Mesh/Cone"), "Mesh", "Instance");
				b.Output(b.Node("Geometry/Join Geometry").From(named, "Geometry", "Geometry 1").From(copies, "Instances", "Geometry 2"));
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreSame(b.Graph, RealizeInstancesNode.Realize(r.Geometry, 0).ObjectSources?.Values.Single(), "the source survives Realize");
				Assert.AreSame(b.Graph, GeometryOutput.From(r).Objects.Single().Source, "and the output's object has it");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void CopiesAnInstanceColourWouldPaintAreStillRealisedIntoTheirShape()
		{
			// A shape holding two copies of a colourless triangle, the copies coloured: they stay part of the shape
			var tri = new MeshData();
			tri.AddPoint(Vector3.zero);
			tri.AddPoint(Vector3.forward);
			tri.AddPoint(Vector3.right);
			tri.AddFace(0, 1, 2);
			var inner = new InstanceData();
			var k = inner.AddRef(new InstanceRef { Geometry = new Geometry { Mesh = tri }, Name = "Leaf" });
			inner.Add(k, Matrix4x4.identity);
			inner.Add(k, Matrix4x4.Translate(Vector3.up));
			inner.Attrs.Set("color", new[] { Color.green, Color.yellow });
			var shape = new Geometry { Instances = inner };
			var own = GeometryOutput.WithoutNested(shape, out var nested);
			Assert.IsNull(nested, "nothing kept as copies");
			Assert.AreSame(shape, own);

			// Without colours, they're kept as copies
			var plain = new InstanceData();
			plain.Add(plain.AddRef(new InstanceRef { Geometry = new Geometry { Mesh = tri }, Name = "Leaf" }), Matrix4x4.identity);
			GeometryOutput.WithoutNested(new Geometry { Instances = plain }, out nested);
			Assert.AreEqual(1, nested.Count);
		}
	}
}
