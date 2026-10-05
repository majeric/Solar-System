using UnityEngine;

namespace GeometryNodes
{
	/// The Euler rotation (degrees) that turns an axis onto a direction: for standing instances up along a normal
	[GeoNode("Utility/Align Rotation to Vector")]
	public class AlignRotationToVectorNode : GeoNode
	{
		public override void Define()
		{
			Setting("Axis", "Y", "X", "Y", "Z");
			InVector("Rotation");
			InVector("Vector", Vector3.up);
			Out("Rotation", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var axisName = ctx.Setting("Axis");
			var axis = axisName == "X" ? Vector3.right : axisName == "Z" ? Vector3.forward : Vector3.up;
			var rot = ctx.Field("Rotation");
			var vec = ctx.Field("Vector");
			ctx.Set("Rotation", Field.MapVec(rot, vec, (r, v) =>
			{
				if (v.sqrMagnitude < 1e-12f)
				{
					return r;
				}
				return (Quaternion.FromToRotation(axis, v.normalized) * Quaternion.Euler(r)).eulerAngles;
			}));
		}
	}
}
