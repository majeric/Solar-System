using UnityEngine;

namespace Layout
{
	/// The shape-specific part of the world layout: a fixed set of triangles over a body's ground. A planet's is the
	/// octahedron sphere (SphereGrid); Fair Weather's will be a strip round the inside of its ring. Everything above
	/// (the heights, the query, the maps, every later layer) reads only this, so it works on either.
	/// Points are in the body's own frame (m). "Up" is away from the ground: outward on a planet, toward the axis on
	/// the ring; heights are measured along it from the grid's base surface.
	public interface ISurfaceGrid
	{
		int CornerCount { get; }

		int TriangleCount { get; }

		/// A triangle's three corners
		void Corners(int triangle, out int a, out int b, out int c);

		/// The triangle a point's up line passes through, and its corners' weights there (summing to 1)
		int Locate(Vector3 point, out Vector3 weights);

		/// Where a corner stands at a height (m) above the base surface
		Vector3 Place(int corner, float height);

		/// The point on a point's up line at a height (m) above the base surface
		Vector3 Lift(Vector3 point, float height);

		/// The height (m) at which a point's up line meets the flat facet through three corners at their heights
		/// (worked in double precision: the corners stand thousands of metres out, and floats there round to millimetres)
		float HeightOnFacet(Vector3 point, int a, int b, int c, float heightA, float heightB, float heightC);

		/// The whole-world map's shape, its width over its height (a planet's, longitude by latitude, is 2)
		float MapAspect { get; }

		/// The point on the base surface a map position shows: u across and v up, each 0 to 1
		Vector3 MapPoint(float u, float v);

		/// Where a point shows on the map: u across and v up, each 0 to 1 (MapPoint's inverse)
		Vector2 MapPosition(Vector3 point);

		/// The grid's kind, for the file ("sphere")
		string Kind { get; }

		void Write(System.IO.BinaryWriter writer);
	}
}
