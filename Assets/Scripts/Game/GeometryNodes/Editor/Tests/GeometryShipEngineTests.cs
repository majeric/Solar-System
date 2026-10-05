using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// The engine and the baker on the ship's graph: workers, kept outputs, Live inputs posed, its groups as parts
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void AWorkerEvaluatesTheShipAsTheMainThreadDoes()
		{
			GraphBuilder b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			try
			{
				GraphResult here = b.Graph.Evaluate();
				GraphJob job = GraphJob.Start(b.Graph, null, Matrix4x4.identity);
				GraphResult there = job.Complete();
				Assert.IsNull(job.Failure, job.Failure?.ToString());
				Assert.IsTrue(there.Ok, string.Join("; ", there.Errors));
				AssertSameMesh(here, there, "the ship on a worker");
				Assert.AreEqual(1f, job.Progress.Fraction, 1e-4f, "the progress reaches the end");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void KeptShipOutputsGiveTheSameShip()
		{
			GraphBuilder b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			try
			{
				GraphCache cache = new GraphCache();
				ShipWith(null, cache, b.Graph);
				foreach (Dictionary<string, object> change in new Dictionary<string, object>[]
				         {
					         new() { ["Seat Colour"] = Color.red },
					         new() { ["Seat Colour"] = Color.red, ["Hull Length"] = 14f },
					         new() { ["Seat Colour"] = Color.red, ["Hull Length"] = 14f, ["Iris Open"] = 0.5f },
				         })
				{
					GraphResult kept = ShipWith(change, cache, b.Graph);
					Assert.Greater(kept.NodesReused, 0, "some of the ship is kept");
					AssertSameMesh(b.Graph.Evaluate(change), kept, "the ship with " + string.Join(", ", change.Keys));
				}
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		/// A face for comparing: its corners placed by at, its colour and material
		private struct BakeFace
		{
			public Vector3[] Corners;
			public string Look;
			public Vector3 Centre;
		}

		private static List<BakeFace> BakeFaces(MeshData m, Matrix4x4 at)
		{
			Color[] colours = m.FaceAttrs.Get("color")?.Colors();
			int[] materials = m.FaceAttrs.Get("material")?.Ints();
			List<BakeFace> faces = new List<BakeFace>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3[] corners = new Vector3[m.FaceSize[f]];
				Vector3 centre = Vector3.zero;
				for (int i = 0; i < corners.Length; i++)
				{
					corners[i] = at.MultiplyPoint3x4(m.Positions[m.Corner(f, i)]);
					centre += corners[i] / corners.Length;
				}

				faces.Add(new BakeFace { Corners = corners, Centre = centre,
					Look = (colours == null ? "-" : colours[f].ToString("F3")) + (materials == null ? 0 : materials[f]) });
			}

			return faces;
		}

		/// How many of a's faces have no twin in b (same look, every corner within a millimetre, in order); each face
		/// of b twins at most one
		private static int Unmatched(List<BakeFace> a, List<BakeFace> b)
		{
			Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p * 20);
			Dictionary<Vector3Int, List<int>> grid = new Dictionary<Vector3Int, List<int>>();
			for (int i = 0; i < b.Count; i++)
			{
				Vector3Int c = Cell(b[i].Centre);
				if (!grid.TryGetValue(c, out List<int> list))
				{
					grid[c] = list = new List<int>();
				}
				list.Add(i);
			}

			bool[] used = new bool[b.Count];
			int missing = 0;
			foreach (BakeFace face in a)
			{
				bool found = false;
				Vector3Int cell = Cell(face.Centre);
				for (int dx = -1; dx <= 1 && !found; dx++)
				{
					for (int dy = -1; dy <= 1 && !found; dy++)
				{
					for (int dz = -1; dz <= 1 && !found; dz++)
				{
					if (!grid.TryGetValue(cell + new Vector3Int(dx, dy, dz), out List<int> list))
					{
						continue;
					}
					foreach (int j in list)
					{
						BakeFace other = b[j];
						if (used[j] || other.Look != face.Look || other.Corners.Length != face.Corners.Length)
						{
							continue;
						}
						bool same = true;
						for (int k = 0; k < face.Corners.Length && same; k++)
						{
							same = (face.Corners[k] - other.Corners[k]).sqrMagnitude < 1e-6f;
						}
						if (!same)
						{
							continue;
						}
						used[j] = found = true;
						break;
					}
				}
				}
				}

				if (!found)
				{
					missing++;
				}
			}

			return missing;
		}

		private static GeometryGraph BakeShip()
		{
			GraphBuilder b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			return b.Graph;
		}

		[Test]
		public void BakedShipIsTheFrozenHullPlusTheIrisBladesAndLadderSectionsPosedExactly()
		{
			GeometryGraph graph = BakeShip();
			try
			{
				BakedGraph baked = GraphBaker.Bake(graph, null, Matrix4x4.identity);
				Assert.IsTrue(baked.Ok, string.Join("; ", baked.Problems.Concat(baked.Errors.Select(e => e.ToString()))));
				CollectionAssert.AreEquivalent(new[] { "Iris Open", "Ladder Down" }, baked.LiveInputs);
				Assert.AreEqual(12, baked.Pieces.Count(p => p.Name.Contains("Blade swing")), "a piece per iris blade");
				Assert.AreEqual(5, baked.Pieces.Count(p => p.Name.Contains("Section")), "a piece per ladder section");
				Assert.AreEqual(17, baked.Pieces.Count);
				Assert.IsTrue(baked.Static.Colliders.Any(c => c.Name == "COL_Door"), "the colliders stay with the frozen part");
				Assert.IsNotNull(baked.Plan, "the pose flattens");
				// At other Live values, the frozen part plus the pieces placed by a pose is the full evaluation, face
				// for face (positions to 2 mm, colours, materials)
				foreach ((float iris, float ladder) in new[] { (0f, 1f), (0.6f, 0.3f), (1f, 0f) })
				{
					Dictionary<string, object> values = new Dictionary<string, object> { ["Iris Open"] = iris, ["Ladder Down"] = ladder };
					List<BakeFace> full = BakeFaces(graph.Evaluate(values).Geometry.Mesh, Matrix4x4.identity);
					Dictionary<int, Matrix4x4> pose = GraphBaker.Pose(graph, values, Matrix4x4.identity);
					// The flattened pose places every piece where the full pose does
					Dictionary<int, Matrix4x4> flat = baked.Plan.Run(values);
					foreach (BakedPiece piece in baked.Pieces)
					{
						for (int k = 0; k < 16; k++)
					{
						Assert.AreEqual(pose[piece.Id][k], flat[piece.Id][k], 1e-5f, piece.Name);
					}
					}
					List<BakeFace> rebuilt = BakeFaces(baked.Static.Mesh, Matrix4x4.identity);
					foreach (BakedPiece piece in baked.Pieces)
					{
						rebuilt.AddRange(BakeFaces(piece.Geometry.Mesh, pose[piece.Id]));
					}
					Assert.AreEqual(full.Count, rebuilt.Count, $"faces at iris {iris}, ladder {ladder}");
					Assert.AreEqual(0, Unmatched(full, rebuilt), $"faces of the full evaluation missing from the baked one at iris {iris}, ladder {ladder}");
				}
			}
			finally { FreeShip(graph); }
		}

		[Test]
		public void PosingBuildsNoFrozenGeometry()
		{
			GeometryGraph graph = BakeShip();
			try
			{
				// A pose skips every node no Live input reaches: no hull, cabin or skids are built, only matrices
				PieceTracking tracking = new PieceTracking { Pose = true };
				GraphResult result = GraphBaker.Run(graph, new Dictionary<string, object> { ["Iris Open"] = 0.5f }, Matrix4x4.identity, tracking);
				Assert.AreEqual(0, result.Errors.Count);
				CollectionAssert.IsEmpty(tracking.Problems);
				Assert.AreEqual(0, result.Geometry.Mesh?.FaceCount ?? 0);
				Assert.AreEqual(17, result.Geometry.Pieces.Count);
			}
			finally { FreeShip(graph); }
		}

		[Test]
		public void RendererBakesALiveGraphAndOnlyPosesWhenALiveInputChanges()
		{
			GeometryGraph graph = BakeShip();
			GameObject go = new GameObject("Baked ship");
			try
			{
				GeometryGraphRenderer renderer = go.AddComponent<GeometryGraphRenderer>();
				renderer.graph = graph;
				renderer.SyncParameters();
				renderer.Rebuild();
				Assert.IsNotNull(renderer.Baked, renderer.Status);
				Assert.IsTrue(renderer.Baked.Ok, renderer.Status);
				BakedGraph bake = renderer.Baked;
				Transform holder = go.transform.Find("GN Ship");
				Transform blade = holder.Cast<Transform>().First(t => t.name.EndsWith("Blade swing"));
				Transform section = holder.Cast<Transform>().First(t => t.name.EndsWith("Section 4"));
				Quaternion closed = blade.localRotation;
				Vector3 down = section.localPosition;
				renderer.SetLive("Iris Open", 1f);
				renderer.SetLive("Ladder Down", 0f);
				Assert.AreSame(bake, renderer.Baked, "a Live input doesn't rebake");
				Assert.Greater(Quaternion.Angle(closed, blade.localRotation), 50f, "the blade swung open");
				Assert.Greater(section.localPosition.y - down.y, 2f, "the bottom section slid up");
				renderer.SetLive("Hull Length", 13f);
				Assert.AreNotSame(bake, renderer.Baked, "a baked input does");
			}
			finally
			{
				Object.DestroyImmediate(go);
				FreeShip(graph);
			}
		}

		[Test]
		public void ARendererCanBakeALiveInputAsAConstant()
		{
			GeometryGraph graph = BakeShip();
			GameObject go = new GameObject("Ship with a shut iris");
			try
			{
				// The iris never opens on this ship: baking Iris Open merges the blades with the rest
				GeometryGraphRenderer renderer = go.AddComponent<GeometryGraphRenderer>();
				renderer.graph = graph;
				renderer.constants.Add("Iris Open");
				renderer.SyncParameters();
				renderer.Rebuild();
				Assert.IsTrue(renderer.Baked.Ok, renderer.Status);
				CollectionAssert.AreEqual(new[] { "Ladder Down" }, renderer.Baked.LiveInputs);
				Assert.AreEqual(5, renderer.Baked.Pieces.Count, "only the ladder's sections move");
			}
			finally
			{
				Object.DestroyImmediate(go);
				FreeShip(graph);
			}
		}

		/// Frees a ship graph and the groups inside it (they're in memory only, and pile up otherwise)
		private static void FreeShip(GeometryGraph graph) => GeometryGraph.Free(graph);

		[Test]
		public void TheShipsPartsAreItsGroups()
		{
			GeometryGraph graph = BakeShip();
			try
			{
				GeometryOutput o = GeometryOutput.From(graph.Evaluate());
				Assert.AreEqual(0, o.Errors.Count, string.Join("; ", o.Errors));
				List<string> names = o.Parts.Select(p => p.Name).ToList();
				// The ship's own groups, nested: the dish on the roof, the ladder's sections in the tail
				foreach (string part in new[] { "Roof/Comms Dish", "Tail/Iris", "Tail/Ladder/Ladder sections" })
				{
					Assert.Contains(part, names, $"the ship's {part}: parts were {string.Join(", ", names)}");
				}
				Assert.AreEqual(names.Count, names.Distinct().Count(), "each part once");
			}
			finally { FreeShip(graph); }
		}
	}
}
