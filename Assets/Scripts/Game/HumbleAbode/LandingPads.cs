using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// A landing pad planned for a place on the land-use map: where it goes (a patch of its own, its +y towards the
	/// place), its level, and the place it serves. Planned for every place when the game starts (so every pad is a
	/// navigation target from anywhere), built with the place's streaming, ahead of it.
	public class PadPlan
	{
		public int place;            // index into the map's places, or -1 for the elevator's base
		public string name;          // "Ploverley pad"
		public string site;          // TestSites' name: "pad-ploverley"
		public SettlementPatch patch;
		public float level;          // the pad's top above the planet's centre (m): estimated, then the built one
		public LandUsePlace serves;  // the place (the elevator's base gets a stand-in)

		/// The pad's centre on its top, in the planet's own space
		public Vector3 Centre => patch.frame.Centre * level;

		/// The way up at the pad, in the planet's own space
		public Vector3 Up => patch.frame.Centre;
	}

	/// Plans a landing pad for each place: flat, dry ground at the edge of the place (outside its built regions, clear
	/// of the other pads, the posts, the elevator's base and the holes already cut), as near the place as that allows.
	/// Reads only the planet's coarse mesh, so it runs on a worker thread.
	public static class LandingPads
	{
		/// The pad's radius (m; the ship is about 19 m across), and the top's height over the graded ground
		public const float Radius = 15, Top = 0.3f;

		/// The pad's own ground: the pad and a margin, and the path towards the place (map, pad at the origin)
		public static readonly Rect Inner = new(-22, -22, 44, 44 + 75);

		/// How far the pad's centre keeps from the places' built regions, the posts and the elevator's base (m): past
		/// their own ground, so the pad sits at the edge of the place
		public const float FromBuilt = 230, FromPost = 180, FromElevator = 200, FromPad = 420;

		public static List<PadPlan> Plan(LandUseMap map, SettlementCoarse coarse, float sea, float radius, Vector3 elevator,
			List<(PatchFrame frame, Rect outer)> claims, List<string> log)
		{
			// What pads keep away from: every built region of every settlement, every post, the elevator's base
			List<(Vector3 dir, float distance)> keep = new List<(Vector3 dir, float distance)>();
			for (int i = 0; i < map.places.Length; i++)
			{
				LandUsePlace place = map.places[i];
				if (place.kind == "post")
				{
					keep.Add((map.regions[place.centre].site.normalized, FromPost));
				}
				else if (place.kind != "elevator")
				{
					foreach (int r in Settlement.BuiltRegions(map, place))
					{
						keep.Add((map.regions[r].site.normalized, FromBuilt));
					}
				}
			}

			if (elevator != Vector3.zero)
			{
				keep.Add((elevator.normalized, FromElevator));
			}

			List<PadPlan> pads = new List<PadPlan>();
			float margin = SettlementPatch.Edge + SettlementPatch.Blend;
			Rect hole = new Rect(Inner.xMin - margin, Inner.yMin - margin, Inner.width + 2 * margin, Inner.height + 2 * margin);
			for (int i = -1; i < map.places.Length; i++)
			{
				LandUsePlace place;
				Vector3 centre;
				float from, to;
				if (i < 0)
				{
					if (elevator == Vector3.zero)
					{
						continue;
					}
					place = new LandUsePlace { name = "Elevator base", kind = "elevator", centre = map.elevatorRegion, regions = new int[0] };
					centre = elevator.normalized;
					(from, to) = (FromElevator + 10, 500);
				}
				else
				{
					place = map.places[i];
					if (place.kind == "elevator")
					{
						continue;
					}
					centre = map.regions[place.centre].site.normalized;
					(from, to) = place.kind == "post" ? (FromPost + 10, 500f) : (FromBuilt + 10, 900f);
				}

				// The ground round the place, from the coarse mesh
				Tangents(centre, out Vector3 east, out _);
				PatchFrame around = new PatchFrame(centre, east, radius);
				Rect area = new Rect(-to - 250, -to - 250, 2 * to + 500, 2 * to + 500);
				CoarseSurface surface = new CoarseSurface(coarse.nearVertices, coarse.nearNormals, coarse.nearUvs, coarse.nearTriangles, around, area);
				float Height(Vector3 dir) => surface.Sample(dir, out float t, out _, out _) ? t * coarse.scale : 0;

				PadPlan best = null;
				float bestScore = float.MaxValue;
				for (float r = from; r <= to; r += 30)
				{
					for (int a = 0; a < 24; a++)
					{
						float angle = a * Mathf.PI / 12;
						Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
						Vector3 dir = around.Direction(at.x, at.y);
						// Clear of the built places, the posts, the elevator and the other pads
						bool clear = true;
						foreach ((Vector3 k, float d) in keep)
						{
							if (Vector3.Dot(k, dir) > Mathf.Cos(d / radius))
							{
								clear = false;
							}
						}

						foreach (PadPlan other in pads)
						{
							if (Vector3.Dot(other.Up, dir) > Mathf.Cos(FromPad / radius))
							{
								clear = false;
							}
						}

						if (!clear)
						{
							continue;
						}

						// Its frame: +y towards the place
						Vector3 toPlace = Vector3.ProjectOnPlane(centre - dir, dir).normalized;
						PatchFrame frame = new PatchFrame(dir, Vector3.Cross(toPlace, dir), radius);

						// Flat and dry under the pad and along its path
						float min = float.MaxValue, max = float.MinValue, sum = 0;
						int n = 0;
						bool dry = true;
						for (int k = 0; k <= 12; k++)
						{
							Vector2 p = k == 0 ? Vector2.zero : new Vector2(Mathf.Cos(k * Mathf.PI / 6), Mathf.Sin(k * Mathf.PI / 6)) * (Radius + 2);
							float h = Height(frame.Direction(p.x, p.y));
							if (h < sea + 3)
							{
								dry = false;
							}
							min = Mathf.Min(min, h);
							max = Mathf.Max(max, h);
							sum += h;
							n++;
						}

						for (float y = Radius + 4; y < Inner.yMax; y += 10)
						{
							if (Height(frame.Direction(0, y)) < sea + 1.5f)
							{
								dry = false;
							}
						}

						if (!dry || max - min > 3.5f)
						{
							continue;
						}

						// Clear of the holes already there (with the pad's edge band)
						Rect outer = new Rect(hole.xMin - SettlementPatch.Edge, hole.yMin - SettlementPatch.Edge, hole.width + 2 * SettlementPatch.Edge, hole.height + 2 * SettlementPatch.Edge);
						if (Hits(frame, outer, claims))
						{
							continue;
						}

						float score = r + (max - min) * 25;
						if (score >= bestScore)
						{
							continue;
						}
						bestScore = score;
						best = new PadPlan
						{
							place = i, serves = place, level = sum / n + Top,
							patch = new SettlementPatch
							{
								region = map.RegionAt(dir), kind = SettlementKind.Pad, frame = frame, hole = hole, step = 2,
								seed = Settlement.Hash(place.name + " pad"),
							},
						};
					}
				}

				if (best == null)
				{
					log.Add($"{place.name}: no flat, dry, clear ground for a pad within {to:F0} m");
					continue;
				}

				best.patch.ground = new PatchGround(best.patch.frame, best.patch.hole, SettlementPatch.Edge, SettlementPatch.Blend);
				best.name = (place.kind == "elevator" ? "Elevator base" : place.name) + " pad";
				best.site = "pad-" + (place.kind == "elevator" ? "elevator" : place.name.ToLowerInvariant().Replace(' ', '-'));
				claims.Add((best.patch.frame, best.patch.ground.Outer));
				pads.Add(best);
			}

			return pads;
		}

		/// Whether a frame's rectangle meets any of the claims (turned rectangles, 4 m to spare)
		private static bool Hits(PatchFrame frame, Rect rect, List<(PatchFrame frame, Rect outer)> claims)
		{
			foreach ((PatchFrame other, Rect outer) in claims)
			{
				if (Vector3.Dot(other.Centre, frame.Centre) < Mathf.Cos(2000 / frame.Radius))
				{
					continue;
				}
				Vector2 c0 = frame.ToMap(other.Direction(outer.xMin, outer.yMin));
				Vector2 c1 = frame.ToMap(other.Direction(outer.xMax, outer.yMin));
				Vector2 c3 = frame.ToMap(other.Direction(outer.xMin, outer.yMax));
				Vector2 c2 = frame.ToMap(other.Direction(outer.xMax, outer.yMax));
				Vector2 centre = (c0 + c1 + c2 + c3) / 4;
				Vector2 half = new Vector2((c1 - c0).magnitude / 2 + 4, (c3 - c0).magnitude / 2 + 4);
				if (SettlementLayout.Overlap(rect.center, Vector2.up, rect.size / 2, centre, (c3 - c0).normalized, half))
				{
					return true;
				}
			}

			return false;
		}

		private static void Tangents(Vector3 p, out Vector3 east, out Vector3 north)
		{
			east = Vector3.Cross(Vector3.up, p);
			if (east.sqrMagnitude < 1e-6f)
			{
				east = Vector3.right;
			}
			east.Normalize();
			north = Vector3.Cross(p, east);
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

		/// Nose towards the place the pad serves (down its path)
		public override bool TryGetHoldFacing(out Vector3 forward)
		{
			IRotatingFrame frame = _body ? RotatingFrame.Of(_body) : null;
			forward = frame != null ? frame.PhysicsRotation * _pad.patch.frame.North : Vector3.zero;
			return frame != null;
		}
	}
}
