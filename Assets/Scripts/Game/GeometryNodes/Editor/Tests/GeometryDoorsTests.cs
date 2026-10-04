using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		private static GraphResult DoorsOn(string shape, float width, float depth, System.Action<GraphBuilder.NodeRef> set)
		{
			return Run(b =>
			{
				var fp = b.Node("Building/Footprint").Setting("Shape", shape).Set("Width", width).Set("Depth", depth).Set("Corner Radius", 0f);
				var doors = b.Node("Building/Doors").From(fp, "Curve", "Footprint");
				set(doors);
				b.Output(doors, "Mesh");
				b.Graph.AddOutput("Doors", ValueKind.Geometry);
				b.Link(doors, "Doors", b.OutputNode, "Doors");
			});
		}

		[Test]
		public void FrontDoorStandsOutFromTheFrontUnderItsCanopy()
		{
			var r = DoorsOn("Rounded Rect", 20, 14, d => d.Set("Base Height", 2f));
			var doors = ((Geometry)r.Outputs["Doors"]).Points;
			Assert.AreEqual(1, doors.Count);
			// On the front (+z) 0.4 m out from the 14 m deep footprint, facing out
			Assert.AreEqual(7.4f, doors.Positions[0].z, 1e-3f);
			Assert.AreEqual(2f, doors.Positions[0].y, 1e-4f);
			var forward = Quaternion.Euler(doors.Attrs.Get("rotation").Vectors()[0]) * Vector3.forward;
			Assert.AreEqual(1f, forward.z, 1e-4f);
			var bounds = r.Geometry.Bounds();
			// A 1.8 x 2.8 m door; the canopy 2.8 m wide on top, reaching 1.25 m out from the leaf
			Assert.AreEqual(2.8f, bounds.size.x, 1e-3f);
			Assert.AreEqual(2f + 2.8f + 0.43f, bounds.max.y, 1e-3f);
			Assert.AreEqual(2f, bounds.min.y, 1e-4f);
			Assert.AreEqual(7.4f + 0.12f + 0.6f + 0.65f, bounds.max.z, 1e-3f);
			var glass = 0;
			foreach (var c in r.Geometry.Mesh.FaceAttrs.Get("color").Colors()) if (c == DoorsNode.DarkGlass) glass++;
			Assert.AreEqual(6, glass, "the leaf is a thin closed box");

			// Front can point anywhere: towards -x the door is on the 20 m side's face
			var side = DoorsOn("Rounded Rect", 20, 14, d => d.Set("Front", new Vector3(-1, 0, 0)));
			Assert.AreEqual(-10.4f, ((Geometry)side.Outputs["Doors"]).Points.Positions[0].x, 1e-3f);
		}

		[Test]
		public void DoorsAlongTheFrontEverySpacing()
		{
			// A 40 m front (40.8 m once 0.4 m out), walked from its right-hand end: doors at 6, 18 and 30 m along it,
			// none on the other sides
			var r = DoorsOn("Rounded Rect", 40, 10, d => d.Setting("Mode", "Along Front").Set("Spacing", 12f));
			var doors = ((Geometry)r.Outputs["Doors"]).Points;
			Assert.AreEqual(3, doors.Count);
			var xs = new System.Collections.Generic.List<float>();
			foreach (var p in doors.Positions)
			{
				Assert.AreEqual(5.4f, p.z, 1e-3f);
				xs.Add(Mathf.Round(p.x * 10) / 10);
			}

			xs.Sort();
			CollectionAssert.AreEqual(new[] { -9.6f, 2.4f, 14.4f }, xs);

			// A crescent's bowed front is many short edges: still one door every 12 m along it
			var band = DoorsOn("Band", 40, 9, d => d.Setting("Mode", "Along Front").Set("Spacing", 12f));
			var count = ((Geometry)band.Outputs["Doors"]).Points.Count;
			Assert.GreaterOrEqual(count, 3);
			Assert.LessOrEqual(count, 4);
		}

		[Test]
		public void DoorsExampleBuilds()
		{
			var r = Run(HeliopauseExampleGraphs.Doors);
			Assert.Greater(r.Geometry.Count(Domain.Face), 500);
		}
	}
}
