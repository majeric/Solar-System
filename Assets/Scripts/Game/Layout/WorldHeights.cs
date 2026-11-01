using System.IO;
using UnityEngine;

namespace Layout
{
	/// One height per grid corner: the ground the whole layout plans from, and the one place every layer reads it.
	/// Heights are metres above the grid's base surface. The ground is the grid's triangles with their corners at
	/// those heights: flat facets, exactly as the near mesh draws them, so HeightAt agrees with the drawn ground.
	/// Grid-agnostic (ISurfaceGrid): a planet's sphere now, Fair Weather's ring later.
	public class WorldHeights
	{
		private const int Magic = 0x48575048; // "HPWH"
		private const int Version = 2;

		public readonly string Body;

		public readonly ISurfaceGrid Grid;

		/// Each corner's height (m) above the base surface
		public readonly float[] Metres;

		public WorldHeights(string body, ISurfaceGrid grid, float[] metres)
		{
			Body = body;
			Grid = grid;
			Metres = metres;
		}

		/// Where a corner stands
		public Vector3 Position(int corner)
		{
			return Grid.Place(corner, Metres[corner]);
		}

		/// The ground's height (m) under or over a point, on the flat facet its up line passes through
		public float HeightAt(Vector3 point)
		{
			return HeightAt(point, out int _, out Vector3 _);
		}

		/// As HeightAt, also giving the triangle and its corners' weights at the point, for blending other per-corner
		/// values the same way
		public float HeightAt(Vector3 point, out int triangle, out Vector3 weights)
		{
			triangle = Grid.Locate(point, out weights);
			return HeightIn(triangle, point);
		}

		/// The height where a point's up line meets one triangle's facet (across its edges too: the facet's plane)
		public float HeightIn(int triangle, Vector3 point)
		{
			Grid.Corners(triangle, out int a, out int b, out int c);
			return Grid.HeightOnFacet(point, a, b, c, Metres[a], Metres[b], Metres[c]);
		}

		/// The point on the ground under or over a point
		public Vector3 GroundAt(Vector3 point)
		{
			return Grid.Lift(point, HeightAt(point));
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(Body ?? "");
			writer.Write(Grid.Kind);
			Grid.Write(writer);
			writer.Write(Metres.Length);
			foreach (float height in Metres)
			{
				writer.Write(height);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldHeights FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world heights file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world heights version {version}, expected {Version}: bake again");
			}
			string body = reader.ReadString();
			string kind = reader.ReadString();
			ISurfaceGrid grid = kind switch
			{
				SphereGrid.SphereKind => SphereGrid.Read(reader),
				StripGrid.StripKind => StripGrid.Read(reader),
				_ => throw new InvalidDataException($"unknown grid kind {kind}"),
			};
			int count = reader.ReadInt32();
			float[] metres = new float[count];
			for (int i = 0; i < count; i++)
			{
				metres[i] = reader.ReadSingle();
			}
			return new WorldHeights(body, grid, metres);
		}
	}
}
