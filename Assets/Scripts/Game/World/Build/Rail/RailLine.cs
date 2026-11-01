using System;
using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// A stop on a line: a station's centre, how far along the line it is (m) and its sample
	public sealed class RailStop
	{
		public string Name;
		public int Sample;
		public float S;
		/// The settlement's station forecourt beside the line (planet space), which the platform faces; zero if none
		public Vector3 Forecourt;
	}

	/// One plan railway as a smooth line on the planet: the plan's cell-to-cell steps rounded off (corner cutting,
	/// stations held straight), resampled every Spacing metres, given a level that keeps to the line's gradient over
	/// the ground, and each sample marked surface, bridge, tunnel or undersea from that level against the ground.
	/// Everything is in the planet's own space (unit directions and metres above its radius).
	public sealed class RailLine
	{
		public const float Spacing = 5;
		/// The steepest gradient, the ground's smoothing (samples each side), and how far above or below the ground
		/// the level must be before it tunnels or bridges (m)
		public const float MaxGrade = 0.05f, TunnelCover = 10, BridgeClear = 12;
		/// The hill over the line at a portal (m): the portal's face is ten metres high
		private const float PortalCover = 7;
		/// Half a platform's straight (m), and the shortest run of one kind (samples)
		private const float StationStraight = 70;
		private const int Smoothing = 16, ShortestRun = 10;

		/// What a passenger is asked to bear (m/s^2): sideways round a curve, and up or down over a change of grade
		private const float LateralLimit = 1.2f, VerticalLimit = 0.6f;
		/// How far either side a curve is read (samples): the length of a car
		private const int ReadingSamples = 3;

		public PlanRail Plan;
		public string Name;
		public readonly List<Vector3> Up = new();
		public float[] Ground;
		public float[] Level;
		public char[] Kind;
		public readonly List<RailStop> Stops = new();
		/// The layout's stretches this line runs along, each by the end it leaves by, and how far along each starts (m), one
		/// more than the stretches: the last is the line's end. Null on a line not read from the layout
		public List<LayoutRailway.End> Way;
		public float[] WayStart;
		/// The plan step each sample came from (for its marked kind)
		private readonly List<float> _step = new();

		public int Count => Up.Count;
		public float Length => (Count - 1) * Spacing;

		/// A sample's point in the planet's space (the top of the ballast)
		public Vector3 Point(int i, float radius) => Up[i] * (radius + Level[i]);

		/// The point and up at a distance along the line
		public Vector3 PointAt(float s, float radius, out Vector3 up)
		{
			float f = Mathf.Clamp(s / Spacing, 0, Count - 1.001f);
			int i = (int)f;
			float t = f - i;
			up = Vector3.Slerp(Up[i], Up[i + 1], t).normalized;
			return up * (radius + Mathf.Lerp(Level[i], Level[i + 1], t));
		}

		/// The fastest a train may go at each sample going ahead along the line and back (m/s)
		private float[] _ahead, _back;

		/// Works out the speed along the line: the layout's curves have no cant and no transitions, so each is taken flat at
		/// LateralLimit, and each change of grade at VerticalLimit; held for the train's whole length, and braked for in time
		public void Speeds(float cruise, float brake)
		{
			int n = Count;
			float[] limit = new float[n];
			for (int i = 0; i < n; i++)
			{
				int a = Mathf.Max(0, i - ReadingSamples), b = Mathf.Min(n - 1, i + ReadingSamples);
				if (i == a || i == b)
				{
					limit[i] = cruise;
					continue;
				}

				// (the two chords' middles are half the reading's length apart)
				float length = (b - a) * Spacing / 2;
				Vector3 up = Up[i];
				Vector3 before = Vector3.ProjectOnPlane(Up[i] - Up[a], up).normalized, after = Vector3.ProjectOnPlane(Up[b] - Up[i], up).normalized;
				float turn = Vector3.Angle(before, after) * Mathf.Deg2Rad;
				float grades = Mathf.Abs((Level[b] - Level[i]) / ((b - i) * Spacing) - (Level[i] - Level[a]) / ((i - a) * Spacing));
				float curve = turn > 1e-5f ? length / turn : float.PositiveInfinity;
				float rise = grades > 1e-5f ? length / grades : float.PositiveInfinity;
				limit[i] = Mathf.Min(cruise, Mathf.Sqrt(LateralLimit * curve), Mathf.Sqrt(VerticalLimit * rise));
			}

			float[] held = new float[n];
			int train = Mathf.CeilToInt(LayoutRailway.TrainReach / Spacing);
			for (int i = 0; i < n; i++)
			{
				held[i] = cruise;
				for (int k = Mathf.Max(0, i - train); k <= Mathf.Min(n - 1, i + train); k++)
				{
					held[i] = Mathf.Min(held[i], limit[k]);
				}
			}

			_ahead = (float[])held.Clone();
			_back = (float[])held.Clone();
			for (int i = n - 2; i >= 0; i--)
			{
				_ahead[i] = Mathf.Min(_ahead[i], Mathf.Sqrt(_ahead[i + 1] * _ahead[i + 1] + 2 * brake * Spacing));
			}

			for (int i = 1; i < n; i++)
			{
				_back[i] = Mathf.Min(_back[i], Mathf.Sqrt(_back[i - 1] * _back[i - 1] + 2 * brake * Spacing));
			}
		}

		/// The fastest a train may go here, going that way along the line
		public float SpeedAt(float s, int direction)
		{
			float[] speeds = direction >= 0 ? _ahead : _back;
			if (speeds == null)
			{
				return float.PositiveInfinity;
			}

			float f = Mathf.Clamp(s / Spacing, 0, Count - 1.001f);
			int i = (int)f;
			return Mathf.Lerp(speeds[i], speeds[i + 1], f - i);
		}

		/// The direction of travel at a sample, level with the ground
		public Vector3 Tangent(int i, float radius)
		{
			Vector3 d = Point(Mathf.Min(Count - 1, i + 1), radius) - Point(Mathf.Max(0, i - 1), radius);
			return Vector3.ProjectOnPlane(d, Up[i]).normalized;
		}

		/// The line's route over the plan's cells, rounded, before any heights. stationAt gives a settlement's own
		/// station plot (its centre and the axis along its track, in the planet's space) when it has one.
		public static RailLine Route(WorldPlan plan, PlanRail rail, float radius, Dictionary<int, PlanSettlement> stationCells,
			Func<PlanSettlement, (Vector3 Centre, Vector3 Axis)?> stationAt)
		{
			RailLine line = new RailLine { Plan = rail };
			string from = rail.from >= 0 ? plan.settlements[rail.from].name : "?";
			string to = rail.to >= 0 ? plan.settlements[rail.to].name : null;
			// A town's or village's link runs from the network out to the place it serves
			line.Name = to != null ? $"Line {rail.id + 1} {from} to {to}" : $"Line {rail.id + 1} {from} {(rail.grade == "branch" ? "Branch" : "Link")}";

			List<Vector3> points = new List<Vector3>();
			List<bool> pinned = new List<bool>();
			List<float> steps = new List<float>();
			List<(Vector3 Centre, PlanSettlement Settlement, bool Own)> stations = new List<(Vector3, PlanSettlement, bool)>();
			int n = rail.cells.Length;
			Vector3 Cell(int i) => new Vector3(plan.cells[rail.cells[i]].x, plan.cells[rail.cells[i]].y, plan.cells[rail.cells[i]].z).normalized * radius;
			for (int i = 0; i < n; i++)
			{
				Vector3 p = Cell(i);
				if (!stationCells.TryGetValue(rail.cells[i], out PlanSettlement settlement))
				{
					bool near = false;
					foreach ((Vector3 centre, PlanSettlement _, bool _) in stations)
					{
						near |= (centre - p).magnitude < StationStraight + 40;
					}

					if (!near)
					{
						points.Add(p);
						pinned.Add(i == 0 || i == n - 1);
						steps.Add(Mathf.Min(i, n - 2));
					}

					continue;
				}

				Vector3 up = p.normalized;
				Vector3 through = Vector3.ProjectOnPlane(Cell(Mathf.Min(n - 1, i + 1)) - Cell(Mathf.Max(0, i - 1)), up).normalized;
				Vector3 c = p, axis = through;
				bool own = false;
				(Vector3 Centre, Vector3 Axis)? plot = stationAt(settlement);
				if (plot.HasValue)
				{
					c = plot.Value.Centre;
					own = true;
					Vector3 a = Vector3.ProjectOnPlane(plot.Value.Axis, up).normalized;
					if (Mathf.Abs(Vector3.Dot(a, through)) > Mathf.Cos(35 * Mathf.Deg2Rad))
					{
						axis = Vector3.Dot(a, through) >= 0 ? a : -a;
					}
				}

				// Earlier points that would double back over the station's straight go
				while (points.Count > 0 && (points[^1] - c).magnitude < StationStraight + 40)
				{
					points.RemoveAt(points.Count - 1);
					pinned.RemoveAt(pinned.Count - 1);
					steps.RemoveAt(steps.Count - 1);
				}

				for (int k = -2; k <= 2; k++)
				{
					points.Add(c + axis * (StationStraight * k / 2f));
					pinned.Add(true);
					steps.Add(Mathf.Min(i, n - 2));
				}

				stations.Add((c, settlement, own));
			}

			// Round the corners: pinned points (the ends, the stations' straights) stay
			for (int pass = 0; pass < 4; pass++)
			{
				List<Vector3> p2 = new List<Vector3>();
				List<bool> k2 = new List<bool>();
				List<float> s2 = new List<float>();
				for (int i = 0; i < points.Count; i++)
				{
					if (pinned[i])
					{
						p2.Add(points[i]);
						k2.Add(true);
						s2.Add(steps[i]);
					}

					if (i == points.Count - 1)
					{
						break;
					}

					if (!pinned[i])
					{
						p2.Add(Vector3.Lerp(points[i], points[i + 1], 0.25f));
						k2.Add(false);
						s2.Add(Mathf.Lerp(steps[i], steps[i + 1], 0.25f));
					}

					if (!pinned[i + 1])
					{
						p2.Add(Vector3.Lerp(points[i], points[i + 1], 0.75f));
						k2.Add(false);
						s2.Add(Mathf.Lerp(steps[i], steps[i + 1], 0.75f));
					}
				}

				points = p2;
				pinned = k2;
				steps = s2;
			}

			// Resample every Spacing metres
			line.Up.Add(points[0].normalized);
			line._step.Add(steps[0]);
			float carry = 0;
			for (int i = 0; i + 1 < points.Count; i++)
			{
				Vector3 a = points[i], b = points[i + 1];
				float length = (b - a).magnitude;
				float at = Spacing - carry;
				while (at <= length)
				{
					float t = at / length;
					line.Up.Add(Vector3.Lerp(a, b, t).normalized);
					line._step.Add(Mathf.Lerp(steps[i], steps[i + 1], t));
					at += Spacing;
				}

				carry = length - (at - Spacing);
			}

			if (carry > 0.5f)
			{
				line.Up.Add(points[^1].normalized);
				line._step.Add(steps[^1]);
			}

			foreach ((Vector3 centre, PlanSettlement settlement, bool own) in stations)
			{
				int best = 0;
				float bestD = float.MaxValue;
				Vector3 d = centre.normalized;
				for (int i = 0; i < line.Up.Count; i++)
				{
					float m = (line.Up[i] - d).sqrMagnitude;
					if (m < bestD)
					{
						bestD = m;
						best = i;
					}
				}

				line.Stops.Add(new RailStop
				{
					Name = string.IsNullOrEmpty(settlement.stationName) ? settlement.name + " Station" : settlement.stationName,
					Sample = best,
					S = best * Spacing,
					Forecourt = own ? centre : Vector3.zero,
				});
			}

			line.Stops.Sort((x, y) => x.Sample.CompareTo(y.Sample));
			return line;
		}

		/// A plan rail's curve and grades sampled every Spacing metres, with each sample's kind (no name or stops); null
		/// if the plan has no curve for it
		public static RailLine Sampled(PlanRail rail, float radius)
		{
			if (rail.points == null || rail.grades == null || rail.points.Length < 6 || rail.grades.Length * 3 != rail.points.Length)
			{
				return null;
			}

			RailLine line = new RailLine { Plan = rail, Name = $"Line {rail.id + 1}" };
			int n = rail.grades.Length;
			List<float> levels = new List<float>();
			List<char> kinds = new List<char>();
			Vector3 P(int i) => new Vector3(rail.points[3 * i], rail.points[3 * i + 1], rail.points[3 * i + 2]).normalized;
			char Seg(int i) => string.IsNullOrEmpty(rail.segs) ? 'S' : rail.segs[Mathf.Clamp(i, 0, rail.segs.Length - 1)];
			for (int i = 0; i + 1 < n; i++)
			{
				Vector3 a = P(i), b = P(i + 1);
				int steps = Mathf.Max(1, Mathf.RoundToInt(Vector3.Angle(a, b) * Mathf.Deg2Rad * radius / Spacing));
				for (int k = 0; k < steps; k++)
				{
					float f = k / (float)steps;
					line.Up.Add(Vector3.Slerp(a, b, f).normalized);
					levels.Add(Mathf.Lerp(rail.grades[i], rail.grades[i + 1], f));
					// A sample takes the kind of the step it starts; the step's end takes the next's
					kinds.Add(Seg(i));
				}
			}

			line.Up.Add(P(n - 1));
			levels.Add(rail.grades[n - 1]);
			kinds.Add(Seg(n - 2));
			line.Level = VerticalCurves(levels.ToArray());
			line.Kind = kinds.ToArray();
			line.Ground = new float[line.Count];
			return line;
		}

		/// The line exactly as the plan smoothed it (RailCorridorBuilder: a point every ~10 m with its grade and the kind
		/// of each step), halved to Spacing; null when the plan has no curve for it (an older plan)
		public static RailLine FromPlan(WorldPlan plan, PlanRail rail, Dictionary<int, PlanSettlement> stationCells,
			Func<PlanSettlement, (Vector3 Centre, Vector3 Axis)?> stationAt)
		{
			if (rail.points == null || rail.grades == null || rail.points.Length < 6 || rail.grades.Length * 3 != rail.points.Length)
			{
				return null;
			}

			RailLine line = Sampled(rail, plan.radius);
			string from = rail.from >= 0 ? plan.settlements[rail.from].name : "?";
			string to = rail.to >= 0 ? plan.settlements[rail.to].name : null;
			line.Name = to != null ? $"Line {rail.id + 1} {from} to {to}" : $"Line {rail.id + 1} {from} {(rail.grade == "branch" ? "Branch" : "Link")}";

			foreach (int cell in rail.cells)
			{
				if (!stationCells.TryGetValue(cell, out PlanSettlement settlement))
				{
					continue;
				}

				(Vector3 Centre, Vector3 Axis)? plot = stationAt(settlement);
				Vector3 d = plot.HasValue ? plot.Value.Centre.normalized : new Vector3(plan.cells[cell].x, plan.cells[cell].y, plan.cells[cell].z).normalized;
				int best = 0;
				float bestD = float.MaxValue;
				for (int i = 0; i < line.Count; i++)
				{
					float m = (line.Up[i] - d).sqrMagnitude;
					if (m < bestD)
					{
						bestD = m;
						best = i;
					}
				}

				line.Stops.Add(new RailStop
				{
					Name = string.IsNullOrEmpty(settlement.stationName) ? settlement.name + " Station" : settlement.stationName,
					Sample = best,
					S = best * Spacing,
					Forecourt = plot.HasValue ? plot.Value.Centre : Vector3.zero,
				});
			}

			line.Stops.Sort((x, y) => x.Sample.CompareTo(y.Sample));
			return line;
		}

		/// The plan's levels with their changes of grade rounded into vertical curves (a moving average over 65 m, twice):
		/// straight between kinks, a car 25 m long on bogies 13 m apart hung its ends 0.3 m into the track at a sag
		/// where the grade changed by 5% at once; over these curves (about 1.5 km radius) it stays within a few centimetres
		private static float[] VerticalCurves(float[] levels)
		{
			const int reach = 6;
			for (int pass = 0; pass < 2; pass++)
			{
				float[] smooth = new float[levels.Length];
				for (int i = 0; i < levels.Length; i++)
				{
					int a = Mathf.Max(0, i - reach), b = Mathf.Min(levels.Length - 1, i + reach);
					// (symmetric near the ends, so a line's end keeps its level)
					int k = Mathf.Min(i - a, b - i);
					float sum = 0;
					for (int j = i - k; j <= i + k; j++)
					{
						sum += levels[j];
					}

					smooth[i] = sum / (2 * k + 1);
				}

				levels = smooth;
			}

			return levels;
		}

		/// Levels and kinds from the ground under each sample (m above the radius)
		public void Profile(float[] ground)
		{
			int n = Count;
			Ground = ground;
			Level = new float[n];
			Kind = new char[n];
			bool[] pin = new bool[n];
			float[] pinLevel = new float[n];
			foreach (RailStop stop in Stops)
			{
				float level = Mathf.Max(0.5f, ground[stop.Sample]);
				for (int i = Mathf.Max(0, stop.Sample - 9); i <= Mathf.Min(n - 1, stop.Sample + 9); i++)
				{
					pin[i] = true;
					pinLevel[i] = level;
				}
			}

			for (int i = 0; i < n; i++)
			{
				if (ground[i] < -0.5f)
				{
					// Under the sea: on the bed, or low enough that the tube's crown is well under the water
					Level[i] = Mathf.Min(-8, ground[i] + 1);
					continue;
				}

				float sum = 0;
				int count = 0;
				for (int k = Mathf.Max(0, i - Smoothing); k <= Mathf.Min(n - 1, i + Smoothing); k++)
				{
					sum += Mathf.Max(ground[k], 0.5f);
					count++;
				}

				Level[i] = sum / count;
			}

			// Halfway between the highest line under the ground that keeps to the gradient (all cuttings and tunnels)
			// and the lowest over it (all embankments and viaducts), so ridges are tunnelled as much as valleys are
			// bridged
			float rise = MaxGrade * Spacing;
			float[] under = (float[])Level.Clone(), over = (float[])Level.Clone();
			for (int i = 1; i < n; i++)
			{
				under[i] = Mathf.Min(under[i], under[i - 1] + rise);
				over[i] = Mathf.Max(over[i], over[i - 1] - rise);
			}

			for (int i = n - 2; i >= 0; i--)
			{
				under[i] = Mathf.Min(under[i], under[i + 1] + rise);
				over[i] = Mathf.Max(over[i], over[i + 1] - rise);
			}

			for (int i = 0; i < n; i++)
			{
				Level[i] = (under[i] + over[i]) * 0.5f;
			}

			// The stations' levels hold, and the line keeps to its gradient towards them
			for (int p = 0; p < n; p++)
			{
				if (!pin[p])
				{
					continue;
				}

				for (int i = 0; i < n; i++)
				{
					float most = rise * Mathf.Abs(i - p);
					Level[i] = Mathf.Clamp(Level[i], pinLevel[p] - most, pinLevel[p] + most);
				}
			}

			for (int i = 0; i < n; i++)
			{
				float d = ground[i] - Level[i];
				int step = Mathf.Clamp((int)_step[i], 0, Mathf.Max(0, Plan.kinds.Length - 1));
				char planned = Plan.kinds.Length > 0 ? Plan.kinds[step] : 'S';
				if (ground[i] < -0.5f)
				{
					Kind[i] = d > TunnelCover - 1 ? 'T' : 'U';
				}
				else if (d > TunnelCover)
				{
					Kind[i] = 'T';
				}
				else if (d < -BridgeClear || planned == 'B' && d < -2.5f)
				{
					Kind[i] = 'B';
				}
				else
				{
					Kind[i] = 'S';
				}

				if (pin[i])
				{
					Kind[i] = 'S';
				}
			}

			// A tunnel's portal stands where the hill is just high enough over the line for it, not deep inside
			for (int pass = 0; pass < 2; pass++)
			{
				for (int i = n - 2; i >= 0; i--)
				{
					if (Kind[i + 1] == 'T' && Kind[i] == 'S' && !pin[i] && ground[i] - Level[i] > PortalCover)
					{
						Kind[i] = 'T';
					}
				}

				for (int i = 1; i < n; i++)
				{
					if (Kind[i - 1] == 'T' && Kind[i] == 'S' && !pin[i] && ground[i] - Level[i] > PortalCover)
					{
						Kind[i] = 'T';
					}
				}
			}

			// Short runs take the kind before them
			for (int pass = 0; pass < 2; pass++)
			{
				int start = 0;
				for (int i = 1; i <= n; i++)
				{
					if (i < n && Kind[i] == Kind[start])
					{
						continue;
					}

					if (i - start < ShortestRun && n > ShortestRun)
					{
						char fill = start > 0 ? Kind[start - 1] : i < n ? Kind[i] : Kind[start];
						for (int k = start; k < i; k++)
						{
							// Never open line under more than a portal's cover of hill: the train would run through it
							Kind[k] = pin[k] ? 'S' : fill == 'S' && ground[k] - Level[k] > PortalCover ? 'T' : fill;
						}
					}

					start = i;
				}
			}
		}

		/// The runs of one kind: first and last sample of each (the next run starts at last)
		public List<(char Kind, int From, int To)> Runs()
		{
			List<(char, int, int)> runs = new List<(char, int, int)>();
			int start = 0;
			for (int i = 1; i <= Count; i++)
			{
				if (i < Count && Kind[i] == Kind[start])
				{
					continue;
				}

				runs.Add((Kind[start], start, Mathf.Min(i, Count - 1)));
				start = i;
			}

			return runs;
		}

		/// Metres of each kind, for the report
		public float Metres(char kind)
		{
			int k = 0;
			foreach (char c in Kind)
			{
				if (c == kind)
				{
					k++;
				}
			}

			return k * Spacing;
		}
	}
}
