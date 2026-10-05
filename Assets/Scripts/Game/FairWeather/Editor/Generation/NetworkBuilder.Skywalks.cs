using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace FairWeather.Generation
{
	public partial class NetworkNode
	{
		/// Level 3's overhead layer: the cities' skywalk loops, with their stairs and links
		private partial class Builder
		{
			// ---- skywalks

			/// Overhead walkways in each city: a loop on each bank at skywalk height, one leg above the garden strip
			/// along the promenade and the other along the main street's canal-side verge, so the towers and domes of
			/// the canal-side blocks stand between them (and bridge across to them); joined to the station bridge where
			/// its ramp passes that height, with stairs down to the ground
			private void Skywalks()
			{
				foreach ((int side, float s0, float s1) in _blocks)
				{
					if (s1 - s0 < 120)
					{
						continue;
					}
					LandUse.Cell city = CellAt((s0 + s1) / 2, side * 80);
					float a0 = s0 + 25;
					float a1 = s1 - 25;
					float inner = side * _set.skywalkInner;
					float outer = side * _set.skywalkOuter;
					float phase = (float)_rng.NextDouble() * 10;
					List<Vector2> corners = new List<Vector2>();
					for (float s = a0; s <= a1; s += 20)
					{
						corners.Add(new Vector2(s, inner + side * _set.skywalkWander * Mathf.Sin(s / 45 + phase)));
					}

					for (float s = a1; s >= a0; s -= 20)
					{
						corners.Add(new Vector2(s, outer + side * _set.skywalkWander * Mathf.Sin(s / 55 + phase * 2)));
					}

					List<Vector2> smooth = Chaikin(corners, 3, true);
					float height = smooth.Max(p => Ground(p.x, p.y)) + Networks.SkywalkHeight;
					Networks.Route loop = AddElevated(Kind.Skywalk, city.name + " Skywalk", _set.skywalkWidth,
						smooth.Select(p => new Vector3(p.x, p.y, height)), true);

					// Joined to the station bridge on this bank where its ramp passes the skywalk's height
					foreach (Networks.Route bridge in _net.routes.Where(r => r.kind == Kind.StationBridge && Mathf.Sign(r.points[0].y) == side).ToList())
					{
						Vector3 join = bridge.points.FirstOrDefault(p => p.z >= height);
						if (join == default || !Within(join.x, a0 - 30, a1 + 30))
						{
							continue;
						}
						Vector3 target = loop.points.OrderBy(p => Mathf.Abs(RingSpace.Delta(p.x, join.x)) + Mathf.Abs(p.y - join.y) * 0.3f).First();
						AddElevated(Kind.Skywalk, city.name + " Skywalk Link", _set.skywalkWidth, new[] { join, new Vector3(join.x, target.y, height), target });
					}

					// Stairs down every so often, onto the ground beside the skywalk
					float travelled = 0f;
					float next = Range(new Vector2(60, 100));
					for (int k = 1; k < loop.points.Count; k++)
					{
						Vector3 p0 = loop.points[k - 1];
						Vector3 p1 = loop.points[k];
						Vector2 step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
						travelled += step.magnitude;
						if (travelled < next)
						{
							continue;
						}
						next += Range(new Vector2(110, 160));
						Vector2 dir = step.normalized;
						Vector2 outward = new Vector2(-dir.y, dir.x);
						Vector2 foot = new Vector2(p1.x, p1.y) + outward * 3 + dir * height * 1.6f;
						if (Wet(foot.x, foot.y))
						{
							continue;
						}
						Networks.Route stairs = AddElevated(Kind.Skywalk, city.name + " Skywalk Stairs", _set.stairWidth, new[]
						{
							new Vector3(p1.x + outward.x * 3, p1.y + outward.y * 3, height),
							new Vector3(foot.x, foot.y, Ground(foot.x, foot.y)),
						});
						stairs.stairs = true;
					}
				}
			}
		}
	}
}
