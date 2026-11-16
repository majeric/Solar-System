using System;
using System.Collections.Generic;

namespace Heliopause.MeshAnalysis
{
	/// Where a run of triangles came from: an object's mesh, a mesh asset, or a piece of a graph's output
	public sealed class TriangleSource
	{
		public string ObjectName;
		public string MeshName;
		/// Built with a transform that turns it inside out (negative scale): Unity then culls the other side, so the face that
		/// shows is the one opposite its winding
		public bool Mirrored;
	}

	/// Triangles in one shared space (world space for scene objects), each with where it came from: its source, submesh and
	/// index in that submesh. Corners are kept in doubles, three per triangle, in flat arrays that grow by doubling
	public sealed class TriangleSet
	{
		public readonly List<TriangleSource> Sources = new List<TriangleSource>();

		private Double3[] corners = new Double3[48];
		private int[] source = new int[16];
		private int[] submesh = new int[16];
		private int[] index = new int[16];
		private int[] material = new int[16];
		private uint[] colours = new uint[48];

		public int Count { get; private set; }

		public int AddSource(string objectName, string meshName, bool mirrored)
		{
			Sources.Add(new TriangleSource { ObjectName = objectName, MeshName = meshName, Mirrored = mirrored });
			return Sources.Count - 1;
		}

		/// materialKey and the corners' colours (packed, red lowest) say how the triangle is drawn: two triangles of one
		/// material and one colour where they overlap look the same there, so nothing can be seen of their overlapping.
		/// materialKey 0 when not known
		public void Add(int sourceIndex, int submeshIndex, int triangleIndex, Double3 a, Double3 b, Double3 c, int materialKey = 0, uint colourA = 0,
			uint colourB = 0, uint colourC = 0)
		{
			if (Count == source.Length)
			{
				int size = Count * 2;
				Array.Resize(ref corners, size * 3);
				Array.Resize(ref source, size);
				Array.Resize(ref submesh, size);
				Array.Resize(ref index, size);
				Array.Resize(ref material, size);
				Array.Resize(ref colours, size * 3);
			}

			corners[Count * 3] = a;
			corners[Count * 3 + 1] = b;
			corners[Count * 3 + 2] = c;
			source[Count] = sourceIndex;
			submesh[Count] = submeshIndex;
			index[Count] = triangleIndex;
			material[Count] = materialKey;
			colours[Count * 3] = colourA;
			colours[Count * 3 + 1] = colourB;
			colours[Count * 3 + 2] = colourC;
			Count++;
		}

		/// Corner 0, 1 or 2 of a triangle
		public Double3 Corner(int triangle, int corner) => corners[triangle * 3 + corner];

		public int Source(int triangle) => source[triangle];

		public int Submesh(int triangle) => submesh[triangle];

		/// The triangle's index within its submesh
		public int Index(int triangle) => index[triangle];

		/// What the triangle is drawn with, as a key (see Add); 0 when not known
		public int Material(int triangle) => material[triangle];

		/// A corner's colour, packed as it was given
		public uint Colour(int triangle, int corner) => colours[triangle * 3 + corner];
	}
}
