using UnityEngine;

namespace GeometryNodes
{
	/// How steep the surface is where each element sits: the angle in degrees between its normal and Up (0 on the
	/// level, 90 on a cliff). On a planet, connect Planet Up. For keeping trees off slopes, paths to the gentle ground.
	[GeoNode("Terrain/Slope")]
	public class SlopeNode : GeoNode
	{
		public override void Define()
		{
			InVector("Up", Vector3.up);
			Out("Angle", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var up = ctx.Field("Up");
			ctx.Set("Angle", Field.Of(c =>
			{
				var angles = new float[c.Count];
				if (c.Geometry == null)
				{
					return angles;
				}
				var normals = MeshOps.Normals(c.Geometry, c.Domain);
				var ups = up.Vectors(c);
				for (var i = 0; i < angles.Length && i < normals.Length; i++)
				{
					angles[i] = Vector3.Angle(normals[i], ups[i]);
				}
				return angles;
			}));
		}
	}
}
