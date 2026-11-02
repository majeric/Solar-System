using System.IO;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// A ring's grid: a regular lattice over a closed strip of floor (GroundSpace's chart), each square cut into two
	/// triangles along the same diagonal as FairWeatherTerrain's mesh, so the facets here are the ground as drawn. Closed
	/// round the ring (the last column of cells joins the first), open at the two walls. Points are in the habitat's own
	/// frame, with the spin axis along +Y. Up is toward the axis, and heights are measured from the floor's flat facets
	public class StripGrid : ISurfaceGrid
	{
		public const string StripKind = "strip";

		public readonly RingStrip Space;

		/// Cells round the ring and across the floor
		public readonly int CellsAlong;
		public readonly int CellsAcross;

		private readonly double cellAlong;
		private readonly double cellAcross;

		public StripGrid(RingStrip space, int cellsAlong, int cellsAcross)
		{
			Space = space;
			CellsAlong = cellsAlong;
			CellsAcross = cellsAcross;
			cellAlong = (double)space.Length / cellsAlong;
			cellAcross = 2.0 * space.HalfWidth / cellsAcross;
		}

		public int CornerCount => CellsAlong * (CellsAcross + 1);

		public int TriangleCount => 2 * CellsAlong * CellsAcross;

		public string Kind => StripKind;

		/// The ring unrolled: its length over the floor's width
		public float MapAspect => Space.Length / (2 * Space.HalfWidth);

		/// The corner at a column round the ring (wrapping) and a row across the floor
		public int Corner(int along, int across)
		{
			int wrapped = (along % CellsAlong + CellsAlong) % CellsAlong;
			return wrapped * (CellsAcross + 1) + across;
		}

		/// Where a corner stands along the ring and across the floor
		public float CornerS(int corner) => (float)(corner / (CellsAcross + 1) * cellAlong);

		public float CornerA(int corner) => (float)(corner % (CellsAcross + 1) * cellAcross) - Space.HalfWidth;

		/// Triangle 2n of cell n lies across the floor from the diagonal, 2n + 1 along the ring from it
		public void Corners(int triangle, out int a, out int b, out int c)
		{
			int cell = triangle / 2;
			int along = cell / CellsAcross;
			int across = cell % CellsAcross;
			a = Corner(along, across);
			if (triangle % 2 == 0)
			{
				b = Corner(along + 1, across + 1);
				c = Corner(along, across + 1);
			}
			else
			{
				b = Corner(along + 1, across);
				c = Corner(along + 1, across + 1);
			}
		}

		public int Locate(Vector3 point, out Vector3 weights)
		{
			Vector3 chart = Space.FromLocal(point);
			double x = chart.x / cellAlong;
			double y = (chart.y + Space.HalfWidth) / cellAcross;
			int along = Mathf.Clamp((int)System.Math.Floor(x), 0, CellsAlong - 1);
			int across = Mathf.Clamp((int)System.Math.Floor(y), 0, CellsAcross - 1);
			float fractionAlong = Mathf.Clamp01((float)(x - along));
			float fractionAcross = Mathf.Clamp01((float)(y - across));
			int cell = along * CellsAcross + across;
			if (fractionAcross >= fractionAlong)
			{
				weights = new Vector3(1 - fractionAcross, fractionAlong, fractionAcross - fractionAlong);
				return 2 * cell;
			}
			weights = new Vector3(1 - fractionAlong, fractionAlong - fractionAcross, fractionAcross);
			return 2 * cell + 1;
		}

		public Vector3 Place(int corner, float height)
		{
			return Space.ToLocal(CornerS(corner), CornerA(corner), height);
		}

		public Vector3 Lift(Vector3 point, float height)
		{
			Vector3 chart = Space.FromLocal(point);
			return Space.ToLocal(chart.x, chart.y, height);
		}

		/// The line up from a point, radial at its angle and its place across the floor, meets the facet's plane at
		/// distance r from the axis, where r = (n · p0 - n.y · a) / (n · radial)
		public float HeightOnFacet(Vector3 point, int a, int b, int c, float heightA, float heightB, float heightC)
		{
			Vector3 pa = Place(a, heightA);
			Vector3 pb = Place(b, heightB);
			Vector3 pc = Place(c, heightC);
			double ax = pb.x - (double)pa.x, ay = pb.y - (double)pa.y, az = pb.z - (double)pa.z;
			double bx = pc.x - (double)pa.x, by = pc.y - (double)pa.y, bz = pc.z - (double)pa.z;
			double nx = ay * bz - az * by;
			double ny = az * bx - ax * bz;
			double nz = ax * by - ay * bx;
			Vector3 chart = Space.FromLocal(point);
			float theta = Space.Theta(chart.x);
			double r = (nx * pa.x + ny * pa.y + nz * pa.z - ny * chart.y) / (nx * System.Math.Cos(theta) + nz * System.Math.Sin(theta));
			return (float)(Space.FacetRadius(theta) - r);
		}

		/// Round the ring across (u 0 is s 0), across the floor up (v 0 the wall at a = -HalfWidth)
		public Vector3 MapPoint(float u, float v)
		{
			return Space.ToLocal(u * Space.Length, (v * 2 - 1) * Space.HalfWidth, 0);
		}

		public Vector2 MapPosition(Vector3 point)
		{
			Vector3 chart = Space.FromLocal(point);
			return new Vector2(chart.x / Space.Length, (chart.y / Space.HalfWidth + 1) / 2);
		}

		public void Write(BinaryWriter writer)
		{
			writer.Write(CellsAlong);
			writer.Write(CellsAcross);
		}

		public static StripGrid Read(BinaryReader reader)
		{
			int along = reader.ReadInt32();
			int across = reader.ReadInt32();
			return new StripGrid(GroundSpace.Ring, along, across);
		}
	}
}
