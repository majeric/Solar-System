using UnityEngine;

namespace Layout
{
	/// Where the join tiles are used while they are tried out (docs/world-plan.md, "Paths and where they meet")
	[System.Serializable]
	public struct TileSettings
	{
		[Tooltip("Use the join tiles in one province, with today's joins everywhere else; off, every join is today's")]
		public bool Use;

		[Tooltip("The province (region number) that uses them; -2 for every province (TilePicker.Everywhere)")]
		public int Province;
	}

	/// One planet's world layout settings, every layer's in one asset kept in git beside the planet's shape and shading,
	/// so the plan is the same on every machine and is remade from what is saved here. Edited in the World Layout
	/// window (Heliopause > World Layout); each layer's bake reads its part
	[CreateAssetMenu(menuName = "Heliopause/World Layout Settings")]
	public class LayoutSettings : ScriptableObject
	{
		[Tooltip("The body these settings plan (its name in the scene)")]
		public string body = "Humble Abode";

		[Header("1. The ground")]
		[Tooltip("The whole-world height map's width in pixels (its height is half that)")]
		public int mapWidth = 4096;

		[Header("2. Cells")]
		public CellSettings cells = CellSettings.Default;

		[Header("3. Shoreline")]
		public ShoreSettings shore = new ShoreSettings { SeaLevel = 0, DeepBelow = 100 };

		[Header("4. Climate")]
		[Tooltip("The climate table's settings (HumbleAbode.Climate); the radius and ice are filled in from the planet when used")]
		public HumbleAbode.ClimateSettings climate = new HumbleAbode.ClimateSettings();

		[Header("5. Rivers and lakes")]
		public RiverSettings rivers = RiverSettings.Default;

		[Tooltip("The lakes and ponds on the height grid itself: hollows too small for the cells to see")]
		public LakeSettings lakes = LakeSettings.Default;

		[Header("6. Regions")]
		public RegionSettings regions = RegionSettings.Default;

		[Header("7. Settlements")]
		public SettlementSettings settlements = SettlementSettings.Default;

		[Header("8. Routes")]
		public RouteSettings routes = RouteSettings.Default;

		[Header("9. Land use")]
		public LandUseSettings landUse = LandUseSettings.Default;

		[Header("10. Woods and wild")]
		public CoverSettings cover = CoverSettings.Default;

		[Header("11. Special places")]
		public SpecialPlaceSettings specialPlaces = SpecialPlaceSettings.Default;

		[Header("12. Curves and crossings")]
		public CorridorSettings corridors = CorridorSettings.Default;

		[Header("13. Ground edits")]
		public GroundEditSettings groundEdits = GroundEditSettings.Default;

		[Header("14. Lanes, hedges and walls")]
		public LaneSettings lanes = LaneSettings.Default;

		[Header("15. Claims")]
		public ClaimSettings claims = ClaimSettings.Default;

		[Tooltip("What each kind of claim keeps off its ground (ClaimRules), edited as a table in the claims panel")]
		public ClaimRules claimRules = ClaimRules.Default;

		[Header("16. Inside settlements")]
		public StreetSettings streets = StreetSettings.Default;

		[Header("17. Join tiles")]
		public TileSettings tiles;
	}
}
