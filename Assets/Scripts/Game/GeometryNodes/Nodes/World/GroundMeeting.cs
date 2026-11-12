using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// How a placed thing meets the ground (Majeric, 2026-11-12: "all props need to be build with a strategy that connects them to the
	/// ground"). The layout stands every feature at one point's height, so whatever the ground does across its footprint has to be
	/// met by the kind itself
	public enum GroundMeeting
	{
		/// Nothing: it stands at its point's height and floats or buries as the ground falls or rises
		None,

		/// Stone under the whole footprint, sunk well past the fall across it (the buildings' foundation)
		FoundationBase,

		/// Stepped stone courses down to the land (stations, plinths)
		SteppedPlinth,

		/// Posts, legs or piers reaching down past the fall
		Legs,

		/// A levelled ground edit reserved for it (a pad, a yard, the railway's bed)
		ReservedBed,

		/// Laid on the ground's own shape (paths, verges)
		FollowsGround,

		/// A plant's stem or a thin post started below the ground
		Rooted,
	}

	/// One kind of placed thing, as the ground report and the builders see it
	public readonly struct GroundKind
	{
		public readonly string Name;
		public readonly GroundMeeting Meeting;

		/// The footprint's longer side (m); for a spread kind, twice the farthest piece's reach from the placing point
		public readonly float Footprint;

		/// How far its base reaches below the placing point's ground (m), the layout's sink not counted
		public readonly float Depth;

		/// Where the numbers come from, path:symbol
		public readonly string Evidence;

		public GroundKind(string name, GroundMeeting meeting, float footprint, float depth, string evidence)
		{
			Name = name;
			Meeting = meeting;
			Footprint = footprint;
			Depth = depth;
			Evidence = evidence;
		}

		/// The steepest ground it stays connected on (degrees): a bed or the ground's own shape holds on any; otherwise the slope at
		/// which the fall over half its footprint uses up its depth
		public float Steepest => Meeting is GroundMeeting.ReservedBed or GroundMeeting.FollowsGround ? 90 : GroundRule.Steepest(Footprint, Depth);
	}

	/// The one rule every base is sized by, and the steepest ground each family of kinds may stand on. A base reaches at least half the
	/// footprint's longer side times the tangent of that slope below the placing point, plus a margin, so the low side never shows a gap
	public static class GroundRule
	{
		/// What LayoutEdges sinks every feature (m): LayoutEdges.Sink
		public const float Sink = 0.1f;

		/// What a base keeps past the fall (m): a building's, and a small piece's
		public const float Margin = 0.5f, PieceMargin = 0.3f;

		/// The steepest ground each family stands on (degrees). Nothing gates buildings by slope, so 20 (1 in 2.7) is past what a
		/// settlement plot sees; energy sites are chosen on gentle ground (EnergyGardens.SolarSlope 6, WindSlope 12, both cell means);
		/// gardens and squares sit on settled ground; heroes have their pads and keep a base for where a later edit cuts one
		public const float BuildingSlope = 20, TurbineSlope = 20, SolarSlope = 8, GardenSlope = 12, HeroSlope = 15;

		/// A wind turbine's stone drum (m): its radius, how far it stands proud of the placing point
		public const float TurbineDrumRadius = 3, TurbineDrumTop = 0.4f;

		/// A ground solar array's footprint (m): EnergyGardens.ArrayWidth by ArrayDepth
		public const float ArrayWidth = 24, ArrayDepth = 14;

		/// How deep a base must reach below the placing point for a footprint whose longer side is longSide (m) on ground as steep as
		/// steepest (degrees)
		public static float Depth(float longSide, float steepest, float margin = Margin) => longSide * 0.5f * Mathf.Tan(steepest * Mathf.Deg2Rad) + margin;

		/// How deep a small piece's own base must reach when it stands reach (m) from the placing point and is halfSize across its
		/// own half: its far edge falls by that much on the steepest ground
		public static float PieceDepth(float reach, float halfSize, float steepest) => (reach + halfSize) * Mathf.Tan(steepest * Mathf.Deg2Rad) + PieceMargin;

		/// The steepest slope (degrees) at which a base depth (m) under a footprint of longer side longSide still meets the ground
		public static float Steepest(float longSide, float depth) => Mathf.Atan((depth + Sink) / Mathf.Max(0.01f, longSide * 0.5f)) * Mathf.Rad2Deg;

		/// How far a ground solar array is lifted over its point and how far its legs reach below it (m): lifted so its high edge
		/// clears rising ground, its legs down past the falling ground on the low edge
		public static float ArrayLift => Mathf.Max(ArrayWidth, ArrayDepth) * 0.5f * Mathf.Tan(SolarSlope * Mathf.Deg2Rad);

		public static float ArrayLegsBelow => Depth(Mathf.Max(ArrayWidth, ArrayDepth), SolarSlope, PieceMargin);

		/// The wind turbine's drum's depth below the placing point (m)
		public static float TurbineDrumDepth => Depth(2 * TurbineDrumRadius, TurbineSlope);

		/// A building foundation's depth for a footprint w by d (m): never less than the 3 m all the kits were given (VillageKit.FoundationDepth)
		public static float FoundationDepth(float w, float d) => Mathf.Max(VillageKit.FoundationDepth, Depth(Mathf.Max(w, d), BuildingSlope));

		/// The kinds this assembly's kits build, their strategies and depths, from the same numbers the kits use. The layout adds its
		/// own (Layout.PropGround)
		public static List<GroundKind> KitKinds()
		{
			List<GroundKind> kinds = new List<GroundKind>
			{
				new("Village earth house", GroundMeeting.FoundationBase, 9, VillageKit.FoundationDepth, "VillageKit.FoundationDepth (Stone Plinth)"),
				new("City bay (terrace, vault, eaves)", GroundMeeting.FoundationBase, 8, CityComposer.FootDepth(8, 6), "CityComposer.Foot"),
				new("City civic hall", GroundMeeting.FoundationBase, 16, CityComposer.FootDepth(16, 14), "CityComposer.Foot"),
				new("City quarter tower", GroundMeeting.FoundationBase, 18, CityComposer.FootDepth(18, 16), "CityComposer.Foot"),
				new("City sky tower", GroundMeeting.FoundationBase, 24, CityComposer.FootDepth(24, 22), "CityComposer.Foot (Form.SkyTower)"),
				new("Allotment beds, barrel, pergola", GroundMeeting.FoundationBase, 2 * CityComposer.AllotmentReach, CityComposer.PieceFooting(CityComposer.AllotmentReach, 0.7f),
					"CityComposer.Plots, PieceFooting"),
				new("Square lamps, beds, fountain", GroundMeeting.FoundationBase, 2 * CityComposer.PlazaReach, CityComposer.PieceFooting(CityComposer.PlazaReach, 0.2f),
					"CityComposer.Plaza, PieceFooting"),
				new("Trial town form (non-composed, largest)", GroundMeeting.FoundationBase, 24, TownPlinthNode.DropFor(24, 18, 3), "TownPlinthNode.DropFor"),
				new("Trial town form (composed)", GroundMeeting.FoundationBase, 24, 3, "TownKit plinth"),
				new("Wind turbine", GroundMeeting.FoundationBase, 2 * TurbineDrumRadius, TurbineDrumDepth, "GroundRule.TurbineDrumDepth, CityGraphs.WindTurbine (stone drum)"),
				new("Ground solar array", GroundMeeting.Legs, Mathf.Max(ArrayWidth, ArrayDepth), ArrayLegsBelow,
					"GroundRule.ArrayLift, ArrayLegsBelow; CityGraphs.RoofSolarArray Lift and Legs Below, set by LayoutEdges.FeatureInputs"),
			};
			return kinds;
		}
	}
}
