using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Vector Rotate")]
	public class VectorRotateNode : GeoNode
	{
		public override void Define()
		{
			InVector("Vector");
			InVector("Center");
			InVector("Axis", Vector3.up);
			InFloat("Angle");
			Out("Vector", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var v = ctx.Field("Vector");
			var centre = ctx.Field("Center");
			var axis = ctx.Field("Axis");
			var angle = ctx.Field("Angle");
			ctx.Set("Vector", Field.Of(c =>
			{
				var x = v.Vectors(c);
				var o = centre.Vectors(c);
				var ax = axis.Vectors(c);
				var an = angle.Floats(c);
				var r = new Vector3[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = o[i] + Quaternion.AngleAxis(an[i], ax[i].normalized) * (x[i] - o[i]);
				}
				return r;
			}));
		}
	}
}
