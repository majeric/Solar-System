using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class NetworkNode
	{
		/// Level 3's path layers: trails through the wild stretches and up the mountains, loops round the lakes and parks, and last, every stair's and bridge's foot joined to a way on the ground
		private partial class Builder
		{
			// ---- trails

			/// Through each wild stretch of each bank, from the lane or street before it to the one after, over the
			/// easiest ground with a little wandering; and up each mountain by switchbacks
			private void Trails()
			{
				foreach ((int side, float s0, float s1) in _trailRuns)
				{
					if (s1 - s0 < 20 || s1 - s0 > RingSpace.Circumference - 50)
					{
						continue;
					}
					Vector2 from = new Vector2(s0, side * _set.mainStreetA);
					Vector2 to = new Vector2(s1, side * _set.mainStreetA);
					List<Vector2> path = _finder.Find(from, to, _set.trailGrade, _set.trailWander, _context.Seed("Networks.Routes", $"trail{side}{s0:F0}"));
					if (path == null)
					{
						continue;
					}
					Vector2 mid = path[path.Count / 2];
					Add(Kind.Path, CellAt(mid.x, mid.y).name + " Way", _set.pathWidth, path);
				}

				for (int k = 0; k < _land.peaks.Count; k++)
				{
					LandUse.Place peak = _land.peaks[k];
					float side = Mathf.Sign(peak.a);
					// Start on the flank away from the falls
					LandUse.Fall fall = _land.falls.Find(f => f.peak == k);
					float away = fall != null ? -Mathf.Sign(RingSpace.Delta(peak.s, fall.bottomS)) : 1;
					Vector2 foot = new Vector2(RingSpace.Wrap(peak.s + away * peak.radius * peak.stretch * 1.05f), side * 90);
					if (Wet(foot.x, foot.y))
					{
						foot.y = side * 70;
					}
					Vector2 summit = new Vector2(peak.s, peak.a + side * -6);
					// Start from the nearest way below, so the path isn't cut off from the rest of the network
					if (NearestWay(foot, out Vector2 onWay) < 250)
					{
						foot = onWay;
					}
					// A wide search, so the path can swing across the flank in switchbacks, and every corner kept (thinning
					// the points cut the corners off, and a cut corner runs straight up the slope)
					float margin = peak.radius * peak.stretch + 80;
					List<Vector2> path = _finder.Find(foot, summit, _set.mountainGrade, 0.2f, _context.Seed("Networks.Routes", "peak" + k), margin, false);
					if (path != null)
					{
						Add(Kind.Path, peak.name + " Path", _set.pathWidth, path, peak.cell);
					}
				}
			}

			/// Loops: round each lake's shore, round each park, and through each city's weekend woods
			private void Loops()
			{
				for (int k = 0; k < _land.lakes.Count; k++)
				{
					LandUse.Place lake = _land.lakes[k];
					List<Vector2> points = new List<Vector2>();
					for (float t = 0f; t < 360; t += 6)
					{
						float ds = Mathf.Cos(t * Mathf.Deg2Rad);
						float da = Mathf.Sin(t * Mathf.Deg2Rad);
						float r = TerrainShape.Shore(lake, ds, da, k) * 1.12f;
						points.Add(new Vector2(RingSpace.Wrap(lake.s + ds * (r * lake.stretch + 8)), lake.a + da * (r + 8)));
					}

					AddLoop(Kind.Path, lake.name + " Shore Path", _set.pathWidth, points, lake.cell);
				}

				foreach (LandUse.Cell cell in _land.cells.Where(c => c.use == Use.Parkland || c.use == Use.Forest && c.weekendWoods))
				{
					Random rng = new Random(_context.Seed("Networks.Routes", "loop" + cell.id));
					int radius = cell.use == Use.Parkland ? 38 : 55;
					float a0 = Mathf.Sign(cell.a) * Mathf.Clamp(Mathf.Abs(cell.a), RingSpace.PathOuter + radius * 0.8f + 10, RingSpace.HalfWidth - radius * 0.8f - 10);
					List<Vector2> points = new List<Vector2>();
					float phase = (float)rng.NextDouble() * 10;
					for (float t = 0f; t < 360; t += 8)
					{
						float wobble = 1 + 0.25f * (Mathf.PerlinNoise(phase + Mathf.Cos(t * Mathf.Deg2Rad), phase + Mathf.Sin(t * Mathf.Deg2Rad)) * 2 - 1);
						points.Add(new Vector2(RingSpace.Wrap(cell.s + Mathf.Cos(t * Mathf.Deg2Rad) * radius * 1.4f * wobble),
							a0 + Mathf.Sin(t * Mathf.Deg2Rad) * radius * 0.8f * wobble));
					}

					AddLoop(Kind.Path, cell.name + (cell.use == Use.Parkland ? " Circuit" : " Trail"), _set.pathWidth, points, cell.id);
				}
			}

			/// Every stair's, ramp's and footbridge's foot joins the ground's ways: where a foot lands away from any path, a short path
			/// runs on from it, the way the stair or ramp was going, to the nearest point on a street, lane, track,
			/// walkway or path
			private void JoinFeet()
			{
				List<Networks.Route> ground = _net.routes.Where(r => !r.elevated && Networks.Paved(r.kind)).ToList();
				List<(Vector3 foot, Vector3 from, string name)> feet = new List<(Vector3 foot, Vector3 from, string name)>();
				foreach (Networks.Route route in _net.routes.Where(r => r.elevated && r.points.Count >= 2))
				{
					if (route.kind == Kind.Skywalk && route.stairs)
					{
						feet.Add((route.points[^1], route.points[^2], route.name));
					}
					else if (route.kind == Kind.StationBridge)
					{
						feet.Add((route.points[0], route.points[1], route.name));
					}
					else if (route.kind == Kind.Footbridge)
					{
						// Both ends of a low footbridge come down beside the canal
						feet.Add((route.points[0], route.points[1], route.name));
						feet.Add((route.points[^1], route.points[^2], route.name));
					}
				}

				foreach ((Vector3 foot, Vector3 from, string name) in feet)
				{
					if (foot.z - Ground(foot.x, foot.y) > 1)
					{
						continue; // lands on a platform, not the ground
					}
					Vector2 dir = new Vector2(RingSpace.Delta(from.x, foot.x), foot.y - from.y).normalized;
					Vector2 start = new Vector2(foot.x, foot.y) + dir * 1.5f;
					float best = float.MaxValue;
					Vector2 nearest = Vector2.zero;
					Networks.Route onto = null;
					foreach (Networks.Route route in ground)
					{
						int count = route.loop ? route.points.Count : route.points.Count - 1;
						for (int k = 0; k < count; k++)
						{
							Vector3 p0 = route.points[k];
							Vector3 p1 = route.points[(k + 1) % route.points.Count];
							Vector2 seg = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
							Vector2 rel = new Vector2(RingSpace.Delta(p0.x, start.x), start.y - p0.y);
							float t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
							float d = (rel - seg * t).magnitude - route.width / 2;
							if (d >= best)
							{
								continue;
							}
							best = d;
							nearest = new Vector2(p0.x + seg.x * t, p0.y + seg.y * t);
							onto = route;
						}
					}

					if (onto == null || best < 0.5f || best > 60)
					{
						continue; // already on a way, or nothing near
					}
					List<Vector2> points = new List<Vector2> { new(foot.x, foot.y), start };
					if (Wet(nearest.x, nearest.y) || Wet((start.x + nearest.x) / 2, (start.y + nearest.y) / 2))
					{
						continue;
					}
					points.Add(new Vector2(start.x + RingSpace.Delta(start.x, nearest.x), nearest.y));
					Add(Kind.Path, name + " Path", _set.pathWidth, points);
				}
			}

			/// The distance from a point to the nearest ground way (a paved street, lane, track, walkway or path), and the
			/// point on it; float.MaxValue if there are none
			private float NearestWay(Vector2 p, out Vector2 nearest)
			{
				float best = float.MaxValue;
				nearest = p;
				foreach (Networks.Route route in _net.routes.Where(r => !r.elevated && Networks.Paved(r.kind)))
				{
					int count = route.loop ? route.points.Count : route.points.Count - 1;
					for (int k = 0; k < count; k++)
					{
						Vector3 p0 = route.points[k];
						Vector3 p1 = route.points[(k + 1) % route.points.Count];
						Vector2 seg = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
						Vector2 rel = new Vector2(RingSpace.Delta(p0.x, p.x), p.y - p0.y);
						float t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
						float d = (rel - seg * t).magnitude;
						if (d >= best || Wet(p0.x + seg.x * t, p0.y + seg.y * t))
						{
							continue;
						}
						best = d;
						nearest = new Vector2(RingSpace.Wrap(p0.x + seg.x * t), p0.y + seg.y * t);
					}
				}

				return best;
			}
		}
	}
}
