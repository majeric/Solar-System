using System;
using UnityEngine;

namespace GeometryNodes
{
	/// Euler rotation of a random turn about one axis: the usual "spin each instance a bit"
	[GeoNode("Utility/Rotate Euler")]
	public class RotateEulerNode : GeoNode
	{
		public override void Define()
		{
			InVector("Rotation");
			InVector("Axis", Vector3.up);
			InFloat("Angle");
			InBool("Local", true);
			Out("Rotation", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var rot = ctx.Field("Rotation");
			var axis = ctx.Field("Axis");
			var angle = ctx.Field("Angle");
			var local = ctx.Bool("Local");
			ctx.Set("Rotation", Field.Of(c =>
			{
				var r = rot.Vectors(c);
				var ax = axis.Vectors(c);
				var an = angle.Floats(c);
				var o = new Vector3[c.Count];
				for (var i = 0; i < o.Length; i++)
				{
					var q = Quaternion.Euler(r[i]);
					var turn = Quaternion.AngleAxis(an[i], ax[i].normalized);
					o[i] = (local ? q * turn : turn * q).eulerAngles;
				}

				return o;
			}));
		}
	}
}
