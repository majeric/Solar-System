namespace HumbleAbode
{
	/// What each land use does to the wild: how much wood it pulls towards, and its share of bushes, rocks and ground
	/// plants against its climate band's own. Read by the ground's shading (HumbleAbodeGround) and the wild map's bake
	/// (WildMapBaker). These were the old wild scatter's tables, kept when it was removed (Majeric, 2026-11-11)
	public static class WildCover
	{
		/// What a land-use region does to the wild: the woods it pulls towards (and how hard), and its bushes, rocks and
		/// ground plants relative to the band's
		private struct LandCover
		{
			public float wood, pull, bushes, rocks, ground;
			public bool bare;

			public LandCover(float wood, float pull, float bushes = 1, float rocks = 1, float ground = 1)
			{
				this.wood = wood;
				this.pull = pull;
				this.bushes = bushes;
				this.rocks = rocks;
				this.ground = ground;
				bare = false;
			}
		}

		private static readonly LandCover Bare = new(0, 0) { bare = true };

		/// The share of woods (0 none, 1 dense forest) the wild pulls towards in a land use: for the Geometry Nodes wild
		/// (HumbleAbodeGround, Terrain/Planet Cells)
		public static float WoodOf(LandUse use) => CoverOf(use).wood;

		/// How a land use shares out a kind of the wild against the band's own density (0 where it's bare: the ice)
		public static float ShareOf(LandUse use, WildKind kind)
		{
			LandCover cover = CoverOf(use);
			if (cover.bare)
			{
				return 0;
			}
			return kind switch
			{
				WildKind.Bush => cover.bushes,
				WildKind.Rock => cover.rocks,
				WildKind.Ground => cover.ground,
				_ => 1,
			};
		}

		/// What each land use does to the wild
		private static LandCover CoverOf(LandUse use) => use switch
		{
			// A city's parks, left alone: open woodland over long grass
			LandUse.CityPark => new LandCover(0.35f, 0.8f, 0.9f, 0.4f, 1.4f),
			LandUse.Forest => new LandCover(1, 0.85f, 0.8f),
			LandUse.Grassland => new LandCover(0.04f, 0.9f, 0.6f, 0.8f, 1.3f),
			LandUse.Meadow => new LandCover(0.1f, 0.85f, 0.7f, 0.5f, 1.5f),
			LandUse.Orchard => new LandCover(0.2f, 0.85f, 0.5f, 0.4f, 1.2f),
			LandUse.Scrub => new LandCover(0.08f, 0.85f, 1.6f, 1.4f, 0.7f),
			LandUse.Marsh => new LandCover(0.25f, 0.7f, 1.3f, 0.3f, 1.6f),
			LandUse.Mountain => new LandCover(0.12f, 0.6f, 0.7f, 2.5f, 0.6f),
			LandUse.Tundra => new LandCover(0.03f, 0.9f, 0.8f, 1.6f),
			LandUse.Beach => new LandCover(0, 0.95f, 0.3f, 0.6f, 0.4f),
			LandUse.Ruins => new LandCover(0.5f, 0.5f, 1.2f, 1.5f, 1.2f),
			LandUse.ElevatorBase or LandUse.Stewardship => new LandCover(0.06f, 0.8f, 0.6f, 0.8f, 1.2f),
			LandUse.Ice => Bare,
			// Sea and lake regions: the slivers of shore inside them, thinly
			_ => new LandCover(0.05f, 0.8f, 0.5f, 0.8f, 0.6f),
		};
	}
}
