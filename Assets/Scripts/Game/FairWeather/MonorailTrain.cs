using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FairWeather
{
	/// The monorail's trains, running round the loop on top of the beam from station to station: accelerating,
	/// cruising, braking to a stop at each deck and waiting there a while. Their place is a pure function of time, so
	/// every train keeps its timetable; with the stations evenly spaced and a train per station, every train stands at
	/// a station at the same moment.
	///
	/// The cars are rideable: each is a kinematic rigidbody (a hollow car with doors on both sides, level with the
	/// platforms) moved each physics step to where the ring will be at the end of the step, as the ring itself is, so
	/// a passenger is carried by friction like anyone standing on the floor. They run after the bodies and the
	/// habitat and before the astronaut (execution order), so a passenger's controller sees this step's motion of the
	/// car under their feet, not the last one's; and they are shifted with the floating origin.
	[DefaultExecutionOrder(-800)]
	public class MonorailTrain : MonoBehaviour
	{
		/// The chart this builds in: Fair Weather's ring (see GroundSpace). Set it before the object is
		/// enabled to build into another ground.
		public GroundSpace Space { get; set; } = GroundSpace.Ring;

		public TextAsset networks;
		public Material material;
		[Tooltip("Trains on the loop: 0 for one per station")]
		public int trains;
		public int cars = 3;
		public float carLength = 12;
		public float cruise = 25;
		public float acceleration = 1;
		public float dwell = 15;
		[Tooltip("How far the cars' floors stand above the platforms (metres): a small step in, and a passenger stands on the car alone")]
		public float floorLift = 0.1f;
		[Tooltip("The cars' layer: the ring's (walkable)")]
		public int layer = 10;

		private readonly List<float> _stops = new();
		private readonly List<(float from, float distance, float travel)> _legs = new();
		private readonly List<MonorailCar> _cars = new();
		private float _cycle;
		private Mesh _mesh;
		private SpinHabitat _habitat;

		private void Start()
		{
			Networks data = networks ? Networks.FromJson(networks.text) : null;
			_habitat = GetComponentInParent<SpinHabitat>();
			if (data == null || !_habitat)
			{
				return;
			}
			_stops.AddRange(data.routes.Where(r => r.kind == Networks.Kind.StationDeck)
				.Select(r => Space.Wrap(r.points[0].x + Space.Delta(r.points[0].x, r.points[^1].x) / 2)).OrderBy(s => s));
			if (_stops.Count == 0)
			{
				_stops.Add(0);
			}
			for (int k = 0; k < _stops.Count; k++)
			{
				float next = _stops[(k + 1) % _stops.Count];
				float distance = Mathf.Repeat(next - _stops[k], Space.Length);
				if (distance < 1)
				{
					distance = Space.Length;
				}
				_legs.Add((_stops[k], distance, Travel(distance)));
				_cycle += Travel(distance) + dwell;
			}

			if (trains <= 0)
			{
				trains = _stops.Count;
			}
			_mesh = CarMesh();
			EndlessManager endless = FindAnyObjectByType<EndlessManager>();
			for (int t = 0; t < trains; t++)
			{
				for (int c = 0; c < cars; c++)
				{
					MonorailCar car = BuildCar($"Monorail train {t + 1} car {c + 1}");
					car.train = t;
					car.index = c;
					car.Ring = _habitat.Body;
					_cars.Add(car);
					if (endless)
					{
						endless.AddPhysicsObject(car.transform);
					}
				}
			}

			Place(true);
		}

		private void OnDestroy()
		{
			foreach (MonorailCar car in _cars)
			{
				if (car)
				{
					Destroy(car.gameObject);
				}
			}

			if (_mesh)
			{
				Destroy(_mesh);
			}
		}

		private void FixedUpdate()
		{
			if (_legs.Count > 0 && _habitat)
			{
				Place(false);
			}
		}

		/// Moves every car to where it will be at the end of this physics step: its place on the ring by the
		/// timetable, carried by the ring's end-of-step pose
		private void Place(bool teleport)
		{
			float dt = Time.fixedDeltaTime;
			float time = CrewClock.WorldFixedTime + dt;   // the shared step clock in a multiplayer game
			Vector3 ringPosition = _habitat.TargetPosition;
			Quaternion ringRotation = _habitat.TargetRotation;
			float jump = _habitat.Body ? _habitat.Body.Velocity.magnitude * dt * 3 + 50 : 200;
			foreach (MonorailCar car in _cars)
			{
				float head = Head(time + car.train * _cycle / trains);
				float s = Space.Wrap(head - car.index * (carLength + 0.8f));
				// A hand's breadth above the platform, so a passenger stands on the car, not on the deck under it
				Vector3 localPosition = Space.ToLocal(s, 0, Networks.PlatformHeight + floorLift);
				Quaternion localRotation = Quaternion.LookRotation(Space.Along(s), Space.Up(s));
				Vector3 position = ringPosition + ringRotation * localPosition;
				Quaternion rotation = ringRotation * localRotation;
				car.Move(position, rotation, dt, teleport || (car.Body.position - position).magnitude > jump, _habitat.AngularVelocity);
			}
		}

		/// Time to cover a distance from a standstill to a standstill
		private float Travel(float d)
		{
			float run = cruise * cruise / acceleration;
			return d >= run ? d / cruise + cruise / acceleration : 2 * Mathf.Sqrt(d / acceleration);
		}

		/// Distance covered t seconds into a leg of length d
		private float Covered(float d, float t)
		{
			float total = Travel(d);
			float ramp = Mathf.Min(cruise / acceleration, total / 2);
			float top = acceleration * ramp;
			if (t <= ramp)
			{
				return 0.5f * acceleration * t * t;
			}
			if (t >= total - ramp)
			{
				float left = total - t;
				return d - 0.5f * acceleration * left * left;
			}

			return 0.5f * acceleration * ramp * ramp + top * (t - ramp);
		}

		/// Where a train's head is at a time
		private float Head(float time)
		{
			float t = Mathf.Repeat(time, _cycle);
			foreach ((float from, float distance, float travel) in _legs)
			{
				if (t < dwell)
				{
					return from;
				}
				t -= dwell;
				if (t < travel)
				{
					return from + Covered(distance, t);
				}
				t -= travel;
			}

			return _stops[0];
		}

		// ---------------------------------------------------------------------------------------------------------
		// The car: hollow, with a door on each side in the middle, its floor level with the platforms

		private const float Width = 2.9f;
		private const float Height = 2.5f;
		private const float Door = 1.1f;

		private MonorailCar BuildCar(string name)
		{
			GameObject go = new GameObject(name) { layer = layer };
			go.AddComponent<MeshFilter>().sharedMesh = _mesh;
			go.AddComponent<MeshRenderer>().sharedMaterial = material;
			Rigidbody rb = go.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
			float half = carLength / 2;
			void Box(Vector3 centre, Vector3 size)
			{
				BoxCollider box = go.AddComponent<BoxCollider>();
				box.center = centre;
				box.size = size;
			}

			Box(new Vector3(0, -0.15f, 0), new Vector3(Width, 0.3f, carLength));                 // floor
			Box(new Vector3(0, Height + 0.15f, 0), new Vector3(Width, 0.3f, carLength));         // roof
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (Width / 2 - 0.05f);
				float length = half - Door;
				Box(new Vector3(x, Height / 2, -(Door + length / 2)), new Vector3(0.1f, Height, length));
				Box(new Vector3(x, Height / 2, Door + length / 2), new Vector3(0.1f, Height, length));
				Box(new Vector3(0, Height / 2, side * (half - 0.05f)), new Vector3(Width, Height, 0.1f));   // ends
			}

			MonorailCar car = go.AddComponent<MonorailCar>();
			car.Body = rb;
			return car;
		}

		private Mesh CarMesh()
		{
			MeshKit kit = new MeshKit(Space);
			float half = carLength / 2;
			Color white = new Color(0.95f, 0.95f, 0.93f);
			Color glass = new Color(0.35f, 0.55f, 0.75f, 0);
			Color seat = new Color(0.30f, 0.72f, 0.82f);
			Color dark = new Color(0.30f, 0.32f, 0.35f);
			Vector3 right = Vector3.right;
			Vector3 up = Vector3.up;
			Vector3 forward = Vector3.forward;
			void Box(Vector3 c, Vector3 size, Color colour, float lit = 1) => kit.Box(c, right * size.x / 2, up * size.y / 2, forward * size.z / 2, colour, true, lit);

			Box(new Vector3(0, -0.15f, 0), new Vector3(Width, 0.3f, carLength), white);                 // floor
			Box(new Vector3(0, -0.8f, 0), new Vector3(2.0f, 1.0f, carLength - 2), dark);               // bogie skirt round the beam
			Box(new Vector3(0, Height + 0.2f, 0), new Vector3(Width + 0.1f, 0.4f, carLength + 0.2f), white);   // roof
			Box(new Vector3(0, Height - 0.02f, 0), new Vector3(1.2f, 0.04f, carLength - 1), TownGrammar.Lantern, 0);   // ceiling light
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (Width / 2 - 0.05f);
				float length = half - Door;
				foreach (float z in new[] { -(Door + length / 2), Door + length / 2 })
				{
					Box(new Vector3(x, 0.45f, z), new Vector3(0.1f, 0.9f, length), white);
					Box(new Vector3(x, 1.45f, z), new Vector3(0.08f, 1.1f, length), glass);
					Box(new Vector3(x, 2.25f, z), new Vector3(0.1f, 0.5f, length), white);
					Box(new Vector3(side * (Width / 2 - 0.45f), 0.25f, z), new Vector3(0.7f, 0.5f, length - 0.6f), seat);   // benches
				}

				Box(new Vector3(0, 0.45f, side * (half - 0.05f)), new Vector3(Width, 0.9f, 0.1f), white);
				Box(new Vector3(0, 1.45f, side * (half - 0.05f)), new Vector3(Width, 1.1f, 0.08f), glass);
				Box(new Vector3(0, 2.25f, side * (half - 0.05f)), new Vector3(Width, 0.5f, 0.1f), white);
				Box(new Vector3(side * (Width / 2 + 0.02f), 2.45f, 0), new Vector3(0.04f, 0.08f, carLength), TownGrammar.Accent);
			}

			return kit.ToMesh("Monorail car");
		}
	}

	/// A monorail car's own motion, for whatever stands in it: the velocity of any point of it (the ring's spin and
	/// orbit, plus the car's run along the ring), and a frame a standing passenger can hold their place in
	public class MonorailCar : MonoBehaviour, IRotatingFrame
	{
		public Rigidbody Body;
		public int train, index;
		public CelestialBody Ring;

		CelestialBody IRotatingFrame.Body => Ring;
		public Vector3 AngularVelocity => _angular;
		public Quaternion PhysicsRotation => Body.rotation;
		public Vector3 ToLocal(Vector3 point) => Quaternion.Inverse(Body.rotation) * (point - Body.position);
		public Vector3 ToWorld(Vector3 local) => Body.position + Body.rotation * local;

		private Vector3 _velocity;
		private Vector3 _angular;
		private Vector3 _centre;

		public void Move(Vector3 position, Quaternion rotation, float dt, bool teleport, Vector3 angular)
		{
			if (teleport)
			{
				Body.position = position;
				Body.rotation = rotation;
				transform.SetPositionAndRotation(position, rotation);
				_velocity = Vector3.zero;
			}
			else
			{
				_velocity = (position - Body.position) / dt;
				Body.MovePosition(position);
				Body.MoveRotation(rotation);
			}

			_angular = angular;
			_centre = position;
		}

		public Vector3 VelocityAt(Vector3 point) => _velocity + Vector3.Cross(_angular, point - _centre);
	}
}
