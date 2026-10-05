using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class ParcelNode
	{
		/// Level 4's place layers: the spaceports' hangars and terminals, a landmark or so per district, and the machine beneath's hatches and vents
		private partial class Builder
		{
			// ---- spaceports

			private void Spaceports()
			{
				foreach (LandUse.Place port in _land.spaceports)
				{
					float side = Mathf.Sign(port.a);
					bool hangarDone = false;
					List<(Vector2 dir, float gap)> candidates = new List<(Vector2 dir, float gap)>();
					foreach (float gap in new[] { 8f, 16f, 26f })
					{
						for (int angle = 0; angle < 360; angle += 30)
						{
							candidates.Add((new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad) * side), gap));
						}
					}

					foreach ((Vector2 dir, float gap) in candidates)
					{
						Vector2 centre = new Vector2(port.s, port.a) + dir * (port.radius + gap + 12);
						float yaw = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg - 90;   // its front (doors) facing the pad
						Parcels.Parcel hangar = Plot(Kind.Hangar, centre.x, centre.y, 34, 24, yaw);
						if (TryPlace(hangar, 1, 4, port.name + " Hangar", 0.9f, 2, 8, false) == null)
						{
							continue;
						}

						hangarDone = true;
						Vector2 sideways = new Vector2(-dir.y, dir.x);
						Vector2 next = centre + sideways * (17 + 6 + 10);
						Kind kind = port.inCity ? Kind.Terminal : Kind.Depot;
						Vector2 size = port.inCity ? new Vector2(30, 20) : new Vector2(20, 16);
						if (TryPlace(Plot(kind, next.x, next.y, size.x, size.y, yaw), 1, 4, port.name + (port.inCity ? " Terminal" : ""), 0.9f, 2, 8, false) == null)
						{
							next = centre - sideways * (17 + 6 + 10);
							TryPlace(Plot(kind, next.x, next.y, size.x, size.y, yaw), 1, 4, port.name + (port.inCity ? " Terminal" : ""), 0.9f, 2, 8);
						}

						break;
					}

					if (!hangarDone)
					{
						Debug.LogWarning($"Fair Weather parcels: no room for {port.name}'s hangar");
						_out.failed.Add(new Vector3(port.s, port.a, (int)Kind.Hangar));
					}
				}
			}

			private void Landmarks()
			{
				for (int k = 0; k < _land.cities.Count; k++)
				{

					// Residential: a school with its sports field, in the suburbs
					LandUse.Cell suburb = _land.cells.Where(c => c.city == k && c.use == Use.Suburb).OrderBy(_ => _rng.Next()).FirstOrDefault();
					if (suburb != null)
					{
						Parcels.Parcel school = PlaceNear(Kind.School, suburb.s, suburb.a, 44, 30, FacingCanal(suburb.a), suburb.name + " School",
							p => CellAt(p.x, p.y).use == Use.Suburb, 110, 8);
						if (school != null)
						{
							PlaceNear(Kind.SportsField, school.s + 45, school.a, 56, 34, 0, suburb.name + " Field",
								p => CellAt(p.x, p.y).use is Use.Suburb or Use.Parkland, 90, 6);
						}
					}

					// Farms: a greenhouse complex and research station on one of the town's farms
					LandUse.Cell farm = _land.cells.Where(c => c.city == k && c.use == Use.Farmland).OrderBy(_ => _rng.Next()).FirstOrDefault();
					if (farm != null)
					{
						PlaceNear(Kind.GreenhouseComplex, farm.s, farm.a, 50, 38, FacingCanal(farm.a),
							farm.name.Replace(" Farms", "").Replace(" Fields", "").Replace(" Acres", "").Replace(" Orchards", "") + " Research Station",
							p => CellAt(p.x, p.y).use == Use.Farmland, 110, 8);
					}
				}

				// Parks: a sculpture in each, a sports field in some
				foreach (LandUse.Cell park in _land.cells.Where(c => c.use == Use.Parkland))
				{
					PlaceNear(Kind.Sculpture, park.s, park.a, 10, 10, (float)_rng.NextDouble() * 360, null, p => _cells.Nearest(p.x, p.y) == park.id, 70, 12, true);
					if (_rng.NextDouble() < 0.4)
					{
						PlaceNear(Kind.SportsField, park.s + 30, park.a, 56, 34, 0, park.name + " Field", p => _cells.Nearest(p.x, p.y) == park.id, 90, 6);
					}
				}

				// Forests: a lookout tower in some of the deep woods, on their highest ground
				List<LandUse.Cell> deep = _land.cells.Where(c => c.use == Use.Forest && !c.weekendWoods).ToList();
				for (int i = 0; i < deep.Count; i += 3)
				{
					LandUse.Cell cell = deep[i];
					Vector2 best = new Vector2(cell.s, cell.a);
					float bestH = float.MinValue;
					for (int t = 0; t < 40; t++)
					{
						Vector2 p = new Vector2(RingSpace.Wrap(cell.s + Range(-90, 90)), Mathf.Clamp(cell.a + Range(-60, 60), -185, 185));
						if (_cells.Nearest(p.x, p.y) != cell.id || Mathf.Abs(p.y) < 60)
						{
							continue;
						}

						float h = _height.Sample(p.x, p.y);
						if (h > bestH && _slope.Sample(p.x, p.y) < 18)
						{
							bestH = h;
							best = p;
						}
					}

					PlaceNear(Kind.Lookout, best.x, best.y, 8, 8, 0, cell.name + " Lookout", null, 30, 20);
				}

				// Mountains: an observatory on the first massif's summit, a lookout on the others
				for (int m = 0; m < _land.peaks.Count; m++)
				{
					LandUse.Place peak = _land.peaks[m];
					Kind kind = m == 0 ? Kind.Observatory : Kind.Lookout;
					PlaceNear(kind, peak.s, peak.a - Mathf.Sign(peak.a) * 12, m == 0 ? 16 : 8, m == 0 ? 16 : 8, 0,
						peak.name + (m == 0 ? " Observatory" : " Lookout"), null, 60, 75, m == 0, 0.5f);
				}
			}

			// ---- the machine beneath: now and then, the engineering that keeps the world alive shows through

			private void Machinery()
			{
				foreach (LandUse.Cell cell in _land.cells)
				{
					Random rng = new Random(_context.Seed("Parcels.Plots", "machine" + cell.id));
					bool In(Vector2 p) => _cells.Nearest(p.x, p.y) == cell.id;
					double roll = rng.NextDouble();
					switch (cell.use)
					{
						case Use.Parkland or Use.Farmland or Use.Rural when roll < _set.hatchChance:
							PlaceNear(Kind.Hatch, cell.s + Range(-40, 40), cell.a, 4, 4, 0, null, In, 60, 10, true, 1);
							break;
						case Use.Forest when !cell.weekendWoods && roll < _set.processorChance:
							PlaceNear(Kind.Processor, cell.s, cell.a, 16, 16, 0, cell.name + " Air Plant", In, 80, 12, true);
							break;
						case Use.Forest or Use.Rural when roll < _set.processorChance + _set.ventChance:
						{
							float side = Mathf.Sign(cell.a);
							PlaceNear(Kind.Vent, cell.s, side * 186, 26, 8, FacingCanal(side), null, p => In(p) && Mathf.Abs(p.y) > 180, 80);
							break;
						}
						case Use.Forest or Use.Mountain when roll > 1 - _set.pylonChance:
						{
							float side = Mathf.Sign(cell.a);
							PlaceNear(Kind.Pylon, cell.s, side * 184, 10, 12, FacingCanal(side), null, p => In(p) && Mathf.Abs(p.y) > 178, 80, 25);
							break;
						}
					}

					if (cell.use is Use.Rural or Use.Forest or Use.Mountain or Use.Lake && rng.NextDouble() < _set.monitorChance)
					{
						PlaceNear(Kind.Monitor, cell.s + Range(-50, 50), cell.a, 5, 5, 0, null, In, 70, 16, false, 1);
					}
				}
			}
		}
	}
}
