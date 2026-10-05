using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Ico Sphere")]
	public class IcoSphereNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Radius", 1);
			InInt("Subdivisions", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var r = ctx.Float("Radius");
			var levels = Mathf.Clamp(ctx.Int("Subdivisions"), 0, 6);
			var t = (1 + Mathf.Sqrt(5)) / 2;
			var verts = new List<Vector3>
			{
				new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
				new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
			};
			var faces = new List<int[]>
			{
				new[] { 0, 11, 5 }, new[] { 0, 5, 1 }, new[] { 0, 1, 7 }, new[] { 0, 7, 10 }, new[] { 0, 10, 11 },
				new[] { 1, 5, 9 }, new[] { 5, 11, 4 }, new[] { 11, 10, 2 }, new[] { 10, 7, 6 }, new[] { 7, 1, 8 },
				new[] { 3, 9, 4 }, new[] { 3, 4, 2 }, new[] { 3, 2, 6 }, new[] { 3, 6, 8 }, new[] { 3, 8, 9 },
				new[] { 4, 9, 5 }, new[] { 2, 4, 11 }, new[] { 6, 2, 10 }, new[] { 8, 6, 7 }, new[] { 9, 8, 1 },
			};
			for (var i = 0; i < verts.Count; i++)
			{
				verts[i] = verts[i].normalized;
			}
			for (var level = 0; level < levels; level++)
			{
				var mids = new Dictionary<(int, int), int>();
				int Mid(int a, int b)
				{
					var key = a < b ? (a, b) : (b, a);
					if (mids.TryGetValue(key, out var id))
					{
						return id;
					}
					verts.Add(((verts[a] + verts[b]) * 0.5f).normalized);
					return mids[key] = verts.Count - 1;
				}

				var next = new List<int[]>();
				foreach (var f in faces)
				{
					var a = Mid(f[0], f[1]);
					var b = Mid(f[1], f[2]);
					var c = Mid(f[2], f[0]);
					next.Add(new[] { f[0], a, c });
					next.Add(new[] { f[1], b, a });
					next.Add(new[] { f[2], c, b });
					next.Add(new[] { a, b, c });
				}

				faces = next;
			}

			var m = new MeshData();
			foreach (var v in verts)
			{
				m.Positions.Add(v * r);
			}
			m.PointAttrs.Grow(verts.Count);
			foreach (var f in faces)
			{
				m.AddFace(f);
			}
			ctx.Set("Mesh", new Geometry { Mesh = m });
		}
	}
}
