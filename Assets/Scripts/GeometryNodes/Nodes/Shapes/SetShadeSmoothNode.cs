namespace GeometryNodes
{
	/// Marks faces to be shaded smooth (Blender's Set Shade Smooth): the output averages their normals where they
	/// share points and meet at less than Angle degrees, so curved surfaces (a window, a dome) read as round while
	/// real edges stay crisp. Unmarked faces stay flat, the house style for everything else.
	[GeoNode("Mesh/Set Shade Smooth")]
	public class SetShadeSmoothNode : GeoNode
	{
		public const string Smooth = "smooth";
		public const string AngleAttribute = "smooth_angle";

		public override void Define()
		{
			InGeometry();
			InSelection();
			InBool("Shade Smooth", true);
			InFloat("Angle", 60);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var m = g.Mesh;
			if (m != null && m.FaceCount > 0)
			{
				var fc = new FieldContext(g, Domain.Face);
				var sel = ctx.Field("Selection").Bools(fc);
				var on = ctx.Field("Shade Smooth").Bools(fc);
				var angle = ctx.Field("Angle").Floats(fc);
				var smooth = m.FaceAttrs.Get(Smooth)?.Bools() ?? new bool[m.FaceCount];
				var angles = m.FaceAttrs.Get(AngleAttribute)?.Floats() ?? new float[m.FaceCount];
				for (var f = 0; f < m.FaceCount; f++)
				{
					if (!sel[f])
					{
						continue;
					}
					smooth[f] = on[f];
					angles[f] = angle[f];
				}

				m.FaceAttrs.Set(Smooth, smooth);
				m.FaceAttrs.Set(AngleAttribute, angles);
			}

			ctx.Set("Geometry", g);
		}
	}
}
