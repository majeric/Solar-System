using System.Collections.Generic;
using System.IO;
using FairWeather;
using FairWeather.Generation;

namespace Layout
{
	/// What the shared bakers read that a ring has no planet's layer to make: no drainage, no railways, no corridors and no
	/// special places, so those files are written empty; and its lanes and claims. With StripPlacesBaker's files this gives
	/// the streets, ground edits and cell pack everything they load (docs/shared-builder-plan.md, step 2)
	public static class StripInputsBaker
	{
		/// Write every input; returns a line for the log
		public static string WriteAll(string bodyName, LayoutSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null)
			{
				return "Make the cells and label them first";
			}
			RingStrip space = ((StripGrid)WorldHeightsBaker.Load(bodyName).Grid).Space;
			Networks networks = Networks.FromJson(File.ReadAllText(NetworkNode.JsonPath));
			StripPlaces places = StripPlaces.Plan(cells, shore, space, StripPlaces.StopsOf(space, networks), settings.regions, settings.settlements, settings.landUse);

			WorldRivers rivers = NoRivers(cells, shore, space, settings.rivers);
			WorldRoutes routes = new WorldRoutes(settings.routes, new Route[0], new int[0], new float[0]);
			File.WriteAllBytes(WorldRiversBaker.PathFor(bodyName), rivers.ToBytes());
			File.WriteAllBytes(WorldRoutesBaker.PathFor(bodyName), routes.ToBytes());
			File.WriteAllBytes(WorldCorridorsBaker.PathFor(bodyName), new WorldCorridors(settings.corridors, new Corridor[0], new Node[0]).ToBytes());
			// The special places as the planet's (WorldSpecialPlaces): each place's hero, a relic of the ring's building in a few of its
			// woods and wilds, the oldest trees, the highest ground; no lighthouses, waterfalls, viaducts or follies, which it hasn't
			SpecialPlaceSettings special = settings.specialPlaces;
			special.Lighthouses = 0;
			special.Waterfalls = 0;
			special.GreatViaducts = 0;
			special.LakeFollies = 0;
			special.AncientPerProvince = 1;
			special.Summits = System.Math.Min(special.Summits, 2);
			special.AncientTrees = System.Math.Min(special.AncientTrees, 2);
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldSpecialPlaces specials = WorldSpecialPlaces.Find(cells, shore, rivers, places.Regions, places.Settlements, routes, places.LandUse, WorldCoverBaker.Load(bodyName), special,
				c => AncientSites.Sound(heights.HeightAt, cells.Surface, cells.Seeds[c], shore.Settings.SeaLevel));
			File.WriteAllBytes(WorldSpecialPlacesBaker.PathFor(bodyName), specials.ToBytes());
			WorldClaims spine = StripPlanner.SpineClaims(cells, shore, space, networks, settings.claims);
			WorldLanes lanes = WorldLanes.Lay(cells, shore, places.Climate, places.Settlements, places.LandUse, null, settings.lanes, null, null, settings.claimRules, spine);
			File.WriteAllBytes(WorldLanesBaker.PathFor(bodyName), lanes.ToBytes());
			WorldClaims claims = RingClaims(cells, spine, places, lanes, specials, settings.claims);
			File.WriteAllBytes(WorldClaimsBaker.PathFor(bodyName), claims.ToBytes());
			return $"{bodyName}: empty rivers, routes and corridors; {WorldSpecialPlacesBaker.Summary(specials)}; {claims.Lines.Length} claims with the lanes, in {timer.ElapsedMilliseconds} ms";
		}

		/// The ring's inputs, then the shared bakers from the ground edits to the cell plans, in the planet's order, then the far
		/// ways painted into its ground
		public static string CutPlans(string bodyName, LayoutSettings settings)
		{
			return WriteAll(bodyName, settings) + "\n" + WorldGroundEditsBaker.WorkAndSave(bodyName, settings.groundEdits) + "\n" +
			       WorldStreetsBaker.LayAndSave(bodyName, settings.streets) + "\n" + CellPackBaker.CutAndSave(bodyName) + "\n" + WaySeatsBaker.WorkAndSave(bodyName) + "\n" +
			       StripWorldBaker.PaintWays(bodyName, settings);
		}

		/// No drainage: every cell level at the water, and each lake cell marked with the one water level all the ring's lakes share
		private static WorldRivers NoRivers(WorldCells cells, WorldShore shore, RingStrip space, RiverSettings settings)
		{
			int[] downstream = new int[cells.Count];
			float[] level = new float[cells.Count];
			int[] lake = new int[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				downstream[c] = -1;
				level[c] = cells.Mean[c];
				lake[c] = shore.Kinds[c] == CellKind.Shore ? 0 : -1;
			}
			return new WorldRivers(settings, downstream, level, new float[cells.Count], lake, new[] { space.WaterLevel });
		}

		/// The spine's claims, then what the ring's places take: settled cells whole, the lanes along their edges, and the landmarks' and
		/// relics' spots, as the planet's claims have them (WorldClaims.Gather)
		private static WorldClaims RingClaims(WorldCells cells, WorldClaims spine, StripPlaces places, WorldLanes lanes, WorldSpecialPlaces special, ClaimSettings settings)
		{
			List<LineClaim> lines = new List<LineClaim>(spine.Lines);
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind != EdgeKind.None)
				{
					float width = lanes.WidthOf(edge.kind);
					lines.Add(new LineClaim
					{
						kind = edge.kind switch { EdgeKind.Lane => ClaimKind.Lane, EdgeKind.Hedge => ClaimKind.Hedge, EdgeKind.Wall => ClaimKind.Wall, _ => ClaimKind.Fence },
						points = new[] { lanes.NodeAt(cells, edge.from), lanes.NodeAt(cells, edge.to) }, widths = new[] { width, width }, margin = 0,
					});
				}
			}
			ClaimKind[] whole = (ClaimKind[])spine.WholeCell.Clone();
			float[] usable = (float[])spine.Usable.Clone();
			for (int c = 0; c < cells.Count; c++)
			{
				if (places.Settlements.SettlementOf[c] >= 0)
				{
					whole[c] = ClaimKind.Settlement;
					usable[c] = 0;
				}
			}
			List<SpotClaim> spots = new List<SpotClaim>(spine.Spots);
			foreach (SpecialPlace place in special.Places)
			{
				if (!WorldSpecialPlaces.IsHero(place.kind))
				{
					bool ancient = WorldSpecialPlaces.IsAncient(place.kind);
					spots.Add(new SpotClaim
					{
						kind = ancient ? ClaimKind.AncientSite : ClaimKind.Landmark, centre = cells.Seeds[place.cell], radius = ancient ? settings.AncientRadius : settings.LandmarkRadius,
					});
				}
			}
			return new WorldClaims(settings, lines.ToArray(), spots.ToArray(), whole, usable);
		}
	}
}
