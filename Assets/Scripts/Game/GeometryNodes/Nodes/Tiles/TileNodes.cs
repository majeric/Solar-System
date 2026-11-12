using System.Collections.Generic;
using System.Linq;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// A socket's cross-section as Curve to Mesh's profile: the way (for a channel, the ground it is cut through), its two
	/// verges, and the water's section for a river. Every swept way reads its shape here, so none can differ
	[GeoNode("Tile/Socket Section")]
	public class SocketSectionNode : GeoNode
	{
		public override void Define()
		{
			InInt("Socket");
			OutGeometry("Way");
			OutGeometry("Verges");
			OutGeometry("Water");
		}

		public override void Run(NodeContext ctx)
		{
			Socket socket = Socket.Of(ctx.Int("Socket"));
			ctx.Set("Way", Sections(new[] { socket.WaySection() }));
			ctx.Set("Verges", Sections(socket.VergeSections()));
			ctx.Set("Water", socket.Kind == SocketKind.River ? Sections(new[] { WaterSection(socket) }) : new Geometry());
		}

		/// A river's water: a thin sheet from bank to bank at its level, where the banks stand there
		public static Vector2[] WaterSection(Socket socket)
		{
			float half = socket.HalfWay + socket.VergeWidth * (socket.Line - socket.Surface) / -socket.Surface;
			return new[] { new Vector2(-half, socket.Line - 0.2f), new Vector2(half, socket.Line - 0.2f), new Vector2(half, socket.Line), new Vector2(-half, socket.Line) };
		}

		private static Geometry Sections(IEnumerable<Vector2[]> sections)
		{
			CurveData curves = new CurveData();
			foreach (Vector2[] section in sections)
			{
				curves.AddSpline(section.Select(p => new Vector3(p.x, p.y, 0)).ToList(), true);
			}
			return new Geometry { Curves = curves };
		}
	}

	/// A tile's ground: its whole octagon at the ground's level, with a Channel socket's section cut along x through
	/// sides 2 and 6 where it has one, and the water in a river's. Spots: where planters stand, one in each free quarter
	[GeoNode("Tile/Ground Patch")]
	public class TileGroundNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Size", 40);
			InInt("Channel", -1);
			OutGeometry("Ground");
			OutGeometry("Water");
			OutGeometry("Spots");
		}

		public override void Run(NodeContext ctx)
		{
			TileShape shape = new TileShape(Mathf.Max(1, ctx.Float("Size")));
			int channel = ctx.Int("Channel");
			Socket cut = channel >= 0 ? Socket.Of(channel) : null;
			MeshData ground = new MeshData();
			List<Vector3> outline = shape.Corners().ToList();
			(float z, float y)[] bands = cut == null
				? new[] { (-shape.Radius, 0f), (shape.Radius, 0f) }
				: new[]
				{
					(-shape.Radius, 0f), (-cut.HalfWidth, 0f), (-cut.HalfWay, cut.Surface), (cut.HalfWay, cut.Surface), (cut.HalfWidth, 0f), (shape.Radius, 0f),
				};
			for (int i = 0; i + 1 < bands.Length; i++)
			{
				List<Vector3> band = Clip(Clip(outline, bands[i].z, 1), bands[i + 1].z, -1);
				if (band.Count < 3)
				{
					continue;
				}
				float z0 = bands[i].z, z1 = bands[i + 1].z, y0 = bands[i].y, y1 = bands[i + 1].y;
				Face(ground, band.Select(p => new Vector3(p.x, Mathf.Lerp(y0, y1, Mathf.InverseLerp(z0, z1, p.z)), p.z)).ToList());
			}
			ctx.Set("Ground", new Geometry { Mesh = ground });
			MeshData water = new MeshData();
			if (cut != null && cut.Kind == SocketKind.River)
			{
				float half = SocketSectionNode.WaterSection(cut)[2].x;
				Face(water, Clip(Clip(outline, -half, 1), half, -1).Select(p => new Vector3(p.x, cut.Line, p.z)).ToList());
			}
			ctx.Set("Water", new Geometry { Mesh = water });
			PointCloud spots = new PointCloud();
			float beside = cut != null ? cut.HalfWidth + 2.5f : 0;
			float across = shape.Apothem * 0.55f, along = Mathf.Max(beside, shape.Apothem * 0.55f);
			for (int side = -1; side <= 1; side += 2)
			{
				spots.Add(new Vector3(across * side, 0, along));
				spots.Add(new Vector3(across * side, 0, -along));
			}
			ctx.Set("Spots", new Geometry { Points = spots });
		}

		/// The part of a convex outline on one side of a line of constant z: the keep side +1 keeps what lies north of it
		private static List<Vector3> Clip(List<Vector3> outline, float z, int keep)
		{
			List<Vector3> kept = new List<Vector3>();
			for (int i = 0; i < outline.Count; i++)
			{
				Vector3 a = outline[i], b = outline[(i + 1) % outline.Count];
				float da = (a.z - z) * keep, db = (b.z - z) * keep;
				if (da >= 0)
				{
					kept.Add(a);
				}
				if (da > 0 && db < 0 || da < 0 && db > 0)
				{
					kept.Add(Vector3.Lerp(a, b, da / (da - db)));
				}
			}
			return kept;
		}

		/// A polygon, wound as it comes, turned to face up
		private static void Face(MeshData mesh, List<Vector3> points)
		{
			float area = 0;
			for (int i = 0; i < points.Count; i++)
			{
				Vector3 a = points[i], b = points[(i + 1) % points.Count];
				area += a.x * b.z - b.x * a.z;
			}
			if (area > 0)
			{
				points.Reverse();
			}
			mesh.AddFace(points.Select(mesh.AddPoint).ToList());
		}
	}

	/// The paved middle of a junction: a deck reaching every used side (Sides, a bit each) at its arm's socket's exact width
	/// (Arms, packed a side at a time: Socket.PackArms; the Socket where a side isn't given), its corners curved, with verges
	/// running round them. Each pair of neighbouring arms under 180 degrees apart gets a curved corner of the Corner Radius, whose
	/// verge edge comes out as a Kerb curve; a Spot stands in it
	[GeoNode("Tile/Junction Plate")]
	public class JunctionPlateNode : GeoNode
	{
		/// Steps in a corner's curve per right angle
		private const int CurveSteps = 8;

		public override void Define()
		{
			InFloat("Size", 40);
			InInt("Socket");
			InInt("Sides", 0b01010100);
			InInt("Arms");
			InFloat("Corner Radius", TileKit.CornerRadius);
			OutGeometry("Deck");
			OutGeometry("Verges");
			OutGeometry("Kerbs");
			OutGeometry("Spots");
		}

		public override void Run(NodeContext ctx)
		{
			TileShape shape = new TileShape(Mathf.Max(1, ctx.Float("Size")));
			Socket socket = Socket.Of(ctx.Int("Socket"));
			int sides = ctx.Int("Sides"), arms = ctx.Int("Arms");
			List<int> used = Enumerable.Range(0, TileShape.Sides).Where(side => (sides >> side & 1) != 0).ToList();
			float verge = used.Max(side => Socket.OfArm(arms, side, socket).VergeWidth);
			float radius = Mathf.Max(verge + 0.5f, ctx.Float("Corner Radius"));
			List<Vector3> deck = new List<Vector3>();
			MeshData verges = new MeshData();
			CurveData kerbs = new CurveData();
			PointCloud spots = new PointCloud();
			for (int i = 0; i < used.Count; i++)
			{
				int a = used[i], b = used[(i + 1) % used.Count];
				float gap = (((b - a + TileShape.Sides - 1) % TileShape.Sides) + 1) * 45f;
				Socket armA = Socket.OfArm(arms, a, socket), armB = Socket.OfArm(arms, b, socket);
				List<Vector3> inner = Corner(shape, a, b, gap, armA.HalfWay, armB.HalfWay, radius, socket.Surface);
				// (each arm's own verge: a river walk's is none. The planters stand off the verges' outline either way; the band and its
				// kerb run only along an arm whose edge is drawn, a street's kerb, and narrow to the way's edge along one whose verge is the
				// ground's own: PathStyle.DrawsEdge)
				List<Vector3> outer = Corner(shape, a, b, gap, armA.HalfWay + armA.VergeWidth, armB.HalfWay + armB.VergeWidth, radius - verge, 0);
				deck.AddRange(inner);
				bool edged = armA.VergeDrawn || armB.VergeDrawn;
				List<Vector3> edge = edged
					? Corner(shape, a, b, gap, armA.HalfWay + (armA.VergeDrawn ? armA.VergeWidth : 0), armB.HalfWay + (armB.VergeDrawn ? armB.VergeWidth : 0), radius - verge, 0)
					: null;
				if (edged)
				{
					Band(verges, inner.Select(p => new Vector3(p.x, socket.VergeTop, p.z)).ToList(), edge);
				}
				if (gap < 180)
				{
					if (edged)
					{
						kerbs.AddSpline(edge.GetRange(1, edge.Count - 2), false);
					}
					Vector3 middle = outer[outer.Count / 2];
					spots.Add(new Vector3(middle.x, 0, middle.z) * ((middle.magnitude + 2.2f) / middle.magnitude));
				}
			}
			MeshData plate = new MeshData();
			int centre = plate.AddPoint(new Vector3(0, socket.Surface, 0));
			List<int> ring = deck.Select(p => plate.AddPoint(p)).ToList();
			for (int i = 0; i < ring.Count; i++)
			{
				plate.AddFace(centre, ring[i], ring[(i + 1) % ring.Count]);
			}
			ctx.Set("Deck", new Geometry { Mesh = plate });
			ctx.Set("Verges", new Geometry { Mesh = verges });
			ctx.Set("Kerbs", new Geometry { Curves = kerbs });
			ctx.Set("Spots", new Geometry { Points = spots });
		}

		/// One edge of the plate, half a width off each arm's middle (each arm its own half width), clockwise from above: from side
		/// a's right edge at its socket, in, round the corner and out along side b's left edge to its socket. Under 180 degrees apart
		/// the corner is curved about the point a radius in from both edges, the same whatever the half widths add to the radius, so
		/// the deck's and the verge's curves run parallel; at 180 the edges run on straight (stepping where the widths differ), and
		/// past it they meet in a point
		private static List<Vector3> Corner(TileShape shape, int a, int b, float gap, float halfA, float halfB, float radius, float y)
		{
			Vector3 alongA = TileShape.Facing(a), alongB = TileShape.Facing(b);
			Vector3 rightA = new Vector3(alongA.z, 0, -alongA.x), leftB = new Vector3(-alongB.z, 0, alongB.x);
			Vector3 startA = alongA * shape.Apothem + rightA * halfA, endB = alongB * shape.Apothem + leftB * halfB;
			List<Vector3> points = new List<Vector3> { startA };
			if (Mathf.Abs(gap - 180) > 0.5f)
			{
				if (gap > 180)
				{
					points.Add(Meet(rightA * halfA, alongA, leftB * halfB, alongB));
				}
				else
				{
					Vector3 middle = Meet(rightA * (halfA + radius), alongA, leftB * (halfB + radius), alongB);
					Vector3 from = middle - rightA * radius, to = middle - leftB * radius;
					// The sweep round the centre, against the way the arms go: a's edge is reached first
					int steps = Mathf.Max(2, Mathf.CeilToInt(CurveSteps * (180 - gap) / 90f));
					float start = Mathf.Atan2(from.x - middle.x, from.z - middle.z);
					float turn = (180 - gap) * Mathf.Deg2Rad;
					points.Add(from);
					for (int i = 1; i < steps; i++)
					{
						float angle = start - turn * i / steps;
						points.Add(middle + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * radius);
					}
					points.Add(to);
				}
			}
			points.Add(endB);
			for (int i = 0; i < points.Count; i++)
			{
				points[i] = new Vector3(points[i].x, y, points[i].z);
			}
			return points;
		}

		/// Where two lines in plan meet: each a point and a direction
		private static Vector3 Meet(Vector3 p, Vector3 dp, Vector3 q, Vector3 dq)
		{
			float cross = dp.x * dq.z - dp.z * dq.x;
			if (Mathf.Abs(cross) < 1e-6f)
			{
				return (p + q) / 2;
			}
			float t = ((q.x - p.x) * dq.z - (q.z - p.z) * dq.x) / cross;
			return p + dp * t;
		}

		/// A band between two runs of as many points, and a wall down its outer edge
		public static void Band(MeshData mesh, List<Vector3> inner, List<Vector3> outer)
		{
			for (int i = 0; i + 1 < inner.Count && i + 1 < outer.Count; i++)
			{
				Vector3 down = Vector3.down * 0.3f;
				mesh.AddFace(mesh.AddPoint(inner[i]), mesh.AddPoint(outer[i]), mesh.AddPoint(outer[i + 1]), mesh.AddPoint(inner[i + 1]));
				mesh.AddFace(mesh.AddPoint(outer[i]), mesh.AddPoint(outer[i] + down), mesh.AddPoint(outer[i + 1] + down), mesh.AddPoint(outer[i + 1]));
			}
		}
	}

	/// A dead end's paving (Majeric: "if you can't make an intersection fit. Just end one of the paths"): the way in from side
	/// 4 at the socket's width, opening into a round head to turn in, with the junction's verges and white kerb running
	/// round it and planters behind
	[GeoNode("Tile/Dead End Plate")]
	public class DeadEndPlateNode : GeoNode
	{
		private const int Steps = 28;

		public override void Define()
		{
			InFloat("Size", 20);
			InInt("Socket");
			InFloat("Head Radius", 5.5f);
			OutGeometry("Deck");
			OutGeometry("Verges");
			OutGeometry("Kerbs");
			OutGeometry("Spots");
		}

		public override void Run(NodeContext ctx)
		{
			TileShape shape = new TileShape(Mathf.Max(1, ctx.Float("Size")));
			Socket socket = Socket.Of(ctx.Int("Socket"));
			float head = Mathf.Min(ctx.Float("Head Radius"), shape.Apothem - socket.VergeWidth - 0.5f);
			List<Vector3> inner = Round(shape, socket.HalfWay, head, socket.Surface), outer = Round(shape, socket.HalfWidth, head + socket.VergeWidth, 0);
			MeshData plate = new MeshData();
			int centre = plate.AddPoint(new Vector3(0, socket.Surface, 0));
			List<int> ring = inner.Select(p => plate.AddPoint(p)).ToList();
			for (int i = 0; i < ring.Count; i++)
			{
				plate.AddFace(centre, ring[i], ring[(i + 1) % ring.Count]);
			}
			MeshData verges = new MeshData();
			CurveData kerbs = new CurveData();
			// (a planted verge is the ground's own: only a street's kerb is drawn round the head, PathStyle.DrawsEdge)
			if (socket.VergeDrawn)
			{
				JunctionPlateNode.Band(verges, inner.Select(p => new Vector3(p.x, socket.VergeTop, p.z)).ToList(), outer);
				kerbs.AddSpline(outer.GetRange(1, outer.Count - 2), false);
			}
			PointCloud spots = new PointCloud();
			float reach = head + socket.VergeWidth + 2.2f;
			foreach (float angle in new[] { -65f, 0f, 65f })
			{
				float a = angle * Mathf.Deg2Rad;
				spots.Add(new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * reach);
			}
			ctx.Set("Deck", new Geometry { Mesh = plate });
			ctx.Set("Verges", new Geometry { Mesh = verges });
			ctx.Set("Kerbs", new Geometry { Curves = kerbs });
			ctx.Set("Spots", new Geometry { Points = spots });
		}

		/// The edge at half a width off the way, clockwise from above: from the socket's left, in, round the head and back out
		/// to its right, always the same number of points, so a deck's and a verge's edges pair up
		private static List<Vector3> Round(TileShape shape, float half, float radius, float y)
		{
			List<Vector3> points = new List<Vector3> { new Vector3(-half, y, -shape.Apothem) };
			float from = Mathf.PI - Mathf.Asin(Mathf.Clamp01(half / radius));
			for (int i = 0; i <= Steps; i++)
			{
				float angle = -from + 2 * from * i / Steps;
				points.Add(new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius));
			}
			points.Add(new Vector3(half, y, -shape.Apothem));
			return points;
		}
	}

	/// The ramps between a bridge's raised planted edges and a strip's verge at each deck end, four of them: the world's
	/// lane bridge stands its edges a little over the deck and a strip's verge falls to the ground, and this tile-only
	/// piece settles the step without touching the bridge every other crossing shares
	[GeoNode("Tile/Verge Ramps")]
	public class VergeRampsNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Deck", TileKit.BridgeDeck);
			OutGeometry("Ramps");
		}

		public override void Run(NodeContext ctx)
		{
			Socket lane = Socket.Lane;
			float z0 = ctx.Float("Deck") / 2, z1 = z0 + TileKit.RampLength, top = lane.Surface + TileKit.DeckEdge;
			MeshData mesh = new MeshData();
			foreach (float x in new[] { -1f, 1f })
			{
				foreach (float z in new[] { -1f, 1f })
				{
					Vector3 a = new Vector3(x * lane.HalfWay, top, z * z0), b = new Vector3(x * lane.HalfWidth, top, z * z0);
					Vector3 c = new Vector3(x * lane.HalfWidth, 0, z * z1), d = new Vector3(x * lane.HalfWay, lane.VergeTop, z * z1);
					Vector3 foot = new Vector3(x * lane.HalfWidth, 0, z * z0);
					// (the cross product of a face's first edges points out: up on the top, out on the side)
					bool flip = Vector3.Cross(b - a, c - b).y < 0;
					AddFace(mesh, flip, a, b, c, d);
					AddFace(mesh, !flip, b, foot, c);
				}
			}
			ctx.Set("Ramps", new Geometry { Mesh = mesh });
		}

		private static void AddFace(MeshData mesh, bool flip, params Vector3[] points)
		{
			IEnumerable<Vector3> order = flip ? points.Reverse() : points;
			mesh.AddFace(order.Select(mesh.AddPoint).ToList());
		}
	}

	/// Where the test yard puts one tile of the kit (TileKit.YardTiles), as points with their rotation
	[GeoNode("Tile/Yard Spots")]
	public class TileYardSpotsNode : GeoNode
	{
		public override void Define()
		{
			SettingText("Tile", TileKit.Junction20.Name);
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			string tile = ctx.Setting("Tile");
			PointCloud points = new PointCloud();
			List<Vector3> rotations = new List<Vector3>();
			foreach (TileKit.Placed placed in TileKit.YardTiles.Where(p => p.Tile.Name == tile))
			{
				points.Add(placed.At);
				rotations.Add(new Vector3(0, placed.Yaw, 0));
			}
			points.Attrs.Set("rotation", rotations.ToArray());
			ctx.Set("Points", new Geometry { Points = points });
		}
	}

	/// The test yard's runs as curves, one spline a run: the lanes between the sockets, or the river's or the track's
	/// stretches out to the table's edges, on the ground, and the rails' line at the top of the ballast
	[GeoNode("Tile/Yard Runs")]
	public class TileYardRunsNode : GeoNode
	{
		public override void Define()
		{
			Setting("Runs", "Lanes", "Lanes", "River", "Track Bed", "Track");
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			string runs = ctx.Setting("Runs");
			CurveData curves = new CurveData();
			float height = runs == "Track" ? Socket.Railway.Line : 0;
			List<TileKit.YardRun> list = runs == "Lanes" ? TileKit.YardLanes() : TileKit.YardChannel(runs == "River" ? TileKit.YardTiles[1] : TileKit.YardTiles[2]);
			foreach (TileKit.YardRun run in list)
			{
				curves.AddSpline(new[] { run.From + Vector3.up * height, run.To + Vector3.up * height }, false);
			}
			ctx.Set("Curve", new Geometry { Curves = curves });
		}
	}
}
