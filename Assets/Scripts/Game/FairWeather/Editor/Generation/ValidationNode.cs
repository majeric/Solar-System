using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace FairWeather.Generation
{
	/// Level 8: checks on what the generator made, written to validation.txt and summed up in the log. Paths too steep
	/// to walk comfortably (steeper than 1 in 8 over 4 m); whether every town can be reached on foot (the ground's
	/// ways, the raised ways and the stairs grouped into networks by where they meet, at matching heights, and every
	/// station checked against the biggest); and the plots the parcel level wanted but couldn't fit.
	public class ValidationNode : GenNode
	{
		public override string Id => "Validation.Checks";
		public override int Level => 8;
		public override string Description => "Checks: path slopes, every town reachable on foot, plots that didn't fit";
		public override string[] Inputs => new[] { "Networks.Routes", "Parcels.Plots", "Buildings.Shapes", "Terrain.Height" };
		public override string Fingerprint(GenContext context) => context.Plan.seed.ToString();

		public const string ReportPath = GenStore.Root + "/validation.txt";
		private const float MaxGrade = 1 / 8f;

		public override void Run(GenContext context, GenScope scope)
		{
			Networks networks = NetworkNode.Load();
			Parcels parcels = ParcelNode.Load();
			LandUse land = LandUseNode.Load();
			RingGrid height = context.Store.Grid("height");
			Buildings buildings = Buildings.FromJson(File.Exists(BuildingNode.JsonPath) ? File.ReadAllText(BuildingNode.JsonPath) : null);
			StringBuilder report = new StringBuilder();
			report.AppendLine($"Fair Weather validation, {DateTime.Now:yyyy-MM-dd HH:mm}");

			if (networks != null)
			{
				Slopes(networks, height, report, context.Log);
			}
			if (networks != null)
			{
				Reachability(networks, buildings, land, report, context.Log);
			}
			if (parcels != null)
			{
				Plots(parcels, report, context.Log);
			}

			File.WriteAllText(ReportPath, report.ToString());
		}

		// ---- slopes

		private static void Slopes(Networks networks, RingGrid height, StringBuilder report, List<string> log)
		{
			List<(string name, float grade, Vector2 at)> steep = new List<(string name, float grade, Vector2 at)>();
			float checkedLength = 0f;
			float steepLength = 0f;
			foreach (Networks.Route route in networks.routes.Where(r => !r.elevated && Networks.Paved(r.kind)))
			{
				List<Vector3> points = Sample(route, 2);
				float worst = 0f;
				Vector2 worstAt = Vector2.zero;
				for (int k = 2; k < points.Count; k++)
				{
					Vector3 p0 = points[k - 2];
					Vector3 p1 = points[k];
					float run = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y).magnitude;
					if (run < 1)
					{
						continue;
					}
					float grade = Mathf.Abs(height.Sample(p1.x, p1.y) - height.Sample(p0.x, p0.y)) / run;
					checkedLength += run / 2;
					if (grade > MaxGrade)
					{
						steepLength += run / 2;
					}
					if (grade > worst)
					{
						worst = grade;
						worstAt = p1;
					}
				}

				if (worst > MaxGrade)
				{
					steep.Add((route.name, worst, worstAt));
				}
			}

			report.AppendLine();
			report.AppendLine($"SLOPES: {steep.Count} paths have stretches steeper than 1 in {1 / MaxGrade:F0} ({steepLength:F0} m of {checkedLength / 1000:F1} km checked)");
			foreach ((string name, float grade, Vector2 at) in steep.OrderByDescending(x => x.grade).Take(25))
			{
				report.AppendLine($"  1 in {1 / grade:F1}  {name}  at s {RingSpace.Wrap(at.x):F0}, a {at.y:F0}");
			}

			log.Add($"validation: {steep.Count} steep paths ({steepLength:F0} m steeper than 1 in {1 / MaxGrade:F0})");
		}

		// ---- reachability

		private static void Reachability(Networks networks, Buildings buildings, LandUse land, StringBuilder report, List<string> log)
		{
			// Everything walkable: the ground's ways, the door paths, and the raised ways people use (skywalks, stairs,
			// station bridges and decks, footbridges, the pads)
			List<Networks.Route> routes = networks.routes.Where(r => !r.elevated ? Networks.Paved(r.kind)
				: r.kind is Kind.Skywalk or Kind.StationBridge or Kind.StationDeck or Kind.Footbridge or Kind.PadDeck).ToList();
			if (buildings?.paths != null)
			{
				routes.AddRange(buildings.paths);
			}

			int[] parent = Enumerable.Range(0, routes.Count).ToArray();
			int Find(int x) => parent[x] == x ? x : parent[x] = Find(parent[x]);
			void Union(int x, int y) => parent[Find(x)] = Find(y);

			// Points along every way in a coarse spatial hash; two ways meet where their points come within their
			// half-widths of each other at about the same height
			const float cell = 6;
			Dictionary<(int, int), List<(int route, Vector3 p, float half)>> hash = new Dictionary<(int, int), List<(int route, Vector3 p, float half)>>();
			for (int r = 0; r < routes.Count; r++)
			{
				float half = routes[r].kind == Kind.PadDeck ? routes[r].width / 2 : routes[r].width / 2;
				List<Vector3> points = routes[r].kind == Kind.PadDeck
					? new List<Vector3> { routes[r].points[0] }
					: Sample(routes[r], 1.5f);
				foreach (Vector3 p in points)
				{
					(int, int) key = ((int)Mathf.Floor(RingSpace.Wrap(p.x) / cell), (int)Mathf.Floor(p.y / cell));
					if (!hash.TryGetValue(key, out List<(int route, Vector3 p, float half)> list))
					{
						hash[key] = list = new List<(int, Vector3, float)>();
					}
					list.Add((r, p, half));
				}
			}

			int columns = Mathf.CeilToInt(RingSpace.Circumference / cell);
			foreach (((int i, int j), List<(int route, Vector3 p, float half)> list) in hash)
			{
				// Far enough to see the widest joins: a bridge meets a 20 m station deck 10 m off its centre line, and
				// the landing pads are 56 m across
				for (int di = -5; di <= 5; di++)
				{
					for (int dj = -5; dj <= 5; dj++)
				{
					if (!hash.TryGetValue(((i + di + columns) % columns, j + dj), out List<(int route, Vector3 p, float half)> other))
					{
						continue;
					}
					foreach ((int route, Vector3 p, float half) a in list)
					{
						foreach ((int route, Vector3 p, float half) b in other)
						{
							if (a.route == b.route || Find(a.route) == Find(b.route))
							{
								continue;
							}
							float d = new Vector2(RingSpace.Delta(a.p.x, b.p.x), b.p.y - a.p.y).magnitude;
							if (d < a.half + b.half + 0.5f && Mathf.Abs(a.p.z - b.p.z) < 1.5f)
							{
								Union(a.route, b.route);
							}
						}
					}
				}
				}
			}

			// On foot alone, then with the monorail joining its stations (a town reached by train and its own paths)
			int onFoot = routes.Select((_, k) => Find(k)).Distinct().Count();
			List<int> decks = routes.Select((r, k) => (r, k)).Where(x => x.r.kind == Kind.StationDeck).Select(x => x.k).ToList();
			for (int k = 1; k < decks.Count; k++)
			{
				Union(decks[0], decks[k]);
			}

			List<IGrouping<int, (Networks.Route r, int root)>> groups = routes.Select((r, k) => (r, root: Find(k))).GroupBy(x => x.root).OrderByDescending(g => g.Sum(x => NetworkNode.Length(x.r))).ToList();
			int main = groups[0].Key;
			float mainLength = groups[0].Sum(x => NetworkNode.Length(x.r));
			float total = routes.Sum(NetworkNode.Length);

			report.AppendLine();
			report.AppendLine($"REACHABILITY: {onFoot} separate networks on foot alone; with the monorail joining the stations, " +
			                  $"{groups.Count}, the main one {mainLength / 1000:F1} km of {total / 1000:F1} km (what follows is with the monorail)");

			// Every station (a town's heart) must be on the main network
			List<string> cut = new List<string>();
			if (land != null)
			{
				foreach (LandUse.Place station in land.stations)
				{
					(Networks.Route r, int k) deck = routes.Select((r, k) => (r, k)).FirstOrDefault(x => x.r.kind == Kind.StationDeck && x.r.name == station.name);
					if (deck.r == null || Find(deck.k) != main)
					{
						cut.Add(station.name);
					}
				}
			}

			report.AppendLine(cut.Count == 0 ? "  every station is on the main network" : $"  stations cut off: {string.Join(", ", cut)}");
			foreach (IGrouping<int, (Networks.Route r, int root)> group in groups.Skip(1).Where(g => g.Sum(x => NetworkNode.Length(x.r)) > 40).Take(20))
			{
				Networks.Route first = group.First().r;
				report.AppendLine($"  cut off: {group.Count()} ways, {group.Sum(x => NetworkNode.Length(x.r)):F0} m, e.g. {first.name} at s {RingSpace.Wrap(first.points[0].x):F0}, a {first.points[0].y:F0}");
			}

			log.Add($"validation: {groups.Count} networks by foot and monorail (main {mainLength / total:P0} of the ways), {cut.Count} stations cut off");
		}

		// ---- plots

		private static void Plots(Parcels parcels, StringBuilder report, List<string> log)
		{
			report.AppendLine();
			report.AppendLine($"PLOTS: {parcels.failed.Count} wanted but didn't fit (no free, level spot); {parcels.parcels.Count} placed");
			foreach (IGrouping<Parcels.Kind, Vector3> group in parcels.failed.GroupBy(f => (Parcels.Kind)(int)f.z).OrderByDescending(g => g.Count()))
			{
				report.AppendLine($"  {group.Key}: {group.Count()}");
			}

			log.Add($"validation: {parcels.failed.Count} plots didn't fit");
		}

		/// A route's points every step metres or so (s unwrapped along the way), with heights
		private static List<Vector3> Sample(Networks.Route route, float step)
		{
			List<Vector3> points = new List<Vector3>();
			int n = route.loop ? route.points.Count : route.points.Count - 1;
			float s = route.points[0].x;
			for (int k = 0; k < n; k++)
			{
				Vector3 p0 = route.points[k];
				Vector3 p1 = route.points[(k + 1) % route.points.Count];
				float ds = RingSpace.Delta(p0.x, p1.x);
				float length = new Vector2(ds, p1.y - p0.y).magnitude;
				int count = Mathf.Max(1, Mathf.CeilToInt(length / step));
				for (int i = 0; i < count; i++)
				{
					float t = (float)i / count;
					points.Add(new Vector3(s + ds * t, Mathf.Lerp(p0.y, p1.y, t), Mathf.Lerp(p0.z, p1.z, t)));
				}

				s += ds;
			}

			Vector3 last = route.points[route.loop ? 0 : route.points.Count - 1];
			points.Add(new Vector3(s, last.y, last.z));
			return points;
		}
	}
}
