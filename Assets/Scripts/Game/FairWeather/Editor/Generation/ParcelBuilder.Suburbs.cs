using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Random = System.Random;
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
				foreach (var route in _net.routes.Where(r => r.kind == Networks.Kind.MainStreet && r.name.EndsWith(" Avenue") ||
				                                              r.kind == Networks.Kind.Close))
				{
					var close = route.kind == Networks.Kind.Close;
					foreach (var sideOf in new[] { 1, -1 })
					{
						var travelled = Range(4, 12);
						var total = 0f;
						for (var k = 1; k < route.points.Count; k++)
						{
							var p0 = route.points[k - 1];
							var p1 = route.points[k];
							var step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
							var length = step.magnitude;
							if (length < 0.01f) continue;
							var dir = step / length;
							var across = new Vector2(-dir.y, dir.x) * sideOf;
							while (travelled < total + length)
							{
								var t = (travelled - total) / length;
								var at = new Vector2(p0.x + step.x * t, p0.y + step.y * t);
								// Tighter near the town (more terraces), looser and greener further out
								var fromTown = Mathf.Clamp01(_land.cities.Min(c => Mathf.Abs(RingSpace.Delta(c.s, at.x))) / 500f);
								var terrace = !close && Chance(_set.terraceShare * (1.6f - 1.2f * fromTown));
								var units = terrace ? _rng.Next(3, 6) : 1;
								var lotLength = terrace ? units * Range(6.5f, 8) : Range(_set.villaLength) * (1 + 0.35f * fromTown);
								var lotDepth = terrace ? Range(14, 18) : Range(_set.villaDepth);
								var offset = route.width / 2 + _set.frontGarden + lotDepth / 2;
								var centre = at + dir * lotLength / 2 + across * offset;
								var yaw = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (sideOf > 0 ? 180 : 0);
								var lot = Plot(terrace ? Kind.Terrace : Kind.Villa, centre.x, centre.y, lotLength, lotDepth, yaw);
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

					if (!close || route.points.Count < 2) continue;

					// Round the turning circle: a crescent facing it, or a few villas
					var end = route.points[^1];
					var before = route.points[^2];
					var outDir = new Vector2(RingSpace.Delta(before.x, end.x), end.y - before.y).normalized;
					var baseYaw = Mathf.Atan2(outDir.y, outDir.x) * Mathf.Rad2Deg;
					if (Chance(_set.crescentShare))
					{
						var centre = new Vector2(end.x, end.y) + outDir * (route.endCircle + _set.frontGarden + 8);
						var crescent = Plot(Kind.Crescent, centre.x, centre.y, Range(34, 46), 16, baseYaw - 90 + 180);
						crescent.units = _rng.Next(5, 9);
						if (TryPlace(crescent, 1.5f, 3, null, 0.85f, 2, record: false) != null) continue;
					}

					foreach (var turn in new[] { -70f, 0f, 70f })
					{
						var angle = (baseYaw + turn) * Mathf.Deg2Rad;
						var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
						var depth = Range(_set.villaDepth);
						var centre = new Vector2(end.x, end.y) + dir * (route.endCircle + _set.frontGarden + depth / 2);
						TryPlace(Plot(Kind.Villa, centre.x, centre.y, Range(_set.villaLength), depth, baseYaw + turn + 90), 1.5f, 3, null, 0.85f, 2);
					}
				}
			}
		}
	}
}
