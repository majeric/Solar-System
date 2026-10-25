using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// Flat-shaded, vertex-coloured faces gathered off the main thread (a vertex per corner, the face's normal on each),
	/// turned into a Unity mesh on it. Every face is wound to face the way it's told (out), so callers needn't mind
	/// the handedness.
	public sealed class MeshBuf
	{
		public readonly List<Vector3> Vertices = new();
		public readonly List<Vector3> Normals = new();
		public readonly List<Color> Colours = new();
		public readonly List<int> Triangles = new();

		public int TriangleCount => Triangles.Count / 3;

		/// A triangle facing out
		public void Tri(Vector3 a, Vector3 b, Vector3 c, Color colour, Vector3 out_)
		{
			Vector3 n = Vector3.Cross(b - a, c - a);
			if (Vector3.Dot(n, out_) < 0)
			{
				(b, c) = (c, b);
				n = -n;
			}

			n = n.sqrMagnitude > 1e-12f ? n.normalized : out_.normalized;
			int s = Vertices.Count;
			Vertices.Add(a);
			Vertices.Add(b);
			Vertices.Add(c);
			for (int k = 0; k < 3; k++)
			{
				Normals.Add(n);
				Colours.Add(colour);
			}

			Triangles.Add(s);
			Triangles.Add(s + 1);
			Triangles.Add(s + 2);
		}

		/// A quad (corners in order round it) facing out
		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color colour, Vector3 out_)
		{
			Tri(a, b, c, colour, out_);
			Tri(a, c, d, colour, out_);
		}

		/// A box about a centre, its half sizes along right, up and forward (unit vectors)
		public void Box(Vector3 centre, Vector3 right, Vector3 up, Vector3 forward, Vector3 half, Color colour)
		{
			Vector3 x = right * half.x, y = up * half.y, z = forward * half.z;
			Vector3 P(int i, int j, int k) => centre + x * i + y * j + z * k;
			Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), colour, right);
			Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), colour, -right);
			Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), colour, up);
			Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), colour, -up);
			Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), colour, forward);
			Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), colour, -forward);
		}

		/// The Unity mesh (main thread); windowLight is the structure shader's share of lit windows at night (uv.x)
		public Mesh ToMesh(string name, float windowLight = 0)
		{
			Mesh mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
			if (Vertices.Count > 65000)
			{
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			}

			mesh.SetVertices(Vertices);
			mesh.SetNormals(Normals);
			mesh.SetColors(Colours);
			List<Vector2> uvs = new List<Vector2>(Vertices.Count);
			for (int k = 0; k < Vertices.Count; k++)
			{
				uvs.Add(new Vector2(windowLight, 0));
			}

			mesh.SetUVs(0, uvs);
			mesh.SetTriangles(Triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}
	}
}
