using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// An 80 m ground grid tilted about z (Ground for the way tests, so no scene collider counts)
		private static GraphBuilder.NodeRef TownSlope(GraphBuilder b, float degrees)
		{
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 80f).Set("Size Y", 80f).Set("Vertices X", 41).Set("Vertices Y", 41);
			return b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, degrees)).From(grid, "Mesh", "Geometry");
		}

		private static GraphBuilder.NodeRef TownCurves(GraphBuilder b, params string[] splines)
		{
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < splines.Length; i++)
			{
				join.From(b.Node("Curve/Curve From Points").Set("Points", splines[i]), "Curve", "Geometry " + (i + 1));
			}
			return join;
		}

		private static bool TownRay(MeshData m, Vector3 origin, Vector3 direction, out ProximityHit hit, float distance = 60)
		{
			ProximityPrimitives prims = new ProximityPrimitives();
			prims.AddFaces(m);
			return new ProximityTree(prims).Raycast(origin, direction.normalized, distance, out hit);
		}

		private static int TownOpenEdges(MeshData m)
		{
			int open = 0;
			foreach (KeyValuePair<(int, int), List<int>> kv in m.Edges())
			{
				if (kv.Value.Count != 2)
				{
					open++;
				}
			}
			return open;
		}

		[Test]
		public void GroundWayIsAClosedDeckFollowingTheGround()
		{
			float tilt = Mathf.Atan(0.1f) * Mathf.Rad2Deg;
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef way = b.Node("Town/Way").Set("Width", 2.5f).From(TownCurves(b, "-10,0,0; 10,0,0"), "Geometry", "Curve").From(TownSlope(b, tilt), "Geometry", "Ground");
				b.Output(way, "Mesh");
			});
			MeshData m = r.Geometry.Mesh.Clone();
			MeshOps.MergeByDistance(m, 1e-4f, null);
			Assert.AreEqual(0, TownOpenEdges(m), "one closed solid, round ends included");
			// A trapezoid 2.5 m on top, 3 m at the bottom and 0.35 m deep along 20 m, plus two half-round ends
			Assert.Greater(ModellingVolume(m), 2.75 * 0.35 * 20);
			Assert.Less(ModellingVolume(m), 2.75 * 0.35 * 20 + 2.5);
			Assert.AreEqual(10 + 1.25f + 0.25f, r.Geometry.Bounds().extents.x, 0.05f, "round ends and the bevel reach past the curve's ends");
			// Every top point stands 0.1 m above the sloping ground
			int tops = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (m.FaceNormal(f).y < 0.99f)
				{
					continue;
				}
				tops++;
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					Vector3 p = m.Positions[m.Corner(f, i)];
					Assert.AreEqual(p.x * 0.1f + 0.1f, p.y, 0.01f);
				}
			}

			Assert.Greater(tops, 10);
		}

		[Test]
		public void GroundWayKeepsToItsLayerMasksGround()
		{
			// The scene's ground, on the Default layer, and a 5 m "tree" on layer 30 standing in the way's middle
			GameObject ground = new GameObject("Way ground", typeof(BoxCollider));
			ground.transform.position = new Vector3(7000, 6999.5f, 7000);
			ground.GetComponent<BoxCollider>().size = new Vector3(100, 1, 100);
			GameObject tree = new GameObject("Way tree", typeof(BoxCollider)) { layer = 30 };
			tree.transform.position = new Vector3(7000, 7002.5f, 7000);
			tree.GetComponent<BoxCollider>().size = new Vector3(2, 5, 2);
			List<GeometryGraph> graphs = new List<GeometryGraph>();
			try
			{
				Physics.SyncTransforms();
				float Top(int mask)
				{
					GraphBuilder b = GraphBuilder.New();
					graphs.Add(b.Graph);
					GraphBuilder.NodeRef way = b.Node("Town/Way").Set("Width", 2.5f).Set("Layer Mask", mask).From(TownCurves(b, "-10,0,0; 10,0,0"), "Geometry", "Curve");
					b.Output(way, "Mesh");
					GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(new Vector3(7000, 7000, 7000)));
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					return r.Geometry.Bounds().max.y;
				}

				Assert.AreEqual(0.1f, Top(1), 0.02f, "on the Default layer's ground only, the deck runs flat past the tree");
				Assert.AreEqual(5.1f, Top(-1), 0.02f, "with every layer it climbs over the tree");
			}
			finally
			{
				foreach (GeometryGraph g in graphs)
				{
					Object.DestroyImmediate(g);
				}
				Object.DestroyImmediate(ground);
				Object.DestroyImmediate(tree);
			}
		}

		/// The top of a town node's output over the scene's ground (Default layer) under a 5 m slab on layer 30 (trees,
		/// buildings), cast on the given Layer Mask
		private static float TownTopOverLayers(int mask, string type, string output, string curve)
		{
			GameObject ground = new GameObject("Mask ground", typeof(BoxCollider));
			ground.transform.position = new Vector3(7200, 7199.5f, 7200);
			ground.GetComponent<BoxCollider>().size = new Vector3(100, 1, 100);
			GameObject slab = new GameObject("Mask slab", typeof(BoxCollider)) { layer = 30 };
			slab.transform.position = new Vector3(7200, 7202.5f, 7200);
			slab.GetComponent<BoxCollider>().size = new Vector3(100, 5, 100);
			GraphBuilder b = GraphBuilder.New();
			try
			{
				Physics.SyncTransforms();
				GraphBuilder.NodeRef node = b.Node(type).Set("Layer Mask", mask).From(TownCurves(b, curve), "Geometry", "Curve");
				b.Output(node, output);
				GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(new Vector3(7200, 7200, 7200)));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.Greater(r.Geometry.Count(output == "Mesh" ? Domain.Face : Domain.Point), 0, type + " made something");
				return r.Geometry.Bounds().max.y;
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(ground);
				Object.DestroyImmediate(slab);
			}
		}

		[Test]
		public void AlongWayKeepsToItsLayerMasksGround()
		{
			Assert.AreEqual(0f, TownTopOverLayers(1, "Town/Along Way", "Points", "-10,0,0; 10,0,0"), 0.02f, "on the Default layer's ground");
			Assert.AreEqual(5f, TownTopOverLayers(-1, "Town/Along Way", "Points", "-10,0,0; 10,0,0"), 0.02f, "with every layer, on the slab");
		}

		[Test]
		public void PlotsAlongWayKeepToTheirLayerMasksGround()
		{
			Assert.AreEqual(0f, TownTopOverLayers(1, "Town/Plots Along Way", "Centres", "-30,0,0; 30,0,0"), 0.02f, "on the Default layer's ground");
			Assert.AreEqual(5f, TownTopOverLayers(-1, "Town/Plots Along Way", "Centres", "-30,0,0; 30,0,0"), 0.02f, "with every layer, on the slab");
		}

		[Test]
		public void WornPavingKeepsToItsLayerMasksGround()
		{
			Assert.AreEqual(0.08f, TownTopOverLayers(1, "Town/Worn Paving", "Mesh", "-10,0,0; 10,0,0"), 0.02f, "slabs 8 cm over the Default layer's ground");
			Assert.AreEqual(5.08f, TownTopOverLayers(-1, "Town/Worn Paving", "Mesh", "-10,0,0; 10,0,0"), 0.02f, "with every layer, on the slab");
		}

		[Test]
		public void ALongRaisedWayOpensForItsStairsQuickly()
		{
			// A 141 m skywalk laid on rolling ground every 3 m (48 points, as the landscape's were), stairs arriving at
			// both ends: cut out of the whole railing they took 50 s and made 224k vertices (3.4 s outside Unity)
			static float Y(int i) => 2 * Mathf.Sin(i * 0.45f) + 0.6f * Mathf.Sin(i * 1.7f);
			static string P(float x, float y, float z) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", x, y, z);
			List<string> walk = new List<string>();
			for (int i = 0; i < 48; i++)
			{
				walk.Add(P(i * 3, Y(i), 0));
			}
			string[] ends = new[] { P(0, Y(0) + 7, 0) + "; " + P(-13, Y(0), 0), P(141, Y(47) + 7, 0) + "; " + P(154, Y(47), 0) };
			string side = P(72, Y(24), -12) + "; " + P(72, Y(24) + 7, -1.5f);
			MeshData Walk(params string[] flights)
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef way = b.Node("Town/Way").Setting("Mode", "Raised").Setting("Union", false).Set("Width", 3f).Set("Height", 7f).Set("Pier Spacing", 100f)
						.From(b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", walk)), "Curve", "Curve").From(TownSlope(b, 0), "Geometry", "Ground");
					if (flights.Length > 0)
					{
						way.From(TownCurves(b, flights), "Geometry", "Openings");
					}
					b.Output(way, "Mesh");
				});
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r.Geometry.Mesh;
			}

			MeshData plain = Walk();
			Stopwatch watch = Stopwatch.StartNew();
			MeshData opened = Walk(ends);
			Assert.Less(watch.Elapsed.TotalMilliseconds, 1000, "quick, not tens of seconds");
			Assert.Less(opened.FaceCount, plain.FaceCount * 1.5f, "the railing far from the stairs isn't cut into fragments");
			// A flight arriving at the side halfway takes out 3.4 m of glass and cap rail there (the opening is 0.4 m wider
			// than the way), about 0.34 m3
			double removed = ModellingVolume(opened) - ModellingVolume(Walk(ends[0], ends[1], side));
			Assert.AreEqual(0.34, removed, 0.02, "the side flight's opening");
		}

		[Test]
		public void RaisedWayStairOpeningsLeaveNoRailingSliver()
		{
			// The same rolling skywalk with a flight arriving at its first end and no Opening Width: a cutter exactly the
			// way's width had its sides in the railings' outer glass and left the cap rail's outer 5 cm standing
			static float Y(int i) => 2 * Mathf.Sin(i * 0.45f) + 0.6f * Mathf.Sin(i * 1.7f);
			static string P(float x, float y, float z) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0},{1},{2}", x, y, z);
			List<string> walk = new List<string>();
			for (int i = 0; i < 48; i++)
			{
				walk.Add(P(i * 3, Y(i), 0));
			}
			MeshData Walk(float? openingWidth, bool stairs)
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef way = b.Node("Town/Way").Setting("Mode", "Raised").Setting("Union", false).Set("Width", 3f).Set("Height", 7f).Set("Pier Spacing", 100f)
						.From(b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", walk)), "Curve", "Curve").From(TownSlope(b, 0), "Geometry", "Ground");
					if (openingWidth != null)
					{
						way.Set("Opening Width", openingWidth.Value);
					}
					if (stairs)
					{
						way.From(TownCurves(b, P(0, Y(0) + 7, 0) + "; " + P(-13, Y(0), 0)), "Geometry", "Openings");
					}
					b.Output(way, "Mesh");
				});
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r.Geometry.Mesh;
			}

			// Faces above the deck over the cutter's last half metre past the flight's top, at the railings
			int Left(MeshData m)
			{
				int n = 0;
				for (int f = 0; f < m.FaceCount; f++)
				{
					Vector3 c = m.FaceCentre(f);
					if (c.x > 0.02f && c.x < 0.45f && Mathf.Abs(c.z) > 1.3f && c.y > 7.05f)
					{
						n++;
					}
				}

				return n;
			}

			double plain = ModellingVolume(Walk(null, false));
			MeshData opened = Walk(null, true);
			Assert.AreEqual(0, Left(opened), "no sliver of cap rail left in the opening");
			Assert.AreEqual(0.1, plain - ModellingVolume(opened), 0.01, "half a metre of both railings, about 0.1 m3");
			Assert.Greater(Left(Walk(3f, true)), 0, "an Opening Width set to the way's own width is kept, sliver and all");
		}

		[Test]
		public void CrossingGroundWaysUnionIntoOneSolid()
		{
			double Volume(bool union)
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef way = b.Node("Town/Way").Setting("Union", union).Set("Width", 2.5f).From(TownCurves(b, "-10,0,0; 10,0,0", "0,0,-10; 0,0,10"), "Geometry", "Curve")
						.From(TownSlope(b, 0), "Geometry", "Ground");
					b.Output(way, "Mesh");
				});
				MeshData m = r.Geometry.Mesh.Clone();
				MeshOps.MergeByDistance(m, 1e-4f, null);
				if (union)
				{
					Assert.AreEqual(0, TownOpenEdges(m), "the union is one closed solid");
				}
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
				GraphBuilder.NodeRef way = b.Node("Town/Way").Setting("Mode", "Raised").Setting("Union", union).Set("Width", 4f).Set("Height", 8f)
					.From(TownCurves(b, "-15,0,0; 15,0,0; 15,0,20", "0,0,15; 0,0,0"), "Geometry", "Curve").From(TownSlope(b, 0), "Geometry", "Ground");
				if (keepClear != null)
				{
					way.From(TownCurves(b, keepClear), "Geometry", "Keep Clear");
				}
				b.Output(way, "Mesh");
			});

			Stopwatch watch = Stopwatch.StartNew();
			MeshData joined = Tee(true).Geometry.Mesh;
			Assert.Less(watch.Elapsed.TotalMilliseconds, 300, "quick enough to change live");
			// Walking down the branch onto the main way, waist high: through the opening to the far railing's glass
			Assert.IsTrue(TownRay(joined, new Vector3(0, 8.5f, 10), Vector3.back, out ProximityHit hit));
			Assert.AreEqual(-2f + 0.08f, hit.Point.z, 0.01f);
			// Walking along the main way past the join: the branch's railings no longer cross it
			Assert.IsFalse(TownRay(joined, new Vector3(-10, 8.5f, 0), Vector3.right, out _, 22), "nothing across the main way (short of its corner)");
			// Without the union the branch meets a wall of glass
			Assert.IsTrue(TownRay(Tee(false).Geometry.Mesh, new Vector3(0, 8.5f, 10), Vector3.back, out ProximityHit glass));
			Assert.AreEqual(2f, glass.Point.z, 0.01f);
			// A round landing at the 90 degree corner reaches past the mitred deck's corner, level with the deck
			Assert.IsTrue(TownRay(joined, new Vector3(17.3f, 20, -2.3f), Vector3.down, out ProximityHit landing));
			Assert.AreEqual(8f, landing.Point.y, 1e-3f);

			// Piers every 15 m from 7.5 m in: three along the 50 m main way, one on the 15 m branch; their tops just
			// inside the deck's 0.5 m underside
			List<float> PierXs(MeshData m)
			{
				List<float> xs = new List<float>();
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (m.FaceNormal(f).y > 0.99f && Mathf.Abs(m.FaceCentre(f).y - 7.55f) < 1e-3f)
					{
						xs.Add(Mathf.Round(m.FaceCentre(f).x * 10) / 10);
					}
				}

				return xs;
			}

			Assert.AreEqual(4, PierXs(joined).Count);
			Assert.Contains(-7.5f, PierXs(joined));
			// A ground way under the first pier: it slides 2 m along to keep 2 m clear
			List<float> slid = PierXs(Tee(true, "-7.5,0,-10; -7.5,0,10").Geometry.Mesh);
			Assert.AreEqual(4, slid.Count);
			Assert.Contains(-5.5f, slid);
			Assert.IsFalse(slid.Contains(-7.5f));
		}

		[Test]
		public void WaysExampleBuilds()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.Ways);
			Assert.Greater(r.Geometry.Count(Domain.Face), 500);
			Assert.Greater(r.Geometry.Bounds().max.y, 9f, "the skywalk's railings stand over 8 m up");
		}
	}
}
