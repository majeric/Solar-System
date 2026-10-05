using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Catmull-Clark subdivision, as Blender's Subdivision Surface: each level splits every face into quads and
	/// smooths the points, so a coarse cage becomes a rounded surface. Open boundaries are smoothed along themselves
	/// (Blender's default, "All"); points on edges shared by more than two faces stay put. Faces keep their attributes;
	/// new points take their first source point's.
	[GeoNode("Mesh/Subdivision Surface")]
	public class SubdivisionSurfaceNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InInt("Level", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			if (g.Mesh != null)
			{
				g.Mesh = CatmullClark(g.Mesh, Mathf.Clamp(ctx.Int("Level"), 0, 6));
			}
			ctx.Set("Mesh", g);
		}

		public static MeshData CatmullClark(MeshData m, int levels)
		{
			for (var level = 0; level < levels; level++)
			{
				m = Once(m);
			}
			return m;
		}

		private static MeshData Once(MeshData m)
		{
			var edges = m.Edges();
			var pointCount = m.PointCount;
			var centres = new Vector3[m.FaceCount];
			for (var f = 0; f < centres.Length; f++)
			{
				centres[f] = m.FaceCentre(f);
			}

			// Each point's neighbourhood: interior sums (face centres, edge midpoints, edge count) and its boundary neighbours
			var faceSum = new Vector3[pointCount];
			var faceCount = new int[pointCount];
			var midSum = new Vector3[pointCount];
			var edgeCount = new int[pointCount];
			var boundarySum = new Vector3[pointCount];
			var boundaryCount = new int[pointCount];
			var sharp = new bool[pointCount];
			for (var f = 0; f < m.FaceCount; f++)
			{
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var p = m.Corner(f, i);
					faceSum[p] += centres[f];
					faceCount[p]++;
				}
			}

			foreach (var e in edges)
			{
				var (a, b) = e.Key;
				var mid = (m.Positions[a] + m.Positions[b]) * 0.5f;
				midSum[a] += mid;
				midSum[b] += mid;
				edgeCount[a]++;
				edgeCount[b]++;
				if (e.Value.Count == 1)
				{
					boundarySum[a] += m.Positions[b];
					boundarySum[b] += m.Positions[a];
					boundaryCount[a]++;
					boundaryCount[b]++;
				}
				else if (e.Value.Count > 2)
				{
					sharp[a] = true;
					sharp[b] = true;
				}
			}

			var r = new MeshData();
			for (var p = 0; p < pointCount; p++)
			{
				var v = m.Positions[p];
				if (sharp[p] || edgeCount[p] == 0)
				{
					r.Positions.Add(v);
				}
				else if (boundaryCount[p] > 0)
				{
					r.Positions.Add(boundaryCount[p] == 2 ? (6 * v + boundarySum[p]) / 8 : v);
				}
				else
				{
					float n = edgeCount[p];
					var q = faceSum[p] / faceCount[p];
					var rr = midSum[p] / n;
					r.Positions.Add((q + 2 * rr + (n - 3) * v) / n);
				}
			}

			r.PointAttrs.CopyAll(m.PointAttrs);
			var mids = new Dictionary<(int, int), int>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				var n = m.FaceSize[f];
				var centre = r.AddPoint(centres[f]);
				CopyPoint(m, r, m.Corner(f, 0), centre);
				var mid = new int[n];
				for (var i = 0; i < n; i++)
				{
					var a = m.Corner(f, i);
					var b = m.Corner(f, (i + 1) % n);
					var key = a < b ? (a, b) : (b, a);
					if (!mids.TryGetValue(key, out var id))
					{
						var around = edges[key];
						var position = (m.Positions[a] + m.Positions[b]) * 0.5f;
						if (around.Count == 2)
						{
							position = (m.Positions[a] + m.Positions[b] + centres[around[0]] + centres[around[1]]) * 0.25f;
						}
						id = r.AddPoint(position);
						CopyPoint(m, r, a, id);
						mids[key] = id;
					}

					mid[i] = id;
				}

				for (var i = 0; i < n; i++)
				{
					var q = r.AddFace(m.Corner(f, i), mid[i], centre, mid[(i + n - 1) % n]);
					MeshOps.CopyFaceAttrs(m, f, r, q);
				}
			}

			return r;
		}

		private static void CopyPoint(MeshData from, MeshData to, int a, int target)
		{
			foreach (var name in from.PointAttrs.Names)
			{
				var b = to.PointAttrs.Get(name);
				if (b != null)
				{
					b.Data.SetValue(from.PointAttrs.Get(name).Data.GetValue(a), target);
				}
			}
		}
	}
}
