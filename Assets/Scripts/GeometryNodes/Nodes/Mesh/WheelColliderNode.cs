using UnityEngine;

namespace GeometryNodes
{
	/// Place under a vehicle Rigidbody to use Unity's suspension and tyre simulation.
	[GeoNode("Geometry/Wheel Collider")]
	public class WheelColliderNode : ColliderNode<WheelColliderData>
	{
		protected override void DefineCollider()
		{
			InVector("Offset");
			InFloat("Radius", 0.5f);
			InFloat("Mass", 20);
			InFloat("Suspension Distance", 0.3f);
			InFloat("Spring", 35000);
			InFloat("Damper", 4500);
			InFloat("Target Position", 0.5f);
			InFloat("Wheel Damping Rate", 0.25f);
			InFloat("Force App Point Distance");
			InFloat("Motor Torque");
			InFloat("Brake Torque");
			InFloat("Steer Angle");
			FrictionInputs("Forward", 0.4f, 0.8f);
			FrictionInputs("Sideways", 0.2f, 0.5f);
		}
		private void FrictionInputs(string prefix, float extremum, float asymptote)
		{
			InFloat(prefix + " Extremum Slip", extremum);
			InFloat(prefix + " Extremum Value", 1);
			InFloat(prefix + " Asymptote Slip", asymptote);
			InFloat(prefix + " Asymptote Value", 0.5f);
			InFloat(prefix + " Stiffness", 1);
		}
		private static WheelFrictionCurve Friction(NodeContext ctx, string prefix)
		{
			var extremum = Mathf.Max(0.001f, ctx.Float(prefix + " Extremum Slip"));
			return new WheelFrictionCurve
			{
				extremumSlip = extremum,
				extremumValue = Mathf.Max(0, ctx.Float(prefix + " Extremum Value")),
				asymptoteSlip = Mathf.Max(extremum, ctx.Float(prefix + " Asymptote Slip")),
				asymptoteValue = Mathf.Max(0, ctx.Float(prefix + " Asymptote Value")),
				stiffness = Mathf.Max(0, ctx.Float(prefix + " Stiffness")),
			};
		}
		protected override WheelColliderData CreateCollider(NodeContext ctx, Geometry geometry)
		{
			return new WheelColliderData
			{
				Centre = geometry.Bounds().center + ctx.Vector("Offset"), Radius = Mathf.Max(0.001f, ctx.Float("Radius")),
				Mass = Mathf.Max(0.001f, ctx.Float("Mass")), SuspensionDistance = Mathf.Max(0, ctx.Float("Suspension Distance")),
				DampingRate = Mathf.Max(0.001f, ctx.Float("Wheel Damping Rate")), ForceAppPointDistance = ctx.Float("Force App Point Distance"),
				Spring = new JointSpring { spring = Mathf.Max(0, ctx.Float("Spring")), damper = Mathf.Max(0, ctx.Float("Damper")),
					targetPosition = Mathf.Clamp01(ctx.Float("Target Position")) },
				ForwardFriction = Friction(ctx, "Forward"), SidewaysFriction = Friction(ctx, "Sideways"),
				MotorTorque = ctx.Float("Motor Torque"), BrakeTorque = Mathf.Max(0, ctx.Float("Brake Torque")), SteerAngle = ctx.Float("Steer Angle"),
			};
		}
	}
}
