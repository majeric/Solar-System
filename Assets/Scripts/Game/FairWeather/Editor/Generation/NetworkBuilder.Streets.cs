using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;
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
				int n = Mathf.CeilToInt(RingSpace.Circumference / step);
				foreach (int side in new[] { 1, -1 })
				{
					int[] key = new int[n];       // 0 wild, 1 city street, 2 suburb street, 3 lane
					float[] amp = new float[n];
					for (int k = 0; k < n; k++)
					{
						Use use = UseAt(k * step, side * _set.mainStreetA);
						(key[k], amp[k]) = use switch
						{
							Use.City => (1, 0f),
							Use.Suburb => (2, _set.suburbWander),
							Use.Farmland or Use.Rural or Use.Parkland => (3, _set.laneWander),
							_ => (0, _set.laneWander),
						};
					}

					Vector2[] points = new Vector2[n];
					for (int k = 0; k < n; k++)
					{
						float sum = 0;
						for (int d = -6; d <= 6; d++)
						{
							sum += amp[(k + d + n) % n];
						}
						float s = k * step;
						float wave = Mathf.PerlinNoise(s / 260, side * 3 + 10) * 2 - 1;
						float a = side * (_set.mainStreetA + sum / 13 * wave);

						// Round the lakes: step towards the canal until dry
						for (int tries = 0; tries < 14 && Wet(s, a); tries++)
						{
							a -= side * 4;
						}
						if (Wet(s, a) || Mathf.Abs(a) < RingSpace.PathOuter + 8)
						{
							key[k] = 0;
						}
						points[k] = new Vector2(s, a);
					}

					// Split into runs of one kind, starting where the kind changes (so no run is cut at s = 0)
					int start = Enumerable.Range(0, n).FirstOrDefault(k => key[k] != key[(k + n - 1) % n]);
					int runStart = start;
					for (int m = 1; m <= n; m++)
					{
						int k = (start + m) % n;
						if (m < n && key[k] == key[runStart])
						{
							continue;
						}
						int length = (k - runStart + n) % n;
						if (length == 0)
						{
							length = n;
						}
						List<Vector2> run = Enumerable.Range(0, length + 1).Select(d => points[(runStart + d) % n])
							.Select((p, d) => new Vector2(runStart * step + d * step, p.y)).ToList();
						float s0 = runStart * step;
						float s1 = s0 + length * step;
						string name = CellAt(s0 + length * step / 2, side * _set.mainStreetA).name;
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
				foreach ((int side, float s0, float s1) in _blocks)
				{
					List<float> crossings = new List<float> { s0 };
					float s = s0 + Range(new Vector2(25, 45));
					while (s < s1 - 25)
					{
						if (!_rampFeet.Any(r => r.side == side && Within(s, r.s0 - 6, r.s1 + 6)))
						{
							List<Vector2> points = new List<Vector2>();
							for (float a = RingSpace.PathOuter; a <= RingSpace.HalfWidth - 8; a += 6)
							{
								Use use = UseAt(s, side * a);
								if (use is not (Use.City or Use.Suburb) || Wet(s, side * a))
								{
									break;
								}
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
					for (int k = 1; k < crossings.Count; k++)
					{
						float b0 = crossings[k - 1];
						float b1 = crossings[k];
						float length = b1 - b0;
						if (length < 30)
						{
							continue;
						}
						string name = CellAt(b0 + length / 2, side * 80).name;
						float wander = Mathf.Min(0.08f, 6 / length);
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
				foreach (Networks.Route route in _net.routes.Where(r => r.kind == Kind.MainStreet && r.name.EndsWith(" Avenue")).ToList())
				{
					int side = route.points[0].y > 0 ? 1 : -1;
					bool towardsWall = _rng.Next(2) == 0;
					float along = Range(new Vector2(20, 40));
					float walkNext = Range(new Vector2(80, 140));
					float travelled = 0f;
					for (int k = 1; k < route.points.Count; k++)
					{
						Vector3 p = route.points[k];
						travelled += new Vector2(RingSpace.Delta(route.points[k - 1].x, p.x), p.y - route.points[k - 1].y).magnitude;
						if (travelled >= walkNext)
						{
							walkNext += Range(new Vector2(180, 260));
							Curve(Kind.Walkway, CellAt(p.x, p.y).name + " Walk", _set.walkwayWidth,
								new Vector2(p.x, p.y - side * _set.suburbStreetWidth / 2),
								new Vector2(p.x + Range(new Vector2(-15, 15)), (p.y + side * RingSpace.PathOuter) / 2),
								new Vector2(p.x + Range(new Vector2(-10, 10)), side * (RingSpace.PathOuter + 1)));
						}

						if (travelled < along)
						{
							continue;
						}
						along += Range(_set.closeSpacing);
						float length = Range(_set.closeLength);
						int dir = towardsWall ? side : -side;
						towardsWall = !towardsWall;
						float endA = p.y + dir * length;
						endA = side * Mathf.Clamp(Mathf.Abs(endA), RingSpace.PathOuter + 16, RingSpace.HalfWidth - 14);
						float bend = Range(new Vector2(-14, 14));
						Vector2 end = new Vector2(p.x + bend, endA);
						if (UseAt(end.x, end.y) != Use.Suburb || Mathf.Abs(endA - p.y) < 20)
						{
							continue;
						}
						string name = Names.Close(_rng, CellAt(end.x, end.y).name);
						Vector2 start = new Vector2(p.x, p.y + dir * _set.suburbStreetWidth / 2);
						Networks.Route close = CurveRoute(Kind.Close, name, _set.closeWidth, start, new Vector2(p.x, (p.y + endA) / 2), end);
						if (close != null)
						{
							close.endCircle = _set.closeCircle;
						}
					}
				}
			}

			/// Farm tracks along the hedges between the field blocks, from the canal path to the wall
			private void FarmTracks()
			{
				for (int m = 0; m * 80 < RingSpace.Circumference; m += 2)
				{
					foreach (int side in new[] { 1, -1 })
					{
						List<Vector2> run = new List<Vector2>();
						void Flush()
						{
							if (run.Count >= 4)
							{
								Add(Kind.Track, CellAt(run[run.Count / 2].x, run[run.Count / 2].y).name + " Track", _set.trackWidth, run.ToList());
							}
							run.Clear();
						}

						for (float abs = RingSpace.PathOuter + 4; abs <= RingSpace.HalfWidth - 8; abs += 6)
						{
							float a = side * abs;
							float s = RingSpace.Wrap(m * 80 - Mathf.PerlinNoise(a / 60, 5) * 30);
							if (UseAt(s, a) == Use.Farmland && !Farm.Orchard(s, a) && !Wet(s, a))
							{
								run.Add(new Vector2(s, a));
							}
							else
							{
								Flush();
							}
						}

						Flush();
					}
				}
			}
		}
	}
}
