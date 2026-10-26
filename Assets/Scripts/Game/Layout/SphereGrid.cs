using System.IO;
using UnityEngine;

namespace Layout
{
	/// A planet's grid: the world triangles (its near mesh's own octahedron sphere, corners jittered as drawn) on a
	/// sphere of the planet's radius. Up is straight out from the centre
	public class SphereGrid : ISurfaceGrid
	{
		public const string SphereKind = "sphere";

		public readonly WorldTriangles World;

		/// The planet's radius (m): the base surface heights are measured from
		public readonly float Radius;

		public SphereGrid(WorldTriangles world, float radius)
		{
			World = world;
			Radius = radius;
		}

		/// The grid over jittered corner directions, its triangles SphereMesh's at that resolution
		public SphereGrid(int divisions, float radius, Vector3[] corners) : this(new WorldTriangles(divisions, corners, new SphereMesh(divisions).Triangles), radius)
		{
		}

		public Vector2 MapPosition(Vector3 point)
		{
			Vector3 d = point.normalized;
			float u = Mathf.Atan2(d.x, d.z) / (2 * Mathf.PI) + 0.5f;
			float v = Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) / Mathf.PI + 0.5f;
			return new Vector2(u, v);
		}

		public int CornerCount => World.Corners.Length;

		public int TriangleCount => World.TriangleCount;

		public string Kind => SphereKind;

		public float MapAspect => 2;

		/// Longitude across (u 0.5 is longitude 0, the planet's +z; longitude 90 east is +x), latitude up (v 0 the
		/// south pole, +y north)
		public Vector3 MapPoint(float u, float v)
		{
			double longitude = (u - 0.5) * 2 * System.Math.PI;
			double latitude = (v - 0.5) * System.Math.PI;
			double across = System.Math.Cos(latitude);
			return new Vector3((float)(across * System.Math.Sin(longitude)), (float)System.Math.Sin(latitude), (float)(across * System.Math.Cos(longitude))) * Radius;
		}

		public void Corners(int triangle, out int a, out int b, out int c)
		{
			int i = triangle * 3;
			a = World.Triangles[i];
			b = World.Triangles[i + 1];
			c = World.Triangles[i + 2];
		}

		public int Locate(Vector3 point, out Vector3 weights)
		{
			return World.Locate(point.normalized, out weights);
		}

		public Vector3 Place(int corner, float height)
		{
			return World.Corners[corner] * (Radius + height);
		}

		public Vector3 Lift(Vector3 point, float height)
		{
			return point.normalized * (Radius + height);
		}

		/// The ray out from the centre meets the facet's plane at s · direction, where s = n · p0 / n · direction
		public float HeightOnFacet(Vector3 point, int a, int b, int c, float heightA, float heightB, float heightC)
		{
			Vector3 ca = World.Corners[a];
			Vector3 cb = World.Corners[b];
			Vector3 cc = World.Corners[c];
			double ra = (double)Radius + heightA;
			double rb = (double)Radius + heightB;
			double rc = (double)Radius + heightC;
			double p0x = ca.x * ra, p0y = ca.y * ra, p0z = ca.z * ra;
			double ax = cb.x * rb - p0x, ay = cb.y * rb - p0y, az = cb.z * rb - p0z;
			double bx = cc.x * rc - p0x, by = cc.y * rc - p0y, bz = cc.z * rc - p0z;
			double nx = ay * bz - az * by;
			double ny = az * bx - ax * bz;
			double nz = ax * by - ay * bx;
			double length = System.Math.Sqrt((double)point.x * point.x + (double)point.y * point.y + (double)point.z * point.z);
			double s = (nx * p0x + ny * p0y + nz * p0z) / ((nx * point.x + ny * point.y + nz * point.z) / length);
			return (float)(s - Radius);
		}

		public void Write(BinaryWriter writer)
		{
			writer.Write(World.Divisions);
			writer.Write(Radius);
			writer.Write(World.Corners.Length);
			foreach (Vector3 corner in World.Corners)
			{
				writer.Write(corner.x);
				writer.Write(corner.y);
				writer.Write(corner.z);
			}
		}

		public static SphereGrid Read(BinaryReader reader)
		{
			int divisions = reader.ReadInt32();
			float radius = reader.ReadSingle();
			int count = reader.ReadInt32();
			Vector3[] corners = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				corners[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			}
			return new SphereGrid(divisions, radius, corners);
		}
	}
}
