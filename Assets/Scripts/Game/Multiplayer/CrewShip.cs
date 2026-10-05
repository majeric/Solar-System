using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// The ship's state from the player flying it, in the frame of the body it's nearest (that body's turning frame, or
/// centred on it if it doesn't turn): sent so each machine places the ship by the body, whatever its own clock and
/// floating origin say about the rest of the solar system
public struct ShipState : IBroadcast
{
	public string Body;
	public Vector3 Local;
	public Quaternion Rotation;
	public Vector3 Velocity;
	/// The ship's acceleration in the frame (gravity and thrust, over the last send): for carrying on along its curve
	/// when the pilot goes quiet (an orbit bends away from a straight line by metres a second)
	public Vector3 Acceleration;
	/// The pilot's clock when it was taken (Time.timeAsDouble on their machine)
	public double Time;
}

/// Multiplayer step 2, one shared ship: the crew's flyer (the player with the Pilot role, or the host if no one took
/// it) flies their copy as ever and sends its state 20 times a second; everyone else's copy follows it (Ship.Follow,
/// a kinematic hold in the body's frame, so their astronauts ride and walk in it as on a parked ship), a little
/// behind so the motion is smooth. Lives on the Lobby's object beside CrewSync.
public class CrewShip : MonoBehaviour
{
	private const float SendInterval = 1f / 20, Delay = 0.15f, LostAfter = 10f;
	// Corrections: a fifth of the error a step, at most 1 m (50 m/s at 50 steps a second: a crewmate aboard moves with
	// the hull, so doesn't feel it); a teleport only past 50 m
	private const float CorrectionShare = 0.2f, MaxCorrection = 1f, TeleportBeyond = 50f, AboardWithin = 10f;

	/// The pilot's moment being played back, by their clock (for the tests, to compare the ship with the pilot's path)
	public static double PlayedAt { get; private set; }

	private Lobby _lobby;
	private NetworkManager _network;
	private Ship _ship;
	private PlayerController _player;
	// The last state sent, for the acceleration
	// The astronaut's motion relative to the hull while carried, and the velocity they should have after the step
	private bool _carrying, _carried;
	private Vector3 _relative, _expected;
	private string _lastSentBody;
	private double _lastSentTime;
	private Vector3 _lastSentVelocity;
	private float _nextSend, _nextLook, _heard;
	// By the pilot's clock, oldest first. Played back by that clock, not by when they arrive: at orbital speed a
	// 10 ms wobble in arrival is 15 m, and the hull jerked by that much between steps, flinging whoever stood in it
	private readonly List<(double time, ShipState state)> _samples = new();
	// Our clock less the pilot's, as seen on the fastest arrival lately (so the network's delay isn't in it)
	private double _offset;

	public static void Install(Lobby lobby, NetworkManager network)
	{
		CrewShip sync = lobby.GetComponent<CrewShip>();
		if (!sync)
		{
			sync = lobby.gameObject.AddComponent<CrewShip>();
		}
		sync._lobby = lobby;
		sync._network = network;
		network.ServerManager.RegisterBroadcast<ShipState>(sync.Relay);
		network.ClientManager.RegisterBroadcast<ShipState>(sync.Receive);
	}

	/// The connection flying the ship: the Pilot role's, else the host's (-1 when there's no one)
	private int FlyerId()
	{
		int host = -1;
		foreach (LobbyPlayer p in _lobby.Players)
		{
			if (p.Role == 0)
			{
				return p.Id;
			}
			if (p.Host)
			{
				host = p.Id;
			}
		}

		return host;
	}

	private bool IFly => FlyerId() == _lobby.MyConnection;

	// ---- the host passes the flyer's state on to everyone else

	private void Relay(NetworkConnection from, ShipState state, Channel channel)
	{
		if (from.ClientId != FlyerId())
		{
			return;
		}
		foreach (NetworkConnection to in _network.ServerManager.Clients.Values)
		{
			if (to != from)
			{
				_network.ServerManager.Broadcast(to, state, true, Channel.Unreliable);
			}
		}
	}

	private void Receive(ShipState state, Channel channel)
	{
		if (IFly)
		{
			return;
		}
		_heard = Time.time;
		double offset = Time.timeAsDouble - state.Time;
		_offset = _samples.Count == 0 ? offset : System.Math.Min(_offset, offset);
		// In the pilot's order (unreliable messages can arrive out of it)
		int i = _samples.Count;
		while (i > 0 && _samples[i - 1].time > state.Time)
		{
			i--;
		}
		_samples.Insert(i, (state.Time, state));
		if (_samples.Count > 30)
		{
			_samples.RemoveAt(0);
		}
	}

	private void FixedUpdate()
	{
		bool live = _lobby && _lobby.Now == Lobby.State.InLobby && _network && _network.ClientManager.Started;
		if (!live || !FindShip())
		{
			LetGo();
			return;
		}

		if (IFly)
		{
			LetGo();
			if (Time.time >= _nextSend)
			{
				_nextSend = Time.time + SendInterval;
				if (TryState(out ShipState state))
				{
					_network.ClientManager.Broadcast(state, Channel.Unreliable);
				}
			}

			return;
		}

		// Following (docs/multiplayer-physics-strategy.md, principle 5): the pilot's pose a playout delay ago, by the
		// pilot's clock. Silence doesn't end it: the ship carries on at the last velocity (only a lost connection does)
		if (_samples.Count == 0 || Time.time - _heard > LostAfter)
		{
			LetGo();
			return;
		}

		// The offset creeps up slowly, so a clock running a little fast on either machine is followed
		_offset += Time.fixedDeltaTime * 0.002;
		float dt = Time.fixedDeltaTime;
		double at = Time.timeAsDouble + dt - _offset - Delay;
		PlayedAt = at;
		ShipState pose = Played(at);
		IRotatingFrame frame = CrewFrames.ByName(pose.Body);
		if (frame == null)
		{
			return;
		}

		bool aboard = Aboard(out Vector3 local, out Quaternion localRotation);
		// Where the hull is now, before this step's follow (the astronaut is carried with it, below), and the astronaut's
		// motion relative to it: kept from step to step, changed only by what their own physics did to them since the
		// last carry (a push off a wall, a jump, the jetpack). Measured against the hull's velocity instead, it gained
		// the frame's change over each step, a part of a g, and floated a passenger into the roof in seconds
		Vector3 hullPosition = _ship.Rigidbody.position;
		Quaternion hullRotation = _ship.Rigidbody.rotation;
		// (only from a carry the step before: after a step without one, measured afresh)
		if (aboard && _carrying && _carried)
		{
			_relative += _player.Rigidbody.linearVelocity - _expected;
		}
		else if (aboard)
		{
			_relative = _player.Rigidbody.linearVelocity - _ship.VelocityAt(_player.Rigidbody.position);
		}
		_carrying = aboard;
		_carried = false;
		Vector3 now = frame.ToLocal(_ship.Rigidbody.position);
		// What the hull would do on its own this step, and how far that is from where the pilot's ship is
		Vector3 error = pose.Local - (now + pose.Velocity * dt);
		if (!_ship.IsFollowing || _ship.ParkedOn != frame || error.magnitude > TeleportBeyond)
		{
			// The first state, or hopelessly far off: jump there, carrying whoever's aboard
			if (!_ship.Follow(frame, pose.Local - pose.Velocity * dt, pose.Rotation, pose.Velocity) || !aboard)
			{
				return;
			}
			// ... and on with it through this step, as still against the cabin as before the jump
			Carry(local, localRotation);
			Carry(_ship.Rigidbody.position, _ship.Rigidbody.rotation, dt);
			return;
		}

		// A share of the error each step, never more than MaxCorrection: the hull's motion this step is the pilot's
		// velocity plus that correction, and that motion is the velocity it reports, so the floor and walls move
		// exactly as fast as the astronaut standing in it is told they do
		Vector3 correction = Vector3.ClampMagnitude(error * CorrectionShare, MaxCorrection);
		Vector3 velocity = pose.Velocity + correction / dt;
		// ... and the turn it makes this step, in the frame's own space (rad/s), so the walls' sweep is known too
		Quaternion current = Quaternion.Inverse(frame.PhysicsRotation) * _ship.Rigidbody.rotation;
		(pose.Rotation * Quaternion.Inverse(current)).ToAngleAxis(out float angle, out Vector3 axis);
		if (angle > 180)
		{
			angle -= 360;
		}
		Vector3 spin = float.IsFinite(axis.x) ? axis * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
		_ship.Follow(frame, now, pose.Rotation, velocity, spin);

		// A crewmate aboard moves with the ship (strategy, principle 5), rigidly: the point of the cabin they're at goes
		// where the hull's move this step takes it, turn and all (the hull's velocity alone is a straight line, and a
		// half turn's walls swept a floating passenger out of the ship), plus their own motion relative to the cabin
		// (walking, floating, the jetpack), turned with it. Floating in an orbiting ship, they'd otherwise be left
		// behind by every push and turn of the pilot's
		if (aboard)
		{
			Carry(hullPosition, hullRotation, dt);
		}
	}

	/// The hull's move already falls with gravity, which the astronaut's physics adds again this step: taken off here,
	/// so they end the step moving with the hull plus their own motion in it
	private void Carry(Vector3 hullPosition, Quaternion hullRotation, float dt)
	{
		Vector3 p = _player.Rigidbody.position;
		Quaternion turn = _ship.HoldTargetRotation * Quaternion.Inverse(hullRotation);
		Vector3 carried = _ship.HoldTarget + turn * (p - hullPosition);
		_relative = turn * _relative;
		_expected = (carried - p) / dt + _relative;
		Vector3 velocity = _expected - NBodySimulation.CalculateAcceleration(p) * dt;
		_player.AddVelocity(velocity - _player.Rigidbody.linearVelocity);
		_carried = true;
	}

	/// The pilot's pose at a moment by their clock: between the states either side (Hermite, with their velocities,
	/// so the motion is smooth through each state), or carried on from the nearest at its velocity before the first
	/// or after the last (for up to LostAfter: a pilot gone quiet is assumed to be coasting)
	private ShipState Played(double at)
	{
		(double tFirst, ShipState first) = _samples[0];
		if (at <= tFirst)
		{
			ShipState back = first;
			back.Local = first.Local + first.Velocity * (float)(at - tFirst);
			return back;
		}

		(double tLast, ShipState last) = _samples[_samples.Count - 1];
		if (at >= tLast)
		{
			ShipState on = last;
			float t = (float)System.Math.Min(at - tLast, LostAfter);
			on.Local = last.Local + last.Velocity * t + last.Acceleration * (0.5f * t * t);
			on.Velocity = last.Velocity + last.Acceleration * t;
			return on;
		}

		int b = _samples.FindIndex(s => s.time >= at);
		(double t0, ShipState p0) = _samples[b - 1];
		(double t1, ShipState p1) = _samples[b];
		if (p0.Body != p1.Body)
		{
			return at - t0 < t1 - at ? p0 : p1;
		}
		float span = (float)System.Math.Max(1e-6, t1 - t0);
		float k = (float)((at - t0) / span);
		float k2 = k * k;
		float k3 = k2 * k;
		ShipState pose = p1;
		pose.Local = (2 * k3 - 3 * k2 + 1) * p0.Local + (k3 - 2 * k2 + k) * span * p0.Velocity + (-2 * k3 + 3 * k2) * p1.Local + (k3 - k2) * span * p1.Velocity;
		pose.Velocity = ((6 * k2 - 6 * k) * p0.Local + (3 * k2 - 4 * k + 1) * span * p0.Velocity + (-6 * k2 + 6 * k) * p1.Local + (3 * k2 - 2 * k) * span * p1.Velocity) / span;
		pose.Rotation = Quaternion.Slerp(p0.Rotation, p1.Rotation, k);
		return pose;
	}

	/// The astronaut is up and about inside the ship: where, in its own space
	private bool Aboard(out Vector3 local, out Quaternion localRotation)
	{
		local = Vector3.zero;
		localRotation = Quaternion.identity;
		if (!_player)
		{
			_player = FindFirstObjectByType<PlayerController>();
		}
		if (!_player || !_player.gameObject.activeInHierarchy)
		{
			return false;
		}
		ShipCabin cabin = _ship.GetComponentInChildren<ShipCabin>();
		Vector3 at = _player.Rigidbody.position;
		// In the cabin, or anywhere about the hull (by the door, on the ladder or the porch, standing on it)
		if ((!cabin || !cabin.Contains(at)) && (at - _ship.Rigidbody.position).magnitude > AboardWithin)
		{
			return false;
		}
		Quaternion inverse = Quaternion.Inverse(_ship.Rigidbody.rotation);
		local = inverse * (at - _ship.Rigidbody.position);
		localRotation = inverse * _player.Rigidbody.rotation;
		return true;
	}

	/// The ship jumped: the astronaut goes with it, to the same spot in the cabin, moving with the hull
	private void Carry(Vector3 local, Quaternion localRotation)
	{
		Rigidbody rb = _ship.Rigidbody;
		Vector3 position = rb.position + rb.rotation * local;
		Quaternion rotation = rb.rotation * localRotation;
		_player.Rigidbody.position = position;
		_player.Rigidbody.rotation = rotation;
		_player.transform.SetPositionAndRotation(position, rotation);
		Physics.SyncTransforms();
		_player.SetVelocity(_ship.VelocityAt(position));
	}

	private bool TryState(out ShipState state)
	{
		Rigidbody rb = _ship.Rigidbody;
		CelestialBody body = Ship.NearestSurface(rb.position, out _);
		IRotatingFrame frame = CrewFrames.Of(body);
		state = default;
		if (frame == null)
		{
			return false;
		}
		state.Body = body.bodyName;
		state.Time = Time.timeAsDouble;
		state.Local = frame.ToLocal(rb.position);
		state.Rotation = Quaternion.Inverse(frame.PhysicsRotation) * rb.rotation;
		state.Velocity = Quaternion.Inverse(frame.PhysicsRotation) * (_ship.Velocity - frame.VelocityAt(rb.position));
		if (_lastSentBody == state.Body && state.Time > _lastSentTime)
		{
			state.Acceleration = (state.Velocity - _lastSentVelocity) / (float)(state.Time - _lastSentTime);
		}
		_lastSentBody = state.Body;
		_lastSentTime = state.Time;
		_lastSentVelocity = state.Velocity;
		return true;
	}

	private bool FindShip()
	{
		if (_ship)
		{
			return true;
		}
		if (Time.time < _nextLook)
		{
			return false;
		}
		_nextLook = Time.time + 1;
		_ship = FindFirstObjectByType<Ship>();
		_player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		return _ship;
	}

	/// The ship flies itself again (no flyer, or I'm the flyer); the samples are dropped
	private void LetGo()
	{
		if (_ship && _ship.IsFollowing)
		{
			_ship.StopFollowing();
		}
		_samples.Clear();
	}
}
