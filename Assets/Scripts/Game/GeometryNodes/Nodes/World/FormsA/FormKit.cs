using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Small shared pieces for the province building forms (Dryfield, Thwaite, Wintermarch): boxes in any of the four
	/// wall frames, cylinders, rough blobs of foliage and the palette. Every form stands on y = 0, centred on its block,
	/// with its front towards +z, and writes flat colours through a PrismWriter.
	public static class FormKit
	{
		public static readonly Color Lime = new(0.94f, 0.91f, 0.84f);
		public static readonly Color Sand = new(0.89f, 0.80f, 0.66f);
		public static readonly Color Paving = new(0.80f, 0.74f, 0.64f);
		public static readonly Color Opening = new(0.17f, 0.13f, 0.11f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0f);
		public static readonly Color Timber = new(0.50f, 0.34f, 0.20f);
		public static readonly Color DarkTimber = new(0.33f, 0.23f, 0.15f);
		public static readonly Color Solar = new(0.13f, 0.20f, 0.40f);
		public static readonly Color SolarFrame = new(0.62f, 0.64f, 0.66f);
		public static readonly Color Leaf = new(0.42f, 0.55f, 0.28f);
		public static readonly Color LeafDark = new(0.30f, 0.45f, 0.24f);
		public static readonly Color Olive = new(0.52f, 0.58f, 0.34f);
		public static readonly Color Water = new(0.35f, 0.62f, 0.78f, 0f);
		public static readonly Color StoneGrey = new(0.66f, 0.64f, 0.60f);

		/// A box between two corners; the bottom is left out unless asked for (forms stand on the ground)
		public static void Box(PrismWriter w, Vector3 min, Vector3 max, Color colour, bool bottom = false)
		{
			FormMesh.Begin(w);
			Vector3 a = new Vector3(min.x, min.y, min.z), b = new Vector3(max.x, min.y, min.z);
			Vector3 c = new Vector3(max.x, min.y, max.z), d = new Vector3(min.x, min.y, max.z);
			Vector3 e = new Vector3(min.x, max.y, min.z), f = new Vector3(max.x, max.y, min.z);
			Vector3 g = new Vector3(max.x, max.y, max.z), h = new Vector3(min.x, max.y, max.z);
			FormMesh.Poly(w, new[] { e, f, g, h }, Vector3.up, colour);
			FormMesh.Poly(w, new[] { d, c, g, h }, Vector3.forward, colour);
			FormMesh.Poly(w, new[] { a, b, f, e }, Vector3.back, colour);
			FormMesh.Poly(w, new[] { a, d, h, e }, Vector3.left, colour);
			FormMesh.Poly(w, new[] { b, c, g, f }, Vector3.right, colour);
			if (bottom)
			{
				FormMesh.Poly(w, new[] { a, b, c, d }, Vector3.down, colour);
			}

			FormMesh.End(w);
		}

		public static void BoxAt(PrismWriter w, Vector3 centre, Vector3 size, Color colour, bool bottom = false)
		{
			Box(w, centre - size / 2, centre + size / 2, colour, bottom);
		}

		/// A box standing on a wall: origin is the middle of its base rectangle on the wall's surface, outward points
		/// away from the wall; width runs along the wall, height up it, depth out of it. Five faces (not the one against
		/// the wall). Windows, doors, pilasters and vanes are these.
		public static void WallBox(PrismWriter w, Vector3 origin, Vector3 outward, float width, float height, float depth, Color colour, float lift = 0)
		{
			FormMesh.Begin(w);
			Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
			Vector3 o = origin + Vector3.up * lift;
			Vector3 p00 = o - right * width / 2, p10 = o + right * width / 2;
			Vector3 p01 = p00 + Vector3.up * height, p11 = p10 + Vector3.up * height;
			Vector3 d = outward * depth;
			FormMesh.Poly(w, new[] { p00 + d, p10 + d, p11 + d, p01 + d }, outward, colour);
			FormMesh.Poly(w, new[] { p01, p11, p11 + d, p01 + d }, Vector3.up, colour);
			FormMesh.Poly(w, new[] { p00, p10, p10 + d, p00 + d }, Vector3.down, colour);
			FormMesh.Poly(w, new[] { p00, p01, p01 + d, p00 + d }, -right, colour);
			FormMesh.Poly(w, new[] { p10, p11, p11 + d, p10 + d }, right, colour);
			FormMesh.End(w);
		}

		/// A pane on a wall (glass, a dark opening), its face standing off the surface by depth: a plate 8 mm thick behind its face, not a
		/// sheet (Majeric, 2026-11-20: "not have any planes"), or a face of the solid being written
		public static void WallQuad(PrismWriter w, Vector3 origin, Vector3 outward, float width, float height, float depth, Color colour, float lift = 0)
		{
			Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
			Vector3 o = origin + Vector3.up * lift + outward * depth;
			Vector3[] face = { o - right * width / 2, o + right * width / 2, o + right * width / 2 + Vector3.up * height, o - right * width / 2 + Vector3.up * height };
			if (FormMesh.Inside(w))
			{
				FormMesh.Poly(w, face, outward, colour);
			}
			else
			{
				FormMesh.Slab(w, face, outward, Mathf.Min(0.008f, Mathf.Max(0.002f, depth - 0.002f)), colour, colour);
			}
		}

		/// A window: a frame box standing off the wall with a dark or glazed pane on its face
		public static void Window(PrismWriter w, Vector3 origin, Vector3 outward, float width, float height, float lift, Color frame, Color pane, float depth = 0.12f)
		{
			WallBox(w, origin, outward, width + 0.24f, height + 0.24f, depth, frame, lift - 0.12f);
			WallQuad(w, origin, outward, width, height, depth + 0.012f, pane, lift);
		}

		/// An upright cylinder (a post, a trunk, a drum); rTop below zero means the same as the base
		public static void Cylinder(PrismWriter w, Vector3 baseCentre, float radius, float height, int sides, Color colour, float rTop = -1, bool cap = true)
		{
			if (rTop < 0)
			{
				rTop = radius;
			}

			FormMesh.Begin(w);
			Vector3 up = Vector3.up * height;
			List<Vector3> top = new List<Vector3>(sides);
			for (int k = 0; k < sides; k++)
			{
				float a0 = Mathf.PI * 2 * k / sides, a1 = Mathf.PI * 2 * (k + 1) / sides;
				Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
				Vector3 mid = (d0 + d1).normalized;
				FormMesh.Poly(w, new[] { baseCentre + d0 * radius, baseCentre + d1 * radius, baseCentre + up + d1 * rTop, baseCentre + up + d0 * rTop }, mid, colour);
				top.Add(baseCentre + up + d0 * rTop);
			}

			if (cap && rTop > 0.001f)
			{
				FormMesh.Poly(w, top, Vector3.up, colour);
			}

			FormMesh.End(w);
		}

		/// A rough ball of foliage or a bush: an icosahedron with its points nudged by a seeded jitter
		public static void Blob(PrismWriter w, Vector3 centre, Vector3 radii, Color colour, int seed)
		{
			FormMesh.Begin(w);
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
				float j = 0.88f + 0.24f * Hash(seed, i);
				v[i] = Vector3.Scale(v[i].normalized * j, radii) + centre;
			}

			for (int i = 0; i < f.Length; i += 3)
			{
				Vector3 c = (v[f[i]] + v[f[i + 1]] + v[f[i + 2]]) / 3;
				FormMesh.Poly(w, new[] { v[f[i]], v[f[i + 1]], v[f[i + 2]] }, c - centre, colour);
			}

			FormMesh.End(w);
		}

		/// A hash in 0..1 from a seed and a counter, the same everywhere
		public static float Hash(int seed, int n)
		{
			uint h = unchecked((uint)(seed * 73856093) ^ (uint)(n * 19349663 + 83492791));
			h ^= h >> 13;
			h = unchecked(h * 0x5bd1e995);
			h ^= h >> 15;
			return (h & 0xFFFF) / 65535f;
		}

		/// A doorway's arch as a flat polygon on a wall: width, height to the springing, rise of the arch
		public static void Arch(PrismWriter w, Vector3 origin, Vector3 outward, float width, float springing, float rise, Color colour, float depth)
		{
			Vector3 right = Vector3.Cross(Vector3.up, outward).normalized;
			Vector3 o = origin + outward * depth;
			List<Vector3> pts = new List<Vector3> { o - right * width / 2, o + right * width / 2 };
			const int n = 6;
			for (int k = 0; k <= n; k++)
			{
				float a = Mathf.PI * k / n;
				pts.Add(o + right * Mathf.Cos(a) * width / 2 + Vector3.up * (springing + Mathf.Sin(a) * rise));
			}

			FormMesh.Poly(w, pts, outward, colour);
		}
	}
}
