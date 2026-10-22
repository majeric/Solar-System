using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	/// The two nodes the envelopes needed that the Building family did not have: the ground floor the street sees, and
	/// a pitched roof for the buildings that are not flat-topped
	public partial class HeliopauseNodesTests
	{
		private static GraphResult Frontage(int kind, System.Action<GraphBuilder.NodeRef> set = null, float width = 12, float depth = 10)
		{
			return Run(b =>
			{
				GraphBuilder.NodeRef foot = b.Node("Building/Footprint").Set("Width", width).Set("Depth", depth).Set("Corner Radius", 0f);
				GraphBuilder.NodeRef gf = b.Node("Building/Ground Floor").From(foot, "Curve", "Footprint").Set("Kind", kind);
				set?.Invoke(gf);
				b.Output(gf, "Mesh");
			});
		}

		[Test]
		public void AShopFrontFillsItsFrontageInBays()
		{
			// Everything it builds stands in front of the wall line (+z), between the ground and the storey's head
			GraphResult shop = Frontage(GroundFloorNode.ShopFront);
			Bounds box = shop.Geometry.Bounds();
			Assert.Greater(box.max.z, 5f, "the shop-front is on the front wall");
			Assert.Less(box.max.z, 5f + 1.2f, "and stands only a little proud of it, bar the awning");
			Assert.GreaterOrEqual(box.min.y, -0.01f, "nothing hangs below the ground");
			Assert.LessOrEqual(box.max.y, 3.5f, "nothing climbs past the first storey");
			Assert.Greater(box.size.x, 10f, "it runs the frontage");

			// More frontage, more bays, so a wide shop is not a stretched narrow one
			int narrow = Faces(Frontage(GroundFloorNode.ShopFront, null, 8).Geometry);
			int wide = Faces(Frontage(GroundFloorNode.ShopFront, null, 20).Geometry);
			Assert.Greater(wide, narrow, "twenty metres of frontage holds more bays than eight");

			// A bay width the brief chose is honoured: narrower bays, more of them
			int tight = Faces(Frontage(GroundFloorNode.ShopFront, n => n.Set("Bay Width", 1.6f)).Geometry);
			int loose = Faces(Frontage(GroundFloorNode.ShopFront, n => n.Set("Bay Width", 4f)).Geometry);
			Assert.Greater(tight, loose, "narrow bays mean more of them");
		}

		/// The people left: a shut shop is shuttered, not broken, so the glass is covered rather than missing
		[Test]
		public void ShutteringCoversTheGlassInsteadOfBreakingIt()
		{
			int open = Faces(Frontage(GroundFloorNode.ShopFront, n => n.Set("Shuttered", 0f)).Geometry);
			int shut = Faces(Frontage(GroundFloorNode.ShopFront, n => n.Set("Shuttered", 1f)).Geometry);
			Assert.AreEqual(open, shut, "a shuttered bay is a panel where the glass was, not a hole");
			Color glass = new Color(0.1f, 0.3f, 0.6f);
			Color panel = new Color(0.93f, 0.93f, 0.91f);
			int glassy = Painted(Frontage(GroundFloorNode.ShopFront, n => n.Set("Shuttered", 0f).Set("Glass Color", glass).Set("Shutter Color", panel)).Geometry, glass);
			int closed = Painted(Frontage(GroundFloorNode.ShopFront, n => n.Set("Shuttered", 1f).Set("Glass Color", glass).Set("Shutter Color", panel)).Geometry, glass);
			Assert.Greater(glassy, 0, "an open shop shows glass");
			Assert.AreEqual(0, closed, "a shut one shows none");
		}

		[Test]
		public void TheOtherGroundFloorsAreADoorwayABlankWallAndAYardGate()
		{
			Assert.Greater(Faces(Frontage(GroundFloorNode.Doorway).Geometry), 0, "a doorway has a reveal and a lintel");
			Assert.AreEqual(0, Faces(Frontage(GroundFloorNode.Blank).Geometry), "a blank wall builds nothing");
			GraphResult gate = Frontage(GroundFloorNode.YardGate);
			Assert.Greater(Faces(gate.Geometry), Faces(Frontage(GroundFloorNode.Doorway).Geometry), "a yard gate is piers and slats");
			Assert.Less(gate.Geometry.Bounds().size.x, 5.2f, "the gate is an opening in the frontage, not the whole of it");
			// Every kind leaves a point for a path to run to, bar the blank wall
			foreach (int kind in new[] { GroundFloorNode.ShopFront, GroundFloorNode.Doorway, GroundFloorNode.YardGate })
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef foot = b.Node("Building/Footprint").Set("Width", 12f).Set("Depth", 10f).Set("Corner Radius", 0f);
					b.Output(b.Node("Building/Ground Floor").From(foot, "Curve", "Footprint").Set("Kind", kind), "Doors");
				});
				Assert.AreEqual(1, r.Geometry.Points?.Count ?? 0, "kind " + kind + " leaves one way in");
			}
		}

		/// Eight triangles and no more, and the ridge where the pitch puts it
		[Test]
		public void APitchedRoofIsEightTrianglesAtThePitchAsked()
		{
			GraphResult Roof(float pitch, float hip) => Run(b =>
			{
				GraphBuilder.NodeRef foot = b.Node("Building/Footprint").Set("Width", 12f).Set("Depth", 8f).Set("Corner Radius", 0f);
				b.Output(b.Node("Building/Pitched Roof").From(foot, "Curve", "Outline").Set("Pitch", pitch).Set("Hip", hip).Set("Overhang", 0.4f), "Mesh");
			});
			GraphResult gable = Roof(0.5f, 0);
			Assert.AreEqual(5, Faces(gable.Geometry), "two slopes, two ends and a soffit");
			Assert.AreEqual(8, EnvelopeTriangles(gable.Geometry), "eight triangles");
			// A 8 m deep roof with 0.4 m eaves: the half-span is 4.4, so a 0.5 pitch rises 2.2
			Assert.AreEqual(2.2f, gable.Geometry.Bounds().max.y, 0.01f, "the ridge is the pitch by the half-span");
			Assert.AreEqual(12.8f, gable.Geometry.Bounds().size.x, 0.01f, "the eaves overhang both ends");
			// A hip's ridge is short, so its ends lean in rather than standing as gables
			GraphResult hipped = Roof(0.5f, 1);
			Assert.AreEqual(2.2f, hipped.Geometry.Bounds().max.y, 0.01f, "the same ridge height");
			// A full hip brings the ridge to a point, so each slope is a triangle rather than a quad: six
			Assert.AreEqual(6, EnvelopeTriangles(hipped.Geometry), "six triangles once the ridge is a point");
			// No pitch, no roof: the flat-roofed town does not pay for one
			Assert.AreEqual(0, Faces(Roof(0, 0).Geometry), "a flat roof builds nothing");
		}

		private static int Faces(Geometry g) => g?.Mesh?.FaceCount ?? 0;

		private static int EnvelopeTriangles(Geometry g)
		{
			MeshData m = g?.Mesh;
			if (m == null)
			{
				return 0;
			}
			int n = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				n += Mathf.Max(0, m.FaceSize[f] - 2);
			}
			return n;
		}

		/// How many faces are painted about this colour
		private static int Painted(Geometry g, Color want)
		{
			MeshData m = g?.Mesh;
			Color[] colours = m?.FaceAttrs.Get("color")?.Colors();
			if (colours == null)
			{
				return 0;
			}
			int n = 0;
			foreach (Color c in colours)
			{
				if (Mathf.Abs(c.r - want.r) + Mathf.Abs(c.g - want.g) + Mathf.Abs(c.b - want.b) < 0.05f)
				{
					n++;
				}
			}
			return n;
		}
	}
}
