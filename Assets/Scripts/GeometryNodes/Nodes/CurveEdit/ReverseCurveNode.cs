namespace GeometryNodes
{
	/// Runs the selected splines the other way: point order and point attributes reversed (Selection is per spline)
	[GeoNode("Curve/Reverse Curve")]
	public class ReverseCurveNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			InSelection();
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Curve");
			var c = g.Curves;
			if (c != null && c.PointCount > 0)
			{
				var sel = ctx.Field("Selection").Bools(new FieldContext(new Geometry { Curves = c }, Domain.Curve, c.SplineCount));
				var order = new int[c.PointCount];
				for (var k = 0; k < order.Length; k++)
				{
					order[k] = k;
				}
				for (var s = 0; s < c.SplineCount; s++)
				{
					if (!sel[s])
					{
						continue;
					}
					var start = c.SplineStart[s];
					var n = c.SplineSize[s];
					for (var i = 0; i < n; i++)
					{
						order[start + i] = start + n - 1 - i;
					}
				}

				var old = c.Positions.ToArray();
				for (var k = 0; k < order.Length; k++)
				{
					c.Positions[k] = old[order[k]];
				}
				var attrs = new AttributeSet();
				attrs.CopyAll(c.PointAttrs);
				c.PointAttrs.CopyFrom(attrs, order);
			}

			ctx.Set("Curve", g);
		}
	}
}
