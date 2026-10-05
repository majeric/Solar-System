using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class ParcelNode
	{
		/// Level 4's city layers: the landmarks (a civic hall, a needle tower on its plaza) and then the blocks packed round them, skywalk links included
		private partial class Builder
		{
			// ---- cities

			private void Cities()
			{
				List<Networks.Route> streets = _net.routes.Where(r => r.kind == Networks.Kind.MainStreet && !r.name.EndsWith(" Avenue")).ToList();
				List<Networks.Route> crosses = _net.routes.Where(r => r.kind == Networks.Kind.Street && r.name.Contains(" Cross ")).ToList();
				HashSet<int> needles = new HashSet<int>();
				foreach (Networks.Route street in streets)
				{
					int side = street.points[0].y > 0 ? 1 : -1;
					float s0 = street.points[0].x;
					float s1 = s0 + RingSpace.Delta(s0, street.points[^1].x);
					if (s1 < s0)
					{
						s1 += RingSpace.Circumference;
					}
					List<float> cuts = crosses.Where(c => Mathf.Sign(c.points[0].y) == side)
						.Select(c => s0 + Mathf.Repeat(c.points[0].x - s0, RingSpace.Circumference))
						.Where(s => s > s0 && s < s1).OrderBy(s => s).ToList();
					cuts.Insert(0, s0);
					cuts.Add(s1);

					int city = CellAt((s0 + s1) / 2, side * 80).city;
					LandUse.Place station = _land.stations.Where(st => st.inCity && st.city == city)
						.OrderBy(st => Mathf.Abs(RingSpace.Delta(st.s, (s0 + s1) / 2))).FirstOrDefault();
					int yaw = side > 0 ? 180 : 0;   // fronts face the canal

					// The station square on the canal side, round the foot of the station's crossing
					if (station != null && Within(station.s, s0, s1))
					{
						Parcels.Parcel square = Plot(Kind.StationSquare, station.s, side * (RingSpace.PathOuter + 30), 64, 44, yaw);
						Place(square, station.name + " Square");
					}

					float frontNear = _ways.skywalkInner + _ways.skywalkWander + _ways.skywalkWidth / 2 + 2;
					float frontFar = _ways.skywalkOuter - _ways.skywalkWander - _ways.skywalkWidth / 2 - 2;

					// One needle tower per city, on its own plaza near the station
					if (city >= 0 && station != null && !needles.Contains(city) && Within(station.s, s0, s1))
					{
						foreach (float offset in new[] { 90f, -90f, 125f, -125f, 160f, -160f, 60f, -60f })
						{
							Parcels.Parcel needle = Plot(Kind.NeedleTower, station.s + offset, side * (frontNear + frontFar) / 2, 34, 34, yaw, true);
							if (!Within(needle.s, s0 + 20, s1 - 20))
							{
								continue;
							}
							if (TryPlace(needle, 2, 4, _land.cities[city].name + " Needle", 0.85f, 2, record: false) == null)
							{
								continue;
							}
							needles.Add(city);
							break;
						}

						if (!needles.Contains(city))
						{
							_out.failed.Add(new Vector3(station.s, side * (frontNear + frontFar) / 2, (int)Kind.NeedleTower));
						}
					}

					Vector2 frontA = new Vector2(_ways.skywalkInner + _ways.skywalkWander + _ways.skywalkWidth / 2 + 2,
						_ways.skywalkOuter - _ways.skywalkWander - _ways.skywalkWidth / 2 - 2);
					Vector2 backA = new Vector2(_ways.mainStreetA + _ways.cityStreetWidth / 2 + 3, RingSpace.HalfWidth - 3);
					for (int k = 1; k < cuts.Count; k++)
					{
						float b0 = cuts[k - 1] + (k == 1 ? 3 : _ways.crossStreetWidth / 2 + 3);
						float b1 = cuts[k] - (k == cuts.Count - 1 ? 3 : _ways.crossStreetWidth / 2 + 3);
						float core = station != null ? 1 - Mathf.Clamp01(Mathf.Abs(RingSpace.Delta(station.s, (b0 + b1) / 2)) / 280) : 0.5f;
						PackBand(side, b0, b1, frontA, yaw, true, core);
						PackBand(side, b0, b1, backA, yaw, false, core);
					}
				}
			}

			/// Fill one band of a block with plots along the ring: one plot across the band, or two back to back
			private void PackBand(int side, float b0, float b1, Vector2 band, float yaw, bool canalSide, float core)
			{
				_core = core;
				float depth = band.y - band.x;
				float x = b0 + Range(0, 6);
				int guard = 0;
				while (x < b1 - 10 && guard++ < 40)
				{
					(Kind kind, float length, float plotDepth) = PickCityPlot(canalSide, depth, b1 - x);
					if (length <= 0)
					{
						break;
					}
					float s = x + length / 2;
					bool pair = plotDepth * 2 + 6 <= depth && kind != Kind.Dome;
					bool placedAny = false;
					if (pair)
					{
						float near = side * (band.x + plotDepth / 2 + 1);
						placedAny |= TryCity(Plot(kind, s, near, length, plotDepth, yaw)) != null;
						(Kind kind2, _, float depth2) = PickCityPlot(canalSide, depth, length, length);
						placedAny |= TryCity(Plot(kind2, s, side * (band.y - depth2 / 2 - 1), length, Mathf.Min(depth2, plotDepth + 10), yaw)) != null;
					}
					else
					{
						// A single plot across the band; if something is in the way, slide it along a little
						foreach (float shift in new[] { 0f, 5f, 10f, 15f })
						{
							if (x + shift + length > b1)
							{
								break;
							}
							Parcels.Parcel plot = Plot(kind, s + shift, side * (band.x + band.y) / 2, length, Mathf.Min(plotDepth, depth - 2), yaw, kind == Kind.Dome);
							if (TryCity(plot) == null)
							{
								continue;
							}
							placedAny = true;
							x += shift;
							break;
						}
					}

					x += (placedAny ? length : 6) + Range(_set.plotGap);
				}
			}

			private Parcels.Parcel TryCity(Parcels.Parcel p)
			{
				Parcels.Parcel placed = TryPlace(p, _set.wayMargin, _set.plotGap.x, null, 0.8f, 3, 10, false);
				if (placed != null && placed.kind is Kind.TerracedTower or Kind.GlassTower or Kind.MidRise or Kind.Dome)
				{
					LinkSkywalk(placed);
				}
				return placed;
			}

			/// What a city plot is, and its size: towers and domes on the canal side, taller terraced towers and
			/// curved blocks against the wall
			private float _core = 1;

			private (Kind kind, float length, float depth) PickCityPlot(bool canalSide, float bandDepth, float room, float? fixedLength = null)
			{
				for (int tries = 0; tries < 6; tries++)
				{
					// Away from the core the city steps down: mid-rise blocks and gardens take over from towers
					if (_rng.NextDouble() > 0.35 + 0.65 * _core)
					{
						(Kind, float, float) soft = _rng.NextDouble() < 0.65
							? (Kind.MidRise, Range(36, 56), Range(16, 22))
							: (Kind.CityGarden, Range(16, 26), Range(18, 30));
						if (fixedLength.HasValue)
						{
							soft.Item2 = fixedLength.Value;
						}
						if (soft.Item2 <= room && soft.Item3 <= bandDepth - 2)
						{
							return soft;
						}
					}

					double r = _rng.NextDouble();
					(Kind kind, float length, float depth) pick;
					if (canalSide)
					{
						pick = r switch
						{
							< 0.36 => (Kind.Dome, Range(30, 42), 0),
							< 0.58 => (Kind.TerracedTower, Range(22, 28), Range(22, 28)),
							< 0.74 => (Kind.GlassTower, Range(16, 20), Range(16, 20)),
							< 0.9 => (Kind.MidRise, Range(40, 58), Range(16, 22)),
							_ => (Kind.CityGarden, Range(14, 24), Range(16, 28)),
						};
					}
					else
					{
						pick = r switch
						{
							< 0.45 => (Kind.TerracedTower, Range(24, 32), Range(24, 32)),
							< 0.62 => (Kind.GlassTower, Range(16, 22), Range(16, 22)),
							< 0.88 => (Kind.MidRise, Range(40, 64), Range(18, 24)),
							< 0.95 => (Kind.Dome, Range(30, 40), 0),
							_ => (Kind.CityGarden, Range(14, 24), Range(16, 28)),
						};
					}

					if (pick.kind == Kind.Dome)
					{
						pick.depth = pick.length;
					}
					if (fixedLength.HasValue)
					{
						if (pick.kind == Kind.Dome)
						{
							continue;
						}
						pick.length = fixedLength.Value;
					}

					if (pick.length <= room && pick.depth <= bandDepth - 2)
					{
						return pick;
					}
				}

				return room >= 14 ? (Kind.CityGarden, Mathf.Min(room, 20), Mathf.Min(bandDepth - 2, 24)) : (Kind.CityGarden, 0, 0);
			}

			/// The city's own landmarks, placed before its blocks are packed: a civic crescent hall on the wall side of
			/// the main promenade near the station, and a way down to the service tunnels by the station square
			private void CityLandmarks()
			{
				for (int k = 0; k < _land.cities.Count; k++)
				{
					LandUse.City city = _land.cities[k];
					LandUse.Place station = _land.stations.Find(st => st.inCity && st.city == k);
					float at = station?.s ?? city.s;
					// City: a civic crescent hall on the wall side of the main promenade, near the station
					int side = _rng.NextDouble() < 0.5 ? 1 : -1;
					Parcels.Parcel civic = PlaceNear(Kind.Civic, at + Range(-60, 60), side * 155, 58, 32, FacingCanal(side), city.name + " Hall",
						p => CellAt(p.x, p.y).use == Use.City && Mathf.Abs(p.y) > 128, 140, 10);
					if (civic == null)
					{
						PlaceNear(Kind.Civic, at, -side * 155, 50, 28, FacingCanal(-side), city.name + " Hall",
							p => CellAt(p.x, p.y).use == Use.City && Mathf.Abs(p.y) > 128, 160, 10);
					}

					// A way down to the service tunnels, by the station square
					PlaceNear(Kind.TransitEntrance, at + 45, side * 80, 14, 8, 90, city.name + " Underground",
						p => CellAt(p.x, p.y).use == Use.City, 80, 8, false, 1);

				}
			}
		}
	}
}
