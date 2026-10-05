using UnityEngine;

namespace GeometryNodes
{
	/// Deletes points (or instances, or mesh points) that fall inside a footprint face in plan, or within Margin
	/// of a footprint face's edges or a footprint curve: how scatter keeps out of buildings and off paths
	[GeoNode("Region/Footprint Exclusion")]
	public class FootprintExclusionNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InGeometry("Footprint");
			InFloat("Margin");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var fp = ctx.GeometryRead("Footprint");
			var margin = Mathf.Max(0, ctx.Float("Margin"));
			var faces = new PlanFaces(fp.Mesh);
			var segments = new PlanSegments();
			if (margin > 0)
			{
				if (fp.Mesh != null)
				{
					for (var f = 0; f < faces.Polygons.Count; f++)
					{
						var poly = faces.Polygons[f];
						for (var i = 0; i < poly.Count; i++)
						{
							segments.Add(poly[i], poly[(i + 1) % poly.Count]);
						}
					}
				}

				if (fp.Curves != null)
				{
					var c = fp.Curves;
					for (var s = 0; s < c.SplineCount; s++)
					{
						var n = c.SplineSize[s];
						var last = c.Cyclic[s] ? n : n - 1;
						for (var i = 0; i < last; i++)
						{
							var a = c.Point(s, i);
							var b = c.Point(s, (i + 1) % n);
							segments.Add(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
						}

						if (n == 1)
						{
							segments.Add(new Vector2(c.Point(s, 0).x, c.Point(s, 0).z), new Vector2(c.Point(s, 0).x, c.Point(s, 0).z));
						}
					}
				}
			}

			segments.Build(margin);
			var keep = Field.Of(c =>
			{
				var p = c.Geometry?.Positions(c.Domain);
				var r = new bool[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					if (p == null || i >= p.Length)
					{
						r[i] = true;
						continue;
					}

					var q = new Vector2(p[i].x, p[i].z);
					r[i] = faces.Find(q) < 0 && !segments.Near(q);
				}

				return r;
			});

			if (g.Count(Domain.Point) > 0)
			{
				g = SeparateGeometryNode.Keep(g, Domain.Point, keep, false);
			}

			if (g.Instances != null && g.Instances.Count > 0)
			{
				g = SeparateGeometryNode.Keep(g, Domain.Instance, keep, false);
			}

			ctx.Set("Geometry", g);
		}
	}
}
