using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class NetworkNode
	{
		/// Level 3's street layers: the lines along each bank (main streets, avenues, lanes), the cross streets and walkways through the city blocks, the suburbs' closes, the farm tracks
		private partial class Builder
		{
			// ---- streets and lanes along each bank

			/// Down the middle of each bank: a main street through the towns, curving gently through the suburbs,
			/// becoming a lane through the country; where the bank turns wild, trails take over
			private void BankLines()
			{
				const float step = 8;
				var n = Mathf.CeilToInt(RingSpace.Circumference / step);
				foreach (var side in new[] { 1, -1 })
				{
					var key = new int[n];       // 0 wild, 1 city street, 2 suburb street, 3 lane
					var amp = new float[n];
					for (var k = 0; k < n; k++)
					{
						var use = UseAt(k * step, side * _set.mainStreetA);
						(key[k], amp[k]) = use switch
						{
							Use.City => (1, 0f),
							Use.Suburb => (2, _set.suburbWander),
							Use.Farmland or Use.Rural or Use.Parkland => (3, _set.laneWander),
							_ => (0, _set.laneWander),
						};
					}

					var points = new Vector2[n];
					for (var k = 0; k < n; k++)
					{
						float sum = 0;
						for (var d = -6; d <= 6; d++) sum += amp[(k + d + n) % n];
						var s = k * step;
						var wave = Mathf.PerlinNoise(s / 260, side * 3 + 10) * 2 - 1;
						var a = side * (_set.mainStreetA + sum / 13 * wave);

						// Round the lakes: step towards the canal until dry
						for (var tries = 0; tries < 14 && Wet(s, a); tries++) a -= side * 4;
						if (Wet(s, a) || Mathf.Abs(a) < RingSpace.PathOuter + 8) key[k] = 0;
						points[k] = new Vector2(s, a);
					}

					// Split into runs of one kind, starting where the kind changes (so no run is cut at s = 0)
					var start = Enumerable.Range(0, n).FirstOrDefault(k => key[k] != key[(k + n - 1) % n]);
					var runStart = start;
					for (var m = 1; m <= n; m++)
					{
						var k = (start + m) % n;
						if (m < n && key[k] == key[runStart]) continue;
						var length = (k - runStart + n) % n;
						if (length == 0) length = n;
						var run = Enumerable.Range(0, length + 1).Select(d => points[(runStart + d) % n])
							.Select((p, d) => new Vector2(runStart * step + d * step, p.y)).ToList();
						var s0 = runStart * step;
						var s1 = s0 + length * step;
						var name = CellAt(s0 + length * step / 2, side * _set.mainStreetA).name;
						switch (key[runStart])
						{
							case 1:
								Add(Kind.MainStreet, name + (side > 0 ? " North Promenade" : " South Promenade"), _set.cityStreetWidth, run);
								_blocks.Add((side, s0, s1));
								break;
							case 2:
								Add(Kind.MainStreet, name + " Avenue", _set.suburbStreetWidth, run);
								break;
							case 3:
								Add(Kind.Lane, name + " Lane", _set.laneWidth, run);
								break;
							default:
								_trailRuns.Add((side, s0, s1));
								break;
						}

						runStart = k;
					}
				}
			}

			/// Cross streets every block through the cities, from the promenade to the wall; garden walkways through
			/// each block between them
			private void CrossStreets()
			{
				foreach (var (side, s0, s1) in _blocks)
				{
					var crossings = new List<float> { s0 };
					var s = s0 + Range(new Vector2(25, 45));
					while (s < s1 - 25)
					{
						if (!_rampFeet.Any(r => r.side == side && Within(s, r.s0 - 6, r.s1 + 6)))
						{
							var points = new List<Vector2>();
							for (var a = RingSpace.PathOuter; a <= RingSpace.HalfWidth - 8; a += 6)
							{
								var use = UseAt(s, side * a);
								if (use is not (Use.City or Use.Suburb) || Wet(s, side * a)) break;
								points.Add(new Vector2(s, side * a));
							}

							if (points.Count > 3)
							{
								Add(Kind.Street, $"{CellAt(s, side * 80).name} Cross Walk {crossings.Count}", _set.crossStreetWidth, points);
								crossings.Add(s);
							}
						}

						s += Range(_set.blockLength);
					}

					crossings.Add(s1);

					// Garden walkways: mid-block passages across each block's canal-side half, from the promenade to
					// the main street, and on through its wall-side half to a garden by the wall; they wander a little
					// but leave room for the plots either side
					for (var k = 1; k < crossings.Count; k++)
					{
						var b0 = crossings[k - 1];
						var b1 = crossings[k];
						var length = b1 - b0;
						if (length < 30) continue;
						var name = CellAt(b0 + length / 2, side * 80).name;
						var wander = Mathf.Min(0.08f, 6 / length);
						Curve(Kind.Walkway, name + " Walk", _set.walkwayWidth,
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (RingSpace.PathOuter + 1)),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander * 2, 0.5f + wander * 2)), side * 76),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (_set.mainStreetA - _set.cityStreetWidth / 2)));
						Curve(Kind.Walkway, name + " Garden Walk", _set.walkwayWidth,
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (_set.mainStreetA + _set.cityStreetWidth / 2)),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander * 2, 0.5f + wander * 2)), side * 150),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (RingSpace.HalfWidth - 14)));
					}
				}
			}

			/// Suburbs: closes off the avenue, alternately towards the canal and the wall, each ending in a turning
			/// circle; and every so often a walkway down to the canal
			private void Closes()
			{
				foreach (var route in _net.routes.Where(r => r.kind == Kind.MainStreet && r.name.EndsWith(" Avenue")).ToList())
				{
					var side = route.points[0].y > 0 ? 1 : -1;
					var towardsWall = _rng.Next(2) == 0;
					var along = Range(new Vector2(20, 40));
					var walkNext = Range(new Vector2(80, 140));
					var travelled = 0f;
					for (var k = 1; k < route.points.Count; k++)
					{
						var p = route.points[k];
						travelled += new Vector2(RingSpace.Delta(route.points[k - 1].x, p.x), p.y - route.points[k - 1].y).magnitude;
						if (travelled >= walkNext)
						{
							walkNext += Range(new Vector2(180, 260));
							Curve(Kind.Walkway, CellAt(p.x, p.y).name + " Walk", _set.walkwayWidth,
								new Vector2(p.x, p.y - side * _set.suburbStreetWidth / 2),
								new Vector2(p.x + Range(new Vector2(-15, 15)), (p.y + side * RingSpace.PathOuter) / 2),
								new Vector2(p.x + Range(new Vector2(-10, 10)), side * (RingSpace.PathOuter + 1)));
						}

						if (travelled < along) continue;
						along += Range(_set.closeSpacing);
						var length = Range(_set.closeLength);
						var dir = towardsWall ? side : -side;
						towardsWall = !towardsWall;
						var endA = p.y + dir * length;
						endA = side * Mathf.Clamp(Mathf.Abs(endA), RingSpace.PathOuter + 16, RingSpace.HalfWidth - 14);
						var bend = Range(new Vector2(-14, 14));
						var end = new Vector2(p.x + bend, endA);
						if (UseAt(end.x, end.y) != Use.Suburb || Mathf.Abs(endA - p.y) < 20) continue;
						var name = Names.Close(_rng, CellAt(end.x, end.y).name);
						var start = new Vector2(p.x, p.y + dir * _set.suburbStreetWidth / 2);
						var close = CurveRoute(Kind.Close, name, _set.closeWidth, start, new Vector2(p.x, (p.y + endA) / 2), end);
						if (close != null) close.endCircle = _set.closeCircle;
					}
				}
			}

			/// Farm tracks along the hedges between the field blocks, from the canal path to the wall
			private void FarmTracks()
			{
				for (var m = 0; m * 80 < RingSpace.Circumference; m += 2)
				{
					foreach (var side in new[] { 1, -1 })
					{
						var run = new List<Vector2>();
						void Flush()
						{
							if (run.Count >= 4) Add(Kind.Track, CellAt(run[run.Count / 2].x, run[run.Count / 2].y).name + " Track", _set.trackWidth, run.ToList());
							run.Clear();
						}

						for (var abs = RingSpace.PathOuter + 4; abs <= RingSpace.HalfWidth - 8; abs += 6)
						{
							var a = side * abs;
							var s = RingSpace.Wrap(m * 80 - Mathf.PerlinNoise(a / 60, 5) * 30);
							if (UseAt(s, a) == Use.Farmland && !Farm.Orchard(s, a) && !Wet(s, a)) run.Add(new Vector2(s, a));
							else Flush();
						}

						Flush();
					}
				}
			}
		}
	}
}
