using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GeometryNodes;
using Unity.Profiling;
using UnityEngine;

namespace Layout
{
	/// The lanes and what lines them round the player on Humble Abode, built from the cell plans (LaneSides): each lane a
	/// path that runs on unbroken, its sides lined by the cells either side of it with their own borders (dry stone
	/// walls, clipped hedges or timber fences, from the Geometry Nodes boundary graphs: Field Wall and Garden Wall swept
	/// along a curve, Hedge Run in pieces), the whole way, at the corners or not at all, with gaps into the cells; field
	/// borders where no lane runs; and a tree or a signpost now and then where lanes meet. People walk on the lanes, not
	/// on the hedges (Majeric, 2026-10-26). The ground under everything is asked of the planet's own height pass, the
	/// same heights the fine ground is made from (the layout's edits included: LayoutGround), so it stands on it. Cells
	/// within Reach of the camera are built, one each frame, nearest first, each thing dissolving in as it is made
	/// (HumbleAbode.Appear) rather than popping; cells left behind are taken down.
		///
	/// With the fine ground fixed to the world (LayoutCellGround), the cells built are its fine cells, and every path,
	/// way and verge is laid on the fine ground's own triangles: cut at each of the ground's edges, each piece in its
	/// triangle's plane a few centimetres above, so it can never cross the ground (Majeric, 2026-10-27). Each cell lays
	/// only what lies over its own ground, its neighbours' strips included, so it is built once however the fine cells
	/// round it change
	public partial class LayoutEdges : MonoBehaviour
	{
		/// Set false to leave the edges unbuilt
		public static bool Enabled = true;

		/// How far round the camera cells are built (m), how far it moves before the set is worked out again (m), how far
		/// apart a wall's points follow the ground (m), and how many cells are built a frame
		private const float Recentre = 60, Step = 4;
		/// Each frame builds a step at a time (a path, a wall, a hedge, a tree) within the builders' shared budget
		/// (FrameBudget); a step, and a merge, named for the profiler
		private static readonly ProfilerMarker StepMarker = new ProfilerMarker("LayoutEdges.Step");
		private static readonly ProfilerMarker MergeMarker = new ProfilerMarker("LayoutEdges.Merge");

		/// A border's runs are built in stretches no longer than this (m)
		private const float LongestStretch = 48;

		/// A lane's path follows the ground every so many metres (the fine ground's grid), lifted this much off it (m); laid
		/// on the fine ground's own triangles it needs only enough lift not to flicker against them
		private const float PathStep = 2, PathLift = 0.12f, LaidLift = 0.04f;

		/// Walls, hedges, fences and trees stand this far into the fine ground (m), so their feet meet it between points
		private const float Sink = 0.1f;

		/// The most a ground-standing piece is moved up or down from its building's level to meet its own ground (m): past this the
		/// ground has been cut or banked by something else, and the piece stays with its building
		private const float MostDrop = 4;

		/// How far each of the pieces just composed is moved up (or, negative, down) to stand on the ground under itself: 0 for a piece
		/// that is part of its building. Empty when none moves
		private readonly List<float> townDrops = new List<float>();

		/// Above this height over the planet's radius (m), nothing is built
		private const float Highest = 1500;

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");
		private const string GraphFolder = "Assets/GeometryNodes/Boundaries";

		public string Report { get; private set; } = "";

		/// The body this streams on
		public ILayoutHost host;

		private CelestialBody body;
		private WorldCells cells;
		private CellPack.Reader reader;
		private CellPack.Reader workerReader;
		private GeometryGraph wall;
		private GeometryGraph garden;
		private GeometryGraph hedge;

		/// The railway (the rail kit, RailGraphs): the track (ballast, sleepers, rails, masts and wire) swept along the
		/// plan's line where it lies on its bed; on a viaduct the deck carrying it, and a pier (a metre tall, scaled to the
		/// ground) at every other plan point. This many plan points at most a run
		private GeometryGraph track;

		/// A tunnel: the lined bore swept along the line a run at a time, and a portal at each end (WorldTunnels). The
		/// bores' materials are the rail kit's: the lining lit by its own lamps, the lamp and transit strips that glow
		private GeometryGraph bore;
		private GeometryGraph portalGraph;

		/// The turnouts, by their names (RailGraphs.Turnouts), each evaluated once and copied
		private readonly Dictionary<string, GeometryGraph> turnoutGraphs = new Dictionary<string, GeometryGraph>();
		private Material[] boreMaterials;
		private Material[] portalMaterials;

		/// Which bores are drawn and which lamps lit, by the camera
		private readonly BoreLamps boreLamps = new BoreLamps();

		/// The cities' towers' stand-ins past the edges' reach, made once the planet is ready
		private CitySkyline skyline;

		/// A bore is swept this many of the plan's points at a time (about 80 m), a mesh or two with few lamps on each
		public const int BoreRunPoints = 8;

		/// A kit part's graph, the town's or the village's
		private static string PartGraph(int part, bool village) => village ? Heliopause.GeometryNodes.VillageKit.Graph(part) : Heliopause.GeometryNodes.TownKit.Parts[part].Graph;

		/// A building part's kind in the tiles. A sky tower's storeys, bands, fins and roofs are kinds of their own, drawn at their near
		/// level out to the tiles' reach (Majeric, 2026-11-12: "Full model to 1 km"): the far level snaps a part to a 2 m grid before the
		/// tower stretches it fifty times, so a fin stood 30 m past the roof. Its trees, entrance and foundation keep their levels
		private static string PartKit(int part, bool village, bool skyTower) => skyTower && StretchedPart(part, village) ? PartGraph(part, village) + " (sky tower)" : PartGraph(part, village);

		/// Whether a part is one of the tower or terrace kits' storeys, bands, fins and roofs, which a tall building stretches
		private static bool StretchedPart(int part, bool village)
		{
			if (!village)
			{
				return false;
			}
			string name = Heliopause.GeometryNodes.VillageKit.Names[part];
			int space = name.LastIndexOf(' ');
			string kind = space > 0 && System.Array.IndexOf(Heliopause.GeometryNodes.VillageKit.Earths, name.Substring(space + 1)) >= 0 ? name.Substring(0, space) : name;
			return Heliopause.GeometryNodes.VillageKit.TowerPart.ContainsKey(kind) || Heliopause.GeometryNodes.VillageKit.TerracePart.ContainsKey(kind);
		}

		/// Whether a feature is a city's sky tower (CityPlanner)
		private static bool IsSkyTower(CellFeature feature, bool village) =>
			village && (int)feature.size.y - 2 == (int)Heliopause.GeometryNodes.CityComposer.Form.SkyTower;

		/// The materials the buildings' graphs ask for by index: the default, the Landscape's plants and its earth (the village walls,
		/// the field barn), as the Landscape scene draws them. Asked for once
		private static Material[] BuildingMaterials => buildingMaterials ??= new[]
		{
			null, GameAssets.Load<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"), GameAssets.Load<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
		};

		private static Material[] buildingMaterials;

		/// A Landscape plant kit's one material, its dappled plants (FarmPlanner.Dappled)
		private static Material[] PlantMaterials => plantMaterials ??= new[] { BuildingMaterials[1] };

		private static Material[] plantMaterials;

		/// How high a wall, a hedge and a fence stand (m): the Field Wall's and the Hedge Line's own, a fence's as Run sets it
		private const float WallHeight = 1.15f, HedgeHeight = 1.25f, FenceHeight = 1;

		/// A wall's, a hedge's and a fence's: each drawn to its own range, where it stands two pixels tall, dissolving out there
		/// (LayoutTiles.RangeOf, Majeric's distance rules)
		private static Material[] FenceMaterials => fenceMaterials ??= new[] { LayoutTiles.NearOnly(GeometryOutput.DefaultMaterial, LayoutTiles.RangeOf(FenceHeight)) };

		private static Material[] WallMaterials => wallMaterials ??= new[] { LayoutTiles.NearOnly(GeometryOutput.DefaultMaterial, LayoutTiles.RangeOf(WallHeight)) };

		private static Material[] HedgeMaterials => hedgeMaterials ??= new[] { LayoutTiles.NearOnly(GeometryOutput.DefaultMaterial, LayoutTiles.RangeOf(HedgeHeight)) };

		private static Material[] fenceMaterials, wallMaterials, hedgeMaterials;

		/// What the paths draw in: their vertex colours dappled, as the ground is (Majeric, 2026-11-03: "It's the unified ground texture
		/// language"); the default if it's missing
		private static Material PathMaterial
		{
			get
			{
				if (!pathMaterial)
				{
					pathMaterial = GameAssets.Load<Material>(PathMaterialPath);
				}
				return pathMaterial ? pathMaterial : GeometryOutput.DefaultMaterial;
			}
		}

		private static Material pathMaterial;

		public const string PathMaterialPath = "Assets/Graphics/Materials/Dappled Path.mat";

		/// The paths' material, for the woodland paths' strips (LayoutWoods), so every path has the one look
		public static Material PathStripMaterial => PathMaterial;

		/// The materials for a graph that draws part of a path (a tile's plate, a level crossing's panels): the path's at its slot
		/// (TileKit.PathSlot), so every piece of a path takes its look from PathMaterial; the default for the rest
		private static Material[] PathSlots
		{
			get
			{
				if (pathSlots == null)
				{
					pathSlots = new Material[Heliopause.GeometryNodes.TileKit.PathSlot + 1];
					pathSlots[Heliopause.GeometryNodes.TileKit.PathSlot] = PathMaterial;
				}
				return pathSlots;
			}
		}

		private static Material[] pathSlots;

		/// A town tile's materials: its edges too, a kerb or a planted verge, in the paths' material (TileKit.EdgeSlot), as its ways'
		/// strips draw theirs, so an edge runs from strip to tile in one look
		private static Material[] TownSlots
		{
			get
			{
				if (townSlots == null)
				{
					townSlots = new Material[Heliopause.GeometryNodes.TileKit.PathSlot + 1];
					townSlots[Heliopause.GeometryNodes.TileKit.EdgeSlot] = PathMaterial;
					townSlots[Heliopause.GeometryNodes.TileKit.PathSlot] = PathMaterial;
				}
				return townSlots;
			}
		}

		private static Material[] townSlots;

		/// The town building being laid, as parts of the kit, and the box a building is walked into
		private readonly List<Heliopause.GeometryNodes.TownPiece> townPieces = new List<Heliopause.GeometryNodes.TownPiece>();
		private GameObject townSolid;

		/// The object the last Run made
		private GameObject lastRun;
		private GeometryGraph viaductDeck;
		private GeometryGraph pier, tallPier, pierHead;
		public const int TrackRunPoints = 6;

		/// Where a lane crosses a river or a railway's cutting it leaves the ground for a lane bridge, humped a little in
		/// the middle (this share of its length, at most a metre and a half) and on a pier where it stands high over a long
		/// gap; over the rails on the level, the panels of a level crossing (RailGraphs.Crossings)
		private GeometryGraph laneBridge;

		/// The bridge kit's whole bridge (BridgeKit), over every crossing of water
		private GeometryGraph bridgeKit;
		private GeometryGraph levelCrossing;

		/// The shortest ease round onto a tile's socket (m)
		private const float ShortestEase = 1;

		/// The join tiles, drawn instanced (LayoutTiles)
		private LayoutTiles tiles;
		private readonly SolarFlowers flowers = new SolarFlowers();
		private const float BridgeHump = 0.05f, MostHump = 1.5f, LaneBridgeDepth = 0.5f, PierFrom = 20;

		/// A level crossing's panels along the lane (m), and how far their tops stand over the ballast (RailGraphs)
		private const float PanelTop = 0.31f;

		/// How far back from a crossing it couldn't make a way stops (m), and the shortest stub worth leaving past a junction
		private const float DeadEndBack = 5, ShortestStub = 6;

		/// Two directions this near (squared) are one point: a millimetre or two on the planet's base surface
		private const float NearlyTheSame = 1e-12f;

		/// A lane bridge's planted strip each side of the lane (m)
		private const float LaneBridgeEdge = 0.4f;

		/// A town crossing on the edge between two cells is built by the one this tiny step off it falls in
		private static readonly Vector3 OwnerNudge = new Vector3(0.013f, 0.007f, 0.011f);

		/// The viaduct's deck under the top of its ballast (RailGraphs.DeckDepth), and how far a pier stands into the ground
		private const float DeckDepth = 1.3f, PierSink = 1.5f;
		private readonly Dictionary<int, GameObject> built = new Dictionary<int, GameObject>();
		private readonly List<int> waiting = new List<int>();
		private Vector3 centre;
		private float nextCheck;
		private int cellsMade;
		private IEnumerator building;

		/// The most cells kept built but hidden (no longer fine); the furthest go first
		private const int KeptHidden = 48;

		/// Whether every cell wanted is built, nothing waiting or under way
		public bool Settled => building == null && waiting.Count == 0 && !fineChanged;

		/// For the debug readout (DebugOverlay): the cell being built (0 or 1) and those waiting, and the builds taken down
		/// before they finished, on every body since the game loaded (the worker's result is thrown away)
		public int Building => building != null ? 1 : 0;
		public int Waiting => waiting.Count;
		public static int Abandoned { get; private set; }

		private int buildingCell = -1;
		private double cellMs;
		private double slowestStepMs;
		private double slowestSettledMs;

		/// What the last step built, and what the slowest settled step was, for the report
		private string lastStep = "";
		/// A step longer than this (ms) is a hitch the player feels: written to the refresh log with what it was doing
		private const double SlowStepMs = 20;
		private string slowestStep = "";

		/// Each tree's and signpost's built objects, made once and copied (inactive, under Templates)
		private readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
		/// Each tree's and signpost's kind in the tiles, drawn instanced (-1 if its graph failed)
		private readonly Dictionary<string, int> featureKits = new Dictionary<string, int>();

		/// What each kind of feature builds, kept for the kinds whose model carries ground marks (GroundFit: what its own
		/// definition says must meet the ground). Each placing of such a kind is fitted to the ground under it and drawn as
		/// a kind of its own (featureKits, "... on its ground in cell/number"); the rest are one kind however often placed
		private readonly Dictionary<string, GeometryOutput> groundOutputs = new Dictionary<string, GeometryOutput>();

		/// The join tiles' world graphs, in TileKit.All's order, and their kinds in each look they've been wanted in (a street's in its
		/// province's stone, a tile meeting ways of several types): each made once, the first time a tile wants it
		private GeometryGraph[] tileGraphs;
		private readonly Dictionary<string, int> tileLooks = new Dictionary<string, int>();
		private readonly Dictionary<string, GeometryGraph> featureGraphs = new Dictionary<string, GeometryGraph>();
		private Transform templateHolder;

		/// The copies of the templates, taken back when a cell goes and handed out again (by template)
		private TemplatePool pool;

		/// A built cell's paths and borders merged into a mesh per material once they have dissolved in (MergeAfter
		/// seconds after the cell is done), the merged meshes reshaped for the next cell when it goes
		private const float MergeAfter = 2;
		private readonly MergedMeshes merger = new MergedMeshes();
		private readonly Dictionary<int, List<Mesh>> mergedOf = new Dictionary<int, List<Mesh>>();

		/// Each cell's bores' meshes, merged a run at a time (a run is drawn or not by the camera, so not with its cell)
		private readonly Dictionary<int, List<Mesh>> boreMeshes = new Dictionary<int, List<Mesh>>();
		private readonly List<(int cell, float at)> toMerge = new List<(int cell, float at)>();
		private double slowestMs;
		private double totalMs;

		/// Where the build time goes, in total (ms): reading the plan, the ground, paths, walls and fences, hedges, features
		private readonly double[] spent = new double[6];
		private readonly System.Diagnostics.Stopwatch part = new System.Diagnostics.Stopwatch();

		private void Spent(int what)
		{
			spent[what] += part.Elapsed.TotalMilliseconds;
			part.Restart();
		}
		private Transform group;

		/// The fine ground, when there is one: its cells are the ones built, and the strips are laid on it
		private LayoutCellGround ground;
		private bool fineChanged;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.WithRing())
			{
				if (!host.Body.GetComponentInChildren<LayoutEdges>())
				{
					LayoutEdges made = new GameObject("Layout Edges").AddComponent<LayoutEdges>();
					made.host = host;
					made.body = host.Body;
				}
			}
		}

		private void Start()
		{
			transform.SetParent(body.transform, false);
			gameObject.layer = body.gameObject.layer;
			group = transform;
			string cellsPath = $"{Folder}/{body.bodyName} Cells.bytes";
			string packPath = $"{Folder}/{body.bodyName} Cells Plan.pack";
			if (!System.IO.File.Exists(cellsPath) || !System.IO.File.Exists(packPath))
			{
				Report = "The world layout isn't built (the World Layout window makes it)";
				enabled = false;
				return;
			}
			cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(cellsPath));
			cells.Surface = host.Surface;
			reader = new CellPack.Reader(packPath, host.Surface);
			workerReader = new CellPack.Reader(packPath, host.Surface);
			wall = Graph("Field Wall");
			garden = Graph("Garden Wall");
			hedge = Graph("Hedge Line");
			track = FeatureGraph("World/Rail/Rail Track");
			viaductDeck = FeatureGraph("World/Rail/Rail Viaduct Deck");
			laneBridge = FeatureGraph("World/Rail/Lane Bridge");
			bridgeKit = FeatureGraph("World/Bridges/Bridge");
			levelCrossing = FeatureGraph("World/Rail/Rail Level Crossing");
			pier = FeatureGraph("World/Rail/Rail Pier");
			tallPier = FeatureGraph("World/Rail/Rail Tall Pier");
			pierHead = FeatureGraph("World/Rail/Rail Pier Head");
			bore = FeatureGraph("World/Rail/Rail Bore");
			portalGraph = FeatureGraph("World/Rail/Rail Hill Portal");
			LoadCrossingGraphs();
			LoadRailBridgeGraphs();
			foreach (float radius in new float[] { 190, 300 })
			{
				foreach (int side in new[] { -1, 1 })
				{
					turnoutGraphs[TurnoutName(radius, side)] = FeatureGraph($"World/Rail/{TurnoutName(radius, side)}");
				}
			}
			GameObject tileColliders = new GameObject("Tile Colliders") { layer = gameObject.layer };
			tileColliders.transform.SetParent(transform, false);
			tileColliders.SetActive(false);
			tileGraphs = new GeometryGraph[Heliopause.GeometryNodes.TileKit.All.Length];
			for (int k = 0; k < tileGraphs.Length; k++)
			{
				tileGraphs[k] = FeatureGraph($"World/Tiles/{Heliopause.GeometryNodes.TileKit.All[k].Name}{Heliopause.GeometryNodes.TileKit.WorldSuffix}");
			}
			tiles = new LayoutTiles(tileGraphs, tileColliders.transform, gameObject.layer, PathSlots);
			Material lamp = RailMaterial("Rail Lamp");
			Material cyan = RailMaterial("Rail Cyan Strip");
			Material lining = RailMaterial("Rail Bore Lining");
			boreMaterials = new[] { lining, lining, lining, lining, lamp, cyan };
			portalMaterials = new[] { null, null, null, null, lamp, cyan };
			// The trees' and signpost's graphs, loaded now while the game loads: the biggest takes a tenth of a second
			System.Diagnostics.Stopwatch loading = System.Diagnostics.Stopwatch.StartNew();
			foreach (string species in LaneSides.Species)
			{
				featureGraphs["Trees/" + species] = TreeGraph("Trees/" + species);
			}
			featureGraphs["Props/Fingerpost"] = FeatureGraph("Props/Fingerpost");
			foreach (string energy in new[] { "City/Roof Solar Array", "City/Wind Turbine", "Landmarks/Solar Flower Stem", "Landmarks/Solar Flower Hub", "Landmarks/Solar Flower Petal", "Landmarks/Solar Flower Truss", "Props/Bench" })
			{
				featureGraphs[energy] = FeatureGraph(energy);
			}
			// The farm buildings', the crops' and the town and village kits' graphs, their levels ones where they have them, loaded and
			// readied (GeometryGraph.Prepare: their names, the graphs inside them, their nodes' owners) while the game loads: met first
			// mid-stream, each was a frame of a third of a second or more as the first cells built
			System.Diagnostics.Stopwatch kinds = System.Diagnostics.Stopwatch.StartNew();
			for (int species = 0; species <= Heliopause.GeometryNodes.FarmForms.All.Length; species++)
			{
				Preload(FarmPlanner.BuildingGraph(species), FarmBuildingGraph(species));
			}
			foreach (FieldCrop crop in System.Enum.GetValues(typeof(FieldCrop)))
			{
				Preload(FarmPlanner.CropGraph(crop), FeatureGraph(FarmPlanner.CropGraph(crop)));
			}
			for (int part = 0; part < Heliopause.GeometryNodes.TownKit.Parts.Length; part++)
			{
				Preload(PartGraph(part, false), PartGraphWithLevels(part, false));
			}
			for (int part = 0; part < Heliopause.GeometryNodes.VillageKit.Names.Count; part++)
			{
				Preload(PartGraph(part, true), PartGraphWithLevels(part, true));
			}
			Debug.Log($"Layout edges: the farm, crop and kit graphs loaded and readied in {kinds.ElapsedMilliseconds} ms");
			// The walls' and hedges' graphs warmed with a short stretch each, so the first one met in play isn't slow
			foreach (GeometryGraph graph in new[] { wall, garden, hedge, track, viaductDeck, laneBridge, levelCrossing, bore })
			{
				if (!graph)
				{
					continue;
				}
				CurveData warm = new CurveData();
				warm.AddSpline(new List<Vector3> { Vector3.zero, Vector3.forward * 4 }, false);
				graph.Build(new Dictionary<string, object> { ["Curve"] = new Geometry { Curves = warm } });
			}
			Debug.Log($"Layout edges: the trees' and signpost's graphs loaded and the borders' warmed in {loading.ElapsedMilliseconds} ms");

			// The paths' material is made on first use, about a tenth of a second: made now, while the game loads
			if (!GeometryOutput.DefaultMaterial)
			{
				Debug.LogWarning("Layout edges: no default material for the paths");
			}
			if (!wall || !garden || !hedge)
			{
				Report = $"The boundary graphs aren't saved in {GraphFolder} (BoundaryGraphs.CreateAll)";
				Debug.LogWarning("Layout edges: " + Report);
				enabled = false;
			}
		}

		/// A kind's graph kept under the name it's looked up by, readied for its jobs
		private void Preload(string name, GeometryGraph graph)
		{
			featureGraphs[name] = graph;
			if (graph)
			{
				GeometryGraph.Prepare(graph);
			}
		}

		/// A boundary graph by name
		private static GeometryGraph FeatureGraph(string path)
		{
			return GameAssets.Load<GeometryGraph>($"Assets/GeometryNodes/{path}.asset");
		}

		/// A tree's graph with its levels (Trees/Levels, LodGraphs.TreeWithLevels: the tree near, its stand-in far), as a tree stands
		/// 3 m or more and is drawn out to a kilometre (LayoutTiles.FarReach); its plain graph where it has none
		private static GeometryGraph TreeGraph(string path)
		{
			GeometryGraph levels = GameAssets.Load<GeometryGraph>($"Assets/GeometryNodes/Trees/Levels/{path.Substring("Trees/".Length)}.asset");
			return levels ? levels : FeatureGraph(path);
		}

		/// A kit part's graph with its far levels (TownKit's and VillageKit's LevelsPath), as a farm building's (FarmBuildingGraph); its
		/// plain graph where it has none
		private static GeometryGraph PartGraphWithLevels(int part, bool village)
		{
			GeometryGraph levels = GameAssets.Load<GeometryGraph>(village ? Heliopause.GeometryNodes.VillageKit.LevelsPath(part) : Heliopause.GeometryNodes.TownKit.Parts[part].LevelsPath);
			return levels ? levels : FeatureGraph(PartGraph(part, village));
		}

		/// A farm building's graph with its far levels (FarmForm.LevelsPath), for the tiles to draw the level its distance wants; its
		/// plain graph, or the plain block, where it has none
		private static GeometryGraph FarmBuildingGraph(int species)
		{
			GeometryGraph levels = species > 0 ? GameAssets.Load<GeometryGraph>(Heliopause.GeometryNodes.FarmForms.All[species - 1].LevelsPath) : null;
			return levels ? levels : FeatureGraph(FarmPlanner.BuildingGraph(species));
		}

		/// A material of the rail kit, as the graphs are got
		private static Material RailMaterial(string materialName)
		{
			return GameAssets.Load<Material>($"Assets/GeometryNodes/World/Rail/{materialName}.mat");
		}

		private static GeometryGraph Graph(string graphName)
		{
			return GameAssets.Load<GeometryGraph>($"{GraphFolder}/{graphName}.asset");
		}

		private void Update()
		{
			if (!host.Ready || cells == null)
			{
				return;
			}
			boreLamps.Tick(Camera.main, body.transform.position);
			skyline ??= new CitySkyline(reader, host, transform, gameObject.layer, BuildingMaterials);
			skyline.Tick(built, building != null ? buildingCell : -1, Camera.main);
			// The cells in line, a step at a time within the builders' shared budget; a step waiting on a worker, a job or the
			// GPU ends the turn (asked again and again, the wait spent the whole budget)
			FrameBudget.Begin(FrameBudget.Builder.Edges);
			if (FrameBudget.Has(FrameBudget.Builder.Edges))
			{
				using (MergeMarker.Auto())
				{
					MergeDue();
				}
			}
			while (FrameBudget.Has(FrameBudget.Builder.Edges))
			{
				if (building == null)
				{
					if (waiting.Count == 0)
					{
						break;
					}
					buildingCell = waiting[0];
					waiting.RemoveAt(0);
					if (built.ContainsKey(buildingCell))
					{
						continue;
					}
					GameObject holder = new GameObject($"Cell {buildingCell}") { layer = gameObject.layer };
					holder.transform.SetParent(group, false);
					built[buildingCell] = holder;
					building = Build(buildingCell, holder);
					cellMs = 0;
				}
				System.Diagnostics.Stopwatch step = System.Diagnostics.Stopwatch.StartNew();
				int collections = System.GC.CollectionCount(0);
				bool more;
				using (StepMarker.Auto())
				{
					more = building.MoveNext();
				}
				bool collected = System.GC.CollectionCount(0) != collections;
				double ms = step.Elapsed.TotalMilliseconds;
				cellMs += ms;
				slowestStepMs = System.Math.Max(slowestStepMs, ms);
				if (ms > SlowStepMs)
				{
					RefreshLog.Write("edges", $"slow step {ms:F0} ms: {lastStep}" + (collected ? ", with a garbage collection" : ""));
				}
				if (cellsMade >= 5 && ms > slowestSettledMs)
				{
					slowestSettledMs = ms;
					slowestStep = lastStep + (collected ? ", with a garbage collection" : "");
				}
				if (!more)
				{
					building = null;
					cellsMade++;
					toMerge.Add((buildingCell, Time.time + MergeAfter));
					RefreshLog.Write("edges", $"cell {buildingCell} built, {cellMs:F1} ms over frames");
					totalMs += cellMs;
					slowestMs = System.Math.Max(slowestMs, cellMs);
					Report = $"{built.Count} cells' edges built, {waiting.Count} waiting; {cellsMade} made, {totalMs / cellsMade:F1} ms a cell on average over frames, the slowest {slowestMs:F1} ms, " +
					         $"the slowest single step {slowestStepMs:F1} ms ({slowestSettledMs:F1} ms after the first five cells, the graphs warmed up: {slowestStep}); a cell: plan {spent[0] / cellsMade:F1}, ground {spent[1] / cellsMade:F1}, paths {spent[2] / cellsMade:F1}, " +
					         $"walls {spent[3] / cellsMade:F1}, hedges {spent[4] / cellsMade:F1}, features {spent[5] / cellsMade:F1} ms" +
					         (pool != null ? $"; trees and signposts {pool.Made} made, {pool.Reused} reused, {pool.Spare} spare" : "") +
					         $"; {mergedOf.Count} cells merged, merged meshes {merger.Made} made, {merger.Reused} reshaped";
				}
				else if (building.Current == FrameBudget.Wait)
				{
					break;
				}
			}
			FrameBudget.End(FrameBudget.Builder.Edges);
			// With the fine ground, its cells are the ones built: gathered again whenever they change
			if (!ground && LayoutCellGround.For(body))
			{
				ground = LayoutCellGround.For(body);
				ground.FineChanged += () => fineChanged = true;
				fineChanged = true;
			}
			if (ground)
			{
				if (fineChanged)
				{
					fineChanged = false;
					GatherFine();
				}
				return;
			}
			if (Time.unscaledTime < nextCheck)
			{
				return;
			}
			nextCheck = Time.unscaledTime + 0.5f;
			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}
			Vector3 local = body.transform.InverseTransformPoint(cam.transform.position);
			if (Mathf.Abs(host.Surface.Level(local) - host.BaseLevel) > Highest)
			{
				return;
			}
			Vector3 direction = host.Surface.Foot(local);
			if (centre != Vector3.zero && host.Apart(direction, centre) < Recentre)
			{
				return;
			}
			centre = direction;
			Gather(direction);
		}

		/// The tiles drawn where the body stands this frame, whatever moved it
		private void LateUpdate()
		{
			Camera cam = Camera.main;
			if (tiles != null && cam)
			{
				flowers.Follow(group);
				tiles.Draw(group.localToWorldMatrix);
			}
		}

		/// Last frame's tiles and their instanced draws, for reports
		public string TileReport => tiles == null ? "" : $"{tiles.Drawn} tiles, {tiles.DrawCalls} draws, walk {LayoutTiles.WalkMs:F2} ms (the main camera, every body's tiles)";

		/// The cells within reach of a direction, nearest first: those not built go in line, those built and out of reach
		/// come down
		private void Gather(Vector3 direction)
		{
			Vector3 at = host.Surface.At(direction, host.Surface.Level(cells.Seeds[0]));
			int start = cells.CellAt(at);
			if (start < 0)
			{
				return;
			}
			HashSet<int> near = new HashSet<int> { start };
			Queue<int> open = new Queue<int>();
			open.Enqueue(start);
			while (open.Count > 0)
			{
				int c = open.Dequeue();
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (!near.Contains(n) && Vector3.Distance(cells.Seeds[n], at) < host.EdgeReach)
					{
						near.Add(n);
						open.Enqueue(n);
					}
				}
			}
			List<int> gone = new List<int>();
			foreach (KeyValuePair<int, GameObject> entry in built)
			{
				if (!near.Contains(entry.Key))
				{
					gone.Add(entry.Key);
				}
			}
			foreach (int c in gone)
			{
				TakeDown(c);
			}
			waiting.Clear();
			foreach (int c in near)
			{
				if (!built.ContainsKey(c))
				{
					waiting.Add(c);
				}
			}
			waiting.Sort((a, b) => Vector3.Distance(cells.Seeds[a], at).CompareTo(Vector3.Distance(cells.Seeds[b], at)));
			Report = $"{built.Count} cells' edges built, {waiting.Count} waiting";
		}

		/// Builds a cell of a body again, as its panels have changed (LiveTuning)
		public static void Rebuild(string bodyName, int cell)
		{
			foreach (LayoutEdges edges in FindObjectsByType<LayoutEdges>(FindObjectsSortMode.None))
			{
				if (edges.body.bodyName == bodyName && edges.built.ContainsKey(cell))
				{
					edges.TakeDown(cell);
					edges.waiting.Insert(0, cell);
				}
			}
		}

		/// A cell's edges taken down (its ways free to be built again by whichever cell reaches them next)
		private void TakeDown(int c)
		{
			if (c == buildingCell && building != null)
			{
				building = null;
				Abandoned++;
			}
			if (built.TryGetValue(c, out GameObject holder) && holder)
			{
				pool?.TakeBack(holder.transform);
				if (mergedOf.TryGetValue(c, out List<Mesh> meshes))
				{
					merger.TakeBack(meshes);
					if (boreMeshes.TryGetValue(c, out List<Mesh> bores))
					{
						merger.TakeBack(bores);
					}
				}
				else
				{
					MergedMeshes.DestroyMeshes(holder.transform, null);
				}
				Destroy(holder);
			}
			tiles?.Remove(c);
			flowers.Remove(c);
			built.Remove(c);
			mergedOf.Remove(c);
			boreMeshes.Remove(c);
			toMerge.RemoveAll(m => m.cell == c);
			if (waysOf.TryGetValue(c, out List<string> keys))
			{
				foreach (string key in keys)
				{
					builtWays.Remove(key);
				}
				waysOf.Remove(c);
			}
		}

		/// A cell's neighbours, whose plans reach over its ground
		private int[] Neighbours(int c)
		{
			int[] around = new int[cells.CornerCount(c)];
			for (int k = 0; k < around.Length; k++)
			{
				around[k] = cells.Neighbour(c, k);
			}
			return around;
		}

		/// The fine cells are the ones built: those no longer fine come down, the new ones go in line, nearest the camera
		/// first
		private void GatherFine()
		{
			HashSet<int> near = new HashSet<int>(ground.FineCells);
			// A cell no longer fine is hidden, not taken down: back in a moment (the player turning round, or going back),
			// it shows again as it was rather than being built and faded in again (Majeric, 2026-10-27: "I'm watching
			// rivers fade in near me. I turn around and they have to re-fade in"). One half built is taken down, as what
			// it lays it lays on the fine ground shown
			List<int> hidden = new List<int>();
			List<int> shown = new List<int>();
			List<int> spare = new List<int>();
			foreach (KeyValuePair<int, GameObject> entry in built)
			{
				bool wanted = near.Contains(entry.Key);
				if (!wanted)
				{
					spare.Add(entry.Key);
				}
				if (entry.Value && entry.Value.activeSelf != wanted)
				{
					entry.Value.SetActive(wanted);
					tiles?.Shown(entry.Key, wanted);
					(wanted ? shown : hidden).Add(entry.Key);
				}
			}
			if (building != null && !near.Contains(buildingCell))
			{
				TakeDown(buildingCell);
				spare.Remove(buildingCell);
			}
			// The furthest hidden go, beyond the most kept
			Camera cam = Camera.main;
			Vector3 at = cam ? host.Surface.At(host.Surface.Foot(body.transform.InverseTransformPoint(cam.transform.position)), host.Surface.Level(cells.Seeds[0])) : Vector3.zero;
			spare.Sort((a, b) => Vector3.Distance(cells.Seeds[b], at).CompareTo(Vector3.Distance(cells.Seeds[a], at)));
			int gone = 0;
			for (int i = 0; i < spare.Count - KeptHidden; i++)
			{
				TakeDown(spare[i]);
				gone++;
			}
			waiting.Clear();
			foreach (int c in near)
			{
				if (!built.ContainsKey(c))
				{
					waiting.Add(c);
				}
			}
			waiting.Sort((a, b) => Vector3.Distance(cells.Seeds[a], at).CompareTo(Vector3.Distance(cells.Seeds[b], at)));
			RefreshLog.Write("edges", $"gathered: hidden [{string.Join(",", hidden)}], shown again [{string.Join(",", shown)}], {gone} taken down, {waiting.Count} to build ({string.Join(",", waiting)})");
			Report = $"{built.Count} cells' edges built, {waiting.Count} waiting";
		}

		/// The colour of a lane's path: rolled earth and gravel; a town's paving: pale stone; its verges: low planting

		/// A town way's planted verge either side (m)
		private const float Verge = 1;

		/// The town's ways and verges built, by key, and each cell's (so they can be built again once it comes down)
		private readonly HashSet<string> builtWays = new HashSet<string>();
		private readonly Dictionary<int, List<string>> waysOf = new Dictionary<int, List<string>>();

		/// One cell's share of the lanes and their sides, under "Cell N": the paths of the lanes it owns (each lane by
		/// the lower-numbered of its two cells), its own borders along its sides, and the trees and signposts it owns
		/// A cell's plan read and laid out as points to ask the ground for: every piece's points along it (a path's three
		/// lines, a border's run), then the features'. Pure arithmetic on its own reader, so it runs on a worker thread
		public class Prepared
		{
			public CellPlan plan;
			public List<(string what, EdgeKind kind, int from, int count, float length)> pieces;
			public List<Vector3> directions;
			public int featureStart;


			/// The railway's runs: where its points are among the directions (so the ground under them is known), the
			/// track's height at each, whether the plan leaves the ground alone there (a viaduct or a tunnel), and on such a
			/// run which of its points stand on piers
			public List<(string what, int from, int count, float[] heights, bool structure, bool bore, List<(int at, int point)> piers)> rails;

			/// Where the lanes cross rivers and railways: what each is, its points along the lane among the directions, and
			/// the width of the way it carries (and a level crossing's track height, as CellPiece.track)
			public List<(string what, LaneCrossing kind, int from, int count, float width, float track)> crossings;

			/// Each crossing's way, as crossings: where its paving starts and ends along its middle, and its verge (m), for
			/// the ground either side of the crossing (WaySeats)
			public List<(Vector3 start, Vector3 end, float verge)> crossingWays;

			/// Where a way met something it couldn't cross cleanly, and stops short each side
			public List<Vector3> deadEnds;
		}

		public static Prepared Prepare(CellPack.Reader source, int cell)
		{
			CellPlan plan = source.Read(cell);
			EnergyGardens.Gather(plan);
			FarmPlanner.Gather(plan, source);
			// (the hero first: it takes the plots under it, so no house is built there)
			Heroes.Gather(plan);
			TownPlanner.Gather(plan);
			AncientSites.Gather(plan);
			WildPlanting.Gather(plan, source);
			ISurface surface = plan.surface;
			float lane = plan.laneWidth > 0 ? plan.laneWidth : 4;
			int count = plan.corners.Length;

			// Every piece as points along it, their directions asked of the planet's height pass in one go
			List<(string what, EdgeKind kind, int from, int count, float length)> pieces = new List<(string, EdgeKind, int, int, float)>();
			List<Vector3> directions = new List<Vector3>();
			List<(string what, LaneCrossing kind, int from, int count, float width, float track)> crossings = new List<(string, LaneCrossing, int, int, float, float)>();
			List<(Vector3 start, Vector3 end, float verge)> crossingWays = new List<(Vector3, Vector3, float)>();
			List<Vector3> deadEnds = new List<Vector3>();
			void Along(Vector2 a, Vector2 b, string what, EdgeKind kind)
			{
				float length = (b - a).magnitude;
				if (length < 1)
				{
					return;
				}
				float step = kind == EdgeKind.Lane ? PathStep : Step;
				int n = Mathf.Max(1, Mathf.CeilToInt(length / step)) + 1;
				pieces.Add((what, kind, directions.Count, n, length));
				for (int i = 0; i < n; i++)
				{
					directions.Add(surface.Foot(plan.ToWorld(Vector2.Lerp(a, b, i / (float)(n - 1)))));
				}
			}

			// A way's stretch from s0 to s1 (m from its first node a towards its other, b) as lines at these offsets across
			// it, all with the same number of points, the first named. Every point is worked out in the frame of the node it
			// is measured from (Junctions.AtNode), the stretch's last in b's when it is the way's end, as the junctions'
			// patches are: so a way meets its patch at the very same corners, and a crossing the same point, whichever
			// cell's plan lays it out
			void WayStretch(Vector3 aWorld, Vector3 bWorld, float total, float s0, float s1, bool atB, float[] offsets, string label)
			{
				int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / PathStep)) + 1;
				for (int o = 0; o < offsets.Length; o++)
				{
					Vector3 p0 = Junctions.AtNode(surface, aWorld, bWorld, s0, offsets[o]);
					Vector3 p1 = atB ? Junctions.AtNode(surface, bWorld, aWorld, total - s1, -offsets[o]) : Junctions.AtNode(surface, aWorld, bWorld, s1, offsets[o]);
					pieces.Add((o == 0 ? label : "", EdgeKind.Lane, directions.Count, n, s1 - s0));
					for (int i = 0; i < n; i++)
					{
						directions.Add(surface.Foot(Vector3.Lerp(p0, p1, i / (float)(n - 1))));
					}
				}
			}

			// An edge across a way's end, from s0 to s1 along it (m from a), reaching reach either side of its middle
			void EndCap(Vector3 aWorld, Vector3 bWorld, float s0, float s1, float reach, string label)
			{
				int n = Mathf.Max(2, Mathf.CeilToInt(2 * reach / PathStep) + 1);
				foreach (float s in new[] { s0, s1 })
				{
					pieces.Add((s == s0 ? label : "", EdgeKind.Lane, directions.Count, n, 2 * reach));
					for (int i = 0; i < n; i++)
					{
						directions.Add(surface.Foot(Junctions.AtNode(surface, aWorld, bWorld, s, Mathf.Lerp(reach, -reach, i / (float)(n - 1)))));
					}
				}
			}

			// The last metres of a lane, from s on its straight line round to arrive square on a tile's socket; forward: the tile
			// lies on towards b. Its first points are the straight's, its last the socket's, so both ends meet exactly
			void WayEase(Vector3 aWorld, Vector3 bWorld, float s, Vector3 socket, Vector3 facing, bool forward, float[] offsets, string label)
			{
				Vector3 p0 = Junctions.AtNode(surface, aWorld, bWorld, s, 0);
				float length = (socket - p0).magnitude;
				Vector3 up0 = surface.Up(p0), upS = surface.Up(socket);
				Vector3 heading = (Junctions.AtNode(surface, aWorld, bWorld, s + 1, 0) - p0).normalized * (forward ? 1 : -1);
				Vector3 left = (Junctions.AtNode(surface, aWorld, bWorld, s, 1) - p0).normalized;
				float side = Vector3.Dot(Vector3.Cross(up0, heading), left) >= 0 ? 1 : -1;
				Vector3 acrossS = Vector3.Cross(upS, -facing).normalized * side;
				Vector3 c1 = p0 + heading * (length * Junctions.EaseHandle), c2 = socket + facing * (length * Junctions.EaseHandle);
				int n = Mathf.Max(3, Mathf.CeilToInt(length / PathStep) + 1);
				for (int o = 0; o < offsets.Length; o++)
				{
					pieces.Add((o == 0 ? label : "", EdgeKind.Lane, directions.Count, n, length));
					for (int i = 0; i < n; i++)
					{
						float t = i / (float)(n - 1), u = 1 - t;
						Vector3 point = u * u * u * p0 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t * t * t * socket;
						Vector3 tangent = 3 * u * u * (c1 - p0) + 6 * u * t * (c2 - c1) + 3 * t * t * (socket - c2);
						Vector3 across = i == n - 1 ? acrossS : Vector3.Cross(surface.Up(point), tangent).normalized * side;
						directions.Add(surface.Foot(i == 0 ? Junctions.AtNode(surface, aWorld, bWorld, s, offsets[o]) : point + across * offsets[o]));
					}
				}
			}

			// A crossing built right beside one refused has no way running on to it: refused too, the way stopped at both
			void DropCrowded(List<(int crossing, float start, float end)> built, List<(float start, float end)> refused)
			{
				for (int i = built.Count - 1; i >= 0; i--)
				{
					(int crossing, float start, float end) = built[i];
					if (refused.Exists(r => r.start < end + 1 && r.end > start - 1))
					{
						deadEnds.Add(surface.At(directions[crossings[crossing].from], surface.Level(plan.seed)));
						crossings.RemoveAt(crossing);
						crossingWays.RemoveAt(crossing);
					}
				}
			}

			// A crossing's points along its way's middle from gapStart to gapEnd (m from a), a point every step metres, its
			// last in b's frame when it reaches the way's end (end); returns how many
			int CrossingPoints(Vector3 aWorld, Vector3 bWorld, float total, float gapStart, float gapEnd, float end, float step)
			{
				int n = Mathf.Max(2, Mathf.CeilToInt((gapEnd - gapStart) / step) + 1);
				Vector3 p0 = Junctions.AtNode(surface, aWorld, bWorld, gapStart, 0);
				Vector3 p1 = gapEnd >= end ? Junctions.AtNode(surface, bWorld, aWorld, total - gapEnd, 0) : Junctions.AtNode(surface, aWorld, bWorld, gapEnd, 0);
				for (int i = 0; i < n; i++)
				{
					directions.Add(surface.Foot(Vector3.Lerp(p0, p1, i / (float)(n - 1))));
				}
				return n;
			}

			int paths = 0;
			int borders = 0;
			for (int k = 0; k < count; k++)
			{
				Vector2 a = plan.corners[k];
				Vector2 b = plan.corners[(k + 1) % count];
				bool isLane = plan.edges[k] == EdgeKind.Lane;

				// The lane's path, by the lower-numbered cell: its two sides and its middle, from where it leaves one corner's
				// junction to where it meets the next's (the plan's lane ends: Junctions); a plan without them carries it on
				// half its width past each corner, the paths overlapping there
				// It runs between its corners' nodes, which are merged junctions where corners lay too close (WorldLanes.Merged);
				// one merged away has nothing left to lay, and nor has one a town's way has taken over (its ends NaN)
				if (isLane && cell < plan.neighbours[k] && plan.NodeAt(k) != plan.NodeAt((k + 1) % count) && (plan.laneEnds == null || !float.IsNaN(plan.laneEnds[k].x)))
				{
					Vector2 ends = plan.laneEnds != null ? plan.laneEnds[k] : new Vector2(-lane / 2, -lane / 2);
					Vector3 aWorld = plan.ToWorld(plan.NodeAt(k)), bWorld = plan.ToWorld(plan.NodeAt((k + 1) % count));
					float total = Junctions.Distance(surface, aWorld, bWorld);
					float laneStart = ends.x, laneEnd = total - ends.y;
					// Broken at every crossing, which is a piece of its own: a bridge where it leaves the ground (over a river or a
					// cutting), a level crossing's panels over the rails on the level
					List<(float start, float end)> gaps = new List<(float, float)>();
					List<(float start, float end)> refusedGaps = new List<(float, float)>();
					List<(int crossing, float start, float end)> builtGaps = new List<(int, float, float)>();
					foreach (CellCrossing crossing in plan.crossings)
					{
						if (crossing.edge != k)
						{
							continue;
						}
						bool bridge = crossing.kind == LaneCrossing.Ford || crossing.kind == LaneCrossing.LaneBridge || crossing.kind == LaneCrossing.OverBridge;
						float half = crossing.span / 2;
						string name = bridge ? $"Bridge {crossings.Count + 1}" : crossing.kind == LaneCrossing.LevelCrossing ? $"Level crossing {crossings.Count + 1}" : null;
						bool refused = crossing.kind == LaneCrossing.Refused;
						if (name == null && !refused || !Gap(surface, aWorld, bWorld, plan.ToWorld(crossing.centre), half, laneStart, laneEnd, out float gapStart, out float gapEnd))
						{
							continue;
						}
						// (one reaching the way's end has no straight run onto it, at a junction or a bend)
						if (refused || gapStart <= laneStart || gapEnd >= laneEnd)
						{
							refusedGaps.Add(StopShort(gapStart, gapEnd, laneStart, laneEnd));
							gaps.Add(refusedGaps[refusedGaps.Count - 1]);
							deadEnds.Add(plan.ToWorld(crossing.centre));
							continue;
						}
						gaps.Add((gapStart, gapEnd));
						builtGaps.Add((crossings.Count, gapStart, gapEnd));
						crossings.Add((name, crossing.kind, directions.Count, CrossingPoints(aWorld, bWorld, total, gapStart, gapEnd, laneEnd, bridge ? 2 : 1), lane,
							bridge ? float.NaN : WayCrossings.TrackAt(plan, crossing.centre)));
						crossingWays.Add((Junctions.AtNode(surface, aWorld, bWorld, laneStart, 0), Junctions.AtNode(surface, bWorld, aWorld, total - laneEnd, 0), 0));
					}
					DropCrowded(builtGaps, refusedGaps);
					// What the join tiles took out, and the ease round onto each socket
					foreach (CellWayGap cut in plan.wayGaps)
					{
						if (cut.edge != k)
						{
							continue;
						}
						// (a way already square on its socket still gets a little ease, so it ends on the socket exactly)
						float from = cut.start, to = cut.end;
						if (cut.hasA)
						{
							from -= (Junctions.AtNode(surface, aWorld, bWorld, from, 0) - cut.socketA).magnitude < ShortestEase ? ShortestEase : 0;
							WayEase(aWorld, bWorld, from, cut.socketA, cut.facingA, true, new[] { lane / 2, 0, -lane / 2 }, $"Lane {++paths}");
						}
						if (cut.hasB)
						{
							to += (Junctions.AtNode(surface, aWorld, bWorld, to, 0) - cut.socketB).magnitude < ShortestEase ? ShortestEase : 0;
							WayEase(aWorld, bWorld, to, cut.socketB, cut.facingB, false, new[] { lane / 2, 0, -lane / 2 }, $"Lane {++paths}");
						}
						gaps.Add((from, to));
					}
					gaps.Sort((x, y) => x.start.CompareTo(y.start));
					float laid = laneStart;
					for (int g = 0; g <= gaps.Count; g++)
					{
						float stop = g < gaps.Count ? gaps[g].start : laneEnd;
						if (stop - laid >= 1)
						{
							WayStretch(aWorld, bWorld, total, laid, stop, stop >= laneEnd, new[] { lane / 2, 0, -lane / 2 }, $"Lane {++paths}");
						}
						if (g < gaps.Count)
						{
							laid = Mathf.Max(laid, gaps[g].end);
						}
					}
				}

				// This cell's border on its side, along the line the plan cut its runs on (LaneSides.BorderLine)
				EdgeSide side = plan.sides != null ? plan.sides[k] : null;
				if (side == null || side.kind == EdgeKind.None || !LaneSides.BorderLine(plan, k, out Vector2 start, out Vector2 end))
				{
					continue;
				}
				foreach (Vector2 run in side.runs)
				{
					// A long run in stretches, ends meeting, so no one stretch's meshes take long to make
					Vector2 runStart = Vector2.Lerp(start, end, run.x);
					Vector2 runEnd = Vector2.Lerp(start, end, run.y);
					int stretches = Mathf.Max(1, Mathf.CeilToInt((runEnd - runStart).magnitude / LongestStretch));
					for (int s = 0; s < stretches; s++)
					{
						Along(Vector2.Lerp(runStart, runEnd, s / (float)stretches), Vector2.Lerp(runStart, runEnd, (s + 1) / (float)stretches), $"{side.kind} {++borders}", side.kind);
					}
				}
			}
			// The town's streets, edge path and terrace paths (the inside-settlements layer), each with a planted verge
			// either side: a strip of three lines for the way, two for each verge. A street on the edge between two of
			// the town's cells is in both their plans; its key (PlaceKey, where its ends are) lets it be built once
			int ways = 0;
			foreach (CellPath way in plan.paths)
			{
				Vector2 along = way.b - way.a;
				if (along.magnitude < 1)
				{
					continue;
				}
				Vector2 dir = along.normalized;
				float half = way.width / 2;
				// From where it leaves the junction at one end to where it meets the next (the plan's ends: Junctions)
				Vector2 from = way.a + dir * way.trimA;
				Vector2 to = way.b - dir * way.trimB;
				Vector3 aWorld = plan.ToWorld(way.a), bWorld = plan.ToWorld(way.b);
				float total = Junctions.Distance(surface, aWorld, bWorld);
				string key = PlaceKey(aWorld, bWorld);
				string name = WayName(way.kind);
				// Broken, verges too, at every crossing, which is a piece of its own as wide as the way and its verges: a bridge
				// over a river, a level crossing's panels over the rails on the level (over a tunnel or under a viaduct there
				// is nothing to do). The crossing is built by the cell its middle lies in
				List<(float start, float end)> gaps = new List<(float, float)>();
				List<(float start, float end)> refusedGaps = new List<(float, float)>();
				List<(int crossing, float start, float end)> builtGaps = new List<(int, float, float)>();
				foreach (WayCrossings.Meeting meeting in WayCrossings.Along(plan, from, to))
				{
					if (meeting.structure)
					{
						continue;
					}
					float reach = meeting.river ? meeting.span / 2 : meeting.Panels(way.width + 2 * Verge) / 2;
					if (!Gap(surface, aWorld, bWorld, plan.ToWorld(meeting.centre), reach, way.trimA, total - way.trimB, out float gapStart, out float gapEnd))
					{
						continue;
					}
					// A river's bridge reaching into the junction at either end (a town's walks meet its street at the bridge's
					// ends, on the banks): cut back to the junctions' patches, as long as it still spans the water
					// (a town's street bridges a river at a skew, as town bridges do: its deck runs straight along the street)
					float square = meeting.river ? WorldStreets.BridgeSine : plan.squareSine;
					if (meeting.river && meeting.trueSine >= square && (gapStart < way.trimA + BridgeClear || gapEnd > total - way.trimB - BridgeClear))
					{
						float middle = Vector2.Dot(surface.ToLocal(aWorld, plan.ToWorld(meeting.centre)), surface.ToLocal(aWorld, bWorld).normalized);
						float water = meeting.width / 2 / Mathf.Max(meeting.trueSine, 0.1f) + BridgeBank;
						// (clear of the junction's corners by the abutment's wing walls where the banks give room, else the least run)
						foreach (float run in new[] { BridgeClear, BridgeRun })
						{
							float start = Mathf.Max(gapStart, way.trimA + run), end = Mathf.Min(gapEnd, total - way.trimB - run);
							if (middle - start >= water && end - middle >= water)
							{
								gapStart = start;
								gapEnd = end;
								break;
							}
						}
					}
					// Skewed, or reaching the way's end with no straight run onto it: the way stops short each side
					if (meeting.trueSine < square || gapStart <= way.trimA || gapEnd >= total - way.trimB)
					{
						refusedGaps.Add(StopShort(gapStart, gapEnd, way.trimA, total - way.trimB));
						gaps.Add(refusedGaps[refusedGaps.Count - 1]);
						deadEnds.Add(plan.ToWorld(meeting.centre));
						continue;
					}
					gaps.Add((gapStart, gapEnd));
					// (a street along the edge between two cells is in both their plans: the point is nudged the same way in
					// both, so only one of them owns it)
					Vector3 world = plan.ToWorld(meeting.centre);
					if (!WorldStreets.Inside(plan.corners, plan.ToLocal(world + OwnerNudge)))
					{
						continue;
					}
					builtGaps.Add((crossings.Count, gapStart, gapEnd));
					crossings.Add(($"{(meeting.river ? name + " bridge" : "Level crossing")} {crossings.Count + 1}", meeting.river ? LaneCrossing.LaneBridge : LaneCrossing.LevelCrossing, directions.Count,
						CrossingPoints(aWorld, bWorld, total, gapStart, gapEnd, total - way.trimB, meeting.river ? 2 : 1), way.width + 2 * Verge, meeting.track));
					crossingWays.Add((Junctions.AtNode(surface, aWorld, bWorld, way.trimA, 0), Junctions.AtNode(surface, bWorld, aWorld, way.trimB, 0), Verge));
				}
				DropCrowded(builtGaps, refusedGaps);
				gaps.Sort((x, y) => x.start.CompareTo(y.start));
				// A strip of lines at these offsets from the way's middle, from start to end (m from its first end) less the
				// gaps, each stretch its own piece (keyed by its order, so every cell cuts it the same)
				void Lines(float start, float end, float[] offsets, string label)
				{
					float laid = start;
					int part = 0;
					for (int g = 0; g <= gaps.Count; g++)
					{
						float stop = g < gaps.Count ? Mathf.Min(end, gaps[g].start) : end;
						if (stop - laid >= 1)
						{
							WayStretch(aWorld, bWorld, total, laid, stop, stop >= end, offsets, label.Replace("#", $"#{part}"));
							part++;
						}
						if (g < gaps.Count)
						{
							laid = Mathf.Max(laid, gaps[g].end);
						}
					}
				}
				ways++;
				Lines(way.trimA, total - way.trimB, new[] { half, 0, -half }, $"{name} {ways}|{key}#");
				// Only a street's edges are drawn, its kerb (PathStyle.DrawsEdge): any other way's verge is the ground's own, which meets
				// its paving and colours itself (a river walk's has no width either: Socket.RiverWalk); its crossings keep theirs
				bool edged = Heliopause.GeometryNodes.PathStyle.DrawsEdge(WorldStreets.SocketOf(way.kind));
				foreach (float side in new[] { 1f, -1f })
				{
					if (!edged)
					{
						break;
					}
					// Each verge from where its side leaves a junction, so it neither runs into a crossing way's paving
					// nor stops short along a way running straight on; at a lone end, to the paving's end, where EndCap closes it
					float start = way.trimA < 0 && !way.hasA ? way.trimA : side > 0 ? way.vergeA.x : way.vergeA.y;
					float end = total - (way.trimB < 0 && !way.hasB ? way.trimB : side > 0 ? way.vergeB.x : way.vergeB.y);
					// (named for its way, so a street's is its kerb: StripColour)
					Lines(start, end, new[] { side * half, side * (half + Verge) }, $"Verge {ways} of {name}|{key}#{(side > 0 ? "L" : "R")}");
				}
				// A lone end (no junction there, no tile: its paving runs half its width past its node) closed across by its edge,
				// as a cul-de-sac's kerb is
				if (edged && way.trimA < 0 && !way.hasA)
				{
					EndCap(aWorld, bWorld, way.trimA, way.trimA - Verge, half + Verge, $"Verge {ways} of {name}|{key}#capA");
				}
				if (edged && way.trimB < 0 && !way.hasB)
				{
					EndCap(aWorld, bWorld, total - way.trimB, total - way.trimB + Verge, half + Verge, $"Verge {ways} of {name}|{key}#capB");
				}
				// The last metres onto a join tile's socket at either end (TilePicker), the way and each verge eased round together,
				// keyed by the socket's place, so every cell holding the way lays it once
				foreach ((bool has, float s, Vector3 socket, Vector3 facing, bool forward) in new[]
				{
					(way.hasA, way.trimA, way.socketA, way.facingA, false), (way.hasB, total - way.trimB, way.socketB, way.facingB, true),
				})
				{
					if (!has)
					{
						continue;
					}
					string at = PlaceKey(socket, socket);
					WayEase(aWorld, bWorld, s, socket, facing, forward, new[] { half, 0, -half }, $"{name} {ways}|{key}#e{at}");
					if (edged)
					{
						WayEase(aWorld, bWorld, s, socket, facing, forward, new[] { half, half + Verge }, $"Verge {ways} of {name}|{key}#e{at}L");
						WayEase(aWorld, bWorld, s, socket, facing, forward, new[] { -half, -(half + Verge) }, $"Verge {ways} of {name}|{key}#e{at}R");
					}
				}
			}
			// The patches where lanes meet, at the corners this cell owns: the corner, then the outline round it, laid as a
			// fan from the corner
			int junctions = 0;
			foreach (CellJunction junction in plan.junctions)
			{
				// (named so its colour follows: a town's paving, or a lane's earth; a town's patch is in the plan of every
				// cell with a way there, and laid once, by its place, as the ways are)
				Vector3 node = plan.ToWorld(junction.points[0]);
				string place = junction.paved ? $"|j{PlaceKey(node, node)}" : "";
				// (a pack before kinds were kept: the ways meeting there say which leads)
				PathKind junctionKind = junction.kind != PathKind.None ? junction.kind : LeadingWay(plan, junction.points[0]);
				// (a verge corner is drawn only for a street's kerb: a planted verge is the ground's own, PathStyle.DrawsEdge)
				if (junction.paved && junction.edge && !Heliopause.GeometryNodes.PathStyle.DrawsEdge(WorldStreets.SocketOf(junctionKind)))
				{
					continue;
				}
				string junctionName = !junction.paved ? "Junction" : junction.edge ? $"Verge corner of {WayName(junctionKind)}" : $"{WayName(junctionKind)} junction";
				pieces.Add(($"{junctionName} {++junctions}{place}", EdgeKind.Lane, directions.Count, junction.points.Length, 0));
				foreach (Vector2 p in junction.points)
				{
					directions.Add(surface.Foot(plan.ToWorld(p)));
				}
			}
			if (plan.farm != null)
			{
				int border = 0;
				foreach ((Vector2 a, Vector2 b, EdgeKind kind) in plan.farm.borders)
				{
					Along(a, b, $"Field {kind} {++border}", kind);
				}
				int track = 0;
				foreach (FarmYard yard in plan.farm.yards)
				{
					Vector2 start = yard.TrackStart, end = yard.gate;
					float length = (end - start).magnitude - lane / 2;
					Vector3 from = plan.ToWorld(start), to = plan.ToWorld(start + (end - start).normalized * length);
					WayStretch(from, to, length, 0, length, false, new[] { FarmPlanner.TrackWidth / 2, 0, -FarmPlanner.TrackWidth / 2 }, $"Farm Track {++track}");
				}
			}
			int featureStart = directions.Count;
			foreach (CellFeature feature in plan.features)
			{
				directions.Add(surface.Foot(plan.ToWorld(feature.at)));
			}
			// The railway, in runs of a few of the plan's points, each run's last point the next one's first so it carries on:
			// on its bed where the plan's ground edit sets its height (a cutting, a bank or the level), otherwise on a viaduct
			// or in a tunnel (told apart once the ground is known). Its points go after the features' among the directions
			List<(string what, int from, int count, float[] heights, bool structure, bool bore, List<(int at, int point)> piers)> rails = new List<(string, int, int, float[], bool, bool, List<(int, int)>)>();
			foreach (CellPiece piece in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null)
				{
					continue;
				}
				int n = piece.points.Length;
				int start = 0;
				bool Bored(int k) => piece.bore != null && piece.bore[k];
				bool Raised(int k) => float.IsNaN(piece.editHeight[k]) && !Bored(k);
				while (start < n - 1)
				{
					bool bored = Bored(start) && start + 1 < n && Bored(start + 1);
					bool structure = !bored && Raised(start);
					int longest = bored ? BoreRunPoints : TrackRunPoints;
					int end = start;
					while (end + 1 < n && end - start + 1 < longest && Bored(end + 1) == bored && (bored || Raised(end + 1) == structure))
					{
						end++;
					}
					// Reaching one point into the next kind, so the track meets the deck where the line leaves its bed, and runs
					// to a portal's face; a bore stops at its own last point, the face at its far end
					if (!bored && end + 1 < n && (Bored(end + 1) || Raised(end + 1) != structure))
					{
						end++;
					}
					if (end > start)
					{
						float[] runHeights = new float[end - start + 1];
						List<(int at, int point)> piers = new List<(int, int)>();
						for (int k = start; k <= end; k++)
						{
							runHeights[k - start] = piece.track[k];
							// A pier wherever its height asks for one (RailPiers, once the ground is known), a run's last left to the
							// next run but at the piece's end; none on a short span (a lane's underpass), which the deck carries alone
							if (structure && Raised(k) && (piece.firstPoint + k) % RailPiers.ColumnEvery == 0 && (k < end || k == n - 1) && Stretch(piece.editHeight, k) > ShortSpan)
							{
								piers.Add((k - start, piece.firstPoint + k));
							}
						}
						rails.Add(($"{(bored ? "Bore" : structure ? "Viaduct" : "Track")} {rails.Count + 1}", directions.Count, runHeights.Length, runHeights, structure, bored, piers));
						for (int k = start; k <= end; k++)
						{
							directions.Add(surface.Foot(plan.ToWorld(piece.points[k])));
						}
					}
					// The next run starts where this one ends
					start = end > start ? end : end + 1;
				}
			}
			// A crossing left with no way running straight on at an end (what would meet it was cut away by something else)
			// isn't built: the way stops short of it there and the other side
			List<Vector3> stretchEnds = new List<Vector3>();
			for (int p = 0; p + 2 < pieces.Count; p++)
			{
				if (pieces[p].kind == EdgeKind.Lane && pieces[p].what != "" && !pieces[p].what.StartsWith("Verge") && pieces[p + 1].what == "" && pieces[p + 2].what == "")
				{
					stretchEnds.Add(directions[pieces[p + 1].from]);
					stretchEnds.Add(directions[pieces[p + 1].from + pieces[p].count - 1]);
				}
			}
			bool Meets(Vector3 end, int crossing)
			{
				return stretchEnds.Exists(e => (e - end).sqrMagnitude < NearlyTheSame) ||
				       crossings.Exists(o => o.from != crossings[crossing].from && ((directions[o.from] - end).sqrMagnitude < NearlyTheSame || (directions[o.from + o.count - 1] - end).sqrMagnitude < NearlyTheSame));
			}
			for (int i = crossings.Count - 1; i >= 0; i--)
			{
				(string _, LaneCrossing _, int from, int n, float _, float _) = crossings[i];
				if (!Meets(directions[from], i) || !Meets(directions[from + n - 1], i))
				{
					deadEnds.Add(surface.At(directions[from], surface.Level(plan.seed)));
					crossings.RemoveAt(i);
					crossingWays.RemoveAt(i);
				}
			}
			return new Prepared { plan = plan, pieces = pieces, directions = directions, featureStart = featureStart, rails = rails, crossings = crossings, crossingWays = crossingWays, deadEnds = deadEnds };
		}

		private IEnumerator Build(int cell, GameObject holder)
		{
			// Read and laid out on a worker (its own reader), waited for a frame at a time
			// (with the fine ground, its neighbours' too: their paths reach over its ground)
			int[] around = ground ? Neighbours(cell) : new int[0];
			List<(int cell, Prepared prepared)> others = new List<(int, Prepared)>();
			System.Threading.Tasks.Task<Prepared> task = System.Threading.Tasks.Task.Run(() =>
			{
				lock (workerReader)
				{
					foreach (int n in around)
					{
						others.Add((n, Prepare(workerReader, n)));
					}
					return Prepare(workerReader, cell);
				}
			});
			while (!task.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (task.IsFaulted)
			{
				Debug.LogWarning($"Layout edges: cell {cell} couldn't be read: {task.Exception?.GetBaseException().Message}");
				yield break;
			}
			part.Restart();
			Prepared prepared = task.Result;
			CellPlan plan = prepared.plan;
			List<(string what, EdgeKind kind, int from, int count, float length)> pieces = prepared.pieces;
			List<Vector3> directions = prepared.directions;
			int featureStart = prepared.featureStart;
			if (directions.Count == 0)
			{
				yield break;
			}

			// The ground at every point (metres from the planet's centre), then each piece
			Spent(0);
			// The ground asked of the planet's shape without waiting (the GPU answers a frame or two later), the layout's
			// edits made on it on a worker, the frames carrying on meanwhile
			lastStep = $"cell {cell}, asking the ground for {directions.Count} points";
			Vector3[] directionArray = directions.ToArray();
			float[] heights = null;
			bool answered = false;
			host.AskHeights(directionArray, got =>
			{
				heights = got;
				answered = true;
			});
			Spent(1);
			while (!answered)
			{
				yield return FrameBudget.Wait;
			}
			part.Restart();
			if (heights == null)
			{
				Debug.LogWarning($"Layout edges: cell {cell}'s ground couldn't be read");
				yield break;
			}
			System.Threading.Tasks.Task edit = System.Threading.Tasks.Task.Run(() => host.Edit(directionArray, heights));
			while (!edit.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			part.Restart();
			float scale = host.Scale;
			Vector3[] points = new Vector3[directionArray.Length];
			// The top of the paths at each point (from the planet's centre): the ground and the lift they are laid with, which
			// a crossing's ends meet exactly
			float[] tops = new float[points.Length];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = host.Surface.At(directionArray[i], heights[i] * scale);
				tops[i] = host.Surface.Level(points[i]) + (ground ? LaidLift : PathLift);
			}
			if (ground)
			{
				// On the fine ground as drawn (flat between its points, not the height function's curve), sunk a little so a
				// wall's or a hedge's foot meets it all the way between its own points
				LayoutCellGround.GroundSurface footing = ground.Surface();
				Matrix4x4 unitToBody = ground.UnitToBody;
				Task<Vector3[]> standing = Task.Run(() =>
				{
					Vector3[] feet = new Vector3[directionArray.Length];
					for (int i = 0; i < feet.Length; i++)
					{
						feet[i] = footing.GroundAt(directionArray[i], out Vector3 at, out Vector3 _) ? at : Vector3.zero;
					}
					return feet;
				});
				while (!standing.IsCompleted)
				{
					yield return FrameBudget.Wait;
				}
				part.Restart();
				if (!standing.IsFaulted)
				{
					for (int i = 0; i < points.Length; i++)
					{
						if (standing.Result[i] != Vector3.zero)
						{
							Vector3 at = unitToBody.MultiplyPoint3x4(standing.Result[i]);
							tops[i] = host.Surface.Level(at) + LaidLift;
							points[i] = at - host.Surface.Up(at) * Sink;
						}
					}
				}
			}
			Spent(1);
			yield return null;
			part.Restart();
			// With the fine ground the strips are laid on it once all are known (on a worker); without it each is a strip
			// at its own points
			List<(string label, Color colour, int[] lines, int n, Vector3[] directions)> strips = new List<(string, Color, int[], int, Vector3[])>();
			HashSet<string> laidWays = new HashSet<string>();
			for (int p = 0; p < pieces.Count; p++)
			{
				(string what, EdgeKind kind, int from, int n, float length) = pieces[p];
				if (kind == EdgeKind.Lane)
				{
					// A strip is its lines of points one after another (a way's three, a verge's two), the first named
					List<int> lines = new List<int> { from };
					while (p + 1 < pieces.Count && pieces[p + 1].what == "")
					{
						lines.Add(pieces[++p].from);
					}
					string label = what;
					int bar = what.IndexOf('|');
					if (bar >= 0)
					{
						// A town's way or verge: built once, by the first cell to reach it
						(string key, string other) = Keys(what, bar);
						label = what.Substring(0, bar);
						if (ground)
						{
							// (laid by every cell it lies over, each its own part, once each)
							if (!Fresh(laidWays, key, other))
							{
								continue;
							}
						}
						else
						{
							if (!Fresh(builtWays, key, other))
							{
								continue;
							}
							if (!waysOf.TryGetValue(cell, out List<string> keys))
							{
								waysOf[cell] = keys = new List<string>();
							}
							keys.Add(key);
							keys.Add(other);
						}
					}
					lastStep = $"cell {cell}, the path {label}";
					Color colour = StripColour(label, ProvinceOf(plan));
					if (lines.Count == 1 && !ground)
					{
						continue;
					}
					if (ground)
					{
						strips.Add((label, colour, lines.ToArray(), n, directionArray));
						continue;
					}
					Path(holder.transform, points, lines.ToArray(), n, label, colour);
					Spent(2);
					yield return null;
					part.Restart();
				}
				else
				{
					lastStep = $"cell {cell}, {what}, {n} points";
					IEnumerator run = Run(holder.transform, kind == EdgeKind.Wall ? wall : kind == EdgeKind.Hedge ? hedge : garden, kind, points, from, n, what,
						materials: kind == EdgeKind.Fence ? FenceMaterials : kind == EdgeKind.Wall ? WallMaterials : HedgeMaterials);
					while (run.MoveNext())
					{
						Spent(kind == EdgeKind.Hedge ? 4 : 3);
						yield return run.Current;
						part.Restart();
					}
					Spent(kind == EdgeKind.Hedge ? 4 : 3);
					yield return null;
					part.Restart();
				}
			}
			// The railway at the plan's height: the track on its bed (cut or banked to it); where the plan leaves the ground
			// alone, a viaduct with piers down to the ground, even where the ground stands above the line (a river's bridge in
			// a cutting): a run left out here left a hole in the track that the train drove on through; tunnels are bores
			// (the plan's track heights are metres above the base surface: as the height pass gives them, multiples of the
			// radius, then scaled to the body's space, as the ground's own points are)
			float bodyRadius = body.radius;
			float bodyScale = host.Scale;
			// (the river bridges' points, kept off the viaduct's deck and built from the bridge kit: LayoutEdges.RailBridges)
			Dictionary<CellSpot, RailBridgeParts> railBridges = new Dictionary<CellSpot, RailBridgeParts>();
			Dictionary<(CellPiece, int), (Vector3 rail, Vector3 ground)> railSeen = new Dictionary<(CellPiece, int), (Vector3, Vector3)>();
			foreach ((string what, int from, int count, float[] railHeights, bool structure, bool bored, List<(int at, int point)> piers) in prepared.rails)
			{
				Vector3[] railPoints = new Vector3[count];
				for (int i = 0; i < count; i++)
				{
					railPoints[i] = directionArray[from + i] * ((1 + railHeights[i] / bodyRadius) * bodyScale);
				}
				bool[] onBridge = OnRailBridges(prepared.plan, railPoints, points, directionArray, from, count, railBridges, railSeen);
				bool bridged = structure && System.Array.IndexOf(onBridge, true) >= 0;
				GeometryGraph graph = bored ? bore : structure ? viaductDeck : track;
				if (!graph)
				{
					continue;
				}
				lastStep = $"cell {cell}, {what}";
				// A deck is drawn only where the ground has dropped clear of its depth: where the line is still on the ground the
				// ordinary track carries on (a deck's parapets would stand up out of the grass and its open end show as a bar)
				Vector3[] deckPoints = railPoints;
				int deckFirst = 0, deckLast = count - 1;
				List<Vector3[]> approaches = new List<Vector3[]>();
				if (structure && track && !bridged)
				{
					DeckEnds(railPoints, points, from, out deckPoints, out deckFirst, out deckLast, approaches);
				}
				// On a river bridge the deck is drawn only where the run carries on past it, the bridge's own girder and track over the rest
				List<Vector3[]> decks = bridged ? OffBridge(railPoints, onBridge) : new List<Vector3[]> { deckPoints };
				foreach (Vector3[] approach in approaches)
				{
					IEnumerator laying = Run(holder.transform, track, EdgeKind.None, approach, 0, approach.Length, $"{what} Approach");
					while (laying.MoveNext())
					{
						Spent(3);
						yield return laying.Current;
						part.Restart();
					}
				}
				foreach (Vector3[] laid in decks)
				{
					IEnumerator run = Run(holder.transform, graph, EdgeKind.None, laid, 0, laid.Length, what, materials: bored ? boreMaterials : null, appear: !bored,
						extra: structure && !bored ? ViaductInputs(prepared.plan) : null);
					while (run.MoveNext())
					{
						Spent(3);
						yield return run.Current;
						part.Restart();
					}
				}
				if (bored && lastRun)
				{
					if (!boreMeshes.TryGetValue(cell, out List<Mesh> meshes))
					{
						boreMeshes[cell] = meshes = new List<Mesh>();
					}
					meshes.AddRange(merger.Merge(lastRun.transform, null, lastRun.layer));
					boreLamps.Add(lastRun, true);
				}
				if (structure && pier)
				{
					IEnumerator making = PierTemplate(holder);
					while (making.MoveNext())
					{
						yield return making.Current;
					}
					part.Restart();
					// (moved off the ways, rivers and other railways: LayoutEdges.Piers)
					Piers(holder.transform, prepared.plan, railPoints, directionArray, points, from, piers, deckFirst, deckLast, what, onBridge);
				}
				Spent(3);
				yield return null;
				part.Restart();
			}
			// The river bridges whose middle this cell holds, from the bridge kit
			IEnumerator bridging = RailBridges(holder, prepared.plan, railBridges, railSeen, bodyScale);
			while (bridging.MoveNext())
			{
				Spent(3);
				yield return bridging.Current;
				part.Restart();
			}
			// The tunnels' portals this cell stands them in, level on the line at their faces
			foreach (CellPortal portal in prepared.plan.portals)
			{
				if (!portal.own || !portalGraph)
				{
					continue;
				}
				lastStep = $"cell {cell}, portal";
				(string portalName, Dictionary<string, object> portalInputs) = PortalInputs(prepared.plan, portal);
				IEnumerator making = PortalTemplate(holder, portalName, portalInputs);
				while (making.MoveNext())
				{
					yield return making.Current;
				}
				part.Restart();
				Portal(holder.transform, prepared.plan, portal, portalName, bodyRadius, bodyScale);
				Spent(3);
				yield return null;
				part.Restart();
			}
			// The turnouts: the switch rails, frog and timbers where a line leaves another, the two tracks already drawn
			foreach (CellTurnout turnout in prepared.plan.turnouts)
			{
				string turnoutName = TurnoutName(turnout.radius, turnout.side);
				lastStep = $"cell {cell}, turnout";
				IEnumerator making = TurnoutTemplate(holder, turnoutName);
				while (making.MoveNext())
				{
					yield return making.Current;
				}
				part.Restart();
				Turnout(holder.transform, prepared.plan, turnout, turnoutName, bodyRadius, bodyScale);
				Spent(3);
				yield return null;
				part.Restart();
			}
			// Where the railway crosses a river on a bank or in a cutting: the culvert or the trough (a bridge is the viaduct above)
			lastStep = $"cell {cell}, river crossings";
			IEnumerator crossings = RiverCrossings(holder, prepared.plan, bodyRadius, bodyScale);
			while (crossings.MoveNext())
			{
				yield return crossings.Current;
				part.Restart();
			}
			// The join tiles this cell stands: drawn in batches, with their colliders where they have any
			foreach (CellTile tile in plan.tiles)
			{
				if (!tile.own || tiles == null)
				{
					continue;
				}
				Vector3 up = host.Surface.Up(tile.at);
				Vector3 at = host.Surface.At(host.Surface.Foot(tile.at), host.HeightOf(tile.level) * bodyScale);
				Quaternion turned = Quaternion.LookRotation(tile.forward, up);
				int kind = tile.kind;
				Heliopause.GeometryNodes.SocketKind lead = Heliopause.GeometryNodes.TileKit.Leading(tile.arms);
				bool ford = tile.depth > 0;
				if ((tile.arms != 0 || ford) && kind < tileGraphs.Length && tileGraphs[kind])
				{
					// (a tile meeting ways other than lanes: its kind in their look, made the first time one is wanted; a ford at
					// its depth)
					string province = Heliopause.GeometryNodes.PathStyle.Kerbed(lead) ? ProvinceOf(plan) : null;
					string look = ford ? $"{tileGraphs[kind].name}|{tile.depth}" : $"{tileGraphs[kind].name}|{tile.arms}|{province}";
					if (!tileLooks.TryGetValue(look, out int made))
					{
						string lookKey = TileLookKey(plan, tile, tileGraphs[kind].name, out Dictionary<string, object> inputs);
						GraphJob job = GraphJob.Start(tileGraphs[kind], inputs, Matrix4x4.identity);
						while (!job.IsDone)
						{
							yield return FrameBudget.Wait;
						}
						part.Restart();
						GeometryOutput lookOutput = job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result, realiseInstances: false) : null;
						// (drawn from this look's Ada3D bake where there is one: Ada3DBaked)
						Ada3DBaked.SwapVariant(lookOutput, $"World/Tiles/{tileGraphs[kind].name}", lookKey);
						made = lookOutput != null ? tiles.AddKit(look, lookOutput, false, ford ? PathSlots : TownSlots, true) : tile.kind;
						tileLooks[look] = made;
					}
					kind = made;
				}
				tiles.Add(cell, kind, Matrix4x4.TRS(at, turned, Vector3.one));
				GameObject solid = tiles.Colliders(kind);
				if (solid)
				{
					pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
					GameObject go = pool.Get(solid, holder.transform);
					go.name = Heliopause.GeometryNodes.TileKit.All[tile.kind].Name;
					go.transform.localPosition = at;
					go.transform.localRotation = turned;
				}
			}
			// Where the lanes cross: a bridge from bank to bank (or rim to rim of a cutting), humped a little, on a pier
			// where it stands high over a long gap; a level crossing's panels on the ballast, ramped at their ends
			for (int w = 0; w < prepared.crossings.Count; w++)
			{
				(string what, LaneCrossing kind, int from, int count, float width, float track) = prepared.crossings[w];
				bool bridge = kind != LaneCrossing.LevelCrossing;
				GeometryGraph graph = bridge ? laneBridge : levelCrossing;
				if (!graph)
				{
					continue;
				}
				Vector3[] deck = new Vector3[count];
				float span = (points[from + count - 1] - points[from]).magnitude;
				// (a level crossing level at the track's bed, not the ground, which a river beside the line may have cut)
				float level = float.IsNaN(track) ? float.NaN : host.HeightOf(track) * bodyScale;
				float[] profile = CrossingProfile(bridge, tops, from, count, span, level);
				for (int i = 0; i < count; i++)
				{
					deck[i] = host.Surface.At(directionArray[from + i], profile[i]);
				}
				lastStep = $"cell {cell}, {what}";
				// A bridge's planted edges carry a town way's verges over; a lane has none, and takes a narrow strip each side
				float verge = prepared.crossingWays[w].verge;
				// Over water, a bridge from the kit in the style its way and span choose (BridgeStyle), its deck in the way's look
				bool kit = bridgeKit && (kind == LaneCrossing.LaneBridge || kind == LaneCrossing.Ford);
				if (kit)
				{
					IEnumerator building = Run(holder.transform, bridgeKit, EdgeKind.None, deck, 0, count, what, width - 2 * verge, Mathf.Max(verge, LaneBridgeEdge), BridgeSlots,
						extra: BridgeInputs(plan, what, span, deck, points[from + count / 2], bodyScale));
					while (building.MoveNext())
					{
						Spent(3);
						yield return building.Current;
						part.Restart();
					}
					Spent(3);
					yield return null;
					part.Restart();
					continue;
				}
				IEnumerator run = bridge
					? Run(holder.transform, graph, EdgeKind.None, deck, 0, count, what, width - 2 * verge, Mathf.Max(verge, LaneBridgeEdge))
					: Run(holder.transform, graph, EdgeKind.None, deck, 0, count, what, width, materials: PathSlots);
				while (run.MoveNext())
				{
					Spent(3);
					yield return run.Current;
					part.Restart();
				}
				int middle = count / 2;
				if (bridge && span > PierFrom && pier && host.Surface.Level(deck[middle]) - host.Surface.Level(points[from + middle]) > LaneBridgeDepth + PierSink + 1)
				{
					IEnumerator making = PierTemplate(holder);
					while (making.MoveNext())
					{
						yield return making.Current;
					}
					part.Restart();
					Pier(holder.transform, deck, middle, points[from + middle], $"Pier of {what}", LaneBridgeDepth);
				}
				Spent(3);
				yield return null;
				part.Restart();
			}
			// The neighbours' paths, ways and verges too, where they reach over this cell's ground
			foreach ((int other, Prepared theirs) in others)
			{
				NeighbourStrips(theirs, other, laidWays, strips);
			}
			if (strips.Count > 0)
			{
				lastStep = $"cell {cell}, laying {strips.Count} strips on the fine ground";
				LayoutCellGround.GroundSurface surface = ground.Surface(cell);
				Matrix4x4 toBody = ground.UnitToBody;
				Task<List<(string label, LayoutCellGround.GroundSurface.Laid laid)>> laying = Task.Run(() => LayStrips(surface, strips));
				while (!laying.IsCompleted)
				{
					yield return FrameBudget.Wait;
				}
				part.Restart();
				if (laying.IsFaulted)
				{
					Debug.LogWarning($"Layout edges: cell {cell}'s strips couldn't be laid: {laying.Exception?.GetBaseException().Message}");
				}
				else if (holder)
				{
					foreach ((string label, LayoutCellGround.GroundSurface.Laid laid) in laying.Result)
					{
						if (!holder)
						{
							yield break;
						}
						LaidStrip(holder.transform, laid, toBody, label);
						if (!FrameBudget.Has(FrameBudget.Builder.Edges))
						{
							Spent(2);
							yield return null;
							part.Restart();
						}
					}
				}
				Spent(2);
				yield return null;
				part.Restart();
			}
			for (int f = 0; f < plan.features.Count; f++)
			{
				CellFeature feature = plan.features[f];
				Vector3 at = points[featureStart + f];
				Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
				Vector3 forward = Vector3.ProjectOnPlane(plan.ToWorld(feature.at + facing) - plan.ToWorld(feature.at), host.Surface.Up(at));
				Vector3 up = host.Surface.Up(at);
				string label = $"{FeatureName(feature)} {f + 1}";
				// A town building is a few dozen parts of the kit, each part's graph made once, like a tree's
				bool village = feature.kind == CellFeatureKind.VillageBuilding;
				if (village || feature.kind == CellFeatureKind.TownBuilding && Heliopause.GeometryNodes.TownForms.All[feature.species].Composed)
				{
					townPieces.Clear();
					float townHeight = village
						// (a town's or a city's building beyond the house, from the same kit: TownPlanner.Grown, CityComposer)
						? feature.size.y >= 2
							? Heliopause.GeometryNodes.CityComposer.Compose(Heliopause.GeometryNodes.Provinces.Names[feature.species], (Heliopause.GeometryNodes.CityComposer.Form)((int)feature.size.y - 2), feature.size.x, feature.size.z, feature.seed, feature.warmth, feature.wetness, townPieces, feature.scale)
							: Heliopause.GeometryNodes.VillageComposer.Compose(Heliopause.GeometryNodes.Provinces.Names[feature.species], feature.size.x, feature.size.z, feature.seed, feature.warmth, feature.wetness, townPieces)
						: Heliopause.GeometryNodes.TownComposer.Compose(Heliopause.GeometryNodes.TownForms.All[feature.species].Name, feature.size.x, feature.size.z, (int)feature.size.y, feature.seed, townPieces);
					bool skyTower = IsSkyTower(feature, village);
					foreach (Heliopause.GeometryNodes.TownPiece piece in townPieces)
					{
						string kitGraph = PartKit(piece.Part, village, skyTower);
						if (featureKits.ContainsKey(kitGraph))
						{
							continue;
						}
						lastStep = $"cell {cell}, starting {kitGraph}'s job";
						if (!featureGraphs.TryGetValue(kitGraph, out GeometryGraph partGraph))
						{
							// (a sky tower's stretched part without its levels: the near model, drawn to the tiles' reach)
							featureGraphs[kitGraph] = partGraph = kitGraph != PartGraph(piece.Part, village) ? FeatureGraph(PartGraph(piece.Part, village)) : PartGraphWithLevels(piece.Part, village);
						}
						GraphJob partJob = partGraph ? GraphJob.Start(partGraph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true) : null;
						while (partJob != null && !partJob.IsDone)
						{
							yield return FrameBudget.Wait;
						}
						part.Restart();
						GeometryOutput partOutput = partJob != null && partJob.Result != null && partJob.Failure == null ? GeometryOutput.From(partJob.Result) : null;
						// (a part modelled in Ada3D and baked is drawn in place of the graph's near model: Ada3DBaked)
						Ada3DBaked.Swap(partOutput, PartGraph(piece.Part, village));
						featureKits[kitGraph] = partOutput != null ? tiles.AddKit(kitGraph, partOutput, true, BuildingMaterials, true) : -1;
						yield return null;
						part.Restart();
					}
					// The pieces that stand on the ground by themselves (a barrel, a raised bed, a pergola: VillageKit.StandsOnGround), each
					// set on the fine ground under itself, read on a worker as the plan's own points were. The building is one point's
					// height; without this they float or bury as the ground falls or rises across its plot
					townDrops.Clear();
					if (village && ground)
					{
						Matrix4x4 standsAt = Matrix4x4.TRS(at, Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.up), up), Vector3.one);
						List<int> standing = new List<int>();
						List<Vector3> feet = new List<Vector3>();
						for (int i = 0; i < townPieces.Count; i++)
						{
							if (Heliopause.GeometryNodes.VillageKit.StandsOnGround(townPieces[i]))
							{
								standing.Add(i);
								feet.Add(standsAt.MultiplyPoint3x4(new Vector3(townPieces[i].At.x, 0, townPieces[i].At.z)));
							}
						}

						if (standing.Count > 0)
						{
							Vector3 upHere = up;
							GroundFit.Ground fine = FineGround();
							Task<float[]> reading = Task.Run(() =>
							{
								float[] drops = new float[feet.Count];
								for (int k = 0; k < drops.Length; k++)
								{
									// (the building's point is already sunk; the piece is sunk as much into its own ground)
									float rise = GroundFit.Drop(feet[k], upHere, fine, MostDrop);
									drops[k] = rise == 0 ? 0 : rise - Sink;
								}

								return drops;
							});
							while (!reading.IsCompleted)
							{
								yield return FrameBudget.Wait;
							}

							part.Restart();
							if (!reading.IsFaulted)
							{
								for (int i = 0; i < townPieces.Count; i++)
								{
									townDrops.Add(0);
								}

								int footing = Heliopause.GeometryNodes.VillageKit.Of("Foundation");
								for (int k = 0; k < standing.Count; k++)
								{
									float drop = Mathf.Abs(reading.Result[k]) <= MostDrop ? reading.Result[k] : 0;
									townDrops[standing[k]] = drop;
									// A spread piece's own footing (CityComposer.PieceFoot: the foundation part at the piece's own place) goes
									// with it, or it would stand up through a piece that has gone down
									Vector3 place = townPieces[standing[k]].At;
									for (int i = 0; i < townPieces.Count; i++)
									{
										Vector3 other = townPieces[i].At;
										if (townPieces[i].Part == footing && Mathf.Abs(other.y) < 0.01f && Mathf.Abs(other.x - place.x) < 0.01f && Mathf.Abs(other.z - place.z) < 0.01f)
										{
											townDrops[i] = drop;
										}
									}
								}
							}
						}
					}

					TownBuilding(cell, holder.transform, label, feature, townHeight, at, forward, up, village);
					Spent(5);
					yield return null;
					part.Restart();
					continue;
				}
				// A tree or signpost not seen before: its graph evaluated on a worker (GraphJob), waited for a frame at a
				// time, its meshes made once into a kind of the tiles; every one after is another of that kind
				string key = FeatureKey(feature, label, out string graphName, out int variant);
				bool kitShadows = feature.kind != CellFeatureKind.Signpost && feature.kind != CellFeatureKind.WildPlant && (feature.kind != CellFeatureKind.CropPatch || feature.species >= (byte)FieldCrop.Greenhouse);
				Material[] kitMaterials = feature.kind is CellFeatureKind.FarmBuilding or CellFeatureKind.AncientSite or CellFeatureKind.Hero ? BuildingMaterials
					: feature.kind == CellFeatureKind.WildPlant ? PlantMaterials : feature.kind == CellFeatureKind.CropPatch ? FarmPlanner.Dappled((FieldCrop)feature.species) ? PlantMaterials : BuildingMaterials : null;
				bool kitPart = feature.kind is CellFeatureKind.SolarStem or CellFeatureKind.SolarHead or CellFeatureKind.SolarPetal or CellFeatureKind.SolarTruss;
				float kitMost = feature.kind is CellFeatureKind.CropPatch or CellFeatureKind.WildPlant ? LayoutTiles.PaintedReach : 0;
				if (!featureKits.ContainsKey(key))
				{
					if (!featureGraphs.TryGetValue(graphName, out GeometryGraph graph))
					{
						featureGraphs[graphName] = graph = feature.kind == CellFeatureKind.FarmBuilding ? FarmBuildingGraph(feature.species)
							: feature.kind is CellFeatureKind.AncientSite or CellFeatureKind.Hero ? GameAssets.Load<GeometryGraph>(graphName) : graphName.StartsWith("Trees/") ? TreeGraph(graphName) : FeatureGraph(graphName);
					}
					lastStep = $"cell {cell}, starting {key}'s job";
					// (a hero's civic building stands on a flat ground of its own, its pad levelled under it in the world)
					GraphJob job = graph ? GraphJob.Start(graph, FeatureInputs(feature, variant), Matrix4x4.identity, null, true, null, feature.kind == CellFeatureKind.Hero ? Heroes.Ground : null) : null;
					while (job != null && !job.IsDone)
					{
						yield return FrameBudget.Wait;
					}
					part.Restart();
					lastStep = $"cell {cell}, {key}'s kit";
					bool made = job != null && job.Result != null && job.Failure == null;
					GeometryOutput featureOutput = made ? GeometryOutput.From(job.Result) : null;
					// (a model converted to Ada3D and baked is drawn in place of its graph's near model: the bake of this very
					// variant where there is one, a hero's fitted to its plot: Ada3DBaked)
					bool onPlot = feature.kind == CellFeatureKind.Hero && (HeroForm)feature.species <= HeroForm.Sculpture;
					Ada3DBaked.SwapVariant(featureOutput, graphName, key, onPlot ? feature.size.x : 0, onPlot ? feature.size.z : 0);
					featureKits[key] = made ? tiles.AddKit(key, featureOutput, kitShadows, kitMaterials, kitPart, kitMost) : -1;
					if (made && HasGroundMarks(featureOutput))
					{
						groundOutputs[key] = featureOutput;
					}

					yield return null;
					part.Restart();
				}
				lastStep = $"cell {cell}, feature {f + 1} ({feature.kind}, species {feature.species})";
				// A model that marks ground parts (Majeric, 2026-11-19: "I should be able to place the model on any terrain and have
				// that portion of it dynamically conform"): this placing's own copy of its meshes, the marked vertices moved to the
				// fine ground under them by the routine the Model Review's bench uses (GroundFit), the ground read on a worker.
				// Made once for the placing and found again when its cell is built again
				string fittedKey = null;
				if (ground && groundOutputs.TryGetValue(key, out GeometryOutput marked))
				{
					fittedKey = $"{key} on its ground in {cell}/{f}";
					if (!featureKits.ContainsKey(fittedKey))
					{
						Matrix4x4 stands = Matrix4x4.TRS(at, Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.up), up), Vector3.one * feature.scale);
						List<(int Index, Vector3[] Vertices, List<Vector4> Marks)> toFit = new List<(int, Vector3[], List<Vector4>)>();
						for (int m = 0; m < marked.Meshes.Count; m++)
						{
							if (GroundFit.HasMarks(marked.Meshes[m].Mesh))
							{
								List<Vector4> marks = new List<Vector4>();
								marked.Meshes[m].Mesh.GetUVs(GroundFit.Channel, marks);
								toFit.Add((m, marked.Meshes[m].Mesh.vertices, marks));
							}
						}

						GroundFit.Ground fine = FineGround();
						Task<Vector3[][]> fitting = Task.Run(() =>
						{
							Vector3[][] fitted = new Vector3[toFit.Count][];
							for (int m = 0; m < fitted.Length; m++)
							{
								GroundFit.Fit(toFit[m].Vertices, toFit[m].Marks, stands, fine, out fitted[m]);
							}

							return fitted;
						});
						while (!fitting.IsCompleted)
						{
							yield return FrameBudget.Wait;
						}

						part.Restart();
						if (fitting.IsFaulted)
						{
							fittedKey = null;
						}
						else
						{
							GeometryOutput onGround = new GeometryOutput();
							onGround.Meshes.AddRange(marked.Meshes);
							onGround.Instances.AddRange(marked.Instances);
							onGround.Colliders.AddRange(marked.Colliders);
							onGround.Lights.AddRange(marked.Lights);
							onGround.Anchors.AddRange(marked.Anchors);
							onGround.Objects.AddRange(marked.Objects);
							onGround.Parts.AddRange(marked.Parts);
							for (int m = 0; m < toFit.Count; m++)
							{
								GeometryOutput.MeshPart piece = onGround.Meshes[toFit[m].Index];
								Mesh copy = Instantiate(piece.Mesh);
								copy.name = piece.Mesh.name + " (on its ground)";
								copy.hideFlags = HideFlags.DontSave;
								copy.vertices = fitting.Result[m];
								copy.RecalculateNormals();
								copy.RecalculateBounds();
								piece.Mesh = copy;
								onGround.Meshes[toFit[m].Index] = piece;
							}

							featureKits[fittedKey] = tiles.AddKit(fittedKey, onGround, kitShadows, kitMaterials, kitPart, kitMost);
						}
					}
				}

				Feature(cell, holder.transform, feature, at, forward, up, label, fittedKey);
				Spent(5);
				// (a field's patches come many to the cell, and each is only a matrix)
				if (feature.kind != CellFeatureKind.CropPatch && feature.kind != CellFeatureKind.WildPlant || f % 256 == 0)
				{
					yield return null;
				}
				part.Restart();
			}
		}

		/// The gap a refused crossing leaves in a way paved from start to end: a little past what it couldn't cross, and with
		/// no stub of a metre or two left sticking out of a junction
		private static (float start, float end) StopShort(float gapStart, float gapEnd, float start, float end)
		{
			float from = Mathf.Max(start, gapStart - DeadEndBack), to = Mathf.Min(end, gapEnd + DeadEndBack);
			return (from - start < ShortestStub ? start : from, end - to < ShortestStub ? end : to);
		}

		/// Where a crossing breaks a way (m from its node a, in a's frame): reach either side of the point it crosses at,
		/// within the way's paving from start to end; run on to the way's end where less than a metre would be left (a
		/// sliver of path would be left out, the ground bare). False when under a metre is left to cross
		public static bool Gap(ISurface surface, Vector3 aWorld, Vector3 bWorld, Vector3 centre, float reach, float start, float end, out float gapStart, out float gapEnd)
		{
			float at = Vector2.Dot(surface.ToLocal(aWorld, centre), surface.ToLocal(aWorld, bWorld).normalized);
			gapStart = Mathf.Max(start, at - reach);
			gapEnd = Mathf.Min(end, at + reach);
			if (gapStart - start < 1)
			{
				gapStart = start;
			}
			if (end - gapEnd < 1)
			{
				gapEnd = end;
			}
			return gapEnd - gapStart >= 1;
		}

		/// A crossing's curve's heights (from the planet's centre) along its points, given the top of the paths at each
		/// (surface, from its first point for count points): a bridge's deck top from the path's top at one end to the
		/// other's, humped a little; a level crossing's at the track's bed (level; NaN: the paths' top), its ends a panel's
		/// height lower so the panels' tops meet the path's there. Either way its ends are flush with the paths they join
		public static float[] CrossingProfile(bool bridge, float[] surface, int from, int count, float span, float level)
		{
			float[] heights = new float[count];
			float start = surface[from], end = surface[from + count - 1];
			float hump = Mathf.Min(MostHump, span * BridgeHump);
			for (int i = 0; i < count; i++)
			{
				float t = count > 1 ? i / (float)(count - 1) : 0;
				bool joint = i == 0 || i == count - 1;
				if (bridge)
				{
					heights[i] = Mathf.Lerp(start, end, t) + hump * 4 * t * (1 - t);
				}
				else
				{
					heights[i] = joint || float.IsNaN(level) ? surface[from + i] - PanelTop : level;
				}
			}
			return heights;
		}

		/// A level crossing's panels stand this far above its curve (RailGraphs.LevelCrossingGraph's panel section)
		public const float PanelHeight = PanelTop;

		/// How far a laid way's top stands over the ground, and a town way's verge (m): what WaySeats works to
		public const float GroundToTop = LaidLift, VergeWidth = Verge;

		/// A path's colour by what it is, from its type's look (PathStyle): a lane's rolled earth, a street's paving, an edge path's,
		/// a park path's gravel; a verge planted, a street's its kerb in the province's stone
		private static Color StripColour(string label, string province)
		{
			if (label.StartsWith("Verge"))
			{
				return label.Contains(" of Street") ? Heliopause.GeometryNodes.PathStyle.Edge(Heliopause.GeometryNodes.SocketKind.Street, province) : Heliopause.GeometryNodes.PathStyle.Verge;
			}
			Heliopause.GeometryNodes.SocketKind kind = label.StartsWith("Street") ? Heliopause.GeometryNodes.SocketKind.Street
				: label.StartsWith("Edge") ? Heliopause.GeometryNodes.SocketKind.EdgePath
				: label.StartsWith("Park") ? Heliopause.GeometryNodes.SocketKind.ParkPath
				: label.StartsWith("River walk") ? Heliopause.GeometryNodes.SocketKind.RiverWalk
				: label.StartsWith("Terrace") ? Heliopause.GeometryNodes.SocketKind.TownPath : Heliopause.GeometryNodes.SocketKind.Lane;
			return Heliopause.GeometryNodes.PathStyle.Surface(kind);
		}

		/// A town bridge cut back to its junctions keeps this much straight way onto it at each end (m: a stretch under a metre is not
		/// laid, and a bridge with no way onto it is left out), and reaches this far past
		/// the water either side at least (m)
		private const float BridgeRun = 1.2f, BridgeBank = 1;

		/// The straight way a town bridge keeps onto it where the banks give room (m): its abutment's wing walls reach 2.2 m back
		/// and a metre out (BridgeKit.Abutment), so a way joining at the junction on the bank meets the street, not the bridge's
		/// end post (2026-11-05: in the renders an edge path ran up to a stone bridge's end and stopped)
		private const float BridgeClear = 3.5f;

		/// A patch's outline cut into triangles (indices into it) by clipping ears. A fan from the node left holes where part of the
		/// outline was out of the node's view, round a skewed meeting's long corners (Majeric, 2026-11-05: a green hole in the
		/// paving where the street met the river walk)
		public static List<int> Ears(IList<Vector2> polygon)
		{
			List<int> left = new List<int>();
			for (int i = 0; i < polygon.Count; i++)
			{
				if (left.Count == 0 || (polygon[i] - polygon[left[left.Count - 1]]).sqrMagnitude > 1e-8f)
				{
					left.Add(i);
				}
			}
			if (left.Count > 1 && (polygon[left[0]] - polygon[left[left.Count - 1]]).sqrMagnitude < 1e-8f)
			{
				left.RemoveAt(left.Count - 1);
			}
			float area = 0;
			for (int i = 0; i < left.Count; i++)
			{
				area += Cross(polygon[left[i]], polygon[left[(i + 1) % left.Count]]);
			}
			float sense = area >= 0 ? 1 : -1;
			List<int> triangles = new List<int>();
			while (left.Count > 3)
			{
				bool clipped = false;
				for (int k = 0; k < left.Count && !clipped; k++)
				{
					int a = left[(k + left.Count - 1) % left.Count], b = left[k], c = left[(k + 1) % left.Count];
					if (Cross(polygon[b] - polygon[a], polygon[c] - polygon[b]) * sense <= 1e-9f)
					{
						continue;
					}
					bool blocked = false;
					foreach (int o in left)
					{
						if (o != a && o != b && o != c && Within(polygon[o], polygon[a], polygon[b], polygon[c]))
						{
							blocked = true;
							break;
						}
					}
					if (blocked)
					{
						continue;
					}
					triangles.Add(a);
					triangles.Add(b);
					triangles.Add(c);
					left.RemoveAt(k);
					clipped = true;
				}
				if (!clipped)
				{
					// (what's left lies along a line, or crosses itself: fanned, as before)
					for (int k = 1; k + 1 < left.Count; k++)
					{
						triangles.Add(left[0]);
						triangles.Add(left[k]);
						triangles.Add(left[k + 1]);
					}
					return triangles;
				}
			}
			if (left.Count == 3)
			{
				triangles.AddRange(left);
			}
			return triangles;
		}

		private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

		/// Whether a point lies inside a triangle (on an edge counts)
		private static bool Within(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
		{
			float ab = Cross(b - a, p - a), bc = Cross(c - b, p - b), ca = Cross(a - c, p - c);
			return (ab >= 0 && bc >= 0 && ca >= 0) || (ab <= 0 && bc <= 0 && ca <= 0);
		}

		/// A bridge's style by what crosses and how far (docs/world-plan.md, "Paths and where they meet"; Majeric, 2026-11-05: "All 3 based
		/// on usage and size"): a town street's to 14 m stone arches, to 40 m a white tied arch, beyond a white girder; a footpath's or a
		/// lane's to 24 m stone arches, beyond a white girder (BridgeKit.Style)
		public static int BridgeStyle(string what, float span) => what.StartsWith("Street") ? span <= 14 ? 0 : span <= 40 ? 2 : 1 : span <= 24 ? 0 : 1;

		/// The materials of a bridge from the kit: its deck's surface and edges in the paths' material (as the strips'), its
		/// planting in the plants' (BridgeKit's slots)
		private static Material[] BridgeSlots
		{
			get
			{
				if (bridgeSlots == null)
				{
					bridgeSlots = new Material[Heliopause.GeometryNodes.TileKit.PathSlot + 1];
					bridgeSlots[1] = BuildingMaterials[1];
					bridgeSlots[Heliopause.GeometryNodes.TileKit.EdgeSlot] = PathMaterial;
					bridgeSlots[Heliopause.GeometryNodes.TileKit.PathSlot] = PathMaterial;
				}
				return bridgeSlots;
			}
		}

		private static Material[] bridgeSlots;

		/// What a bridge from the kit is given: its style, how far under its deck the water and the bed lie, the way's surface and its
		/// edges (a street's kerb in the province's stone), and the province's stone for its abutments and arches
		private Dictionary<string, object> BridgeInputs(CellPlan plan, string what, float span, Vector3[] deck, Vector3 ground, float bodyScale)
		{
			float top = (host.Surface.Level(deck[0]) + host.Surface.Level(deck[deck.Length - 1])) / 2;
			Vector3 middle = (deck[0] + deck[deck.Length - 1]) / 2;
			float water = WayCrossings.RiverAt(plan, plan.ToLocal(middle), 2, out float level) ? top - host.HeightOf(level) * bodyScale : 1.6f;
			float bed = Mathf.Max(water + 0.6f, top - host.Surface.Level(ground));
			string province = ProvinceOf(plan);
			(float from, float to) = Channel(plan, deck);
			return new Dictionary<string, object>
			{
				["Style"] = BridgeStyle(what, span), ["Water"] = Mathf.Max(0.3f, water), ["Bed"] = bed,
				["Surface"] = StripColour(what, province), ["Edge"] = StripColour($"Verge of {what}", province),
				["Stone"] = Heliopause.GeometryNodes.PathStyle.Stone(province), ["Channel From"] = from, ["Channel To"] = to,
			};
		}

		/// Where a river's channel lies along a bridge's deck, from its middle (m), as its claim says (the claim rules' answer a
		/// viaduct's piers keep to: RailPierSpots.Under), so the kit's piers keep off it; (0, 0): none found. Measured on the plan,
		/// so the deck's points may be at any height or scale
		public static (float from, float to) Channel(CellPlan plan, Vector3[] deck)
		{
			Vector2[] flat = new Vector2[deck.Length];
			float length = 0;
			for (int i = 0; i < deck.Length; i++)
			{
				flat[i] = plan.ToLocal(deck[i]);
				length += i > 0 ? (flat[i] - flat[i - 1]).magnitude : 0;
			}
			float from = float.MaxValue, to = float.MinValue, along = 0;
			for (int i = 1; i < deck.Length; i++)
			{
				float step = (flat[i] - flat[i - 1]).magnitude;
				int n = Mathf.Max(1, Mathf.CeilToInt(step / 0.5f));
				for (int k = 0; k <= n; k++)
				{
					float d = along + step * k / n;
					if ((RailPierSpots.Under(plan, Vector2.Lerp(flat[i - 1], flat[i], k / (float)n)) & RailPierSpots.Hit.River) != 0)
					{
						from = Mathf.Min(from, d - length / 2);
						to = Mathf.Max(to, d - length / 2);
					}
				}
				along += step;
			}
			return to >= from ? (from, to) : (0, 0);
		}

		/// A town way's name by its kind, which its strips' colours read (StripColour)
		private static string WayName(PathKind kind) => kind switch
		{
			PathKind.Street => "Street",
			PathKind.Edge => "Edge path",
			PathKind.Park => "Park path",
			PathKind.RiverWalk => "River walk",
			_ => "Terrace path",
		};

		/// The leading kind of the town ways meeting at a node (PathStyle.Rank), so a junction's paved patch takes their look: a
		/// river walk's bend its flags, a street's crossing its paving
		private static PathKind LeadingWay(CellPlan plan, Vector2 node)
		{
			PathKind lead = PathKind.Terrace;
			int best = -1;
			foreach (CellPath path in plan.paths)
			{
				if ((path.a - node).sqrMagnitude > 0.25f && (path.b - node).sqrMagnitude > 0.25f)
				{
					continue;
				}
				int rank = Heliopause.GeometryNodes.PathStyle.Rank(WorldStreets.SocketOf(path.kind));
				if (rank > best)
				{
					best = rank;
					lead = path.kind;
				}
			}
			return best < 0 ? PathKind.Street : lead;
		}

		/// A cell's province, for its kerbs' stone: none on the ring
		private static string ProvinceOf(CellPlan plan) => plan.surface == SphereSurface.Instance ? Heliopause.GeometryNodes.Provinces.Of(plan.region, plan.seed.normalized) : null;

		/// A tile's look where it meets ways other than lanes, or lies as a ford: the values its graph is built with, and the
		/// key its bake is filed under (Ada3DBaked; Ada3DVariants lists the looks the worlds place by it). Null for a plain tile
		public static string TileLookKey(CellPlan plan, CellTile tile, string graphName, out Dictionary<string, object> inputs)
		{
			inputs = null;
			bool ford = tile.depth > 0;
			if (tile.arms == 0 && !ford)
			{
				return null;
			}
			if (ford)
			{
				inputs = new Dictionary<string, object> { ["Depth"] = tile.depth };
				return $"World/Tiles/{graphName} depth {tile.depth.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)}";
			}
			Heliopause.GeometryNodes.SocketKind lead = Heliopause.GeometryNodes.TileKit.Leading(tile.arms);
			string province = Heliopause.GeometryNodes.PathStyle.Kerbed(lead) ? ProvinceOf(plan) : null;
			inputs = new Dictionary<string, object>
			{
				["Socket"] = (int)lead, ["Arms"] = tile.arms, ["Surface"] = Heliopause.GeometryNodes.PathStyle.Surface(lead),
				["Edge"] = Heliopause.GeometryNodes.PathStyle.Edge(lead, province),
			};
			return $"World/Tiles/{graphName} arms {tile.arms} {province}";
		}

		/// A neighbour's paths, ways and verges as strips to lay (each way once, by its key), named for the cell they
		/// come from
		private static void NeighbourStrips(Prepared prepared, int other, HashSet<string> laidWays,
			List<(string label, Color colour, int[] lines, int n, Vector3[] directions)> strips)
		{
			Vector3[] directions = prepared.directions.ToArray();
			List<(string what, EdgeKind kind, int from, int count, float length)> pieces = prepared.pieces;
			for (int p = 0; p < pieces.Count; p++)
			{
				(string what, EdgeKind kind, int from, int n, float _) = pieces[p];
				if (kind != EdgeKind.Lane)
				{
					continue;
				}
				List<int> lines = new List<int> { from };
				while (p + 1 < pieces.Count && pieces[p + 1].what == "")
				{
					lines.Add(pieces[++p].from);
				}
				string label = what;
				int bar = what.IndexOf('|');
				if (bar >= 0)
				{
					(string key, string second) = Keys(what, bar);
					label = what.Substring(0, bar);
					if (!Fresh(laidWays, key, second))
					{
						continue;
					}
				}
				strips.Add(($"{label} of cell {other}", StripColour(label, ProvinceOf(prepared.plan)), lines.ToArray(), n, directions));
			}
		}

		/// What names a town's way or junction in every plan that holds it: its two ends, whichever way round, rounded on two
		/// grids half a metre apart. A plan's own frame is flat, so a way's middle came out metres apart from two plans, and
		/// 134 ways were laid twice (to-do bug-134-town-ways-are-laid). Its ends agree to 2 mm, but an end that close to a
		/// grid line can still round either way, so it counts as the same way if it matches on either grid (Fresh)
		private static string PlaceKey(Vector3 a, Vector3 b)
		{
			return $"{EndsOnGrid(a, b, 0)}~{EndsOnGrid(a, b, 0.5f)}";
		}

		private static string EndsOnGrid(Vector3 a, Vector3 b, float shift)
		{
			string first = $"{Mathf.RoundToInt(a.x + shift)},{Mathf.RoundToInt(a.y + shift)},{Mathf.RoundToInt(a.z + shift)}";
			string second = $"{Mathf.RoundToInt(b.x + shift)},{Mathf.RoundToInt(b.y + shift)},{Mathf.RoundToInt(b.z + shift)}";
			return string.CompareOrdinal(first, second) <= 0 ? $"{first};{second}" : $"{second};{first}";
		}

		/// A way's or verge's two keys, one for each of PlaceKey's grids, from its name past the bar; a verge's its own, and
		/// each part's its own
		private static (string key, string other) Keys(string what, int bar)
		{
			string kind = what.StartsWith("Verge") ? "v" : "";
			int split = what.IndexOf('~', bar);
			int part = what.IndexOf('#', split);
			int end = part < 0 ? what.Length : part;
			string rest = what.Substring(end);
			return (kind + what.Substring(bar + 1, split - bar - 1) + rest, kind + what.Substring(split + 1, end - split - 1) + rest);
		}

		/// Whether a way isn't in the set yet by either of its keys; both go in
		private static bool Fresh(HashSet<string> seen, string key, string other)
		{
			bool fresh = !seen.Contains(key) && !seen.Contains(other);
			seen.Add(key);
			seen.Add(other);
			return fresh;
		}

		/// The strips laid on the fine ground: each one's quads between its lines (two triangles each), or a junction's fan
		/// (one line), its colour carried as the attribute, cut to the ground's triangles. Pure arithmetic: on a worker
		private static List<(string label, LayoutCellGround.GroundSurface.Laid laid)> LayStrips(LayoutCellGround.GroundSurface surface,
			List<(string label, Color colour, int[] lines, int n, Vector3[] directions)> strips)
		{
			List<(string, LayoutCellGround.GroundSurface.Laid)> laid = new List<(string, LayoutCellGround.GroundSurface.Laid)>();
			List<Vector3> triangles = new List<Vector3>();
			List<Vector4> attributes = new List<Vector4>();
			foreach ((string label, Color colour, int[] lines, int n, Vector3[] directions) in strips)
			{
				triangles.Clear();
				attributes.Clear();
				Vector4 c = colour;
				if (lines.Length == 1 && !label.StartsWith("Verge corner"))
				{
					// A junction's patch: its outline (the points after its node) cut into triangles in the node's tangent plane
					int first = lines[0];
					Vector3 node = directions[first], up = node.normalized;
					Vector3 east = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized, north = Vector3.Cross(east, up);
					List<Vector2> outline = new List<Vector2>();
					for (int i = 1; i < n; i++)
					{
						Vector3 d = directions[first + i] - node;
						outline.Add(new Vector2(Vector3.Dot(d, east), Vector3.Dot(d, north)));
					}
					// (scaled to its own size: on the unit sphere a metre is a few millionths)
					float size = 1e-12f;
					foreach (Vector2 point in outline)
					{
						size = Mathf.Max(size, Mathf.Abs(point.x), Mathf.Abs(point.y));
					}
					for (int i = 0; i < outline.Count; i++)
					{
						outline[i] /= size;
					}
					List<int> ears = Ears(outline);
					for (int i = 0; i + 2 < ears.Count; i += 3)
					{
						triangles.Add(directions[first + 1 + ears[i]]);
						triangles.Add(directions[first + 1 + ears[i + 1]]);
						triangles.Add(directions[first + 1 + ears[i + 2]]);
						attributes.Add(c);
						attributes.Add(c);
						attributes.Add(c);
					}
				}
				else if (lines.Length == 1)
				{
					// An edge's corner: a fan from its first point (where the two ways' edges meet) round the rest
					int first = lines[0];
					for (int i = 1; i < n; i++)
					{
						Vector3 v0 = directions[first], v1 = directions[first + i], v2 = directions[first + (i == n - 1 ? 1 : i + 1)];
						// (the outline repeats a point where a way's edge ends at a meeting point: no triangle there; on the
						// unit sphere a square metre's triangle is about 5e-8)
						if (Vector3.Cross(v1 - v0, v2 - v0).magnitude < 3e-10f)
						{
							continue;
						}
						triangles.Add(v0);
						triangles.Add(v1);
						triangles.Add(v2);
						attributes.Add(c);
						attributes.Add(c);
						attributes.Add(c);
					}
				}
				for (int i = 0; i < n - 1 && lines.Length > 1; i++)
				{
					for (int j = 0; j < lines.Length - 1; j++)
					{
						Vector3 v00 = directions[lines[j] + i], v10 = directions[lines[j] + i + 1];
						Vector3 v01 = directions[lines[j + 1] + i], v11 = directions[lines[j + 1] + i + 1];
						triangles.Add(v00);
						triangles.Add(v10);
						triangles.Add(v01);
						triangles.Add(v01);
						triangles.Add(v10);
						triangles.Add(v11);
						for (int k = 0; k < 6; k++)
						{
							attributes.Add(c);
						}
					}
				}
				LayoutCellGround.GroundSurface.Laid one = surface.ConformTriangles(triangles, attributes, LaidLift);
				if (one.triangles.Count > 0)
				{
					laid.Add((label, one));
				}
			}
			return laid;
		}

		/// A strip laid on the fine ground made into its mesh, in the body's frame (from the ground's unit space)
		private void LaidStrip(Transform holder, LayoutCellGround.GroundSurface.Laid laid, Matrix4x4 toBody, string label)
		{
			int count = laid.vertices.Count;
			Vector3[] vertices = new Vector3[count];
			Vector3[] normals = new Vector3[count];
			Color[] colours = new Color[count];
			for (int i = 0; i < count; i++)
			{
				vertices[i] = toBody.MultiplyPoint3x4(laid.vertices[i]);
				normals[i] = toBody.MultiplyVector(laid.normals[i]).normalized;
				colours[i] = laid.attributes[i];
			}
			Mesh mesh = new Mesh { name = label, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.vertices = vertices;
			mesh.normals = normals;
			mesh.colors = colours;
			mesh.SetTriangles(laid.triangles, 0);
			mesh.RecalculateBounds();
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = PathMaterial;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			HumbleAbode.Appear.On(go);
		}

		/// A lane's path: a strip over its lines of points (a side, its middle, the other side), lifted a little off the
		/// ground so the ground under it doesn't show through
		private void Path(Transform holder, Vector3[] points, int[] lines, int n, string label, Color colour)
		{
			int across = lines.Length;
			Vector3[] vertices = new Vector3[n * across];
			Color[] colours = new Color[n * across];
			for (int i = 0; i < n; i++)
			{
				for (int j = 0; j < across; j++)
				{
					Vector3 at = points[lines[j] + i];
					vertices[i * across + j] = at + host.Surface.Up(at) * PathLift;
					colours[i * across + j] = colour;
				}
			}
			int[] triangles = new int[(n - 1) * (across - 1) * 6];
			int next = 0;
			for (int i = 0; i < n - 1; i++)
			{
				for (int j = 0; j < across - 1; j++)
				{
					int v = i * across + j;
					triangles[next++] = v;
					triangles[next++] = v + across;
					triangles[next++] = v + 1;
					triangles[next++] = v + 1;
					triangles[next++] = v + across;
					triangles[next++] = v + across + 1;
				}
			}
			// Facing up from the planet whichever way round the sides came
			Vector3 up = host.Surface.Up(vertices[0] + vertices[1]);
			if (n > 1 && Vector3.Dot(Vector3.Cross(vertices[across] - vertices[0], vertices[1] - vertices[0]), up) < 0)
			{
				for (int i = 0; i < triangles.Length; i += 3)
				{
					(triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
				}
			}
			Mesh mesh = new Mesh { name = label, vertices = vertices, colors = colours, triangles = triangles };
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = PathMaterial;
			// A strip lying on the ground casts no shadow worth drawing again for each of the sun's cascades
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			HumbleAbode.Appear.On(go);
		}

		/// A feature's template's name, with its graph and the variant (one of three, by its label)
		public static string FeatureKey(CellFeature feature, string label, out string graphName, out int variant)
		{
			variant = feature.kind == CellFeatureKind.Tree || feature.kind == CellFeatureKind.Signpost ? Mathf.Abs(label.GetHashCode()) % 3 : 0;
			graphName = feature.kind switch
			{
				CellFeatureKind.Tree => "Trees/" + LaneSides.Species[feature.species],
				CellFeatureKind.SolarArray => "City/Roof Solar Array",
				CellFeatureKind.SolarStem => "Landmarks/Solar Flower Stem",
				CellFeatureKind.SolarHead => "Landmarks/Solar Flower Hub",
				CellFeatureKind.SolarPetal => "Landmarks/Solar Flower Petal",
				CellFeatureKind.SolarTruss => "Landmarks/Solar Flower Truss",
				CellFeatureKind.Bench => "Props/Bench",
				CellFeatureKind.WindTurbine => "City/Wind Turbine",
				CellFeatureKind.FarmBuilding => FarmPlanner.BuildingGraph(feature.species),
				CellFeatureKind.CropPatch => FarmPlanner.CropGraph((FieldCrop)feature.species),
				CellFeatureKind.WildPlant => WildPlanting.GraphOf(feature.species),
				CellFeatureKind.Hero => Heroes.GraphPath((HeroForm)feature.species),
				CellFeatureKind.TownBuilding => Heliopause.GeometryNodes.TownForms.All[feature.species].Graph,
				CellFeatureKind.AncientSite => AncientSites.GraphPath((AncientForm)feature.species),
				_ => "Props/Fingerpost",
			};
			if (feature.kind == CellFeatureKind.AncientSite)
			{
				variant = feature.seed;
				return $"{graphName} {variant}";
			}
			if (feature.kind == CellFeatureKind.Hero)
			{
				variant = feature.seed;
				return $"{graphName} hero {feature.size.x:F1} {feature.size.z:F1} {variant}";
			}
			if (feature.kind == CellFeatureKind.TownBuilding)
			{
				variant = feature.seed;
				return $"{graphName} {feature.size} {variant}";
			}
			if (feature.kind == CellFeatureKind.FarmBuilding)
			{
				variant = feature.seed;
				return $"{graphName} {feature.size} {feature.warmth} {feature.wetness} {variant}";
			}
			if (feature.kind == CellFeatureKind.CropPatch)
			{
				variant = feature.seed;
				return $"{graphName} {(FieldCrop)feature.species} {variant}";
			}
			if (feature.kind == CellFeatureKind.WildPlant)
			{
				return $"{graphName} wild {feature.species}";
			}
			return graphName + variant;
		}

		/// What a feature is called in the hierarchy
		private static string FeatureName(CellFeature feature)
		{
			return feature.kind switch
			{
				CellFeatureKind.Tree => LaneSides.Species[feature.species],
				CellFeatureKind.SolarArray => "Solar Array",
				CellFeatureKind.SolarStem => "Solar Flower Stem",
				CellFeatureKind.SolarHead => "Solar Flower Hub",
				CellFeatureKind.SolarPetal => "Solar Flower Petal",
				CellFeatureKind.SolarTruss => "Solar Flower Truss",
				CellFeatureKind.Bench => "Bench",
				CellFeatureKind.WindTurbine => "Wind Turbine",
				CellFeatureKind.FarmBuilding => feature.species > 0 ? Heliopause.GeometryNodes.FarmForms.All[feature.species - 1].Name : "Farm Building",
				CellFeatureKind.CropPatch => $"{(FieldCrop)feature.species} Patch",
				CellFeatureKind.WildPlant => WildPlanting.NameOf(feature.species),
				CellFeatureKind.Hero => Heroes.Name(feature),
				CellFeatureKind.TownBuilding => Heliopause.GeometryNodes.TownForms.All[feature.species].Name,
				CellFeatureKind.VillageBuilding => feature.size.y >= 2 ? Heliopause.GeometryNodes.CityComposer.Name((Heliopause.GeometryNodes.CityComposer.Form)((int)feature.size.y - 2)) : "Earth House",
				CellFeatureKind.AncientSite => AncientSites.Name((AncientForm)feature.species),
				_ => "Signpost",
			};
		}

		/// Whether a feature is part of a sunflower's head, which SolarFlowers sets each frame
		private static bool Moves(CellFeatureKind kind) => kind == CellFeatureKind.SolarHead || kind == CellFeatureKind.SolarPetal || kind == CellFeatureKind.SolarTruss;

		/// A feature graph's inputs: a ground array is a roof array's graph over a wider patch
		public static Dictionary<string, object> FeatureInputs(CellFeature feature, int variant)
		{
			if (feature.kind == CellFeatureKind.AncientSite)
			{
				return AncientSites.Inputs((AncientForm)feature.species, variant + 1);
			}
			if (feature.kind == CellFeatureKind.Hero)
			{
				return Heroes.Inputs(feature);
			}
			Dictionary<string, object> inputs = new Dictionary<string, object>();
			if (feature.kind != CellFeatureKind.SolarStem && !Moves(feature.kind))
			{
				inputs["Seed"] = variant + 1;
			}
			if (feature.kind == CellFeatureKind.SolarArray)
			{
				inputs["Width"] = EnergyGardens.ArrayWidth;
				inputs["Depth"] = EnergyGardens.ArrayDepth;
				inputs["Lift"] = Heliopause.GeometryNodes.GroundRule.ArrayLift;
				inputs["Legs Below"] = Heliopause.GeometryNodes.GroundRule.ArrayLegsBelow;
			}
			if (feature.kind == CellFeatureKind.TownBuilding)
			{
				inputs["Width"] = feature.size.x;
				inputs["Depth"] = feature.size.z;
				inputs["Storeys"] = (int)feature.size.y;
			}
			if (feature.kind == CellFeatureKind.WildPlant)
			{
				inputs["Colour"] = WildPlanting.ColourOf(feature.species);
			}
			if (feature.kind == CellFeatureKind.CropPatch)
			{
				inputs["Colour"] = FarmPlanner.PlantColour((FieldCrop)feature.species);
				if (feature.species == (byte)FieldCrop.Orchard)
				{
					inputs["Fruit Colour"] = FarmPlanner.FruitColour(variant);
				}
			}
			if (feature.kind == CellFeatureKind.FarmBuilding)
			{
				inputs["Width"] = feature.size.x;
				inputs["Depth"] = feature.size.z;
				if (feature.species > 0)
				{
					inputs["Storeys"] = (int)feature.size.y;
					inputs["Warmth"] = feature.warmth;
					inputs["Wetness"] = feature.wetness;
				}
				else
				{
					inputs["Height"] = feature.size.y * 2;
				}
			}
			return inputs;
		}

		/// A tree's or signpost's built objects, kept inactive under Templates to be copied (none if its graph failed)
		private void MakeTemplate(string key, GeometryOutput output, int layer)
		{
			if (!templateHolder)
			{
				templateHolder = new GameObject("Templates").transform;
				templateHolder.SetParent(transform, false);
				templateHolder.gameObject.SetActive(false);
			}
			GameObject template = null;
			if (output != null)
			{
				template = new GameObject(key) { layer = layer };
				template.transform.SetParent(templateHolder, false);
				output.Build(template.transform, null, colliders: true, layer: layer);
			}
			templates[key] = template;
		}

		/// The fine ground as GroundFit asks of it (the one routine the Model Review's bench uses too): read-only, so a worker
		/// may ask it
		private GroundFit.Ground FineGround()
		{
			LayoutCellGround.GroundSurface under = ground.Surface();
			Matrix4x4 toBody = ground.UnitToBody, toUnit = toBody.inverse;
			return (Vector3 point, Vector3 along, out Vector3 onGround) =>
			{
				onGround = point;
				if (!under.GroundAt(toUnit.MultiplyPoint3x4(point), out Vector3 found, out Vector3 _))
				{
					return false;
				}

				onGround = toBody.MultiplyPoint3x4(found);
				return true;
			};
		}

		/// Whether anything a kind builds carries a ground mark
		private static bool HasGroundMarks(GeometryOutput output)
		{
			foreach (GeometryOutput.MeshPart part in output.Meshes)
			{
				if (GroundFit.HasMarks(part.Mesh))
				{
					return true;
				}
			}

			return false;
		}

		/// A town building's parts, each one more of its kind in the tiles, with no dissolve (there are too many), and one box to walk
		/// into. The pieces are those just composed
		private void TownBuilding(int cell, Transform holder, string label, CellFeature feature, float height, Vector3 at, Vector3 forward, Vector3 up, bool village)
		{
			Quaternion turned = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.up), up);
			Matrix4x4 root = Matrix4x4.TRS(at, turned, Vector3.one);
			bool skyTower = IsSkyTower(feature, village);
			for (int i = 0; i < townPieces.Count; i++)
			{
				Heliopause.GeometryNodes.TownPiece piece = townPieces[i];
				if (featureKits.TryGetValue(PartKit(piece.Part, village, skyTower), out int kit) && kit >= 0)
				{
					// (a piece that stands on the ground by itself is moved to its own ground: townDrops)
					Matrix4x4 local = i < townDrops.Count && townDrops[i] != 0 ? Matrix4x4.Translate(Vector3.up * townDrops[i]) * piece.Local : piece.Local;
					tiles.Add(cell, kit, root * local).born = float.NegativeInfinity;
				}
			}
			if (!townSolid)
			{
				MakeTemplate("Town Building Box", null, gameObject.layer);
				townSolid = new GameObject("Town Building Box") { layer = gameObject.layer };
				townSolid.transform.SetParent(templateHolder, false);
				BoxCollider box = townSolid.AddComponent<BoxCollider>();
				box.center = Vector3.up * 0.5f;
				box.size = Vector3.one;
			}
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(townSolid, holder);
			go.name = label;
			go.transform.localPosition = at;
			go.transform.localRotation = turned;
			go.transform.localScale = new Vector3(feature.size.x, height, feature.size.z);
		}

		/// A tree or a signpost standing on the ground, turned to face along the lane: one more of its kind in the tiles,
		/// drawn instanced, with its colliders, if it has any, as a pooled object. A signpost casts no shadow: its thin
		/// shadow isn't worth its cost (its kind says so)
		private void Feature(int cell, Transform holder, CellFeature feature, Vector3 at, Vector3 forward, Vector3 up, string label, string fittedKey = null)
		{
			string key = FeatureKey(feature, label, out string _, out int variant);
			// (this placing's own kind, its ground parts fitted to its ground, where its model marks any)
			key = fittedKey ?? key;
			if (!featureKits.TryGetValue(key, out int kit) || kit < 0)
			{
				return;
			}
			Quaternion turned = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.up), up);
			// The tree's graph is a metre tall: grown to its species' height, a little more or less for each
			float scale = feature.kind == CellFeatureKind.Tree ? LaneSides.Heights[feature.species] * (0.9f + 0.1f * variant) : feature.scale;
			if (Moves(feature.kind))
			{
				flowers.Add(tiles, cell, kit, feature, at, host.Surface.Up(at), turned);
				return;
			}
			if (feature.kind is CellFeatureKind.CropPatch or CellFeatureKind.WildPlant && !tiles.Colliders(kit))
			{
				// (there are too many to dissolve in one by one; a greenhouse, with its collider, is placed as a building is)
				tiles.Add(cell, kit, Matrix4x4.TRS(at, turned, Vector3.one * feature.scale)).born = float.NegativeInfinity;
				return;
			}
			tiles.Add(cell, kit, Matrix4x4.TRS(at, turned, Vector3.one * scale));
			GameObject solid = tiles.Colliders(kit);
			if (solid)
			{
				pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
				GameObject go = pool.Get(solid, holder);
				go.name = label;
				go.transform.localPosition = at;
				go.transform.localRotation = turned;
				go.transform.localScale = Vector3.one * scale;
			}
		}



		/// How many plan points the stretch of viaduct round a point has (the plan leaving the ground alone)
		public static int Stretch(float[] editHeight, int at)
		{
			int first = at, last = at;
			while (first > 0 && float.IsNaN(editHeight[first - 1]))
			{
				first--;
			}
			while (last + 1 < editHeight.Length && float.IsNaN(editHeight[last + 1]))
			{
				last++;
			}
			return last - first + 1;
		}

		/// How far above the ground a deck's underside must be, with the line this far above the ground (m): the deck's depth and a
		/// little over, so the tray stands clear of the ground instead of out of it
		public const float DeckClear = 1.5f;

		/// Where along a viaduct run the deck is drawn: from the first point whose ground is DeckClear or more below the line,
		/// to the last, each end brought to the exact crossing between its points; the ground-level stretches outside it come back
		/// as runs for the ordinary track (approaches). A run with no point so clear (a short bridge over a stream, a lane) is
		/// left whole, its ground read from the surface, not the carving
		public static void DeckEnds(Vector3[] line, Vector3[] ground, int from, out Vector3[] deck, out int first, out int last, List<Vector3[]> approaches)
		{
			int count = line.Length;
			float[] clear = new float[count];
			first = -1;
			last = -1;
			for (int i = 0; i < count; i++)
			{
				clear[i] = line[i].magnitude - ground[from + i].magnitude;
				if (clear[i] >= DeckClear)
				{
					first = first < 0 ? i : first;
					last = i;
				}
			}
			deck = line;
			if (first < 0 || first == 0 && last == count - 1)
			{
				first = 0;
				last = count - 1;
				return;
			}
			List<Vector3> deckList = new List<Vector3>();
			if (first > 0)
			{
				Vector3 start = DeckCrossing(line[first - 1], clear[first - 1], line[first], clear[first]);
				List<Vector3> approach = new List<Vector3>();
				for (int i = 0; i < first; i++)
				{
					approach.Add(line[i]);
				}
				approach.Add(start);
				approaches.Add(approach.ToArray());
				deckList.Add(start);
			}
			for (int i = first; i <= last; i++)
			{
				deckList.Add(line[i]);
			}
			if (last < count - 1)
			{
				Vector3 end = DeckCrossing(line[last], clear[last], line[last + 1], clear[last + 1]);
				List<Vector3> approach = new List<Vector3> { end };
				for (int i = last + 1; i < count; i++)
				{
					approach.Add(line[i]);
				}
				approaches.Add(approach.ToArray());
				deckList.Add(end);
			}
			deck = deckList.ToArray();
		}

		/// The point between two of a run's where the line is DeckClear above the ground
		private static Vector3 DeckCrossing(Vector3 a, float clearA, Vector3 b, float clearB)
		{
			float f = Mathf.Clamp01((DeckClear - clearA) / (clearB - clearA));
			return Vector3.Slerp(a.normalized, b.normalized, f) * Mathf.Lerp(a.magnitude, b.magnitude, f);
		}

		/// A stretch of viaduct this many plan points long or shorter stands on no piers: a lone raised point. It was 3, which left a short
		/// viaduct (or a long one's few points in a cell) with a 30 m deck on nothing; a pier too near the ground isn't stood anyway (Pier)
		public const int ShortSpan = 1;

		/// The pier's template, made the first time a pier is wanted
		private IEnumerator PierTemplate(GameObject holder)
		{
			foreach ((string name, GeometryGraph graph) in new[] { ("Rail Pier", pier), ("Rail Tall Pier", tallPier), ("Rail Pier Head", pierHead) })
			{
				if (templates.ContainsKey(name) || !graph)
				{
					continue;
				}
				GraphJob job = GraphJob.Start(graph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true);
				while (!job.IsDone)
				{
					yield return FrameBudget.Wait;
				}
				GeometryOutput output = job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result) : null;
				// (drawn from its Ada3D bake where there is one: Ada3DBaked)
				Ada3DBaked.Swap(output, $"World/Rail/{name}");
				MakeTemplate(name, output, holder.layer);
			}
		}

		/// A portal, evaluated once for each width and stone and copied, the ground shaped to it: one track's, or two lines'
		/// side by side sharing it (WorldTunnels.Paired), in the province's stone
		private IEnumerator PortalTemplate(GameObject holder, string name, Dictionary<string, object> inputs)
		{
			if (templates.ContainsKey(name))
			{
				yield break;
			}
			GraphJob job = GraphJob.Start(portalGraph, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return FrameBudget.Wait;
			}
			if (!templateHolder)
			{
				MakeTemplate(name, null, holder.layer);
			}
			GameObject template = null;
			if (job.Result != null && job.Failure == null)
			{
				template = new GameObject(name) { layer = holder.layer };
				template.transform.SetParent(templateHolder, false);
				GeometryOutput output = GeometryOutput.From(job.Result);
				// (drawn from this portal's Ada3D bake where there is one: Ada3DBaked; its name is its key)
				Ada3DBaked.SwapVariant(output, "World/Rail/Rail Hill Portal", $"World/Rail/{name}");
				output.Build(template.transform, portalMaterials, colliders: true, layer: holder.layer);
			}
			templates[name] = template;
		}

		/// A portal's template's name and the graph's inputs for it: how far apart the tracks sharing it stand (to a tenth of a
		/// metre, so near widths share a template), whether each has an opening of its own, and the province's stone
		public static (string name, Dictionary<string, object> inputs) PortalInputs(CellPlan plan, CellPortal portal)
		{
			float apart = Mathf.Round(WorldTunnels.Apart(plan.PortalEdit(portal)) * 10) / 10;
			bool twin = WorldTunnels.Twin(apart);
			string province = ProvinceOf(plan);
			string name = apart > 0 ? $"Rail Hill Portal {(twin ? "Twin" : "Double")} {apart:F1} {province}" : $"Rail Hill Portal {province}";
			return (name, new Dictionary<string, object> { ["Apart"] = apart, ["Twin"] = twin, ["Stone"] = Heliopause.GeometryNodes.PathStyle.Stone(province) });
		}

		/// A turnout's graph (RailGraphs.TurnoutName): by the leg's radius and side
		private static string TurnoutName(float radius, int side) => $"Rail Turnout {(radius >= 250 ? 300 : 190)} {(side > 0 ? "Right" : "Left")}";

		/// A turnout's template, evaluated once
		private IEnumerator TurnoutTemplate(GameObject holder, string turnoutName)
		{
			if (templates.ContainsKey(turnoutName) || !turnoutGraphs.TryGetValue(turnoutName, out GeometryGraph graph) || !graph)
			{
				yield break;
			}
			GraphJob job = GraphJob.Start(graph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return FrameBudget.Wait;
			}
			if (!templateHolder)
			{
				MakeTemplate(turnoutName, null, holder.layer);
			}
			GameObject template = null;
			if (job.Result != null && job.Failure == null)
			{
				template = new GameObject(turnoutName) { layer = holder.layer };
				template.transform.SetParent(templateHolder, false);
				GeometryOutput output = GeometryOutput.From(job.Result);
				// (drawn from its Ada3D bake where there is one: Ada3DBaked)
				Ada3DBaked.Swap(output, $"World/Rail/{turnoutName}");
				output.Build(template.transform, portalMaterials, colliders: false, layer: holder.layer);
			}
			templates[turnoutName] = template;
		}

		private void Turnout(Transform holder, CellPlan plan, CellTurnout turnout, string turnoutName, float bodyRadius, float bodyScale)
		{
			if (!templates.TryGetValue(turnoutName, out GameObject template) || !template)
			{
				return;
			}
			Vector3 centre = plan.ToWorld(turnout.centre);
			Vector3 up = centre.normalized;
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(template, holder);
			go.name = "Turnout";
			go.transform.localPosition = up * ((1 + turnout.level / bodyRadius) * bodyScale);
			go.transform.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(plan.ToWorld(turnout.centre + turnout.along * 10) - centre, up), up);
			HumbleAbode.Appear.On(go);
		}

		private void Portal(Transform holder, CellPlan plan, CellPortal portal, string name, float bodyRadius, float bodyScale)
		{
			if (!templates.TryGetValue(name, out GameObject template) || !template)
			{
				return;
			}
			PadEdit edit = plan.PortalEdit(portal);
			Vector3 up = edit.centre.normalized;
			float apart = WorldTunnels.Apart(edit);
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(template, holder);
			go.name = apart <= 0 ? "Tunnel Portal" : WorldTunnels.Twin(apart) ? "Twin Tunnel Portal" : "Double Tunnel Portal";
			go.transform.localPosition = up * ((1 + portal.bed / bodyRadius) * bodyScale);
			go.transform.localRotation = Quaternion.LookRotation(edit.forward, up);
			HumbleAbode.Appear.On(go);
			boreLamps.Add(go, false);
		}

		/// A viaduct's pier under the deck at one of its points, a copy of the pier template (a metre tall) stretched down
		/// to the ground and into it, turned across the line
		private void Pier(Transform holder, Vector3[] line, int at, Vector3 ground, string label, float depth = DeckDepth)
		{
			if (!templates.TryGetValue("Rail Pier", out GameObject template) || !template)
			{
				return;
			}
			Vector3 up = host.Surface.Up(line[at]);
			Vector3 top = line[at] - up * depth;
			float height = host.Surface.Level(top) - host.Surface.Level(ground) + PierSink;
			if (height < PierSink + 1)
			{
				return;
			}
			Vector3 along = Vector3.ProjectOnPlane(line[Mathf.Min(at + 1, line.Length - 1)] - line[Mathf.Max(at - 1, 0)], up);
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(template, holder);
			go.name = label;
			go.transform.localPosition = top;
			go.transform.localRotation = Quaternion.LookRotation(along.sqrMagnitude > 1e-6f ? along : Vector3.Cross(up, Vector3.up), up);
			go.transform.localScale = new Vector3(1, height, 1);
			HumbleAbode.Appear.On(go);
		}

		/// A tall viaduct's pier: the tower stretched to the ground as a pier is, and on it the head that carries the deck over
		/// the long spans, along the line and up its grade
		private void Tower(Transform holder, Vector3[] line, int at, Vector3 ground, string label)
		{
			if (!templates.TryGetValue("Rail Tall Pier", out GameObject tower) || !tower || !templates.TryGetValue("Rail Pier Head", out GameObject head) || !head)
			{
				return;
			}
			Vector3 up = host.Surface.Up(line[at]);
			Vector3 top = line[at] - up * DeckDepth;
			Vector3 along = line[Mathf.Min(at + 1, line.Length - 1)] - line[Mathf.Max(at - 1, 0)];
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject column = pool.Get(tower, holder);
			column.name = label;
			column.transform.localPosition = top;
			column.transform.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(along, up), up);
			column.transform.localScale = new Vector3(1, host.Surface.Level(top) - host.Surface.Level(ground) + PierSink, 1);
			HumbleAbode.Appear.On(column);
			GameObject girder = pool.Get(head, holder);
			girder.name = label + " Head";
			girder.transform.localPosition = top;
			girder.transform.localRotation = Quaternion.LookRotation(along, up);
			girder.transform.localScale = Vector3.one;
			HumbleAbode.Appear.On(girder);
		}

		/// A wall, fence or hedge swept along its points, in a frame standing at its middle (up from the planet): its graph
		/// evaluated on a worker (GraphJob), waited for a frame at a time, then its meshes made here
		private IEnumerator Run(Transform holder, GeometryGraph graph, EdgeKind kind, Vector3[] points, int from, int count, string label, float width = 0, float verge = 0,
			Material[] materials = null, bool appear = true, Dictionary<string, object> extra = null)
		{
			lastRun = null;
			Vector3 middle = (points[from] + points[from + count - 1]) / 2;
			Vector3 upThere = host.Surface.Up(middle);
			Quaternion frame = Quaternion.LookRotation(Vector3.ProjectOnPlane(points[from + count - 1] - points[from], upThere), upThere);
			Quaternion inverse = Quaternion.Inverse(frame);
			List<Vector3> local = new List<Vector3>(count);
			for (int i = 0; i < count; i++)
			{
				local.Add(inverse * (points[from + i] - middle));
			}
			CurveData curve = new CurveData();
			curve.AddSpline(local, false);
			Dictionary<string, object> inputs = new Dictionary<string, object>
			{
				["Curve"] = new Geometry { Curves = curve },
				["Seed"] = Mathf.Abs(label.GetHashCode()) % 1000,
			};
			if (kind == EdgeKind.Fence)
			{
				// A timber fence: the garden wall's run, thin and in timber, without piers
				inputs["Height"] = 1f;
				inputs["Thickness"] = 0.2f;
				inputs["Colour"] = new Color(0.50f, 0.34f, 0.20f);
			}
			if (width > 0)
			{
				inputs["Width"] = width;
			}
			if (verge > 0)
			{
				inputs["Verge"] = verge;
			}
			foreach (KeyValuePair<string, object> input in extra ?? new Dictionary<string, object>())
			{
				inputs[input.Key] = input.Value;
			}
			GraphJob job = GraphJob.Start(graph, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return FrameBudget.Wait;
			}
			if (job.Result == null || job.Failure != null || !holder)
			{
				yield break;
			}
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.transform.localPosition = middle;
			go.transform.localRotation = frame;
			GeometryOutput.From(job.Result).Build(go.transform, materials, colliders: true, layer: go.layer);
			if (appear)
			{
				HumbleAbode.Appear.On(go);
			}
			lastRun = go;
		}

		/// The first built cell whose pieces have dissolved in, merged (one a frame)
		private void MergeDue()
		{
			if (toMerge.Count == 0 || toMerge[0].at > Time.time)
			{
				return;
			}
			int cell = toMerge[0].cell;
			toMerge.RemoveAt(0);
			if (built.TryGetValue(cell, out GameObject holder) && holder && !mergedOf.ContainsKey(cell))
			{
				mergedOf[cell] = merger.Merge(holder.transform, t => pool != null && pool.Holds(t) || boreLamps.Holds(t), ReachLayers.Landscape);
			}
		}

		private void OnDestroy()
		{
			merger.Clear();
			reader?.Dispose();
			if (workerReader != null)
			{
				lock (workerReader)
				{
					workerReader.Dispose();
				}
			}
		}
	}
}
