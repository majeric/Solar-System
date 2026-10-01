using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// An 80 m ground grid tilted about z (Ground for the way tests, so no scene collider counts)
		private static GraphBuilder.NodeRef TownSlope(GraphBuilder b, float degrees)
		{
			var grid = b.Node("Mesh/Grid").Set("Size X", 80f).Set("Size Y", 80f).Set("Vertices X", 41).Set("Vertices Y", 41);
			return b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, degrees)).From(grid, "Mesh", "Geometry");
		}

		private static GraphBuilder.NodeRef TownCurves(GraphBuilder b, params string[] splines)
		{
			var join = b.Node("Geometry/Join Geometry");
			for (var i = 0; i < splines.Length; i++) join.From(b.Node("Curve/Curve From Points").Set("Points", splines[i]), "Curve", "Geometry " + (i + 1));
			return join;
		}

		private static bool TownRay(MeshData m, Vector3 origin, Vector3 direction, out ProximityHit hit, float distance = 60)
		{
			var prims = new ProximityPrimitives();
			prims.AddFaces(m);
			return new ProximityTree(prims).Raycast(origin, direction.normalized, distance, out hit);
		}

		private static int TownOpenEdges(MeshData m)
		{
			var open = 0;
			foreach (var kv in m.Edges()) if (kv.Value.Count != 2) open++;
			return open;
		}

		[Test]
		public void GroundWayIsAClosedDeckFollowingTheGround()
		{
			var tilt = Mathf.Atan(0.1f) * Mathf.Rad2Deg;
			var r = Run(b =>
			{
				var way = b.Node("Town/Way").Set("Width", 2.5f).From(TownCurves(b, "-10,0,0; 10,0,0"), "Geometry", "Curve").From(TownSlope(b, tilt), "Geometry", "Ground");
				b.Output(way, "Mesh");
			});
			var m = r.Geometry.Mesh.Clone();
			MeshOps.MergeByDistance(m, 1e-4f, null);
			Assert.AreEqual(0, TownOpenEdges(m), "one closed solid, round ends included");
			// A trapezoid 2.5 m on top, 3 m at the bottom and 0.35 m deep along 20 m, plus two half-round ends
			Assert.Greater(ModellingVolume(m), 2.75 * 0.35 * 20);
			Assert.Less(ModellingVolume(m), 2.75 * 0.35 * 20 + 2.5);
			Assert.AreEqual(10 + 1.25f + 0.25f, r.Geometry.Bounds().extents.x, 0.05f, "round ends and the bevel reach past the curve's ends");
			// Every top point stands 0.1 m above the sloping ground
			var tops = 0;
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (m.FaceNormal(f).y < 0.99f) continue;
				tops++;
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var p = m.Positions[m.Corner(f, i)];
					Assert.AreEqual(p.x * 0.1f + 0.1f, p.y, 0.01f);
				}
			}

			Assert.Greater(tops, 10);
		}

		[Test]
		public void CrossingGroundWaysUnionIntoOneSolid()
		{
			double Volume(bool union)
			{
				var r = Run(b =>
				{
					var way = b.Node("Town/Way").Setting("Union", union).Set("Width", 2.5f).From(TownCurves(b, "-10,0,0; 10,0,0", "0,0,-10; 0,0,10"), "Geometry", "Curve")
						.From(TownSlope(b, 0), "Geometry", "Ground");
					b.Output(way, "Mesh");
				});
				var m = r.Geometry.Mesh.Clone();
				MeshOps.MergeByDistance(m, 1e-4f, null);
				if (union) Assert.AreEqual(0, TownOpenEdges(m), "the union is one closed solid");
				return ModellingVolume(m);
			}

			// The crossing's overlap, about 2.75 m square and 0.35 m deep, is counted once
			Assert.AreEqual(2.75 * 2.75 * 0.35, Volume(false) - Volume(true), 0.3);
		}

		[Test]
		public void RaisedWaysOpenTheirRailingsAtJoinsAndStandOnPiers()
		{
			GraphResult Tee(bool union, string keepClear = null) => Run(b =>
			{
				var way = b.Node("Town/Way").Setting("Mode", "Raised").Setting("Union", union).Set("Width", 4f).Set("Height", 8f)
					.From(TownCurves(b, "-15,0,0; 15,0,0; 15,0,20", "0,0,15; 0,0,0"), "Geometry", "Curve").From(TownSlope(b, 0), "Geometry", "Ground");
				if (keepClear != null) way.From(TownCurves(b, keepClear), "Geometry", "Keep Clear");
				b.Output(way, "Mesh");
			});

			var watch = System.Diagnostics.Stopwatch.StartNew();
			var joined = Tee(true).Geometry.Mesh;
			Assert.Less(watch.Elapsed.TotalMilliseconds, 300, "quick enough to change live");
			// Walking down the branch onto the main way, waist high: through the opening to the far railing's glass
			Assert.IsTrue(TownRay(joined, new Vector3(0, 8.5f, 10), Vector3.back, out var hit));
			Assert.AreEqual(-2f + 0.08f, hit.Point.z, 0.01f);
			// Walking along the main way past the join: the branch's railings no longer cross it
			Assert.IsFalse(TownRay(joined, new Vector3(-10, 8.5f, 0), Vector3.right, out _, 22), "nothing across the main way (short of its corner)");
			// Without the union the branch meets a wall of glass
			Assert.IsTrue(TownRay(Tee(false).Geometry.Mesh, new Vector3(0, 8.5f, 10), Vector3.back, out var glass));
			Assert.AreEqual(2f, glass.Point.z, 0.01f);
			// A round landing at the 90 degree corner reaches past the mitred deck's corner, level with the deck
			Assert.IsTrue(TownRay(joined, new Vector3(17.3f, 20, -2.3f), Vector3.down, out var landing));
			Assert.AreEqual(8f, landing.Point.y, 1e-3f);

			// Piers every 15 m from 7.5 m in: three along the 50 m main way, one on the 15 m branch; their tops just
			// inside the deck's 0.5 m underside
			List<float> PierXs(MeshData m)
			{
				var xs = new List<float>();
				for (var f = 0; f < m.FaceCount; f++)
				{
					if (m.FaceNormal(f).y > 0.99f && Mathf.Abs(m.FaceCentre(f).y - 7.55f) < 1e-3f) xs.Add(Mathf.Round(m.FaceCentre(f).x * 10) / 10);
				}

				return xs;
			}

			Assert.AreEqual(4, PierXs(joined).Count);
			Assert.Contains(-7.5f, PierXs(joined));
			// A ground way under the first pier: it slides 2 m along to keep 2 m clear
			var slid = PierXs(Tee(true, "-7.5,0,-10; -7.5,0,10").Geometry.Mesh);
			Assert.AreEqual(4, slid.Count);
			Assert.Contains(-5.5f, slid);
			Assert.IsFalse(slid.Contains(-7.5f));
		}

		[Test]
		public void WaysExampleBuilds()
		{
			var r = Run(ExampleGraphs.Ways);
			Assert.Greater(r.Geometry.Count(Domain.Face), 500);
			Assert.Greater(r.Geometry.Bounds().max.y, 9f, "the skywalk's railings stand over 8 m up");
		}
	}
}
