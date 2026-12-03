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
	/// The cars are rideable: each is a kinematic rigidbody (MonorailCarKit's car, a doorway on each side, level with the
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
		[Tooltip("No longer drawn: the cars make their own materials (MonorailCarKit). Kept for the prefab and its set-up")]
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

		/// How far from the camera a car's lamps are lit (m)
		private const float LampReach = 120;

		private readonly List<float> _stops = new();
		private readonly List<(float from, float distance, float travel)> _legs = new();
		private readonly List<MonorailCar> _cars = new();
		private float _cycle;
		private MonorailCarKit.Parts _parts;
		private readonly List<Light> _lamps = new();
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
			_parts = MonorailCarKit.Make(carLength);
			EndlessManager endless = FindAnyObjectByType<EndlessManager>();
			for (int t = 0; t < trains; t++)
			{
				for (int c = 0; c < cars; c++)
				{
					MonorailCar car = MonorailCarKit.Build($"Monorail train {t + 1} car {c + 1}", layer, _parts, _lamps);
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

			_parts?.Destroy(false);
		}

		/// A car's lamps are lit within LampReach of the camera
		private void LateUpdate()
		{
			Camera eye = Camera.main;
			if (!eye)
			{
				return;
			}
			Vector3 from = eye.transform.position;
			foreach (Light lamp in _lamps)
			{
				LampFade.Switch(lamp, lamp && (lamp.transform.position - from).sqrMagnitude < LampReach * LampReach);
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
