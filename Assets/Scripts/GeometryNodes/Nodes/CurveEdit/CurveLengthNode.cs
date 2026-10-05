namespace GeometryNodes
{
	/// The total length of a curve's splines (a cyclic spline counts its closing segment)
	[GeoNode("Curve/Curve Length")]
	public class CurveLengthNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			Out("Length", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var c = ctx.GeometryRead("Curve").Curves;
			var total = 0f;
			if (c != null)
			{
				for (var s = 0; s < c.SplineCount; s++)
				{
					total += c.Length(s);
				}
			}
			ctx.Set("Length", total);
		}
	}
}
