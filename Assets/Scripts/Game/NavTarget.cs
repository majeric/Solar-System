using System.Collections.Generic;
using UnityEngine;

/// What kind of place a navigation target is: the cockpit shows each a little differently, and the autopilot parks
/// in orbit round a body but holds off anything smaller
public enum NavTargetKind
{
	Body,
	Dock,
	Rock
}

/// Something the ship can lock onto, mark, chart and fly to: a celestial body, or a place that isn't one (the space
/// elevator's dock, a hill in the asteroid belt). Everything is read from the physics pose (where the ship's physics
/// sees things), never cached in world space, so the floating origin can move the world under it at any time.
public abstract class NavTarget
{
	public abstract NavTargetKind Kind { get; }
	public abstract string Name { get; }

	/// Still in the world (the elevator is built a second after load; the belt may be switched off on a weak GPU)
	public abstract bool Exists { get; }

	/// Its centre (a place's reference point: the dock's pad) in world space
	public abstract Vector3 Position { get; }

	/// Its size: for the brackets round it, aiming at it, and its surface for distances
	public abstract float Radius { get; }

	/// The celestial body it belongs to, for code that needs one (frames, gravity, air, the debug jump): the body
	/// itself, the dock's planet, or null for a rock of the belt, which isn't a body
	public abstract CelestialBody Body { get; }

	/// Velocity of its own material at a point near it: what the ship must match to hold still against it (a turning
	/// planet's ground and the dock on it move with the turning, so this differs from the centre's velocity)
	public abstract Vector3 VelocityAt(Vector3 point);

	/// Distance from a point to its surface (to a place's reference point, which is its surface)
	public virtual float SurfaceDistance(Vector3 point) => (Position - point).magnitude - Radius;

	/// Where the autopilot waits off a place rather than parking in orbit (bodies return false: they get an orbit).
	/// The point, its velocity, its acceleration (fed forward, so the ship keeps pace with a point that turns with a
	/// planet or follows an orbit instead of lagging behind it) and the way out from the place (the ship's up there)
	public virtual bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
	{
		point = velocity = acceleration = up = Vector3.zero;
		return false;
	}

	/// Round the place itself, what the autopilot's path must keep clear of on the way to the hold point
	public virtual float ClearanceRadius => Radius * 1.05f;

	/// Shown when the autopilot arrives at the hold point and hands over
	public virtual string HoldMessage => $"Holding off {Name} - fly in by hand";
}

/// A celestial body as a target: everything the cockpit did with bodies before, through the same interface
public class BodyTarget : NavTarget
{
	private readonly CelestialBody _body;

	public BodyTarget(CelestialBody body)
	{
		_body = body;
	}

	public override NavTargetKind Kind => NavTargetKind.Body;
	public override string Name => _body ? _body.bodyName : "";
	public override bool Exists => _body;
	public override Vector3 Position => _body.Position;
	public override float Radius => _body.radius;
	public override CelestialBody Body => _body;
	public override Vector3 VelocityAt(Vector3 point) => _body.VelocityAt(point);
}

/// The space elevator's dock: its pad faces out into space just below geostationary height and turns with the planet.
/// The autopilot holds off it, 200 m out from the pad and to one side of the ribbon (which runs up through the pad's
/// centre to the counterweight), matching the turning, and leaves the landing to the pilot.
public class DockTarget : NavTarget
{
	/// How far out from the pad the autopilot holds, and how far to one side of the ribbon (along the equator, where
	/// the ribbon is edge on), over the pad's landing ring
	public const float HoldHeight = 200;
	public const float HoldAside = 30;

	private readonly SpaceElevator _elevator;

	public DockTarget(SpaceElevator elevator)
	{
		_elevator = elevator;
	}

	public SpaceElevator Elevator => _elevator;
	public override NavTargetKind Kind => NavTargetKind.Dock;
	public override string Name => $"Elevator dock ({(_elevator && _elevator.Body ? _elevator.Body.bodyName : "")})";
	public override bool Exists => _elevator && _elevator.Built && _elevator.Body;
	public override float Radius => SpaceElevator.PadRadius;
	public override CelestialBody Body => _elevator ? _elevator.Body : null;

	/// Well round the hub and the pad's rim, but inside the hold point (which is about 200 m from the pad's centre)
	public override float ClearanceRadius => SpaceElevator.PadRadius * 1.6f;

	public override string HoldMessage => "Holding off the elevator dock - land by hand";

	public override Vector3 Position => _elevator.TryGetPad(out var centre, out _, out _) ? centre : _elevator.DockWorld;

	public override Vector3 VelocityAt(Vector3 point) => _elevator.Body.VelocityAt(point);

	/// The pad is where you land, so the distance to it is to its centre
	public override float SurfaceDistance(Vector3 point) => (Position - point).magnitude;

	public override bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
	{
		var frame = Exists ? RotatingFrame.Of(_elevator.Body) : null;
		if (frame == null || !_elevator.TryGetPad(out var centre, out up, out var east))
		{
			point = velocity = acceleration = up = Vector3.zero;
			return false;
		}

		var body = _elevator.Body;
		point = centre + up * HoldHeight + east * HoldAside;
		velocity = frame.VelocityAt(point);
		// The planet's own fall (round the sun, pulled by its neighbours) plus the turning's centripetal pull on a point
		// that goes round with it
		var omega = frame.AngularVelocity;
		acceleration = NBodySimulation.CalculateAcceleration(body.Position, body) + Vector3.Cross(omega, Vector3.Cross(omega, point - body.Position));
		return true;
	}
}

/// One of the asteroid belt's hills (the first rocks of the belt, each at the heart of a family of rubble). Not a
/// body: a Kepler orbit round the sun. Charted through the telescope like a body. Behind NavTargets.BeltHills.
public class RockTarget : NavTarget
{
	/// How far off the rock's sunlit surface the autopilot holds (as the belt's own debug teleport does)
	public const float HoldClearance = 300;

	private readonly Asteroids.AsteroidBelt _belt;
	private readonly int _index;

	public RockTarget(Asteroids.AsteroidBelt belt, int index)
	{
		_belt = belt;
		_index = index;
	}

	public int Index => _index;
	public override NavTargetKind Kind => NavTargetKind.Rock;
	public override string Name => $"Belt hill {_index + 1}";
	public override bool Exists => _belt && _belt.isActiveAndEnabled && _belt.Sun && _belt.Orbits != null && _index < _belt.Orbits.Length;
	public override float Radius => _belt.Orbits[_index].radius;
	public override CelestialBody Body => null;

	public override Vector3 Position
	{
		get
		{
			_belt.RockState(_index, out var position, out _);
			return position;
		}
	}

	/// A rock's spin is slow and it's hardly round, so matching its centre's velocity is what holding still means
	public override Vector3 VelocityAt(Vector3 point)
	{
		_belt.RockState(_index, out _, out var velocity);
		return velocity;
	}

	public override bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
	{
		if (!Exists)
		{
			point = velocity = acceleration = up = Vector3.zero;
			return false;
		}

		_belt.RockState(_index, out var position, out velocity);
		var toSun = _belt.Sun.Position - position;
		up = toSun.normalized;
		point = position + up * (Radius + HoldClearance);
		// The rocks feel only the sun (they follow Kepler orbits round it)
		acceleration = toSun * (Universe.gravitationalConstant * _belt.Sun.Mass / Mathf.Pow(toSun.magnitude, 3));
		return true;
	}
}

/// Every target there is: the bodies, and the known places. The wrappers are made once and kept, so a target can be
/// compared by reference (the HUD's lock, the aimed target and the list are all the same objects).
public static class NavTargets
{
	/// Let the asteroid belt's hills be targets (marked, charted through the telescope, flown to). Off by default:
	/// set it from the console or a debug tool to try it
	public static bool BeltHills = false;

	private static readonly Dictionary<CelestialBody, BodyTarget> _bodies = new();
	private static readonly List<NavTarget> _all = new();
	private static readonly List<NavTarget> _places = new();
	private static DockTarget _dock;
	private static RockTarget[] _rocks;

	/// Statics outlive a scene (and play mode, with domain reload off): start clean
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		_bodies.Clear();
		_all.Clear();
		_places.Clear();
		_dock = null;
		_rocks = null;
	}

	/// The target for a body (the same object every time)
	public static NavTarget Of(CelestialBody body)
	{
		if (!body)
		{
			return null;
		}

		if (!_bodies.TryGetValue(body, out var target))
		{
			target = new BodyTarget(body);
			_bodies[body] = target;
		}

		return target;
	}

	/// The space elevator's dock, once it's built
	public static NavTarget Dock
	{
		get
		{
			var elevator = SpaceElevator.Instance;
			if (!elevator)
			{
				return null;
			}

			if (_dock == null || _dock.Elevator != elevator)
			{
				_dock = new DockTarget(elevator);
			}

			return _dock.Exists ? _dock : null;
		}
	}

	/// The places that aren't bodies, as they are right now
	public static List<NavTarget> Places
	{
		get
		{
			_places.Clear();
			var dock = Dock;
			if (dock != null)
			{
				_places.Add(dock);
			}

			if (BeltHills)
			{
				var belt = Asteroids.AsteroidBelt.Instance;
				if (belt && belt.Orbits != null)
				{
					var count = Mathf.Min(belt.settings.hills, belt.Orbits.Length);
					if (_rocks == null || _rocks.Length != count || (count > 0 && _rocks[0].Exists == false))
					{
						_rocks = new RockTarget[count];
						for (var i = 0; i < count; i++)
						{
							_rocks[i] = new RockTarget(belt, i);
						}
					}

					foreach (var rock in _rocks)
					{
						if (rock.Exists)
						{
							_places.Add(rock);
						}
					}
				}
			}

			return _places;
		}
	}

	/// The bodies, then the places (a shared list, refilled on each call)
	public static List<NavTarget> All
	{
		get
		{
			var places = Places;
			_all.Clear();
			foreach (var body in NBodySimulation.Bodies)
			{
				if (body)
				{
					_all.Add(Of(body));
				}
			}

			_all.AddRange(places);
			return _all;
		}
	}

	/// A target by kind and name (for saving a lock or an autopilot flight, and for tests)
	public static NavTarget Find(NavTargetKind kind, string name)
	{
		foreach (var target in All)
		{
			if (target.Kind == kind && target.Name == name)
			{
				return target;
			}
		}

		return null;
	}
}
