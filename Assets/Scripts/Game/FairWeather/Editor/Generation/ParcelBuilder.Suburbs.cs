using System.Linq;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class ParcelNode
	{
		/// Level 4's suburb layer: villas and terrace rows along the avenues, crescents and villas round the closes' ends
		private partial class Builder
		{
			// ---- suburbs

			private void Suburbs()
			{
				foreach (Networks.Route route in _net.routes.Where(r => r.kind == Networks.Kind.MainStreet && r.name.EndsWith(" Avenue") ||
				                                                        r.kind == Networks.Kind.Close))
				{
					bool close = route.kind == Networks.Kind.Close;
					foreach (int sideOf in new[] { 1, -1 })
					{
						float travelled = Range(4, 12);
						float total = 0f;
						for (int k = 1; k < route.points.Count; k++)
						{
							Vector3 p0 = route.points[k - 1];
							Vector3 p1 = route.points[k];
							Vector2 step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
							float length = step.magnitude;
							if (length < 0.01f)
							{
								continue;
							}
							Vector2 dir = step / length;
							Vector2 across = new Vector2(-dir.y, dir.x) * sideOf;
							while (travelled < total + length)
							{
								float t = (travelled - total) / length;
								Vector2 at = new Vector2(p0.x + step.x * t, p0.y + step.y * t);
								// Tighter near the town (more terraces), looser and greener further out
								float fromTown = Mathf.Clamp01(_land.cities.Min(c => Mathf.Abs(RingSpace.Delta(c.s, at.x))) / 500f);
								bool terrace = !close && Chance(_set.terraceShare * (1.6f - 1.2f * fromTown));
								int units = terrace ? _rng.Next(3, 6) : 1;
								float lotLength = terrace ? units * Range(6.5f, 8) : Range(_set.villaLength) * (1 + 0.35f * fromTown);
								float lotDepth = terrace ? Range(14, 18) : Range(_set.villaDepth);
								float offset = route.width / 2 + _set.frontGarden + lotDepth / 2;
								Vector2 centre = at + dir * lotLength / 2 + across * offset;
								float yaw = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (sideOf > 0 ? 180 : 0);
								Parcels.Parcel lot = Plot(terrace ? Kind.Terrace : Kind.Villa, centre.x, centre.y, lotLength, lotDepth, yaw);
								lot.units = units;
								if (CellAt(lot.s, lot.a).use == Use.Suburb && TryPlace(lot, 1.5f, 3, null, 0.85f, 2, record: false) != null)
								{
									travelled += lotLength + Range(3, 7) * (1 + 1.5f * fromTown);
								}
								else
								{
									travelled += 6;
								}
							}

							total += length;
						}
					}

					if (!close || route.points.Count < 2)
					{
						continue;
					}

					// Round the turning circle: a crescent facing it, or a few villas
					Vector3 end = route.points[^1];
					Vector3 before = route.points[^2];
					Vector2 outDir = new Vector2(RingSpace.Delta(before.x, end.x), end.y - before.y).normalized;
					float baseYaw = Mathf.Atan2(outDir.y, outDir.x) * Mathf.Rad2Deg;
					if (Chance(_set.crescentShare))
					{
						Vector2 centre = new Vector2(end.x, end.y) + outDir * (route.endCircle + _set.frontGarden + 8);
						Parcels.Parcel crescent = Plot(Kind.Crescent, centre.x, centre.y, Range(34, 46), 16, baseYaw - 90 + 180);
						crescent.units = _rng.Next(5, 9);
						if (TryPlace(crescent, 1.5f, 3, null, 0.85f, 2, record: false) != null)
						{
							continue;
						}
					}

					foreach (float turn in new[] { -70f, 0f, 70f })
					{
						float angle = (baseYaw + turn) * Mathf.Deg2Rad;
						Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
						float depth = Range(_set.villaDepth);
						Vector2 centre = new Vector2(end.x, end.y) + dir * (route.endCircle + _set.frontGarden + depth / 2);
						TryPlace(Plot(Kind.Villa, centre.x, centre.y, Range(_set.villaLength), depth, baseYaw + turn + 90), 1.5f, 3, null, 0.85f, 2);
					}
				}
			}
		}
	}
}
