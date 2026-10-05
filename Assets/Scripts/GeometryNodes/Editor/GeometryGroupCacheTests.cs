using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void GeometryRoundTripsThroughTheSerializer()
		{
			var g = new Geometry { Mesh = new MeshData(), Curves = new CurveData(), Points = new PointCloud(), Instances = new InstanceData() };
			var a = g.Mesh.AddPoint(new Vector3(0, 0, 0));
			var b = g.Mesh.AddPoint(new Vector3(1, 0, 0));
			var c = g.Mesh.AddPoint(new Vector3(0, 0, 1));
			g.Mesh.AddFace(a, b, c);
			g.Mesh.FaceAttrs.Set("material", new[] { 2 });
			g.Mesh.PointAttrs.Set("color", new[] { Color.red, Color.green, Color.blue });
			g.Curves.AddSpline(new[] { Vector3.zero, Vector3.forward * 5 }, false);
			g.Curves.SplineAttrs.Set("way width", new[] { 6f });
			g.Points.Add(new Vector3(2, 3, 4));
			// One shape behind two references: it must come back as one shape (one GPU batch)
			var shape = new Geometry { Mesh = g.Mesh.Clone() };
			g.Instances.Add(g.Instances.AddRef(new InstanceRef { Geometry = shape, Name = "A" }), Matrix4x4.Translate(Vector3.right));
			g.Instances.Add(g.Instances.AddRef(new InstanceRef { Geometry = shape, Name = "B" }), Matrix4x4.Translate(Vector3.left));
			g.Colliders.Add(new BoxColliderData { Centre = Vector3.up, Size = Vector3.one * 2, Name = "Box" });
			g.Lights.Add(new PointLightData(Vector3.up, Color.yellow, 8, 2, false, "City/Lamp"));
			g.Anchors.Add(new AnchorData("Seat", Matrix4x4.Translate(Vector3.forward)));
			g.ObjectNames = new Dictionary<int, string> { [7] = "City/Villa 1" };
			g.LodSets = new Dictionary<int, LodDistances> { [3] = new LodDistances(80, 220, 900) };

			using var stream = new MemoryStream();
			using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
			{
				GeometrySerializer.Write(w, g, _ => null);
			}

			stream.Position = 0;
			Geometry back;
			using (var r = new BinaryReader(stream))
			{
				back = GeometrySerializer.Read(r, _ => null);
			}

			Assert.AreEqual(3, back.Mesh.PointCount);
			Assert.AreEqual(1, back.Mesh.FaceCount);
			Assert.AreEqual(2, back.Mesh.FaceAttrs.Get("material").Ints()[0]);
			Assert.AreEqual(Color.blue, back.Mesh.PointAttrs.Get("color").Colors()[2]);
			Assert.AreEqual(6f, back.Curves.SplineAttrs.Get("way width").Floats()[0]);
			Assert.AreEqual(new Vector3(2, 3, 4), back.Points.Positions[0]);
			Assert.AreEqual(2, back.Instances.Count);
			Assert.AreSame(back.Instances.Refs[0].Geometry, back.Instances.Refs[1].Geometry, "a shared shape stays shared");
			Assert.AreEqual("B", back.Instances.Refs[1].Name);
			Assert.AreEqual(Vector3.left, (Vector3)back.Instances.Transforms[1].GetColumn(3));
			Assert.AreEqual(Vector3.one * 2, ((BoxColliderData)back.Colliders[0]).Size);
			Assert.AreEqual("City/Lamp", back.Lights[0].Group);
			Assert.AreEqual("Seat", back.Anchors[0].Name);
			Assert.AreEqual("City/Villa 1", back.ObjectNames[7]);
			Assert.AreEqual(220, back.LodSets[3].far);
		}

		/// Runs build's graph twice with the group cache on (in a scratch folder), between the runs changing what
		/// change does; how many of the second run's groups were read back
		private static int KeptOnSecondRun(System.Action<GraphBuilder, int> build)
		{
			var folder = GroupResultCache.Folder;
			var world = GroupResultCache.WorldKey;
			GroupResultCache.Folder = Path.GetFullPath("Temp/GroupCacheTest");
			GroupResultCache.WorldKey = "test";
			if (Directory.Exists(GroupResultCache.Folder))
			{
				Directory.Delete(GroupResultCache.Folder, true);
			}

			try
			{
				for (var run = 0; ; run++)
				{
					GroupResultCache.ResetCounts();
					var r = Run(b => build(b, run));
					Assert.Greater(r.Geometry.Mesh?.FaceCount ?? 0, 0, "the group built something");
					if (run == 1)
					{
						return GroupResultCache.Hits;
					}

					Assert.AreEqual(1, GroupResultCache.Stores, "the first run keeps the group");
				}
			}
			finally
			{
				GroupResultCache.Folder = folder;
				GroupResultCache.WorldKey = world;
			}
		}

		/// A body graph: a cube Size big, joined to the "Zone" context's geometry when it reads it
		private static GeometryGraph CubeBody(bool readsZone)
		{
			// Not DontSave: the runs' graphs are freed after each run, with the DontSave groups inside them
			var b = GraphBuilder.New("Cube Body");
			b.Parameter("Size", ValueKind.Vector, Vector3.one * 2);
			var cube = b.Node("Mesh/Cube").FromInput("Size", "Size");
			if (!readsZone)
			{
				b.Output(cube, "Mesh");
				return b.Graph;
			}

			var zone = b.Node("Group/Get Context").Set("Name", "Zone").Setting("Type", "Geometry");
			b.Output(b.Node("Geometry/Join Geometry").From(cube, "Mesh", "Geometry 1").From(zone, "Value", "Geometry 2"));
			return b.Graph;
		}

		[Test]
		public void AnOwnObjectGroupIsReadBackWhenNothingItDependsOnChanged()
		{
			var body = CubeBody(false);
			Assert.AreEqual(1, KeptOnSecondRun((b, _) => b.Output(b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", body).Set("Size", Vector3.one * 2).Label("Place"))),
				"the same group, the same input: read back");
			Assert.AreEqual(0, KeptOnSecondRun((b, run) => b.Output(b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", body).Set("Size", Vector3.one * (2 + run)).Label("Place"))),
				"a changed input: evaluated again");
			GeometryGraph.Free(body);
		}

		[Test]
		public void AContextFootprintOnlyCountsItsShapeInPlan()
		{
			var body = CubeBody(true);
			// The zone: a 10 m square, raised (a height change) or moved (a footprint change) on the second run
			System.Action<GraphBuilder, int> Zone(Vector3 second) => (b, run) =>
			{
				var square = b.Node("Geometry/Transform").Set("Translation", run == 1 ? second : Vector3.zero)
					.From(b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f), "Mesh", "Geometry");
				var group = b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", body).Label("Place");
				b.Output(b.Node("Group/Set Context").Set("Name", "Zone").Setting("Type", "Geometry").Setting("Dependency", GroupResultCache.Footprint)
					.From(square, "Geometry", "Value").From(group, "Geometry", "Geometry"));
			};

			Assert.AreEqual(1, KeptOnSecondRun(Zone(new Vector3(0, 5, 0))), "raised, the same footprint: read back");
			Assert.AreEqual(0, KeptOnSecondRun(Zone(new Vector3(3, 0, 0))), "moved in plan: evaluated again");
			GeometryGraph.Free(body);
		}

		[Test]
		public void AGroupThatSetsItsOwnContextIsStillReadBack()
		{
			// As the city sets its own keep-clear for its parks: what it reads of its own setting isn't a dependency
			var b0 = GraphBuilder.New("Sets Its Own");
			var inner = CubeBody(true);
			var zone = b0.Node("Mesh/Grid").Set("Size X", 4f).Set("Size Y", 4f);
			b0.Output(b0.Node("Group/Set Context").Set("Name", "Zone").Setting("Type", "Geometry").From(zone, "Mesh", "Value")
				.From(b0.Node("Group/Node Group").Set("Graph", inner), "Geometry", "Geometry"));
			var body = b0.Graph;
			Assert.AreEqual(1, KeptOnSecondRun((b, _) => b.Output(b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", body).Label("Place"))));
			GeometryGraph.Free(body);
			GeometryGraph.Free(inner);
		}

		[Test]
		public void AGraphsContentPrintIgnoresLayoutButNotSettings()
		{
			GeometryGraph Make(float size, Vector2 at)
			{
				var b = GraphBuilder.New("Print");
				b.Output(b.Node("Mesh/Cube").Set("Size", Vector3.one * size), "Mesh");
				foreach (var n in b.Graph.nodes)
				{
					n.position = at;
				}

				return b.Graph;
			}

			var a = Make(2, Vector2.zero);
			var moved = Make(2, new Vector2(300, 40));
			var bigger = Make(3, Vector2.zero);
			Assert.AreEqual(GraphContentPrint.Of(a, null), GraphContentPrint.Of(moved, null), "only laid out differently: the same");
			Assert.AreNotEqual(GraphContentPrint.Of(a, null), GraphContentPrint.Of(bigger, null), "a changed value: different");
			foreach (var g in new[] { a, moved, bigger })
			{
				GeometryGraph.Free(g);
			}
		}
	}
}
