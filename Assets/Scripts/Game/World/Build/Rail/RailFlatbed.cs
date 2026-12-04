using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace World
{
	/// A one-seat flatbed for riding the railway and looking at it (Majeric, 2026-11-03: "I should have a little flatbed
	/// 'car' that it's a single player that I can spawn for debugging purposes to follow a track"). F10 puts it on the
	/// nearest track with the astronaut seated, facing the way they look; F10 again takes it away. W speeds up, S slows down
	/// and backs, Space stops; it follows its line, turnouts and all, and stops at the line's ends. F stands up on the deck,
	/// and sits down again. Coming to a junction, A and D (or the arrow keys) set the switch left or right while it's more
	/// than Lock ahead, and the HUD shows the ways and the one set; left alone it keeps to its line. Its head and tail lamps
	/// come on at dusk. On in the editor and with the debug tools on, as F7 is.
	///
	/// It rides as a train's car does (RailTrain): a kinematic rigidbody the astronaut takes as ground, moved each physics
	/// step to its place on the line, on two bogies, carried by the planet's end-of-step pose
	[DefaultExecutionOrder(-800)]
	public class RailFlatbed : MonoBehaviour
	{
		/// The key that brings it and takes it away

		/// The fastest it goes (m/s: 120 km/h), how fast it gathers speed and how hard it brakes (m/s^2)
		private const float Fastest = 120 / 3.6f, Accelerate = 3, Brake = 6;

		/// How far the nearest track may be for it to be put there (m), and how long a message stays (s)
		private const float Reach = 300, MessageSeconds = 3;

		/// Its bogies' distance from its middle along the line, how far short of a line's end it stops, and the deck's size and
		/// height (m: its top where the train's floor is, over the top of the ballast)
		private const float Bogie = 2, EndMargin = 4, DeckHalfWidth = 1.4f, DeckHalfLength = 3, DeckTop = 0.95f, DeckDepth = 0.35f;

		/// The headlamps' reach (m), cone (degrees) and brightness, set as the flashlight's are; the tail lamps' reach and
		/// brightness; and how long the lamps take to come on at dusk (s)
		private const float HeadRange = 60, HeadAngle = 50, HeadIntensity = 2, TailRange = 4, TailIntensity = 1, DuskSeconds = 2.5f;

		/// How far ahead a junction is shown (m), and how near it the switch can no longer be changed: the front bogie two
		/// samples short of the meeting, where the line beyond starts to bend the rails it stands on
		private const float Sight = 1000, Lock = Bogie + 2 * RailLine.Spacing + 1;

		private static readonly Color HeadColour = new(1, 0.93f, 0.78f), TailColour = new(1, 0.08f, 0.04f);

		private static RailFlatbed _flatbed;
		private static string _message;
		private static float _messageUntil;

		/// The coming junction for the HUD while riding: its title (null when none), the ways (the one set marked), and
		/// whether the switch can still be changed
		public static string JunctionTitle { get; private set; }
		public static readonly List<(string text, bool warn)> JunctionRows = new();
		public static bool JunctionOpen { get; private set; }

		private RailNetwork _network;
		private CelestialBody _body;
		private PlanetRotation _frame;
		private RailLine _line;
		private MonorailCar _car;
		private RailSeat _seat;
		private float _s, _speed;
		private bool _placed;

		/// The lamps, their lenses' own materials, and how far on they are (0 by day, 1 by night)
		private Light[] _lamps;
		private Material _headLens, _tailLens;
		private float _lit, _litVelocity;

		/// The way the deck faces along the line: 1 ahead, -1 back; W drives it that way
		private int _facing = 1;

		/// A meeting on the line with a way to choose: its stretch start, the ways on left to right with how far each lies
		/// to the left and the line it runs on along, and the one the line takes (null where it ends)
		private sealed class Junction
		{
			public int K;
			public List<LayoutRailway.End> Ways;
			public float[] Aside;
			public string[] Names;
			public LayoutRailway.End Taken;
		}

		/// The line's junctions met going ahead along it, nearest the start first, and going back, nearest the end first
		private readonly List<Junction> _ahead = new(), _back = new();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void ResetStatics()
		{
			_flatbed = null;
			_message = null;
			_messageUntil = 0;
			JunctionTitle = null;
			JunctionRows.Clear();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!GameConsole.Listening || FindFirstObjectByType<RailFlatbedKey>())
			{
				return;
			}

			new GameObject("Rail Flatbed Key").AddComponent<RailFlatbedKey>();
		}

		/// F10's work: a flatbed on the nearest track, or the one there is taken away
		public static void Toggle()
		{
			if (_flatbed)
			{
				_flatbed.Remove();
				Say("Flatbed taken away");
				return;
			}

			RailNetwork network = RailNetwork.Instance;
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			if (!network || network.Body == null || network.Lines.Count == 0 || !player || !player.gameObject.activeInHierarchy)
			{
				Say("No railway here, or you're seated");
				return;
			}

			PlanetRotation frame = network.Body.GetComponent<PlanetRotation>();
			if (!frame)
			{
				Say("No railway here");
				return;
			}

			Vector3 local = Quaternion.Inverse(frame.PhysicsRotation) * (player.Rigidbody.position - network.Body.Position);
			RailLine nearest = null;
			int at = 0;
			float best = float.PositiveInfinity;
			foreach (RailLine line in network.Lines)
			{
				for (int i = 0; i < line.Count; i++)
				{
					float d = (line.Point(i, network.Radius) - local).sqrMagnitude;
					if (d < best)
					{
						best = d;
						nearest = line;
						at = i;
					}
				}
			}

			float distance = Mathf.Sqrt(best);
			if (nearest == null || distance > Reach)
			{
				Say(nearest == null ? "No track" : $"The nearest track is {distance:F0} m away: F10 within {Reach:F0} m of it");
				return;
			}

			_flatbed = Make(network, frame, nearest, Mathf.Clamp(at * RailLine.Spacing, EndMargin, nearest.Length - EndMargin), player);
			Say($"Flatbed on {nearest.Name}: {GameInput.KeyName(GameInput.Forward)} and {GameInput.KeyName(GameInput.Back)} to go, {GameInput.KeyName(GameInput.Jump)} stops, " +
				$"{GameInput.KeyName(GameInput.Interact)} stands, {GameInput.KeyName(GameInput.Flatbed)} takes it away");
		}

		private static RailFlatbed Make(RailNetwork network, PlanetRotation frame, RailLine line, float s, PlayerController player)
		{
			GameObject go = new("Debug Flatbed") { layer = network.gameObject.layer };
			RailFlatbed flatbed = go.AddComponent<RailFlatbed>();
			flatbed._network = network;
			flatbed._body = network.Body;
			flatbed._frame = frame;
			flatbed._line = line;
			flatbed._s = s;
			Rigidbody rb = go.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
			MonorailCar car = go.AddComponent<MonorailCar>();
			car.Body = rb;
			car.Ring = network.Body;
			car.train = -1;
			flatbed._car = car;
			EndlessManager endless = FindFirstObjectByType<EndlessManager>();
			if (endless)
			{
				endless.AddPhysicsObject(go.transform);
			}

			// Facing the way the astronaut looks, along the line
			Vector3 look = Quaternion.Inverse(frame.PhysicsRotation) * player.Camera.transform.forward;
			Vector3 ahead = line.PointAt(s + 1, network.Radius, out Vector3 _) - line.PointAt(s - 1, network.Radius, out Vector3 _);
			flatbed._facing = Vector3.Dot(look, ahead) >= 0 ? 1 : -1;
			flatbed.Build();
			flatbed.Survey();
			flatbed.Place(true);
			flatbed._seat.Sit();
			return flatbed;
		}

		/// The deck, a seat on it and the seat's zone, in the flatbed's own space (forward along its facing)
		private void Build()
		{
			Material material = _network.MaterialFor(0);
			Part("Deck", new Vector3(0, DeckTop - DeckDepth / 2, 0), new Vector3(2 * DeckHalfWidth, DeckDepth, 2 * DeckHalfLength), material, true);
			Part("Seat", new Vector3(0, DeckTop + 0.25f, -0.6f), new Vector3(0.7f, 0.5f, 0.6f), material, true);
			Part("Seat Back", new Vector3(0, DeckTop + 0.75f, -0.95f), new Vector3(0.7f, 0.6f, 0.1f), material, false);
			GameObject zone = new("Seat Zone") { layer = gameObject.layer };
			zone.transform.SetParent(transform, false);
			zone.transform.localPosition = new Vector3(0, DeckTop + 0.5f, -0.6f);
			BoxCollider trigger = zone.AddComponent<BoxCollider>();
			trigger.isTrigger = true;
			trigger.size = new Vector3(1.2f, 1.6f, 1.2f);
			Transform eye = new GameObject("Eye").transform;
			eye.SetParent(zone.transform, false);
			eye.localPosition = new Vector3(0, 0.95f, 0.1f);
			_seat = zone.AddComponent<RailSeat>();
			_seat.car = _car;
			_seat.eye = eye;
			// Up on the deck in front of the seat (a capsule centre)
			_seat.standLocal = new Vector3(0, DeckTop + 0.95f, 1.2f);
			Lamps();
		}

		/// Two headlamps at the front corners, lighting the track ahead, and two red tail lamps at the back: each a lens on
		/// the deck's end with a real light in front of it. They come on as the light goes (Daylight), as the town's lamps do
		private void Lamps()
		{
			// The rail kit's warm lamp (RailGraphs.LampSlot, in the editor's assembly)
			Material lamp = _network.MaterialFor(4);
			_headLens = new Material(lamp) { name = "Flatbed Headlamp" };
			_tailLens = new Material(lamp) { name = "Flatbed Tail Lamp", color = TailColour * 0.3f };
			_lamps = new Light[4];
			float y = DeckTop - DeckDepth / 2;
			for (int i = 0; i < 2; i++)
			{
				float x = (i == 0 ? -1 : 1) * (DeckHalfWidth - 0.25f);
				string side = i == 0 ? "Left" : "Right";
				Part($"{side} Headlamp", new Vector3(x, y, DeckHalfLength + 0.03f), new Vector3(0.3f, 0.18f, 0.06f), _headLens, false);
				_lamps[i] = Lamp($"{side} Headlamp Light", new Vector3(x, y, DeckHalfLength + 0.1f), Quaternion.Euler(4, 0, 0), LightType.Spot, HeadColour, HeadRange, HeadIntensity);
				_lamps[i].spotAngle = HeadAngle;
				_lamps[i].innerSpotAngle = HeadAngle / 2;
				Part($"{side} Tail Lamp", new Vector3(x, y, -DeckHalfLength - 0.03f), new Vector3(0.2f, 0.12f, 0.06f), _tailLens, false);
				_lamps[2 + i] = Lamp($"{side} Tail Lamp Light", new Vector3(x, y, -DeckHalfLength - 0.15f), Quaternion.Euler(0, 180, 0), LightType.Point, TailColour, TailRange, TailIntensity);
			}

			ShowLamps();
		}

		private Light Lamp(string name, Vector3 position, Quaternion rotation, LightType type, Color colour, float range, float intensity)
		{
			GameObject go = new(name) { layer = gameObject.layer };
			go.transform.SetParent(transform, false);
			go.transform.localPosition = position;
			go.transform.localRotation = rotation;
			Light light = go.AddComponent<Light>();
			light.type = type;
			light.color = colour;
			light.range = range;
			light.intensity = intensity;
			light.shadows = LightShadows.None;
			light.enabled = false;
			return light;
		}

		/// The lamps and their lenses as far on as the dusk has them
		private void ShowLamps()
		{
			bool on = _lit > 0.01f;
			for (int i = 0; i < _lamps.Length; i++)
			{
				_lamps[i].enabled = on;
				_lamps[i].intensity = _lit * (i < 2 ? HeadIntensity : TailIntensity);
			}

			_headLens.SetColor(EmissionColor, HeadColour * (2.2f * _lit));
			_tailLens.SetColor(EmissionColor, TailColour * (2.2f * _lit));
		}

		private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

		private void Part(string name, Vector3 centre, Vector3 size, Material material, bool solid)
		{
			GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
			part.name = name;
			part.layer = gameObject.layer;
			part.transform.SetParent(transform, false);
			part.transform.localPosition = centre;
			part.transform.localScale = size;
			part.GetComponent<MeshRenderer>().sharedMaterial = material;
			if (!solid)
			{
				Destroy(part.GetComponent<Collider>());
			}
		}

		private void FixedUpdate()
		{
			if (!_body || !_frame || _line == null)
			{
				return;
			}

			float dt = Time.fixedDeltaTime;
			bool riding = RailSeat.Occupied == _seat;
			bool ahead = riding && GameInput.Forward.IsPressed(), back = riding && GameInput.Back.IsPressed(), stop = riding && GameInput.Jump.IsPressed();
			if (stop)
			{
				_speed = Mathf.MoveTowards(_speed, 0, Brake * dt);
			}
			else if (ahead != back)
			{
				// Against its way it brakes first, then backs
				float want = ahead ? 1 : -1;
				_speed = Mathf.Clamp(_speed + want * (_speed * want < 0 ? Brake : Accelerate) * dt, -Fastest, Fastest);
			}

			float s = _s + _facing * _speed * dt;
			if (s < EndMargin || s > _line.Length - EndMargin)
			{
				s = Mathf.Clamp(s, EndMargin, _line.Length - EndMargin);
				_speed = 0;
			}

			_s = s;
			Place(!_placed);
		}

		/// Finds the junctions along the line, each way: where more than one way goes on, or one where the line ends or
		/// turns back
		private void Survey()
		{
			_ahead.Clear();
			_back.Clear();
			LayoutRailway.Network routes = _network.Routes;
			if (routes == null || _line.Way == null)
			{
				return;
			}

			int n = _line.Way.Count;
			for (int k = 1; k <= n; k++)
			{
				Survey(routes, _ahead, k, 1);
			}

			for (int k = n - 1; k >= 0; k--)
			{
				Survey(routes, _back, k, -1);
			}
		}

		private void Survey(LayoutRailway.Network routes, List<Junction> junctions, int k, int direction)
		{
			List<LayoutRailway.End> ways = routes.Choices(_line, k, direction, out LayoutRailway.End taken, out float[] aside);
			if (ways.Count == 0 || ways.Count == 1 && ways[0] == taken)
			{
				return;
			}

			string[] names = new string[ways.Count];
			for (int i = 0; i < ways.Count; i++)
			{
				names[i] = routes.LineOf(ways[i], _network.Lines);
			}

			junctions.Add(new Junction { K = k, Ways = ways, Aside = aside, Names = names, Taken = taken });
		}

		/// The way it's going along the line: moving, the way it moves; stopped, the way it faces
		private int Heading => Mathf.Abs(_speed) > 0.01f ? _speed * _facing > 0 ? 1 : -1 : _facing;

		/// The next junction past the front bogie going `heading`, within Sight, and how far it is
		private Junction Coming(int heading, out float distance)
		{
			foreach (Junction junction in heading > 0 ? _ahead : _back)
			{
				distance = (_line.WayStart[junction.K] - _s) * heading;
				if (distance > Bogie)
				{
					return distance <= Sight ? junction : null;
				}
			}

			distance = 0;
			return null;
		}

		/// A and D (or the arrow keys) set the coming junction's switch, a way to the left or right of the one set; the
		/// line is rebuilt to go that way, with the flatbed where it was
		private void Update()
		{
			JunctionTitle = null;
			JunctionRows.Clear();
			if (RailSeat.Occupied != _seat || _line == null)
			{
				return;
			}

			int heading = Heading;
			Junction junction = Coming(heading, out float distance);
			if (junction == null)
			{
				return;
			}

			// (Where the line ends there are no rails past the meeting to bend, so it can be set until the bogie reaches it)
			JunctionOpen = distance > (junction.Taken == null ? Bogie : Lock);
			int step = GameInput.Left.WasPressedThisFrame() || GameInput.LeftArrow.WasPressedThisFrame() ? -1 : GameInput.Right.WasPressedThisFrame() || GameInput.RightArrow.WasPressedThisFrame() ? 1 : 0;
			if (JunctionOpen && step != 0 && Time.timeScale > 0)
			{
				int set = junction.Ways.IndexOf(junction.Taken);
				int to = set < 0 ? step < 0 ? 0 : junction.Ways.Count - 1 : set + step;
				if (to >= 0 && to < junction.Ways.Count)
				{
					_line = _network.Routes.Switched(_line, junction.K, heading, junction.Ways[to], _network.Lines, _s, out _s);
					Survey();
					junction = Coming(heading, out distance);
					if (junction == null)
					{
						return;
					}
				}
			}

			JunctionTitle = JunctionOpen ? $"Junction in {distance:F0} m" : "Junction: switch set";
			if (!junction.Ways.Contains(junction.Taken))
			{
				JunctionRows.Add((junction.Taken == null ? "> Stop: end of the line" : "> Back out, as the line does", false));
			}

			for (int i = 0; i < junction.Ways.Count; i++)
			{
				float aside = junction.Aside[i];
				string way = aside > StraightAside ? "Left" : aside < -StraightAside ? "Right" : "Straight";
				JunctionRows.Add(($"{(junction.Ways[i] == junction.Taken ? "> " : "   ")}{way}: {junction.Names[i]}", false));
			}
		}

		/// How far to one side 60 m out a way may lie and still be called straight (m)
		private const float StraightAside = 3;

		private void LateUpdate()
		{
			if (_lamps != null)
			{
				_lit = Mathf.SmoothDamp(_lit, 1 - Daylight.At(transform.position), ref _litVelocity, DuskSeconds);
				ShowLamps();
			}

			if (RailSeat.Occupied == _seat)
			{
				GameUI.DisplayInteractionInfo($"Flatbed {Mathf.Abs(_speed) * 3.6f:F0} km/h on {_line.Name}: W and S, Space stops, F stands, F10 takes it away");
			}
		}

		/// Where it stands on the line, in the planet's space: between its two bogies, turned along the line its facing way
		private void Pose(out Vector3 position, out Quaternion rotation)
		{
			float radius = _network.Radius;
			Vector3 front = _line.PointAt(_s + _facing * Bogie, radius, out Vector3 upFront), rear = _line.PointAt(_s - _facing * Bogie, radius, out Vector3 upRear);
			Vector3 forward = front - rear;
			position = (front + rear) * 0.5f;
			rotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-4f ? forward : Vector3.Cross(upFront, Vector3.right), upFront + upRear);
		}

		private void Place(bool teleport)
		{
			float dt = Time.fixedDeltaTime;
			Vector3 w = _frame.AngularVelocity;
			Quaternion turn = w.sqrMagnitude > 0 ? Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * dt, w) : Quaternion.identity;
			Quaternion planetRotation = turn * _frame.PhysicsRotation;
			Vector3 planetPosition = _body.Position + _body.Velocity * dt;
			Pose(out Vector3 local, out Quaternion localRotation);
			Vector3 position = planetPosition + planetRotation * local;
			float jump = (_body.Velocity.magnitude + w.magnitude * _network.Radius + Fastest) * dt * 3 + 50;
			_car.Move(position, planetRotation * localRotation, dt, teleport || (_car.Body.position - position).magnitude > jump, w);
			_placed = true;
		}

		/// Stands the astronaut up on the deck if seated, then goes
		private void Remove()
		{
			if (RailSeat.Occupied == _seat)
			{
				_seat.StandUp();
			}

			_flatbed = null;
			Destroy(gameObject);
		}

		private static void Say(string message)
		{
			_message = message;
			_messageUntil = Time.unscaledTime + MessageSeconds;
			GameUI.DisplayInteractionInfo(message);
		}

		/// The last message, while it lasts
		public static string Message => Time.unscaledTime < _messageUntil ? _message : null;

		private void OnDestroy()
		{
			if (_flatbed == this)
			{
				_flatbed = null;
				JunctionTitle = null;
				JunctionRows.Clear();
			}

			Destroy(_headLens);
			Destroy(_tailLens);
		}
	}

	/// Listens for F10 in play, as CellJump does for F7
	public class RailFlatbedKey : MonoBehaviour
	{
		private void Update()
		{
			bool playing = !Frontend.Instance || Frontend.Instance.CurrentPage == Frontend.Page.Playing;
			if (GameInput.Flatbed.WasPressedThisFrame() && Time.timeScale > 0 && playing)
			{
				RailFlatbed.Toggle();
			}

			string message = RailFlatbed.Message;
			if (message != null)
			{
				GameUI.DisplayInteractionInfo(message);
			}
		}
	}
}
