using System.Collections.Generic;
using UnityEngine;

/// The frames multiplayer states are sent in (docs/multiplayer-physics-strategy.md, principle 2): a body's turning
/// frame, or one centred on a body that doesn't turn (the sun). Found by the body's name, which every machine shares;
/// never world space, since each machine has its own floating origin
public static class CrewFrames
{
	private static readonly Dictionary<string, IRotatingFrame> Cache = new();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset() => Cache.Clear();

	/// A body's turning frame, or one centred on it that doesn't turn
	public static IRotatingFrame Of(CelestialBody body) => body ? RotatingFrame.Of(body) ?? new BodyFrame(body) : null;

	/// The frame of the body with this name (null if there's none here)
	public static IRotatingFrame ByName(string bodyName)
	{
		if (string.IsNullOrEmpty(bodyName))
		{
			return null;
		}
		if (Cache.TryGetValue(bodyName, out IRotatingFrame frame) && frame?.Body)
		{
			return frame;
		}
		foreach (CelestialBody body in GameWorld.Current.Bodies)
		{
			if (body.bodyName == bodyName)
			{
				return Cache[bodyName] = Of(body);
			}
		}
		return null;
	}

	/// A point in a frame's own space where it's drawn: from the body's rendered (interpolated) pose, not its physics
	/// one, which runs up to a step ahead of what's on screen (hundreds of metres at orbital speed). For showing copies
	public static Vector3 RenderedToWorld(IRotatingFrame frame, Vector3 local)
	{
		Transform t = frame.Body.transform;
		return frame is BodyFrame ? t.position + local : t.position + t.rotation * local;
	}

	public static Quaternion RenderedRotation(IRotatingFrame frame, Quaternion local) =>
		frame is BodyFrame ? local : frame.Body.transform.rotation * local;

	/// A body's centre as a frame that doesn't turn
	public class BodyFrame : IRotatingFrame
	{
		private readonly CelestialBody _body;
		public BodyFrame(CelestialBody body) => _body = body;
		public CelestialBody Body => _body;
		public Vector3 AngularVelocity => Vector3.zero;
		public Quaternion PhysicsRotation => Quaternion.identity;
		public Vector3 VelocityAt(Vector3 point) => _body.Velocity;
		public Vector3 ToLocal(Vector3 point) => point - _body.Position;
		public Vector3 ToWorld(Vector3 local) => _body.Position + local;
	}
}
