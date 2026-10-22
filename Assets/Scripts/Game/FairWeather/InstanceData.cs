using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FairWeather
{
	/// One scattered thing: which prototype, where on the ring (ring space), turned about its up, and how big
	public struct Instance
	{
		public ushort prototype;
		public float s, a, h;
		public float yaw;
		public float scale;

		/// Its matrix in the habitat's frame (not including the prototype's own model transform)
		public Matrix4x4 Matrix(GroundSpace space) =>
			Matrix4x4.TRS(space.ToLocal(s, a, h), space.Upright(s, yaw), Vector3.one * scale);
	}

	/// A layer of instances (trees, shrubs, props ...) kept per ring chunk, so a generator can replace just the
	/// chunks it re-ran. Stored as a compact binary file.
	public class InstanceData
	{
		/// The chart the instances are placed in
		public readonly GroundSpace Space;

		public readonly List<Instance>[] Chunks;

		public InstanceData(GroundSpace space)
		{
			Space = space;
			Chunks = new List<Instance>[space.Chunks];
		}

		public List<Instance> Chunk(int chunk) => Chunks[chunk] ??= new List<Instance>();

		public int Count
		{
			get
			{
				int n = 0;
				foreach (List<Instance> c in Chunks)
				{
					n += c?.Count ?? 0;
				}
				return n;
			}
		}

		public void Save(string path)
		{
			using BinaryWriter writer = new BinaryWriter(File.Create(path));
			writer.Write(1);   // format version
			for (int c = 0; c < Space.Chunks; c++)
			{
				List<Instance> list = Chunk(c);
				writer.Write(list.Count);
				foreach (Instance i in list)
				{
					writer.Write(i.prototype);
					writer.Write(i.s);
					writer.Write(i.a);
					writer.Write(i.h);
					writer.Write(i.yaw);
					writer.Write(i.scale);
				}
			}
		}

		public static InstanceData Load(GroundSpace space, byte[] bytes)
		{
			InstanceData data = new InstanceData(space);
			if (bytes == null || bytes.Length < 4)
			{
				return data;
			}
			using BinaryReader reader = new BinaryReader(new MemoryStream(bytes));
			if (reader.ReadInt32() != 1)
			{
				return data;
			}
			for (int c = 0; c < space.Chunks; c++)
			{
				int n = reader.ReadInt32();
				List<Instance> list = data.Chunk(c);
				for (int k = 0; k < n; k++)
				{
					list.Add(new Instance
					{
						prototype = reader.ReadUInt16(),
						s = reader.ReadSingle(),
						a = reader.ReadSingle(),
						h = reader.ReadSingle(),
						yaw = reader.ReadSingle(),
						scale = reader.ReadSingle(),
					});
				}
			}

			return data;
		}

		public static InstanceData Load(GroundSpace space, string path) =>
			File.Exists(path) ? Load(space, File.ReadAllBytes(path)) : new InstanceData(space);
	}
}
