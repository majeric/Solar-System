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
	/// sim").
	///
	/// It rides as the monorail's cars do: one kinematic rigidbody (a MonorailCar, which the astronaut already takes as
	/// ground and frame) moved each physics step to its place on the line carried by the planet's end-of-step pose,
	/// so a passenger is carried by its floor. The three cars are one rigid body: on the line's curves the ends stand a
	/// little off the rails.
	[DefaultExecutionOrder(-800)]
	public class RailTrain : MonoBehaviour
	{
		public const float Cruise = 22, Accelerate = 0.8f, Brake = 1.0f;
		/// Half the train's length, and how far before a line's end it stops (m): none, as a terminus stands at the end of its line
		private const float Half = 34, EndMargin = 0;
		/// The floor's top above the rails' foot line, level with the platform's top
		private const float FloorTop = 0.95f;

		public RailLine Line { get; private set; }
		public float S { get; private set; }
		public float Speed { get; private set; }
		/// +1 ahead along the line, -1 back, 0 standing
		public int Direction { get; private set; }
		public RailStop StoppingAt { get; private set; }
		public MonorailCar Car { get; private set; }

		private RailNetwork _network;
		private PlanetRotation _frame;
		private CelestialBody _body;
		private bool _placed;
		private Quaternion _lastLocal = Quaternion.identity;
		private bool _stopping;
		private readonly List<Mesh> _meshes = new();
		private PlayerController _player;
		private Collider[] _playerColliders;
		private readonly HashSet<Collider> _ignored = new();
		private static readonly Collider[] Near = new Collider[256];
		private readonly List<(Transform Door, Vector3 Shut, Vector3 Slide, BoxCollider Block)> _doors = new();
		private readonly List<Light> _lamps = new();
		private float _open = 1;

		/// The walk-in train's graph (TrainGraphs.GraphName), and how long its doors take to slide (s)
		private const string GraphPath = "Assets/GeometryNodes/World/Rail/Rail Train Walk-in.asset";
		private const float DoorTime = 1.5f, LightReach = 60;

		/// Builds the train standing at a stop
		public static RailTrain Make(RailNetwork network, RailLine line, RailStop stop)
		{
			GameObject go = new GameObject($"Train at {stop.Name}") { layer = network.gameObject.layer };
			RailTrain train = go.AddComponent<RailTrain>();
			train._network = network;
			train._body = network.Body;
			train._frame = network.Body.GetComponent<PlanetRotation>();
			train.Line = line;
			train.S = stop.S;
			train.StoppingAt = stop;
			Rigidbody rb = go.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
			MonorailCar car = go.AddComponent<MonorailCar>();
			car.Body = rb;
			car.Ring = network.Body;
			train.Car = car;
			// Shifted with the floating origin like everything else: left out, the train stayed behind at each shift,
			// was put back by a teleport that zeroes the car's velocity for a step, and the astronaut standing in it was
			// left at rest while the car's walls came on at the planet's 400 m/s (the second ride, 2026-10-24)
			EndlessManager endless = FindFirstObjectByType<EndlessManager>();
			if (endless)
			{
				endless.AddPhysicsObject(go.transform);
			}

			train.BuildBody();
			train.Place(true);
			return train;
		}

		/// The walk-in train (TrainGraphs: three cars with seats, cabs, sliding doors and cabin lights), built from its graph
		/// with the doors shut and again with them open, so each door knows how far it slides
		private void BuildBody()
		{
			GeometryGraph graph = null;
#if UNITY_EDITOR
			graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(GraphPath);
#endif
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

			Transform holder = new GameObject("Cars") { layer = gameObject.layer }.transform;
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

				Vector3 at = Centre(meshes);
				GameObject block = new GameObject(name + " Shut") { layer = gameObject.layer };
				block.transform.SetParent(transform, false);
				block.transform.localPosition = at;
				BoxCollider box = block.AddComponent<BoxCollider>();
				box.size = new Vector3(0.1f, 2.1f, 1.5f);
				_doors.Add((door, door.localPosition, to - at, box));
			}

			// F at each cab's control panel drives the train that way
			foreach ((string end, int direction) in new[] { ("Front", 1), ("Rear", -1) })
			{
				if (named.TryGetValue(end + " Cab Control", out Transform control))
				{
					Cab(end + " Cab", new Vector3(0, FloorTop + 1, control.localPosition.z - 0.7f * direction), direction);
				}
			}

			// A seat at every seat anchor: the cars' benches and the driver's seat in each cab
			foreach (Transform anchor in named.Values)
			{
				if (anchor.name.Contains(" Seat") && !anchor.name.Contains("Seat Back"))
				{
					Seat(anchor);
				}
			}

			_lamps.AddRange(holder.GetComponentsInChildren<Light>(true));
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

		private void Seat(Transform anchor)
		{
			GameObject zone = new GameObject(anchor.name + " Zone") { layer = gameObject.layer };
			zone.transform.SetParent(transform, false);
			zone.transform.localPosition = anchor.localPosition;
			zone.transform.localRotation = anchor.localRotation;
			BoxCollider trigger = zone.AddComponent<BoxCollider>();
			trigger.isTrigger = true;
			trigger.size = new Vector3(0.8f, 1.4f, 0.9f);
			Transform eye = new GameObject("Eye").transform;
			eye.SetParent(zone.transform, false);
			eye.localPosition = new Vector3(0, 0.72f, 0.05f);
			RailSeat seat = zone.AddComponent<RailSeat>();
			seat.train = this;
			seat.eye = eye;
			// Up in the aisle beside the seat (a capsule centre)
			seat.standLocal = new Vector3(0, FloorTop + 0.95f, anchor.localPosition.z);
		}

		private void Cab(string name, Vector3 at, int direction)
		{
			GameObject zone = new GameObject(name) { layer = gameObject.layer };
			zone.transform.SetParent(transform, false);
			zone.transform.localPosition = at;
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
			bool atStation = Direction == 0 && StoppingAt != null;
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

		/// What a cab says
		public string Message(int direction)
		{
			if (Direction == 0)
			{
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
			return ahead != null ? $"Press F to stop at {ahead.Name}" : "Press F to stop";
		}

		/// A cab's F: start that way, or ask to stop
		public void Press(int direction)
		{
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
				_stopping = true;
				RailStop next = NextStop(direction, 1);
				float braking = Speed * Speed / (2 * Brake);
				StoppingAt = next != null && Mathf.Abs(next.S - S) >= braking && Mathf.Abs(next.S - S) < braking + 1200 ? next : null;
			}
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

			float dt = Time.fixedDeltaTime;
			if (Direction != 0)
			{
				// The most it may run at: braking for the line's end, or for the stop it was asked to stop at
				float left = Room(Direction);
				if (_stopping && StoppingAt != null)
				{
					left = Mathf.Min(left, (StoppingAt.S - S) * Direction);
				}

				float allowed = Mathf.Sqrt(2 * Brake * Mathf.Max(0, left));
				float target = _stopping && StoppingAt == null ? 0 : Mathf.Min(Cruise, allowed);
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
					Direction = 0;
					_stopping = false;
				}
			}

			Place(!_placed);
			Shield();
		}

		/// Stands the train still at a distance along its line (tests)
		public void Stand(float s)
		{
			S = Mathf.Clamp(s, EndMargin, Line.Length - EndMargin);
			Speed = 0;
			Direction = 0;
			_stopping = false;
			_placed = false;
		}

		/// Whether the astronaut is inside the train
		public bool Aboard(Vector3 world)
		{
			Vector3 local = Car.ToLocal(world);
			return Mathf.Abs(local.x) < 1.6f && local.y > 0.3f && local.y < 3.6f && Mathf.Abs(local.z) < 33;
		}

		/// The train is kinematic and goes through whatever the line isn't clear of (a hillside over a cutting, a
		/// building at a station): while the astronaut is aboard, nothing but the train touches them, or the hill
		/// comes through the floor and throws them out (Majeric's first ride, 2026-10-24: "the train passed through
		/// the wall but I was knocked out")
		private void Shield()
		{
			if (!_player)
			{
				_player = FindFirstObjectByType<PlayerController>();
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

			// Along the whole train and well ahead of it either way, so what it runs into is let through before it arrives
			int n = Physics.OverlapBoxNonAlloc(Car.ToWorld(new Vector3(0, 2.2f, 0)), new Vector3(1.8f, 1.6f, 45), Near, Car.Body.rotation, ~0,
				QueryTriggerInteraction.Ignore);
			for (int k = 0; k < n; k++)
			{
				Collider c = Near[k];
				if (c.attachedRigidbody == Car.Body || c.attachedRigidbody == _player.Rigidbody || _ignored.Contains(c))
				{
					continue;
				}

				foreach (Collider own in _playerColliders)
				{
					if (own && !own.isTrigger)
					{
						Physics.IgnoreCollision(own, c, true);
					}
				}

				_ignored.Add(c);
			}
		}

		/// Moves the train to its place on the line at the end of this step, carried by the planet's end-of-step pose
		/// (as ElevatorCar.Place)
		private void Place(bool teleport)
		{
			float dt = Time.fixedDeltaTime;
			float radius = _network.Radius;
			Vector3 local = Line.PointAt(S, radius, out Vector3 up);
			Vector3 ahead = Line.PointAt(S + 20, radius, out _), behind = Line.PointAt(S - 20, radius, out _);
			Vector3 forward = Vector3.ProjectOnPlane(ahead - behind, up);
			Quaternion localRotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward : Vector3.Cross(up, Vector3.right), up);

			Vector3 w = _frame.AngularVelocity;
			Quaternion turn = w.sqrMagnitude > 0 ? Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * dt, w) : Quaternion.identity;
			Quaternion planetRotation = turn * _frame.PhysicsRotation;
			Vector3 planetPosition = _body.Position + _body.Velocity * dt;
			Vector3 position = planetPosition + planetRotation * local;
			Quaternion rotation = planetRotation * localRotation;
			float jump = (_body.Velocity.magnitude + w.magnitude * radius + Cruise) * dt * 3 + 50;
			// The train's own turning on the line's curves, with the planet's: a rider 20 m from its middle on a 150 m
			// curve moves a metre a second across it, which the car's frame must know of
			Vector3 own = Vector3.zero;
			if (_placed)
			{
				(Quaternion.Inverse(_lastLocal) * localRotation).ToAngleAxis(out float degrees, out Vector3 axis);
				if (degrees > 180)
				{
					degrees -= 360;
				}

				if (!float.IsNaN(axis.x) && Mathf.Abs(degrees) > 1e-5f)
				{
					own = planetRotation * (_lastLocal * axis) * (degrees * Mathf.Deg2Rad / dt);
				}
			}

			_lastLocal = localRotation;
			Car.Move(position, rotation, dt, teleport || (Car.Body.position - position).magnitude > jump, w + own);
			_placed = true;
		}

		/// Puts the astronaut on board, standing in the middle car's aisle (tests and renders); what it did
		public string Board()
		{
			PlayerController player = FindFirstObjectByType<PlayerController>();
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
		}
	}

	/// A train's cab: F starts the train that way, or stops it
	public class RailCab : Interactable
	{
		public RailTrain train;
		public int direction = 1;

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

			train.Press(direction);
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
			PlayerController player = FindFirstObjectByType<PlayerController>();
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
			Rigidbody rb = train.Car.Body;
			Vector3 up = rb.rotation * Vector3.up;
			Vector3 forward = rb.rotation * (transform.localRotation * Vector3.forward);
			Vector3 spot = rb.position + rb.rotation * standLocal;
			Quaternion rotation = Quaternion.LookRotation(forward, up);
			_rider.transform.SetPositionAndRotation(spot, rotation);
			ForgetZones(null);
			_rider.gameObject.SetActive(true);
			_rider.Rigidbody.position = spot;
			_rider.Rigidbody.rotation = rotation;
			_rider.Rigidbody.linearVelocity = train.Car.VelocityAt(spot);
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
