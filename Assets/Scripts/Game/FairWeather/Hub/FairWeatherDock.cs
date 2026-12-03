using UnityEngine;

namespace FairWeather
{
	/// Fair Weather's despun dock: the hub's end module, on a kinematic body of its own that follows the station and
	/// turns with its steering (the axis leaning sunwards, once an orbit) but not with its spin, so a ship docks at its
	/// airlock as at the Ark's, holding still (Majeric, 2026-12-02, chose this over matching the hub's roll). The
	/// corridor behind the airlock meets the spinning axial tube at the seal, on the axis, where the walls of the two
	/// barely move against each other. Built by FairWeatherHub, in its own space: y along the spin axis, as the habitat's.
	[DefaultExecutionOrder(-850)]
	public class FairWeatherDock : MonoBehaviour, IRotatingFrame, IDockStation
	{
		private FairWeatherHub _hub;
		private Rigidbody _rb;
		private DockTarget _target;

		/// Its hub and body, and its airlock (null in a preview); placed with the station at once
		public void Setup(FairWeatherHub hub, Rigidbody rb, AirlockPort port)
		{
			_hub = hub;
			_rb = rb;
			Port = port;
			Place(true);
			if (port)
			{
				_target = new DockTarget(this);
				NavTargets.Registered.Add(_target);
			}
			Built = true;
		}

		// ---- IDockStation

		public string DockName => "Fair Weather's hub";
		public CelestialBody Body => _hub ? _hub.Body : null;
		public AirlockPort Port { get; private set; }
		public bool Built { get; private set; }
		public float ReachRadius => 60;
		/// On the axis, falling freely with the station: nothing to hold against at the port
		public float DockPull => 0;
		public Vector3 StationCentre => transform.position;

		// ---- IRotatingFrame: the steering only

		public Vector3 AngularVelocity => _hub && _hub.Habitat ? _hub.Habitat.SteeringVelocity : Vector3.zero;
		public Quaternion PhysicsRotation => _rb ? _rb.rotation : transform.rotation;
		private Vector3 Centre => _rb ? _rb.position : transform.position;

		public Vector3 VelocityAt(Vector3 point)
		{
			Vector3 carried = Body ? Body.Velocity : Vector3.zero;
			return carried + Vector3.Cross(AngularVelocity, point - Centre);
		}

		public Vector3 ToLocal(Vector3 point) => Quaternion.Inverse(PhysicsRotation) * (point - Centre);
		public Vector3 ToWorld(Vector3 local) => Centre + PhysicsRotation * local;

		/// Whether a physics position is in the corridor behind the airlock
		public bool InCorridor(Vector3 point)
		{
			Vector3 local = ToLocal(point);
			const float half = FairWeatherHub.DockHalf + 0.15f;
			return Mathf.Abs(local.x) < half && Mathf.Abs(local.z) < half && local.y > FairWeatherHub.SealY - 0.2f && local.y < FairWeatherHub.PortY + 0.1f;
		}

		private void FixedUpdate()
		{
			if (Built)
			{
				Place(TimeWarp.OnRails);
			}
		}

		/// To the station's end-of-step place, its spin taken out: straight there when jumping (set up, on rails, or a
		/// floating-origin shift), else moved there so the physics engine sees the motion
		private void Place(bool jump)
		{
			SpinHabitat habitat = _hub ? _hub.Habitat : null;
			if (!habitat || !_rb)
			{
				return;
			}
			Vector3 position = habitat.TargetPosition;
			Quaternion rotation = habitat.TargetDespunRotation;
			float reach = (Body ? Body.Velocity.magnitude : 0) * Time.fixedDeltaTime * 3 + 50;
			if (jump || (position - _rb.position).sqrMagnitude > reach * reach)
			{
				_rb.position = position;
				_rb.rotation = rotation;
				transform.SetPositionAndRotation(position, rotation);
			}
			else
			{
				_rb.MovePosition(position);
				_rb.MoveRotation(rotation);
			}
		}

		private void OnDestroy()
		{
			if (_target != null)
			{
				NavTargets.Registered.Remove(_target);
			}
		}
	}
}
