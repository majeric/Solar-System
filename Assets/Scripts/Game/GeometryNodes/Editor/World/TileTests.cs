using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The join tiles (docs/world-tiles.md): each tile's footprint, sockets, widths and heights against Socket and
	/// TileKit, and that a strip's ends match a socket to the millimetre. What a screenshot would ask, in numbers
	public partial class HeliopauseNodesTests
	{
		private const float Millimetre = 0.001f;

		private static Dictionary<string, GeometryGraph> _tiles;

		private static GeometryGraph Tile(string name)
		{
			_tiles ??= RailGraphs.CreateTiles(save: false);
			return _tiles[name];
		}

		private static GraphResult TileRun(string name, Dictionary<string, object> set = null)
		{
			GraphResult r = Tile(name).Evaluate(set ?? new Dictionary<string, object>());
			Assert.IsTrue(r.Ok, name + ": " + string.Join("; ", r.Errors));
			return r;
		}

		private static MeshData TileMesh(GraphResult r) => RealizeInstancesNode.Realize(r.Geometry, 0).Mesh;

		/// The heights of the tops of the faces reaching this far out along a side's middle: what stands at its socket
		private static List<Vector3> AtSide(MeshData mesh, int side, TileShape shape)
		{
			Vector3 facing = TileShape.Facing(side);
			return mesh.Positions.Where(p => Mathf.Abs(Vector3.Dot(p, facing) - shape.Apothem) < Millimetre).ToList();
		}

		/// Every point of a socket's top line stands in the mesh on this side, turned to it, to the millimetre
		private static void AssertSocketAt(MeshData mesh, Socket socket, int side, TileShape shape, string what)
		{
			Vector3 facing = TileShape.Facing(side), across = new Vector3(facing.z, 0, -facing.x);
			List<Vector3> there = AtSide(mesh, side, shape);
			foreach (Vector2 top in socket.TopLine())
			{
				Vector3 wanted = facing * shape.Apothem + across * top.x + Vector3.up * top.y;
				float nearest = there.Count == 0 ? float.MaxValue : there.Min(p => Vector3.Distance(p, wanted));
				Assert.Less(nearest, 2 * Millimetre, $"{what}: side {side}'s socket at ({top.x}, {top.y})");
			}
		}

		[Test]
		public void EveryTileGraphBuildsAndStaysSmall()
		{
			foreach (string name in TileKit.All.Select(t => t.Name).Concat(new[] { TileKit.Strip, TileKit.ChannelStrip, TileKit.Ground, TileKit.Planter, TileKit.Yard }))
			{
				Assert.Greater(TileMesh(TileRun(name)).FaceCount, 0, name);
				Assert.LessOrEqual(Tile(name).nodes.Count, 25, name);
			}
		}

		/// The bridge's raised planted edge comes down to exactly a strip's verge, with no step at either end
		[Test]
		public void ABridgesVergeRampsMeetTheDeckEdgeAndTheStrip()
		{
			MeshData mesh = TileMesh(TileRun(TileKit.LaneBridge.Name));
			Socket lane = Socket.Lane;
			float start = TileKit.BridgeDeck / 2, end = start + TileKit.RampLength;
			foreach (Vector3 wanted in new[]
			{
				new Vector3(lane.HalfWay, lane.Surface + TileKit.DeckEdge, start), new Vector3(lane.HalfWidth, lane.Surface + TileKit.DeckEdge, start),
				new Vector3(lane.HalfWay, lane.VergeTop, end), new Vector3(lane.HalfWidth, 0, end),
			})
			{
				Assert.Less(mesh.Positions.Min(p => Vector3.Distance(p, wanted)), 2 * Millimetre, $"nothing at {wanted}");
			}
		}

		[Test]
		public void TheWorldsTilesLeaveTheGroundToTheWorld()
		{
			foreach (TileDefinition tile in TileKit.All)
			{
				MeshData mesh = TileMesh(TileRun(tile.Name + TileKit.WorldSuffix));
				Assert.Greater(mesh.FaceCount, 0, tile.Name);
				Assert.LessOrEqual(Tile(tile.Name + TileKit.WorldSuffix).nodes.Count, 25, tile.Name);
				Vector3 corner = tile.Shape.Corners()[1];
				Assert.Greater(mesh.Positions.Min(p => Vector3.Distance(p, corner)), 1, $"{tile.Name} still has its octagon");
			}
		}

		[Test]
		public void AnOctagonHasEightSidesFortyFiveDegreesApart()
		{
			TileShape shape = new TileShape(40);
			Assert.AreEqual(20, shape.Apothem, 1e-4f);
			Assert.AreEqual(16.569f, 2 * shape.HalfSide, 0.01f);
			Vector3[] corners = shape.Corners();
			for (int side = 0; side < TileShape.Sides; side++)
			{
				Assert.AreEqual(45, Vector3.Angle(TileShape.Facing(side), TileShape.Facing(side + 1)), 1e-3f);
				Vector3 a = corners[side], b = corners[(side + 1) % TileShape.Sides];
				Assert.AreEqual(2 * shape.HalfSide, Vector3.Distance(a, b), 1e-3f, "each side as long");
				Assert.AreEqual(shape.Apothem, Vector3.Dot((a + b) / 2, TileShape.Facing(side)), 1e-3f, "each side faces its way");
			}
		}

		[Test]
		public void TheKitsSocketsFitTheirSides()
		{
			foreach (TileDefinition tile in TileKit.All)
			{
				for (int side = 0; side < TileShape.Sides; side++)
				{
					Socket socket = tile.Sockets[side];
					if (socket != null)
					{
						Assert.LessOrEqual(socket.Width / 2, tile.Shape.HalfSide, $"{tile.Name} side {side}");
					}
				}
				Assert.IsTrue(tile.Size == 20 || tile.Size == 40, tile.Name);
			}
		}

		[Test]
		public void AGroundPatchCoversItsWholeOctagon()
		{
			foreach (TileDefinition tile in TileKit.All)
			{
				MeshData ground = TileMesh(Tile(TileKit.Ground).Evaluate(new Dictionary<string, object> { ["Size"] = tile.Size, ["Channel"] = tile.Channel != null ? (int)tile.Channel.Kind : -1 }));
				float area = 0;
				float wanted = 8 * tile.Shape.HalfSide * tile.Shape.Apothem;
				for (int f = 0; f < ground.FaceCount; f++)
				{
					Vector3 sum = Vector3.zero;
					int n = ground.FaceSize[f];
					// The water lies over the ground, not as part of it
					if (Enumerable.Range(0, n).All(i => Mathf.Abs(ground.Positions[ground.Corner(f, i)].y - Socket.River.Line) < Millimetre))
					{
						continue;
					}
					for (int i = 1; i + 1 < n; i++)
					{
						Vector3 a = ground.Positions[ground.Corner(f, 0)], b = ground.Positions[ground.Corner(f, i)], c = ground.Positions[ground.Corner(f, i + 1)];
						sum += Vector3.Cross(new Vector3(b.x - a.x, 0, b.z - a.z), new Vector3(c.x - a.x, 0, c.z - a.z));
					}
					float faced = Vector3.Dot(sum, Vector3.up);
					Assert.Greater(faced, 0, $"{tile.Name}: a face looks down");
					area += faced / 2;
				}
				Assert.AreEqual(wanted, area, 0.5f, tile.Name);
				foreach (Vector3 p in ground.Positions)
				{
					Assert.IsTrue(tile.Shape.Contains(p, 0.01f), $"{tile.Name}: {p} is off the octagon");
				}
			}
		}

		[Test]
		public void EveryTileHasItsSocketsOnItsSides()
		{
			foreach (TileDefinition tile in TileKit.All)
			{
				MeshData mesh = TileMesh(TileRun(tile.Name));
				for (int side = 0; side < TileShape.Sides; side++)
				{
					Socket socket = tile.Sockets[side];
					if (socket != null && !socket.IsChannel)
					{
						AssertSocketAt(mesh, socket, side, tile.Shape, tile.Name);
					}
					else if (socket == null)
					{
						Assert.IsEmpty(AtSide(mesh, side, tile.Shape).Where(p => p.y > 0.01f), $"{tile.Name}: something stands proud at unused side {side}");
					}
				}
			}
		}

		[Test]
		public void AChannelIsCutThroughItsTwoSides()
		{
			foreach (TileDefinition tile in new[] { TileKit.LaneBridge, TileKit.LevelCrossing })
			{
				MeshData mesh = TileMesh(Tile(TileKit.Ground).Evaluate(new Dictionary<string, object> { ["Size"] = tile.Size, ["Channel"] = (int)tile.Channel.Kind }));
				AssertSocketAt(mesh, tile.Channel, 2, tile.Shape, tile.Name);
				AssertSocketAt(mesh, tile.Channel, 6, tile.Shape, tile.Name);
			}
		}

		[Test]
		public void ACrossingsDeckIsFlushWithTheLane()
		{
			// The bridge's deck and the crossing's panels end at the lane's surface and full width, where the strips start
			foreach ((TileDefinition tile, float reach) in new[] { (TileKit.LaneBridge, TileKit.BridgeDeck / 2), (TileKit.LevelCrossing, TileKit.CrossingPanels / 2) })
			{
				MeshData mesh = TileMesh(TileRun(tile.Name));
				foreach (Vector3 corner in new[] { new Vector3(Socket.Lane.HalfWidth, Socket.Lane.Surface, reach), new Vector3(-Socket.Lane.HalfWidth, Socket.Lane.Surface, -reach) })
				{
					Assert.Less(mesh.Positions.Min(p => Vector3.Distance(p, corner)), 2 * Millimetre, $"{tile.Name}: {corner}");
				}
			}
		}

		[Test]
		public void AStripsEndsAreTheSocketToTheMillimetre()
		{
			foreach (Socket socket in new[] { Socket.Lane, Socket.TownPath })
			{
				// Bent on purpose: the ends must stay square on whatever the middle does
				Geometry curve = RailBench.CurveGeometry(new List<Vector3> { new(0, 0, 0), new(0, 0, 6), new(3, 0, 12), new(6, 0, 18), new(6, 0, 24) });
				MeshData mesh = TileMesh(TileRun(TileKit.Strip, new Dictionary<string, object> { ["Curve"] = curve, ["Socket"] = (int)socket.Kind, ["Segment Length"] = 2f }));
				foreach (Vector2 top in socket.TopLine())
				{
					Assert.Less(mesh.Positions.Min(p => Vector3.Distance(p, new Vector3(top.x, top.y, 0))), Millimetre, $"{socket.Name}'s start at ({top.x}, {top.y})");
					Assert.Less(mesh.Positions.Min(p => Vector3.Distance(p, new Vector3(6 + top.x, top.y, 24))), Millimetre, $"{socket.Name}'s end at ({top.x}, {top.y})");
				}
			}
		}

		[Test]
		public void EverySocketInTheYardIsUsed()
		{
			List<TileKit.YardRun> lanes = TileKit.YardLanes();
			foreach (TileKit.Placed placed in TileKit.YardTiles)
			{
				for (int side = 0; side < TileShape.Sides; side++)
				{
					Socket socket = placed.Tile.Sockets[side];
					if (socket == null)
					{
						continue;
					}
					Vector3 at = placed.SocketAt(side);
					List<TileKit.YardRun> runs = socket.IsChannel ? TileKit.YardChannel(placed) : lanes;
					Assert.IsTrue(runs.Any(run => Vector3.Distance(run.From, at) < Millimetre || Vector3.Distance(run.To, at) < Millimetre), $"{placed.Tile.Name} side {side}");
				}
			}
		}

		[Test]
		public void TheYardStaysCopiesOfItsTiles()
		{
			GeometryOutput output = GeometryOutput.From(TileRun(TileKit.Yard), realiseInstances: false);
			Assert.Greater(output.Instances.Count, 0);
			foreach (TileDefinition tile in TileKit.All)
			{
				Assert.IsTrue(output.PlacementCopies.ContainsKey(tile.Name), tile.Name + " should be copies, not meshes of its own");
			}
			Assert.IsTrue(output.Colliders.Count > 0, "the yard can be walked on");
		}
	}
}
