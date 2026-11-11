using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace HumbleAbode
{
	/// One mesh's worth of a built thing's faces on one material, made off the main thread: fanned flat (a vertex per corner),
	/// the face's normal and colour on each, uv (1, 0) so the structure shader's glass stays dark (abandoned windows)
	public sealed class MeshArrays
	{
		/// The most vertices one mesh takes (16-bit indices)
		public const int MaxVertices = 60000;

		public int Material;
		public readonly List<Vector3> Vertices = new();
		public readonly List<Vector3> Normals = new();
		public readonly List<Color> Colours = new();
		public readonly List<int> Triangles = new();

		/// A mesh's faces split by material (and into MaxVertices pieces); with a level of detail given (0 near), only
		/// the faces of that level and those with none (a graph's Level of Detail node marks the rest)
		public static List<MeshArrays> Split(MeshData m, int level = -1)
		{
			List<MeshArrays> all = new List<MeshArrays>();
			if (m == null || m.FaceCount == 0)
			{
				return all;
			}
			int[] materials = m.FaceAttrs.Get("material")?.Ints();
			Color[] faceColour = m.FaceAttrs.Get("color")?.Colors();
			Color[] cornerColour = m.CornerAttrs.Get("color")?.Colors();
			Color[] pointColour = m.PointAttrs.Get("color")?.Colors();
			int[] levels = level >= 0 ? m.FaceAttrs.Get(Geometry.LevelAttribute)?.Ints() : null;
			Dictionary<int, MeshArrays> open = new Dictionary<int, MeshArrays>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				int n = m.FaceSize[f];
				if (n < 3 || (levels != null && levels[f] != level))
				{
					continue;
				}
				int material = materials != null ? materials[f] : 0;
				if (!open.TryGetValue(material, out MeshArrays a) || a.Vertices.Count + n > MaxVertices)
				{
					a = new MeshArrays { Material = material };
					open[material] = a;
					all.Add(a);
				}
				Vector3 normal = m.FaceNormal(f);
				int start = a.Vertices.Count;
				for (int i = 0; i < n; i++)
				{
					int c = m.FaceStart[f] + i;
					int p = m.Corners[c];
					a.Vertices.Add(m.Positions[p]);
					a.Normals.Add(normal);
					a.Colours.Add(faceColour != null ? faceColour[f] : cornerColour != null ? cornerColour[c] : pointColour != null ? pointColour[p] : Color.white);
				}
				for (int i = 1; i + 1 < n; i++)
				{
					a.Triangles.Add(start);
					a.Triangles.Add(start + i);
					a.Triangles.Add(start + i + 1);
				}
			}

			return all;
		}

		/// The Unity mesh (main thread)
		public Mesh ToMesh(string name)
		{
			Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
			mesh.SetVertices(Vertices);
			mesh.SetNormals(Normals);
			mesh.SetColors(Colours);
			List<Vector2> uvs = new List<Vector2>(Vertices.Count);
			for (int k = 0; k < Vertices.Count; k++)
			{
				uvs.Add(new Vector2(1, 0));
			}
			mesh.SetUVs(0, uvs);
			mesh.SetTriangles(Triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
