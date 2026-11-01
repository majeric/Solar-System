using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// The ring's ways on foot, as the routes FairWeatherPaths lays: the lanes the planet's own layer finds along the cell
	/// edges, a settlement's inner edges as stone walkways, and a short way from the foot of each of the tram's stairs and
	/// bridges. Paths only, no roads. All stop at the spine's claims (Majeric, 2026-11-01: the river, the walkway and the
	/// train are exclusive), so a way ends at the walkway and never crosses the tram's bridges or stairs
	public static class StripPaths
	{
		private const float PathWidth = 3, TownWidth = 4;

		/// How finely a way is tested against the claims, and the shortest piece left worth laying (m)
		private const int ClipSteps = 24;
		private const float ShortestPiece = 4;

		/// How far from a foot of the tram's a way may be to join it (m)
		private const float LinkReach = 160;

		private readonly struct Way
		{
			public readonly Vector2 From, To;
			public readonly float Half;

			public Way(Vector2 from, Vector2 to, float half)
			{
				From = from;
				To = to;
				Half = half;
			}
		}

		/// The tram's routes, which stay, with the ways on foot after them
		public static List<Networks.Route> Plan(WorldCells cells, StripPlaces places, WorldLanes lanes, Networks networks, float margin)
		{
			RingStrip space = places.Space;
			List<Networks.Route> routes = new List<Networks.Route>();
			List<Way> tram = new List<Way>();
			foreach (Networks.Route route in networks.routes)
			{
				if (!route.elevated)
				{
					continue;
				}
				routes.Add(route);
				if (route.kind == Networks.Kind.StationBridge || route.stairs)
				{
					for (int i = 0; i + 1 < route.points.Count; i++)
					{
						tram.Add(new Way(route.points[i], route.points[i + 1], route.width / 2 + margin));
					}
				}
			}

			List<Vector2> ends = new List<Vector2>();
			int count = 0;
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind == EdgeKind.Lane && !lanes.Collapsed(edge))
				{
					count += Lay(space, cells, places, routes, tram, ends, lanes.NodeAt(cells, edge.from), lanes.NodeAt(cells, edge.to), edge.left, Networks.Kind.Path, PathWidth, count);
				}
			}
			foreach (CellEdge edge in WorldLanes.AllEdges(cells))
			{
				int left = places.Settlements.SettlementOf[edge.left];
				if (left >= 0 && left == places.Settlements.SettlementOf[edge.right])
				{
					count += Lay(space, cells, places, routes, tram, ends, lanes.NodeAt(cells, edge.from), lanes.NodeAt(cells, edge.to), edge.left, Networks.Kind.Walkway, TownWidth, count);
				}
			}

			foreach (Networks.Route route in networks.routes)
			{
				if (!route.elevated || route.kind != Networks.Kind.StationBridge && !route.stairs)
				{
					continue;
				}
				Vector3 first = route.points[0];
				Vector3 last = route.points[^1];
				Vector2 foot = first.z < last.z ? first : last;
				if (Mathf.Abs(foot.y) > space.PathOuter)
				{
					routes.Add(Route($"{route.name} Path", Networks.Kind.Path, PathWidth, foot, new Vector2(foot.x, Mathf.Sign(foot.y) * space.PathOuter)));
					int joined = Nearest(space, ends, foot);
					if (joined >= 0)
					{
						routes.Add(Route($"{route.name} Way", Networks.Kind.Path, PathWidth, foot, ends[joined]));
					}
				}
			}
			return routes;
		}

		/// Lays a way's clear part; returns 1 if there was one
		private static int Lay(RingStrip space, WorldCells cells, StripPlaces places, List<Networks.Route> routes, List<Way> tram, List<Vector2> ends, Vector3 from, Vector3 to,
			int cell, Networks.Kind kind, float width, int number)
		{
			Vector2 a = space.FromLocal(from);
			Vector2 b = space.FromLocal(to);
			b.x = a.x + space.Delta(a.x, b.x);
			if (!Clear(space, tram, ref a, ref b, width / 2))
			{
				return 0;
			}
			int span = places.Span[cell];
			string place = span >= 0 ? StripExhibits.Spans[span].Name : "Fair Weather";
			routes.Add(Route($"{place} {(kind == Networks.Kind.Walkway ? "Walkway" : "Path")} {number}", kind, width, a, b));
			ends.Add(a);
			ends.Add(b);
			return 1;
		}

		/// Shortens a way to its longest part clear of the walkway and the tram; false if too little is left
		private static bool Clear(RingStrip space, List<Way> tram, ref Vector2 a, ref Vector2 b, float half)
		{
			int bestFrom = -1, bestTo = -1, from = -1;
			for (int i = 0; i <= ClipSteps + 1; i++)
			{
				bool clear = i <= ClipSteps && IsClear(space, tram, Vector2.Lerp(a, b, i / (float)ClipSteps), half);
				if (clear && from < 0)
				{
					from = i;
				}
				else if (!clear && from >= 0)
				{
					if (i - 1 - from > bestTo - bestFrom)
					{
						bestFrom = from;
						bestTo = i - 1;
					}
					from = -1;
				}
			}
			if (bestFrom < 0)
			{
				return false;
			}
			Vector2 start = Vector2.Lerp(a, b, bestFrom / (float)ClipSteps);
			Vector2 end = Vector2.Lerp(a, b, bestTo / (float)ClipSteps);
			a = start;
			b = end;
			return (b - a).magnitude >= ShortestPiece;
		}

		private static bool IsClear(RingStrip space, List<Way> tram, Vector2 p, float half)
		{
			if (Mathf.Abs(p.y) < space.PathOuter + half)
			{
				return false;
			}
			foreach (Way way in tram)
			{
				Vector2 from = new Vector2(p.x + space.Delta(p.x, way.From.x), way.From.y);
				Vector2 to = new Vector2(p.x + space.Delta(p.x, way.To.x), way.To.y);
				if (ClaimRules.Distance(p, from, to, out float _) < way.Half + half)
				{
					return false;
				}
			}
			return true;
		}

		private static int Nearest(RingStrip space, List<Vector2> ends, Vector2 foot)
		{
			int best = -1;
			float nearest = LinkReach;
			for (int i = 0; i < ends.Count; i++)
			{
				if (ends[i].y * foot.y <= 0)
				{
					continue;
				}
				float distance = space.Distance(foot.x, foot.y, ends[i].x, ends[i].y);
				if (distance < nearest)
				{
					nearest = distance;
					best = i;
				}
			}
			return best;
		}

		private static Networks.Route Route(string name, Networks.Kind kind, float width, Vector2 a, Vector2 b)
		{
			return new Networks.Route { name = name, kind = kind, width = width, points = new List<Vector3> { a, b } };
		}
	}
}
