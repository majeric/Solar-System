using System.Collections.Generic;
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
				for (var i = 0; i < a.Length; i++) if (sel[i]) a[i] = col[i];
				set.Set("color", a);
			}

			ctx.Set("Geometry", g);
		}
	}
}
