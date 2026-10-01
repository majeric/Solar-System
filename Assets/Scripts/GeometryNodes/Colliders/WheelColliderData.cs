using UnityEngine;

namespace GeometryNodes
{
	public sealed class WheelColliderData : ColliderData<WheelCollider>
	{
		public Vector3 Centre;
		public float Radius, Mass, SuspensionDistance, DampingRate, ForceAppPointDistance;
		public float MotorTorque, BrakeTorque, SteerAngle;
		public JointSpring Spring;
		public WheelFrictionCurve ForwardFriction, SidewaysFriction;
		protected override Bounds LocalBounds => new(Centre - Vector3.up * SuspensionDistance * 0.5f,
			new Vector3(Radius * 2, Radius * 2 + SuspensionDistance, Radius * 2));
		protected override void Configure(WheelCollider collider)
		{
			collider.center = Centre;
			collider.radius = Radius;
			collider.mass = Mass;
			collider.suspensionDistance = SuspensionDistance;
			collider.wheelDampingRate = DampingRate;
			collider.forceAppPointDistance = ForceAppPointDistance;
			collider.suspensionSpring = Spring;
			collider.forwardFriction = ForwardFriction;
			collider.sidewaysFriction = SidewaysFriction;
			collider.motorTorque = MotorTorque;
			collider.brakeTorque = BrakeTorque;
			collider.steerAngle = SteerAngle;
		}
	}
}
