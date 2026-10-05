using UnityEngine;

namespace GeometryNodes
{
	/// A field: whether each element's position lies inside a region face in plan, and that face's "region" id
	/// (-1 outside). Faces are bucketed on a grid, so thousands of points stay quick. Position defaults to the
	/// elements' own positions.
	[GeoNode("Region/Inside Region")]
	public class InsideRegionNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Regions");
			InVector("Position");
			Out("Inside", ValueKind.Bool);
			Out("Region", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var faces = new PlanFaces(ctx.GeometryRead("Regions").Mesh);
			var connected = ctx.IsConnected("Position");
			var position = ctx.Field("Position");

			int[] Find(FieldContext c)
			{
				var p = connected ? position.Vectors(c) : c.Geometry?.Positions(c.Domain);
				var r = new int[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					if (p == null || i >= p.Length)
					{
						r[i] = -1;
						continue;
					}

					var f = faces.Find(new Vector2(p[i].x, p[i].z));
					r[i] = f >= 0 ? faces.Ids[f] : -1;
				}

				return r;
			}

			ctx.Set("Region", Field.Of(Find));
			ctx.Set("Inside", Field.Of(c =>
			{
				var ids = Find(c);
				var r = new bool[ids.Length];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = ids[i] >= 0;
				}
				return r;
			}));
		}
	}
}
