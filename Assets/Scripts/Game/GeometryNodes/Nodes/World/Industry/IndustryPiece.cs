using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A small builder for the industry structures: flat-coloured polygons through a PrismWriter, a transform stack so a
	/// part can be built in its own frame and turned into place, box colliders and real lights. Every piece stands on
	/// y = 0, centred on its plot, with its front towards +z.
	public sealed class IndustryPiece
	{
		public static readonly Color White = new(0.95f, 0.95f, 0.92f);
		public static readonly Color Cream = new(0.92f, 0.88f, 0.78f);
		public static readonly Color Stone = new(0.62f, 0.60f, 0.56f);
		public static readonly Color StoneDark = new(0.50f, 0.48f, 0.45f);
		public static readonly Color StoneLight = new(0.74f, 0.72f, 0.67f);
		public static readonly Color Timber = new(0.56f, 0.41f, 0.28f);
		public static readonly Color DarkTimber = new(0.36f, 0.26f, 0.17f);
		public static readonly Color CutWood = new(0.80f, 0.66f, 0.46f);
		public static readonly Color Turf = new(0.40f, 0.58f, 0.27f);
		public static readonly Color Shrub = new(0.29f, 0.48f, 0.21f);
		public static readonly Color Solar = new(0.13f, 0.20f, 0.40f);
		public static readonly Color SolarFrame = new(0.66f, 0.68f, 0.70f);
		public static readonly Color Steel = new(0.52f, 0.56f, 0.60f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0f);
		public static readonly Color Lantern = new(1.0f, 0.93f, 0.78f, 0f);
		public static readonly Color Opening = new(0.17f, 0.13f, 0.11f);
		public static readonly Color Brick = new(0.70f, 0.36f, 0.25f);
		public static readonly Color Tile = new(0.80f, 0.47f, 0.29f);
		public static readonly Color Clay = new(0.72f, 0.62f, 0.50f);
		public static readonly Color Concrete = new(0.78f, 0.78f, 0.75f);
		public static readonly Color Salt = new(0.97f, 0.97f, 0.95f);
		public static readonly Color PanWater = new(0.55f, 0.78f, 0.85f, 0f);
		public static readonly Color Water = new(0.35f, 0.62f, 0.78f, 0f);
		/// Cyan: only for transit, lights and railings
		public static readonly Color Cyan = new(0.30f, 0.80f, 0.90f);

		/// How thick a roof slab is, so it is a closed solid rather than a sheet
		private const float RoofThickness = 0.08f;

		public readonly PrismWriter W = new();
		public readonly int Seed;
		private readonly List<IColliderData> _colliders = new();
		private readonly List<PointLightData> _lights = new();
		private readonly Stack<Matrix4x4> _stack = new();
		private Matrix4x4 _m = Matrix4x4.identity;

		public IndustryPiece(int seed)
		{
			Seed = seed;
		}

		/// A hash in 0..1 from the piece's seed and a counter
		public float H(int n)
		{
			uint h = unchecked((uint)(Seed * 73856093) ^ (uint)(n * 19349663 + 83492791));
			h ^= h >> 13;
			h = unchecked(h * 0x5bd1e995);
			h ^= h >> 15;
			return (h & 0xFFFF) / 65535f;
		}

		/// Builds what follows in a frame at a place, turned about y
		public void Push(Vector3 at, float yaw = 0)
		{
			PushRot(at, Quaternion.Euler(0, yaw, 0));
		}

		public void PushRot(Vector3 at, Quaternion rotation)
		{
			_stack.Push(_m);
			_m *= Matrix4x4.TRS(at, rotation, Vector3.one);
		}

		public void Pop()
		{
			_m = _stack.Pop();
		}

		private Vector3 P(Vector3 v) => _m.MultiplyPoint3x4(v);

		public void Poly(IList<Vector3> points, Vector3 facing, Color colour)
		{
			Vector3[] t = new Vector3[points.Count];
			for (int i = 0; i < t.Length; i++)
			{
				t[i] = P(points[i]);
			}

			W.Polygon(t, _m.MultiplyVector(facing), colour);
		}

		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color colour)
		{
			Poly(new[] { a, b, c, d }, facing, colour);
		}

		/// A closed box of any orientation (a plank, a strut, a slat); the top can be left off where something else closes it
		/// (a vault), and given its own colour (a tread)
		public void Oriented(Vector3 centre, Vector3 size, Quaternion rot, Color colour, bool top = true, Color? topColour = null)
		{
			Vector3 h = size / 2;
			Vector3 Corner(float sx, float sy, float sz) => centre + rot * new Vector3(sx * h.x, sy * h.y, sz * h.z);
			Vector3 a = Corner(-1, -1, -1), b = Corner(1, -1, -1), c = Corner(1, -1, 1), d = Corner(-1, -1, 1);
			Vector3 e = Corner(-1, 1, -1), f = Corner(1, 1, -1), g = Corner(1, 1, 1), i = Corner(-1, 1, 1);
			if (top)
			{
				Poly(new[] { e, f, g, i }, rot * Vector3.up, topColour ?? colour);
			}

			Poly(new[] { d, c, g, i }, rot * Vector3.forward, colour);
			Poly(new[] { a, b, f, e }, rot * Vector3.back, colour);
			Poly(new[] { a, d, i, e }, rot * Vector3.left, colour);
			Poly(new[] { b, c, g, f }, rot * Vector3.right, colour);
			Poly(new[] { a, b, c, d }, rot * Vector3.down, colour);
		}

		public void Box(Vector3 min, Vector3 max, Color colour, bool top = true, Color? topColour = null)
		{
			Oriented((min + max) / 2, max - min, Quaternion.identity, colour, top, topColour);
		}

		public void BoxAt(Vector3 centre, Vector3 size, Color colour)
		{
			Oriented(centre, size, Quaternion.identity, colour);
		}

		/// A box that also blocks: the visible solid with its box collider
		public void Solid(Vector3 min, Vector3 max, Color colour, bool top = true)
		{
			Box(min, max, colour, top);
			Collide(min, max);
		}

		public void Collide(Vector3 min, Vector3 max)
		{
			CollideOriented((min + max) / 2, max - min, Quaternion.identity);
		}

		public void CollideOriented(Vector3 centre, Vector3 size, Quaternion rot)
		{
			_colliders.Add(new BoxColliderData { Centre = P(centre), Size = size, Rotation = _m.rotation * rot });
		}

		/// A real point light (a lamp), not a glow
		public void Light(Vector3 at, Color colour, float range, float intensity, string group)
		{
			_lights.Add(new PointLightData(P(at), colour, range, intensity, false, group));
		}

		/// A closed prism: a convex loop pushed along an offset. The loop is the front, facing away from the offset;
		/// the back and the sides take their own colours or the front's
		public void Extrude(IList<Vector3> loop, Vector3 offset, Color front, Color? back = null, Color? sides = null)
		{
			if (offset.sqrMagnitude < 1e-10f)
			{
				Poly(loop, Vector3.up, front);
				return;
			}

			int n = loop.Count;
			Color backColour = back ?? front, sideColour = sides ?? backColour;
			Vector3 centre = Vector3.zero;
			Vector3[] moved = new Vector3[n];
			for (int i = 0; i < n; i++)
			{
				centre += loop[i] / n;
				moved[i] = loop[i] + offset;
			}

			Poly(loop, -offset, front);
			Poly(moved, offset, backColour);
			Vector3 axis = offset.normalized;
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				Vector3 away = (loop[i] + loop[j]) / 2 - centre;
				away -= axis * Vector3.Dot(away, axis);
				Poly(new[] { loop[i], loop[j], moved[j], moved[i] }, away, sideColour);
			}
		}

		/// A thin closed slab for what was a single face (glass, a panel, a water surface): the face stays where it was,
		/// facing out, and the slab goes behind it
		public void Sheet(IList<Vector3> loop, Vector3 facing, float thickness, Color colour)
		{
			Extrude(loop, -facing.normalized * thickness, colour);
		}

		public void SheetQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, float thickness, Color colour)
		{
			Sheet(new[] { a, b, c, d }, facing, thickness, colour);
		}

		/// A closed solid of revolution about the vertical through a base centre: rings of (height, radius, colour of the
		/// band below the ring). Two rings at one height make a flat ledge; a radius of nothing makes a point. Capped at both
		/// ends (the bottom with the first ring's colour) unless an end comes to a point
		public void Lathe(Vector3 baseCentre, int sides, params (float Y, float R, Color Colour)[] rings)
		{
			Vector3 Ring(int ring, int k)
			{
				float a = Mathf.PI * 2 * k / sides;
				return baseCentre + new Vector3(Mathf.Cos(a) * rings[ring].R, rings[ring].Y, Mathf.Sin(a) * rings[ring].R);
			}

			for (int r = 0; r + 1 < rings.Length; r++)
			{
				float dy = rings[r + 1].Y - rings[r].Y, dr = rings[r + 1].R - rings[r].R;
				if (Mathf.Abs(dy) < 1e-5f && Mathf.Abs(dr) < 1e-5f)
				{
					continue;
				}

				for (int k = 0; k < sides; k++)
				{
					float a0 = Mathf.PI * 2 * k / sides, a1 = Mathf.PI * 2 * (k + 1) / sides;
					Vector3 radial = (new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1))).normalized;
					Poly(new[] { Ring(r, k), Ring(r, (k + 1) % sides), Ring(r + 1, (k + 1) % sides), Ring(r + 1, k) }, radial * dy - Vector3.up * dr, rings[r + 1].Colour);
				}
			}

			if (rings[0].R > 0.001f)
			{
				Vector3[] bottom = new Vector3[sides];
				for (int k = 0; k < sides; k++)
				{
					bottom[k] = Ring(0, k);
				}

				Poly(bottom, Vector3.down, rings[0].Colour);
			}

			int last = rings.Length - 1;
			if (rings[last].R > 0.001f)
			{
				Vector3[] top = new Vector3[sides];
				for (int k = 0; k < sides; k++)
				{
					top[k] = Ring(last, k);
				}

				Poly(top, Vector3.up, rings[last].Colour);
			}
		}

		/// A closed upright cylinder, or a cone frustum when rTop differs
		public void Cyl(Vector3 baseCentre, float radius, float height, int sides, Color colour, float rTop = -1)
		{
			if (rTop < 0)
			{
				rTop = radius;
			}

			Lathe(baseCentre, sides, (0, radius, colour), (height, rTop, colour));
		}

		/// A pipe or rod between two points
		public void Pipe(Vector3 from, Vector3 to, float radius, int sides, Color colour)
		{
			Vector3 d = to - from;
			if (d.sqrMagnitude < 1e-6f)
			{
				return;
			}

			PushRot(from, Quaternion.FromToRotation(Vector3.up, d.normalized));
			Cyl(Vector3.zero, radius, d.magnitude, sides, colour);
			Pop();
		}

		/// A box laid between two points (a strut, a brace, a cable)
		public void Strut(Vector3 from, Vector3 to, float thickness, Color colour)
		{
			Vector3 d = to - from;
			if (d.sqrMagnitude < 1e-6f)
			{
				return;
			}

			Oriented((from + to) / 2, new Vector3(thickness, thickness, d.magnitude), Quaternion.LookRotation(d.normalized), colour);
		}

		/// A closed box on a wall: origin the middle of its base on the wall, outward away from it
		public void WallBox(Vector3 origin, Vector3 outward, float width, float height, float depth, Color colour, float lift = 0)
		{
			Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
			Vector3 o = origin + Vector3.up * lift;
			Vector3 p00 = o - right * width / 2, p10 = o + right * width / 2;
			Vector3 p01 = p00 + Vector3.up * height, p11 = p10 + Vector3.up * height;
			Vector3 d = outward * depth;
			Quad(p00 + d, p10 + d, p11 + d, p01 + d, outward, colour);
			Quad(p01, p11, p11 + d, p01 + d, Vector3.up, colour);
			Quad(p00, p10, p10 + d, p00 + d, Vector3.down, colour);
			Quad(p00, p01, p01 + d, p00 + d, -right, colour);
			Quad(p10, p11, p11 + d, p10 + d, right, colour);
			Quad(p00, p10, p11, p01, -outward, colour);
		}

		/// A flat panel on a wall (glass, a dark door), standing off the surface by depth: a slab from the wall out to there
		public void WallQuad(Vector3 origin, Vector3 outward, float width, float height, float depth, Color colour, float lift = 0)
		{
			Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
			Vector3 o = origin + Vector3.up * lift + outward * depth;
			Extrude(new[] { o - right * width / 2, o + right * width / 2, o + right * width / 2 + Vector3.up * height, o - right * width / 2 + Vector3.up * height }, -outward.normalized * depth, colour);
		}

		/// A rough ball of foliage: an icosahedron nudged by the seed
		public void Blob(Vector3 centre, Vector3 radii, Color colour, int salt)
		{
			float t = (1 + Mathf.Sqrt(5)) / 2;
			Vector3[] v =
			{
				new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
				new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
			};
			int[] f =
			{
				0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
				3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
			};
			for (int i = 0; i < v.Length; i++)
			{
				v[i] = Vector3.Scale(v[i].normalized * (0.88f + 0.24f * H(salt * 31 + i)), radii) + centre;
			}

			for (int i = 0; i < f.Length; i += 3)
			{
				Vector3 c = (v[f[i]] + v[f[i + 1]] + v[f[i + 2]]) / 3;
				Poly(new[] { v[f[i]], v[f[i + 1]], v[f[i + 2]] }, c - centre, colour);
			}
		}

		/// A planted flat roof: a white band, a turf bed, and a couple of shrubs (the seed picks where)
		public void PlantedRoof(Vector3 min, Vector3 max, int shrubs, int salt)
		{
			Box(min, new Vector3(max.x, min.y + 0.3f, max.z), White);
			Box(new Vector3(min.x + 0.25f, min.y + 0.3f, min.z + 0.25f), new Vector3(max.x - 0.25f, min.y + 0.4f, max.z - 0.25f), Turf);
			for (int k = 0; k < shrubs; k++)
			{
				float x = Mathf.Lerp(min.x + 0.9f, max.x - 0.9f, H(salt + k * 2));
				float z = Mathf.Lerp(min.z + 0.9f, max.z - 0.9f, H(salt + k * 2 + 1));
				Blob(new Vector3(x, min.y + 0.55f, z), new Vector3(0.6f, 0.4f, 0.6f), Shrub, salt + k);
			}
		}

		/// A grid of solar panels on a plane: from the corner, nu panels along u and nv along v, each inset and a slim closed slab
		public void SolarArray(Vector3 corner, Vector3 u, Vector3 v, int nu, int nv, Vector3 normal)
		{
			Vector3 lift = normal.normalized * 0.04f;
			for (int i = 0; i < nu; i++)
			{
				for (int j = 0; j < nv; j++)
				{
					float a0 = (i + 0.06f) / nu, a1 = (i + 0.94f) / nu, b0 = (j + 0.06f) / nv, b1 = (j + 0.94f) / nv;
					SheetQuad(corner + u * a0 + v * b0 + lift, corner + u * a1 + v * b0 + lift, corner + u * a1 + v * b1 + lift, corner + u * a0 + v * b1 + lift, normal, 0.03f, Solar);
				}
			}
		}

		/// A pitched roof, ridge along x, with an overhang, as one closed slab (a fascia round the eaves, the ends closed); the
		/// front (+z) slope carries solar panels when asked, and each end is filled under the roof, up to its underside
		public void Gable(float x0, float x1, float z0, float z1, float y, float rise, float over, Color slopes, bool solarFront)
		{
			float zc = (z0 + z1) / 2;
			float pitch = rise / (zc - z0);
			float ez0 = z0 - over, ez1 = z1 + over, ey = y - pitch * over;
			float ax = x0 - over, bx = x1 + over;
			Vector3 nFront = new Vector3(0, zc - z0, rise).normalized;
			Vector3 nBack = new Vector3(0, nFront.y, -nFront.z);
			Vector3 down = Vector3.down * RoofThickness;
			Vector3 frontA = new(ax, ey, ez1), frontB = new(bx, ey, ez1), ridgeB = new(bx, y + rise, zc), ridgeA = new(ax, y + rise, zc);
			Vector3 backA = new(ax, ey, ez0), backB = new(bx, ey, ez0);
			Poly(new[] { frontA, frontB, ridgeB, ridgeA }, nFront, slopes);
			Poly(new[] { backB, backA, ridgeA, ridgeB }, nBack, slopes);
			Poly(new[] { frontA + down, frontB + down, ridgeB + down, ridgeA + down }, -nFront, DarkTimber);
			Poly(new[] { backB + down, backA + down, ridgeA + down, ridgeB + down }, -nBack, DarkTimber);
			Poly(new[] { frontA, frontB, frontB + down, frontA + down }, Vector3.forward, DarkTimber);
			Poly(new[] { backB, backA, backA + down, backB + down }, Vector3.back, DarkTimber);
			Poly(new[] { frontA, ridgeA, ridgeA + down, frontA + down }, Vector3.left, DarkTimber);
			Poly(new[] { ridgeA, backA, backA + down, ridgeA + down }, Vector3.left, DarkTimber);
			Poly(new[] { frontB, ridgeB, ridgeB + down, frontB + down }, Vector3.right, DarkTimber);
			Poly(new[] { ridgeB, backB, backB + down, ridgeB + down }, Vector3.right, DarkTimber);

			// The gable ends under the roof: a slim wedge in white at each end of the building, sunk a hair into the wall
			// below and stopping at the roof's underside
			const float sink = 0.003f, fill = 0.06f;
			float apex = y + rise - RoofThickness;
			Extrude(new[] { new Vector3(x0, y - sink, z0), new Vector3(x0, y - sink, z1), new Vector3(x0, apex, zc) }, Vector3.right * fill, White);
			Extrude(new[] { new Vector3(x1, y - sink, z1), new Vector3(x1, y - sink, z0), new Vector3(x1, apex, zc) }, Vector3.left * fill, White);
			if (solarFront)
			{
				Vector3 lowL = new Vector3(Mathf.Lerp(ax, bx, 0.06f), Mathf.Lerp(ey, y + rise, 0.2f), Mathf.Lerp(ez1, zc, 0.2f));
				Vector3 along = new Vector3((bx - ax) * 0.88f, 0, 0);
				Vector3 up = new Vector3(0, Mathf.Lerp(ey, y + rise, 0.85f) - lowL.y, Mathf.Lerp(ez1, zc, 0.85f) - lowL.z);
				SolarArray(lowL, along, up, Mathf.Max(2, Mathf.RoundToInt(along.x / 1.4f)), 2, nFront);
			}
		}

		/// A one-way roof from yFront (at z1) up to yBack (at z0), with an overhang and optional solar panels: a closed slab
		/// with its turf or tile on top and dark timber below and round the edge
		public void Shed(float x0, float x1, float z0, float z1, float yFront, float yBack, float over, Color roof, bool solar)
		{
			float pitch = (yBack - yFront) / (z1 - z0);
			Vector3 n = new Vector3(0, 1, pitch).normalized;
			float ez0 = z0 - over, ez1 = z1 + over, ax = x0 - over, bx = x1 + over;
			float yf = yFront - pitch * over, yb = yBack + pitch * over;
			Extrude(new Vector3[] { new(ax, yf, ez1), new(bx, yf, ez1), new(bx, yb, ez0), new(ax, yb, ez0) }, Vector3.down * RoofThickness, roof, DarkTimber);
			if (solar)
			{
				Vector3 corner = new Vector3(ax + 0.35f, Mathf.Lerp(yf, yb, 0.12f), Mathf.Lerp(ez1, ez0, 0.12f));
				Vector3 u = new Vector3(bx - ax - 0.7f, 0, 0);
				Vector3 v = new Vector3(0, Mathf.Lerp(yf, yb, 0.88f) - corner.y, Mathf.Lerp(ez1, ez0, 0.88f) - corner.z);
				SolarArray(corner, u, v, Mathf.Max(2, Mathf.RoundToInt(u.x / 1.3f)), 2, n);
			}
		}

		/// The walls of a one-way roofed room as a closed solid (the roof goes on separately): front, back, the two sloping
		/// sides, a floor and a top, which stops a little under the roof's plane so it hides inside the roof slab
		public void MonoWalls(float x0, float x1, float z0, float z1, float yFront, float yBack, Color colour)
		{
			yFront -= RoofThickness / 2;
			yBack -= RoofThickness / 2;
			Quad(new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, yFront, z1), new Vector3(x0, yFront, z1), Vector3.forward, colour);
			Quad(new Vector3(x1, 0, z0), new Vector3(x0, 0, z0), new Vector3(x0, yBack, z0), new Vector3(x1, yBack, z0), Vector3.back, colour);
			Quad(new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x0, yFront, z1), new Vector3(x0, yBack, z0), Vector3.left, colour);
			Quad(new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), new Vector3(x1, yBack, z0), new Vector3(x1, yFront, z1), Vector3.right, colour);
			Quad(new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), Vector3.down, colour);
			Quad(new Vector3(x0, yFront, z1), new Vector3(x1, yFront, z1), new Vector3(x1, yBack, z0), new Vector3(x0, yBack, z0), Vector3.up, colour);
		}

		/// A straight length of dry-stone wall between two ground points, closed: battered sides, a flat top, a floor and both ends
		/// (an end inside the next run is hidden by it)
		public void WallRun(Vector3 a, Vector3 b, float thickness, float height, Color colour)
		{
			Vector3 d = b - a;
			float length = d.magnitude;
			if (length < 0.01f)
			{
				return;
			}

			Vector3 dir = d / length;
			Vector3 side = Vector3.Cross(Vector3.up, dir);
			Vector3 ea = a - dir * 0.05f, eb = b + dir * 0.05f;
			float half = thickness / 2, topHalf = half - 0.1f;
			Vector3 a0 = ea + side * half, a1 = ea - side * half, b0 = eb + side * half, b1 = eb - side * half;
			Vector3 at0 = ea + side * topHalf + Vector3.up * height, at1 = ea - side * topHalf + Vector3.up * height;
			Vector3 bt0 = eb + side * topHalf + Vector3.up * height, bt1 = eb - side * topHalf + Vector3.up * height;
			Quad(a0, b0, bt0, at0, side, colour);
			Quad(b1, a1, at1, bt1, -side, colour);
			Quad(at0, bt0, bt1, at1, Vector3.up, colour);
			Quad(a0, a1, b1, b0, Vector3.down, colour);
			Quad(a1, a0, at0, at1, -dir, colour);
			Quad(b0, b1, bt1, bt0, dir, colour);
			CollideOriented((a + b) / 2 + Vector3.up * height / 2, new Vector3(thickness, height, length), Quaternion.LookRotation(dir));
		}

		/// A curved dry-stone wall on a circle about a centre, between two angles (radians, 0 along +x, pi/2 along +z)
		public void WallArc(Vector3 centre, float radius, float from, float to, float thickness, float height, Color tone, Color toneB, int salt)
		{
			int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(to - from) * radius / 1.5f));
			for (int i = 0; i < n; i++)
			{
				float a0 = Mathf.Lerp(from, to, i / (float)n), a1 = Mathf.Lerp(from, to, (i + 1) / (float)n);
				Vector3 p0 = centre + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
				Vector3 p1 = centre + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
				float h = height + (H(salt + i) - 0.5f) * 0.16f;
				WallRun(p0, p1, thickness, h, Color.Lerp(tone, toneB, H(salt + 100 + i)));
			}
		}

		/// The mesh with the colliders and lights
		public Geometry Finish()
		{
			Geometry g = new Geometry { Mesh = W.Finish(null) };
			g.Colliders.AddRange(_colliders);
			g.Lights.AddRange(_lights);
			return g;
		}
	}
}
