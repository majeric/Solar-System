using UnityEngine;

namespace Layout
{
	/// The ground's own say on what people built or put there (Majeric, 2026-11-22: "Anything on a steep slope should be removed
	/// and anything built under a sea or lake", "specifically anything man-made or man-placed. plants can and doo frequently grow
	/// on slopes"): buildings, props and borders keep off ground steeper than their limit and off ground at or under the water.
	/// Plants, trees and rocks aren't asked (the woods keep their own 45 degrees, WoodStands), nor are ways or a railway's
	/// structures, which are engineered for the ground they cross. ClaimRules.Allows asks this once the claims have had their
	/// say, so every placer that asks the claims asks the ground too; houses on their plots ask it themselves (TownPlanner).
	/// The lakes' water is a claim already (ReservedSpots); this adds the sea, and the ponds too small to be claimed with it
	/// wherever they lie under it
	public static class GroundSay
	{
		/// The steepest natural ground (degrees) a building or a prop stands on, and a hedge, wall or fence runs over
		public const float SteepestBuilt = 20, SteepestBorder = 30;

		/// How far over the water the ground under anything made must be (m)
		public const float OverWater = 0.5f;

		/// What is asked: the occupants people make or place
		public const Occupant Made = Occupant.Building | Occupant.Prop | Occupant.Border;

		/// The water's level in the heights' terms: a planet's sea is their zero, the ring's water its strip's
		public static float WaterLevel(ISurface surface) => surface == SphereSurface.Instance ? 0 : FairWeather.GroundSpace.Ring.WaterLevel;

		/// Whether the natural ground at a point of a cell (in its frame) will take this occupant: always, for what grows or lies there
		public static bool Holds(CellPlan plan, Vector2 local, Occupant who)
		{
			if ((who & Made) == 0)
			{
				return true;
			}
			WorldHeights heights = FarmPlanner.HeightsFor(plan.surface);
			Vector3 point = plan.ToWorld(local);
			float height = heights.HeightAt(point, out int triangle, out Vector3 _);
			if (float.IsNaN(height))
			{
				return true;
			}
			if (height <= WaterLevel(plan.surface) + OverWater)
			{
				return false;
			}
			float steepest = (who & (Occupant.Building | Occupant.Prop)) != 0 ? SteepestBuilt : SteepestBorder;
			return Slope(heights, triangle, plan.surface.Up(point)) <= steepest;
		}

		/// The same for a rectangle (a house's footprint): its middle and its four corners
		public static bool Holds(CellPlan plan, Vector2 centre, Vector2 along, float halfAlong, float halfAcross, Occupant who)
		{
			Vector2 across = new Vector2(-along.y, along.x);
			return Holds(plan, centre, who) && Holds(plan, centre + along * halfAlong + across * halfAcross, who) && Holds(plan, centre + along * halfAlong - across * halfAcross, who) &&
			       Holds(plan, centre - along * halfAlong + across * halfAcross, who) && Holds(plan, centre - along * halfAlong - across * halfAcross, who);
		}

		/// How steep one of the ground's facets is (degrees from level): the ground is those facets, as it is drawn
		public static float Slope(WorldHeights heights, int triangle, Vector3 up)
		{
			heights.Grid.Corners(triangle, out int a, out int b, out int c);
			Vector3 at = heights.Position(a);
			Vector3 normal = Vector3.Cross(heights.Position(b) - at, heights.Position(c) - at).normalized;
			return Mathf.Acos(Mathf.Clamp01(Mathf.Abs(Vector3.Dot(normal, up)))) * Mathf.Rad2Deg;
		}
	}
}
