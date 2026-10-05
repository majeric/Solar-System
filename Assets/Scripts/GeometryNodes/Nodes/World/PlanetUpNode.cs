using UnityEngine;

namespace GeometryNodes
{
	/// Up on a round world: the unit direction from the planet's centre through each position, and the Euler
	/// rotation (degrees) turning +Y onto it, the same convention as Align Rotation to Vector, so Instance on Points
	/// stands things upright on a planet or a ring
	[GeoNode("Sample/Planet Up")]
	public class PlanetUpNode : GeoNode
	{
		public override void Define()
		{
			InVector("Centre");
			InVector("Position");
			Out("Up", ValueKind.Vector);
			Out("Rotation", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var centre = ctx.Field("Centre");
			var posConnected = ctx.IsConnected("Position");
			var pos = ctx.Field("Position");
			Vector3[] Up(FieldContext c)
			{
				var p = WorldFields.Positions(c, pos, posConnected);
				var o = centre.Vectors(c);
				var r = new Vector3[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					var d = p[i] - o[i];
					r[i] = d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up;
				}

				return r;
			}

			ctx.Set("Up", Field.Of(c => Up(c)));
			ctx.Set("Rotation", Field.Of(c =>
			{
				var up = Up(c);
				for (var i = 0; i < up.Length; i++)
				{
					up[i] = MeshOps.EulerAligningUp(up[i]);
				}
				return up;
			}));
		}
	}
}
