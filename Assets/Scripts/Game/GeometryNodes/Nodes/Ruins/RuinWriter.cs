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

		public RuinWriter(bool colliders)
		{
			_collide = colliders;
		}

		public int FaceCount => _w.Mesh.FaceCount;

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
			if (!_collide)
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
