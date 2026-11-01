using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Flies the navigation station's plan (NavPlan) once it's engaged, with the ship's own thrust (thrustStrength): a
/// little before each burn the ship turns to face the burn's direction (its turning isn't Newtonian, so it simply
/// turns), then fires centred on the burn's moment, and stops when it has delivered the planned change of velocity.
///
/// The direction is the one the predictor works out for the burn's moment (a short prediction up to it, refreshed a
/// few times a second until the firing starts), held fixed in space while it fires; what's delivered is counted from
/// the thrust applied, so the burn ends on the planned change, not on the clock. A finite burn centred on the
/// moment lands where the instant one would, to first order. A circularising burn (a capture's second) is aimed again
/// half a minute before its turn starts, at the periapsis or apoapsis of the flight as actually flown, since the burns
/// before it never land exactly where planned. Only the machine that flies the ship flies the plan
/// (in a multiplayer game, CrewPlan says who); the pilot's own thrust takes over and disengages it.
public class NavAutopilot : MonoBehaviour
{
	public enum Phase { Off, Waiting, Turning, Firing }

	[Tooltip("How fast the ship turns to a burn's direction (degrees a second)")]
	public float turnRate = 30;
	[Tooltip("The turn starts this long before the firing (s): time to turn round and settle")]
	public float lead = 10;
	[Tooltip("Burns smaller than this (m/s) are skipped")]
	public float smallest = 0.05f;
	[Tooltip("Pointing within this of the burn's direction (degrees), it fires")]
	public float aimedWithin = 0.5f;

	/// What it's doing, for the planner's readout
	public Phase Now { get; private set; }
	public string Status { get; private set; } = "";
	/// For the tests: burns flown, and the last one's planned and delivered change of velocity (m/s) and when its
	/// firing started and ended (the game's clock)
	public int BurnsFlown { get; private set; }
	public double LastPlanned, LastDelivered, LastStarted, LastEnded;
	/// Circularising burns aimed again, and the last one's shift in time (s) and change of velocity (m/s)
	public int Reaimed { get; private set; }
	public double LastReaimShift, LastReaimChange;

	private Ship _ship;
	private OrbitTeleport _messages;
	private Task<Trajectory> _job;
	private PlannedBurn _jobFor, _targetFor;
	private float _nextRequest;
	// The burn's change of velocity in space (the solar system's frame) and the body it's round
	private Vector3d _target;
	private CelestialBody _body;
	private bool _hasTarget;
	private double _delivered;
	private Quaternion _held;
	private bool _turning;
	private float _manualFor;
	// Aiming a circularising burn again: the prediction (a coast from now to past it), the burn it's for, and the
	// moment of the burn last aimed (once per burn)
	private Task<Trajectory> _aimJob;
	private PlannedBurn _aimFor;
	private double _aimedAt = double.NaN;

	/// This machine flies the ship (not following another player's)
	public bool Flies => _ship && _ship == Ship.Flown && !_ship.IsFollowing && !CrewPlan.NotFlyer;

	/// The next burn's moments by the game clock: when the turn for it starts, when it fires, and how long it fires
	/// (false if there's none). For the countdowns at the stations and the time warp
	public bool NextBurn(out double turnAt, out double fireAt, out double seconds)
	{
		turnAt = fireAt = seconds = 0;
		if (!_ship || NavPlan.Burns.Count == 0)
		{
			return false;
		}
		PlannedBurn burn = NavPlan.Burns[0];
		seconds = burn.DeltaV.magnitude / Mathf.Max(_ship.thrustStrength, 1e-3f);
		fireAt = burn.At - 0.5 * seconds;
		turnAt = fireAt - lead;
		return true;
	}

	private void Awake()
	{
		_ship = GetComponent<Ship>();
		_messages = GetComponent<OrbitTeleport>();
	}

	private void OnDisable() => Stop();

	private void Update()
	{
		// The burn's direction: from a prediction made here, on the main thread's copy of the scene (in Update, where
		// the rigidbodies' state is the latest physics step's: Capture's moment), and solved on a worker
		if (_job != null && _job.IsCompleted)
		{
			if (_job.Status == TaskStatus.RanToCompletion && Now != Phase.Firing)
			{
				Trajectory t = _job.Result;
				if (t.BurnIndices.Count > 0)
				{
					int i = t.BurnIndices[0];
					_target = t.Points[i].Velocity - t.Points[i - 1].Velocity;
					int dominant = t.Points[i - 1].Dominant;
					_body = dominant >= 0 && dominant < t.Bodies.Length ? t.Bodies[dominant] : null;
					_targetFor = _jobFor;
					_hasTarget = _body;
				}
			}

			_job = null;
		}

		FollowAim();
		if (!NavPlan.Engaged || !Flies || NavPlan.Burns.Count == 0 || Now is Phase.Firing or Phase.Off)
		{
			return;
		}
		PlannedBurn burn = NavPlan.Burns[0];
		double now = GameClock.Now;
		double start = burn.At - 0.5 * burn.DeltaV.magnitude / Mathf.Max(_ship.thrustStrength, 1e-3f);
		if (burn.Kind != PlannedBurn.Fixed && burn.At != _aimedAt && _aimJob == null && now >= start - lead - 30 && now < start - lead - 2)
		{
			TrajectoryPredictor.Snapshot aim = TrajectoryPredictor.Capture(_ship, burn.At - now + 120, null);
			_aimFor = burn;
			_aimJob = Task.Run(() => TrajectoryPredictor.Solve(aim));
		}

		if (now < start - lead - 2 || _job != null || Time.unscaledTime < _nextRequest)
		{
			return;
		}
		_nextRequest = Time.unscaledTime + 0.25f;
		double ahead = burn.At - now;
		TrajectoryPredictor.Snapshot snapshot = TrajectoryPredictor.Capture(_ship, System.Math.Max(ahead, 0) + 1, new[] { new Burn { Time = ahead, DeltaV = burn.DeltaV } });
		_jobFor = burn;
		_job = Task.Run(() => TrajectoryPredictor.Solve(snapshot));
	}

	private void FixedUpdate()
	{
		if (!_ship)
		{
			return;
		}
		IReadOnlyList<PlannedBurn> burns = NavPlan.Burns;
		double now = GameClock.Now;
		float dt = Time.fixedDeltaTime;

		// A burn whose moment has passed unflown is dropped, on every machine (whoever flies it removes it when done)
		if (Now != Phase.Firing && burns.Count > 0)
		{
			PlannedBurn b = burns[0];
			if (now > b.At + 0.5 * b.DeltaV.magnitude / Mathf.Max(_ship.thrustStrength, 1e-3f) + 1)
			{
				NavPlan.Drop(0);
				if (NavPlan.Engaged && Flies)
				{
					Say("Autopilot: a burn was missed");
				}
				return;
			}
		}

		if (!NavPlan.Engaged || !Flies || burns.Count == 0)
		{
			if (Now != Phase.Off && NavPlan.Burns.Count == 0 && BurnsFlown > 0 && Flies)
			{
				Status = "Plan flown";
			}
			Stop();
			return;
		}

		// The pilot's own thrust (held a moment) takes over (while it flies the pilot's keys are locked, Ship.LockedOut,
		// so this is a crewmate's or a test's)
		_manualFor = _ship.HasThrustInput ? _manualFor + dt : 0;
		if (_manualFor > 0.15f)
		{
			NavPlan.Engage(false);
			Stop();
			Say("Autopilot off - manual control");
			return;
		}

		PlannedBurn burn = burns[0];
		float size = burn.DeltaV.magnitude;
		if (size < smallest)
		{
			NavPlan.Remove(0);
			return;
		}

		float thrust = Mathf.Max(_ship.thrustStrength, 1e-3f);
		double start = burn.At - 0.5 * size / thrust;
		if (Now != Phase.Firing)
		{
			if (now < start - lead)
			{
				Now = Phase.Waiting;
				_turning = false;
				Status = $"Next burn in {NavHologram.FormatTime(start - now)}";
				return;
			}

			Now = Phase.Turning;
			bool known = _hasTarget && _targetFor.At == burn.At && _targetFor.DeltaV == burn.DeltaV;
			if (!known)
			{
				Status = "Working out the burn";
				return;
			}

			Vector3 direction = Direction();
			Turn(direction);
			bool aimed = Vector3.Angle(_ship.Rigidbody.rotation * Vector3.forward, direction) < aimedWithin;
			Status = now < start ? $"Turning for the burn: fires in {NavHologram.FormatTime(start - now)}" : "Turning for the burn (late)";
			// The step from now - dt to now is the first that fires (centred on its moment within half a step)
			if (!aimed || now < start + 0.5 * dt)
			{
				return;
			}
			Now = Phase.Firing;
			_delivered = 0;
			LastStarted = now - dt;
			_ship.Unpark();
		}

		// Firing: along the burn's direction, the last step only what's left
		Vector3 along = Direction();
		double total = System.Math.Sqrt(_target.SqrMagnitude);
		double left = total - _delivered;
		double acceleration = System.Math.Min(thrust, left / dt);
		_ship.Rigidbody.AddForce(along * (float)acceleration, ForceMode.Acceleration);
		_delivered += acceleration * dt;
		Turn(along);
		_ship.AutoFiring = true;
		left = total - _delivered;
		Status = $"Firing: {left:F1} m/s to go";
		if (left > 1e-6)
		{
			// What's still to come, as a burn now, for the predictions (relative to the burn's body)
			Vector3d r = new Vector3d(_ship.Rigidbody.position) - _body.SimPosition;
			Vector3d v = new Vector3d(_ship.Velocity) - _body.SimVelocity;
			NavPlan.Flying(true, TrajectoryPredictor.BurnComponents(r, v, _target * (left / total)));
			return;
		}

		LastPlanned = size;
		LastDelivered = _delivered;
		LastEnded = now;
		BurnsFlown++;
		NavPlan.Flying(false);
		_ship.AutoFiring = false;
		Now = Phase.Turning;
		_hasTarget = false;
		NavPlan.Remove(0);
		if (NavPlan.Burns.Count == 0)
		{
			Say("Autopilot: plan flown");
		}
	}

	/// The circularising burn moved to the nearest periapsis (or apoapsis) of the flight as flown, and worked out again
	/// there
	private void FollowAim()
	{
		if (_aimJob == null || !_aimJob.IsCompleted)
		{
			return;
		}
		Trajectory t = _aimJob.Status == TaskStatus.RanToCompletion ? _aimJob.Result : null;
		_aimJob = null;
		_aimedAt = _aimFor.At;
		if (t == null || NavPlan.Burns.Count == 0)
		{
			return;
		}
		PlannedBurn burn = NavPlan.Burns[0];
		// Changed meanwhile (the navigator dragging it): theirs stands
		if (burn.At != _aimFor.At || burn.DeltaV != _aimFor.DeltaV)
		{
			return;
		}
		List<int> apsides = burn.Kind == PlannedBurn.CirculariseAtPeriapsis ? t.Periapses : t.Apoapses;
		int best = -1;
		double gap = 120.0;
		foreach (int i in apsides)
		{
			double d = System.Math.Abs(t.StartTime + t.Points[i].Time - burn.At);
			if (d >= gap)
			{
				continue;
			}
			gap = d;
			best = i;
		}

		if (best < 0)
		{
			return;
		}
		double at = t.StartTime + t.Points[best].Time;
		Vector3 deltaV = NavPlanOutcome.CircularisingBurn(t, best);
		LastReaimShift = at - burn.At;
		LastReaimChange = (deltaV - burn.DeltaV).magnitude;
		Reaimed++;
		_aimedAt = at;
		NavPlan.Set(0, at, deltaV);
	}

	private Vector3 Direction()
	{
		double length = System.Math.Sqrt(_target.SqrMagnitude);
		return length > 0 ? (_target / length).ToVector3() : _ship.Rigidbody.rotation * Vector3.forward;
	}

	/// Towards the direction at the turn rate, nose first, keeping the roll it has as far as it can
	private void Turn(Vector3 direction)
	{
		if (!_turning)
		{
			_held = _ship.Rigidbody.rotation;
			_turning = true;
		}

		Vector3 up = _held * Vector3.up;
		if (Mathf.Abs(Vector3.Dot(up, direction)) > 0.99f)
		{
			up = _held * Vector3.back;
		}
		Quaternion wanted = Quaternion.LookRotation(direction, up);
		_held = Quaternion.RotateTowards(_held, wanted, turnRate * Time.fixedDeltaTime);
		_ship.HoldRotation(_held);
	}

	private void Stop()
	{
		if (Now == Phase.Firing)
		{
			NavPlan.Flying(false);
		}
		if (_ship)
		{
			_ship.AutoFiring = false;
		}
		_turning = false;
		_manualFor = 0;
		if (Now != Phase.Off && Status != "Plan flown")
		{
			Status = "";
		}
		Now = Phase.Off;
	}

	private void Say(string text)
	{
		if (_messages)
		{
			_messages.ShowMessage(text);
		}
		Status = text;
	}
}
