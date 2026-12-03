using System;
using System.Collections.Generic;
using UnityEngine;

/// One of the space elevator's glass cars, riding one face of the ribbon between the station on the base's roof (stop
/// 0) and the station at the top of the ribbon (stop 1). It waits at a stop with its doors open until sent (the ride panel
/// inside) or called (the panel beside its platform door at the other stop); then its doors shut, it rides the ribbon
/// and opens them again at the far end. The two cars ride opposite faces of the ribbon, so they pass without meeting.
///
/// Like the monorail's cars, it's a kinematic rigidbody moved each physics step to where it will be at the end of the
/// step: its place on the ribbon (a pure function of the time since it set off, from ElevatorProfile), carried round
/// by the planet's end-of-step pose. So a rider is carried by the floor like anyone standing on turning ground, and it
/// is a frame they can hold their place in. It runs after the planet's turning and before the astronaut (execution
/// order), so the astronaut's controller sees this step's motion of the car, not the last one's; and it is shifted
/// with the floating origin (EndlessManager).
///
/// It rides any turning frame, not only a planet's: Fair Weather's spoke lifts run from the ring (stop 0) up to the hub
/// (stop 1) on the habitat's spin (FairWeather.FairWeatherHub), set up with the general Setup and named stops.
[DefaultExecutionOrder(-800)]
public class ElevatorCar : MonoBehaviour, IRotatingFrame
{
	public enum Phase { Waiting, Closing, Riding }

	/// The car's size (m): across the ribbon's width, out from the ribbon, floor to ceiling; its door
	public const float Width = 6;
	public const float Depth = 4;
	public const float Height = 3;
	public const float Door = 1.6f;
	public const float DoorHeight = 2.4f;
	/// How far the car's ribbon-side face is from the ribbon's middle
	public const float Inner = 1;
	/// How far the car's floor stands above a station's floor: a small step in, and a rider stands on the car alone
	public const float Lift = 0.1f;
	/// From pressing the ride panel to setting off: time to take a seat. The doors shut in the last two seconds.
	public const float DepartDelay = 8;
	private const float DoorTime = 1.5f;

	public Rigidbody Body;
	public ElevatorPanel Panel { get; set; }
	public IReadOnlyList<ElevatorSeat> Seats => _seats;

	/// Which face of the ribbon: +1 east, -1 west
	public int Side { get; private set; }
	/// The stop it's at (waiting, closing) or heading for (riding): 0 the base, 1 the top station
	public int Stop { get; private set; }
	public Phase Now { get; private set; }
	public bool WaitingAt(int stop) => Now == Phase.Waiting && Stop == stop;
	/// 0 shut, 1 open
	public float DoorOpen => _door;
	/// Height above the base's stop, and speed up the ribbon (m/s, negative going down)
	public float Altitude => _s;
	public float Climb => _u;
	public float RideTime => _profile != null ? _profile.Duration : 0;

	CelestialBody IRotatingFrame.Body => _planet;
	public Vector3 AngularVelocity => _frame != null ? _frame.AngularVelocity : Vector3.zero;
	public Quaternion PhysicsRotation => Body.rotation;
	public Vector3 ToLocal(Vector3 point) => Quaternion.Inverse(Body.rotation) * (point - Body.position);
	public Vector3 ToWorld(Vector3 local) => Body.position + Body.rotation * local;
	public Vector3 VelocityAt(Vector3 point) => _velocity + Vector3.Cross(AngularVelocity, point - _centre);

	private CelestialBody _planet;
	private IRotatingFrame _frame;
	private Vector3 _foot, _up;
	private Quaternion _localRotation;
	private ElevatorProfile _profile;
	private string _bottomName = "the base", _topName = "the station at the top";
	private PlatformDoor[] _platformDoors;
	private readonly List<ElevatorSeat> _seats = new();
	private BoxCollider _doorCollider;
	private Transform _doorLeaf;

	private float _departAt, _setOff;
	private float _s, _u, _door = 1;
	private Vector3 _velocity, _centre;
	private bool _placed;

	public void SetDoor(BoxCollider shut, Transform leaf)
	{
		_doorCollider = shut;
		_doorLeaf = leaf;
	}

	public void AddSeat(ElevatorSeat seat) => _seats.Add(seat);

	/// What the panels call the two stops ("the base", "the station at the top" unless named)
	public void NameStops(string bottom, string top)
	{
		_bottomName = bottom;
		_topName = top;
	}

	/// Hangs the car on one face of the ribbon (up and east in the planet's own space), bottom being the radius of its
	/// floor at the base's stop, waiting with its doors open at a stop
	public void Setup(CelestialBody planet, PlanetRotation frame, int side, Vector3 up, Vector3 east, float bottom, ElevatorProfile profile,
		int startStop, PlatformDoor[] platformDoors)
	{
		Setup(planet, frame, up * bottom + east * side * (Inner + Depth / 2), up, Quaternion.LookRotation(east * side, up), profile, startStop, platformDoors);
		Side = side;
	}

	/// Hangs the car in any turning frame: foot, its floor's centre at stop 0 in the frame's own space; up, the way it
	/// rides to stop 1 (the car's own up); its turn in that space (its door on its +z face); waiting with its doors open
	public void Setup(CelestialBody body, IRotatingFrame frame, Vector3 foot, Vector3 up, Quaternion localRotation, ElevatorProfile profile,
		int startStop, PlatformDoor[] platformDoors)
	{
		_planet = body;
		_frame = frame;
		Side = 1;
		_foot = foot;
		_up = up.normalized;
		_localRotation = localRotation;
		_profile = profile;
		_platformDoors = platformDoors;
		Stop = startStop;
		Now = Phase.Waiting;
		_s = startStop == 0 ? 0 : profile.Length;
		Place(true);
		ShowDoors();
	}

	/// The ride panel: set off for the other stop (after DepartDelay)
	public void Send() => Send(true);

	/// Sent by another player's panel (multiplayer): sets off here too, without telling anyone
	public void SendFromNetwork() => Send(false);

	/// A car set off from a panel here (multiplayer passes it on: CrewWorld)
	public static event Action<ElevatorCar> Sent;

	/// The car's path in the hierarchy: the same on every machine, which build it alike
	public string Key
	{
		get
		{
			Transform t = transform;
			string path = t.name;
			while (t.parent) { t = t.parent; path = t.name + "/" + path; }
			return path;
		}
	}

	private void Send(bool here)
	{
		if (Now != Phase.Waiting)
		{
			return;
		}
		Now = Phase.Closing;
		// On the world clock, as the monorail's timetable: every player's car rides at the same moments
		_departAt = CrewClock.WorldFixedTime + DepartDelay;
		if (here)
		{
			Sent?.Invoke(this);
		}
	}

	/// A call panel at a stop: come to it, if waiting at the other one
	public void Call(int stop)
	{
		if (Now == Phase.Waiting && Stop != stop)
		{
			Send();
		}
	}

	/// What a panel says (stop -1 for the ride panel inside the car)
	public string PanelMessage(int stop, bool justPressed = false)
	{
		string where = Stop == 0 ? _topName : _bottomName;
		if (stop < 0)
		{
			return Now switch
			{
				Phase.Waiting => $"Press F to ride to {where}",
				Phase.Closing => justPressed ? $"Setting off for {where} in {DepartDelay:F0} s: take a seat (F)" : "Setting off",
				_ => $"On the way to {(Stop == 1 ? _topName : _bottomName)}"
			};
		}

		if (Now == Phase.Waiting)
		{
			return Stop == stop ? "The car is here" : "Press F to call the car";
		}
		return Now == Phase.Closing && Stop != stop || Now == Phase.Riding && Stop == stop ? "The car is on its way" : "The car is on its way to the other end";
	}

	private void FixedUpdate()
	{
		if (!_planet || _frame == null || _profile == null)
		{
			return;
		}
		Advance(CrewClock.WorldFixedTime + Time.fixedDeltaTime);
		Place(!_placed);
		ShowDoors();
	}

	/// Runs the timetable on to a time: waiting, shutting the doors, riding
	private void Advance(float time)
	{
		float dt = Time.fixedDeltaTime;
		switch (Now)
		{
			case Phase.Waiting:
				_s = Stop == 0 ? 0 : _profile.Length;
				_u = 0;
				_door = Mathf.MoveTowards(_door, 1, dt / DoorTime);
				break;
			case Phase.Closing:
				if (time >= _departAt - 2)
				{
					_door = Mathf.MoveTowards(_door, 0, dt / DoorTime);
				}
				if (time >= _departAt)
				{
					_door = 0;
					Now = Phase.Riding;
					_setOff = _departAt;
					Stop = 1 - Stop;
				}

				break;
			case Phase.Riding:
				float t = time - _setOff;
				if (t >= _profile.Duration)
				{
					Now = Phase.Waiting;
					_s = Stop == 0 ? 0 : _profile.Length;
					_u = 0;
				}
				else if (Stop == 1)
				{
					_profile.Evaluate(t, out _s, out _u);
				}
				else
				{
					_profile.Evaluate(_profile.Duration - t, out _s, out float u);
					_u = -u;
				}

				break;
		}
	}

	/// Moves the car to where it will be at the end of this physics step: its place on the ribbon, carried by the
	/// planet's end-of-step pose. (The planet's physics pose here is its pose at the start of the step: its turning
	/// and the n-body step move it after this runs; see Ship's parking, which aims the same way.) A spinning habitat
	/// has already set its end-of-step pose by now (it runs first), and says what it is
	private void Place(bool teleport)
	{
		float dt = Time.fixedDeltaTime;
		Vector3 w = _frame.AngularVelocity;
		Quaternion planetRotation;
		Vector3 planetPosition;
		if (_frame is SpinHabitat habitat)
		{
			planetRotation = habitat.TargetRotation;
			planetPosition = habitat.TargetPosition;
		}
		else
		{
			Quaternion turn = w.sqrMagnitude > 0 ? Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * dt, w) : Quaternion.identity;
			planetRotation = turn * _frame.PhysicsRotation;
			planetPosition = _planet.Position + _planet.Velocity * dt;
		}
		Vector3 position = planetPosition + planetRotation * (_foot + _up * _s);
		Quaternion rotation = planetRotation * _localRotation;

		// A jump much bigger than a step's travel is a teleport (a floating-origin shift moves the car with everything)
		float reach = (_planet.Velocity.magnitude + w.magnitude * (_foot.magnitude + _profile.Length) + Mathf.Abs(_u)) * dt * 3 + 50;
		if (teleport || (Body.position - position).magnitude > reach)
		{
			Body.position = position;
			Body.rotation = rotation;
			transform.SetPositionAndRotation(position, rotation);
			_velocity = _frame.VelocityAt(position) + planetRotation * _up * _u;
			_placed = true;
		}
		else
		{
			_velocity = (position - Body.position) / dt;
			Body.MovePosition(position);
			Body.MoveRotation(rotation);
		}

		_centre = position;
	}

	/// The car's door and its platform doors: open only while waiting at a stop
	private void ShowDoors()
	{
		bool shut = _door < 0.5f || Now == Phase.Riding;
		if (_doorCollider && _doorCollider.enabled != shut)
		{
			_doorCollider.enabled = shut;
		}
		if (_doorLeaf)
		{
			_doorLeaf.localPosition = Vector3.right * Door * _door;
		}
		if (_platformDoors == null)
		{
			return;
		}
		for (int stop = 0; stop < _platformDoors.Length; stop++)
		{
			_platformDoors[stop]?.Show(Now != Phase.Riding && Stop == stop ? _door : 0);
		}
	}
}

/// A station's door onto a car's platform: its collider shuts the doorway while it's closed; its leaf slides aside
public class PlatformDoor
{
	private readonly BoxCollider _collider;
	private readonly Transform _leaf;
	private readonly Vector3 _slide;

	public PlatformDoor(BoxCollider collider, Transform leaf, Vector3 slide)
	{
		_collider = collider;
		_leaf = leaf;
		_slide = slide;
	}

	public bool Open => _collider && !_collider.enabled;

	public void Show(float open)
	{
		if (_collider && _collider.enabled != open < 0.5f)
		{
			_collider.enabled = open < 0.5f;
		}
		if (_leaf)
		{
			_leaf.localPosition = _slide * open;
		}
	}
}

/// How far up the ribbon a car is, t seconds after setting off from the base, and how fast it's climbing. It speeds up
/// at the car's acceleration to its cruising speed, and brakes into the top station no harder than a share of the pull
/// there, which near geostationary height is very weak (about 0.05 g at the top station): braking harder would lift a rider
/// off the floor. The ride down is the ride up run backwards (setting off gently from the top, braking into the base
/// at the full acceleration). Worked out once by stepping through the ride, and kept as a table.
public class ElevatorProfile
{
	public readonly float Length;
	public readonly float Duration;
	private const float Step = 0.05f;
	private readonly float[] _s;
	private readonly float[] _u;

	/// weight: the net pull (gravity less the turning) at a height above the base's stop, m/s^2 downwards
	public ElevatorProfile(float length, Func<float, float> weight, float acceleration, float cruise, float comfort, float gentlest = 0.3f)
	{
		Length = length;

		// The fastest the car may go at each height and still stop at the top braking at no more than comfort x weight
		// (the square of the speed, which adds up exactly for braking constant through each slice)
		const int slices = 2000;
		float slice = length / slices;
		float[] brake2 = new float[slices + 1];
		for (int i = slices - 1; i >= 0; i--)
		{
			float a = Mathf.Clamp(comfort * weight((i + 0.5f) * slice), gentlest, acceleration);
			brake2[i] = brake2[i + 1] + 2 * a * slice;
		}

		float Limit(float s)
		{
			float x = Mathf.Clamp(s / slice, 0, slices);
			int i = Mathf.Min((int)x, slices - 1);
			return Mathf.Min(cruise, Mathf.Sqrt(Mathf.Max(0, Mathf.Lerp(brake2[i], brake2[i + 1], x - i))));
		}

		List<float> positions = new List<float> { 0 };
		float p = 0f;
		float v = 0f;
		for (int n = 0; n < 200000; n++)
		{
			float limit = Limit(p);
			v = v < limit ? Mathf.Min(v + acceleration * Step, limit) : limit;
			p += v * Step;
			if (p >= length - 0.01f)
			{
				positions.Add(length);
				break;
			}

			positions.Add(p);
		}

		// Speeds from the positions (so the table's curve and its slopes agree), still at both ends
		_s = positions.ToArray();
		_u = new float[_s.Length];
		for (int i = 1; i < _s.Length - 1; i++)
		{
			_u[i] = (_s[i + 1] - _s[i - 1]) / (2 * Step);
		}
		Duration = (_s.Length - 1) * Step;
	}

	/// The height and climbing speed t seconds after setting off from the base (a smooth curve through the table)
	public void Evaluate(float t, out float s, out float u)
	{
		if (t <= 0)
		{
			s = 0;
			u = 0;
			return;
		}

		if (t >= Duration)
		{
			s = Length;
			u = 0;
			return;
		}

		float x = t / Step;
		int i = Mathf.Min((int)x, _s.Length - 2);
		float f = x - i;
		float f2 = f * f;
		float f3 = f2 * f;
		float s0 = _s[i];
		float s1 = _s[i + 1];
		float m0 = _u[i] * Step;
		float m1 = _u[i + 1] * Step;
		s = (2 * f3 - 3 * f2 + 1) * s0 + (f3 - 2 * f2 + f) * m0 + (-2 * f3 + 3 * f2) * s1 + (f3 - f2) * m1;
		u = ((6 * f2 - 6 * f) * s0 + (3 * f2 - 4 * f + 1) * m0 + (-6 * f2 + 6 * f) * s1 + (3 * f2 - 2 * f) * m1) / Step;
	}
}
