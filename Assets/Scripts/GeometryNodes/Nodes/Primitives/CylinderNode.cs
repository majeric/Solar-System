using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Cylinder")]
	public class CylinderNode : GeoNode
	{
		public override void Define()
		{
			InInt("Vertices", 16);
			InInt("Side Segments", 1);
			InFloat("Radius", 1);
			InFloat("Depth", 2);
			InBool("Fill Caps", true);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Bool);
			Out("Side", ValueKind.Bool);
			Out("Bottom", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var r = ctx.Float("Radius");
			var m = ctx.Int("Side Segments") > 1 ? Rings(Mathf.Max(3, ctx.Int("Vertices")), r, ctx.Float("Depth"), ctx.Int("Side Segments"), ctx.Bool("Fill Caps")) : ConeNode.Build(Mathf.Max(3, ctx.Int("Vertices")), r, r, ctx.Float("Depth"), ctx.Bool("Fill Caps"));
			ctx.Set("Mesh", new Geometry { Mesh = m });
			ConeNode.SelectionOutputs(ctx, m);
		}

		/// A cylinder with its side cut into rings (Blender's Side Segments): the same faces as ConeNode.Build's, with
		/// Segments - 1 rings of points between the caps
		private static MeshData Rings(int n, float r, float depth, int segments, bool caps)
		{
			var m = new MeshData();
			var rings = new int[segments + 1][];
			for (var k = 0; k <= segments; k++)
			{
				rings[k] = new int[n];
				var y = -depth * 0.5f + depth * k / segments;
				for (var i = 0; i < n; i++)
				{
					var a = i * Mathf.PI * 2 / n;
					rings[k][i] = m.AddPoint(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
				}
			}

			var sides = new List<bool>();
			var tops = new List<bool>();
			var bottoms = new List<bool>();
			for (var k = 0; k < segments; k++)
			{
				for (var i = 0; i < n; i++)
			{
				var j = (i + 1) % n;
				m.AddFace(rings[k][i], rings[k + 1][i], rings[k + 1][j], rings[k][j]);
				sides.Add(true);
				tops.Add(false);
				bottoms.Add(false);
			}
			}

			if (caps)
			{
				var f = new int[n];
				for (var i = 0; i < n; i++)
				{
					f[i] = rings[segments][n - 1 - i];
				}
				m.AddFace(f);
				sides.Add(false);
				tops.Add(true);
				bottoms.Add(false);
				m.AddFace(rings[0]);
				sides.Add(false);
				tops.Add(false);
				bottoms.Add(true);
			}

			m.FaceAttrs.Set("_side", sides.ToArray());
			m.FaceAttrs.Set("_top", tops.ToArray());
			m.FaceAttrs.Set("_bottom", bottoms.ToArray());
			return m;
		}
	}
}
