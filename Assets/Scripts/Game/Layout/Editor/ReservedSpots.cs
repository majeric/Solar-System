using System.Collections.Generic;

namespace Layout
{
	/// What holds its own ground whatever the cells say, as claimed spots (Majeric, 2026-10-29: "The item placed should
	/// have a rule for excluding other content"): each lake's real water, which spills past the cells marked as lake, the
	/// space elevator's terrace (its pad stands on it), the railway tunnels' portals, and the settlements' landing pads while those are built at all
	/// (HumbleAbode.OldSystems.Settlements: the world builder has none yet). Asked by the lanes, which route round them,
	/// and the claims, which take them to the streets and the cell plans
	public static class ReservedSpots
	{
		/// Past the elevator's terrace (m)
		private const float ElevatorMargin = 5;

		/// A pad's deck and apron, and what its claim keeps past them (m)
		private const float PadReach = HumbleAbode.LandingPads.Radius + HumbleAbode.LandingPads.Apron + 2;

		public static List<SpotClaim> For(string bodyName)
		{
			List<SpotClaim> spots = new List<SpotClaim>();
			WorldLakes lakes = WorldLakesBaker.Load(bodyName);
			if (lakes != null)
			{
				foreach ((UnityEngine.Vector3 centre, float radius) in lakes.WaterDiscs())
				{
					spots.Add(new SpotClaim { kind = ClaimKind.Lake, centre = centre, radius = radius + WorldClaims.LakeMargin });
				}
			}
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			CelestialBodyShape shape = WorldHeightsBaker.ShapeOf(WorldHeightsBaker.Find(bodyName));
			float radiusOfBase = heights != null ? heights.Grid.Place(0, 0).magnitude : 0;
			if (shape.sites && shape.sites.TryGet(SpaceElevator.SiteName, out PlanetSite site))
			{
				spots.Add(new SpotClaim { kind = ClaimKind.ElevatorSite, centre = site.direction.normalized * radiusOfBase, radius = site.needs.radius + ElevatorMargin });
			}
			WorldCorridors corridors = WorldCorridorsBaker.Load(bodyName);
			WorldRoutes routes = WorldRoutesBaker.Load(bodyName);
			if (corridors != null && routes != null && heights != null)
			{
				foreach (TunnelPortal portal in WorldTunnels.All(corridors, heights, routes.Settings))
				{
					spots.Add(new SpotClaim { kind = ClaimKind.RailPortal, centre = portal.centre, radius = WorldTunnels.ClaimRadius });
				}
			}
			if (HumbleAbode.OldSystems.Settlements)
			{
				HumbleAbode.LandUseMap map = HumbleAbode.LandUseMap.Load();
				HumbleAbode.SettlementPlans plans = HumbleAbode.SettlementPlans.Load();
				foreach (HumbleAbode.PlannedPlace place in plans != null ? plans.places : new List<HumbleAbode.PlannedPlace>())
				{
					HumbleAbode.PadPlan pad = HumbleAbode.SettlementPlans.PadOf(place, map, radiusOfBase);
					if (pad != null)
					{
						spots.Add(new SpotClaim { kind = ClaimKind.LandingPad, centre = pad.up.normalized * radiusOfBase, radius = PadReach });
					}
				}
			}
			return spots;
		}
	}
}
