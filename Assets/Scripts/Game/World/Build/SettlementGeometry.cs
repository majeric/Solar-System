using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// A settlement's own frame in the planet's space: the plan's local metres (x east, y north, LocalFrame) to
	/// directions and to points in the settlement root's space, on the ground the fine patch has. Read-only once made,
	/// so worker threads can share it.
	public sealed class SettlementFrame
	{
		public readonly Vector3 O, E, N;
		/// The plan's radius (its map's scale) and the body's (where the ground's radii are measured)
		public readonly float PlanRadius;
		/// The root's position in the body's space: everything built is relative to it
		public readonly Vector3 Root;
		/// The ground's radius (m from the planet's centre) at a plan point
		public readonly Func<float, float, float> Ground;

		public SettlementFrame(Vector3 origin, float planRadius, Vector3 root, Func<float, float, float> ground)
		{
			O = origin.normalized;
			E = new Vector3(-O.z, 0, O.x).normalized;
			N = new Vector3(E.y * O.z - E.z * O.y, E.z * O.x - E.x * O.z, E.x * O.y - E.y * O.x);
			PlanRadius = planRadius;
			Root = root;
			Ground = ground;
		}

		public Vector3 Direction(float x, float y) => (O + E * (x / PlanRadius) + N * (y / PlanRadius)).normalized;

		/// A plan point at a height above the ground, in the root's space
		public Vector3 OnGround(float x, float y, float lift) => Direction(x, y) * (Ground(x, y) + lift) - Root;

		/// A plan point at a radius from the planet's centre, in the root's space
		public Vector3 AtRadius(float x, float y, float radius) => Direction(x, y) * radius - Root;

		/// The ground's up at a plan point
		public Vector3 Up(float x, float y) => Direction(x, y);

		/// East and north on the ground at a plan point (unit, in the root's space)
		public Vector3 East(float x, float y) => (Direction(x + 1, y) - Direction(x - 1, y)).normalized;

		public Vector3 North(float x, float y) => (Direction(x, y + 1) - Direction(x, y - 1)).normalized;
	}

	/// A box collider to make: centre, rotation and size in the root's space, and its name
	public readonly struct BoxSpec
	{
		public readonly string Name;
		public readonly Vector3 Centre, Size;
		public readonly Quaternion Rotation;

		public BoxSpec(string name, Vector3 centre, Quaternion rotation, Vector3 size)
		{
			Name = name;
			Centre = centre;
			Rotation = rotation;
			Size = size;
		}
	}

	/// The paths and the blocks' surfaces of one settlement as meshes, by group ("Paths/Walkways",
	/// "Surfaces/Gardens"), made on a worker from the plan and the ground: strips draped on the ground with a skirt
	/// down into it, sky trams raised on columns with cyan rails, bridges as decks between their banks, the railway's
	/// ballast and rails, a river's water and quays.
	public static class SettlementGeometry
	{
		public static readonly Color Walk = new(0.86f, 0.84f, 0.78f);
		public static readonly Color Cycle = new(0.66f, 0.30f, 0.25f);
		public static readonly Color Road = new(0.44f, 0.45f, 0.47f);
		public static readonly Color Track = new(0.62f, 0.55f, 0.44f);
		public static readonly Color Lane = new(0.80f, 0.78f, 0.70f);
		public static readonly Color Steps = new(0.74f, 0.72f, 0.67f);
		public static readonly Color White = new(0.95f, 0.95f, 0.94f);
		public static readonly Color Cyan = new(0.22f, 0.82f, 0.88f);
		public static readonly Color Ballast = new(0.50f, 0.47f, 0.43f);
		public static readonly Color Steel = new(0.56f, 0.57f, 0.60f);
		public static readonly Color Water = new(0.16f, 0.33f, 0.46f);
		public static readonly Color Quay = new(0.70f, 0.68f, 0.62f);

		/// Heights above the ground per kind, so crossing strips never share a depth
		private static float Lift(PathKind kind) => kind switch
		{
			PathKind.Rail => 0.3f,
			PathKind.Road => 0.34f,
			PathKind.EdgeLane => 0.36f,
			PathKind.Track => 0.36f,
			PathKind.Cycle => 0.4f,
			_ => 0.42f,
		};

		public static string GroupOf(PathKind kind, int flags)
		{
			if ((flags & 4) != 0 || kind == PathKind.SkyTram)
			{
				return "Paths/Sky Tram";
			}

			if ((flags & 1) != 0)
			{
				return "Paths/Bridges";
			}

			if ((flags & 2) != 0)
			{
				return "Paths/Steps";
			}

			return kind switch
			{
				PathKind.Walkway => "Paths/Walkways",
				PathKind.Cycle => "Paths/Cycle Lanes",
				PathKind.Road => "Paths/Roads",
				PathKind.Track => "Paths/Tracks",
				PathKind.EdgeLane => "Paths/Edge Lanes",
				PathKind.Rail => "Paths/Railway",
				PathKind.River => "Paths/River",
				PathKind.Canal => "Paths/Canals",
				_ => "Paths/Other",
			};
		}

		private static Color ColourOf(PathKind kind, int flags)
		{
			if ((flags & 2) != 0)
			{
				return Steps;
			}

			return kind switch
			{
				PathKind.Cycle => Cycle,
				PathKind.Road => Road,
				PathKind.Track => Track,
				PathKind.EdgeLane => Lane,
				_ => Walk,
			};
		}

		public static Color SurfaceColour(BlockClass cls) => cls switch
		{
			BlockClass.Garden => new Color(0.40f, 0.57f, 0.29f),
			BlockClass.Green => new Color(0.36f, 0.58f, 0.30f),
			BlockClass.Verge => new Color(0.45f, 0.60f, 0.34f),
			BlockClass.Plaza => new Color(0.83f, 0.81f, 0.75f),
			BlockClass.Station => new Color(0.79f, 0.78f, 0.74f),
			BlockClass.Pad => new Color(0.74f, 0.73f, 0.70f),
			BlockClass.Water => Water,
			_ => new Color(0.47f, 0.60f, 0.35f),
		};

		public static string SurfaceGroup(BlockClass cls) => cls switch
		{
			BlockClass.Garden => "Surfaces/Gardens",
			BlockClass.Green => "Surfaces/Greens",
			BlockClass.Verge => "Surfaces/Verges",
			BlockClass.Plaza => "Surfaces/Plazas",
			BlockClass.Station => "Surfaces/Station Forecourt",
			BlockClass.Pad => "Surfaces/Pad Apron",
			BlockClass.Water => "Surfaces/Water",
			_ => "Surfaces/Yards",
		};

		/// Every path and surface of a layout; skip says which blocks to leave alone (the elevator's site)
		public static Dictionary<string, MeshBuf> Build(PlanLayout layout, SettlementFrame f, Func<int, bool> skipBlock, List<BoxSpec> boxes,
			Func<int, float[]> riverLevels)
		{
			Dictionary<string, MeshBuf> groups = new Dictionary<string, MeshBuf>();
			MeshBuf Group(string name)
			{
				if (!groups.TryGetValue(name, out MeshBuf m))
				{
					groups[name] = m = new MeshBuf();
				}

				return m;
			}

			for (int b = 0; b < layout.blocks.Length; b++)
			{
				PlanBlock block = layout.blocks[b];
				if (skipBlock(b) || block.pts == null || block.pts.Length < 6)
				{
					continue;
				}

				BlockClass cls = (BlockClass)block.cls;
				Surface(Group(SurfaceGroup(cls)), block.pts, f, 0.25f, SurfaceColour(cls), 3f);
			}

			for (int p = 0; p < layout.paths.Length; p++)
			{
				PlanPath path = layout.paths[p];
				if (path.pts == null || path.pts.Length < 4)
				{
					continue;
				}

				PathKind kind = (PathKind)path.kind;
				string group = GroupOf(kind, path.flags);
				List<Vector2> line = Densify(path.pts, 3);
				if ((path.flags & 4) != 0 || kind == PathKind.SkyTram)
				{
					SkyTram(Group(group), line, path.width, f, boxes, p);
				}
				else if ((path.flags & 1) != 0)
				{
					Bridge(Group(group), line, path.width, f, boxes, p, ColourOf(kind, path.flags));
				}
				else if (kind == PathKind.Rail)
				{
					Railway(Group(group), line, path.width, f);
				}
				else if (kind == PathKind.River || kind == PathKind.Canal)
				{
					River(Group(group), line, path.width, f, riverLevels(p));
				}
				else
				{
					Strip(Group(group), line, path.width, f, Lift(kind), ColourOf(kind, path.flags), 0.5f);
				}
			}

			return groups;
		}

		/// A polyline (flattened x, y) with points no more than spacing apart
		public static List<Vector2> Densify(float[] pts, float spacing)
		{
			List<Vector2> dense = new List<Vector2> { new Vector2(pts[0], pts[1]) };
			for (int i = 2; i + 1 < pts.Length; i += 2)
			{
				Vector2 a = new Vector2(pts[i - 2], pts[i - 1]);
				Vector2 b = new Vector2(pts[i], pts[i + 1]);
				int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / spacing));
				for (int s = 1; s <= steps; s++)
				{
					dense.Add(Vector2.Lerp(a, b, s / (float)steps));
				}
			}

			return dense;
		}

		/// The unit sideways (left) direction of a line at a point, mitred at its joints
		private static Vector2 Side(List<Vector2> line, int i)
		{
			Vector2 a = line[Mathf.Max(0, i - 1)];
			Vector2 b = line[Mathf.Min(line.Count - 1, i + 1)];
			Vector2 d = (b - a).normalized;
			return new Vector2(-d.y, d.x);
		}

		/// A strip draped on the ground, its two edges at the ground under each, with a skirt down into the ground
		public static void Strip(MeshBuf m, List<Vector2> line, float width, SettlementFrame f, float lift, Color colour, float skirt)
		{
			float half = width * 0.5f;
			Vector3[] l = new Vector3[line.Count], r = new Vector3[line.Count];
			for (int i = 0; i < line.Count; i++)
			{
				Vector2 s = Side(line, i) * half;
				Vector2 pl = line[i] + s, pr = line[i] - s;
				l[i] = f.OnGround(pl.x, pl.y, lift);
				r[i] = f.OnGround(pr.x, pr.y, lift);
			}

			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vector3 up = f.Up(line[i].x, line[i].y);
				m.Quad(l[i], l[i + 1], r[i + 1], r[i], colour, up);
				Vector3 side = Vector3.Cross(up, r[i + 1] - r[i]).normalized;
				Vector3 drop = up * (lift + skirt);
				m.Quad(l[i], l[i + 1], l[i + 1] - drop, l[i] - drop, colour, -side);
				m.Quad(r[i], r[i + 1], r[i + 1] - drop, r[i] - drop, colour, side);
			}
		}

		/// A convex polygon draped on the ground: fanned from its centre and split until no edge is longer than size
		public static void Surface(MeshBuf m, float[] pts, SettlementFrame f, float lift, Color colour, float size)
		{
			int n = pts.Length / 2;
			Vector2 c = Vector2.zero;
			for (int i = 0; i < n; i++)
			{
				c += new Vector2(pts[2 * i], pts[2 * i + 1]);
			}

			c /= n;
			for (int i = 0; i < n; i++)
			{
				Vector2 a = new Vector2(pts[2 * i], pts[2 * i + 1]);
				int j = (i + 1) % n;
				Vector2 b = new Vector2(pts[2 * j], pts[2 * j + 1]);
				Split(m, c, a, b, f, lift, colour, size, 0);
			}
		}

		private static void Split(MeshBuf m, Vector2 a, Vector2 b, Vector2 c, SettlementFrame f, float lift, Color colour, float size, int depth)
		{
			float ab = (a - b).sqrMagnitude, bc = (b - c).sqrMagnitude, ca = (c - a).sqrMagnitude;
			float most = Mathf.Max(ab, Mathf.Max(bc, ca));
			if (most > size * size && depth < 14)
			{
				// Split the longest edge at its middle
				if (most == ab)
				{
					Vector2 mid = (a + b) * 0.5f;
					Split(m, a, mid, c, f, lift, colour, size, depth + 1);
					Split(m, mid, b, c, f, lift, colour, size, depth + 1);
				}
				else if (most == bc)
				{
					Vector2 mid = (b + c) * 0.5f;
					Split(m, a, b, mid, f, lift, colour, size, depth + 1);
					Split(m, a, mid, c, f, lift, colour, size, depth + 1);
				}
				else
				{
					Vector2 mid = (c + a) * 0.5f;
					Split(m, a, b, mid, f, lift, colour, size, depth + 1);
					Split(m, mid, b, c, f, lift, colour, size, depth + 1);
				}

				return;
			}

			if (most < 1e-4f)
			{
				return;
			}

			m.Tri(f.OnGround(a.x, a.y, lift), f.OnGround(b.x, b.y, lift), f.OnGround(c.x, c.y, lift), colour, f.Up(a.x, a.y));
		}

		/// A sky tram: a white deck 7.5 m up on columns, cyan rails along both edges
		private static void SkyTram(MeshBuf m, List<Vector2> line, float width, SettlementFrame f, List<BoxSpec> boxes, int index)
		{
			const float rise = 7.5f, thick = 0.5f, column = 18f;
			int n = line.Count;
			float[] radius = new float[n];
			for (int i = 0; i < n; i++)
			{
				radius[i] = f.Ground(line[i].x, line[i].y) + rise;
			}

			// Smooth the deck so it doesn't follow every hummock
			for (int pass = 0; pass < 4; pass++)
			{
				float[] next = (float[])radius.Clone();
				for (int i = 1; i + 1 < n; i++)
				{
					next[i] = Mathf.Max((radius[i - 1] + radius[i] + radius[i + 1]) / 3f, f.Ground(line[i].x, line[i].y) + 5f);
				}

				radius = next;
			}

			// Over the open railway the deck keeps the train's headroom under it, and ramps up to that at a steady
			// grade (Majeric, 2026-10-24: Teakside's sky tram crossed Line 9 too low)
			const float Ramp = 0.08f;
			float half = width * 0.5f + 0.3f;
			bool raised = false;
			for (int i = 0; i < n; i++)
			{
				float top = RailLevels.Highest(f.Direction(line[i].x, line[i].y), half + RailClearance.HalfWidth + RailClearance.Margin + 5);
				if (top > float.NegativeInfinity && radius[i] < top + RailLevels.Headroom + thick + 0.3f)
				{
					radius[i] = top + RailLevels.Headroom + thick + 0.3f;
					raised = true;
				}
			}

			for (int pass = 0; raised && pass < 2; pass++)
			{
				for (int i = 1; i < n; i++)
				{
					radius[i] = Mathf.Max(radius[i], radius[i - 1] - Ramp * (line[i] - line[i - 1]).magnitude);
				}

				for (int i = n - 2; i >= 0; i--)
				{
					radius[i] = Mathf.Max(radius[i], radius[i + 1] - Ramp * (line[i] - line[i + 1]).magnitude);
				}
			}

			float along = 0;
			float nextColumn = column * 0.5f;
			for (int i = 0; i + 1 < n; i++)
			{
				Vector2 a2 = line[i], b2 = line[i + 1];
				Vector3 a = f.AtRadius(a2.x, a2.y, radius[i]);
				Vector3 b = f.AtRadius(b2.x, b2.y, radius[i + 1]);
				Vector3 up = f.Up(a2.x, a2.y);
				Vector3 fwd = (b - a).normalized;
				Vector3 right = Vector3.Cross(up, fwd).normalized;
				Vector3 trueUp = Vector3.Cross(fwd, right).normalized;
				float length = (b - a).magnitude;
				Vector3 mid = (a + b) * 0.5f;
				m.Box(mid - trueUp * (thick * 0.5f), right, trueUp, fwd, new Vector3(half, thick * 0.5f, length * 0.5f + 0.05f), White);
				foreach (float s in new[] { -1f, 1f })
				{
					Vector3 rail = mid + right * (s * (half - 0.05f)) + trueUp * 1.0f;
					m.Box(rail, right, trueUp, fwd, new Vector3(0.05f, 0.05f, length * 0.5f + 0.05f), Cyan);
					m.Box(mid + right * (s * (half - 0.05f)) + trueUp * 0.5f, right, trueUp, fwd, new Vector3(0.03f, 0.5f, 0.03f), Cyan);
				}

				boxes.Add(new BoxSpec($"Sky Tram Deck {index + 1}.{i + 1}", mid - trueUp * (thick * 0.5f), Quaternion.LookRotation(fwd, trueUp),
					new Vector3(half * 2, thick, length + 0.1f)));

				along += length;
				while (along >= nextColumn)
				{
					float t = 1 - (along - nextColumn) / Mathf.Max(length, 0.01f);
					Vector2 p2 = Vector2.Lerp(a2, b2, Mathf.Clamp01(t));
					// No column on the railway: the deck spans it (Line 8 and 9 ran into columns, 2026-10-24)
					if (RailLevels.Highest(f.Direction(p2.x, p2.y), RailClearance.HalfWidth + RailClearance.Margin + 0.45f + 5) > float.NegativeInfinity)
					{
						nextColumn += column;
						continue;
					}

					float top =Mathf.Lerp(radius[i], radius[i + 1], Mathf.Clamp01(t)) - thick;
					float foot = f.Ground(p2.x, p2.y) - 0.5f;
					Vector3 pUp = f.Up(p2.x, p2.y);
					Vector3 centre = f.AtRadius(p2.x, p2.y, (top + foot) * 0.5f);
					m.Box(centre, right, pUp, Vector3.Cross(right, pUp).normalized, new Vector3(0.45f, (top - foot) * 0.5f, 0.45f), White);
					boxes.Add(new BoxSpec($"Sky Tram Column {index + 1}.{i + 1}", centre, Quaternion.LookRotation(Vector3.Cross(right, pUp), pUp),
						new Vector3(0.9f, top - foot, 0.9f)));
					nextColumn += column;
				}
			}
		}

		/// A bridge: a straight deck from bank to bank at the higher bank's level, with railings
		private static void Bridge(MeshBuf m, List<Vector2> line, float width, SettlementFrame f, List<BoxSpec> boxes, int index, Color colour)
		{
			Vector2 a2 = line[0], b2 = line[line.Count - 1];
			float level = Mathf.Max(f.Ground(a2.x, a2.y), f.Ground(b2.x, b2.y)) + 0.3f;
			// Clear the water under it by a metre or more along the way
			foreach (Vector2 p in line)
			{
				level = Mathf.Max(level, f.Ground(p.x, p.y) + 1.2f);
			}

			const float thick = 0.6f;
			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vector3 a = f.AtRadius(line[i].x, line[i].y, level);
				Vector3 b = f.AtRadius(line[i + 1].x, line[i + 1].y, level);
				Vector3 up = f.Up(line[i].x, line[i].y);
				Vector3 fwd = (b - a).normalized;
				Vector3 right = Vector3.Cross(up, fwd).normalized;
				Vector3 mid = (a + b) * 0.5f;
				float length = (b - a).magnitude;
				float half = width * 0.5f + 0.4f;
				m.Box(mid - up * (thick * 0.5f), right, up, fwd, new Vector3(half, thick * 0.5f, length * 0.5f + 0.02f), colour);
				foreach (float s in new[] { -1f, 1f })
				{
					m.Box(mid + right * (s * (half - 0.1f)) + up * 0.55f, right, up, fwd, new Vector3(0.1f, 0.55f, length * 0.5f + 0.02f), White);
				}

				boxes.Add(new BoxSpec($"Bridge Deck {index + 1}.{i + 1}", mid - up * (thick * 0.5f), Quaternion.LookRotation(fwd, up),
					new Vector3(half * 2, thick, length + 0.04f)));
			}
		}

		/// The railway's corridor: a ballast bed and two tracks of rails on it
		private static void Railway(MeshBuf m, List<Vector2> line, float width, SettlementFrame f)
		{
			Strip(m, line, Mathf.Min(width, 9.5f), f, Lift(PathKind.Rail), Ballast, 0.5f);
			foreach (float track in new[] { -2.3f, 2.3f })
			{
				foreach (float gauge in new[] { -0.72f, 0.72f })
				{
					List<Vector2> rail = new List<Vector2>(line.Count);
					for (int i = 0; i < line.Count; i++)
					{
						rail.Add(line[i] + Side(line, i) * (track + gauge));
					}

					for (int i = 0; i + 1 < rail.Count; i++)
					{
						Vector3 a = f.OnGround(rail[i].x, rail[i].y, Lift(PathKind.Rail) + 0.08f);
						Vector3 b = f.OnGround(rail[i + 1].x, rail[i + 1].y, Lift(PathKind.Rail) + 0.08f);
						Vector3 up = f.Up(rail[i].x, rail[i].y);
						Vector3 fwd = (b - a).normalized;
						m.Box((a + b) * 0.5f, Vector3.Cross(up, fwd).normalized, up, fwd, new Vector3(0.04f, 0.08f, (b - a).magnitude * 0.5f + 0.02f), Steel);
					}
				}
			}
		}

		/// A river in its channel: the water's surface at the levels given (per densified point; null: just above the
		/// ground) and a stone quay along each bank
		private static void River(MeshBuf m, List<Vector2> line, float width, SettlementFrame f, float[] levels)
		{
			float half = width * 0.5f;
			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vector2 sa = Side(line, i) * half, sb = Side(line, i + 1) * half;
				float la = levels != null && i < levels.Length ? levels[i] : f.Ground(line[i].x, line[i].y) + 0.1f;
				float lb = levels != null && i + 1 < levels.Length ? levels[i + 1] : f.Ground(line[i + 1].x, line[i + 1].y) + 0.1f;
				Vector3 up = f.Up(line[i].x, line[i].y);
				m.Quad(f.AtRadius(line[i].x + sa.x, line[i].y + sa.y, la), f.AtRadius(line[i + 1].x + sb.x, line[i + 1].y + sb.y, lb),
					f.AtRadius(line[i + 1].x - sb.x, line[i + 1].y - sb.y, lb), f.AtRadius(line[i].x - sa.x, line[i].y - sa.y, la), Water, up);
			}

			foreach (float s in new[] { -1f, 1f })
			{
				List<Vector2> quay = new List<Vector2>(line.Count);
				for (int i = 0; i < line.Count; i++)
				{
					quay.Add(line[i] + Side(line, i) * (s * (half + 1.2f)));
				}

				Strip(m, quay, 2.4f, f, 0.35f, Quay, 2.5f);
			}
		}
	}
}
