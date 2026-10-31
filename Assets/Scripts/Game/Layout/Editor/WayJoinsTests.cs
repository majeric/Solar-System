using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// What Majeric sees where ways meet water and the rails (2026-10-30: "a test that passes while the screen looks wrong
	/// is the failure here"): the pieces laid out by LayoutEdges.Prepare, on the ground as the height pass edits it, asked
	/// the questions his screenshots ask. No way under a river's water or in a lake; a bridge or level crossing square to
	/// what it crosses, its way running straight on to it at its own width, level across, nothing poking through; rivers
	/// reaching their lakes at the lake's level; nothing on the elevator's site. One pass over the plans gathers every
	/// test's failures. Needs the plans and the way seats made
	public class WayJoinsTests
	{
		private const string Body = "Humble Abode";

		/// How far a way's top may stand under where it should, and its two edges differ at a joint (m)
		private const float Clear = 0.1f, Level = 0.06f, Flush = 0.12f;

		private static Dictionary<string, List<string>> failures;
		private static int bridges, levels, deadEnds, joints, riverEnds, waySamples;

		private static void Fail(string test, string what)
		{
			if (!failures.TryGetValue(test, out List<string> list))
			{
				failures[test] = list = new List<string>();
			}
			list.Add(what);
		}

		private static void Check(string test)
		{
			Load();
			Assert.IsFalse(failures.TryGetValue(test, out List<string> list), list == null ? "" : $"{list.Count} failures, e.g. " + string.Join("; ", list.GetRange(0, Mathf.Min(8, list.Count))));
		}

		private static void Load()
		{
			if (failures != null)
			{
				return;
			}
			string pack = CellPackBaker.PathFor(Body);
			WaySeats seats = WaySeatsBaker.Load(Body);
			if (!System.IO.File.Exists(pack) || seats == null)
			{
				Assert.Ignore("the cell plans and way seats aren't made");
			}
			failures = new Dictionary<string, List<string>>();
			WorldHeights heights = WorldHeightsBaker.Load(Body);
			WorldCells cells = WorldCellsBaker.Load(Body);
			WorldLakes lakes = WorldLakesBaker.Load(Body);
			WorldCorridors corridors = WorldCorridorsBaker.Load(Body);
			WorldGroundEdits edits = WorldGroundEditsBaker.Load(Body);
			GroundEditSettings settings = edits.Settings;
			List<WaySeat>[] seatsOf = seats.ByCell(cells);
			List<WaySeat> noSeats = new List<WaySeat>();
			float[] lakeAt = new float[heights.Metres.Length];
			foreach (Lake lake in lakes.Lakes)
			{
				foreach (int corner in lake.corners)
				{
					lakeAt[corner] = lake.surface;
				}
			}
			bool InLake(Vector3 p)
			{
				heights.Grid.Corners(heights.Grid.Locate(p, out Vector3 _), out int a, out int b, out int c);
				float surface = Mathf.Max(lakeAt[a], Mathf.Max(lakeAt[b], lakeAt[c]));
				return surface > 0 && heights.HeightAt(p) < surface;
			}
			List<SpotClaim> reserved = ReservedSpots.For(Body);
			List<SpotClaim> sites = reserved.FindAll(s => s.kind == ClaimKind.ElevatorSite || s.kind == ClaimKind.LandingPad);
			bool OnSite(Vector3 p) => sites.Exists(s => (s.centre - p).sqrMagnitude < s.radius * s.radius);

			using CellPack.Reader reader = new CellPack.Reader(pack);
			for (int c = 0; c < reader.Count; c++)
			{
				LayoutEdges.Prepared prepared = LayoutEdges.Prepare(reader, c);
				CellPlan plan = prepared.plan;
				float radius = plan.seed.magnitude;
				List<Vector3> d = prepared.directions;
				deadEnds += prepared.deadEnds.Count;
				float Ground(Vector3 p) => WaySeats.Apply(p, plan.EditedHeight(CellPlan.ToLocal(plan.seed, p), heights.HeightAt(p), settings), heights.HeightAt(p), seatsOf[c] ?? noSeats);

				// Every way's lines and every patch's outline
				List<(Vector3 left, Vector3 middle, Vector3 right)> wayEnds = new List<(Vector3, Vector3, Vector3)>();
				for (int p = 0; p < prepared.pieces.Count; p++)
				{
					(string what, EdgeKind kind, int from, int n, float _) = prepared.pieces[p];
					if (kind != EdgeKind.Lane || what == "")
					{
						continue;
					}
					int lines = 1;
					while (p + lines < prepared.pieces.Count && prepared.pieces[p + lines].what == "")
					{
						lines++;
					}
					for (int l = 0; l < lines; l++)
					{
						int line = prepared.pieces[p + l].from;
						for (int i = 0; i < n; i++)
						{
							Vector3 at = d[line + i] * radius;
							waySamples++;
							if (InLake(at))
							{
								Fail("lake", $"{what} (cell {c}) in a lake");
							}
							if (OnSite(at))
							{
								Fail("site", $"{what} (cell {c}) on a reserved site");
							}
							if (!what.StartsWith("Verge") && WayCrossings.RiverAt(plan, CellPlan.ToLocal(plan.seed, at), 0, out float water) && Ground(at) + LayoutEdges.GroundToTop < water + Clear)
							{
								Fail("water", $"{what} (cell {c}, at {at.x:F0} {at.y:F0} {at.z:F0}): {water + Clear - Ground(at):F2} m too low over the river, natural {heights.HeightAt(at) - water:F2} over the water, {(seatsOf[c] ?? noSeats).Count} seats here");
							}
						}
					}
					if (lines == 3)
					{
						int left = prepared.pieces[p].from, middle = prepared.pieces[p + 1].from, right = prepared.pieces[p + 2].from;
						wayEnds.Add((d[left] * radius, d[middle] * radius, d[right] * radius));
						wayEnds.Add((d[left + n - 1] * radius, d[middle + n - 1] * radius, d[right + n - 1] * radius));
					}
				}
				foreach (CellPlot plot in plan.plots)
				{
					foreach (Vector2 corner in plot.corners)
					{
						Vector3 at = plan.ToWorld(corner);
						if (InLake(at))
						{
							Fail("lake", $"a plot (cell {c}) in a lake");
						}
						if (OnSite(at))
						{
							Fail("site", $"a plot (cell {c}) on a reserved site");
						}
					}
				}

				// Every crossing and its two ends
				for (int i = 0; i < prepared.crossings.Count; i++)
				{
					(string what, LaneCrossing kind, int from, int count, float width, float track) = prepared.crossings[i];
					bool level = kind == LaneCrossing.LevelCrossing;
					Vector3 first = d[from] * radius, last = d[from + count - 1] * radius;
					Vector3 axis = (last - first).normalized;
					Vector3 across = Vector3.Cross(first.normalized, axis).normalized;
					bridges += level ? 0 : 1;
					levels += level ? 1 : 0;
					foreach (WayCrossings.Meeting meeting in WayCrossings.Along(plan, CellPlan.ToLocal(plan.seed, first), CellPlan.ToLocal(plan.seed, last)))
					{
						if ((meeting.river || level) && meeting.trueSine < plan.squareSine - 0.02f)
						{
							Fail("square", $"{what} (cell {c}) {Mathf.Acos(meeting.trueSine) * Mathf.Rad2Deg:F0} degrees off square");
						}
						if (level && (last - first).magnitude / 2 < (1.3f + width / 2 * Mathf.Sqrt(1 - meeting.sine * meeting.sine)) / meeting.sine)
						{
							Fail("sleepers", $"{what} (cell {c}): panels {(last - first).magnitude:F1} m long leave the sleepers out at the corner");
						}
					}
					foreach (Vector3 end in new[] { first, last })
					{
						joints++;
						// Its way runs straight on from it: the way's end is the crossing's, square to it, its own width
						(Vector3 left, Vector3 middle, Vector3 right) = wayEnds.Find(w => (w.middle - end).sqrMagnitude < 0.0001f);
						bool meetsCrossing = prepared.crossings.Exists(o => o.from != from && ((d[o.from] * radius - end).sqrMagnitude < 4 || (d[o.from + o.count - 1] * radius - end).sqrMagnitude < 4));
						if (middle == Vector3.zero)
						{
							if (!meetsCrossing)
							{
								float nearest = float.MaxValue;
								foreach ((Vector3 _, Vector3 m, Vector3 _) in wayEnds)
								{
									nearest = Mathf.Min(nearest, (m - end).magnitude);
								}
								Fail("straight", $"{what} (cell {c}) has no way running straight on from its end (nearest way end {nearest:F2} m, {prepared.deadEnds.Count} dead ends here, at {end.x:F0} {end.y:F0} {end.z:F0})");
							}
							continue;
						}
						float verge = prepared.crossingWays[i].verge;
						if (Mathf.Abs((left - right).magnitude + 2 * verge - width) > 0.02f)
						{
							Fail("width", $"{what} (cell {c}): built {width:F2} m wide for a way of {(left - right).magnitude + 2 * verge:F2} m");
						}
						if (Mathf.Abs(Vector3.Dot((left - right).normalized, axis)) > 0.02f)
						{
							Fail("straight", $"{what} (cell {c}) meets its way at {Mathf.Asin(Vector3.Dot((left - right).normalized, axis)) * Mathf.Rad2Deg:F1} degrees");
						}
						float a = Ground(end + across * (width / 2)), b = Ground(end - across * (width / 2));
						if (Mathf.Abs(a - b) > Level)
						{
							Fail("across", $"{what} (cell {c}): {Mathf.Abs(a - b):F2} m out of level across its joint");
						}
						if (level && !float.IsNaN(track) && Mathf.Abs(Ground(end) + LayoutEdges.GroundToTop - track - LayoutEdges.PanelHeight) > Flush)
						{
							Fail("ramp", $"{what} (cell {c}, at {end.x:F0} {end.y:F0} {end.z:F0}): the way meets its panels {Ground(end) + LayoutEdges.GroundToTop - track - LayoutEdges.PanelHeight:F2} m off their top, natural {heights.HeightAt(end) - track:F2}, {(seatsOf[c] ?? noSeats).Count} seats");
						}
					}
				}
			}

			// Each river's ends at a lake
			for (int k = 0; k < corridors.Corridors.Length; k++)
			{
				Corridor corridor = corridors.Corridors[k];
				if (corridor.kind != ClaimKind.River)
				{
					continue;
				}
				LineEdit line = edits.Lines[k];
				int n = corridor.points.Length;
				foreach ((Vector3 end, float bed) in new[] { (corridor.points[0], line.height[0]), (corridor.points[n - 1], line.height[n - 1]) })
				{
					float surface = lakes.SurfaceAt(end, 22);
					if (float.IsNaN(surface))
					{
						continue;
					}
					riverEnds++;
					if (Mathf.Abs(bed + LayoutRivers.WaterDepth - surface) > 0.15f)
					{
						Fail("lakeJoin", $"river {k}: its water {bed + LayoutRivers.WaterDepth - surface:F2} m off the lake's where they meet");
					}
				}
			}
			Debug.Log($"Way joins: {waySamples:N0} way points, {bridges} bridges, {levels} level crossings, {joints} crossing ends, {deadEnds} ways stopped short of a crossing they couldn't make, {riverEnds} river ends at lakes, {sites.Count} reserved sites");
		}

		/// No way's top lies under or within a hand of a river's water, near a crossing or anywhere
		[Test]
		public void WaysStandClearOfRiverWater() => Check("water");

		/// No way, junction patch or plot lies in a lake's water
		[Test]
		public void NothingStandsInALake() => Check("lake");

		/// Nothing stands on the space elevator's site or a landing pad
		[Test]
		public void NothingStandsOnAReservedSite() => Check("site");

		/// Every bridge and level crossing meets what it crosses within the limit; ways that can't, stop short
		[Test]
		public void CrossingsAreSquare()
		{
			Check("square");
			Debug.Log($"Way joins: {deadEnds} ways stopped short of a crossing they couldn't make");
		}

		/// Each end of a crossing has its way running straight on from it, square to it
		[Test]
		public void WaysRunStraightOntoCrossings() => Check("straight");

		/// A crossing is built exactly as wide as its way and verges
		[Test]
		public void CrossingsAreTheirWaysWidth() => Check("width");

		/// The ground is level across a crossing's joints, so a level deck meets both the way's edges
		[Test]
		public void JointsAreLevelAcross() => Check("across");

		/// A way comes up to the top of a level crossing's panels: no ramps
		[Test]
		public void WaysMeetPanelsAtTheirTop() => Check("ramp");

		/// A level crossing's panels reach past the sleepers on both the way's edges
		[Test]
		public void PanelsCoverTheSleepers() => Check("sleepers");

		/// A river that reaches a lake does so at the lake's own level, in or out
		[Test]
		public void RiversMeetTheirLakes()
		{
			Check("lakeJoin");
			Assert.Greater(riverEnds, 0, "no river reaches a lake");
		}
	}
}
