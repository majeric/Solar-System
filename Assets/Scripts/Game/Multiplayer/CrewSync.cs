using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// Where a crewmate is, relative to their ship: standing (Seat -1) at Local, turned by Rotation, in the ship's own
/// space; or seated (0 the pilot's seat, 1 to 3 the stations by ShipStation.Kind). Sent a few times a second
public struct CrewPose : IBroadcast
{
	public int Id;
	public int Seat;
	/// Off the ship (on the ground, out on the jetpack): the body whose frame Local and Rotation are in; empty in the ship
	public string Body;
	public Vector3 Local;
	public Quaternion Rotation;
	public float Speed;
	public bool Grounded;
	/// The flashlight on, and where the head looks up or down (degrees, the camera's pitch)
	public bool Light;
	public float Pitch;
}

/// Multiplayer step 1, crewmates in the ship: each player sends their astronaut's pose in the ship's own space, the
/// host passes it on, and everyone shows the others as suited figures in their own copy of the ship (standing,
/// walking, sitting at a station or driving at the pilot's seat: the Universal Animation Library's clips through the
/// suit's humanoid avatar), painted in their lobby colour. Poses are relative to the ship, so this
/// holds before the ship or the solar system are shared. Lives on the Lobby's object while a game is running.
public class CrewSync : MonoBehaviour
{
	// Animator parameters: hashed with Animator.StringToHash (a Shader.PropertyToID id, which the code cleanup
	// (6c9c16b) put here, is another number: the animators silently ignored it)
	private static readonly int GroundedId = Animator.StringToHash("Grounded");
	private static readonly int SeatId = Animator.StringToHash("Seat");
	private static readonly int SpeedId = Animator.StringToHash("Speed");

	private const float SendInterval = 1f / 15, Delay = 0.12f, ForgetAfter = 3f;
	// Beyond this from the ship's centre, a standing crewmate is sent in the body's frame, not the ship's
	private const float OffShip = 20;
	// Seated crewmates are placed by the chair, not the seat's camera (the pilot's is 2 m ahead of the seat): the hips
	// bone just above the cushion and a little towards the back. The chairs, from ShipGraph (graph space, metres since
	// the ship was halved, 2026-10-06): every chair's cushion top is CushionOverFloor over the floor, a station's under
	// its seat point; the pilot's is the pilot's chair's (ShipGraph.PilotChairAt).
	// The hips bone, measured on the clips (AnimationSheet): (0.00, -0.545, -0.57) from the root sitting, (0.00, -0.525,
	// -0.53) driving, and 0.47 m over the soles, so the hips sit 0.125 m over the 0.35 m cushion to put the boots on the
	// floor (the avatar's T-pose rebuilt 2026-10-08, HumanoidTPose: straight legs stand the hips 5 cm higher than before).
	// (Placing by the camera sat them behind the chair's back, then sunk into it: Majeric's screenshots)
	private const float HipsOverCushion = 0.125f, StationHipsBack = 0.12f;
	private static readonly Vector3 StationHips = new(0.00f, -0.545f, -0.57f), DrivingHips = new(0.00f, -0.525f, -0.53f);
	private static readonly Vector3 PilotHipsGraph = Heliopause.GeometryNodes.ShipGraph.PilotChairAt(new Vector3(Heliopause.GeometryNodes.ShipGraph.PilotSeatX, Heliopause.GeometryNodes.ShipGraph.PilotCushionTop + HipsOverCushion, Heliopause.GeometryNodes.ShipGraph.PilotCushionZ - 0.13f));

	private Lobby _lobby;
	private NetworkManager _network;
	private Ship _ship;
	private PlayerController _player;
	private Animator _playerAnimator;
	private Transform _model;
	private Flashlight _flashlight;
	private ShipStation[] _stations;
	private int _myColour = -2;
	private float _nextSend, _nextLook;
	private readonly Dictionary<int, Crewmate> _crew = new();
	private static CrewSync _instance;

	/// Where a crewmate's head is (by their connection's client id), for their voice (CrewVoice); false if unknown
	public static bool HeadOf(int clientId, out Vector3 head)
	{
		head = default;
		if (!_instance || !_instance._crew.TryGetValue(clientId, out Crewmate mate) || !mate.Root)
		{
			return false;
		}
		head = mate.Root.position + mate.Root.up * 1.6f;
		return true;
	}

	/// Who of the crew sits in a seat (0 the pilot's, 1-3 the stations, as CrewPose.Seat), by their latest pose; null if
	/// no one does (or out of a multiplayer game). A seat holds one player at a time (Majeric, 2026-10-03)
	public static string SeatHolder(int seat)
	{
		if (!_instance || !_instance._lobby)
		{
			return null;
		}
		foreach ((int id, Crewmate mate) in _instance._crew)
		{
			if (mate.Samples.Count == 0 || mate.Samples[^1].pose.Seat != seat)
			{
				continue;
			}
			return _instance._lobby.Player(id).Name;
		}

		return null;
	}

	/// The seat number of a station (as CrewPose.Seat)
	public static int SeatOf(ShipStation station) => (int)station.kind + 1;

	private class Crewmate
	{
		public Transform Root;
		public Animator Animator;
		public SuitColours Suit;
		public int Colour = -2;
		public float Heard;
		public CrewTarget Target;
		public Light Lamp;
		public readonly List<(float time, CrewPose pose)> Samples = new();
	}

	public static void Install(Lobby lobby, NetworkManager network)
	{
		CrewSync crew = lobby.GetComponent<CrewSync>();
		if (!crew)
		{
			crew = lobby.gameObject.AddComponent<CrewSync>();
		}
		_instance = crew;
		crew._lobby = lobby;
		crew._network = network;
		network.ServerManager.RegisterBroadcast<CrewPose>(crew.Relay);
		network.ClientManager.RegisterBroadcast<CrewPose>(crew.Receive);
	}

	// ---- the host: pass each pose on to everyone else, stamped with who sent it

	private void Relay(NetworkConnection from, CrewPose pose, Channel channel)
	{
		pose.Id = from.ClientId;
		foreach (NetworkConnection to in _network.ServerManager.Clients.Values)
		{
			if (to != from)
			{
				_network.ServerManager.Broadcast(to, pose, true, Channel.Unreliable);
			}
		}
	}

	// ---- everyone

	private void Receive(CrewPose pose, Channel channel)
	{
		if (!_crew.TryGetValue(pose.Id, out Crewmate mate))
		{
			_crew[pose.Id] = mate = new Crewmate();
		}
		mate.Heard = Time.time;
		mate.Samples.Add((Time.time, pose));
		if (mate.Samples.Count > 20)
		{
			mate.Samples.RemoveAt(0);
		}
	}

	private void Update()
	{
		bool live = _lobby && _lobby.Now == Lobby.State.InLobby && _network && _network.ClientManager.Started;
		if (!live || !FindWorld())
		{
			Clear();
			return;
		}

		// My own suit in my lobby colour
		int colour = _lobby.MyColour;
		if (colour != _myColour && _model)
		{
			_myColour = colour;
			SuitPalette.Apply(_model.GetComponent<SuitColours>(), colour);
		}

		if (Time.time >= _nextSend)
		{
			_nextSend = Time.time + SendInterval;
			_network.ClientManager.Broadcast(MyPose(), Channel.Unreliable);
		}
	}

	private void LateUpdate()
	{
		if (!_ship)
		{
			return;
		}
		List<int> gone = new List<int>();
		foreach (KeyValuePair<int, Crewmate> kv in _crew)
		{
			Crewmate mate = kv.Value;
			if (Time.time - mate.Heard > ForgetAfter)
			{
				gone.Add(kv.Key);
				continue;
			}

			if (!mate.Root && !Make(kv.Key, mate))
			{
				continue;
			}
			LobbyPlayer player = _lobby.Player(kv.Key);
			if (player.Colour != mate.Colour)
			{
				mate.Colour = player.Colour;
				SuitPalette.Apply(mate.Suit, player.Colour);
			}

			Place(mate);
		}

		foreach (int id in gone)
		{
			Forget(_crew[id]);
			_crew.Remove(id);
		}
	}

	/// The game's ship and astronaut (none in the menus)
	private bool FindWorld()
	{
		if (_ship && _player)
		{
			return true;
		}
		if (Time.time < _nextLook)
		{
			return false;
		}
		_nextLook = Time.time + 1;
		_ship = Ship.Main;
		_player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		if (!_ship || !_player)
		{
			return false;
		}
		_model = _player.transform.Find("Astronaut");
		_playerAnimator = _model ? _model.GetComponent<Animator>() : null;
		_stations = _ship.GetComponentsInChildren<ShipStation>(true);
		_myColour = -2;
		return true;
	}

	private CrewPose MyPose()
	{
		Rigidbody shipRb = _ship.Rigidbody;
		Quaternion inverse = Quaternion.Inverse(shipRb.rotation);
		int seat = _ship.IsPiloted ? 0 : _ship.SeatedAt ? (int)_ship.SeatedAt.kind + 1 : -1;
		Vector3 at = _player.Rigidbody.position;
		if (!_flashlight)
		{
			_flashlight = _player.GetComponent<Flashlight>();
		}
		bool light = _flashlight && _flashlight.Shining;
		float pitch = seat < 0 && _player.Camera.transform.parent == _player.transform ? Mathf.DeltaAngle(0, _player.Camera.transform.localEulerAngles.x) : 0;
		if (seat < 0 && (at - shipRb.position).magnitude > OffShip)
		{
			// Away from the ship: by the body they're near, so they stay put when the ship moves
			CelestialBody body = Ship.NearestSurface(at, out _);
			IRotatingFrame frame = CrewFrames.Of(body);
			if (frame != null)
			{
				return new CrewPose
				{
					Seat = -1, Body = body.bodyName, Local = frame.ToLocal(at), Rotation = Quaternion.Inverse(frame.PhysicsRotation) * _player.transform.rotation,
					Speed = _playerAnimator ? _playerAnimator.GetFloat(SpeedId) : 0, Grounded = !_playerAnimator || _playerAnimator.GetBool(GroundedId),
					Light = light, Pitch = pitch,
				};
			}
		}

		return new CrewPose
		{
			Seat = seat,
			Local = inverse * (_player.Rigidbody.position - shipRb.position),
			Rotation = inverse * _player.transform.rotation,
			Speed = _playerAnimator && seat < 0 ? _playerAnimator.GetFloat(SpeedId) : 0,
			Grounded = !_playerAnimator || _playerAnimator.GetBool(GroundedId),
			Light = light, Pitch = pitch,
		};
	}

	/// A crewmate's figure: a copy of my own astronaut's model under a root at the capsule's centre, as on the player
	private bool Make(int id, Crewmate mate)
	{
		if (!_model)
		{
			return false;
		}
		Transform root = new GameObject($"Crewmate {_lobby.Player(id).Name}").transform;
		Transform body = Instantiate(_model.gameObject, root).transform;
		body.name = "Astronaut";
		body.localPosition = _model.localPosition;
		body.localRotation = _model.localRotation;
		body.localScale = _model.localScale;
		body.gameObject.SetActive(true);
		mate.Root = root;
		mate.Target = new CrewTarget(_lobby.Player(id).Name, root, _ship);
		NavTargets.Registered.Add(mate.Target);
		mate.Animator = body.GetComponent<Animator>();
		mate.Suit = body.GetComponent<SuitColours>();
		mate.Colour = -2;
		mate.Lamp = MakeLamp(root);
		return true;
	}

	/// A crewmate's flashlight: a copy of mine (its colour, reach and beam), at the eyes, switched on and aimed by their poses
	private Light MakeLamp(Transform root)
	{
		if (!_flashlight)
		{
			_flashlight = _player ? _player.GetComponent<Flashlight>() : null;
		}
		Light mine = _flashlight ? _flashlight.Lamp : null;
		if (!mine)
		{
			return null;
		}
		Transform head = new GameObject("Flashlight").transform;
		head.SetParent(root, false);
		// Where my camera sits in my astronaut, and the lamp where it sits on the camera
		Vector3 eyes = _player.Camera.transform.parent == _player.transform ? _player.Camera.transform.localPosition : new Vector3(0, 0.7f, 0);
		head.localPosition = eyes + mine.transform.localPosition;
		Light lamp = head.gameObject.AddComponent<Light>();
		lamp.type = LightType.Spot;
		lamp.color = mine.color;
		lamp.intensity = mine.intensity;
		lamp.range = mine.range;
		lamp.spotAngle = mine.spotAngle;
		lamp.innerSpotAngle = mine.innerSpotAngle;
		lamp.shadows = mine.shadows;
		lamp.renderMode = LightRenderMode.ForcePixel;
		lamp.enabled = false;
		return lamp;
	}

	/// Between the two poses either side of a moment a little in the past, so movement reads smoothly
	private void Place(Crewmate mate)
	{
		if (mate.Samples.Count == 0)
		{
			return;
		}
		float at = Time.time - Delay;
		int b = mate.Samples.FindIndex(s => s.time >= at);
		CrewPose pose;
		if (b <= 0)
		{
			pose = mate.Samples[b < 0 ? mate.Samples.Count - 1 : 0].pose;
		}
		else
		{
			(float t0, CrewPose p0) = mate.Samples[b - 1];
			(float t1, CrewPose p1) = mate.Samples[b];
			float k = Mathf.InverseLerp(t0, t1, at);
			pose = p1;
			pose.Local = Vector3.Lerp(p0.Local, p1.Local, k);
			pose.Rotation = Quaternion.Slerp(p0.Rotation, p1.Rotation, k);
			pose.Speed = Mathf.Lerp(p0.Speed, p1.Speed, k);
			if (p0.Seat != p1.Seat || p0.Body != p1.Body)
			{
				pose = k < 0.5f ? p0 : p1;
			}
		}

		Transform ship = _ship.transform;
		Transform seat = Seat(pose.Seat);
		if (seat)
		{
			// At the console, facing it, the head where that seat's camera is
			Vector3 up = ship.up;
			Quaternion facing = pose.Seat == 0 ? ship.rotation : Quaternion.LookRotation(Vector3.ProjectOnPlane(seat.forward, up), up);
			Vector3 hips = Hips(pose.Seat, seat, facing);
			mate.Root.SetPositionAndRotation(hips - facing * (pose.Seat == 0 ? DrivingHips : StationHips), facing);
		}
		else if (!string.IsNullOrEmpty(pose.Body) && CrewFrames.ByName(pose.Body) is { } frame)
		{
			mate.Root.SetPositionAndRotation(CrewFrames.RenderedToWorld(frame, pose.Local), CrewFrames.RenderedRotation(frame, pose.Rotation));
		}
		else
		{
			mate.Root.SetPositionAndRotation(ship.position + ship.rotation * pose.Local, ship.rotation * pose.Rotation);
		}

		// Their flashlight, as they have it: off in a seat, as mine is
		if (mate.Lamp)
		{
			mate.Lamp.enabled = pose.Light && !seat;
			mate.Lamp.transform.localRotation = Quaternion.Euler(pose.Pitch, 0, 0);
		}

		// The library's animations: driving at the pilot's seat (Seat 2), sitting at a station (1), else moving
		if (mate.Animator)
		{
			mate.Animator.SetFloat(SpeedId, seat ? 0 : pose.Speed);
			mate.Animator.SetBool(GroundedId, seat || pose.Grounded);
			mate.Animator.SetInteger(SeatId, !seat ? 0 : pose.Seat == 0 ? 2 : 1);
		}
	}

	/// Where a seated crewmate's hips go, in the world: on the chair of that seat
	private Vector3 Hips(int seat, Transform seatPoint, Quaternion facing)
	{
		Transform graph = _ship.transform.Find("Ship Model/Baked Ship Graph");
		if (!graph)
		{
			return seatPoint.position - _ship.transform.up * 0.57f;
		}
		if (seat == 0)
		{
			return graph.TransformPoint(PilotHipsGraph);
		}
		Vector3 local = graph.InverseTransformPoint(seatPoint.position);
		local.y = Heliopause.GeometryNodes.ShipGraph.FloorTopMetres + Heliopause.GeometryNodes.ShipGraph.CushionOverFloor + HipsOverCushion;
		return graph.TransformPoint(local) - facing * Vector3.forward * StationHipsBack;
	}

	private Transform Seat(int seat)
	{
		if (seat == 0)
		{
			return _ship.camViewPoint;
		}
		if (seat < 1)
		{
			return null;
		}
		foreach (ShipStation station in _stations)
		{
			if ((int)station.kind == seat - 1)
			{
				return station.seatPoint;
			}
		}
		return null;
	}

	private static void Forget(Crewmate mate)
	{
		if (mate.Target != null)
		{
			NavTargets.Registered.Remove(mate.Target);
		}
		if (mate.Root)
		{
			Destroy(mate.Root.gameObject);
		}
	}

	private void Clear()
	{
		foreach (Crewmate mate in _crew.Values)
		{
			Forget(mate);
		}
		_crew.Clear();
		_ship = null;
		_player = null;
		_myColour = -2;
	}
}

/// A crewmate as a target for the HUD: marked in space like the bodies (named, with the distance), and lockable, so
/// a player who's gone out on the jetpack or been left behind can be found. Not marked inside the ship
public class CrewTarget : NavTarget
{
	private readonly string _name;
	private readonly Transform _root;
	private readonly Ship _ship;

	public CrewTarget(string name, Transform root, Ship ship)
	{
		_name = name;
		_root = root;
		_ship = ship;
	}

	public override NavTargetKind Kind => NavTargetKind.Crewmate;
	public override string Name => _name;
	public override bool Exists => _root;
	public override Vector3 Position => _root ? _root.position : Vector3.zero;
	public override float Radius => 1;
	public override CelestialBody Body => null;

	/// Moving with the ship when near it (seated, or walking the cabin); else not known, so the body nearest
	public override Vector3 VelocityAt(Vector3 point)
	{
		if (_ship && (Position - _ship.Rigidbody.position).magnitude < 15)
		{
			return _ship.VelocityAt(point);
		}
		CelestialBody body = Ship.NearestSurface(Position, out _);
		return body ? body.VelocityAt(point) : Vector3.zero;
	}
}
