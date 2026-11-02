using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// How the real lakes (WorldLakes) lie on the cells, for what plans by the cell: towns, railways, land use and claims.
	/// They planned from the cells' own hollows (WorldRivers), which missed most of the water: 186 cells, where real lakes
	/// cover a tenth or more of 894 (Majeric, 2026-11-02). Saved by the lakes step, and laid over the rivers as they load
	public class LakeCells
	{
		private const int Magic = 0x4C434C4C;
		private const int Version = 1;

		/// A cell this much under water is a lake's (a share of its area), as its land use and claims go
		public const float HoldsFrom = 0.5f;

		/// A cell this much under water keeps towns and stations off and costs a railway, though what else a cell holds can
		/// still stand round the water
		public const float WetFrom = 0.1f;

		/// The lake with the most water in each cell, or -1
		public readonly int[] Lake;

		/// The share of each cell under any lake
		public readonly float[] Share;

		/// Each lake's surface (m)
		public readonly float[] Surfaces;

		public LakeCells(int[] lake, float[] share, float[] surfaces)
		{
			Lake = lake;
			Share = share;
			Surfaces = surfaces;
		}

		/// Each height grid triangle's water, by how many of its corners are under the surface, given to the cell its middle is in
		public static LakeCells Over(WorldLakes lakes, WorldCells cells)
		{
			float cellArea = cells.Settings.Size * cells.Settings.Size;
			int[] biggest = new int[cells.Count];
			float[] biggestArea = new float[cells.Count];
			float[] wet = new float[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				biggest[c] = -1;
			}
			float[] surfaces = new float[lakes.Lakes.Length];
			Dictionary<int, float> here = new Dictionary<int, float>();
			for (int l = 0; l < lakes.Lakes.Length; l++)
			{
				Lake lake = lakes.Lakes[l];
				surfaces[l] = lake.surface;
				here.Clear();
				for (int t = 0; t + 2 < lake.triangles.Length; t += 3)
				{
					int p = lake.triangles[t], q = lake.triangles[t + 1], r = lake.triangles[t + 2];
					int under = (lake.ground[p] < lake.surface ? 1 : 0) + (lake.ground[q] < lake.surface ? 1 : 0) + (lake.ground[r] < lake.surface ? 1 : 0);
					if (under == 0)
					{
						continue;
					}
					Vector3 a = lake.points[p], b = lake.points[q], d = lake.points[r];
					float area = Vector3.Cross(b - a, d - a).magnitude / 2 * under / 3;
					int cell = cells.CellAt((a + b + d) / 3);
					here.TryGetValue(cell, out float had);
					here[cell] = had + area;
				}
				foreach (KeyValuePair<int, float> entry in here)
				{
					wet[entry.Key] += entry.Value;
					if (entry.Value > biggestArea[entry.Key])
					{
						biggestArea[entry.Key] = entry.Value;
						biggest[entry.Key] = l;
					}
				}
			}
			float[] share = new float[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				share[c] = Mathf.Min(1, wet[c] / cellArea);
			}
			return new LakeCells(biggest, share, surfaces);
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(Lake.Length);
			for (int c = 0; c < Lake.Length; c++)
			{
				writer.Write(Lake[c]);
				writer.Write(Share[c]);
			}
			writer.Write(Surfaces.Length);
			foreach (float surface in Surfaces)
			{
				writer.Write(surface);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static LakeCells FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a lake cells file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"lake cells version {version}, expected {Version}: find the lakes again");
			}
			int count = reader.ReadInt32();
			int[] lake = new int[count];
			float[] share = new float[count];
			for (int c = 0; c < count; c++)
			{
				lake[c] = reader.ReadInt32();
				share[c] = reader.ReadSingle();
			}
			float[] surfaces = new float[reader.ReadInt32()];
			for (int l = 0; l < surfaces.Length; l++)
			{
				surfaces[l] = reader.ReadSingle();
			}
			return new LakeCells(lake, share, surfaces);
		}
	}
}
