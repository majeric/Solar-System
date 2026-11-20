using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Writes a ruin's faces for the ruin nodes (Viaduct, Sea Lighthouse, Launch Gantry, Arcology Frame...): flat
	/// colours, a material per face (the landmarks' slots: Plain, Plants, Stone) and named box colliders. Nothing grows
	/// on the ruins (Majeric, 2026-10-08: the janitors and their drones keep them, as a heritage site is kept): old
	/// stone only weathers (Weathering). Rotations are worked out by hand, not with Unity's Quaternion calls, so the
	/// nodes also run outside Unity (tools/geonodes-harness.py).
	public sealed class RuinWriter
	{
		/// Material slots, as LandmarkGraphs' Plain, Plants and Stone
		public const int Plain = 0, Plants = 1, Stone = 2;

		/// Old timber (the lighthouse cottage's purlin)
		public static readonly Color Bark = new(0.36f, 0.29f, 0.22f);

		/// Old stone's weathering, lerped a little into its tops: a dull grey-green for the lichen and thin moss of a
		/// kept ruin, never the green of a plant (the ruin tests count faces greener than this as overgrowth)
		public static readonly Color Weathering = new(0.47f, 0.50f, 0.40f);

		private readonly PrismWriter _w = new();
		private readonly List<int> _materials = new();
		public readonly List<IColliderData> Colliders = new();
		private readonly bool _collide;

		/// The material the next faces take
		public int Material = Stone;

		/// Which of the ruin's parts the faces and colliders that follow belong to (0: its body), and which part this
		/// writer keeps (-1: every part). A ruin whose pieces stand on the ground by themselves runs its node once a part,
		/// each run keeping its own, so the graph can mark each part's node (Ada3DGroundMarks) while every run draws the
		/// same seed's numbers in the same order
		public int Part, Wanted = -1;

		/// The part no faces belong to: a run wanting it writes nothing, only its Rubble (the points the fallen blocks
		/// stand on, which the graph marks as standing on the ground by themselves)
		public const int RubblePart = 99;

		/// How far each solid's corners are drawn in towards its middle (m), so solids that touch face to face (a wall's
		/// pieces side by side, a tier on the one below) keep a hairline gap and stay closed shells of their own rather
		/// than sharing edges four ways (Majeric, 2026-11-20: every model closed and manifold)
		public const float Inset = 0.001f;

		public RuinWriter(bool colliders)
		{
			_collide = colliders;
		}

		public int FaceCount => _w.Mesh.FaceCount;

		/// Whether what follows is kept (its part is the one wanted)
		public bool Writing => Wanted < 0 || Part == Wanted;

		private void Mark()
		{
			while (_materials.Count < _w.Mesh.FaceCount)
			{
				_materials.Add(Material);
			}
		}

		/// One face through the points, turned to face facing
		public void Polygon(IList<Vector3> points, Vector3 facing, Color colour)
		{
			if (!Writing)
			{
				return;
			}
			_w.Polygon(points, facing, colour);
			Mark();
		}

		/// One face on a given material
		public void Polygon(IList<Vector3> points, Vector3 facing, Color colour, int material)
		{
			int was = Material;
			Material = material;
			Polygon(points, facing, colour);
			Material = was;
		}

		/// A box at centre with its own axes (right and up unit and square to each other) and half sizes, its top
		/// (the +up face) in its own colour and material (-1: the current one)
		public void Box(Vector3 centre, Vector3 right, Vector3 up, Vector3 half, Color side, Color top, int topMaterial = -1)
		{
			half = new Vector3(Shrunk(half.x), Shrunk(half.y), Shrunk(half.z));
			Vector3 forward = Vector3.Cross(right, up);
			Vector3 P(float sx, float sy, float sz) => centre + right * (half.x * sx) + up * (half.y * sy) + forward * (half.z * sz);
			Vector3[] c =
			{
				P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1),
				P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1),
			};
			Polygon(new[] { c[0], c[1], c[2], c[3] }, -up, side);
			Polygon(new[] { c[4], c[5], c[6], c[7] }, up, top, topMaterial < 0 ? Material : topMaterial);
			Polygon(new[] { c[0], c[1], c[5], c[4] }, -forward, side);
			Polygon(new[] { c[3], c[2], c[6], c[7] }, forward, side);
			Polygon(new[] { c[0], c[3], c[7], c[4] }, -right, side);
			Polygon(new[] { c[1], c[2], c[6], c[5] }, right, side);
		}

		/// A half size less the inset, where it's big enough to take it
		private static float Shrunk(float half) => half > 4 * Inset ? half - Inset : half;

		/// A closed solid between two rings of corners (bottom[k] under top[k], each ring in order round it; a ring
		/// may be any outline, a pane's face and its back as well as a block's foot and top): the ends and a side for
		/// each pair of edges, every face turned away from the solid's middle, its top in its own colour and material
		/// (-1: the current one), its bottom in bottomColour (none: the side's), each side in sides[k] where given (the
		/// side from corner k to k + 1). The corners are drawn in by Inset
		public void Prism(IList<Vector3> bottom, IList<Vector3> top, Color side, Color topColour, int topMaterial = -1, Color? bottomColour = null,
			IList<Color> sides = null)
		{
			int n = bottom.Count;
			Vector3 mid = Vector3.zero;
			for (int k = 0; k < n; k++)
			{
				mid += (bottom[k] + top[k]) / (2 * n);
			}
			// Each corner drawn in along the inward normals of the three faces meeting at it, so every face moves in by
			// about Inset whichever way the solid lies (a corner drawn straight towards the middle can move the same way
			// as its neighbour's across a shared face, and the two then still weld)
			Vector3 Newell(IList<Vector3> ring, Vector3 facing)
			{
				Vector3 normal = Vector3.zero;
				for (int k = 0; k < ring.Count; k++)
				{
					normal += Vector3.Cross(ring[k], ring[(k + 1) % ring.Count]);
				}
				if (normal.sqrMagnitude < 1e-14f)
				{
					return Vector3.zero;
				}
				normal = normal.normalized;
				return Vector3.Dot(normal, facing) < 0 ? -normal : normal;
			}
			Vector3 bm0 = Vector3.zero, tm0 = Vector3.zero;
			for (int k = 0; k < n; k++)
			{
				bm0 += bottom[k] / n;
				tm0 += top[k] / n;
			}
			Vector3 axis0 = tm0 - bm0;
			if (axis0.sqrMagnitude < 1e-8f)
			{
				return;
			}
			Vector3 bottomNormal = Newell(bottom, bm0 - mid), topNormal = Newell(top, tm0 - mid);
			Vector3[] sideNormal = new Vector3[n];
			for (int k = 0; k < n; k++)
			{
				int m = (k + 1) % n;
				Vector3[] face = { bottom[k], bottom[m], top[m], top[k] };
				Vector3 centre = (face[0] + face[1] + face[2] + face[3]) / 4;
				Vector3 onAxis = bm0 + axis0 * (Vector3.Dot(centre - bm0, axis0) / axis0.sqrMagnitude);
				sideNormal[k] = Newell(face, centre - onAxis);
			}
			Vector3[] b = new Vector3[n], t = new Vector3[n];
			Vector3 bm = Vector3.zero, tm = Vector3.zero;
			for (int k = 0; k < n; k++)
			{
				Vector3 sides2 = sideNormal[k] + sideNormal[(k + n - 1) % n];
				b[k] = bottom[k] - (bottomNormal + sides2) * Inset;
				t[k] = top[k] - (topNormal + sides2) * Inset;
				bm += b[k] / n;
				tm += t[k] / n;
			}
			if ((tm - bm).sqrMagnitude < 1e-8f)
			{
				return;
			}
			Polygon(b, bm - mid, bottomColour ?? side);
			Polygon(t, tm - mid, topColour, topMaterial < 0 ? Material : topMaterial);
			for (int k = 0; k < n; k++)
			{
				int m = (k + 1) % n;
				Vector3[] face = { b[k], b[m], t[m], t[k] };
				Vector3 centre = (face[0] + face[1] + face[2] + face[3]) / 4;
				// (facing out from the line between the ends' middles, so a long, tilted solid's sides turn the right way)
				Vector3 axis = tm - bm;
				Vector3 onAxis = bm + axis * (Vector3.Dot(centre - bm, axis) / axis.sqrMagnitude);
				Polygon(face, centre - onAxis, sides != null ? sides[k] : side);
			}
		}

		/// A face given a thickness: a thin closed slab whose front is the face, set off ahead of it by proud (m, so it
		/// stands clear of a wall it is painted on), going back thick along the face's own normal (a window's dark pane,
		/// a flag, a pane of glass)
		public void Slab(IList<Vector3> face, Vector3 facing, float thick, Color colour, int material = -1, float proud = 0)
		{
			Vector3 n = Vector3.zero;
			for (int k = 0; k < face.Count; k++)
			{
				n += Vector3.Cross(face[k], face[(k + 1) % face.Count]);
			}
			if (n.sqrMagnitude < 1e-12f)
			{
				return;
			}
			n = n.normalized;
			if (Vector3.Dot(n, facing) < 0)
			{
				n = -n;
			}
			Vector3[] front = new Vector3[face.Count], back = new Vector3[face.Count];
			for (int k = 0; k < face.Count; k++)
			{
				front[k] = face[k] + n * proud;
				back[k] = front[k] - n * thick;
			}
			int was = Material;
			if (material >= 0)
			{
				Material = material;
			}
			Prism(back, front, colour, colour);
			Material = was;
		}

		/// An upright box between two heights, square to the axes
		public void Block(Vector3 min, Vector3 max, Color side, Color top, int topMaterial = -1) =>
			Box((min + max) / 2, Vector3.right, Vector3.up, (max - min) / 2, side, top, topMaterial);

		/// A square-section member from a to b, thick across (a lattice's steel, a dome's rib)
		public void Beam(Vector3 a, Vector3 b, float thick, Color colour, string collider = null)
		{
			Vector3 along = b - a;
			float length = along.magnitude;
			if (length < 1e-4f)
			{
				return;
			}
			along /= length;
			Vector3 reference = Mathf.Abs(along.y) > 0.9f ? Vector3.forward : Vector3.up;
			Vector3 up = Vector3.Cross(Vector3.Cross(along, reference), along).normalized;
			Vector3 half = new Vector3(length / 2, thick / 2, thick / 2);
			Box((a + b) / 2, along, up, half, colour, colour);
			if (collider != null)
			{
				Collide(collider, (a + b) / 2, along, up, half);
			}
		}

		/// A box collider, if colliders are wanted, square to its own axes
		public void Collide(string name, Vector3 centre, Vector3 right, Vector3 up, Vector3 half)
		{
			if (!_collide || !Writing)
			{
				return;
			}
			Colliders.Add(new BoxColliderData
			{
				Name = name, Centre = centre, Size = new Vector3(Mathf.Max(0.05f, 2 * half.x), Mathf.Max(0.05f, 2 * half.y), Mathf.Max(0.05f, 2 * half.z)),
				Rotation = FromAxes(right, up),
			});
		}

		/// An upright box collider between two corners
		public void Collide(string name, Vector3 min, Vector3 max) => Collide(name, (min + max) / 2, Vector3.right, Vector3.up, (max - min) / 2);

		/// The faces as a mesh with their colours and materials
		public MeshData Finish()
		{
			MeshData m = _w.Finish(null);
			m.FaceAttrs.Set("material", _materials.ToArray());
			return m;
		}

		/// The writer's mesh and colliders as a geometry
		public Geometry Geometry()
		{
			Geometry g = new Geometry { Mesh = Finish() };
			g.Colliders.AddRange(Colliders);
			return g;
		}

		public static Color Shade(Color c, float f) => new(c.r * f, c.g * f, c.b * f, c.a);

		/// v turned about a unit axis by an angle (radians), Rodrigues' way
		public static Vector3 Rotate(Vector3 v, Vector3 axis, float angle)
		{
			float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
			return v * c + Vector3.Cross(axis, v) * s + axis * (Vector3.Dot(axis, v) * (1 - c));
		}

		/// The rotation taking x, y and z to right, up and their cross (a unit, square frame), from the matrix by hand
		public static Quaternion FromAxes(Vector3 right, Vector3 up)
		{
			Vector3 f = Vector3.Cross(right, up);
			float m00 = right.x, m01 = up.x, m02 = f.x;
			float m10 = right.y, m11 = up.y, m12 = f.y;
			float m20 = right.z, m21 = up.z, m22 = f.z;
			float trace = m00 + m11 + m22;
			Quaternion q;
			if (trace > 0)
			{
				float s = 0.5f / Mathf.Sqrt(trace + 1);
				q = new Quaternion((m21 - m12) * s, (m02 - m20) * s, (m10 - m01) * s, 0.25f / s);
			}
			else if (m00 > m11 && m00 > m22)
			{
				float s = 2 * Mathf.Sqrt(1 + m00 - m11 - m22);
				q = new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s);
			}
			else if (m11 > m22)
			{
				float s = 2 * Mathf.Sqrt(1 + m11 - m00 - m22);
				q = new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s);
			}
			else
			{
				float s = 2 * Mathf.Sqrt(1 + m22 - m00 - m11);
				q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s);
			}
			return q;
		}

		/// A frame turned by a yaw about up, then tipped by pitch about its right and roll about its forward (degrees)
		public static void Tipped(float yaw, float pitch, float roll, out Vector3 right, out Vector3 up)
		{
			float y = yaw * Mathf.Deg2Rad;
			right = new Vector3(Mathf.Cos(y), 0, -Mathf.Sin(y));
			up = Vector3.up;
			up = Rotate(up, right, pitch * Mathf.Deg2Rad);
			Vector3 forward = Vector3.Cross(right, up);
			right = Rotate(right, forward, roll * Mathf.Deg2Rad);
			up = Rotate(up, forward, roll * Mathf.Deg2Rad);
		}
	}
}
