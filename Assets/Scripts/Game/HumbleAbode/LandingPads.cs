using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// A landing pad: where it stands, which way it faces, its level, and its names, so it is a navigation target from
	/// anywhere. The space elevator's is the one built today (SpaceElevator); the old settlements' pads, which this was
	/// first made for, were removed with them (Majeric, 2026-11-11). Some fields are a settlement's and stay unset.
	public class PadPlan
	{
		public int place;            // index into the land-use map's places
		public string name;          // "Junipersound Pad"
		public string site;          // TestSites' name: "pad-junipersound"
		public int patch;            // which of the place's patches it stands in
		public Vector2 at;           // its centre in that patch's map
		public Vector2 facing;       // the way its +z points in that map: towards the settlement's middle
		public float level;          // the pad's top above the planet's centre (m): planned, then the built one
		public Vector3 up;           // the way up at the pad, in the planet's own space
		public Vector3 north;        // its facing, in the planet's own space
		public LandUsePlace serves;

		/// The pad's centre on its top, in the planet's own space
		public Vector3 Centre => up * level;

		/// The way up at the pad, in the planet's own space
		public Vector3 Up => up;

		/// The way the pad faces (its nose-in direction, towards the settlement), in the planet's own space
		public Vector3 North => north;
	}

	/// A landing pad's measures and its site's name
	public static class LandingPads
	{
		/// The pad's radius (m; the ship is about 19 m across), and the deck's height over the graded ground, as the
		/// Landing Pad graph builds them (LandmarkGraphs.PadRadius, PadTop)
		public const float Radius = 15, Top = 0.3f;

		/// The pad's own ground round its deck (m): kept clear of plots, ways and plants, graded flat
		public const float Apron = 3;

		/// TestSites' name for a place's pad: "pad-junipersound"
		public static string SiteOf(string placeName) => "pad-" + placeName.ToLowerInvariant().Replace(' ', '-');

		/// The railway stations' pads on their decks (World.RailNetwork lists them as it plans the stations)
		public static readonly List<PadPlan> Stations = new();

		/// A station's pad by its site's name ("pad-central-station"), or null
		public static PadPlan Find(string site) => Stations.Find(p => p.site == site);
	}

	/// A landing pad as a navigation target: the HUD can lock it, the autopilot and J fly to a hold point above it, and
	/// the pilot lands by hand
	public class PadTarget : NavTarget
	{
		/// How high above the pad the autopilot holds (m)
		public const float HoldHeight = 60;

		private readonly PadPlan _pad;
		private readonly CelestialBody _body;

		public PadTarget(PadPlan pad, CelestialBody body)
		{
			_pad = pad;
			_body = body;
		}

		public PadPlan Pad => _pad;
		public override NavTargetKind Kind => NavTargetKind.Pad;
		public override string Name => _pad.name;
		public override bool Exists => _body;
		public override float Radius => LandingPads.Radius;
		public override CelestialBody Body => _body;
		public override float ClearanceRadius => LandingPads.Radius * 1.5f;
		public override string HoldMessage => $"Holding over {Name} - land by hand";

		/// The pad's centre on its top, from the physics pose (the planet turns under it)
		public override Vector3 Position
		{
			get
			{
				IRotatingFrame frame = RotatingFrame.Of(_body);
				return frame != null ? frame.ToWorld(_pad.Centre) : _body.transform.TransformPoint(_pad.Centre);
			}
		}

		/// The pad on the planet as drawn, for its marker
		public override Vector3 MarkerPosition => _body.transform.TransformPoint(_pad.Centre);

		public override Vector3 VelocityAt(Vector3 point) => _body.VelocityAt(point);

		/// The pad is where you land, so the distance is to its top
		public override float SurfaceDistance(Vector3 point) => (Position - point).magnitude;

		public override bool TryGetHold(out Vector3 point, out Vector3 velocity, out Vector3 acceleration, out Vector3 up)
		{
			IRotatingFrame frame = _body ? RotatingFrame.Of(_body) : null;
			if (frame == null)
			{
				point = velocity = acceleration = up = Vector3.zero;
				return false;
			}

			up = frame.PhysicsRotation * _pad.Up;
			point = frame.ToWorld(_pad.Centre + _pad.Up * HoldHeight);
			velocity = frame.VelocityAt(point);
			Vector3 omega = frame.AngularVelocity;
			acceleration = NBodySimulation.CalculateAcceleration(_body.Position, _body) + Vector3.Cross(omega, Vector3.Cross(omega, point - _body.Position));
			return true;
		}

		/// Nose towards the settlement the pad stands in
		public override bool TryGetHoldFacing(out Vector3 forward)
		{
			IRotatingFrame frame = _body ? RotatingFrame.Of(_body) : null;
			forward = frame != null ? frame.PhysicsRotation * _pad.North : Vector3.zero;
			return frame != null;
		}
	}
}
