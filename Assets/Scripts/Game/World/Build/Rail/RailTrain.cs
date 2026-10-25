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
		/// The floor's top above the rails' foot line (the platform's top is 0.95)
		private const float FloorTop = 1.0f;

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
			train.BuildColliders();
			train.Place(true);
			return train;
		}

		/// The kit's train graph, its shell given again turned inwards so it shows from inside
		private void BuildBody()
		{
			GeometryGraph graph = WorldGraphs.Find("Rail Train");
			if (!graph)
			{
				Debug.LogWarning("Railways: no Rail Train graph");
				return;
			}

			GraphJob job = GraphJob.Start(graph, new Dictionary<string, object> { ["Seed"] = 1 }, Matrix4x4.identity, null, true);
			GraphResult result = job.Complete(30);
			if (result == null || !result.Ok)
			{
				Debug.LogWarning("Railways: the train's graph failed: " + (result == null ? "no result" : string.Join("; ", result.Errors)));
				return;
			}

			Geometry realised = RealizeInstancesNode.Realize(result.Geometry, 0);
			Transform holder = new GameObject("Cars") { layer = gameObject.layer }.transform;
			holder.SetParent(transform, false);
			foreach (MeshArrays arrays in MeshArrays.Split(realised.Mesh, 0))
			{
				if (arrays.Material == 0)
				{
					// The inside: every face again, wound the other way
					int count = arrays.Triangles.Count, vertices = arrays.Vertices.Count;
					for (int v = 0; v < vertices; v++)
					{
						arrays.Vertices.Add(arrays.Vertices[v]);
						arrays.Normals.Add(-arrays.Normals[v]);
						arrays.Colours.Add(arrays.Colours[v] * 0.92f);
					}

					for (int t = 0; t < count; t += 3)
					{
						arrays.Triangles.Add(arrays.Triangles[t] + vertices);
						arrays.Triangles.Add(arrays.Triangles[t + 2] + vertices);
						arrays.Triangles.Add(arrays.Triangles[t + 1] + vertices);
					}
				}

				Mesh mesh = arrays.ToMesh($"Rail Train {arrays.Material}");
				_meshes.Add(mesh);
				GameObject part = new GameObject(arrays.Material == 0 ? "Body" : arrays.Material == 4 ? "Headlights" : "Trim") { layer = gameObject.layer };
				part.transform.SetParent(holder, false);
				part.AddComponent<MeshFilter>().sharedMesh = mesh;
				part.AddComponent<MeshRenderer>().sharedMaterial = _network.MaterialFor(arrays.Material);
			}
		}

		/// Floor, roof and walls as boxes, with the doors open, and a cab panel at each end
		private void BuildColliders()
		{
			void Box(string name, Vector3 centre, Vector3 size)
			{
				GameObject go = new GameObject(name) { layer = gameObject.layer };
				go.transform.SetParent(transform, false);
				go.transform.localPosition = centre;
				go.AddComponent<BoxCollider>().size = size;
			}

			const float length = 63f, wallX = 1.38f, roof = 3.5f;
			Box("Floor", new Vector3(0, FloorTop - 0.15f, 0), new Vector3(2.8f, 0.3f, length));
			Box("Roof", new Vector3(0, roof + 0.1f, 0), new Vector3(2.8f, 0.2f, length));
			Box("Front End", new Vector3(0, 2.2f, length / 2), new Vector3(2.8f, 2.6f, 0.2f));
			Box("Back End", new Vector3(0, 2.2f, -length / 2), new Vector3(2.8f, 2.6f, 0.2f));
			// The doors: two a side on each car, 1.2 m wide, at 3.28 m either side of its middle
			List<float> gaps = new List<float>();
			foreach (float car in new[] { -21f, 0f, 21f })
			{
				gaps.Add(car - 3.28f);
				gaps.Add(car + 3.28f);
			}

			gaps.Sort();
			foreach (int side in new[] { -1, 1 })
			{
				float from = -length / 2;
				int n = 0;
				foreach (float gap in gaps)
				{
					float to = gap - 0.65f;
					Box($"{(side < 0 ? "Left" : "Right")} Wall {++n}", new Vector3(side * wallX, 2.25f, (from + to) / 2), new Vector3(0.12f, 2.5f, to - from));
					from = gap + 0.65f;
				}

				Box($"{(side < 0 ? "Left" : "Right")} Wall {++n}", new Vector3(side * wallX, 2.25f, (from + length / 2) / 2), new Vector3(0.12f, 2.5f, length / 2 - from));
			}

			Cab("Front Cab", new Vector3(0, FloorTop + 1, length / 2 - 2.2f), 1);
			Cab("Back Cab", new Vector3(0, FloorTop + 1, -length / 2 + 2.2f), -1);
		}

		private void Cab(string name, Vector3 at, int direction)
		{
			GameObject zone = new GameObject(name) { layer = gameObject.layer };
			zone.transform.SetParent(transform, false);
			zone.transform.localPosition = at;
			BoxCollider trigger = zone.AddComponent<BoxCollider>();
			trigger.isTrigger = true;
			trigger.size = new Vector3(2.6f, 2.2f, 3.5f);
			RailCab cab = zone.AddComponent<RailCab>();
			cab.train = this;
			cab.direction = direction;
		}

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
			return Mathf.Abs(local.x) < 1.6f && local.y > 0.3f && local.y < 3.6f && Mathf.Abs(local.z) < 32;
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

			if (!Aboard(_player.Rigidbody.position))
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
}
