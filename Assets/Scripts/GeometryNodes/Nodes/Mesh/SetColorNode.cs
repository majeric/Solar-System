using UnityEngine;

namespace GeometryNodes
{
	/// The vertex colour on output: stored per face (flat shading's natural unit) or per point
	[GeoNode("Mesh/Set Color")]
	public class SetColorNode : GeoNode
	{
		public override void Define()
		{
			Setting("Domain", "Face", "Face", "Point", "Instance");
			InGeometry();
			InSelection();
			InColor("Color", Color.white);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var domain = ctx.SettingDomain();
			var set = g.Attributes(domain);
			if (set != null)
			{
				var fc = new FieldContext(g, domain, set.Count);
				var sel = ctx.Field("Selection").Bools(fc);
				var col = ctx.Field("Color").Colors(fc);
				var a = set.Get("color")?.Colors() ?? Attribute.Blank(ValueKind.Color, set.Count).Colors();
				for (var i = 0; i < a.Length; i++)
				{
					if (sel[i])
					{
						a[i] = col[i];
					}
				}
				set.Set("color", a);

				// A mesh joined from parts coloured differently keeps its colours on corners (MeshData.Concat), and those
				// win: paint the chosen faces' or points' corners too, or this would not show
				var m = g.Mesh;
				var corner = m?.CornerAttrs.Get("color")?.Colors();
				if (corner != null && (domain == Domain.Face || domain == Domain.Point) && set != m.CornerAttrs)
				{
					for (var f = 0; f < m.FaceCount; f++)
					{
						for (var i = 0; i < m.FaceSize[f]; i++)
					{
						var k = domain == Domain.Face ? f : m.Corner(f, i);
						if (k < sel.Length && sel[k])
						{
							corner[m.FaceStart[f] + i] = col[k];
						}
					}
					}

					m.CornerAttrs.Set("color", corner);
				}
			}

			ctx.Set("Geometry", g);
		}
	}
}
