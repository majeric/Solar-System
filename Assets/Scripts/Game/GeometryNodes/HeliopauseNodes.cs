using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// Heliopause's own node types (the Fair Weather building grammar, towns, the landscape), registered with the
	/// package's NodeRegistry when the game loads and when the editor does (the window, tests and examples need
	/// them in edit mode). A new game node gets a line here.
	public static class HeliopauseNodes
	{
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		public static void Register()
		{
			NodeRegistry.Register(Add);
			// Biome Cells reads the landscape's map: Unity's main thread only, and never kept, since it depends on the scene
			MainThread.Learn("Terrain/Biome Cells");
			GraphCache.NeverCached.Add("Terrain/Biome Cells");
			// Planet Cells reads the planet's shape on the GPU (main thread) where the graph stands, so it's never kept
			MainThread.Learn("Terrain/Planet Cells");
			GraphCache.NeverCached.Add("Terrain/Planet Cells");
			// Wild Plants asks the planet for its plants' models (the game reads them from its meshes): the same
			MainThread.Learn("Terrain/Wild Plants");
			GraphCache.NeverCached.Add("Terrain/Wild Plants");
		}

		private static void Add(NodeModule m)
		{
			m.Add(() => new BarrelVaultNode());
			m.Add(() => new CrownNode());
			m.Add(() => new DoorsNode());
			m.Add(() => new FloorsNode());
			m.Add(() => new FootprintNode());
			m.Add(() => new FoundationNode());
			m.Add(() => new GroundFloorNode());
			m.Add(() => new InsetSweepNode());
			m.Add(() => new PlantRimNode());
			m.Add(() => new PitchedRoofNode());
			m.Add(() => new PlotFrameNode());
			m.Add(() => new PrismNode());
			m.Add(() => new RoofGardenNode());
			m.Add(() => new RowUnitsNode());
			m.Add(() => new SettleOnGroundNode());
			m.Add(() => new TowerPartNode());
			m.Add(() => new TerracePartNode());
			m.Add(() => new BridgeNode());
			m.Add(() => new BankFaceNode());
			m.Add(() => new RailViaductNode());

			m.Add(() => new LandUseNode());

			m.Add(() => new BiomeAtNode());
			m.Add(() => new BiomeCellsNode());
			m.Add(() => new KerrSeedingNode());
			m.Add(() => new PlanetCellsNode());
			m.Add(() => new WildPlantsNode());

			m.Add(() => new SocketSectionNode());
			m.Add(() => new TileGroundNode());
			m.Add(() => new DeadEndPlateNode());
			m.Add(() => new VergeRampsNode());
			m.Add(() => new JunctionPlateNode());
			m.Add(() => new TileYardSpotsNode());
			m.Add(() => new TileYardRunsNode());

			m.Add(() => new AlongWayNode());
			m.Add(() => new PlotsAlongWayNode());
			m.Add(() => new RuinWallNode());
			m.Add(() => new StairsNode());
			m.Add(() => new WayNode());
			m.Add(() => new WornPavingNode());

			m.Add(() => new ArcologyNode());
			m.Add(() => new GantryNode());
			m.Add(() => new LighthouseNode());
			m.Add(() => new ViaductNode());
			m.Add(() => new CastleNode());
			m.Add(() => new PyramidNode());
			m.Add(() => new TempleNode());
		}
	}
}
