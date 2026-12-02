using System.Collections.Generic;
using Asteroids;
using UnityEngine;

/// What kind of place a navigation target is: the cockpit shows each a little differently, and the autopilot parks
/// in orbit round a body but holds off anything smaller
public enum NavTargetKind
{
	Body,
	Dock,
	Rock,
	Pad,
	/// Another player (multiplayer)
	Crewmate,
	/// The wormhole orbiting Ember (Wormhole)
	Wormhole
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

	/// Where its marker is drawn: on the rendered view, which the HUD draws over. The same as Position unless that
	/// comes from a physics pose, which steps while the view is interpolated between steps (a pad's brackets shook)
	public virtual Vector3 MarkerPosition => Position;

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

	/// Which way the ship should point at the hold (an airlock's approach is tail-first, so the way out from the port);
	/// false to keep whatever heading it came in on
	public virtual bool TryGetHoldFacing(out Vector3 forward)
	{
		forward = Vector3.zero;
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

/// A station ships dock at through an airlock port (see AirlockPort): the space elevator's top station, Dreamcatcher in
/// Sleeping Giant's clouds. What the dock target and the HUD's approach panel read from it
public interface IDockStation
{
	/// The station's name in the target list
	string DockName { get; }

	CelestialBody Body { get; }

	/// Null until the station stands
	AirlockPort Port { get; }

	bool Built { get; }

	/// How far the station reaches from its port's surroundings: for the brackets and the autopilot's clearance
	float ReachRadius { get; }

	/// The pull at the port, m/s^2 towards the planet (a craft's gravity less the turning): what a ship lining up holds against
	float DockPull { get; }

	/// The station's centre in the world, for the target before its port stands
	Vector3 StationCentre { get; }
}

/// A station's dock: an airlock port on a station that turns with its planet (the space elevator's top station,
/// Dreamcatcher). The autopilot holds in line with the port, some way out along the collar's line and tail to it,
/// matching the turning, and leaves the approach through the port's capture window to the pilot (in the docking view, V).
public class DockTarget : NavTarget
{
	/// How far out along the port's line the autopilot holds
	public const float HoldOut = 60;

	private readonly IDockStation _station;

	public DockTarget(IDockStation station)
	{
		_station = station;
	}

	public IDockStation Station => _station;
	/// The elevator, when this is its dock
	public SpaceElevator Elevator => _station as SpaceElevator;
	public AirlockPort Port => Alive ? _station.Port : null;
	public override NavTargetKind Kind => NavTargetKind.Dock;
	public override string Name => Alive ? _station.DockName : "";
	public override bool Exists => Alive && _station.Built && _station.Body;
	public override float Radius => Alive ? _station.ReachRadius : 1;
	public override CelestialBody Body => Alive ? _station.Body : null;

	/// The station is still there (a destroyed MonoBehaviour compares as null only through UnityEngine.Object)
	private bool Alive => _station is Object o ? o : _station != null;

	/// Well round the station and its airlock, but inside the hold point
	public override float ClearanceRadius => Radius * 2.5f;

	public override string HoldMessage => $"Holding in line with the airlock of {Name} - dock by hand (V: docking view)";

	/// The airlock's opening (the station's centre until the port stands)
	public override Vector3 Position => Port ? Port.Position : _station.StationCentre;

	/// The port as drawn, for its marker (its Position is the physics pose)
	public override Vector3 MarkerPosition => Port ? Port.transform.position : Position;

	public override Vector3 VelocityAt(Vector3 point) => _station.Body.VelocityAt(point);

	/// The port is where you dock, so the distance to it is to the opening itself
	public override float SurfaceDistance(Vector3 point) => (Position - point).magnitude;

	public override bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
	{
		IRotatingFrame frame = Exists ? RotatingFrame.Of(_station.Body) : null;
		AirlockPort port = Port;
		if (frame == null || !port)
		{
			point = velocity = acceleration = up = Vector3.zero;
			return false;
		}

		CelestialBody body = _station.Body;
		Quaternion rotation = port.Rotation;
		up = rotation * Vector3.up;
		point = port.Position + rotation * Vector3.forward * HoldOut;
		velocity = frame.VelocityAt(point);
		// The planet's own fall (round the sun, pulled by its neighbours) plus the turning's centripetal pull on a point
		// that goes round with it
		Vector3 omega = frame.AngularVelocity;
		acceleration = NBodySimulation.CalculateAcceleration(body.Position, body) + Vector3.Cross(omega, Vector3.Cross(omega, point - body.Position));
		return true;
	}

	/// Tail to the port: the ship's nose out along the collar's line
	public override bool TryGetHoldFacing(out Vector3 forward)
	{
		AirlockPort port = Port;
		forward = port ? port.Rotation * Vector3.forward : Vector3.zero;
		return port;
	}
}

/// One of the asteroid belt's hills (the first rocks of the belt, each at the heart of a family of rubble). Not a
/// body: a Kepler orbit round the sun. Charted through the telescope like a body. Behind NavTargets.BeltHills.
public class RockTarget : NavTarget
{
	/// How far off the rock's sunlit surface the autopilot holds (as the belt's own debug teleport does)
	public const float HoldClearance = 300;

	private readonly AsteroidBelt _belt;
	private readonly int _index;

	public RockTarget(AsteroidBelt belt, int index)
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
			_belt.RockState(_index, out Vector3 position, out _);
			return position;
		}
	}

	/// A rock's spin is slow and it's hardly round, so matching its centre's velocity is what holding still means
	public override Vector3 VelocityAt(Vector3 point)
	{
		_belt.RockState(_index, out _, out Vector3 velocity);
		return velocity;
	}

	public override bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
	{
		if (!Exists)
		{
			point = velocity = acceleration = up = Vector3.zero;
			return false;
		}

		_belt.RockState(_index, out Vector3 position, out velocity);
		Vector3 toSun = _belt.Sun.Position - position;
		up = toSun.normalized;
		point = position + up * (Radius + HoldClearance);
		// The rocks feel only the sun (they follow Kepler orbits round it)
		acceleration = toSun * (Gravity.Mu(_belt.Sun.Mass) / Mathf.Pow(toSun.magnitude, 3));
		return true;
	}
}

/// Every target there is: the bodies, and the known places. The wrappers are made once and kept, so a target can be
/// compared by reference (the HUD's lock, the aimed target and the list are all the same objects).
public static class NavTargets
{
	/// Let the asteroid belt's hills be targets (marked, charted through the telescope, flown to)
	public static bool BeltHills = true;

	private static readonly Dictionary<CelestialBody, BodyTarget> _bodies = new();
	private static readonly List<NavTarget> _all = new();
	private static readonly List<NavTarget> _places = new();
	private static DockTarget _dock;
	private static RockTarget[] _rocks;

	/// Places registered by the systems that make them (Humble Abode's landing pads), listed after the dock and the belt
	public static readonly List<NavTarget> Registered = new();

	/// Statics outlive a scene (and play mode, with domain reload off): start clean
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		_bodies.Clear();
		_all.Clear();
		_places.Clear();
		_dock = null;
		_rocks = null;
		Registered.Clear();
	}

	/// Whether a body is a target in its own right: not a station that is a body only to carry itself (the Ark), whose
	/// target is its dock (Majeric, 2026-12-02: "make the target for the ark the actual docking port")
	public static bool IsTargetBody(CelestialBody body) => body && !body.TryGetComponent(out IDockStation _);

	/// The target for a body (the same object every time)
	public static NavTarget Of(CelestialBody body)
	{
		if (!body)
		{
			return null;
		}

		if (!_bodies.TryGetValue(body, out BodyTarget target))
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
			SpaceElevator elevator = SpaceElevator.Instance;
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
			NavTarget dock = Dock;
			if (dock != null)
			{
				_places.Add(dock);
			}

			if (BeltHills)
			{
				AsteroidBelt belt = AsteroidBelt.Instance;
				if (belt && belt.Orbits != null)
				{
					int count = Mathf.Min(belt.settings.hills, belt.Orbits.Length);
					if (_rocks == null || _rocks.Length != count || (count > 0 && _rocks[0].Exists == false))
					{
						_rocks = new RockTarget[count];
						for (int i = 0; i < count; i++)
						{
							_rocks[i] = new RockTarget(belt, i);
						}
					}

					foreach (RockTarget rock in _rocks)
					{
						if (rock.Exists)
						{
							_places.Add(rock);
						}
					}
				}
			}

			foreach (NavTarget place in Registered)
			{
				if (place.Exists)
				{
					_places.Add(place);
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
			List<NavTarget> places = Places;
			_all.Clear();
			foreach (CelestialBody body in NBodySimulation.Bodies)
			{
				if (IsTargetBody(body))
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
		foreach (NavTarget target in All)
		{
			if (target.Kind == kind && target.Name == name)
			{
				return target;
			}
		}

		return null;
	}
}
