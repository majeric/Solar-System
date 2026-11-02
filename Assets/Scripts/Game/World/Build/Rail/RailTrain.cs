using System.Collections.Generic;
using FairWeather;
using GeometryNodes;
using HumbleAbode;
using UnityEngine;

namespace World
{
	/// The player's train: three cars from the rail kit, standing at a station until the player presses F at a cab.
	/// The front cab drives it ahead along the line, the back cab back; pressed again, it stops at the next station if
	/// one is near enough to brake for, else where it can. No timetable and no other trains (Majeric, 2026-10-22: the
	/// passenger cars are "started and stopped by the player, that way you don't have to keep track of them in the
	/// sim"). At a standing train each cab offers the stations it can reach that way, on its own line or on through the
	/// switches onto others (Majeric, 2026-10-31: "Trains don't give me a destination option there are multiple options"):
	/// the wheel chooses, F goes, and it runs there on a line made for the trip (LayoutRailway.Network.Journey) and stops at
	/// the platform, reversing at stations on the way if it must.
	///
	/// Each car rides as the monorail's cars do: its own kinematic rigidbody (a MonorailCar, which the astronaut already
	/// takes as ground and frame) moved each physics step to its place on the line, carried by the planet's end-of-step
	/// pose, so a passenger is carried by the floor of whichever car they stand in. A car stands on two bogies 13 m
	/// apart, each on the line: its middle halfway between them and its axis from one to the other, so it follows the
	/// line's curves and grades. As one rigid body 68 m long, the train's nose and tail left the rails on curves and
	/// grade changes and pushed into the ground (Majeric, 2026-10-25). The gangways ride with the middle car, hidden
	/// between the car ends.
	[DefaultExecutionOrder(-800)]
	public class RailTrain : MonoBehaviour
	{
		public const float Cruise = 22, Accelerate = 0.8f, Brake = 1.0f;
		/// How far before a line's end it stops (m): its nose at the end of the rails
		private const float EndMargin = LayoutRailway.TrainReach;
		/// The floor's top above the rails' foot line, level with the platform's top
		private const float FloorTop = 0.95f;
		/// The cars' middles along the train (front, middle, rear: TrainGraphs.CarPitch apart) and each car's bogies'
		/// distance either side of its middle (m)
		public const float Pitch = 21, Bogie = 6.5f;
		/// How far each car reaches either side of its middle (m): the cabs' noses past the gangway ends
		private const float CarReach = 12.6f;

		public RailLine Line { get; private set; }
		public float S { get; private set; }
		public float Speed { get; private set; }
		/// +1 ahead along the line, -1 back, 0 standing
		public int Direction { get; private set; }
		public RailStop StoppingAt { get; private set; }
		/// The middle car (the train's own object): where the astronaut boards
		public MonorailCar Car { get; private set; }

		/// The cars, front to rear, and where each one's middle is along the train (m ahead of the middle car's)
		public IReadOnlyList<MonorailCar> Cars => _cars;
		public static readonly float[] Offsets = { Pitch, 0, -Pitch };
		private static readonly string[] CarNames = { "Front Car", "Middle Car", "Rear Car" };

		private readonly MonorailCar[] _cars = new MonorailCar[3];
		private readonly Quaternion[] _lastLocal = { Quaternion.identity, Quaternion.identity, Quaternion.identity };
		private RailNetwork _network;
		private PlanetRotation _frame;
		private CelestialBody _body;
		private bool _placed;
		private bool _stopping;
		/// The stop it is running to, whatever the driver chose at the cab
		private RailStop _destination;
		/// The station it is going on to after reversing at _destination, the way it will set off, and how long it waits (s)
		private string _onward;
		private int _turnTo;
		/// How long the trip goes on past _destination (s): the waits and runs from there to _onward
		private float _beyond;
		private float _turning;
		private RailLine _homeLine;
		private RailStop _homeStop;
		/// What each cab offers (front, rear) and which is chosen, for the line and place the train stands at
		private readonly List<LayoutRailway.Destination>[] _choices = new List<LayoutRailway.Destination>[2];
		private readonly int[] _chosen = new int[2];
		private RailLine _choicesLine;
		private float _choicesS;
		private static readonly List<LayoutRailway.Destination> NoChoices = new();
		private readonly List<Mesh> _meshes = new();
		private PlayerController _player;
		private Collider[] _playerColliders;
		private readonly HashSet<Collider> _ignored = new();
		private static readonly Collider[] Near = new Collider[1024];

		/// How far above the rails the train's shield looks for what it's passing through (m): the deepest cut the plan leaves unmade
		private const float ShieldReach = 150;
		private readonly List<(Transform Door, Vector3 Shut, Vector3 Slide, BoxCollider Block)> _doors = new();
		private readonly List<Light> _lamps = new();
		private float _open = 1;

		/// The walk-in train's graph (TrainGraphs.GraphName), and how long its doors take to slide (s)
		private const string GraphPath = "Assets/GeometryNodes/World/Rail/Rail Train Walk-in.asset";
		private const float DoorTime = 1.5f, LightReach = 60;

		/// How far from a stop the train counts as at its platform (m): half a platform (PlatformHalf in RailGraphs.Stations)
		private const float PlatformReach = 38;

		/// How long it stands at a station where it reverses (s)
		private const float TurnTime = 4;

		/// The most reversals a trip's time is worked out through
		private const int MostReversals = 8;

		/// Builds the train standing at a stop
		public static RailTrain Make(RailNetwork network, RailLine line, RailStop stop)
		{
			string name = $"Train at {stop.Name}";
			GameObject go = new GameObject(name) { layer = network.gameObject.layer };
			RailTrain train = go.AddComponent<RailTrain>();
			train._network = network;
			train._body = network.Body;
			train._frame = network.Body.GetComponent<PlanetRotation>();
			train.Line = line;
			train.S = stop.S;
			train.StoppingAt = stop;
			train._homeLine = line;
			train._homeStop = stop;
			// Shifted with the floating origin like everything else: left out, the train stayed behind at each shift,
			// was put back by a teleport that zeroes the car's velocity for a step, and the astronaut standing in it was
			// left at rest while the car's walls came on at the planet's 400 m/s (the second ride, 2026-10-24)
			EndlessManager endless = FindFirstObjectByType<EndlessManager>();
			for (int k = 0; k < 3; k++)
			{
				// The middle car is the train's own object; the others stand beside it, laid out as the graph builds them
				GameObject carObject = k == 1 ? go : new GameObject($"{name}, {CarNames[k]}") { layer = go.layer };
				carObject.transform.position = new Vector3(0, 0, Offsets[k]);
				Rigidbody rb = carObject.AddComponent<Rigidbody>();
				rb.isKinematic = true;
				rb.interpolation = RigidbodyInterpolation.Interpolate;
				rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
				MonorailCar car = carObject.AddComponent<MonorailCar>();
				car.Body = rb;
				car.Ring = network.Body;
				// (not one of Fair Weather's monorail trains, which are numbered from 0)
				car.train = -1;
				car.index = k;
				train._cars[k] = car;
				if (endless)
				{
					endless.AddPhysicsObject(carObject.transform);
				}
			}

			train.Car = train._cars[1];
			train.BuildBody();
			train.Place(true);
			return train;
		}

		/// The walk-in train (TrainGraphs: three cars with seats, cabs, sliding doors and cabin lights), built from its graph
		/// with the doors shut and again with them open, so each door knows how far it slides, then shared out among the
		/// cars by where each piece stands
		private void BuildBody()
		{
			GeometryGraph graph = GameAssets.Load<GeometryGraph>(GraphPath);
			if (!graph)
			{
				Debug.LogWarning("Railways: no walk-in train graph at " + GraphPath);
				return;
			}

			GeometryOutput shut = Run(graph, 0), open = Run(graph, 1);
			if (shut == null || open == null)
			{
				return;
			}

			// Built in the train's frame about the middle car, which stands at the world's origin until placed
			Transform holder = new GameObject("Built").transform;
			holder.SetParent(transform, false);
			Material[] materials = new Material[6];
			for (int k = 0; k < materials.Length; k++)
			{
				materials[k] = _network.MaterialFor(k);
			}

			shut.Build(holder, materials, true, gameObject.layer);
			Dictionary<string, Transform> named = new Dictionary<string, Transform>();
			foreach (Transform t in holder.GetComponentsInChildren<Transform>(true))
			{
				named.TryAdd(t.name, t);
				if (t.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
				{
					_meshes.Add(filter.sharedMesh);
				}
			}

			// Each piece to its car: by the car its node group is named for, else by where it stands along the train
			List<Transform> pieces = new List<Transform>();
			foreach (Transform piece in holder)
			{
				pieces.Add(piece);
			}

			foreach (Transform piece in pieces)
			{
				piece.SetParent(_cars[CarOf(piece)].transform, true);
			}

			Destroy(holder.gameObject);

			// The doors: each slides from shut to open; shut, a thin box stands in its opening
			Dictionary<string, Vector3> openAt = new Dictionary<string, Vector3>();
			foreach ((string name, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in open.Objects)
			{
				openAt[name] = Centre(meshes);
			}

			foreach ((string name, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in shut.Objects)
			{
				if (!name.Contains(" Door ") || !named.TryGetValue(name, out Transform door) || !openAt.TryGetValue(name, out Vector3 to))
				{
					continue;
				}

				// (both centres in the train's frame, as the door's own holders are: the slide is the same in either)
				Vector3 at = Centre(meshes);
				Transform car = door.GetComponentInParent<MonorailCar>().transform;
				GameObject block = new GameObject(name + " Shut") { layer = gameObject.layer };
				block.transform.SetParent(car, false);
				block.transform.localPosition = car.InverseTransformPoint(at);
				BoxCollider box = block.AddComponent<BoxCollider>();
				box.size = new Vector3(0.1f, 2.1f, 1.5f);
				_doors.Add((door, door.localPosition, to - at, box));
			}

			// F at each cab's control panel drives the train that way
			foreach ((string end, int direction) in new[] { ("Front", 1), ("Rear", -1) })
			{
				if (named.TryGetValue(end + " Cab Control", out Transform control))
				{
					Cab(end + " Cab", control.GetComponentInParent<MonorailCar>().transform, new Vector3(0, FloorTop + 1, control.position.z - 0.7f * direction), direction);
				}
			}

			// A seat at every seat anchor: the cars' benches and the driver's seat in each cab
			foreach (Transform anchor in named.Values)
			{
				if (anchor && anchor.name.Contains(" Seat") && !anchor.name.Contains("Seat Back"))
				{
					Seat(anchor);
				}
			}

			foreach (MonorailCar car in _cars)
			{
				_lamps.AddRange(car.GetComponentsInChildren<Light>(true));
			}
		}

		/// Which car a built piece belongs to (0 front, 1 middle, 2 rear): its node group's name, else its middle's place
		/// along the train (the gangways and the pantograph ride with the middle car)
		private static int CarOf(Transform piece)
		{
			for (int k = 0; k < 3; k++)
			{
				if (piece.name.StartsWith(CarNames[k]))
				{
					return k;
				}
			}

			float z = piece.position.z;
			if (piece.TryGetComponent(out Collider collider) && collider is BoxCollider box)
			{
				z = piece.TransformPoint(box.center).z;
			}
			else
			{
				Renderer[] renderers = piece.GetComponentsInChildren<Renderer>(true);
				if (renderers.Length > 0)
				{
					Bounds b = renderers[0].bounds;
					foreach (Renderer r in renderers)
					{
						b.Encapsulate(r.bounds);
					}

					z = b.center.z;
				}
			}

			return z > Pitch / 2 + 0.25f ? 0 : z < -Pitch / 2 - 0.25f ? 2 : 1;
		}

		private static GeometryOutput Run(GeometryGraph graph, float doors)
		{
			GraphJob job = GraphJob.Start(graph, new Dictionary<string, object> { ["Doors Open"] = doors }, Matrix4x4.identity, null, true);
			GraphResult result = job.Complete(30);
			if (result == null || !result.Ok)
			{
				Debug.LogWarning("Railways: the train's graph failed: " + (result == null ? "no result" : string.Join("; ", result.Errors)));
				return null;
			}

			return GeometryOutput.From(result);
		}

		private static Vector3 Centre(List<GeometryOutput.MeshPart> meshes)
		{
			Bounds b = new Bounds();
			bool any = false;
			foreach (GeometryOutput.MeshPart part in meshes)
			{
				if (!part.Mesh)
				{
					continue;
				}

				if (any)
				{
					b.Encapsulate(part.Mesh.bounds);
				}
				else
				{
					b = part.Mesh.bounds;
					any = true;
				}
			}

			return b.center;
		}

		/// A seat's zone in the car the anchor stands in (the cars still laid out in the train's frame at the origin)
		private void Seat(Transform anchor)
		{
			MonorailCar car = anchor.GetComponentInParent<MonorailCar>();
			GameObject zone = new GameObject(anchor.name + " Zone") { layer = gameObject.layer };
			zone.transform.SetParent(car.transform, false);
			zone.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
			BoxCollider trigger = zone.AddComponent<BoxCollider>();
			trigger.isTrigger = true;
			trigger.size = new Vector3(0.8f, 1.4f, 0.9f);
			Transform eye = new GameObject("Eye").transform;
			eye.SetParent(zone.transform, false);
			eye.localPosition = new Vector3(0, 0.72f, 0.05f);
			RailSeat seat = zone.AddComponent<RailSeat>();
			seat.train = this;
			seat.car = car;
			seat.eye = eye;
			// Up in the aisle beside the seat (a capsule centre)
			seat.standLocal = new Vector3(0, FloorTop + 0.95f, zone.transform.localPosition.z);
		}

		private void Cab(string name, Transform car, Vector3 at, int direction)
		{
			GameObject zone = new GameObject(name) { layer = gameObject.layer };
			zone.transform.SetParent(car, false);
			zone.transform.position = at;
			BoxCollider trigger = zone.AddComponent<BoxCollider>();
			trigger.isTrigger = true;
			trigger.size = new Vector3(2.4f, 2.2f, 2.0f);
			RailCab cab = zone.AddComponent<RailCab>();
			cab.train = this;
			cab.direction = direction;
		}

		/// The doors open while it stands at a station and shut before it moves; the cabin lights are lit only while the
		/// astronaut is near (real lamps are few)
		private void Update()
		{
			bool atStation = Direction == 0 && StoppingAt != null && _onward == null;
			_open = Mathf.MoveTowards(_open, atStation ? 1 : 0, Time.deltaTime / DoorTime);
			foreach ((Transform door, Vector3 shut, Vector3 slide, BoxCollider block) in _doors)
			{
				door.localPosition = shut + slide * _open;
				block.enabled = _open < 0.5f;
			}

			Camera cam = Camera.main;
			bool near = cam && (cam.transform.position - transform.position).sqrMagnitude < LightReach * LightReach;
			foreach (Light lamp in _lamps)
			{
				if (lamp && lamp.enabled != near)
				{
					lamp.enabled = near;
				}
			}
		}

		/// Whether the doors are open (fully, or near enough to walk through)
		public bool DoorsOpen => _open >= 0.5f;

		/// Whether the doors are fully shut, so it may start
		public bool DoorsShut => _open <= 0;

		/// What a cab says
		public string Message(int direction)
		{
			if (_onward != null && Direction == 0)
			{
				return $"Press F to stop here (reversing for {_onward})";
			}

			if (Direction == 0)
			{
				if (Choices(direction).Count > 0)
				{
					return $"Press F to drive to {Choice(direction).Name}";
				}

				RailStop next = NextStop(direction, 0);
				if (Room(direction) < 10)
				{
					return "End of the line";
				}

				return next != null ? $"Press F to drive to {next.Name}" : "Press F to drive on";
			}

			if (Direction != direction)
			{
				return "Driving from the other cab";
			}

			if (_stopping)
			{
				return StoppingAt != null ? $"Stopping at {StoppingAt.Name}" : "Stopping";
			}

			RailStop ahead = NextStop(direction, 1);
			string going = _onward ?? _destination?.Name;
			if (_destination != null)
			{
				going = $"{going}, {TimeLeft()}";
			}

			if (_destination != null && ahead == _destination)
			{
				return $"Going to {going}";
			}

			string stop = CanStopAt(ahead) ? $"Press F to stop at {ahead.Name}" : "Press F to stop";
			return going != null ? $"{stop} (going to {going})" : stop;
		}

		/// How long until it arrives, rounded up to ten seconds so the caption counts down without flickering
		private string TimeLeft()
		{
			int seconds = Mathf.CeilToInt((RunTime(Line, S, _destination.S, Direction, Speed) + _beyond) / 10) * 10;
			int minutes = seconds / 60;
			return minutes == 0 ? $"{seconds} s" : seconds % 60 == 0 ? $"{minutes} min" : $"{minutes} min {seconds % 60} s";
		}

		/// How long a run to a stop takes (s), walked along the line by Drive's rule: speeding up at Accelerate to the most it
		/// may run at, so the curves' slowing and the braking at the end count. A step's speed changes evenly, so its time
		/// is its length over its mean speed
		private static float RunTime(RailLine line, float from, float to, int direction, float speed)
		{
			float time = 0;
			float left = (to - from) * direction;
			while (left > 0)
			{
				float step = Mathf.Min(left, RailLine.Spacing);
				from += direction * step;
				left -= step;
				float allowed = Mathf.Min(Mathf.Min(Cruise, Mathf.Sqrt(2 * Brake * left)), line.SpeedAt(from, direction));
				float next = Mathf.Min(allowed, Mathf.Sqrt(speed * speed + 2 * Accelerate * step));
				time += 2 * step / Mathf.Max(speed + next, 1);
				speed = next;
			}

			return time;
		}

		/// How long the trip goes on after it stops to reverse at a stop (s): each wait and run as TurnOnward will make them,
		/// on lines made for the sum
		private float Beyond(RailLine line, RailStop stop, int direction, string name)
		{
			float time = 0;
			for (int turn = 0; turn < MostReversals && stop != null; turn++)
			{
				direction = -direction;
				LayoutRailway.Destination to = _network.Routes.Destinations(line, stop.S, direction, stop.Name).Find(d => d.Name == name);
				if (to == null)
				{
					break;
				}

				line = _network.Routes.Journey(line, stop.S, direction, to, out float s, out stop);
				line.Speeds(Cruise, Brake * 0.8f);
				time += TurnTime + (stop != null ? RunTime(line, s, stop.S, direction, 0) : 0);
				if (!to.Reverses)
				{
					break;
				}
			}

			return time;
		}

		/// The stations a cab offers, nearest first; none while the train is moving
		public IReadOnlyList<LayoutRailway.Destination> Choices(int direction)
		{
			if (Direction != 0 || Travelling || _network.Routes == null)
			{
				return NoChoices;
			}

			if (_choicesLine != Line || !Mathf.Approximately(_choicesS, S))
			{
				_choicesLine = Line;
				_choicesS = S;
				_choices[0] = _choices[1] = null;
				_chosen[0] = _chosen[1] = 0;
			}

			int cab = direction > 0 ? 0 : 1;
			return _choices[cab] ??= _network.Routes.Destinations(Line, S, direction, PlatformHere()?.Name);
		}

		/// Whether it is standing at a station only to reverse, on its way to another
		public bool Travelling => _onward != null;

		/// Which of a cab's stations is chosen
		public int Chosen(int direction) => _chosen[direction > 0 ? 0 : 1];

		private LayoutRailway.Destination Choice(int direction) => Choices(direction)[Chosen(direction)];

		/// Steps a cab's choice along its list, stopping at the ends
		public void Choose(int direction, int steps)
		{
			int count = Choices(direction).Count;
			if (count > 0)
			{
				_chosen[direction > 0 ? 0 : 1] = Mathf.Clamp(Chosen(direction) + steps, 0, count - 1);
			}
		}

		/// A cab's F: off to the chosen station; with nowhere to choose, or moving, as Press
		public void Go(int direction)
		{
			if (Direction == 0 && Choices(direction).Count > 0)
			{
				Depart(direction, Choice(direction));
			}
			else
			{
				Press(direction);
			}
		}

		/// Sets off that way for a station, onto a line made for the trip
		public void Depart(int direction, LayoutRailway.Destination to)
		{
			if (Direction != 0)
			{
				return;
			}

			RailLine journey = _network.Routes.Journey(Line, S, direction, to, out float s, out RailStop stop);
			journey.Speeds(Cruise, Brake * 0.8f);
			Line = journey;
			S = s;
			Direction = direction;
			_stopping = false;
			_destination = stop;
			_onward = to.Reverses ? to.Name : null;
			_beyond = to.Reverses ? Beyond(journey, stop, direction, to.Name) : 0;
			StoppingAt = null;
		}

		/// Sets off back out of a station it reversed at, on towards where it was going
		private void TurnOnward()
		{
			string name = _onward;
			_onward = null;
			foreach (LayoutRailway.Destination to in _network.Routes.Destinations(Line, S, _turnTo, PlatformHere()?.Name))
			{
				if (to.Name == name)
				{
					Depart(_turnTo, to);
					return;
				}
			}
		}

		/// Back on its first line at its first station (tests)
		public void Home()
		{
			Line = _homeLine;
			StoppingAt = _homeStop;
			Stand(_homeStop.S);
		}

		/// A cab's F: start that way, or ask to stop
		public void Press(int direction)
		{
			if (Direction == 0 && _onward != null)
			{
				_onward = null;
				return;
			}

			if (Direction == 0)
			{
				if (Room(direction) >= 10)
				{
					Direction = direction;
					_stopping = false;
					StoppingAt = null;
				}

				return;
			}

			if (Direction == direction && !_stopping)
			{
				RailStop next = NextStop(direction, 1);
				// (the next stop is where it is going: it will stop there anyway)
				if (next != null && next == _destination)
				{
					return;
				}

				_stopping = true;
				_destination = null;
				_onward = null;
				StoppingAt = CanStopAt(next) ? next : null;
			}
		}

		/// Whether a stop is near enough ahead to run on to, and far enough to brake for
		private bool CanStopAt(RailStop stop)
		{
			float braking = Speed * Speed / (2 * Brake);
			return stop != null && Mathf.Abs(stop.S - S) >= braking && Mathf.Abs(stop.S - S) < braking + 1200;
		}

		/// The stop whose platform the train stands at, or null: however it came to rest, the end of the line or a
		/// stop asked for too late, the doors go by where it is
		private RailStop PlatformHere()
		{
			foreach (RailStop stop in Line.Stops)
			{
				if (Mathf.Abs(stop.S - S) <= PlatformReach)
				{
					return stop;
				}
			}

			return null;
		}

		/// The next stop that way, at least so far off (m)
		private RailStop NextStop(int direction, float beyond)
		{
			RailStop best = null;
			foreach (RailStop stop in Line.Stops)
			{
				float d = (stop.S - S) * direction;
				if (d > Mathf.Max(beyond, 20) && (best == null || d < (best.S - S) * direction))
				{
					best = stop;
				}
			}

			return best;
		}

		/// How far it can go that way before the line ends (m)
		private float Room(int direction) => direction > 0 ? Line.Length - EndMargin - S : S - EndMargin;

		private void FixedUpdate()
		{
			if (!_body || _frame == null || Line == null)
			{
				return;
			}

			Drive(Time.fixedDeltaTime);
			Place(!_placed);
			Shield();
		}

		/// A step of the driver's hand along the line (each physics step; tests run a whole line this way, without the clock)
		public void Drive(float dt)
		{
			if (Direction == 0)
			{
				_turning -= dt;
				if (_onward != null && _turning <= 0)
				{
					TurnOnward();
				}

				return;
			}

			// The most it may run at: braking for the line's end, or for the stop it was asked to stop at
			float left = Room(Direction);
			if (_stopping && StoppingAt != null)
			{
				left = Mathf.Min(left, (StoppingAt.S - S) * Direction);
			}
			else if (_destination != null)
			{
				left = Mathf.Min(left, (_destination.S - S) * Direction);
			}

			float allowed = Mathf.Sqrt(2 * Brake * Mathf.Max(0, left));
			float target = _stopping && StoppingAt == null ? 0 : Mathf.Min(Mathf.Min(Cruise, allowed), Line.SpeedAt(S, Direction));
			// It moves only once its doors are shut
			if (_open > 0 && Speed < 0.01f)
			{
				target = 0;
			}

			Speed = Speed < target ? Mathf.Min(target, Speed + Accelerate * dt) : Mathf.Max(target, Speed - Brake * dt);
			S += Direction * Speed * dt;
			if (Speed < 0.05f && (left < 0.5f || _stopping))
			{
				Speed = 0;
				_turnTo = -Direction;
				_turning = TurnTime;
				Direction = 0;
				_stopping = false;
				_destination = null;
				StoppingAt = PlatformHere();
			}
		}

		/// Stands the train still at a distance along its line (tests)
		public void Stand(float s)
		{
			S = Mathf.Clamp(s, EndMargin, Line.Length - EndMargin);
			Speed = 0;
			Direction = 0;
			_stopping = false;
			_destination = null;
			_onward = null;
			_placed = false;
		}

		/// The car a point is inside, or null
		public MonorailCar CarAt(Vector3 world)
		{
			foreach (MonorailCar car in _cars)
			{
				Vector3 local = car.ToLocal(world);
				if (Mathf.Abs(local.x) < 1.6f && local.y > 0.3f && local.y < 3.6f && Mathf.Abs(local.z) < (car == Car ? 11.2f : CarReach))
				{
					return car;
				}
			}

			return null;
		}

		/// Whether the astronaut is inside the train
		public bool Aboard(Vector3 world) => CarAt(world);

		/// The train is kinematic and goes through whatever the line isn't clear of (a hillside over a cutting, a
		/// building at a station): while the astronaut is aboard, nothing but the train touches them, or the hill
		/// comes through the floor and throws them out (Majeric's first ride, 2026-10-24: "the train passed through
		/// the wall but I was knocked out")
		private void Shield()
		{
			if (!_player)
			{
				_player = GameWorld.CurrentOrScene.ActivePlayer;
				if (!_player)
				{
					return;
				}

				_playerColliders = _player.GetComponentsInChildren<Collider>();
			}

			// Seated, the astronaut is switched off and rides in the seat: still aboard
			if (RailSeat.Occupied == null && !Aboard(_player.Rigidbody.position))
			{
				foreach (Collider c in _ignored)
				{
					if (!c)
					{
						continue;
					}

					foreach (Collider own in _playerColliders)
					{
						if (own && !own.isTrigger)
						{
							Physics.IgnoreCollision(own, c, false);
						}
					}
				}

				_ignored.Clear();
				return;
			}

			// Along each car, and well ahead of the end cars either way, so what the train runs into is let through
			// before it arrives
			for (int k = 0; k < 3; k++)
			{
				MonorailCar car = _cars[k];
				float ahead = k == 0 ? 12 : k == 2 ? -12 : 0;
				// (tall, up to ShieldReach: a mesh only overlaps where its surface passes through, so a box the height of the car, wholly
				// under a hillside the line runs beneath, found nothing, and the hill threw the astronaut out through the roof)
				int n = Physics.OverlapBoxNonAlloc(car.ToWorld(new Vector3(0, ShieldReach / 2, ahead)), new Vector3(1.8f, ShieldReach / 2, 13 + Mathf.Abs(ahead)), Near, car.Body.rotation, ~0,
					QueryTriggerInteraction.Ignore);
				for (int i = 0; i < n; i++)
				{
					Collider c = Near[i];
					if (c.attachedRigidbody == _player.Rigidbody || _ignored.Contains(c) || c.attachedRigidbody && c.attachedRigidbody.TryGetComponent(out MonorailCar own) && Owns(own))
					{
						continue;
					}

					foreach (Collider mine in _playerColliders)
					{
						if (mine && !mine.isTrigger)
						{
							Physics.IgnoreCollision(mine, c, true);
						}
					}

					_ignored.Add(c);
				}
			}
		}

		private bool Owns(MonorailCar car) => System.Array.IndexOf(_cars, car) >= 0;

		/// A point on the line (the planet's space) and its up, carried straight on past either end along the end's
		/// direction, so a car standing at a terminus keeps its shape
		public Vector3 Track(float s, out Vector3 up)
		{
			float radius = _network.Radius;
			if (s >= 0 && s <= Line.Length)
			{
				return Line.PointAt(s, radius, out up);
			}

			float end = s < 0 ? 0 : Line.Length;
			float back = s < 0 ? RailLine.Spacing : -RailLine.Spacing;
			Vector3 at = Line.PointAt(end, radius, out up), inside = Line.PointAt(end + back, radius, out _);
			return at + (at - inside) / RailLine.Spacing * Mathf.Abs(s - end);
		}

		/// A car's pose in the planet's space: its middle halfway between its bogies on the line, its axis from the rear
		/// bogie to the front one, upright between their ups
		public void CarPose(int k, out Vector3 position, out Quaternion rotation)
		{
			float middle = S + Offsets[k];
			Vector3 front = Track(middle + Bogie, out Vector3 upFront), rear = Track(middle - Bogie, out Vector3 upRear);
			Vector3 forward = front - rear;
			position = (front + rear) * 0.5f;
			rotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward : Vector3.Cross(upFront, Vector3.right), upFront + upRear);
		}

		/// How far the cars' floors stand off the line (m), the worst over every car's ends and middle: across it and up
		/// or down from it, both in the planet's space
		public void OffTrack(out float vertical, out float across)
		{
			vertical = across = 0;
			for (int k = 0; k < 3; k++)
			{
				CarPose(k, out Vector3 position, out Quaternion rotation);
				float reach = k == 1 ? 10 : CarReach;
				for (float z = -reach; z <= reach + 0.01f; z += reach)
				{
					Vector3 floor = position + rotation * new Vector3(0, 0, z);
					Vector3 track = Track(S + Offsets[k] + z, out Vector3 up);
					Vector3 off = floor - track;
					vertical = Mathf.Max(vertical, Mathf.Abs(Vector3.Dot(off, up)));
					across = Mathf.Max(across, Vector3.ProjectOnPlane(off, up).magnitude);
				}
			}
		}

		/// The least room inside a bore's lining round the train where it stands now (m): each car's roof corners, and the
		/// pantograph's collector, each at its offset from the line there; infinite with no car in a bore
		public float BoreRoom(out float collector)
		{
			float least = float.PositiveInfinity;
			collector = float.PositiveInfinity;
			for (int k = 0; k < 3; k++)
			{
				CarPose(k, out Vector3 position, out Quaternion rotation);
				for (float z = -CarReach; z <= CarReach + 0.01f; z += CarReach / 2)
				{
					float s = S + Offsets[k] + z;
					int i = Mathf.Clamp(Mathf.RoundToInt(s / RailLine.Spacing), 0, Line.Count - 1);
					if (Line.Kind[i] != 'T')
					{
						continue;
					}

					Vector3 off = position + rotation * new Vector3(0, 0, z) - Track(s, out Vector3 up);
					float rise = Vector3.Dot(off, up), across = Vector3.ProjectOnPlane(off, up).magnitude;
					least = Mathf.Min(least, RailClearance.BoreRoom(RailClearance.CarHalfWidth + across, RailClearance.CarRoof + rise));
					if (k == 1 && Mathf.Abs(z) < 0.01f)
					{
						collector = RailClearance.BoreRoom(RailClearance.CollectorHalf + across, RailClearance.CollectorTop + rise);
					}
				}
			}

			return least;
		}

		/// Moves the cars to their places on the line at the end of this step, carried by the planet's end-of-step pose
		/// (as ElevatorCar.Place)
		private void Place(bool teleport)
		{
			float dt = Time.fixedDeltaTime;
			Vector3 w = _frame.AngularVelocity;
			Quaternion turn = w.sqrMagnitude > 0 ? Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * dt, w) : Quaternion.identity;
			Quaternion planetRotation = turn * _frame.PhysicsRotation;
			Vector3 planetPosition = _body.Position + _body.Velocity * dt;
			float jump = (_body.Velocity.magnitude + w.magnitude * _network.Radius + Cruise) * dt * 3 + 50;
			for (int k = 0; k < 3; k++)
			{
				MonorailCar car = _cars[k];
				CarPose(k, out Vector3 local, out Quaternion localRotation);
				Vector3 position = planetPosition + planetRotation * local;
				Quaternion rotation = planetRotation * localRotation;
				// The car's own turning on the line's curves, with the planet's: a rider 10 m from its middle on a 150 m
				// curve moves half a metre a second across it, which the car's frame must know of
				Vector3 own = Vector3.zero;
				if (_placed)
				{
					(Quaternion.Inverse(_lastLocal[k]) * localRotation).ToAngleAxis(out float degrees, out Vector3 axis);
					if (degrees > 180)
					{
						degrees -= 360;
					}

					if (!float.IsNaN(axis.x) && Mathf.Abs(degrees) > 1e-5f)
					{
						own = planetRotation * (_lastLocal[k] * axis) * (degrees * Mathf.Deg2Rad / dt);
					}
				}

				_lastLocal[k] = localRotation;
				car.Move(position, rotation, dt, teleport || (car.Body.position - position).magnitude > jump, w + own);
			}

			_placed = true;
		}

		/// Puts the astronaut on board, standing in the middle car's aisle (tests and renders); what it did
		public string Board()
		{
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			if (!player)
			{
				return "no player";
			}

			// The astronaut's position is their feet: a metre higher put their head in the roof, and the push out of it
			// threw them through the floor
			Rigidbody rb = player.Rigidbody;
			Vector3 at = Car.ToWorld(new Vector3(0, FloorTop + 0.1f, 6));
			rb.position = at;
			rb.rotation = Car.Body.rotation;
			player.transform.SetPositionAndRotation(at, Car.Body.rotation);
			player.SetVelocity(Car.VelocityAt(at));
			Physics.SyncTransforms();
			return $"boarded at {S:F0} m on {Line.Name}";
		}

		private void OnDestroy()
		{
			foreach (Mesh m in _meshes)
			{
				if (m)
				{
					Destroy(m);
				}
			}

			foreach (MonorailCar car in _cars)
			{
				if (car && car.gameObject != gameObject)
				{
					Destroy(car.gameObject);
				}
			}
		}
	}

	/// A train's cab: the wheel chooses a station, F starts the train that way for it, or stops it
	public class RailCab : Interactable
	{
		public RailTrain train;
		public int direction = 1;

		/// How many stations the list shows at once, how often the prompt is brought up to date (s)
		private const int ListRows = 7;
		private const float PromptEvery = 0.25f;

		/// The cab the astronaut is at, with stations to choose from, for the HUD's list
		public static RailCab Showing { get; private set; }
		public string ListTitle { get; private set; }
		public readonly List<(string text, bool warn)> ListRowsText = new();

		private float _nextPrompt;
		private int _listed = -1;
		private IReadOnlyList<LayoutRailway.Destination> _listedFrom;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Showing = null;
		}

		protected override void Update()
		{
			base.Update();
			IReadOnlyList<LayoutRailway.Destination> choices = train && Aimed == this ? train.Choices(direction) : null;
			if (choices == null || choices.Count == 0)
			{
				if (Showing == this)
				{
					Showing = null;
				}
			}
			else
			{
				Showing = this;
				float wheel = Time.timeScale > 0 ? Input.mouseScrollDelta.y : 0;
				if (wheel != 0)
				{
					train.Choose(direction, wheel < 0 ? 1 : -1);
					_nextPrompt = 0;
				}

				List(choices);
			}

			if (train && Aimed == this && Time.unscaledTime >= _nextPrompt)
			{
				_nextPrompt = Time.unscaledTime + PromptEvery;
				GameUI.DisplayInteractionInfo(train.Message(direction));
			}
		}

		protected override void OnDisable()
		{
			base.OnDisable();
			if (Showing == this)
			{
				Showing = null;
			}
		}

		/// The list's rows, a window round the chosen station, made again only when it changes
		private void List(IReadOnlyList<LayoutRailway.Destination> choices)
		{
			int chosen = train.Chosen(direction);
			if (chosen == _listed && choices == _listedFrom)
			{
				return;
			}

			_listed = chosen;
			_listedFrom = choices;
			ListTitle = $"Destinations  {chosen + 1} of {choices.Count}";
			ListRowsText.Clear();
			int first = Mathf.Clamp(chosen - ListRows / 2, 0, Mathf.Max(0, choices.Count - ListRows));
			for (int i = first; i < Mathf.Min(choices.Count, first + ListRows); i++)
			{
				ListRowsText.Add(($"{(i == chosen ? "> " : "   ")}{choices[i].Name}  {choices[i].Distance / 1000:F1} km", false));
			}
		}

		protected override void ShowInteractMessage()
		{
			if (train)
			{
				GameUI.DisplayInteractionInfo(train.Message(direction));
			}
		}

		protected override void Interact()
		{
			base.Interact();
			if (!train)
			{
				return;
			}

			train.Go(direction);
			GameUI.DisplayInteractionInfo(train.Message(direction));
		}

		private void OnValidate()
		{
			interactMessage = "#set from script#";
		}
	}

	/// A seat in the train, as in the elevator's cars (ElevatorSeat): F sits the astronaut down (the camera to the seat's
	/// eye, the astronaut switched off, riding with the train), F again stands them up in the aisle beside it, moving
	/// with the train. Seated, the mouse looks around.
	public class RailSeat : Interactable
	{
		public RailTrain train;
		/// The car the seat is in, whose floor the astronaut stands up on
		public MonorailCar car;
		public Transform eye;
		/// Where the astronaut stands up, in the train's own space (a capsule centre)
		public Vector3 standLocal;

		/// The seat the astronaut is sitting in, if any
		public static RailSeat Occupied { get; private set; }

		private static int _changedFrame = -1;
		private PlayerController _rider;
		private float _yaw, _pitch;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			Occupied = null;
			_changedFrame = -1;
		}

		protected override bool Holds => Occupied == this;

		/// Looked at like every seat (Interactable.SeatPoint): the eye is the seat's, whichever way it was last turned
		protected override Transform SeatPoint => eye;

		protected override void ShowInteractMessage()
		{
			GameUI.DisplayInteractionInfo(Occupied == this ? "Press F to stand up" : "Press F to sit");
		}

		protected override void Interact()
		{
			base.Interact();
			if (_changedFrame == Time.frameCount)
			{
				return;
			}

			if (Occupied == this)
			{
				StandUp();
			}
			else if (!Occupied)
			{
				Sit();
			}
		}

		/// Sits the astronaut down here (tests and renders too)
		public void Sit()
		{
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			if (!player || !player.gameObject.activeInHierarchy || !eye)
			{
				return;
			}

			_changedFrame = Time.frameCount;
			Occupied = this;
			_rider = player;
			_yaw = 0;
			_pitch = 0;
			eye.localRotation = Quaternion.identity;
			Transform cam = player.Camera.transform;
			cam.parent = eye;
			cam.localPosition = Vector3.zero;
			cam.localRotation = Quaternion.identity;
			player.gameObject.SetActive(false);
			ForgetZones(this);
			ForcePlayerInInteractionZone();
			GameUI.DisplayInteractionInfo("Press F to stand up. Look around with the mouse");
		}

		/// Stands the astronaut up in the aisle, placed from the train's physics pose and moving with it
		public void StandUp()
		{
			if (Occupied != this || !_rider)
			{
				return;
			}

			_changedFrame = Time.frameCount;
			Occupied = null;
			MonorailCar seatCar = car ? car : train.Car;
			Rigidbody rb = seatCar.Body;
			Vector3 up = rb.rotation * Vector3.up;
			Vector3 forward = rb.rotation * (transform.localRotation * Vector3.forward);
			Vector3 spot = rb.position + rb.rotation * standLocal;
			Quaternion rotation = Quaternion.LookRotation(forward, up);
			_rider.transform.SetPositionAndRotation(spot, rotation);
			ForgetZones(null);
			_rider.gameObject.SetActive(true);
			_rider.Rigidbody.position = spot;
			_rider.Rigidbody.rotation = rotation;
			_rider.Rigidbody.linearVelocity = seatCar.VelocityAt(spot);
			_rider.ExitFromSpaceship(rb);
			_rider = null;
		}

		private static void ForgetZones(Interactable except)
		{
			foreach (Interactable zone in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
			{
				if (zone != except)
				{
					zone.ForgetPlayer();
				}
			}
		}

		protected override void Update()
		{
			base.Update();
			if (Occupied != this || !_rider || !eye || Time.timeScale == 0)
			{
				return;
			}

			float sensitivity = (_rider.inputSettings ? _rider.inputSettings.mouseSensitivity : 100) / 10 * _rider.mouseSensitivityMultiplier;
			_yaw = Mathf.Clamp(_yaw + Input.GetAxisRaw("Mouse X") * sensitivity, -160, 160);
			_pitch = Mathf.Clamp(_pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -85, 85);
			eye.localRotation = Quaternion.Euler(_pitch, _yaw, 0);
		}

		private void OnDestroy()
		{
			if (Occupied == this)
			{
				Occupied = null;
			}
		}

		private void OnValidate()
		{
			interactMessage = "#set from script#";
		}
	}
}
