using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Layout
{
	/// What the ground hides from where the view stands: hills first, and the planet's own curve with them. Nothing was
	/// culled by either, and on the planned ground a view at eye height has about two thirds of the spots 300 m to 1 km
	/// away behind a hill (ten viewpoints on Humble Abode, 2026-12-10); from 85 m up, a third.
	///
	/// Checked in edit mode against plain sight lines over the same heights: it never hid what was in view, the view moved
	/// since the table was made included, and hides about 4 in 10 of single things on foot and a quarter of whole cells.
	///
	/// Round the view, lines of ground heights run outward (Sectors of them, a height every Step), read from the planned
	/// heights the ground is drawn from. Along each line the steepest sight line over the ground so far is kept, and with it
	/// how high a thing at each distance must stand to show over it. A thing is hidden only when its top is under that
	/// everywhere its footprint reaches. It errs towards drawing: the ground counts as Margin lower than planned (channels
	/// and cuttings are cut into it), as the lowest of its neighbours (the view may have moved since the table was made),
	/// and the view counts as higher than it is. Under the planned ground (a cutting, a bore) and high up, nothing is
	/// hidden. Known limit: a cutting deeper than Margin, seen along its length from above, may have what stands in its
	/// far end hidden.
	///
	/// The table is made on a worker and stands until the view has moved lateral metres across or risen riseOk, so those
	/// who keep their lists a while (the woods) ask for a wide one.
	public class GroundHorizon
	{
		/// Set false to hide nothing (to compare)
		public static bool Enabled = true;

		/// Nothing nearer than this is hidden (m): shadows fall from there, and a near thing is worth more than the sum
		public const float From = 150;

		private const int Sectors = 96;
		private const float Step = 12.5f, Margin = 4;

		/// Over this far above the ground (m) nothing is hidden: little would be, and the table is not made
		private const float Highest = 300;

		/// A table's lowest ground is taken across at most this many lines either side; nearer ground, which a moved view
		/// would need more of, hides nothing
		private const int Widest = 6;

		/// The least time between tables (s): one takes a worker about 5 ms, and a fast flight would ask for one every
		/// frame. Flying faster than a table lasts, nothing is hidden between them
		private const float Pause = 0.1f;

		private static readonly Dictionary<string, WorldHeights> Known = new();

		private readonly WorldHeights heights;
		private readonly float radius, lateral, again, riseOk;
		private readonly int rings;
		private Table table, current;
		private Task<Table> making;
		private float madeAt = float.NegativeInfinity;

		private class Table
		{
			public Vector3 up, east, north;

			/// The view's distance from the centre when it was made (m)
			public float eye;

			/// Nothing hidden from here (under the ground, or high over it)
			public bool none;

			/// For each line and each step along it, the distance from the centre under which a thing is hidden (m)
			public float[] below;
		}

		private GroundHorizon(WorldHeights heights, float reach, float lateral, float again, float riseOk)
		{
			this.heights = heights;
			this.lateral = lateral;
			this.again = again;
			this.riseOk = riseOk;
			radius = ((SphereGrid)heights.Grid).Radius;
			rings = Mathf.CeilToInt(reach / Step);
		}

		/// A body's planned heights, told by whoever has read them (only a planet's: a ring's ground curves the other way)
		public static void Know(string body, WorldHeights heights)
		{
			if (heights?.Grid is SphereGrid)
			{
				Known[body] = heights;
			}
		}

		/// A body's horizon out to reach (m), good while the view moves lateral across and rises riseOk (m), and made again
		/// once it has moved again across; null where nobody has told its heights
		public static GroundHorizon For(string body, float reach, float lateral, float again, float riseOk)
		{
			return body != null && Known.TryGetValue(body, out WorldHeights heights) ? new GroundHorizon(heights, reach, lateral, again, riseOk) : null;
		}

		/// The table in use, for those who keep an answer until it changes; null while nothing is hidden
		public object Current => Enabled ? current : null;

		/// Each frame, where the view stands in the body's frame (m): takes a finished table, and asks for a new one once the
		/// view has moved again across or half its rise
		public void Look(Vector3 eye)
		{
			if (making != null && making.IsCompleted)
			{
				table = making.Status == TaskStatus.RanToCompletion ? making.Result : table;
				making = null;
			}
			float distance = eye.magnitude;
			Vector3 up = eye / Mathf.Max(distance, 1e-6f);
			float now = Time.realtimeSinceStartup;
			if (making == null && now - madeAt >= Pause && (table == null || Across(table, up) > again || Mathf.Abs(distance - table.eye) > riseOk * 0.5f))
			{
				madeAt = now;
				making = Task.Run(() => Make(up, distance));
			}
			current = table != null && !table.none && Covers(eye, 0) ? table : null;
		}

		/// Whether the table still holds for a view here that may move slack metres more before asking again
		public bool Covers(Vector3 eye, float slack)
		{
			if (table == null)
			{
				return false;
			}
			float distance = eye.magnitude;
			return Across(table, eye / Mathf.Max(distance, 1e-6f)) + slack <= lateral && distance <= table.eye + riseOk;
		}

		/// How far from the centre the view may rise before the table in use no longer holds (m); 0 with none
		public float Ceiling => table != null ? table.eye + riseOk : 0;

		private float Across(Table made, Vector3 up) => Vector3.Angle(made.up, up) * Mathf.Deg2Rad * radius;

		/// Whether the ground hides a thing whose middle is at centre (the body's frame), reaching spread metres round it,
		/// its top that far from the body's centre (m)
		public bool Hides(Vector3 centre, float spread, float top)
		{
			Table made = Current as Table;
			if (made == null)
			{
				return false;
			}
			Vector3 direction = centre.normalized;
			float cos = Vector3.Dot(direction, made.up);
			float x = Vector3.Dot(direction, made.east), y = Vector3.Dot(direction, made.north);
			float distance = Mathf.Atan2(Mathf.Sqrt(x * x + y * y), cos) * radius;
			if (distance - spread < From || distance + spread > rings * Step)
			{
				return false;
			}
			float width = 2 * Mathf.PI / Sectors;
			float bearing = Mathf.Atan2(y, x), half = spread / distance;
			int first = Mathf.FloorToInt((bearing - half) / width), last = Mathf.CeilToInt((bearing + half) / width);
			if (last - first >= Sectors / 2)
			{
				return false;
			}
			int nearest = Mathf.FloorToInt((distance - spread) / Step), furthest = Mathf.Min(rings, Mathf.CeilToInt((distance + spread) / Step));
			for (int line = first; line <= last; line++)
			{
				int row = (line % Sectors + Sectors) % Sectors * (rings + 1);
				for (int ring = nearest; ring <= furthest; ring++)
				{
					if (top >= made.below[row + ring])
					{
						return false;
					}
				}
			}
			return true;
		}

		/// The table for a view up from the centre at distance (m). On a worker: it reads the heights only
		private Table Make(Vector3 up, float distance)
		{
			Table made = new() { up = up, eye = distance };
			float here = radius + heights.HeightAt(up * radius);
			if (distance < here + 0.5f || distance > here + Highest)
			{
				made.none = true;
				return made;
			}
			made.east = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			made.north = Vector3.Cross(up, made.east);
			// (a view moved along its sight line sees over ground it looked down on by the slope times the move: half the move covers slopes to 1 in 2)
			float eye = distance + riseOk + lateral * 0.5f;
			int along = Mathf.Max(1, Mathf.CeilToInt(lateral / Step)), stride = rings + along + 1;
			float width = 2 * Mathf.PI / Sectors;
			float[] ground = new float[Sectors * stride];
			float[] sin = new float[stride], cos = new float[stride];
			for (int ring = 0; ring < stride; ring++)
			{
				sin[ring] = Mathf.Sin(ring * Step / radius);
				cos[ring] = Mathf.Cos(ring * Step / radius);
			}
			for (int line = 0; line < Sectors; line++)
			{
				Vector3 outward = made.east * Mathf.Cos(line * width) + made.north * Mathf.Sin(line * width);
				for (int ring = 0; ring < stride; ring++)
				{
					ground[line * stride + ring] = heights.HeightAt((up * cos[ring] + outward * sin[ring]) * radius);
				}
			}
			made.below = new float[Sectors * (rings + 1)];
			for (int line = 0; line < Sectors; line++)
			{
				float steepest = float.NegativeInfinity;
				for (int ring = 0; ring <= rings; ring++)
				{
					float under = 0;
					if (!float.IsNegativeInfinity(steepest))
					{
						float over = cos[ring] - steepest * sin[ring];
						under = over > 1e-4f ? eye / over : float.PositiveInfinity;
					}
					made.below[line * (rings + 1) + ring] = under;
					// The ground here as what hides things further out: the lowest round it, as far round as a moved view needs
					int wide = Mathf.Max(1, Mathf.CeilToInt(lateral / Mathf.Max(ring * Step * width, 1e-3f)));
					if (ring < 2 || wide > Widest)
					{
						continue;
					}
					float lowest = float.PositiveInfinity;
					for (int l = line - wide; l <= line + wide; l++)
					{
						int row = (l % Sectors + Sectors) % Sectors * stride;
						for (int r = Mathf.Max(1, ring - along); r <= ring + along; r++)
						{
							lowest = Mathf.Min(lowest, ground[row + r]);
						}
					}
					float solid = radius + lowest - Margin;
					steepest = Mathf.Max(steepest, (solid * cos[ring] - eye) / (solid * sin[ring]));
				}
			}
			return made;
		}
	}
}
