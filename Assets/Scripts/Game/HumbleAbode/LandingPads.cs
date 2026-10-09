using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// A settlement's landing pad, built into the settlement (Majeric, 2026-10-08: "villages/towns/cities on Humble
	/// Abode with integrated landing pads", "landing pads named after the cities"): where it stands in one of the
	/// settlement's patches, which way it faces (towards the settlement's middle), its level, and its names. Planned with
	/// the settlement in the editor (SettlementPlans), so every pad is a navigation target from anywhere; built with the
	/// patch it stands in.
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

	/// Finds a settlement's landing pad inside its own ground: on gentle, dry ground near the edge of one of its built
	/// patches (the centre's first), at the end of the main way where it can (the main street runs out to the pad), facing
	/// the settlement's middle. Pure arithmetic over a height reader, so the editor's plan bake runs it on the GPU's heights.
	public static class LandingPads
	{
		/// The pad's radius (m; the ship is about 19 m across), and the deck's height over the graded ground, as the
		/// Landing Pad graph builds them (LandmarkGraphs.PadRadius, PadTop)
		public const float Radius = 15, Top = 0.3f;

		/// The pad's own ground round its deck (m): kept clear of plots, ways and plants, graded flat
		public const float Apron = 3;

		/// The most the true ground may rise across the pad's disc (m): more would be a deep cut
		public const float MaxRelief = 4;

		/// A pad for a place among its planned patches, or null (and why, in log)
		public static PadPlan Plan(LandUseMap map, int placeIndex, List<SettlementPatch> patches, PlanetLandUse.HeightReader heights, float sea,
			List<string> log)
		{
			LandUsePlace place = map.places[placeIndex];
			HashSet<int> built = Settlement.BuiltRegions(map, place);
			float reach = Radius + Apron;
			for (int k = 0; k < patches.Count; k++)
			{
				SettlementPatch p = patches[k];
				Rect inner = p.ground.Inner;
				if (inner.width < 2 * reach + 20 || inner.height < 2 * reach + 20)
				{
					continue;
				}

				// Candidates near the inner ground's edge: the ends of the main axis first (a way along x runs through
				// the middle of every kind), then along the other sides
				List<(Vector2 at, float penalty)> candidates = new List<(Vector2 at, float penalty)>();
				float x0 = inner.xMin + reach + 4, x1 = inner.xMax - reach - 4;
				float y0 = inner.yMin + reach + 4, y1 = inner.yMax - reach - 4;
				foreach (float off in new[] { 0f, 14f, -14f, 28f, -28f })
				{
					candidates.Add((new Vector2(x0, off), Mathf.Abs(off) * 0.1f));
					candidates.Add((new Vector2(x1, off), Mathf.Abs(off) * 0.1f));
				}
				foreach (float off in new[] { 0f, 30f, -30f, 60f, -60f })
				{
					candidates.Add((new Vector2(off, y0), 4 + Mathf.Abs(off) * 0.05f));
					candidates.Add((new Vector2(off, y1), 4 + Mathf.Abs(off) * 0.05f));
				}
				candidates.RemoveAll(c => !inner.Contains(c.at));

				// The ground under each: its middle, a ring at 8 m and one past the rim, read in one batch
				const int perCandidate = 19;
				Vector3[] dirs = new Vector3[candidates.Count * perCandidate];
				for (int c = 0; c < candidates.Count; c++)
				{
					for (int s = 0; s < perCandidate; s++)
					{
						Vector2 q = candidates[c].at + RingPoint(s);
						dirs[c * perCandidate + s] = p.frame.Direction(q.x, q.y);
					}
				}
				float[] radii = heights(dirs);

				int best = -1;
				float bestScore = float.MaxValue, bestLevel = 0;
				for (int c = 0; c < candidates.Count; c++)
				{
					if (!built.Contains(map.RegionAt(p.frame.Direction(candidates[c].at.x, candidates[c].at.y))))
					{
						continue;
					}
					float min = float.MaxValue, max = float.MinValue, sum = 0;
					for (int s = 0; s < perCandidate; s++)
					{
						float h = radii[c * perCandidate + s];
						min = Mathf.Min(min, h);
						max = Mathf.Max(max, h);
						sum += h;
					}
					if (min < sea + 3 || max - min > MaxRelief)
					{
						continue;
					}
					float score = (max - min) * 4 + candidates[c].penalty;
					if (score < bestScore)
					{
						best = c;
						bestScore = score;
						bestLevel = sum / perCandidate;
					}
				}

				if (best < 0)
				{
					continue;
				}

				Vector2 at = candidates[best].at;
				Vector2 facing = at.sqrMagnitude > 1 ? -at.normalized : Vector2.up;
				Vector3 up = p.frame.Direction(at.x, at.y);
				Vector3 north = Vector3.ProjectOnPlane(p.frame.East * facing.x + p.frame.North * facing.y, up).normalized;
				string name = place.name + " Pad";
				return new PadPlan
				{
					place = placeIndex, name = name, site = SiteOf(place.name), patch = k, at = at, facing = facing, level = bestLevel + Top,
					up = up, north = north, serves = place,
				};
			}

			log.Add($"{place.name}: no gentle, dry ground for a pad inside its patches");
			return null;
		}

		/// TestSites' name for a place's pad: "pad-junipersound"
		public static string SiteOf(string placeName) => "pad-" + placeName.ToLowerInvariant().Replace(' ', '-');

		/// The middle, six points 8 m out and twelve just past the rim
		private static Vector2 RingPoint(int s)
		{
			if (s == 0)
			{
				return Vector2.zero;
			}
			float r = s <= 6 ? 8 : Radius + 2;
			int n = s <= 6 ? 6 : 12;
			float a = (s <= 6 ? s - 1 : s - 7) * 2 * Mathf.PI / n;
			return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
		}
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
