namespace GeometryNodes
{
	/// The "radius" of curve points or points (Set Curve Radius, Mesh to Points), as Blender's Radius: 1 where none is set
	[GeoNode("Input/Radius")]
	public class RadiusNode : GeoNode
	{
		public override void Define() => Out("Radius", ValueKind.Float);

		public override void Run(NodeContext ctx) => ctx.Set("Radius", Field.Of(c =>
		{
			var a = c.Geometry?.Attributes(c.Domain)?.Get("radius");
			if (a != null && a.Count == c.Count)
			{
				return a.Floats();
			}
			var r = new float[c.Count];
			for (var i = 0; i < r.Length; i++)
			{
				r[i] = 1;
			}
			return r;
		}));
	}
}
