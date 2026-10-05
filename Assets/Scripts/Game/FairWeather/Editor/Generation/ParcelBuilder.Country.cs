using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	public partial class ParcelNode
	{
		/// Level 4's country layers: farmyards and homesteads, and the places to go: boathouses, summit huts, pavilions, playgrounds and picnic shelters
		private partial class Builder
		{
			// ---- the country

			private void Country()
			{
				foreach (LandUse.Cell cell in _land.cells.Where(c => c.use is Use.Rural or Use.Farmland))
				{
					Kind kind = cell.use == Use.Rural ? Kind.Homestead : Kind.Farmyard;
					int wanted = cell.use == Use.Rural ? _rng.Next(_set.homesteadsPerCell.x, _set.homesteadsPerCell.y + 1) : 1;
					Vector2 size = kind == Kind.Homestead ? new Vector2(34, 28) : new Vector2(46, 36);
					string name = kind == Kind.Farmyard ? cell.name.Replace(" Farms", "").Replace(" Fields", "").Replace(" Orchards", "").Replace(" Acres", "") + " Farm" : null;
					List<Vector2> placed = new List<Vector2>();

					// Beside the lanes and tracks through the cell, facing them
					List<(Vector2 at, Vector2 dir, float half)> spots = new List<(Vector2 at, Vector2 dir, float half)>();
					foreach (Networks.Route route in _net.routes.Where(r => r.kind is Networks.Kind.Lane or Networks.Kind.Track))
					{
						for (int k = 1; k < route.points.Count; k += 3)
						{
							Vector3 p = route.points[k];
							if (_cells.Nearest(p.x, p.y) != cell.id)
							{
								continue;
							}
							Vector3 q = route.points[k - 1];
							Vector2 dir = new Vector2(RingSpace.Delta(q.x, p.x), p.y - q.y).normalized;
							spots.Add((new Vector2(p.x, p.y), dir, route.width / 2));
						}
					}

					foreach ((Vector2 at, Vector2 dir, float half) in spots.OrderBy(_ => _rng.Next()))
					{
						if (placed.Count >= wanted)
						{
							break;
						}
						if (placed.Any(p => RingSpace.Distance(p.x, p.y, at.x, at.y) < _set.homesteadSpacing))
						{
							continue;
						}
						int sideOf = Chance(0.5f) ? 1 : -1;
						Vector2 across = new Vector2(-dir.y, dir.x) * sideOf;
						Vector2 centre = at + across * (half + 8 + size.y / 2);
						float yaw = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (sideOf > 0 ? 180 : 0);
						Parcels.Parcel plot = TryPlace(Plot(kind, centre.x, centre.y, size.x, size.y, yaw), 2, 6, name, 0.85f, 2);
						if (plot != null)
						{
							placed.Add(at);
						}
					}

					// No lane through it: by the canal path, facing it
					if (placed.Count == 0)
					{
						float side = Mathf.Sign(cell.a);
						Parcels.Parcel plot = Plot(kind, cell.s, side * (RingSpace.PathOuter + 10 + size.y / 2), size.x, size.y, side > 0 ? 180 : 0);
						TryPlace(plot, 2, 6, name, 0.85f, 2);
					}
				}
			}

			// ---- recreation

			private void Recreation()
			{
				// A boathouse on each lake, on the shore nearest the canal, facing the water
				for (int k = 0; k < _land.lakes.Count; k++)
				{
					LandUse.Place lake = _land.lakes[k];
					foreach (float turn in new[] { 0f, 40f, -40f, 80f, -80f, 180f })
					{
						float angle = (Mathf.Sign(-lake.a) * 90 + turn) * Mathf.Deg2Rad;
						float ds = Mathf.Cos(angle);
						float da = Mathf.Sin(angle);
						float r = TerrainShape.Shore(lake, ds, da, k);
						float yaw = angle * Mathf.Rad2Deg + 90;   // front towards the lake's centre
						Parcels.Parcel boathouse = Plot(Kind.Boathouse, lake.s + ds * (r * lake.stretch + 6), lake.a + da * (r + 6), 12, 9, yaw);
						if (TryPlace(boathouse, 0.5f, 3, lake.name + " Boathouse", 1, 1, record: false) != null)
						{
							break;
						}
					}

					if (!_out.parcels.Exists(p => p.name == lake.name + " Boathouse"))
					{
						_out.failed.Add(new Vector3(lake.s, lake.a, (int)Kind.Boathouse));
					}
				}

				// A hut near each summit, where its path ends
				foreach (LandUse.Place peak in _land.peaks)
				{
					Networks.Route path = _net.routes.Find(r => r.kind == Networks.Kind.Path && r.name == peak.name + " Path");
					Vector3 end = path != null ? path.points[Mathf.Max(0, path.points.Count - 4)] : new Vector3(peak.s, peak.a * 0.9f, 0);
					Parcels.Parcel hut = Plot(Kind.SummitHut, end.x, end.y + Mathf.Sign(peak.a) * -8, 9, 7, 0);
					if (!Free(hut, 0.5f, 2, 35))
					{
						hut = Plot(Kind.SummitHut, end.x + 10, end.y, 9, 7, 0);
					}
					Place(hut, peak.name + " Hut");
				}

				// Pavilions and playgrounds beside the park circuits, picnic shelters on the weekend woods' trails
				foreach (LandUse.Cell cell in _land.cells.Where(c => c.use == Use.Parkland || c.weekendWoods))
				{
					List<Vector3> loop = _net.routes.Where(r => r.kind == Networks.Kind.Path && r.cell == cell.id).SelectMany(r => r.points).ToList();
					if (loop.Count == 0)
					{
						continue;
					}
					Kind[] kinds = cell.use == Use.Parkland ? new[] { Kind.Pavilion, Kind.Playground } : new[] { Kind.PicnicShelter };
					foreach (Kind kind in kinds)
					{
						Vector2 size = kind switch { Kind.Pavilion => new Vector2(12, 12), Kind.Playground => new Vector2(22, 18), _ => new Vector2(8, 8) };
						bool placedOne = false;
						foreach (Vector3 p in loop.OrderBy(_ => _rng.Next()).Take(12))
						{
							Vector2 toCentre = new Vector2(RingSpace.Delta(p.x, cell.s), cell.a - p.y).normalized;
							Vector2 centre = new Vector2(p.x, p.y) + toCentre * (_ways.pathWidth / 2 + 3 + size.y / 2);
							float yaw = Mathf.Atan2(toCentre.y, toCentre.x) * Mathf.Rad2Deg - 90 + 180;
							if (TryPlace(Plot(kind, centre.x, centre.y, size.x, size.y, yaw), 1, 4, null, 1, 1, record: false) != null)
							{
								placedOne = true;
								break;
							}
						}

						if (!placedOne)
						{
							_out.failed.Add(new Vector3(cell.s, cell.a, (int)kind));
						}
					}
				}
			}
		}
	}
}
