using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class NetworkNode
	{
		/// Level 3's transit layers: the monorail down the canal, a station deck and bridges at each stop, the landing pads on the stations' roofs, the footbridges between the arches
		private partial class Builder
		{
			// ---- the monorail and its stations

			private void Monorail()
			{
				List<Vector3> points = new List<Vector3>();
				for (float s = 0f; s < RingSpace.Circumference - 1; s += 10)
				{
					points.Add(new Vector3(s, 0, Networks.MonorailHeight));
				}
				AddElevated(Kind.Monorail, "The Monorail", 3, points, true);

				// Arches every so often, except where a station deck carries the track
				for (float s = _set.archSpacing / 2; s < RingSpace.Circumference - _set.archSpacing / 2; s += _set.archSpacing)
				{
					bool station = _land.stations.Any(st => Mathf.Abs(RingSpace.Delta(st.s, s)) < DeckLength(st) / 2 + 6);
					if (!station)
					{
						_net.arches.Add(s);
					}
				}
			}

			/// The landing pads on the stations' roofs: a round deck over the platform, and stairs up to it from each
			/// end of the platform, one either side of the monorail
			private void Pads()
			{
				foreach (LandUse.Place port in _land.spaceports)
				{
					AddElevated(Kind.PadDeck, port.name, port.radius * 2, new[]
					{
						new Vector3(port.s, port.a, port.height),
						new Vector3(port.s, port.a, port.height),
					});
					float rise = port.height - Networks.PlatformHeight;
					float run = rise * 1.6f;
					// The stairs start just outside the deck's edge, through a gap in its rim (they used to start 3 m in, and
				// at their slope cut down through the deck and the rim)
				float inset = port.radius + 0.1f;
					foreach ((int end, int side) in new[] { (1, 1), (-1, -1) })
					{
						float a = side * (_set.deckWidth / 2 - 2.5f);
						float top = RingSpace.Wrap(port.s + end * Mathf.Sqrt(Mathf.Max(0, inset * inset - a * a)));
						Networks.Route stairs = AddElevated(Kind.Skywalk, port.name + " Stairs", _set.stairWidth, new[]
						{
							new Vector3(top, a, port.height),
							new Vector3(RingSpace.Wrap(top + end * run), a, Networks.PlatformHeight),
						});
						stairs.stairs = true;
					}
				}
			}

			/// A deck over the canal at each stop, and a bridge up to it from each bank: a ramp along the bank rising
			/// 1 in 12, turning at the top to cross the promenade onto the deck. North ramps climb with the ring,
			/// south ramps against it, so the two landings meet across the water in one straight crossing.
			private void Stations()
			{
				foreach (LandUse.Place station in _land.stations)
				{
					float half = DeckLength(station) / 2;
					// Points every few metres, so the deck follows the ring's curve (and its facets) at platform height
					// rather than spanning it straight, which would bulge a metre up into the trains at its middle
					List<Vector3> deck = new List<Vector3>();
					for (float d = -half; d <= half + 0.01f; d += 5)
					{
						deck.Add(new Vector3(station.s + d, 0, Networks.PlatformHeight));
					}
					AddElevated(Kind.StationDeck, station.name, _set.deckWidth, deck);

					foreach (int side in new[] { 1, -1 })
					{
						float a = side * _set.rampA;
						float top = station.s - side * 20;
						float foot0 = Mathf.Max(0, Ground(top - side * 170, a));
						float run = (Networks.PlatformHeight - foot0) * _set.rampRun;
						float foot = top - side * run;
						List<Vector3> points = new List<Vector3>();
						int steps = Mathf.CeilToInt(run / 6);
						for (int k = 0; k <= steps; k++)
						{
							float t = (float)k / steps;
							points.Add(new Vector3(Mathf.Lerp(foot, top, t), a, Mathf.Lerp(Ground(foot, a), Networks.PlatformHeight, t)));
						}

						points.Add(new Vector3(station.s, a, Networks.PlatformHeight));
						points.Add(new Vector3(station.s, side * _set.deckWidth / 2, Networks.PlatformHeight));
						AddElevated(Kind.StationBridge, $"{station.name} {(side > 0 ? "North" : "South")} Bridge", _set.rampWidth, points);
						_rampFeet.Add((side, Mathf.Min(foot, foot + side * 60), Mathf.Max(foot, foot + side * 60)));

						// Stairs straight down from the bridge's top, the other way along the bank from the ramp: the ramp
						// is a 1 in 12 walk of well over a hundred metres, the stairs a quick way down, as steep as the
						// pads' stairs. Their foot joins the nearest path (JoinFeet)
						// Its top against the side of the bridge's crossing, 2 m in from the corner, where a gap opens in the
						// crossing's railing for it (FairWeatherStructures.LinkGaps)
						float stairTop = RingSpace.Wrap(station.s + side * (_set.rampWidth / 2 - 0.1f));
						float stairA = a - side * 2.5f;
						float stairRun = (Networks.PlatformHeight - Mathf.Max(0, Ground(stairTop + side * 24, stairA))) * 1.6f;
						Networks.Route flight = AddElevated(Kind.Skywalk, $"{station.name} {(side > 0 ? "North" : "South")} Stairs", _set.stairWidth, new[]
						{
							new Vector3(stairTop, stairA, Networks.PlatformHeight),
							new Vector3(RingSpace.Wrap(stairTop + side * stairRun), stairA, Ground(stairTop + side * stairRun, stairA)),
						});
						flight.stairs = true;
					}
				}
			}

			/// Low arched crossings between the monorail's arches: every block or two in a city, rarer in the suburbs
			/// and seldom in the country
			private void Footbridges()
			{
				float Spacing(float s)
				{
					Use[] uses = new[] { UseAt(s, 70), UseAt(s, -70) };
					if (uses.Contains(Use.City))
					{
						return _set.footbridgeCity;
					}
					if (uses.Contains(Use.Suburb))
					{
						return _set.footbridgeSuburb;
					}
					if (uses.Any(u => u is Use.Parkland or Use.Rural or Use.Farmland))
					{
						return _set.footbridgeCountry;
					}
					return _set.footbridgeWild;
				}

				float s = Spacing(0) / 2;
				while (s < RingSpace.Circumference - Spacing(s) * 0.5f)
				{
					// Midway between two arches, clear of the stations' decks and bridges
					float k = Mathf.Round((s - _set.archSpacing) / _set.archSpacing);
					float at = (k + 1) * _set.archSpacing;
					if (!_land.stations.Any(st => Mathf.Abs(RingSpace.Delta(st.s, at)) < DeckLength(st) / 2 + 40))
					{
						List<Vector3> points = new List<Vector3>();
						for (float a = -30f; a <= 30.01f; a += 3)
						{
							float t = a / 30;
							points.Add(new Vector3(at, a, 0.2f + 4.3f * (1 - t * t)));
						}

						AddElevated(Kind.Footbridge, CellAt(at, 60).name + " Bridge", _set.footbridgeWidth, points);
					}

					s += Spacing(s);
				}
			}
		}
	}
}
