using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// A tram stop, read from the ring's networks
	public readonly struct StripStop
	{
		public readonly string Name;
		public readonly float S;
		public readonly bool Central;

		public StripStop(string name, float s, bool central)
		{
			Name = name;
			S = s;
			Central = central;
		}
	}

	/// What the ring's cells hold: its regions, exhibits, climate, settlements and land use (Majeric, 2026-11-01: 8 regions,
	/// settlements of 16, 6 and 2 cells, no new tram halts). The planet sites its places by the ground and grows regions
	/// from seats; here the tram and the builders have already decided, so these are read from them. Each layer gives the
	/// same data the planet's does
	public class StripPlaces
	{
		public const int CityCells = 16, TownCells = 6, VillageCells = 2, Villages = 12;

		/// How far apart villages keep from each other, and from a town or city's stop (m along the ring)
		private const float VillageGap = 330, StopGap = 260;

		/// Villages stand between the walkway and the wall (m from the spine)
		private const float VillageNear = 70, VillageFar = 170;

		/// Where a stop's place is centred across the bank (m from the spine), clear of the bridges
		private const float PlaceAcross = 90;

		/// How many cells out a place's worked land reaches, by its size
		private const int CityReach = 3, TownReach = 2, VillageReach = 1;

		public RingStrip Space;
		public StripStop[] Stops;
		public float[] S, Across;

		/// Each cell's exhibit span (StripExhibits.Spans), or -1
		public int[] Span;

		public WorldClimate Climate;
		public WorldRegions Regions;
		public WorldSettlements Settlements;
		public WorldLandUse LandUse;

		/// The stops in order round the ring
		public static StripStop[] StopsOf(RingStrip space, Networks networks)
		{
			List<StripStop> stops = new List<StripStop>();
			foreach (Networks.Route route in networks.routes)
			{
				if (route.kind == Networks.Kind.StationDeck)
				{
					float middle = space.Wrap(route.points[route.points.Count / 2].x);
					bool central = route.name.EndsWith(" Central");
					stops.Add(new StripStop(route.name.Replace(" Central", "").Replace(" Halt", ""), middle, central));
				}
			}
			stops.Sort((a, b) => a.S.CompareTo(b.S));
			return stops.ToArray();
		}

		public static StripPlaces Plan(WorldCells cells, WorldShore shore, RingStrip space, StripStop[] stops, RegionSettings regions, SettlementSettings settlements, LandUseSettings landUse)
		{
			StripPlaces places = new StripPlaces { Space = space, Stops = stops };
			places.Chart(cells);
			places.Exhibits(cells, shore);
			places.WorkClimate(cells);
			places.Grow(cells, shore, regions);
			places.Settle(cells, shore, settlements);
			places.Work(cells, shore, landUse);
			return places;
		}

		private void Chart(WorldCells cells)
		{
			S = new float[cells.Count];
			Across = new float[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				Vector3 chart = Space.FromLocal(cells.Seeds[c]);
				S[c] = chart.x;
				Across[c] = chart.y;
			}
		}

		/// Land and lake shore cells take the span they stand in; the river's row and the caps have none
		private void Exhibits(WorldCells cells, WorldShore shore)
		{
			Span = new int[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				Span[c] = WorldRegions.IsLand(shore, c) ? StripExhibits.SpanAt(S[c], Across[c]) : -1;
			}
		}

		/// Each cell's climate from its exhibit, so the cover and woods read it as they read a planet's
		private void WorkClimate(WorldCells cells)
		{
			HumbleAbode.ClimateBand[] bands = new HumbleAbode.ClimateBand[cells.Count];
			float[] wetness = new float[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				ExhibitKind kind = StripExhibits.Of(Span[c] >= 0 ? StripExhibits.Spans[Span[c]].Exhibit : Exhibit.Meadow);
				bands[c] = kind.Band;
				wetness[c] = kind.Wetness;
			}
			Climate = new WorldClimate(bands, wetness, new float[cells.Count], new float[cells.Count]);
		}

		/// One region to a stop, parted halfway to the next, seated at the land cell nearest the stop. The river's row and the
		/// caps are nobody's
		private void Grow(WorldCells cells, WorldShore shore, RegionSettings settings)
		{
			int[] region = new int[cells.Count];
			int[] seats = new int[Stops.Length];
			float[] nearest = new float[Stops.Length];
			for (int r = 0; r < nearest.Length; r++)
			{
				nearest[r] = float.PositiveInfinity;
			}
			for (int c = 0; c < cells.Count; c++)
			{
				if (!WorldRegions.IsLand(shore, c))
				{
					region[c] = WorldRegions.OpenSea;
					continue;
				}
				int stop = NearestStop(S[c]);
				region[c] = stop;
				float distance = Mathf.Abs(Space.Delta(Stops[stop].S, S[c])) + Mathf.Abs(Mathf.Abs(Across[c]) - PlaceAcross);
				if (shore.Kinds[c] == CellKind.Land && distance < nearest[stop])
				{
					nearest[stop] = distance;
					seats[stop] = c;
				}
			}
			Regions = new WorldRegions(settings, region, seats);
		}

		private int NearestStop(float s)
		{
			int best = 0;
			for (int k = 1; k < Stops.Length; k++)
			{
				if (Mathf.Abs(Space.Delta(Stops[k].S, s)) < Mathf.Abs(Space.Delta(Stops[best].S, s)))
				{
					best = k;
				}
			}
			return best;
		}

		/// A city or town round each stop, on both banks, because each stop's stairs and bridges land on both; then villages
		/// out in the country, well apart and reached on foot from the stops
		private void Settle(WorldCells cells, WorldShore shore, SettlementSettings settings)
		{
			settings.VillageCells = VillageCells;
			int[] taken = new int[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				taken[c] = -1;
			}
			List<Settlement> found = new List<Settlement>();
			for (int k = 0; k < Stops.Length; k++)
			{
				StripStop stop = Stops[k];
				found.Add(Found(cells, shore, taken, found.Count, stop.Central ? SettlementKind.City : SettlementKind.Town, k, stop.Central ? CityCells : TownCells, stop.S));
			}

			List<int> order = new List<int>();
			for (int c = 0; c < cells.Count; c++)
			{
				order.Add(c);
			}
			order.Sort((a, b) => Hash(cells.Settings.Seed, a).CompareTo(Hash(cells.Settings.Seed, b)));
			List<float> villages = new List<float>();
			foreach (int c in order)
			{
				if (villages.Count >= Villages || !VillageSite(shore, c, taken, villages))
				{
					continue;
				}
				List<int> own = new List<int> { c };
				taken[c] = found.Count;
				int next = VillageNeighbour(cells, shore, taken, c);
				if (next >= 0)
				{
					taken[next] = found.Count;
					own.Add(next);
				}
				found.Add(new Settlement { kind = SettlementKind.Village, province = Regions.Region[c], centre = c, cells = own.ToArray() });
				villages.Add(S[c]);
			}

			Settlements = new WorldSettlements(settings, found.ToArray(), cells.Count);
			foreach (Settlement place in found)
			{
				foreach (int c in place.cells)
				{
					Settlements.Ring[c] = c == place.centre ? 0 : Mathf.Max(1, Mathf.RoundToInt(PlaceDistance(c, S[place.centre], 0) / cells.Settings.Size));
				}
			}
		}

		/// The nearest free land cells to a stop, on either bank
		private Settlement Found(WorldCells cells, WorldShore shore, int[] taken, int id, SettlementKind kind, int province, int size, float stop)
		{
			List<int> free = new List<int>();
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] == CellKind.Land && taken[c] < 0 && WorldLandUse.Slope(cells, c) < 20)
				{
					free.Add(c);
				}
			}
			free.Sort((a, b) => PlaceDistance(a, stop, PlaceAcross).CompareTo(PlaceDistance(b, stop, PlaceAcross)));
			int[] own = free.GetRange(0, Mathf.Min(size, free.Count)).ToArray();
			foreach (int c in own)
			{
				taken[c] = id;
			}
			return new Settlement { kind = kind, province = province, centre = own[0], cells = own };
		}

		private float PlaceDistance(int cell, float s, float across)
		{
			float along = Space.Delta(s, S[cell]);
			float beyond = Mathf.Abs(Across[cell]) - across;
			return Mathf.Sqrt(along * along + beyond * beyond);
		}

		private bool VillageSite(WorldShore shore, int c, int[] taken, List<float> villages)
		{
			if (shore.Kinds[c] != CellKind.Land || taken[c] >= 0 || Span[c] < 0 || Mathf.Abs(Across[c]) < VillageNear || Mathf.Abs(Across[c]) > VillageFar)
			{
				return false;
			}
			Exhibit exhibit = StripExhibits.Spans[Span[c]].Exhibit;
			if (exhibit == Exhibit.GardenTerraces || exhibit == Exhibit.LakeShore || exhibit == Exhibit.AlpineGarden)
			{
				return false;
			}
			foreach (StripStop stop in Stops)
			{
				if (Mathf.Abs(Space.Delta(stop.S, S[c])) < StopGap)
				{
					return false;
				}
			}
			foreach (float s in villages)
			{
				if (Mathf.Abs(Space.Delta(s, S[c])) < VillageGap)
				{
					return false;
				}
			}
			return true;
		}

		private int VillageNeighbour(WorldCells cells, WorldShore shore, int[] taken, int cell)
		{
			for (int k = 0; k < cells.CornerCount(cell); k++)
			{
				int next = cells.Neighbour(cell, k);
				if (shore.Kinds[next] == CellKind.Land && taken[next] < 0 && Span[next] == Span[cell])
				{
					return next;
				}
			}
			return -1;
		}

		private static float Hash(int seed, int cell) => Mathf.Repeat(Mathf.Sin(cell * 12.9898f + seed * 78.233f) * 43758.5453f, 1);

		/// Land use by the exhibit and the nearest place: worked land in rings of cells round each place, as many as the place
		/// is big, across its own bank only (the bridges are the only crossings), and the exhibit filling the rest. A wood stays
		/// a wood right up to a place, kept as coppice there, and only the steepest ground is rock
		private void Work(WorldCells cells, WorldShore shore, LandUseSettings settings)
		{
			int count = cells.Count;
			int[] from = new int[count];
			int[] hops = new int[count];
			float[] reach = new float[count];
			Queue<int> queue = new Queue<int>();
			for (int c = 0; c < count; c++)
			{
				from[c] = Settlements.SettlementOf[c];
				hops[c] = from[c] >= 0 ? 0 : -1;
				reach[c] = from[c] >= 0 ? 0 : float.PositiveInfinity;
				if (from[c] >= 0)
				{
					queue.Enqueue(c);
				}
			}
			while (queue.Count > 0)
			{
				int c = queue.Dequeue();
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					if (shore.Kinds[next] == CellKind.Land && hops[next] < 0)
					{
						hops[next] = hops[c] + 1;
						from[next] = from[c];
						reach[next] = hops[next] / (float)ReachOf(from[next]);
						queue.Enqueue(next);
					}
				}
			}

			LandUse[] uses = new LandUse[count];
			for (int c = 0; c < count; c++)
			{
				uses[c] = UseOf(cells, shore, c, hops[c], reach[c], settings);
			}
			// (energy gardens on the worked land, as on the planet: no railway on the ring, and its water its shore)
			int[] lake = new int[count], none = new int[count];
			for (int c = 0; c < count; c++)
			{
				lake[c] = shore.Kinds[c] == CellKind.Land ? -1 : 0;
				none[c] = -1;
			}
			WorldRivers water = new WorldRivers(default, none, (float[])cells.Mean.Clone(), new float[count], lake, new[] { 0f });
			EnergyGardens.Place(uses, reach, from, cells, Climate, water, Settlements, new WorldRoutes(default, new Route[0], new int[0], new float[0]));
			// (the farms spaced out with meadows between them, as on the planet)
			WorldLandUse.SpaceOut(uses, cells, settings.Seed);
			LandUse = new WorldLandUse(settings, uses, from, reach);
		}

		private int ReachOf(int place)
		{
			return Settlements.Places[place].kind switch
			{
				SettlementKind.City => CityReach,
				SettlementKind.Town => TownReach,
				_ => VillageReach,
			};
		}

		private LandUse UseOf(WorldCells cells, WorldShore shore, int c, int hops, float reach, LandUseSettings settings)
		{
			if (Settlements.SettlementOf[c] >= 0)
			{
				return Layout.LandUse.Settlement;
			}
			if (shore.Kinds[c] == CellKind.Shore)
			{
				return Layout.LandUse.Lake;
			}
			if (shore.Kinds[c] != CellKind.Land || Span[c] < 0)
			{
				return Layout.LandUse.Sea;
			}
			float slope = WorldLandUse.Slope(cells, c);
			if (slope >= settings.RockSlope)
			{
				return Layout.LandUse.Rock;
			}
			ExhibitKind kind = StripExhibits.Of(StripExhibits.Spans[Span[c]].Exhibit);
			switch (kind.Work)
			{
				case ExhibitWork.Gardened:
				case ExhibitWork.Farmed:
					return kind.Worked;
				case ExhibitWork.Wooded:
					return Layout.LandUse.Woodland;
				default:
					return reach <= 1 ? kind.Worked : slope >= settings.PastureSlope ? Layout.LandUse.Woodland : Layout.LandUse.Wild;
			}
		}
	}
}
