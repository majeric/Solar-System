using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	/// The buildings agent's node fixes (2026-10-02): Crown's ring glass, Extrude Faces' typed Offset, Hero Score,
	/// Biome Cells' coarse pass, Way's openings for stairs, Ruin Wall's colliders, Settle on Ground, Floors' windows
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void CrownRingsGlassTakesItsColour()
		{
			Color clear = new Color(0.1f, 0.2f, 0.3f, 0);
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef fp = b.Node("Building/Footprint").Setting("Shape", "Circle").Set("Width", 12f).Set("Depth", 12f);
				GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 1).From(fp, "Curve", "Footprint");
				b.Output(b.Node("Building/Crown").Setting("Kind", "Rings").Set("Ring Glass Color", clear).From(floors, "Roof", "Roof"), "Mesh");
			});
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			Color[] colours = r.Geometry.Mesh.FaceAttrs.Get("color").Colors();
			Assert.IsTrue(colours.Any(c => c == clear), "the dark ring is the colour given, alpha and all");
			Assert.IsFalse(colours.Any(c => c == CrownNode.DarkGlass), "and not the node's own dark glass");
		}

		[Test]
		public void ExtrudeFacesUsesAnOffsetTypedOnTheNode()
		{
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 2f).Set("Size Y", 2f).Set("Vertices X", 2).Set("Vertices Y", 2);
				b.Output(b.Node("Mesh/Extrude Faces").Set("Offset", new Vector3(3, 0, 0)).From(grid, "Mesh", "Mesh"), "Mesh");
			});
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			Bounds box = r.Geometry.Bounds();
			Assert.AreEqual(4f, box.max.x, 1e-4f, "moved 3 m along x, not up its normal");
			Assert.AreEqual(0f, box.size.y, 1e-4f);

			// Left at zero it still follows the normals, as before
			GraphResult up = Run(b => b.Output(b.Node("Mesh/Extrude Faces").From(b.Node("Mesh/Grid").Set("Size X", 2f).Set("Size Y", 2f), "Mesh", "Mesh"), "Mesh"));
			Assert.AreEqual(1f, up.Geometry.Bounds().size.y, 1e-4f);
		}

		[Test]
		public void HeroScoreKeepsHeroesOffTheEdgeAndNearPaths()
		{
			// A 10 x 10 grid of points 10 m apart scored by x: the best raw score sits on the right-hand edge
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 90f).Set("Size Y", 90f).Set("Vertices X", 10).Set("Vertices Y", 10);
				GraphBuilder.NodeRef points = b.Node("Point/Geometry to Points").From(grid, "Mesh", "Geometry");
				GraphBuilder.NodeRef x = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
				GraphBuilder.NodeRef raw = b.Node("Utility/Math").Setting("Operation", "Add").From(x, "X", "A").Set("B", 100f);
				GraphBuilder.NodeRef path = b.Node("Curve/Curve Line").Set("Start", new Vector3(-50, 0, 25)).Set("End", new Vector3(50, 0, 25));
				GraphBuilder.NodeRef score = b.Node("Point/Hero Score").From(points, "Points", "Points").From(raw, "Value", "Score").Set("Edge Distance", 25f)
					.From(path, "Curve", "Paths").Set("Path Distance", 10f);
				b.Output(b.Node("Point/Pick Heroes").Set("Count", 1).From(score, "Points", "Points").From(score, "Score", "Score"), "Heroes");
			});
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			Vector3 hero = r.Geometry.Points.Positions.Single();
			Assert.LessOrEqual(hero.x, 45 - 20, "well in from the right-hand edge");
			Assert.AreEqual(25f, hero.z, 10.1f, "and beside the path");
		}

		[Test]
		public void BiomeCellsCoarsePassFindsTheSameCells()
		{
			foreach (string biomes in new[] { "CityPark", "Forest", "Beach, Marsh" })
			{
				List<Vector3> full = BiomeCellPoints(biomes, true, out long fullTime);
				List<Vector3> fast = BiomeCellPoints(biomes, false, out long fastTime);
				UnityEngine.Debug.Log($"Biome Cells {biomes}: {full.Count} points, full scan {fullTime} ms, coarse pass {fastTime} ms");
				Assert.AreEqual(full.Count, fast.Count, biomes + ": the same points");
				for (int i = 0; i < full.Count; i++)
				{
					Assert.AreEqual(full[i], fast[i], biomes + ": the same points in the same order");
				}
			}
		}

		private static List<Vector3> BiomeCellPoints(string biomes, bool fullScan, out long ms)
		{
			Stopwatch watch = Stopwatch.StartNew();
			BiomeCellsNode.FullScan = fullScan;
			try
			{
				GraphResult r = Run(b => b.Output(b.Node("Terrain/Biome Cells").Set("Biomes", biomes).Set("Spacing", 4f).Set("Seed", 3), "Points"));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				ms = watch.ElapsedMilliseconds;
				return r.Geometry.Points?.Positions.ToList() ?? new List<Vector3>();
			}
			finally
			{
				BiomeCellsNode.FullScan = false;
			}
		}

		[Test]
		public void WayOpensItsRailingWhereStairsArrive()
		{
			// A skywalk along x, its deck 4 m up; a flight climbing to its side edge (z = -1.5) from the south
			int RailFacesAtTheTop(bool withStairs)
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef walk = b.Node("Curve/Curve From Points").Set("Points", "-12,0,0; 12,0,0");
					GraphBuilder.NodeRef way = b.Node("Town/Way").Setting("Mode", "Raised").Set("Height", 4f).Set("Pier Spacing", 100f).From(walk, "Curve", "Curve");
					if (withStairs)
					{
						way.From(b.Node("Curve/Curve From Points").Set("Points", "0,0,-12; 0,4,-1.5"), "Curve", "Openings");
					}
					b.Output(way, "Mesh");
				});
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				MeshData m = r.Geometry.Mesh;
				return Enumerable.Range(0, m.FaceCount).Count(f =>
				{
					Vector3 c = m.FaceCentre(f);
					return Mathf.Abs(c.x) < 0.9f && c.z < -1.2f && c.z > -1.7f && c.y > 4.1f && c.y < 5.3f;
				});
			}

			Assert.Greater(RailFacesAtTheTop(false), 0, "without the stairs the railing runs on");
			Assert.AreEqual(0, RailFacesAtTheTop(true), "with them it opens where they arrive");
		}

		[Test]
		public void RuinWallHasAColliderPerPiece()
		{
			// Its own flat ground at y 0: without one the wall settles on the open scene's colliders, and the Geometry
			// Nodes Workshop's floor (3.86 m up) lifted it and failed the test (2026-10-04)
			GraphResult r = Run(b => b.Output(b.Node("Town/Ruin Wall").Set("Gap", 0f).Set("Piece Length", 2f).Set("Seed", 2)
				.From(b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 10,0,0"), "Curve", "Curve")
				.From(b.Node("Mesh/Grid").Set("Size X", 40f).Set("Size Y", 40f), "Mesh", "Ground"), "Mesh"));
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			Assert.AreEqual(5, r.Geometry.Colliders.Count, "five 2 m pieces, a box each");
			BoxColliderData box = (BoxColliderData)r.Geometry.Colliders[0];
			Assert.AreEqual(2f, box.Size.z, 1e-3f, "along the wall");
			Assert.Less(box.Centre.y - box.Size.y / 2, -0.4f, "from under the ground");
		}

		[Test]
		public void SettleOnGroundSetsEachPieceOnASlope()
		{
			// Two posts 6 m apart over ground rising 0.2 m a metre along x, both built standing on y = 0
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef ground = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, Mathf.Atan(0.2f) * Mathf.Rad2Deg))
					.From(b.Node("Mesh/Grid").Set("Size X", 40f).Set("Size Y", 40f), "Mesh", "Geometry");
				GraphBuilder.NodeRef post = b.Node("Mesh/Cube").Set("Size", new Vector3(0.4f, 2, 0.4f));
				GraphBuilder.NodeRef left = b.Node("Geometry/Transform").Set("Translation", new Vector3(-3, 1, 0)).From(post, "Mesh", "Geometry");
				GraphBuilder.NodeRef right = b.Node("Geometry/Transform").Set("Translation", new Vector3(3, 1, 0)).From(post, "Mesh", "Geometry");
				GraphBuilder.NodeRef both = b.Node("Geometry/Join Geometry").From(left, "Geometry", "Geometry 1").From(right, "Geometry", "Geometry 2");
				b.Output(b.Node("Building/Settle on Ground").Set("Sink", 0f).From(both, "Geometry", "Geometry").From(ground, "Geometry", "Ground"));
			});
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			MeshData m = r.Geometry.Mesh;
			foreach (float x in new[] { -3f, 3f })
			{
				List<Vector3> post = m.Positions.Where(p => Mathf.Abs(p.x - x) < 0.3f).ToList();
				float top = post.Max(p => p.y);
				foreach (Vector3 p in post.Where(p => p.y < top - 1))
				{
					Assert.LessOrEqual(p.y, 0.2f * p.x + 1e-3f, $"post at {x}: every foot point on or in the ground");
				}
				// Its uphill foot rests on the ground, so it stands its full 2 m above it there
				Assert.AreEqual(0.2f * (x + 0.2f) + 2, top, 1e-3f, $"post at {x}: its top 2 m over its uphill foot");
			}
		}

		[Test]
		public void FloorsPunchWindowsIntoWhiteWalls()
		{
			GraphResult Block(float window) => Run(b =>
			{
				GraphBuilder.NodeRef fp = b.Node("Building/Footprint").Set("Width", 12f).Set("Depth", 8f).Set("Corner Radius", 0f);
				b.Output(b.Node("Building/Floors").Set("Floors", 1).Set("Window Width", window).From(fp, "Curve", "Footprint"), "Mesh");
			});
			GraphResult glassOnly = Block(0);
			GraphResult windows = Block(1.4f);
			Assert.IsTrue(windows.Ok, string.Join("; ", windows.Errors));
			// Upright white faces in the glass band's height: the piers and their reveals between the windows
			MeshData m = windows.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			int whiteUpright = Enumerable.Range(0, m.FaceCount).Count(f =>
			{
				Vector3 c = m.FaceCentre(f);
				return colours[f] == FloorsNode.White && Mathf.Abs(m.FaceNormal(f).normalized.y) < 0.01f && c.y > 1.4f && c.y < 3.5f;
			});
			Assert.Greater(whiteUpright, 10, "piers and their reveals between the windows");
			Assert.Greater(m.FaceCount, glassOnly.Geometry.Mesh.FaceCount);
			Assert.AreEqual(glassOnly.Geometry.Bounds().size, windows.Geometry.Bounds().size, "within the same outline");
		}
	}
}
