using UnityEngine;

/// Lift from the shuttle's wings (Majeric, 2026-10-05: "atmospheric lift based on the wings ... I shouldn't have to use
/// the under thrusters for it"). Flying through air, the wings push the craft square to the airflow: more the faster
/// it goes, the thicker the air and the higher the nose is raised against the flow, until they stall (past stallAngle
/// the lift falls away). The airflow is the craft's velocity against the air, which turns with the ground
/// (Surroundings.AirPressure, as the air drag's is); in vacuum there is none. Lifting costs drag (induced drag), and
/// the fins push sideways against a sideslip with a smaller force. Thin-wing numbers: the lift coefficient rises 2 pi
/// per radian of angle of attack.
[RequireComponent(typeof(Ship))]
public class WingLift : MonoBehaviour
{
	[Tooltip("Lift (m/s²) per atm of air, per (m/s)² of airspeed, per unit of lift coefficient: the wings' area over the craft's mass, with half the air's density. 0.004 holds the shuttle up on Humble Abode (12 m/s²) at 100 m/s with the nose about 3 degrees above the flow")]
	public float lift = 0.004f;
	[Tooltip("The fins' share of it, sideways against a sideslip")]
	public float fin = 0.25f;
	[Tooltip("The angle off the airflow (degrees) where the wings stall: past it the lift falls away, to none at twice it")]
	public float stallAngle = 15;
	[Tooltip("Induced drag: this times the lift coefficient times the lift, against the airflow")]
	public float inducedDrag = 0.1f;
	[Tooltip("The most the wings can push (m/s²)")]
	public float maxLift = 40;

	private Rigidbody _rb;

	/// The wings' push last physics step (m/s²; lift, side force and induced drag), and the angle of attack (degrees),
	/// for the HUD and the tests
	public Vector3 Last { get; private set; }
	public float AngleOfAttack { get; private set; }

	private void Awake()
	{
		_rb = GetComponent<Rigidbody>();
	}

	private void FixedUpdate()
	{
		Last = Vector3.zero;
		AngleOfAttack = 0;
		if (!_rb || _rb.isKinematic || TimeWarp.OnRails)
		{
			return;
		}
		float pressure = Surroundings.AirPressure(_rb.position, out Vector3 ground);
		if (pressure <= 0)
		{
			return;
		}

		// The flow in the craft's own frame; the wings only work with it coming from ahead
		Quaternion rotation = _rb.rotation;
		Vector3 air = _rb.linearVelocity - ground;
		Vector3 flow = Quaternion.Inverse(rotation) * air;
		if (flow.z <= 0.5f)
		{
			return;
		}

		// Up and down: the flow in the forward-up plane, its angle under the nose, lift square to it towards the roof
		float alpha = Mathf.Atan2(-flow.y, flow.z);
		float cl = Coefficient(alpha);
		Vector3 up = rotation * new Vector3(0, flow.z, -flow.y).normalized;
		Vector3 push = up * (lift * pressure * (flow.y * flow.y + flow.z * flow.z) * cl);

		// Sideways: the fins against a sideslip
		float beta = Mathf.Atan2(flow.x, flow.z);
		Vector3 across = rotation * new Vector3(flow.z, 0, -flow.x).normalized;
		push -= across * (fin * lift * pressure * (flow.x * flow.x + flow.z * flow.z) * Coefficient(beta));
		push = Vector3.ClampMagnitude(push, maxLift);

		// What lifting costs: drag against the flow
		push -= air.normalized * (push.magnitude * Mathf.Abs(cl) * inducedDrag);
		_rb.AddForce(push, ForceMode.Acceleration);
		Last = push;
		AngleOfAttack = alpha * Mathf.Rad2Deg;
	}

	/// The lift coefficient at an angle off the flow (radians): 2 pi per radian up to the stall, then falling away to
	/// nothing at twice the stall angle
	private float Coefficient(float angle)
	{
		float stall = stallAngle * Mathf.Deg2Rad;
		float a = Mathf.Abs(angle);
		float cl = a <= stall ? 2 * Mathf.PI * a : 2 * Mathf.PI * stall * Mathf.Max(0, 1 - (a - stall) / stall);
		return Mathf.Sign(angle) * cl;
	}
}
