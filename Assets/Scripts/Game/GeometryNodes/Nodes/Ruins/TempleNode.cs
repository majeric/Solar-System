using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A mountain monastery on a slope, after Tibet's, on the Ground (a mesh in the same frame; none: flat at 0), the
	/// slope falling towards +z, the front of its lowest hall at the origin: three halls stepping up the slope in
	/// tiers, whitewashed walls leaning in as they rise (the top hall red), each under a dark maroon band and a flat
	/// roof, small dark windows under maroon lintels, their feet going down to the rock below so they stand tall from
	/// downhill; the middle hall roofless and broken, a corner of the lowest hall's roof fallen in, a faded gilt
	/// pavilion on the top hall's roof; two stupas (one by the lowest hall, one by the stair's foot, its spire fallen);
	/// a long stair of even steps zig-zagging up the slope to the lowest hall's door; prayer-flag lines in faded
	/// colours strung from poles and the roofs, one fallen. Snow (0..1) lies on the roofs, the ledges and the steps.
	/// Rubble: downhill of the broken walls, in the roofless hall, along the stair. Colliders: boxes for the walls, the
	/// halls' plinths and roofs, the stair's flights and landings, the stupas and the poles.
	[GeoNode("Ruins/Mountain Temple")]
	public class TempleNode : GeoNode
	{
		public static readonly Color Whitewash = new(0.90f, 0.88f, 0.83f);
		public static readonly Color Red = new(0.58f, 0.22f, 0.18f);
		public static readonly Color Maroon = new(0.40f, 0.15f, 0.13f);
		public static readonly Color Roof = new(0.40f, 0.35f, 0.30f);
		public static readonly Color Gilt = new(0.68f, 0.57f, 0.32f);
		public static readonly Color Rock = new(0.52f, 0.50f, 0.47f);
		public static readonly Color Window = new(0.10f, 0.09f, 0.08f);
		public static readonly Color Wood = new(0.27f, 0.21f, 0.16f);
		public static readonly Color SnowWhite = new(0.93f, 0.94f, 0.97f);

		/// The prayer flags' five colours (blue, white, red, green, yellow), faded towards the cloth's grey
		private static readonly Color[] Flags =
		{
			new(0.22f, 0.40f, 0.72f), new(0.92f, 0.91f, 0.88f), new(0.75f, 0.22f, 0.18f), new(0.26f, 0.55f, 0.30f), new(0.88f, 0.75f, 0.25f),
		};

		/// The walls' thickness and lean (in for every metre up), the band's depth, how deep the feet go into the rock
		private const float Thick = 1.2f, Batter = 0.07f, Band = 1.1f, Sink = 1;
		/// The stair's width and tread, and the steepest it climbs (rise over run)
		private const float StairWide = 2.6f, Tread = 0.4f, StairSteepest = 0.65f;

		/// One hall: its footprint (x centre, z front and back, half width), its height over its floor, its walls'
		/// colour, and how it's broken
		private struct Hall
		{
			public float x, front, back, half, high;
			public Color wall;
			public bool roofless, cornerFallen;
		}

		public override void Define()
		{
			InGeometry("Ground");
			InFloat("Snow", 0.6f);
			InInt("Seed");
			InBool("Colliders", true);
			OutGeometry("Mesh");
			OutGeometry("Rubble");
		}

		public override void Run(NodeContext ctx)
		{
			float snow = Mathf.Clamp01(ctx.Float("Snow"));
			int seed = ctx.Int("Seed");
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			RuinWriter w = new RuinWriter(ctx.Bool("Colliders"));
			PointCloud rubble = new PointCloud();
			int draw = 0;
			float R(float a, float b) => GeoRandom.Range(draw++, seed, a, b, 111);
			bool Chance(float p) => R(0, 1) < p;
			float Ground(float x, float z) => ground.Height(new Vector2(x, z), 0);
			// A ledge's top: snowed on, or lichened where it's less cold
			Color Cap(Color under) => Color.Lerp(Color.Lerp(under, RuinWallNode.Lichen, 0.35f), SnowWhite, snow * R(0.7f, 1));

			Hall[] halls =
			{
				new() { x = R(-1.5f, 1.5f), front = 0, back = -12, half = 14, high = 9, wall = Whitewash, cornerFallen = true },
				new() { x = R(-2, 2), front = -15, back = -27, half = 11, high = 10, wall = Whitewash, roofless = true },
				new() { x = R(-2, 2), front = -30, back = -40, half = 7.5f, high = 11, wall = Red },
			};
			float[] floor = new float[halls.Length];
			for (int i = 0; i < halls.Length; i++)
			{
				floor[i] = BuildHall(w, rubble, halls[i], i, Ground, Cap, seed, ref draw);
			}

			// ---- the gilt pavilion on the top hall's roof
			{
				Hall top = halls[2];
				float y = floor[2] + top.high + 0.4f;
				float cz = (top.front + top.back) / 2;
				w.Block(new Vector3(top.x - 2.2f, y, cz - 2.2f), new Vector3(top.x + 2.2f, y + 2.6f, cz + 2.2f), Red, Maroon);
				Vector3 apex = new Vector3(top.x, y + 4.6f, cz);
				Vector3[] eaves =
				{
					new(top.x - 3, y + 2.6f, cz - 3), new(top.x + 3, y + 2.6f, cz - 3), new(top.x + 3, y + 2.6f, cz + 3), new(top.x - 3, y + 2.6f, cz + 3),
				};
				for (int k = 0; k < 4; k++)
				{
					Vector3 a = eaves[k], b = eaves[(k + 1) % 4];
					Color roofColour = Color.Lerp(Gilt, Color.Lerp(Gilt, RuinWallNode.Lichen, 0.4f), R(0, 1));
					w.Polygon(new[] { a, b, apex }, (a + b) / 2 - new Vector3(top.x, y, cz), Color.Lerp(roofColour, SnowWhite, snow * 0.5f));
					w.Polygon(new[] { a, b, new Vector3(top.x, y + 2.6f, cz) }, Vector3.down, Maroon);
				}
				w.Block(apex - new Vector3(0.15f, 0, 0.15f), apex + new Vector3(0.15f, 1.1f, 0.15f), Gilt, Gilt);
				w.Collide("Pavilion", new Vector3(top.x - 2.2f, y, cz - 2.2f), new Vector3(top.x + 2.2f, y + 2.6f, cz + 2.2f));
			}

			// ---- the stair: switchbacks from below up to the lowest hall's door
			float doorY = floor[0];
			Vector2 door = new Vector2(halls[0].x, 1.2f);
			List<Vector2> path = new List<Vector2> { new(-12, 84), new(13, 66), new(-13, 48), new(13, 30), new(-10, 14), new(door.x + 6, 5), new(door.x, 4) };
			path.Add(door);
			for (int k = 1; k < path.Count - 2; k++)
			{
				path[k] += new Vector2(R(-3, 3), R(-2, 2));
			}
			// Heights along it: never below the ground, never falling, never steeper than StairSteepest, arriving at the door
			List<float> length = new List<float> { 0 };
			for (int k = 1; k < path.Count; k++)
			{
				length.Add(length[k - 1] + (path[k] - path[k - 1]).magnitude);
			}
			float total = length[path.Count - 1];
			const float Section = 3.5f;
			List<(Vector2 p, float s, bool corner)> marks = new List<(Vector2 p, float s, bool corner)>();
			for (int k = 0; k + 1 < path.Count; k++)
			{
				float leg = length[k + 1] - length[k];
				int sections = Mathf.Max(1, Mathf.CeilToInt(leg / Section));
				for (int q = 0; q < sections; q++)
				{
					marks.Add((Vector2.Lerp(path[k], path[k + 1], q / (float)sections), length[k] + leg * q / sections, q == 0));
				}
			}
			marks.Add((path[path.Count - 1], total, true));
			float[] h = new float[marks.Count];
			float lowest = float.MinValue;
			for (int k = 0; k < marks.Count; k++)
			{
				Vector2 p = marks[k].p;
				Vector2 side = k + 1 < marks.Count ? (marks[k + 1].p - p).normalized : Vector2.up;
				Vector2 across = new Vector2(side.y, -side.x) * (StairWide / 2);
				float g = Mathf.Max(Ground(p.x, p.y), Mathf.Max(Ground(p.x + across.x, p.y + across.y), Ground(p.x - across.x, p.y - across.y)));
				lowest = Mathf.Max(lowest, g + 0.2f);
				h[k] = Mathf.Max(lowest, doorY - StairSteepest * (total - marks[k].s));
			}
			h[marks.Count - 1] = doorY;
			Color stairStone = Color.Lerp(Rock, Whitewash, 0.25f);
			for (int k = 0; k + 1 < marks.Count; k++)
			{
				Vector2 a = marks[k].p, b = marks[k + 1].p;
				RuinParts.Flight(w, $"Stair flight {k + 1}", new Vector3(a.x, h[k], a.y), new Vector3(b.x, h[k + 1], b.y), StairWide, Tread, Ground, stairStone, Cap(stairStone), false);
				// A landing at each turn, to look at: the flights' own slopes meet there to walk on (a landing's box stood
				// proud of the flight arriving at it and stopped the astronaut)
				if (marks[k].corner && k > 0)
				{
					Vector3 min = new Vector3(a.x - StairWide * 0.55f, Ground(a.x, a.y) - 1, a.y - StairWide * 0.55f);
					Vector3 max = new Vector3(a.x + StairWide * 0.55f, h[k] - 0.03f, a.y + StairWide * 0.55f);
					min.y = Mathf.Min(min.y, h[k] - 1);
					w.Block(min, max, stairStone, Cap(stairStone));
				}
				// Its downhill edge crumbled here and there
				if (Chance(0.12f))
				{
					Vector2 at = Vector2.Lerp(a, b, R(0, 1)) + new Vector2(0, R(2, 6));
					rubble.Add(new Vector3(at.x, Ground(at.x, at.y), at.y));
				}
			}
			// The door's landing before the hall, at its floor
			{
				Vector3 min = new Vector3(door.x - 2.5f, Ground(door.x, 3) - 1, 0.2f), max = new Vector3(door.x + 2.5f, doorY, 4.5f);
				w.Block(min, max, stairStone, Cap(stairStone));
				w.Collide("Door landing", min, max);
			}

			// ---- the stupas: one beside the lowest hall, one by the stair's foot (its spire fallen)
			Vector2 stupaHall = new Vector2(halls[0].x + (Chance(0.5f) ? 1 : -1) * (halls[0].half + 7), -5);
			Stupa(w, rubble, "Stupa 1", stupaHall, Ground, Cap, false, seed, ref draw);
			Vector2 foot = path[0] + new Vector2(5, 3);
			Stupa(w, rubble, "Stupa 2", foot, Ground, Cap, true, seed, ref draw);

			// ---- prayer flags: lines from the top hall's front corners and between poles across the slope
			Vector3 Pole(string name, Vector2 at, float high)
			{
				float g = Ground(at.x, at.y);
				w.Beam(new Vector3(at.x, g - 0.5f, at.y), new Vector3(at.x, g + high, at.y), 0.16f, Wood, name);
				return new Vector3(at.x, g + high - 0.2f, at.y);
			}
			Hall upper = halls[2];
			float upperRoof = floor[2] + upper.high;
			Vector3 cornerL = new Vector3(upper.x - upper.half, upperRoof + 0.3f, upper.front), cornerR = new Vector3(upper.x + upper.half, upperRoof + 0.3f, upper.front);
			Vector3 poleL = Pole("Flag pole 1", new Vector2(halls[0].x - halls[0].half - 4, -14), 7.5f);
			Vector3 poleR = Pole("Flag pole 2", new Vector2(halls[0].x + halls[0].half + 4, -14), 7.5f);
			Vector3 poleA = Pole("Flag pole 3", new Vector2(-24, 22), 6.5f);
			Vector3 poleB = Pole("Flag pole 4", new Vector2(22, 34), 6.5f);
			FlagLine(w, cornerL, poleL, seed, ref draw);
			FlagLine(w, cornerR, poleR, seed, ref draw);
			FlagLine(w, poleL, new Vector3(stupaHall.x, Ground(stupaHall.x, stupaHall.y) + 8, stupaHall.y), seed, ref draw);
			FlagLine(w, poleA, poleB, seed, ref draw);
			// The fallen line: from a pole's top down to the ground
			Vector3 fallen = Pole("Flag pole 5", new Vector2(-20, 58), 6);
			Vector2 end = new Vector2(-6, 63);
			FlagLine(w, fallen, new Vector3(end.x, Ground(end.x, end.y) + 0.3f, end.y), seed, ref draw);

			ctx.Set("Mesh", w.Geometry());
			ctx.Set("Rubble", new Geometry { Points = rubble });
		}

		/// A hall: its plinth up to its floor (the highest ground under it), its walls in pieces leaning in, under the
		/// band, windows in rows, the door at the front's middle (the lowest hall), the roof (or not); returns its floor
		private static float BuildHall(RuinWriter w, PointCloud rubble, Hall hall, int index, System.Func<float, float, float> ground, System.Func<Color, Color> cap, int seed,
			ref int draw)
		{
			int id = draw;
			float R(float a, float b) => GeoRandom.Range(id++, seed, a, b, 113);
			string name = $"Hall {index + 1}";
			float x0 = hall.x - hall.half, x1 = hall.x + hall.half;
			float floorY = float.MinValue, low = float.MaxValue;
			for (int j = 0; j <= 4; j++)
			{
				for (int i = 0; i <= 4; i++)
				{
					float g = ground(Mathf.Lerp(x0, x1, i / 4f), Mathf.Lerp(hall.back, hall.front, j / 4f));
					floorY = Mathf.Max(floorY, g);
					low = Mathf.Min(low, g);
				}
			}
			floorY += 0.3f;
			float foot = low - Sink;
			float topY = floorY + hall.high;

			// The plinth: rock and rubble fill up to the floor, inside the walls
			Vector3 pMin = new Vector3(x0 + Thick * 0.5f, foot, hall.back + Thick * 0.5f), pMax = new Vector3(x1 - Thick * 0.5f, floorY, hall.front - Thick * 0.5f);
			w.Block(pMin, pMax, Rock, Color.Lerp(Rock, RuinWallNode.Lichen, 0.3f));
			w.Collide($"{name} floor", pMin, pMax);

			Vector2 centre = new Vector2(hall.x, (hall.front + hall.back) / 2);
			Vector2[] corners = { new(x0, hall.back), new(x1, hall.back), new(x1, hall.front), new(x0, hall.front) };
			// Which side breaks (the roofless hall's): one of the long sides or the front
			int brokenSide = hall.roofless ? (R(0, 1) < 0.5f ? 1 : 2) : -1;
			for (int side = 0; side < 4; side++)
			{
				Vector2 a = corners[side], b = corners[(side + 1) % 4];
				Vector2 dir = (b - a).normalized;
				Vector2 outward = new Vector2(dir.y, -dir.x);
				if (Vector2.Dot(outward, (a + b) / 2 - centre) < 0)
				{
					outward = -outward;
				}
				a += -outward * (Thick / 2) - dir * (Thick / 2);
				b += -outward * (Thick / 2) + dir * (Thick / 2);
				float length = (b - a).magnitude;
				int pieces = Mathf.Max(3, Mathf.RoundToInt(length / 3));
				if (side == 2 && index == 0 && pieces % 2 == 0)
				{
					pieces++;
				}
				bool front = side == 2;
				for (int p = 0; p < pieces; p++)
				{
					float t0 = p / (float)pieces, t1 = (p + 1) / (float)pieces;
					Vector2 p0 = Vector2.Lerp(a, b, t0), p1 = Vector2.Lerp(a, b, t1);
					Vector2 mid = (p0 + p1) / 2;
					Vector2 o0 = p0 + outward * Thick, o1 = p1 + outward * Thick;
					float pieceFoot = Mathf.Min(Mathf.Min(ground(o0.x, o0.y), ground(o1.x, o1.y)), floorY) - Sink;
					bool broken = side == brokenSide && p > 0 && p < pieces - 1 && R(0, 1) < 0.7f
					              || hall.roofless && R(0, 1) < 0.2f
					              || hall.cornerFallen && side == 1 && p == 0;
					float top = broken ? floorY + hall.high * R(0.15f, 0.6f) : topY;
					bool door = index == 0 && front && p == pieces / 2;
					Color wall = RuinWriter.Shade(hall.wall, R(0.95f, 1.03f));
					float r = R(0, 1);
					if (door)
					{
						// The doorway: open from the floor to its lintel, dark inside
						RuinParts.Piece(w, p0, p1, outward, Thick, floorY + 3.2f, broken ? top : top - Band, Batter, foot, wall, r, cap(wall));
						RuinParts.PieceCollider(w, $"{name} wall {side + 1}.{p + 1}", p0, p1, Thick, floorY + 3.2f, top);
						RuinParts.Piece(w, p0, p1, outward, Thick, pieceFoot, floorY, Batter, foot, wall, r, cap(wall));
						RuinParts.PieceCollider(w, $"{name} wall {side + 1}.{p + 1} sill", p0, p1, Thick, pieceFoot, floorY);
						Vector3 o = new Vector3(outward.x, 0, outward.y) * (Thick / 2);
						float y = floorY + 3.19f;
						w.Polygon(new[] { new Vector3(p0.x, y, p0.y) + o, new Vector3(p1.x, y, p1.y) + o, new Vector3(p1.x, y, p1.y) - o, new Vector3(p0.x, y, p0.y) - o }, Vector3.down, Window);
					}
					else
					{
						RuinParts.Piece(w, p0, p1, outward, Thick, pieceFoot, broken ? top : top - Band, Batter, foot, wall, r, cap(wall));
						RuinParts.PieceCollider(w, $"{name} wall {side + 1}.{p + 1}", p0, p1, Thick, pieceFoot, top);
					}
					// The band under the roof's edge: maroon, a little proud of the wall
					if (!broken)
					{
						float lean = (top - Band - foot) * Batter;
						Vector2 b0 = p0 - outward * (lean - 0.15f) * 0.5f, b1 = p1 - outward * (lean - 0.15f) * 0.5f;
						RuinParts.Piece(w, b0, b1, outward, Thick + 0.15f - lean, top - Band, top, 0, 0, RuinWriter.Shade(Maroon, R(0.9f, 1.1f)), r, cap(Maroon));
					}
					else
					{
						for (int q = 0; q < 3; q++)
						{
							Vector2 at = mid + outward * R(2, 14) + dir * R(-1.5f, 1.5f);
							rubble.Add(new Vector3(at.x, ground(at.x, at.y), at.y));
						}
					}
					// Windows in rows on the outer faces (none on the back, into the slope), every other piece
					if (side != 0 && !door && p % 2 == 1)
					{
						for (float y = floorY + 2.2f; y + 1.4f < (broken ? top : top - Band) - 0.6f; y += 3.4f)
						{
							float off = Thick / 2 - (y - foot) * Batter + 0.04f;
							Vector2 m = mid + outward * off;
							Vector3 n = new Vector3(outward.x, 0, outward.y);
							Vector3 along = new Vector3(dir.x, 0, dir.y);
							Vector3 at = new Vector3(m.x, y, m.y);
							w.Polygon(new[] { at - along * 0.55f, at + along * 0.55f, at + along * 0.42f + Vector3.up * 1.3f, at - along * 0.42f + Vector3.up * 1.3f }, n, Window);
							Vector3 lintel = at + Vector3.up * 1.42f + n * 0.12f;
							w.Box(lintel, along, Vector3.up, new Vector3(0.75f, 0.12f, 0.18f), Maroon, cap(Maroon));
						}
					}
				}
			}

			// The roof: in four slabs, all but the fallen corner's; none on the roofless hall but a beam or two
			if (!hall.roofless)
			{
				for (int q = 0; q < 4; q++)
				{
					bool left = q % 2 == 0, back = q < 2;
					if (hall.cornerFallen && !back && !left)
					{
						continue;
					}
					float xa = left ? x0 + 0.3f : hall.x, xb = left ? hall.x : x1 - 0.3f, za = back ? hall.back + 0.3f : centre.y, zb = back ? centre.y : hall.front - 0.3f;
					Vector3 min = new Vector3(xa, topY - 0.5f, za), max = new Vector3(xb, topY + 0.25f, zb);
					w.Block(min, max, Roof, cap(Roof));
					w.Collide($"{name} roof {q + 1}", min, max);
					w.Polygon(new[] { new Vector3(xa, topY - 0.51f, za), new Vector3(xb, topY - 0.51f, za), new Vector3(xb, topY - 0.51f, zb), new Vector3(xa, topY - 0.51f, zb) }, Vector3.down,
						Window);
				}
				// The banners at the roof's corners: dark drums on poles, gilt tops
				foreach (Vector2 c in corners)
				{
					Vector2 at = Vector2.MoveTowards(c, centre, 1);
					w.Block(new Vector3(at.x - 0.3f, topY + 0.25f, at.y - 0.3f), new Vector3(at.x + 0.3f, topY + 1.8f, at.y + 0.3f), new Color(0.13f, 0.12f, 0.12f),
						Gilt);
				}
			}
			else
			{
				float y = topY - 0.6f;
				w.Beam(new Vector3(x0 + 1, y, centre.y + R(-3, 3)), new Vector3(x1 - 1, y - R(0.5f, 2.5f), centre.y + R(-3, 3)), 0.3f, Wood);
				for (int q = 0; q < 6; q++)
				{
					rubble.Add(new Vector3(R(x0 + 2, x1 - 2), floorY, R(hall.back + 2, hall.front - 2)));
				}
			}
			draw = id;
			return floorY;
		}

		/// A stupa: three square steps, the dome, the box over it, the spire of rings and its gilt finial; fallen, the
		/// dome broken and the spire lying beside
		private static void Stupa(RuinWriter w, PointCloud rubble, string name, Vector2 at, System.Func<float, float, float> ground, System.Func<Color, Color> cap, bool fallen,
			int seed, ref int draw)
		{
			int id = draw;
			float R(float a, float b) => GeoRandom.Range(id++, seed, a, b, 117);
			float g = Mathf.Min(Mathf.Min(ground(at.x - 2.5f, at.y - 2.5f), ground(at.x + 2.5f, at.y - 2.5f)), Mathf.Min(ground(at.x - 2.5f, at.y + 2.5f), ground(at.x + 2.5f, at.y + 2.5f)));
			float hi = Mathf.Max(Mathf.Max(ground(at.x - 2.5f, at.y - 2.5f), ground(at.x + 2.5f, at.y - 2.5f)), Mathf.Max(ground(at.x - 2.5f, at.y + 2.5f), ground(at.x + 2.5f, at.y + 2.5f)));
			float y = hi + 0.2f;
			float[] steps = { 2.6f, 2.1f, 1.7f };
			for (int k = 0; k < steps.Length; k++)
			{
				float s = steps[k];
				Vector3 min = new Vector3(at.x - s, k == 0 ? g - 0.8f : y - 0.01f, at.y - s), max = new Vector3(at.x + s, y + 0.7f, at.y + s);
				w.Block(min, max, RuinWriter.Shade(Whitewash, R(0.94f, 1.02f)), cap(Whitewash));
				y += 0.7f;
			}
			w.Collide($"{name} base", new Vector3(at.x - steps[0], g - 0.8f, at.y - steps[0]), new Vector3(at.x + steps[0], y, at.y + steps[0]));
			// The dome: an eight-sided bulb, widest a third of the way up
			float[] radii = { 1.25f, 1.55f, 1.6f, 1.45f, 1.05f, 0.55f };
			float[] heights = { 0, 0.45f, 0.9f, 1.4f, 1.85f, 2.1f };
			int rings = fallen ? 3 : radii.Length;
			for (int k = 0; k + 1 < rings; k++)
			{
				Frustum(w, at, y + heights[k], y + heights[k + 1], radii[k], radii[k + 1], Whitewash, k + 2 == rings ? cap(Whitewash) : Whitewash);
			}
			float top = y + heights[rings - 1];
			w.Collide($"{name} dome", new Vector3(at.x - 1.3f, y, at.y - 1.3f), new Vector3(at.x + 1.3f, top, at.y + 1.3f));
			if (fallen)
			{
				// The spire on the ground beside, broken in two
				float a = R(0, 2 * Mathf.PI);
				Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
				Vector3 s0 = new Vector3(at.x, 0, at.y) + dir * 3.2f;
				s0.y = ground(s0.x, s0.z) + 0.35f;
				Vector3 s1 = s0 + dir * 2.4f;
				s1.y = ground(s1.x, s1.z) + 0.3f;
				w.Beam(s0, s1, 0.6f, Gilt, $"{name} spire");
				rubble.Add(new Vector3(at.x, top, at.y));
				draw = id;
				return;
			}
			// The box over the dome, the spire's thirteen rings tapering, the parasol and the finial
			w.Block(new Vector3(at.x - 0.6f, top, at.y - 0.6f), new Vector3(at.x + 0.6f, top + 0.6f, at.y + 0.6f), Whitewash, cap(Whitewash));
			float sy = top + 0.6f;
			for (int k = 0; k < 4; k++)
			{
				float r0 = Mathf.Lerp(0.5f, 0.18f, k / 4f), r1 = Mathf.Lerp(0.5f, 0.18f, (k + 1) / 4f);
				Frustum(w, at, sy + k * 0.7f, sy + (k + 1) * 0.7f, r0, r1, k % 2 == 0 ? Gilt : RuinWriter.Shade(Gilt, 0.8f), Gilt);
			}
			float tip = sy + 2.8f;
			Frustum(w, at, tip, tip + 0.15f, 0.55f, 0.5f, Gilt, cap(Gilt));
			Frustum(w, at, tip + 0.15f, tip + 0.8f, 0.12f, 0.02f, Gilt, Gilt);
			draw = id;
		}

		/// An eight-sided frustum on the plan point at, from y0 (radius r0) to y1 (r1), its top in the cap colour
		private static void Frustum(RuinWriter w, Vector2 at, float y0, float y1, float r0, float r1, Color side, Color top)
		{
			const int Sides = 8;
			List<Vector3> lid = new List<Vector3>();
			for (int k = 0; k < Sides; k++)
			{
				float a0 = (k + 0.5f) * 2 * Mathf.PI / Sides, a1 = (k + 1.5f) * 2 * Mathf.PI / Sides;
				Vector3 P(float a, float r, float y) => new(at.x + Mathf.Cos(a) * r, y, at.y + Mathf.Sin(a) * r);
				Vector3 mid = P((a0 + a1) / 2, 1, 0) - new Vector3(at.x, 0, at.y);
				w.Polygon(new[] { P(a0, r0, y0), P(a1, r0, y0), P(a1, r1, y1), P(a0, r1, y1) }, new Vector3(mid.x, (r0 - r1) / Mathf.Max(0.01f, y1 - y0), mid.z), side);
				lid.Add(P(a0, r1, y1));
			}
			if (r1 > 0.05f)
			{
				w.Polygon(lid, Vector3.up, top);
			}
		}

		/// A line of prayer flags from a to b, sagging, a flag every 0.55 m in the five colours in turn, faded, both
		/// faces, each blown a little aside
		private static void FlagLine(RuinWriter w, Vector3 a, Vector3 b, int seed, ref int draw)
		{
			int id = draw;
			float R(float lo, float hi) => GeoRandom.Range(id++, seed, lo, hi, 119);
			float length = (b - a).magnitude;
			float sag = 0.07f * length;
			Vector3 P(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4 * t * (1 - t));
			const int Segments = 8;
			for (int k = 0; k < Segments; k++)
			{
				w.Beam(P(k / (float)Segments), P((k + 1) / (float)Segments), 0.03f, Wood);
			}
			Vector3 along = new Vector3(b.x - a.x, 0, b.z - a.z).normalized;
			Vector3 across = new Vector3(along.z, 0, -along.x);
			int flags = Mathf.FloorToInt(length / 0.55f);
			for (int f = 1; f < flags; f++)
			{
				float t = f / (float)flags;
				Vector3 top = P(t);
				Color colour = Color.Lerp(Flags[f % Flags.Length], new Color(0.84f, 0.83f, 0.79f), R(0.25f, 0.5f));
				Vector3 blow = across * R(0.05f, 0.2f);
				Vector3[] q =
				{
					top - along * 0.17f, top + along * 0.17f, top + along * 0.17f + Vector3.down * 0.42f + blow, top - along * 0.17f + Vector3.down * 0.42f + blow,
				};
				Vector3 n = Vector3.Cross(q[1] - q[0], q[3] - q[0]);
				w.Polygon(q, n, colour, RuinWriter.Plain);
				w.Polygon(q, -n, RuinWriter.Shade(colour, 0.9f), RuinWriter.Plain);
			}
			draw = id;
		}
	}
}
