using UnityEngine;

namespace Layout
{
	/// The window of view (docs/cell-loading-plan.md, section 1): whether a thing drawn to a range is worth building, from
	/// where the camera is and how it moves. Everything is in the body's own frame in metres, so the body's turn and the
	/// floating origin drop out. Pure sums: no scene is read, so a window may be made and asked anywhere, workers included.
	///
	/// The three measures to a thing: d, the distance from the camera itself (not its foot on the ground, so height
	/// counts); s, the camera's speed over the land, smoothed; a, the angle between the velocity and the bearing to the
	/// thing. A thing has a radius of its own (a cell's reach from its middle): it is judged by its nearest part, which is
	/// the same as a point drawn to its range and the radius together.
	///
	/// The rule: build it if it enters view within Lead and stays in view at least Dwell. Standing still (under StandSpeed)
	/// that is exactly "within range". Behind the camera the dwell asked grows to BehindDwell, so at speed nothing new
	/// starts behind while on foot everything within range still does
	public readonly struct ViewWindow
	{
		/// How soon a thing must enter view to be started (s): the time it takes to build, and a margin. Settable in play
		public static float Lead = 3;

		/// How long a thing must stay in view to be worth building (s). Settable in play. At 200 m/s a thing must then be
		/// drawn 800 m or more to stay that long, less its cell's own reach (100 to 150 m): walls, hedges and fences (1 to
		/// 1.25 m, drawn 470 to 590 m) do not pass, buildings and trees (drawn 1,000 m) do within some 700 m of the course
		/// (Majeric: "at 200m/s you're only going to load the tallest things"). On foot it asks 12 m: nothing that matters
		public static float Dwell = 8;

		/// The same for a thing straight behind the camera (s); between abeam and behind the dwell asked runs from Dwell
		/// to this. Infinity: nothing new ever starts behind a moving camera. Settable in play
		public static float BehindDwell = 20;

		/// How long what stands is kept after it has left view (s): on foot (under FootSpeed), so turning round shows it
		/// as it was, and flying. Settable in play. CellLoader keeps for at least this and at most twice it
		public static float GraceOnFoot = 20, GraceFlying = 5;

		/// The speed under which the long grace is given (m/s): a run, not a flight
		public static float FootSpeed = 12;

		/// The time the camera's velocity is smoothed over (s). Settable in play
		public static float Smoothing = 1;

		/// The speed under which the camera counts as standing (m/s): the rule is then "within range" all round
		public static float StandSpeed = 0.5f;

		/// Where the camera is, in the body's own frame (m)
		public readonly Vector3 Camera;

		/// Its velocity over the land, smoothed (m/s, the body's own frame)
		public readonly Vector3 Velocity;

		/// The velocity's length (m/s)
		public readonly float Speed;

		/// Where the camera looks (unit length, the body's own frame), or nought for unknown. It weighs the order only,
		/// never whether a thing is built: a head turns faster than a cell builds
		public readonly Vector3 Look;

		public ViewWindow(Vector3 camera, Vector3 velocity, Vector3 look = default)
		{
			Camera = camera;
			Velocity = velocity;
			Speed = velocity.magnitude;
			Look = look;
		}

		/// Whether the camera counts as standing still
		public bool Standing => Speed < StandSpeed;

		/// How long what stands is kept after it leaves view, at this speed (s)
		public float Grace => Speed < FootSpeed ? GraceOnFoot : GraceFlying;

		/// A velocity smoothed toward this frame's (the camera's step over the frame's length), over Smoothing seconds
		public static Vector3 Smooth(Vector3 smoothed, Vector3 instant, float seconds)
		{
			float share = Smoothing <= 0 ? 1 : 1 - Mathf.Exp(-seconds / Smoothing);
			return Vector3.Lerp(smoothed, instant, share);
		}

		/// The distance from the camera to a point (m)
		public float Distance(Vector3 at) => (at - Camera).magnitude;

		/// The speed at which a point is neared (m/s): s cos a. Ahead positive, abeam nought, behind negative
		public float ClosingSpeed(Vector3 at)
		{
			Vector3 to = at - Camera;
			float d = to.magnitude;
			return d < 1e-4f ? 0 : Vector3.Dot(Velocity, to) / d;
		}

		/// The nearest the camera will come to a point (m): d sin a ahead; d behind, or standing
		public float NearestApproach(Vector3 at)
		{
			Along(at, out float d, out float along, out float beside);
			return Standing || along <= 0 ? d : beside;
		}

		/// A point from the camera: its distance, how far ahead it lies along the velocity (negative behind) and how far
		/// to the side (all m). Standing, all of it counts as to the side
		private void Along(Vector3 at, out float d, out float along, out float beside)
		{
			Vector3 to = at - Camera;
			d = to.magnitude;
			if (Standing)
			{
				along = 0;
				beside = d;
				return;
			}
			along = Vector3.Dot(to, Velocity) / Speed;
			beside = Mathf.Sqrt(Mathf.Max(0, d * d - along * along));
		}

		/// The dwell asked of a thing (s): Dwell ahead and abeam, rising to BehindDwell straight behind. The camera inside
		/// the thing's own radius has it all round, not behind
		private static float DwellAsked(float d, float along, float radius)
		{
			if (along >= 0 || d <= radius)
			{
				return Dwell;
			}
			float behind = Mathf.Clamp01(-along / d);
			return float.IsPositiveInfinity(BehindDwell) ? float.PositiveInfinity : Mathf.Lerp(Dwell, BehindDwell, behind);
		}

		/// Whether a thing of a radius drawn to a range is in view now or ever will be on this course, and in how many
		/// seconds it enters view (0 if in view now) and leaves it (infinity standing still inside the range). The plan's
		/// sums: with b the nearest approach and h = sqrt(R^2 - b^2), enters at (d cos a - h) / s and leaves at
		/// (d cos a + h) / s, R being the range and the radius together. False: enters is infinity and leaves 0
		public bool Sees(Vector3 at, float radius, float range, out float enters, out float leaves)
		{
			Along(at, out float d, out float along, out float beside);
			float reach = range + radius;
			enters = float.PositiveInfinity;
			leaves = 0;
			if (Standing)
			{
				if (d > reach)
				{
					return false;
				}
				enters = 0;
				leaves = float.PositiveInfinity;
				return true;
			}
			if (beside > reach)
			{
				return false;
			}
			float half = Mathf.Sqrt(reach * reach - beside * beside);
			if (along + half <= 0)
			{
				// Behind and out of range already
				return false;
			}
			enters = Mathf.Max(0, (along - half) / Speed);
			leaves = (along + half) / Speed;
			return true;
		}

		/// The rule: whether a thing of a radius drawn to a range is worth starting now. It enters view within Lead and
		/// stays in view at least the dwell asked of it (Dwell; more behind the camera)
		public bool Passes(Vector3 at, float radius, float range)
		{
			if (!Sees(at, radius, range, out float enters, out float leaves))
			{
				return false;
			}
			if (Standing)
			{
				return true;
			}
			Along(at, out float d, out float along, out float _);
			return enters <= Lead && leaves - enters >= DwellAsked(d, along, radius);
		}

		/// The least draw range that passes the rule at a place (m): a thing there drawn at least this far is worth
		/// building, a thing drawn less far is not. Time in view only grows with the range and the wait to enter only
		/// shrinks, so the answer is exact, not searched for. Standing still it is the distance to the thing's nearest
		/// part: today's "within range". Infinity where nothing passes (BehindDwell infinite, behind), or where the answer
		/// is past most
		public float LeastRange(Vector3 at, float radius, float most = float.PositiveInfinity)
		{
			Along(at, out float d, out float along, out float beside);
			float least;
			if (Standing)
			{
				least = d - radius;
			}
			else
			{
				float dwell = DwellAsked(d, along, radius);
				if (float.IsPositiveInfinity(dwell))
				{
					return float.PositiveInfinity;
				}
				// In view from (along - half) to (along + half) along the course, cut off at the camera. Entering within
				// Lead asks half >= along - s Lead; staying the dwell asks both 2 half and along + half to be s dwell or more
				float stay = Speed * dwell;
				float half = Mathf.Max(Mathf.Max(0, along - Speed * Lead), Mathf.Max(stay / 2, stay - along));
				least = Mathf.Sqrt(beside * beside + half * half) - radius;
			}
			least = Mathf.Max(0, least);
			return least > most ? float.PositiveInfinity : least;
		}

		/// The keep rule's measure for what already stands (m): a thing at a place drawn at least this far is in view now.
		/// What stands is kept while it is in view and for Grace after; the camera's course plays no part, so nothing is
		/// taken down for being behind. CellLoader holds the clock (KeepRange)
		public float InViewRange(Vector3 at, float radius) => Mathf.Max(0, Distance(at) - radius);

		/// Whether a thing that stands is kept: in view now, or out of view for less than the grace
		public bool Kept(Vector3 at, float radius, float range, float secondsOutOfView)
		{
			return range >= InViewRange(at, radius) || secondsOutOfView < Grace;
		}

		/// How much a place counts in the order of building for where the camera looks: 1 straight ahead of the look, 0.5
		/// straight behind it, 1 everywhere when the look isn't known. For the order only
		public float Weight(Vector3 at)
		{
			Vector3 to = at - Camera;
			float d = to.magnitude;
			if (Look == Vector3.zero || d < 1e-4f)
			{
				return 1;
			}
			return 0.75f + 0.25f * Vector3.Dot(Look, to) / d;
		}
	}
}
