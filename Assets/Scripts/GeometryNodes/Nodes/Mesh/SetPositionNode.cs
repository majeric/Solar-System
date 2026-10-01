using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Moves points: Position and Offset are fields on the Point domain (so Position defaults to where each
	/// point already is)
	[GeoNode("Geometry/Set Position")]
	public class SetPositionNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InSelection();
			InVector("Position");
			InVector("Offset");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var list = MeshOps.PointList(g);
			if (list != null)
			{
				var fc = new FieldContext(g, Domain.Point, list.Count);
				var sel = ctx.Field("Selection").Bools(fc);
				var pos = ctx.IsConnected("Position") ? ctx.Field("Position").Vectors(fc) : null;
				var off = ctx.Field("Offset").Vectors(fc);
				for (var i = 0; i < list.Count; i++)
				{
					if (!sel[i]) continue;
					list[i] = (pos != null ? pos[i] : list[i]) + off[i];
				}
			}

			if (g.Instances != null && g.Instances.Count > 0 && (g.Mesh == null || g.Mesh.PointCount == 0))
			{
				var fc = new FieldContext(g, Domain.Instance);
				var sel = ctx.Field("Selection").Bools(fc);
				var pos = ctx.IsConnected("Position") ? ctx.Field("Position").Vectors(fc) : null;
				var off = ctx.Field("Offset").Vectors(fc);
				for (var i = 0; i < g.Instances.Count; i++)
				{
					if (!sel[i]) continue;
					var m = g.Instances.Transforms[i];
					var p = (pos != null ? pos[i] : (Vector3)m.GetColumn(3)) + off[i];
					m.SetColumn(3, new Vector4(p.x, p.y, p.z, 1));
					g.Instances.Transforms[i] = m;
				}
			}

			ctx.Set("Geometry", g);
		}
	}
}
