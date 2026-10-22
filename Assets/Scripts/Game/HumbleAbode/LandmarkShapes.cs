using FairWeather;
using UnityEngine;

namespace HumbleAbode
{
	/// Small shapes for the landmarks (posts and ruins), in a landmark's own flat frame (y up): beams, cylinders, blocks
	/// with a separate top colour (moss grows on tops), broken walls and columns, bushes, and the building grammar's
	/// buildings carried from the ring's frame into this one. All flat-shaded faces into a MeshKit.
	internal static class LandmarkShapes
	{
		// The stone of the ruins: pale, weathered darker, mossed on the tops
		public static readonly Color StoneLight = new(0.67f, 0.65f, 0.60f);
		public static readonly Color StoneDark = new(0.50f, 0.49f, 0.45f);
		public static readonly Color Moss = new(0.36f, 0.45f, 0.24f);
		public static readonly Color Lichen = new(0.56f, 0.58f, 0.43f);
		public static readonly Color Concrete = new(0.74f, 0.73f, 0.70f);
		public static readonly Color Lattice = new(0.86f, 0.87f, 0.88f);

		/// A bar from a to b, square in section
		public static void Beam(MeshKit kit, Vector3 a, Vector3 b, float width, Color colour, float lit = 1)
		{
			Vector3 along = b - a;
			float length = along.magnitude;
			if (length < 1e-4f)
			{
				return;
			}
			Vector3 d = along / length;
			Vector3 x = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			Vector3 y = Vector3.Cross(x, d);
			kit.Box((a + b) / 2, x * width / 2, y * width / 2, d * length / 2, colour, true, lit);
		}

		/// A box whose top face (+y of its own axes) has its own colour
		public static void Block(MeshKit kit, Vector3 c, Vector3 x, Vector3 y, Vector3 z, Color side, Color top, bool bottom = false)
		{
			Vector3 P(int i, int j, int k) => c + x * i + y * j + z * k;
			kit.Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), y, top);
			if (bottom)
			{
				kit.Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -y, side);
			}
			kit.Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), x, side);
			kit.Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), -x, side);
			kit.Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), z, side);
			kit.Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), -z, side);
		}

		/// A faceted cylinder (or cone frustum) up an axis from a base point, capped
		public static void Cylinder(MeshKit kit, Vector3 basePoint, Vector3 axis, float r0, float r1, float height, int sides, Color colour,
			Color? top = null, bool bottom = false, float lit = 1)
		{
			axis.Normalize();
			Vector3 t = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			Vector3 b = Vector3.Cross(axis, t);
			Vector3 tip = basePoint + axis * height;
			for (int k = 0; k < sides; k++)
			{
				float a0 = 2 * Mathf.PI * k / sides;
				float a1 = 2 * Mathf.PI * (k + 1) / sides;
				Vector3 d0 = t * Mathf.Cos(a0) + b * Mathf.Sin(a0);
				Vector3 d1 = t * Mathf.Cos(a1) + b * Mathf.Sin(a1);
				kit.Quad(basePoint + d0 * r0, tip + d0 * r1, tip + d1 * r1, basePoint + d1 * r0, d0 + d1, colour, lit);
				kit.Triangle(tip, tip + d0 * r1, tip + d1 * r1, axis, top ?? colour, lit);
				if (bottom)
				{
					kit.Triangle(basePoint, basePoint + d0 * r0, basePoint + d1 * r0, -axis, colour, lit);
				}
			}
		}

		/// A column snapped off: a faceted cylinder whose top ring stands at uneven heights round a lower centre
		public static void BrokenColumn(MeshKit kit, Vector3 basePoint, float radius, float height, int sides, System.Random rng,
			Color colour, Color top)
		{
			float[] tops = new float[sides];
			float tilt = (float)rng.NextDouble() * Mathf.PI * 2;
			for (int k = 0; k < sides; k++)
			{
				float a = 2 * Mathf.PI * k / sides;
				tops[k] = height + radius * (0.55f * Mathf.Cos(a - tilt) + 0.35f * ((float)rng.NextDouble() - 0.5f));
			}

			Vector3 centre = basePoint + Vector3.up * (height - radius * 0.3f);
			for (int k = 0; k < sides; k++)
			{
				int n = (k + 1) % sides;
				float a0 = 2 * Mathf.PI * k / sides;
				float a1 = 2 * Mathf.PI * n / sides;
				Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
				Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
				Vector3 t0 = basePoint + d0 + Vector3.up * tops[k];
				Vector3 t1 = basePoint + d1 + Vector3.up * tops[n];
				kit.Quad(basePoint + d0, t0, t1, basePoint + d1, d0 + d1, colour);
				kit.Triangle(centre, t0, t1, Vector3.up, top);
			}
		}

		/// A column lying on its side: faceted, capped, along a level direction
		public static void LyingColumn(MeshKit kit, Vector3 from, Vector3 to, float radius, int sides, Color colour, Color top)
		{
			Vector3 axis = (to - from).normalized;
			Vector3 t = Vector3.up;
			Vector3 b = Vector3.Cross(axis, t).normalized;
			t = Vector3.Cross(b, axis);
			for (int k = 0; k < sides; k++)
			{
				float a0 = 2 * Mathf.PI * k / sides;
				float a1 = 2 * Mathf.PI * (k + 1) / sides;
				Vector3 d0 = (t * Mathf.Cos(a0) + b * Mathf.Sin(a0)) * radius;
				Vector3 d1 = (t * Mathf.Cos(a1) + b * Mathf.Sin(a1)) * radius;
				// Moss on the faces turned up
				bool up = Vector3.Dot((d0 + d1).normalized, Vector3.up) > 0.6f;
				kit.Quad(from + d0, to + d0, to + d1, from + d1, d0 + d1, up ? top : colour);
				kit.Triangle(from, from + d0, from + d1, -axis, colour);
				kit.Triangle(to, to + d0, to + d1, axis, colour);
			}
		}

		/// One piece of wall from a to b (both at its foot's level, base), thick across, its top at top0 over a and top1
		/// over b (a broken wall's ragged top)
		public static void WallPiece(MeshKit kit, Vector3 a, Vector3 b, float thick, float top0, float top1, Color side, Color top)
		{
			Vector3 along = (b - a).normalized;
			Vector3 across = Vector3.Cross(Vector3.up, along).normalized * (thick / 2);
			Vector3 A0 = a - across, A1 = a + across, B0 = b - across, B1 = b + across;
			Vector3 ua = Vector3.up * (top0 - a.y);
			Vector3 ub = Vector3.up * (top1 - b.y);
			kit.Quad(A0, B0, B0 + ub, A0 + ua, -across, side);
			kit.Quad(A1, B1, B1 + ub, A1 + ua, across, side);
			kit.Quad(A0, A1, A1 + ua, A0 + ua, -along, side);
			kit.Quad(B0, B1, B1 + ub, B0 + ub, along, side);
			kit.Quad(A0 + ua, A1 + ua, B1 + ub, B0 + ub, Vector3.up, top);
		}

		/// A low bush: a rounded clump, a wide ring of faces between a low crown and its foot
		public static void Bush(MeshKit kit, Vector3 at, float size, Color colour, System.Random rng)
		{
			const int n = 7;
			float turn = (float)rng.NextDouble() * Mathf.PI * 2;
			Vector3 crown = at + Vector3.up * size * 0.7f;
			Vector3 foot = at - Vector3.up * size * 0.1f;
			Vector3[] ring = new Vector3[n];
			Vector3[] upper = new Vector3[n];
			for (int k = 0; k < n; k++)
			{
				float a = turn + 2 * Mathf.PI * k / n;
				float r = size * (0.55f + 0.15f * (float)rng.NextDouble());
				Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
				ring[k] = at + d * r + Vector3.up * size * 0.25f;
				upper[k] = at + Quaternion.AngleAxis(180f / n, Vector3.up) * d * (r * 0.6f) + Vector3.up * size * 0.6f;
			}

			Color dark = colour * 0.8f;
			dark.a = 1;
			Color light = Color.Lerp(colour, Color.white, 0.12f);
			for (int k = 0; k < n; k++)
			{
				int m = (k + 1) % n;
				Vector3 mid = (ring[k] + ring[m]) / 2 - at;
				mid.y = 0;
				kit.Triangle(ring[k], ring[m], upper[k], mid + Vector3.up * 0.5f, colour);
				kit.Triangle(upper[k], upper[m], ring[m], mid + Vector3.up * 0.8f, colour);
				kit.Triangle(crown, upper[k], upper[m], Vector3.up, light);
				kit.Triangle(foot, ring[k], ring[m], mid - Vector3.up * 0.2f, dark);
			}
		}

		/// A stone's colour: between pale and weathered
		public static Color Stone(System.Random rng) => Color.Lerp(StoneLight, StoneDark, (float)rng.NextDouble());

		/// A top's colour: the stone mossed over, more or less
		public static Color Mossed(Color stone, System.Random rng)
		{
			float r = (float)rng.NextDouble();
			return r < 0.3f ? Color.Lerp(stone, Lichen, 0.5f) : Color.Lerp(stone, Moss, 0.35f + 0.55f * r);
		}

		/// Carry what the building grammar built (at the ring's s = 0, a = 0, h = 0, yaw 0: x along its front, y towards
		/// its front, z up) into a landmark's frame: its front towards +z turned by yaw about y, its foot at offset.
		/// dark: none of its windows light at night (nobody lives at a post; only its lamps are lit)
		public static void FromGrammar(MeshKit from, MeshKit into, Vector3 offset, float yaw, bool dark)
		{
			Vector3 origin = GroundSpace.Ring.ToLocal(0, 0, 0);
			Vector3 rx = GroundSpace.Ring.Along(0);
			Vector3 ry = Vector3.up;
			Vector3 rz = GroundSpace.Ring.Up(0);
			// The ring's frame may be either hand; mirror x so the whole map keeps the faces' winding
			float handed = Mathf.Sign(Vector3.Dot(Vector3.Cross(rx, ry), rz));
			Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
			int start = into.Vertices.Count;
			for (int k = 0; k < from.Vertices.Count; k++)
			{
				Vector3 d = from.Vertices[k] - origin;
				Vector3 p = new Vector3(-handed * Vector3.Dot(d, rx), Vector3.Dot(d, rz), Vector3.Dot(d, ry));
				into.Vertices.Add(offset + turn * p);
				into.Colours.Add(from.Colours[k]);
				Vector2 uv = from.Uvs[k];
				into.Uvs.Add(dark ? new Vector2(1, uv.y) : uv);
			}

			foreach (int t in from.Triangles)
			{
				into.Triangles.Add(start + t);
			}
		}
	}
}
