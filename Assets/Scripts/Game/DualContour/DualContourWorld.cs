using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using GeometryNodes;
using Heliopause.GeometryNodes;
using Layout;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DualContour
{
	/// The dual contouring world (docs/dual-contouring-plan.md): Humble Abode's height map and plan, with the ground
	/// near the view meshed by dual contouring from one recipe (GroundRecipe) in place of the planet's own near ground,
	/// the fine ground and the ground edits. A world beside the first, in its own scene (a scene whose name holds
	/// "DualContour"); the layout's own streamers are switched off there, and nothing here runs anywhere else.
	///
	/// What it does, a round at a time as the view moves: finds the lattice boxes the ground passes through within
	/// Reach by following the surface from box to box, works out their densities on worker threads, has the GPU mesh
	/// them (GroundMesher), and only once their colliders stand moves the hole in the planet's own ground under them.
	/// The rivers' water and the settlements' buildings are drawn on the same recipe.
	///
	/// One world a body: Humble Abode's (Instance), and Fair Weather's ring (Ring), whose recipe works in the ring's
	/// unrolled chart (StripFrame) and whose chunks the GPU bends onto its floor, standing in for the old floor's chunks
	/// (FairWeatherTerrain) where it covers them whole.
	public class DualContourWorld : MonoBehaviour
	{
		/// The ground is contoured this far from the point under the view (m)
		public static float Reach = 500;

		/// A cell's side (m), and how many a chunk has a side
		public const float Voxel = 2;
		public const int Cells = 32;

		/// A new round once the point under the view has moved this far (m)
		private const float Recentre = 48;

		/// The planet's own ground is holed this much short of Reach (m), so the contoured ground overlaps the hole's rim
		private const float HoleShort = 96;

		/// The planet's own ground is not drawn within this much short of Reach (m), and the contoured ground not past
		/// DrawnShort: one circle between them, to the pixel, with the few metres between the two drawn by both
		/// (ContourHole.hlsl). The hole above is cut by whole triangles and the ground comes in whole boxes, so without
		/// this both were drawn across 200 m and more, and fought for the depth
		private const float PlanetShort = 16, DrawnShort = 8;

		private static readonly int ContourHoleId = Shader.PropertyToID("_ContourHole");
		private static readonly int RingChartId = Shader.PropertyToID("_RingChart");
		private static readonly int CellTintsId = Shader.PropertyToID("_CellTints");
		private static readonly int CellTintGridId = Shader.PropertyToID("_CellTintGrid");
		private static readonly int RingShownId = Shader.PropertyToID("_RingShown");
		private const string OldFloorKeyword = "RING_OLD_FLOOR";

		/// Buildings and plots are read this far past Reach (m), so a plot's easing never arrives under ground already made
		private const float PlanPast = 120;

		/// What carries the railways over the ground (decks, piers, arches, towers, river bridges) is drawn this far from
		/// the view (m), as the first world draws it (Majeric, 2026-11-12: "Full model to 1 km"; 2026-11-28, of the
		/// viaducts breaking up past the ground's reach: "Yes, to 1 km"). They are models, and stand on the recipe's
		/// ground, which any place can be asked of: the ground's own reach has no part in it. A deck's length comes in
		/// within the reach and goes past CarriedGone
		public static float CarriedReach = 1000;

		private const float CarriedGone = 1100;

		private const string Folder = "Assets/Generated/Layout";
		public const string Body = "Humble Abode";

		/// The ring's body (the one with a SpinHabitat)
		public const string RingBody = "Fair Weather";

		/// Humble Abode's world, and the ring's
		public static DualContourWorld Instance { get; private set; }

		public static DualContourWorld Ring { get; private set; }

		/// Whether this is the ring's world
		private bool onRing;

		/// The body this world is for
		public string BodyName => onRing ? RingBody : Body;

		/// Chunks drawn, their vertices and triangles, and what waits
		public string Report => mesher == null ? stage.ToString() :
			$"{stage}: {chunks.Count} chunks, {vertices:N0} vertices, {triangles:N0} triangles, {mesher.Waiting} waiting, {recipe?.ChannelCount ?? 0} channel reaches, {recipe?.PlotCount ?? 0} plots, {recipe?.Ways.Count ?? 0} stretches of way, {buildingCount} buildings, {lakesDrawn.Count} lakes, {linings.Count} lengths of bore lined, {portalsStanding.Count} portals, last round {lastRoundMs:F0} ms";

		/// True once a round's ground stands with its colliders and the planet's hole is under it
		/// (with nothing left to stand: a round's buildings, planting and borders are made over the frames after it)
		/// Whether this world's ground is a body's (the loading screen waits for it there: Frontend's LandSettled)
		public bool IsOn(CelestialBody asked) => asked && asked.bodyName == BodyName;

		/// Whether the ground round the view is made and cut into the planet, whatever still waits to stand on it
		public bool GroundSettled => stage == Stage.Ready && rounds > 0;

		public bool Settled => stage == Stage.Ready && rounds > 0 && toBuild.Count == 0 && !building && spansAsked.Count == 0;

		/// How many lengths of what carries the railways are planned, stand, and are being made: for a check that looks
		/// before all of them are in
		public string Carried => $"{spans.Count} lengths of deck and track planned, {spansStanding.Count} standing, {spansAsked.Count} being made; piers standing in {carriedStanding.Count} cells of {carriedPlanned.Count} planned";

		private enum Stage
		{
			Waiting,
			Loading,
			Ready,
			Round,
			Meshing,
			Holing,
			Failed,
		}

		public class Round
		{
			public Vector3 centre;
			public readonly HashSet<Vector3Int> wanted = new HashSet<Vector3Int>();
			public readonly List<(Vector3Int box, float[] density, int faces)> fills = new List<(Vector3Int, float[], int)>();
			public readonly List<PlannedBuilding> buildings = new List<PlannedBuilding>();
			public readonly List<PlannedCrossing> crossings = new List<PlannedCrossing>();
			public readonly List<PlannedSpan> spans = new List<PlannedSpan>();
			public readonly HashSet<int> cells = new HashSet<int>();

			/// What carries the railways, further than the ground reaches: the cells within that reach, and their piers,
			/// arches and towers (their decks are among the spans)
			public readonly HashSet<int> carried = new HashSet<int>();
			public readonly List<PlannedBuilding> carriedBuildings = new List<PlannedBuilding>();

			/// How long the plans took and the densities took (ms), and how many boxes were worked out
			public double plansMs, fillsMs;
			public int worked;
		}

		private static bool switched;

		private CelestialBody body;
		private CelestialBodyGenerator generator;
		private Stage stage = Stage.Waiting;
		private Task loading;
		private Task<Round> round;
		private int rounds;
		private double lastRoundMs;
		private System.Diagnostics.Stopwatch roundWatch;

		private WorldCells cells;
		private CellPack.Reader reader;
		private GroundRecipe recipe;
		private List<RiverCourse> rivers;
		private WorldLakes lakes;
		private List<RailCourse> railways;

		/// The bores' linings (Majeric, 2026-11-23: "While dual contouring cuts the hole. I still want internal geometry
		/// defining the tunnel walls. That's spawned and recycled as necessary"): the layout's own Rail Bore, a length at
		/// a time, made as a length comes within LiningReach and taken away past LiningGone
		private List<BoreRun> boreRuns;
		private readonly Dictionary<long, GameObject> linings = new Dictionary<long, GameObject>();
		private readonly HashSet<long> liningsAsked = new HashSet<long>();
		private readonly BoreLamps boreLamps = new BoreLamps();
		private GeometryGraph boreGraph;

		/// The layout's track on its bed, swept along the line in the open as LayoutEdges lays it
		private GeometryGraph trackGraph;
		private Material[] boreMaterials;
		private Transform liningHolder;

		/// The tall things seen from afar, the first world's own (CitySkyline): sky towers, heroes, turbines and viaducts as
		/// stand-ins on the planet's own ground past this world's reach, each giving way to its real thing where that stands
		private CitySkyline skyline;
		private const float LiningReach = 420, LiningGone = 520;

		/// The ways' crossings: a bridge or a level crossing's panels, the layout's own graphs swept along the deck, made
		/// as one comes within LiningReach and taken away past LiningGone, as the linings are
		private readonly List<PlannedCrossing> crossings = new List<PlannedCrossing>();
		private readonly Dictionary<long, GameObject> crossingsStanding = new Dictionary<long, GameObject>();
		private readonly HashSet<long> crossingsAsked = new HashSet<long>();
		private GeometryGraph bridgeKitGraph, laneBridgeGraph, levelCrossingGraph;

		/// What carries the railways over the ground (GroundShapes.Viaducts): a viaduct's deck, the track up to it, a river
		/// bridge's girder and abutments, each the layout's own graph swept along its points, made and taken away as the
		/// crossings are. The piers and arches under them are tiles of their cells, with the buildings
		private readonly List<PlannedSpan> spans = new List<PlannedSpan>();
		private readonly Dictionary<long, GameObject> spansStanding = new Dictionary<long, GameObject>();
		private readonly HashSet<long> spansAsked = new HashSet<long>();
		private GeometryGraph deckGraph, girderGraph, abutmentGraph;

		/// The bores' mouths (Majeric, 2026-11-23: "And the tunnel entrance model"): the layout's own Rail Hill Portal,
		/// made once for each width and copied to each portal within reach, as the linings come and go
		private readonly Dictionary<string, GameObject> portalTemplates = new Dictionary<string, GameObject>();
		private readonly Dictionary<string, GraphJob> portalJobs = new Dictionary<string, GraphJob>();
		private readonly Dictionary<int, GameObject> portalsStanding = new Dictionary<int, GameObject>();
		private readonly HashSet<int> portalsAsked = new HashSet<int>();
		private GeometryGraph portalGraph;
		private Material[] portalMaterials;
		private Transform portalTemplateHolder;
		private Vector3[] lakeMiddles;
		private float[] lakeReaches;
		private readonly Dictionary<int, GameObject[]> lakesDrawn = new Dictionary<int, GameObject[]>();
		private Material waterMaterial, groundMaterial;

		/// The ring's cells' ground tints (RingGroundTints), worked out as the world loads, and their texture
		private RingGroundTints tints;
		private Texture2D tintTexture;

		/// The ring's old floor drawn in this ground's look past its reach (Celestial/Ring Contoured, RING_OLD_FLOOR), and each
		/// of its renderers' own material, given back when this world goes
		private Material floorMaterial;
		private readonly Dictionary<Renderer, Material> floorMaterials = new Dictionary<Renderer, Material>();
		private GroundMesher mesher;
		private Transform ground, waters, solids;
		private readonly Dictionary<Vector3Int, GroundChunk> chunks = new Dictionary<Vector3Int, GroundChunk>();
		private readonly ConcurrentBag<float[]> densities = new ConcurrentBag<float[]>();
		private readonly HashSet<int> plannedCells = new HashSet<int>();

		/// The cells whose railways' carrying has been planned, those whose piers stand now, and each one's piers
		private readonly HashSet<int> carriedPlanned = new HashSet<int>();
		private readonly HashSet<int> carriedStanding = new HashSet<int>();
		private readonly Dictionary<int, List<PlannedBuilding>> carriedByCell = new Dictionary<int, List<PlannedBuilding>>();
		private long vertices, triangles;

		private Vector3 centre;
		private bool centred;
		private Round applied;
		private TerrainHoles.Hole hole;
		private bool holeCut;
		private int holeAsked;

		/// The ring's old floor, and which of its chunks stand down under this world's ground (MoveHole)
		private FairWeather.FairWeatherTerrain terrain;
		private readonly HashSet<int> hiddenTerrain = new HashSet<int>();

		// Buildings
		private LayoutTiles tiles;

		/// The solar gardens' heads, turned to the sun each frame
		private SolarFlowers flowers = new SolarFlowers();
		private WindRotors windRotors = new WindRotors();
		private readonly Dictionary<string, int> kits = new Dictionary<string, int>();
		private readonly Dictionary<int, List<PlannedBuilding>> buildingsByCell = new Dictionary<int, List<PlannedBuilding>>();
		private readonly Dictionary<int, List<GameObject>> solidsByCell = new Dictionary<int, List<GameObject>>();

		/// A cell's hedges, walls and fences as they stand, and the cells whose buildings, planting and borders have been
		/// asked for (taken away with the cell and asked for again when it comes back within reach)
		private readonly Dictionary<int, List<GameObject>> bordersByCell = new Dictionary<int, List<GameObject>>();
		private readonly HashSet<int> standingCells = new HashSet<int>();
		private GeometryGraph wallGraph, gardenGraph, hedgeGraph;
		private readonly Queue<PlannedBuilding> toBuild = new Queue<PlannedBuilding>();

		/// How many of each cell's things wait in the queue, and the cell of the one being made now (-1: none). A far
		/// stand-in gives way by its own cell's things alone: asked of the whole queue, every stand-in in view came back
		/// over its real thing whenever anything anywhere was being made, which on a train is all the time (Majeric's
		/// snapshot K9W3: "the surface of the track bounces back and forth between solid mass and the track itself")
		private readonly Dictionary<int, int> queued = new Dictionary<int, int>();
		private int makingCell = -1;
		private readonly List<TownPiece> pieces = new List<TownPiece>();
		private int buildingCount;
		private bool building;

		/// Whether the scene being played is the dual contouring world's
		public static bool InItsScene => SceneManager.GetActiveScene().name.Contains("DualContour");

		/// Before any scene's objects wake: in this world's scene the layout's own streamers stand down, since they lay
		/// their work on the ground this world replaces. Put back in any other scene, for an editor that keeps its
		/// statics from one play to the next.
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void Switch()
		{
			bool here = InItsScene;
			if (!here && !switched)
			{
				return;
			}
			switched = here;
			// (on the ring too: this world draws the ring's ground and what stands on it, its buildings, ways, farms and planting)
			LayoutCellGround.Enabled = !here;
			LayoutEdges.Enabled = !here;
			LayoutCellGround.OffOnPlanets = false;
			LayoutEdges.OffOnPlanets = false;
			LayoutRivers.Enabled = !here;
			// (the woods stand here as in the first world: its own streamer, told when by the cell loader, which serves nothing else here)
			LayoutWoods.Enabled = true;
			// (and its trees stand on this world's ground, not the planet's heights: beside a cut, in it, off a bank)
			LayoutWoods.Seat = here ? SeatWoods : null;
			// (the far water is painted on the planet's own ground past this world's reach, as in the first world)
			FarWater.Enabled = true;
			CellLoader.Enabled = true;
			// (the stations, their platforms and the train are the network's own, read from the layout's lines: as in the first world)
			World.RailNetwork.Enabled = true;
			LayoutGround.Off = here;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			Instance = null;
			Ring = null;
			if (!InItsScene)
			{
				return;
			}
			GameObject holder = new GameObject("Dual Contour World");
			Instance = holder.AddComponent<DualContourWorld>();
			GameObject ringHolder = new GameObject("Dual Contour Ring");
			Ring = ringHolder.AddComponent<DualContourWorld>();
			Ring.onRing = true;
		}

		private void Update()
		{
			try
			{
				Step();
			}
			catch (Exception e)
			{
				Debug.LogError($"Dual contour world ({BodyName}): stopped at {stage}: {e}");
				stage = Stage.Failed;
			}
		}

		private void Step()
		{
			if (stage == Stage.Failed)
			{
				return;
			}
			if (!FindPlanet())
			{
				return;
			}
			mesher?.Tick();
			if (solids && reader != null && stage != Stage.Waiting && stage != Stage.Loading)
			{
				Skyline();
			}

			switch (stage)
			{
				case Stage.Waiting:
					stage = Stage.Loading;
					string name = BodyName;
					string[] files = Files(name);
					// (the claims' rules found on this thread, as ClaimRules.Load wants the first time; the ring's chart made
					// continuous about the view's place, its anchor, for the recipe's life)
					ClaimRules rules = ClaimRules.Load(name);
					float anchor = onRing ? ViewAlong() : 0;
					loading = Task.Run(() => Load(files, name, anchor, rules));
					break;

				case Stage.Loading:
					if (!loading.IsCompleted)
					{
						return;
					}
					if (loading.IsFaulted)
					{
						throw loading.Exception;
					}
					SetUp();
					stage = Stage.Ready;
					break;

				case Stage.Ready:
					if (!mesher.Idle || round != null && !round.IsCompleted || !ViewPoint(out Vector3 under))
					{
						return;
					}
					if (centred && Vector3.Distance(under, centre) < Recentre)
					{
						return;
					}
					// The ring's chart is continuous only so far round from its anchor, and every shape is kept in it, so a view that
					// has gone far round has the ring's world read again about where it is now: a hitch every 3 km or so of travel
					// round the ring, taken for one chart with no seam in it near the view
					if (recipe.Frame is StripFrame strip && Mathf.Abs(under.x - strip.Anchor) > strip.Space.Length / 2 - 2 * Reach)
					{
						Said($"the view is {under.x - strip.Anchor:F0} m round from the chart's anchor: the ring's world read again about it");
						recipe = null;
						TearDown();
						reader?.Dispose();
						reader = null;
						return;
					}
					centre = under;
					centred = true;
					StartRound();
					stage = Stage.Round;
					break;

				case Stage.Round:
					if (!round.IsCompleted)
					{
						return;
					}
					if (round.IsFaulted)
					{
						throw round.Exception;
					}
					Apply(round.Result);
					stage = Stage.Meshing;
					break;

				case Stage.Meshing:
					if (!mesher.Idle)
					{
						return;
					}
					MoveHole();
					stage = Stage.Holing;
					break;

				case Stage.Holing:
					// (the planet says when its cut is in; a hole that cut nothing is never answered, so idle will do)
					if (!holeCut && (Time.frameCount < holeAsked + 10 || generator.HolesBusy))
					{
						return;
					}
					LetGo();
					rounds++;
					lastRoundMs = roundWatch.Elapsed.TotalMilliseconds;
					stage = Stage.Ready;
					break;
			}
		}

		/// The skyline, made once the planet's host is ready, and ticked each frame. A stand-in gives way where its cell's real
		/// things stand here (its buildings, and its decks once streamed in), within the first world's hand-over distance; past
		/// this world's reach nothing real stands, so the stand-ins are drawn there as in the first world past its tiles
		private void Skyline()
		{
			if (skyline == null)
			{
				ILayoutHost host = null;
				foreach (ILayoutHost candidate in LayoutHosts.WithRing())
				{
					if (candidate.Body == body)
					{
						host = candidate;
					}
				}
				if (host == null || !host.Ready || CellLoader.For(body) == null)
				{
					return;
				}
				skyline = new CitySkyline(reader, host, solids, solids.gameObject.layer, LayoutEdges.BuildingMaterials)
				{
					// (a sky tower's parts, near and far, in this world's own tiles and kinds)
					Tiles = tiles, Kits = kits,
					RealBuilt = (cell, _) => standingCells.Contains(cell) && !Waiting(cell),
					RailBuilt = (cell, _, _, _) => RailStands(cell),
				};
			}
			skyline.Tick(Camera.main);
		}

		/// Whether what carries a cell's railways stands: its buildings (piers, arches) and every length of its decks and
		/// bridges (a span's key holds its cell: GroundShapes.Viaducts)
		private bool RailStands(int cell)
		{
			if (!carriedStanding.Contains(cell) && !carriedPlanned.Contains(cell) || Waiting(cell))
			{
				return false;
			}
			foreach (PlannedSpan span in spans)
			{
				if (span.key >> 46 == cell && !spansStanding.ContainsKey(span.key))
				{
					return false;
				}
			}
			return true;
		}

		/// A line in the refresh log (Temp/refresh.log, beside the planet's own cuts), with how far the view has gone from
		/// the round's centre: what this world was doing when one of Majeric's snapshots shows a tear in the ground
		private void Said(string what)
		{
			float gone = ViewPoint(out Vector3 under) ? Vector3.Distance(under, centre) : -1;
			RefreshLog.Write(onRing ? "contoured ring" : "contoured", $"{what}; the view {gone:F0} m from the round's centre");
		}

		/// Whether anything of a cell's is still to be made: waiting in the queue, or the one in hand
		private bool Waiting(int cell)
		{
			return makingCell == cell || queued.ContainsKey(cell);
		}

		private void Queue(PlannedBuilding planned)
		{
			toBuild.Enqueue(planned);
			queued[planned.cell] = queued.TryGetValue(planned.cell, out int count) ? count + 1 : 1;
		}

		/// The planet and its generator, once its ground and colliders stand. The workshop builds its generator anew
		/// when the planet is chosen again, and everything here hangs on it, so then this starts over.
		private bool FindPlanet()
		{
			if (!body)
			{
				foreach (CelestialBody candidate in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
				{
					if (onRing ? candidate.GetComponent<SpinHabitat>() : candidate.bodyName == Body)
					{
						body = candidate;
					}
				}
				if (!body)
				{
					return false;
				}
			}
			if (onRing)
			{
				// (the ring has no generator: its old floor's chunks are what this world's ground stands in for)
				if (!terrain)
				{
					terrain = body.GetComponentInChildren<FairWeather.FairWeatherTerrain>(true);
				}
				return terrain && terrain.isActiveAndEnabled;
			}
			CelestialBodyGenerator now = body.GetComponentInChildren<CelestialBodyGenerator>();
			if (now != generator)
			{
				TearDown();
				generator = now;
			}
			return generator && generator.TerrainReady && generator.TerrainMaterial;
		}

		private void Load(string[] files, string name, float anchor, ClaimRules rules)
		{
			Read(files, name, anchor, out cells, out reader, out recipe, out rivers, out lakes, out railways);
			recipe.Rules = rules;
			// (the tints don't hang on the chart's anchor, so a rebuild keeps them)
			if (recipe.Frame is StripFrame strip && tints == null)
			{
				string landUsePath = GameAssets.Data($"{Folder}/{name} Land Use.bytes");
				WorldLandUse landUse = File.Exists(landUsePath) ? WorldLandUse.FromBytes(File.ReadAllBytes(landUsePath)) : null;
				tints = new RingGroundTints(strip.Space, cells, landUse);
			}
		}

		/// Where along the ring the view is (m), for the ring's chart's anchor
		private float ViewAlong()
		{
			Camera view = Camera.main;
			return view && body ? FairWeather.GroundSpace.Ring.FromLocal(body.transform.InverseTransformPoint(view.transform.position)).x : 0;
		}

		/// A body's baked layout as this world reads it (the files as Files lists them): the heights, the cells, the plans'
		/// pack, and the recipe with the rivers' channels and the railways' cuttings and bores in it. On a ring (its heights
		/// on a StripGrid) the recipe works in its unrolled chart, continuous about anchor (m along the ring)
		public static void Read(string[] files, string body, float anchor, out WorldCells cells, out CellPack.Reader reader, out GroundRecipe recipe, out List<RiverCourse> rivers,
			out WorldLakes lakes, out List<RailCourse> railways)
		{
			string heightsPath = files[0], cellsPath = files[1], editsPath = files[2], packPath = files[3], lakesPath = files[4], corridorsPath = files[5], lanesPath = files[6];
			WorldHeights heights = WorldHeights.FromBytes(File.ReadAllBytes(heightsPath));
			ISurface surface = LayoutSurfaces.For(body);
			cells = WorldCells.FromBytes(File.ReadAllBytes(cellsPath));
			cells.Surface = surface;
			// (the seeds' index is made on first asking, and not safely from two threads: made here, on this one)
			cells.CellAt(cells.Seeds[0]);
			reader = new CellPack.Reader(packPath, surface);
			GroundFrame frame = heights.Grid is StripGrid strip ? new StripFrame(strip.Space, anchor) : new SphereFrame(((SphereGrid)heights.Grid).Radius);
			recipe = new GroundRecipe(heights, frame, Voxel * Cells) { Body = body };
			lakes = File.Exists(lakesPath) ? WorldLakes.FromBytes(File.ReadAllBytes(lakesPath)) : null;
			if (lakes != null)
			{
				recipe.Beds(lakes);
			}
			WorldGroundEdits edits = WorldGroundEdits.FromBytes(File.ReadAllBytes(editsPath));
			rivers = GroundShapes.Rivers(edits, recipe, lakes);
			WorldLanes lanes = File.Exists(lanesPath) ? WorldLanes.FromBytes(File.ReadAllBytes(lanesPath)) : null;
			railways = File.Exists(corridorsPath) ? GroundShapes.Railways(edits, WorldCorridors.FromBytes(File.ReadAllBytes(corridorsPath)), recipe, lanes) : new List<RailCourse>();
			foreach (PadEdit pad in edits.Pads)
			{
				if (pad.portal && railways.Count > 0)
				{
					recipe.Add(pad);
				}
			}
		}

		/// For a picture: the middle of a cell's first crossing that has been planned (a bridge, a ford, a level crossing),
		/// and the way along its deck. False until the cell's round has been worked
		public static bool Crossing(int cell, out Vector3 at, out Vector3 along)
		{
			at = along = Vector3.zero;
			PlannedCrossing found = Instance ? Instance.crossings.Find(c => c.key / 64 == cell) : null;
			if (found == null)
			{
				return false;
			}
			at = found.middle;
			along = Vector3.ProjectOnPlane(found.deck[found.deck.Length - 1] - found.deck[0], at.normalized).normalized;
			return true;
		}

		/// A bore's mouth on a railway (a corridor's number; which: 0 the first mouth along the line, 1 the next): where
		/// its track stands at the face, in the body's metres, and a place on the track to look at it from, so far back
		/// out along the line, or, less than nothing, so far into the bore along its own course. For looking at.
		public static bool Mouth(int corridor, int which, float back, out Vector3 at, out Vector3 from)
		{
			at = from = Vector3.zero;
			RailCourse course = Instance && Instance.railways != null ? Instance.railways.Find(c => c.corridor == corridor) : null;
			for (int i = 0; course != null && i < course.bore.Length; i++)
			{
				int outside = i > 0 && course.bore[i] && !course.bore[i - 1] ? i - 1 : i + 1 < course.bore.Length && course.bore[i] && !course.bore[i + 1] ? i + 1 : -1;
				if (outside < 0 || which-- > 0)
				{
					continue;
				}
				float radius = Instance.recipe.BaseRadius;
				at = course.directions[i] * (radius + course.track[i]);
				Vector3 outward = Vector3.ProjectOnPlane(course.directions[outside] - course.directions[i], course.directions[i]).normalized;
				from = at + outward * Mathf.Max(back, 0);
				// Into the bore: point by point along the track, as far as the bore goes
				int step = i - outside;
				float left = -back;
				for (int j = i; left > 0 && j + step >= 0 && j + step < course.bore.Length && course.bore[j + step]; j += step)
				{
					Vector3 here = course.directions[j] * (radius + course.track[j]), next = course.directions[j + step] * (radius + course.track[j + step]);
					float length = Vector3.Distance(here, next);
					from = Vector3.Lerp(here, next, Mathf.Clamp01(left / length));
					left -= length;
				}
				return true;
			}
			return false;
		}

		/// The files Read takes, for a body
		public static string[] Files(string body) => new[]
		{
			GameAssets.Data($"{Folder}/{body} Heights.bytes"), GameAssets.Data($"{Folder}/{body} Cells.bytes"), GameAssets.Data($"{Folder}/{body} Ground Edits.bytes"),
			GameAssets.Data($"{Folder}/{body} Cells Plan.pack"), GameAssets.Data($"{Folder}/{body} Lakes.bytes"),
			GameAssets.Data($"{Folder}/{body} Corridors.bytes"), GameAssets.Data($"{Folder}/{body} Lanes.bytes"),
		};

		private void SetUp()
		{
			ComputeShader compute = Resources.Load<ComputeShader>("DualContour/DualContouring");
			if (!compute)
			{
				throw new InvalidOperationException("no DualContour/DualContouring compute shader in Resources");
			}
			// (on the ring the meshes are in the body's own metres, the chart bent onto its floor on the GPU)
			float metre = onRing ? 1 : 1 / recipe.BaseRadius;
			mesher = new GroundMesher(compute, Cells, Voxel, metre, 16) { DensityDone = density => densities.Add(density) };
			if (recipe.Frame is StripFrame strip)
			{
				mesher.RingRadius = strip.Space.Radius;
				mesher.RingStep = 2 * Mathf.PI / strip.Space.Chunks;
			}

			// The ground's own material: the planet's, with its numbers, in the shader that reads a vertex's bed; on the ring the
			// ring's own rules, with the old floor's numbers (its palette, Humble Abode's, and its noise)
			Shader contoured = Resources.Load<Shader>(onRing ? "DualContour/RingContoured" : "DualContour/EarthContoured");
			if (contoured)
			{
				groundMaterial = new Material(contoured) { name = onRing ? "Contoured Ring Ground" : "Contoured Ground", hideFlags = HideFlags.DontSave };
				// (the copy puts nought in everything the planet's material hasn't got, the bed's colours and sizes among
				// them, which drew the beds black: those are put back as the shader has them)
				Material fresh = new Material(contoured) { hideFlags = HideFlags.DontSave };
				Material planet = onRing ? terrain.GroundMaterial : PlanetMaterial();
				if (planet)
				{
					groundMaterial.CopyPropertiesFromMaterial(planet);
				}
				if (onRing)
				{
					// (what the old floor's material hasn't got: the chart, the dapple, and each cell's tint)
					foreach (string number in new[] { "_GroundDapple", "_GroundDappleScale", "_CellTintStrength" })
					{
						groundMaterial.SetFloat(number, fresh.GetFloat(number));
					}
					FairWeather.RingStrip space = ((StripFrame)recipe.Frame).Space;
					groundMaterial.SetVector(RingChartId, new Vector4(space.Radius, 2 * Mathf.PI / space.Chunks, 0, 0));
					// (none of it drawn until the old floor under it stands down, HideFloor)
					groundMaterial.SetVector(RingShownId, new Vector4(0, 0, space.Length, 1));
					if (tints != null)
					{
						tintTexture = tints.Texture();
						groundMaterial.SetTexture(CellTintsId, tintTexture);
						groundMaterial.SetVector(CellTintGridId, new Vector4(tints.Length, tints.HalfWidth, tints.Along, tints.Across));
					}
					// (the old floor past the reach in the same look, none of it clipped)
					floorMaterial = new Material(groundMaterial) { name = "Old Floor in the Contoured Look", hideFlags = HideFlags.DontSave };
					floorMaterial.EnableKeyword(OldFloorKeyword);
					floorMaterial.SetVector(RingShownId, Vector4.zero);
					DressFloor();
				}
				foreach (string colour in new[] { "_BedBrown", "_BedGrey" })
				{
					groundMaterial.SetColor(colour, fresh.GetColor(colour));
				}
				foreach (string number in new[] { "_BedRagged", "_BedEdge", "_BedGloss", "_Dapple", "_DotSize", "_DotShade", "_DotHue", "_DotCover", "_WayRagged" })
				{
					groundMaterial.SetFloat(number, fresh.GetFloat(number));
				}
				// (a way's colour is the paths' own, from the one place every path's look comes from: a lane's rolled earth)
				groundMaterial.SetColor("_WayColour", PathStyle.Surface(SocketKind.Lane));
				// (and each kind of way's own, with a street's kerb in its province's stone)
				GroundShapes.SetWayLooks();
				Destroy(fresh);
			}
			else
			{
				Debug.LogWarning("Dual contour world: no DualContour/EarthContoured shader in Resources; the beds are not drawn");
			}

			// (the planet's ground and water in the generator's space, its radius 1; the ring's in the body's own metres)
			int layer = onRing ? terrain.gameObject.layer : generator.gameObject.layer;
			Transform drawnIn = onRing ? body.transform : generator.transform;
			ground = Holder("Contoured Ground", drawnIn, layer);
			waters = Holder("Contoured Rivers", drawnIn, layer);
			solids = Holder("Contoured Buildings", body.transform, layer);
			liningHolder = Holder("Contoured Bores", body.transform, layer);
			boreRuns = GroundShapes.BoreRuns(railways, recipe.Frame);
			// (and the track in the open, made and taken away with them)
			boreRuns.AddRange(GroundShapes.TrackRuns(railways, recipe.Frame));
			foreach (BoreRun run in boreRuns)
			{
				ToBody(run.points);
				run.middle = recipe.Frame.ToSurface(run.middle);
			}
			boreGraph = LayoutEdges.FeatureGraph("World/Rail/Rail Bore");
			trackGraph = LayoutEdges.FeatureGraph("World/Rail/Rail Track");
			deckGraph = LayoutEdges.FeatureGraph("World/Rail/Rail Viaduct Deck");
			girderGraph = LayoutEdges.FeatureGraph("World/Bridges/Bridge Girder Span");
			abutmentGraph = LayoutEdges.FeatureGraph("World/Bridges/Bridge Abutment");
			portalGraph = LayoutEdges.FeatureGraph("World/Rail/Rail Hill Portal");
			bridgeKitGraph = LayoutEdges.FeatureGraph("World/Bridges/Bridge");
			laneBridgeGraph = LayoutEdges.FeatureGraph("World/Rail/Lane Bridge");
			levelCrossingGraph = LayoutEdges.FeatureGraph("World/Rail/Rail Level Crossing");
			wallGraph = LayoutEdges.Graph("Field Wall");
			gardenGraph = LayoutEdges.Graph("Garden Wall");
			hedgeGraph = LayoutEdges.Graph("Hedge Line");
			portalTemplateHolder = Holder("Portal Templates", liningHolder, layer);
			portalTemplateHolder.gameObject.SetActive(false);
			Material lining = GameAssets.Load<Material>("Assets/GeometryNodes/World/Rail/Rail Bore Lining.mat");
			// (the graph's slots, as LayoutEdges gives them: the lining's four, the lamps', the cyan strip's)
			Material lamp = GameAssets.Load<Material>("Assets/GeometryNodes/World/Rail/Rail Lamp.mat"), cyan = GameAssets.Load<Material>("Assets/GeometryNodes/World/Rail/Rail Cyan Strip.mat");
			boreMaterials = new[] { lining, lining, lining, lining, lamp, cyan };
			portalMaterials = new[] { null, null, null, null, lamp, cyan };
			tiles = new LayoutTiles(Array.Empty<GeometryGraph>(), Holder("Building Collider Templates", solids, layer), layer);
			flowers = new SolarFlowers();
			windRotors = new WindRotors();
			LakeBounds();
			Debug.Log($"Dual contour world ({BodyName}): {lakes?.Lakes.Length ?? 0} lakes and ponds, {rivers.Count} rivers as {recipe.ChannelCount} channel reaches, {railways.Count} railways as {recipe.RailCount} cuttings and bores; reach {Reach} m, {Voxel} m cells");
		}

		/// The planet's own ground's material, which the contoured ground's is copied from: Humble Abode's, for the ring too
		private Material PlanetMaterial()
		{
			CelestialBodyGenerator planet = generator ? generator : Instance ? Instance.generator : null;
			return planet ? planet.TerrainMaterial : null;
		}

		/// Points the recipe gave, in its space, put in the body's own in place (on the sphere they are already)
		private void ToBody(Vector3[] points)
		{
			if (!recipe.Frame.Flat)
			{
				return;
			}
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = recipe.Frame.ToSurface(points[i]);
			}
		}

		/// What a round planned, in the recipe's space, put in the body's own, where it is placed (on the sphere it is already)
		private void ToBody(Round result)
		{
			GroundFrame frame = recipe.Frame;
			if (!frame.Flat)
			{
				return;
			}
			foreach (List<PlannedBuilding> list in new[] { result.buildings, result.carriedBuildings })
			{
				foreach (PlannedBuilding planned in list)
				{
					Vector3 at = planned.at;
					planned.up = frame.ToSurfaceDirection(at, planned.up);
					planned.forward = frame.ToSurfaceDirection(at, planned.forward);
					if (planned.run != null)
					{
						ToBody(planned.run);
					}
					planned.at = frame.ToSurface(at);
				}
			}
			foreach (PlannedCrossing crossing in result.crossings)
			{
				ToBody(crossing.deck);
				crossing.middle = frame.ToSurface(crossing.middle);
			}
			foreach (PlannedSpan span in result.spans)
			{
				ToBody(span.points);
				span.middle = frame.ToSurface(span.middle);
			}
		}

		/// A chunk's bounds on the ring, where the GPU bends its box onto the floor: its corners, a little over for the
		/// layer of cells below it, in the body's space. Null on the sphere, where the box is its own
		private Bounds? Bent(Vector3Int box)
		{
			if (!recipe.Frame.Flat)
			{
				return null;
			}
			float size = recipe.BoxSize, over = size * 0.075f;
			Vector3 low = new Vector3(box.x, box.y, box.z) * size - Vector3.one * over;
			Bounds bounds = new Bounds(recipe.Frame.ToSurface(low), Vector3.zero);
			for (int corner = 1; corner < 8; corner++)
			{
				Vector3 offset = new Vector3(corner & 1, (corner >> 1) & 1, (corner >> 2) & 1) * (size + 2 * over);
				bounds.Encapsulate(recipe.Frame.ToSurface(low + offset));
			}
			return bounds;
		}

		private static Transform Holder(string label, Transform parent, int layer)
		{
			GameObject holder = new GameObject(label) { layer = layer, hideFlags = HideFlags.DontSave };
			holder.transform.SetParent(parent, false);
			return holder.transform;
		}

		/// The point on the base sphere under the view, in the body's metres
		private bool ViewPoint(out Vector3 under)
		{
			under = default;
			Camera view = Camera.main;
			if (!view)
			{
				return false;
			}
			Vector3 local = body.transform.InverseTransformPoint(view.transform.position);
			if (local.sqrMagnitude < 1)
			{
				return false;
			}
			if (recipe.Frame.Flat)
			{
				// (the ring's floor under the view, in its chart: none while the view is off the floor, past a wall or far over it)
				Vector3 chart = recipe.Frame.FromSurface(local);
				if (chart.y < -100 || chart.y > 1000 || recipe.Frame.Beyond(chart, 100))
				{
					return false;
				}
				under = recipe.Frame.Foot(chart);
				return true;
			}
			under = local.normalized * recipe.BaseRadius;
			return true;
		}

		private void StartRound()
		{
			roundWatch = System.Diagnostics.Stopwatch.StartNew();
			Vector3 at = centre;
			Said($"round {rounds + 1} begun, {chunks.Count} pieces of ground standing");
			float reach = Reach;
			// What stands already, and which faces its surface leaves by: followed, not worked out again
			Dictionary<Vector3Int, int> standing = new Dictionary<Vector3Int, int>(chunks.Count);
			foreach (KeyValuePair<Vector3Int, GroundChunk> pair in chunks)
			{
				standing[pair.Key] = pair.Value.Faces;
			}
			float carriedReach = CarriedReach;
			round = Task.Run(() => Work(recipe, cells, reader, plannedCells, densities, at, reach, standing, carriedPlanned, carriedReach));
		}

		/// A round's work, off the main thread: the plots of cells newly within reach, then the boxes the ground passes
		/// through, found by following the surface out from under the view through the faces it leaves each box by
		public static Round Work(GroundRecipe recipe, WorldCells cells, CellPack.Reader reader, HashSet<int> plannedCells, ConcurrentBag<float[]> densities, Vector3 at,
			float reach, Dictionary<Vector3Int, int> standing, HashSet<int> carriedPlanned, float carriedReach)
		{
			// (shapes are added in a round: nobody else asks the ground meanwhile, GroundRecipe.Gate)
			lock (recipe.Gate)
			{
				return Working(recipe, cells, reader, plannedCells, densities, at, reach, standing, carriedPlanned, carriedReach);
			}
		}

		/// How far over the natural ground this world's ground must stand for nothing of the woods to be planted there (m):
		/// a railway's embankment, which the layout's claims keep clear only as wide as its own lower banks
		private const float WoodsOffBank = 0.75f;

		/// The woods' ground (LayoutWoods.Seat): each point's height as this world's ground has it, so a tree beside a
		/// river's channel or a cutting stands on the cut ground, not over it; none on a made-up bank
		private static void SeatWoods(Vector3[] directions, float[] heights, float scale)
		{
			// (the woods ask for both bodies alike, and say not which: the ring's feet are its floor's points, a metre a unit)
			DualContourWorld world = Ring && OnRingFloor(Ring.recipe, directions, scale) ? Ring : Instance;
			GroundRecipe ground = world ? world.recipe : null;
			if (ground == null || ground.Frame.Flat != (world == Ring))
			{
				return;
			}
			GroundRecipe.Scratch scratch = new GroundRecipe.Scratch();
			lock (ground.Gate)
			{
				for (int i = 0; i < directions.Length; i++)
				{
					Vector3 up = ground.Frame.FootOf(directions[i]);
					// (the host's heights are the ground's whole radius, in its own units: ILayoutHost.AskHeights; on the ring
					// the height over the floor, in metres)
					float shaped = ground.RadiusAt(up, scratch);
					heights[i] = shaped - ground.BaseRadius > ground.HeightAt(up) + WoodsOffBank ? float.NaN : shaped / scale;
				}
			}
		}

		/// Whether the woods' feet are the ring's: a metre a unit, and the first on its floor
		private static bool OnRingFloor(GroundRecipe ring, Vector3[] feet, float scale)
		{
			if (ring == null || !(ring.Frame is StripFrame strip) || feet.Length == 0 || Mathf.Abs(scale - 1) > 1e-4f)
			{
				return false;
			}
			Vector3 chart = strip.Space.FromLocal(feet[0]);
			return Mathf.Abs(chart.z) < 50 && Mathf.Abs(chart.y) <= strip.Space.HalfWidth + 50;
		}

		private static Round Working(GroundRecipe recipe, WorldCells cells, CellPack.Reader reader, HashSet<int> plannedCells, ConcurrentBag<float[]> densities, Vector3 at,
			float reach, Dictionary<Vector3Int, int> standing, HashSet<int> carriedPlanned, float carriedReach)
		{
			Round result = new Round { centre = at };
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

			// The cells within reach, and a way past it: their buildings, and plots in the recipe before any density is asked
			HashSet<Vector3Int> changed = new HashSet<Vector3Int>();
			GroundFrame frame = recipe.Frame;
			// (on the ring's chart, along it and across it; nothing past its walls)
			Vector3 up = frame.Up(at);
			Vector3 east = frame.Flat ? Vector3.right : Vector3.Cross(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right, up).normalized;
			Vector3 north = frame.Flat ? Vector3.forward : Vector3.Cross(up, east);
			float planReach = reach + PlanPast;
			for (float y = -planReach; y <= planReach; y += 24)
			{
				for (float x = -planReach; x <= planReach; x += 24)
				{
					Vector3 point = at + east * x + north * y;
					// (on the ring, a band along it the floor's whole width)
					if ((frame.Flat ? Mathf.Abs(x) <= planReach : x * x + y * y <= planReach * planReach) && !frame.Beyond(point, 24))
					{
						result.cells.Add(cells.CellAt(frame.ToSurface(point)));
					}
				}
			}
			List<LayoutEdges.Prepared> newlyPlanned = new List<LayoutEdges.Prepared>();
			foreach (int cell in result.cells)
			{
				if (plannedCells.Add(cell))
				{
					// (the plan as the game completes it when the cell loads: its farms, hero and town are planned then)
					LayoutEdges.Prepared prepared = LayoutEdges.Prepare(reader, cell);
					result.buildings.AddRange(GroundShapes.Buildings(prepared.plan, recipe, changed));
					// (the rivers' dressing: river grass, reeds, gravel and rocks, as the first world seeds them)
					result.buildings.AddRange(GroundShapes.Dressing(reader, cells, cell, recipe));
					result.buildings.AddRange(GroundShapes.Shores(prepared.plan, recipe));
					// (a culvert's stone face where the line's bank crosses a stream, a trough where a stream crosses its cutting)
					result.buildings.AddRange(GroundShapes.RiverCrossings(prepared.plan, recipe, changed));
					GroundShapes.Ways(prepared, recipe, changed);
					// (a farmed cell's fields, drawn on the ground in each crop's colours: the vertices carry them)
					if (prepared.plan.farm != null && prepared.plan.farm.parcels.Count > 0)
					{
						recipe.AddFields(prepared.plan, prepared.plan.farm, changed);
					}
					newlyPlanned.Add(prepared);
				}
			}
			foreach (Vector3Int box in changed)
			{
				standing.Remove(box);
			}
			// (every plot and way of these cells is in the recipe now, so a building's ground is what it will be)
			GroundRecipe.Scratch mine = new GroundRecipe.Scratch();
			foreach (LayoutEdges.Prepared prepared in newlyPlanned)
			{
				result.crossings.AddRange(GroundShapes.Crossings(prepared, recipe, mine, changed));
				result.buildings.AddRange(GroundShapes.Borders(prepared, recipe.Frame));
			}
			// What carries the railways over the ground, to its own reach: decks, piers, arches and river bridges, of every
			// cell that far off with a railway in it, each planned once. After the near cells' shapes, so a pier by a
			// plot or a way stands on the ground as it will be
			float carriedPlan = Mathf.Max(carriedReach, reach) + PlanPast;
			for (float y = -carriedPlan; y <= carriedPlan; y += 48)
			{
				for (float x = -carriedPlan; x <= carriedPlan; x += 48)
				{
					Vector3 point = at + east * x + north * y;
					if ((frame.Flat ? Mathf.Abs(x) <= carriedPlan : x * x + y * y <= carriedPlan * carriedPlan) && !frame.Beyond(point, 48))
					{
						result.carried.Add(cells.CellAt(frame.ToSurface(point)));
					}
				}
			}
			result.carried.UnionWith(result.cells);
			foreach (int cell in result.carried)
			{
				if (!carriedPlanned.Add(cell))
				{
					continue;
				}
				bool railway = false;
				foreach (CellPiece piece in reader.Read(cell).pieces)
				{
					railway |= WorldCorridors.IsRailway(piece.kind);
				}
				if (railway)
				{
					// (the plan as the game completes it, as the near cells' are read)
					GroundShapes.Viaducts(LayoutEdges.Prepare(reader, cell).plan, recipe, mine, result.spans, result.carriedBuildings);
				}
			}
			foreach (Vector3Int box in changed)
			{
				standing.Remove(box);
			}
			foreach (PlannedBuilding planned in result.buildings)
			{
				// (what is planted, and a hedge, a wall or a fence, on the ground as it now is; a building asked whether it comes up to its floor)
				if (planned.planted || planned.border != EdgeKind.None)
				{
					GroundShapes.Stand(planned, recipe, mine);
				}
				else if (planned.turnout == null && planned.pier == 0 && !planned.dressing)
				{
					planned.levelled = GroundShapes.Levelled(planned, recipe, mine);
				}
			}
			result.plansMs = watch.Elapsed.TotalMilliseconds;
			watch.Restart();

			// From the box holding the ground under the view, and its neighbours in case that ground lies in a face
			Vector3 start = frame.Lift(frame.Foot(at), recipe.RadiusAt(at, mine));
			HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
			List<Vector3Int> wave = new List<Vector3Int>();
			Vector3Int first = recipe.Box(start);
			for (int i = -1; i < 6; i++)
			{
				Vector3Int box = i < 0 ? first : first + Step(i);
				seen.Add(box);
				wave.Add(box);
			}

			float box2 = recipe.BoxSize / 2;
			float limit = reach + recipe.BoxSize;
			int length = GroundMesher.DensityLength(Cells);
			using ThreadLocal<GroundRecipe.Scratch> scratch = new ThreadLocal<GroundRecipe.Scratch>(() => new GroundRecipe.Scratch());
			while (wave.Count > 0)
			{
				result.worked += wave.Count;
				int[] faces = new int[wave.Count];
				float[][] filled = new float[wave.Count][];
				List<Vector3Int> current = wave;
				Parallel.For(0, current.Count, i =>
				{
					Vector3Int box = current[i];
					if (standing.TryGetValue(box, out int known))
					{
						faces[i] = known | 1 << 30;
						return;
					}
					if (!densities.TryTake(out float[] density))
					{
						density = new float[length];
					}
					if (recipe.Fill(box, Cells, Voxel, density, scratch.Value, out faces[i]))
					{
						filled[i] = density;
					}
					else
					{
						densities.Add(density);
						faces[i] = -1;
					}
				});

				wave = new List<Vector3Int>();
				for (int i = 0; i < current.Count; i++)
				{
					if (faces[i] < 0)
					{
						continue;
					}
					Vector3Int box = current[i];
					int leaves = faces[i] & 63;
					result.wanted.Add(box);
					if (filled[i] != null)
					{
						result.fills.Add((box, filled[i], leaves));
					}
					for (int face = 0; face < 6; face++)
					{
						Vector3Int next = box + Step(face);
						if ((leaves & 1 << face) == 0 || seen.Contains(next))
						{
							continue;
						}
						Vector3 middle = new Vector3(next.x, next.y, next.z) * recipe.BoxSize + Vector3.one * box2;
						// (how far across the ground, not how far off: over a deep sea or by a cliff the ground under the view
						// is hundreds of metres below what stands round it, and measured straight the reach came short of
						// the planet's hole, leaving a ring cut away with nothing in it)
						// (on the ring, a band along its chart the floor's whole width, and no box past its walls but those the
						// ground's edge, a voxel into each wall, passes into)
						bool within = frame.Flat
							? Mathf.Abs(middle.x - at.x) <= limit && !frame.Beyond(middle, box2 + Voxel)
							: (middle - up * Vector3.Dot(middle, up)).magnitude <= limit;
						if (within)
						{
							seen.Add(next);
							wave.Add(next);
						}
					}
				}
			}
			result.fillsMs = watch.Elapsed.TotalMilliseconds;
			return result;
		}

		/// A box's neighbour through a face, in GroundRecipe.Fill's order: -x, +x, -y, +y, -z, +z
		private static Vector3Int Step(int face)
		{
			int sign = (face & 1) == 0 ? -1 : 1;
			return face / 2 == 0 ? new Vector3Int(sign, 0, 0) : face / 2 == 1 ? new Vector3Int(0, sign, 0) : new Vector3Int(0, 0, sign);
		}

		/// A round's results taken up on the main thread: its chunks asked of the mesher, its water and its buildings
		private void Apply(Round result)
		{
			applied = result;
			Said($"round worked in {roundWatch.Elapsed.TotalSeconds:F1} s: {result.fills.Count} pieces to mesh, {result.wanted.Count} wanted");
			// (what the round planned is placed in the body's own space)
			ToBody(result);
			float size = onRing ? recipe.BoxSize : recipe.BoxSize / recipe.BaseRadius;
			foreach ((Vector3Int box, float[] density, int faces) in result.fills)
			{
				if (!chunks.TryGetValue(box, out GroundChunk chunk))
				{
					chunks[box] = chunk = new GroundChunk(box, size, ground, groundMaterial ? groundMaterial : PlanetMaterial(), ground.gameObject.layer, Bent(box));
				}
				if (chunk.Density != null)
				{
					densities.Add(chunk.Density);
				}
				chunk.Faces = faces;
				chunk.Density = density;
				mesher.Request(chunk, true);
			}

			crossings.AddRange(result.crossings);
			spans.AddRange(result.spans);
			Waters(result.centre);
			Linings(result.centre);

			foreach (PlannedBuilding planned in result.buildings)
			{
				if (!buildingsByCell.TryGetValue(planned.cell, out List<PlannedBuilding> list))
				{
					buildingsByCell[planned.cell] = list = new List<PlannedBuilding>();
				}
				list.Add(planned);
			}
			foreach (PlannedBuilding planned in result.carriedBuildings)
			{
				if (!carriedByCell.TryGetValue(planned.cell, out List<PlannedBuilding> list))
				{
					carriedByCell[planned.cell] = list = new List<PlannedBuilding>();
				}
				list.Add(planned);
			}
			// (a cell new to the round, or one that went out of reach and is back: all it holds asked for)
			foreach (int cell in result.cells)
			{
				if (buildingsByCell.TryGetValue(cell, out List<PlannedBuilding> held) && standingCells.Add(cell))
				{
					foreach (PlannedBuilding planned in held)
					{
						Queue(planned);
					}
				}
			}
			// (and what carries its railways, of a cell new to that further reach)
			foreach (int cell in result.carried)
			{
				if (carriedByCell.TryGetValue(cell, out List<PlannedBuilding> held) && carriedStanding.Add(cell))
				{
					foreach (PlannedBuilding planned in held)
					{
						Queue(planned);
					}
				}
			}
			if (toBuild.Count > 0 && !building)
			{
				StartCoroutine(Build());
			}
		}

		/// The hole in the planet's own ground and colliders moved under the round's ground, now that its colliders stand
		private void MoveHole()
		{
			if (onRing)
			{
				HideFloor();
				holeCut = true;
				holeAsked = Time.frameCount;
				return;
			}
			Vector3 up = applied.centre.normalized;
			Vector3 east = Vector3.Cross(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right, up).normalized;
			float angle = Mathf.Max(Reach - HoleShort, 60) / recipe.BaseRadius;
			float tangent = Mathf.Tan(angle), cosine = Mathf.Cos(angle);
			TerrainHoles.Hole moved = new TerrainHoles.Hole
			{
				centre = up,
				east = east,
				north = Vector3.Cross(up, east),
				x = new Vector2(-tangent, tangent),
				y = new Vector2(-tangent, tangent),
				// (the middle of a triangle as the cut gives it: its corners' sum, in the generator's space)
				Only = sum => Vector3.Dot(sum.normalized, up) >= cosine,
			};
			holeCut = false;
			holeAsked = Time.frameCount;
			Said($"ground meshed at {roundWatch.Elapsed.TotalSeconds:F1} s; the planet's hole moved under it");
			if (hole == null)
			{
				TerrainHoles.Add(body, moved);
			}
			else
			{
				TerrainHoles.Replace(body, new[] { moved }, new[] { hole });
			}
			hole = moved;
			generator.WhenHolesCut(() => holeCut = true);
			// (only with the ground's own material: drawn with the planet's, it would be cut away with it)
			if (groundMaterial)
			{
				float metre = 1 / recipe.BaseRadius;
				generator.TerrainMaterial.SetVector(ContourHoleId, new Vector4(up.x, up.y, up.z, (Reach - PlanetShort) * metre));
				groundMaterial.SetVector(ContourHoleId, new Vector4(up.x, up.y, up.z, (Reach - DrawnShort) * metre));
			}
		}

		/// Every renderer of the ring's old floor drawn with floorMaterial, its own kept to give back
		private void DressFloor()
		{
			if (!floorMaterial || !terrain)
			{
				return;
			}
			foreach (MeshRenderer drawn in terrain.GetComponentsInChildren<MeshRenderer>(true))
			{
				if (drawn.sharedMaterial != floorMaterial)
				{
					floorMaterials[drawn] = drawn.sharedMaterial;
					drawn.sharedMaterial = floorMaterial;
				}
			}
		}

		/// The old floor's chunks this world's ground covers whole with the view at s (m along the ring) and a reach: those lying
		/// wholly within the reach less one chunk, along the ring
		public static HashSet<int> FloorCovered(FairWeather.RingStrip space, float s, float reach)
		{
			s = space.Wrap(s);
			float inner = reach - space.ChunkLength;
			HashSet<int> covered = new HashSet<int>();
			for (int c = 0; c < space.Chunks; c++)
			{
				float from = space.Delta(s, space.ChunkStart(c)), to = from + space.ChunkLength;
				if (Mathf.Max(Mathf.Abs(from), Mathf.Abs(to)) <= inner)
				{
					covered.Add(c);
				}
			}
			return covered;
		}

		/// The ring's old floor stood down under this world's ground: every chunk of it (a slice of the ring's whole width,
		/// which this ground covers wall to wall) lying wholly within the reach less one chunk along the ring; the rest
		/// shown again, so the two never overlap and the old floor carries on past the band
		private void HideFloor()
		{
			FairWeather.RingStrip space = ((StripFrame)recipe.Frame).Space;
			HashSet<int> covered = FloorCovered(space, applied.centre.x, Reach);
			// (any of its chunks made again since drawn in the new look too)
			DressFloor();
			// (and this ground drawn only over the chunks stood down: a run of them, from the first's start to the last's end)
			if (groundMaterial)
			{
				int first = -1;
				foreach (int c in covered)
				{
					if (!covered.Contains((c + space.Chunks - 1) % space.Chunks))
					{
						first = c;
					}
				}
				groundMaterial.SetVector(RingShownId, first < 0 ? new Vector4(0, 0, space.Length, 1) : new Vector4(space.ChunkStart(first), covered.Count * space.ChunkLength, space.Length, 1));
			}
			foreach (int c in hiddenTerrain)
			{
				if (!covered.Contains(c))
				{
					terrain.Show(c, true);
				}
			}
			foreach (int c in covered)
			{
				terrain.Show(c, false);
			}
			hiddenTerrain.Clear();
			hiddenTerrain.UnionWith(covered);
			Said($"ground meshed at {roundWatch.Elapsed.TotalSeconds:F1} s; {covered.Count} of the old floor's chunks stand down under it");
		}

		/// The chunks the round no longer wants, let go now the planet's own ground is back under them
		private void LetGo()
		{
			List<Vector3Int> gone = new List<Vector3Int>();
			vertices = 0;
			triangles = 0;
			foreach (KeyValuePair<Vector3Int, GroundChunk> pair in chunks)
			{
				if (applied.wanted.Contains(pair.Key))
				{
					vertices += pair.Value.VertexCount;
					triangles += pair.Value.IndexCount / 3;
				}
				else
				{
					gone.Add(pair.Key);
				}
			}
			foreach (Vector3Int box in gone)
			{
				chunks[box].Release();
				chunks.Remove(box);
			}
			Said($"round done in {roundWatch.Elapsed.TotalSeconds:F1} s: {gone.Count} pieces let go, {chunks.Count} kept; the planet's cut {(holeCut ? "answered" : "NOT answered (taken as idle)")}");

			// Buildings of cells well out of reach
			List<int> far = new List<int>();
			foreach (int cell in buildingsByCell.Keys)
			{
				if (!applied.cells.Contains(cell) && standingCells.Contains(cell))
				{
					far.Add(cell);
				}
			}
			foreach (int cell in far)
			{
				standingCells.Remove(cell);
				tiles.Remove(cell);
				flowers.Remove(cell);
				windRotors.Remove(cell);
				if (solidsByCell.TryGetValue(cell, out List<GameObject> stood))
				{
					foreach (GameObject solid in stood)
					{
						Destroy(solid);
					}
					solidsByCell.Remove(cell);
				}
				if (bordersByCell.TryGetValue(cell, out List<GameObject> lines))
				{
					foreach (GameObject line in lines)
					{
						if (line)
						{
							MergedMeshes.DestroyMeshes(line.transform, _ => false);
							Destroy(line);
						}
					}
					bordersByCell.Remove(cell);
				}
				buildingCount = Mathf.Max(0, buildingCount - buildingsByCell[cell].Count);
				// (its piers went with its tiles, and are still within their own reach: stood again)
				if (carriedStanding.Contains(cell) && carriedByCell.TryGetValue(cell, out List<PlannedBuilding> piers))
				{
					foreach (PlannedBuilding planned in piers)
					{
						Queue(planned);
					}
				}
			}
			// What carried the railways in cells past that further reach (none of them near: the near cells are all within it)
			far.Clear();
			foreach (int cell in carriedStanding)
			{
				if (!applied.carried.Contains(cell))
				{
					far.Add(cell);
				}
			}
			foreach (int cell in far)
			{
				carriedStanding.Remove(cell);
				if (standingCells.Contains(cell))
				{
					continue;
				}
				tiles.Remove(cell);
				if (solidsByCell.TryGetValue(cell, out List<GameObject> stood))
				{
					foreach (GameObject solid in stood)
					{
						Destroy(solid);
					}
					solidsByCell.Remove(cell);
				}
			}
			if (toBuild.Count > 0 && !building)
			{
				StartCoroutine(Build());
			}
		}

		/// Each lake's middle and how far its water reaches from it (m), for finding the lakes near the view
		private void LakeBounds()
		{
			int count = lakes?.Lakes.Length ?? 0;
			lakeMiddles = new Vector3[count];
			lakeReaches = new float[count];
			for (int l = 0; l < count; l++)
			{
				Lake lake = lakes.Lakes[l];
				if (lake.points == null || lake.points.Length == 0 || lake.triangles == null || lake.triangles.Length == 0)
				{
					lakeReaches[l] = -1;
					continue;
				}
				GroundFrame frame = recipe.Frame;
				Vector3 sum = Vector3.zero;
				foreach (Vector3 point in lake.points)
				{
					sum += frame.FootOf(point);
				}
				// (a foot: on the sphere a direction, on the ring's chart its floor's point)
				lakeMiddles[l] = frame.Flat ? sum / lake.points.Length : sum.normalized;
				foreach (Vector3 point in lake.points)
				{
					lakeReaches[l] = Mathf.Max(lakeReaches[l], frame.Apart(frame.FootOf(point), lakeMiddles[l]));
				}
			}
		}

		/// The water within reach. The rivers' is made anew each round, in stretches that stop where a lake's own water
		/// takes over; a lake's is made once, whole, when any of it comes within reach, and let go when all of it has
		/// left. The beds are the ground's own.
		private void Waters(Vector3 at)
		{
			for (int i = waters.childCount - 1; i >= 0; i--)
			{
				GameObject old = waters.GetChild(i).gameObject;
				if (old.name.StartsWith("River"))
				{
					Destroy(old.GetComponent<MeshFilter>().sharedMesh);
					Destroy(old);
				}
			}
			if (!waterMaterial)
			{
				Shader shader = Shader.Find("HumbleAbode/World Water");
				waterMaterial = shader ? new Material(shader) { name = "River Water", hideFlags = HideFlags.DontSave } : null;
			}

			GroundFrame frame = recipe.Frame;
			Vector3 up = frame.Flat ? at : at.normalized;
			float radius = recipe.BaseRadius;
			float cosine = frame.Flat ? 0 : Mathf.Cos((Reach + 32) / radius);
			for (int r = 0; r < rivers.Count; r++)
			{
				RiverCourse river = rivers[r];
				int from = -1;
				for (int i = 0; i <= river.directions.Length; i++)
				{
					bool inside = i < river.directions.Length && !river.inLake[i]
						&& (frame.Flat ? frame.Apart(river.directions[i], up) <= Reach + 32 : Vector3.Dot(river.directions[i], up) >= cosine);
					if (inside && from < 0)
					{
						from = i;
					}
					else if (!inside && from >= 0)
					{
						if (i - from >= 2)
						{
							Drawn(GroundWaters.RiverWater(river, from, i, frame, $"River {r + 1} Water {from}"), waterMaterial);
						}
						from = -1;
					}
				}
			}

			for (int l = 0; l < lakeMiddles.Length; l++)
			{
				if (lakeReaches[l] < 0)
				{
					continue;
				}
				bool near = frame.Apart(lakeMiddles[l], up) <= Reach + 64 + lakeReaches[l];
				if (near && !lakesDrawn.ContainsKey(l))
				{
					Lake lake = lakes.Lakes[l];
					string label = lake.depth >= 3 ? "Lake" : "Pond";
					lakesDrawn[l] = new[] { Drawn(GroundWaters.LakeWater(lake, frame, $"{label} {l + 1} Water"), waterMaterial) };
				}
				else if (!near && lakesDrawn.TryGetValue(l, out GameObject[] gone))
				{
					foreach (GameObject drawn in gone)
					{
						if (drawn)
						{
							Destroy(drawn.GetComponent<MeshFilter>().sharedMesh);
							Destroy(drawn);
						}
					}
					lakesDrawn.Remove(l);
				}
			}
		}

		/// The bores' linings round the view: each length made once it is within reach, and taken away, its meshes with
		/// it, once it is well out of it
		private void Linings(Vector3 at)
		{
			if (!boreGraph)
			{
				return;
			}
			// (what stands is in the body's own space: the view's foot put there)
			GroundFrame frame = recipe.Frame;
			at = frame.ToSurface(at);
			// Reach is measured along the ground, from the view's foot to the thing's own: the view's foot is on the base level, so
			// measured straight to it, track over 420 m up was out of reach even to someone standing on it (Majeric, 2026-11-30:
			// "train track just ends before the station")
			Vector3 Under(Vector3 point)
			{
				return frame.ToSurface(frame.At(frame.FromSurface(point), recipe.BaseRadius));
			}
			for (int p = 0; portalGraph && p < recipe.Portals.Count; p++)
			{
				PadEdit portal = recipe.Portals[p];
				float far = Vector3.Distance(Under(portal.centre), at);
				bool there = portalsStanding.TryGetValue(p, out GameObject mouth);
				if (far <= LiningReach && !there && portalsAsked.Add(p))
				{
					StartCoroutine(Stand(p));
				}
				else if (far > LiningGone && there)
				{
					// (a copy of its template, whose meshes it shares: only the copy goes)
					Destroy(mouth);
					portalsStanding.Remove(p);
				}
			}
			foreach (PlannedCrossing crossing in crossings)
			{
				float away = Vector3.Distance(Under(crossing.middle), at);
				bool stands = crossingsStanding.TryGetValue(crossing.key, out GameObject standing);
				if (away <= LiningReach && !stands && crossingsAsked.Add(crossing.key))
				{
					StartCoroutine(Cross(crossing));
				}
				else if (away > LiningGone && stands)
				{
					if (standing)
					{
						MergedMeshes.DestroyMeshes(standing.transform, _ => false);
						Destroy(standing);
					}
					crossingsStanding.Remove(crossing.key);
				}
			}
			foreach (PlannedSpan span in spans)
			{
				float away = Vector3.Distance(Under(span.middle), at);
				bool stands = spansStanding.TryGetValue(span.key, out GameObject standing);
				if (away <= CarriedReach && !stands && spansAsked.Add(span.key))
				{
					StartCoroutine(Span(span));
				}
				else if (away > CarriedGone && stands)
				{
					if (standing)
					{
						MergedMeshes.DestroyMeshes(standing.transform, _ => false);
						Destroy(standing);
					}
					spansStanding.Remove(span.key);
				}
			}
			foreach (BoreRun run in boreRuns)
			{
				float away = Vector3.Distance(Under(run.middle), at);
				bool stands = linings.TryGetValue(run.key, out GameObject standing);
				if (away <= LiningReach && !stands && liningsAsked.Add(run.key))
				{
					StartCoroutine(Line(run));
				}
				else if (away > LiningGone && stands)
				{
					if (standing)
					{
						MergedMeshes.DestroyMeshes(standing.transform, _ => false);
						Destroy(standing);
					}
					linings.Remove(run.key);
				}
			}
		}

		/// A portal stood at its mouth: its model made once for its width (one track's, or two side by side sharing it,
		/// as LayoutEdges names them) and copied, at the top of the ballast in the wall's face, looking into the hill.
		/// In the plain stone for now: the province's is the cell's plan's to say, which isn't read here yet.
		private IEnumerator Stand(int number)
		{
			PadEdit edit = recipe.Portals[number];
			float apart = Mathf.Round(WorldTunnels.Apart(edit) * 10) / 10;
			bool twin = WorldTunnels.Twin(apart);
			string label = apart > 0 ? $"Rail Hill Portal {(twin ? "Twin" : "Double")} {apart:F1}" : "Rail Hill Portal";
			if (!portalTemplates.ContainsKey(label))
			{
				if (!portalJobs.TryGetValue(label, out GraphJob job))
				{
					Dictionary<string, object> inputs = new Dictionary<string, object> { ["Apart"] = apart, ["Twin"] = twin, ["Stone"] = PathStyle.Stone(null) };
					portalJobs[label] = job = GraphJob.Start(portalGraph, inputs, Matrix4x4.identity, realise: true);
				}
				while (!job.IsDone)
				{
					yield return null;
				}
				portalJobs.Remove(label);
				if (!portalTemplates.ContainsKey(label) && portalTemplateHolder)
				{
					GameObject made = null;
					if (job.Result != null && job.Failure == null)
					{
						made = new GameObject(label) { layer = portalTemplateHolder.gameObject.layer, hideFlags = HideFlags.DontSave };
						made.transform.SetParent(portalTemplateHolder, false);
						GeometryOutput.From(job.Result).Build(made.transform, portalMaterials, colliders: true, layer: made.layer);
					}
					else
					{
						Debug.LogWarning($"Dual contour world: {label} was not made: {job.Failure?.Message}");
					}
					portalTemplates[label] = made;
				}
			}
			portalsAsked.Remove(number);
			if (!liningHolder || !portalTemplates.TryGetValue(label, out GameObject template) || !template)
			{
				yield break;
			}
			Vector3 up = recipe.Frame.SurfaceUp(edit.centre);
			GameObject go = Instantiate(template, liningHolder);
			go.name = apart <= 0 ? $"Tunnel Portal {number}" : twin ? $"Twin Tunnel Portal {number}" : $"Double Tunnel Portal {number}";
			go.hideFlags = HideFlags.DontSave;
			go.transform.localPosition = recipe.Frame.ToSurface(recipe.Frame.At(recipe.Frame.FromSurface(edit.centre), recipe.BaseRadius + edit.height));
			go.transform.localRotation = Quaternion.LookRotation(edit.forward, up);
			boreLamps.Add(go, false);
			portalsStanding[number] = go;
		}

		/// A crossing: its graph swept along its deck in a frame standing at its middle, as LayoutEdges lays one. Over water
		/// a bridge from the kit in the style its way and span choose; over a cutting the lane bridge; a level crossing's
		/// panels in the paths' material
		private IEnumerator Cross(PlannedCrossing crossing)
		{
			bool level = crossing.kind == LaneCrossing.LevelCrossing;
			bool kit = bridgeKitGraph && (crossing.kind == LaneCrossing.LaneBridge || crossing.kind == LaneCrossing.Ford);
			GeometryGraph graph = level ? levelCrossingGraph : kit ? bridgeKitGraph : laneBridgeGraph;
			if (!graph)
			{
				crossingsAsked.Remove(crossing.key);
				yield break;
			}
			Vector3 up = recipe.Frame.SurfaceUp(crossing.middle);
			Quaternion frame = Quaternion.LookRotation(Vector3.ProjectOnPlane(crossing.deck[crossing.deck.Length - 1] - crossing.deck[0], up), up);
			Quaternion inverse = Quaternion.Inverse(frame);
			List<Vector3> local = new List<Vector3>(crossing.deck.Length);
			foreach (Vector3 point in crossing.deck)
			{
				local.Add(inverse * (point - crossing.middle));
			}
			CurveData curve = new CurveData();
			curve.AddSpline(local, false);
			Dictionary<string, object> inputs = new Dictionary<string, object>(crossing.inputs)
			{
				["Curve"] = new Geometry { Curves = curve }, ["Seed"] = Mathf.Abs(crossing.label.GetHashCode()) % 1000,
				["Width"] = level ? crossing.width : crossing.width - 2 * crossing.verge,
			};
			if (!level)
			{
				inputs["Verge"] = Mathf.Max(crossing.verge, LayoutEdges.LaneBridgeEdge);
			}
			GraphJob job = GraphJob.Start(graph, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return null;
			}
			crossingsAsked.Remove(crossing.key);
			if (job.Result == null || job.Failure != null || !liningHolder)
			{
				if (job.Failure != null)
				{
					Debug.LogWarning($"Dual contour world: {crossing.label} was not made: {job.Failure.Message}");
				}
				yield break;
			}
			GameObject go = new GameObject(crossing.label) { layer = liningHolder.gameObject.layer, hideFlags = HideFlags.DontSave };
			go.transform.SetParent(liningHolder, false);
			go.transform.localPosition = crossing.middle;
			go.transform.localRotation = frame;
			GeometryOutput.From(job.Result).Build(go.transform, level ? LayoutEdges.PathSlots : kit ? LayoutEdges.BridgeSlots : null, colliders: true, layer: go.layer);
			crossingsStanding[crossing.key] = go;
		}

		/// A length of what carries a railway over the ground: its graph swept along its points in a frame standing at its
		/// middle, as LayoutEdges lays a run; a girder and an abutment in the bridge kit's materials and given its width
		private IEnumerator Span(PlannedSpan span)
		{
			GeometryGraph graph = span.kind == SpanKind.Deck ? deckGraph : span.kind == SpanKind.Track ? trackGraph : span.kind == SpanKind.Girder ? girderGraph : abutmentGraph;
			Vector3 up = recipe.Frame.SurfaceUp(span.middle);
			Vector3 along = Vector3.ProjectOnPlane(span.points[span.points.Length - 1] - span.points[0], up);
			if (!graph || along.sqrMagnitude < 1e-6f)
			{
				spansAsked.Remove(span.key);
				yield break;
			}
			Quaternion frame = Quaternion.LookRotation(along, up);
			Quaternion inverse = Quaternion.Inverse(frame);
			List<Vector3> local = new List<Vector3>(span.points.Length);
			foreach (Vector3 point in span.points)
			{
				local.Add(inverse * (point - span.middle));
			}
			CurveData curve = new CurveData();
			curve.AddSpline(local, false);
			Dictionary<string, object> inputs = new Dictionary<string, object> { ["Curve"] = new Geometry { Curves = curve }, ["Seed"] = Mathf.Abs(span.label.GetHashCode()) % 1000 };
			if (span.width > 0)
			{
				inputs["Width"] = span.width;
			}
			if (span.verge > 0)
			{
				inputs["Verge"] = span.verge;
			}
			foreach (KeyValuePair<string, object> input in span.inputs ?? new Dictionary<string, object>())
			{
				inputs[input.Key] = input.Value;
			}
			GraphJob job = GraphJob.Start(graph, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return null;
			}
			spansAsked.Remove(span.key);
			if (job.Result == null || job.Failure != null || !liningHolder)
			{
				if (job.Failure != null)
				{
					Debug.LogWarning($"Dual contour world: {span.label} was not made: {job.Failure.Message}");
				}
				yield break;
			}
			GameObject go = new GameObject(span.label) { layer = liningHolder.gameObject.layer, hideFlags = HideFlags.DontSave };
			go.transform.SetParent(liningHolder, false);
			go.transform.localPosition = span.middle;
			go.transform.localRotation = frame;
			bool kit = span.kind == SpanKind.Girder || span.kind == SpanKind.Abutment;
			GeometryOutput.From(job.Result).Build(go.transform, kit ? LayoutEdges.BridgeSlots : null, colliders: true, layer: go.layer);
			spansStanding[span.key] = go;
		}

		/// A template's meshes copied and their vertex colours set to a colour, keeping their alpha (LayoutEdges.Tinted):
		/// the province's stone on a tower, with no graph for each province
		/// A graph's output put in a stone's colour (its vertices' colours, keeping their alpha), before it becomes a kind
		private static void Stone(GeometryOutput output, Color colour)
		{
			void Paint(List<GeometryOutput.MeshPart> parts)
			{
				foreach (GeometryOutput.MeshPart part in parts)
				{
					if (!part.Mesh)
					{
						continue;
					}
					Color[] colours = part.Mesh.colors;
					if (colours.Length != part.Mesh.vertexCount)
					{
						colours = new Color[part.Mesh.vertexCount];
						for (int i = 0; i < colours.Length; i++)
						{
							colours[i].a = 1;
						}
					}
					for (int i = 0; i < colours.Length; i++)
					{
						colours[i] = new Color(colour.r, colour.g, colour.b, colours[i].a);
					}
					part.Mesh.colors = colours;
				}
			}
			Paint(output.Meshes);
			foreach ((string Name, List<GeometryOutput.MeshPart> Meshes) part in output.Parts)
			{
				Paint(part.Meshes);
			}
			foreach ((string Name, List<GeometryOutput.MeshPart> Meshes, GeometryGraph Source) thing in output.Objects)
			{
				Paint(thing.Meshes);
			}
		}

		private static void Tint(GameObject made, Color colour)
		{
			foreach (MeshFilter filter in made.GetComponentsInChildren<MeshFilter>(true))
			{
				if (!filter.sharedMesh)
				{
					continue;
				}
				Mesh mesh = Instantiate(filter.sharedMesh);
				mesh.name = made.name;
				Color[] colours = mesh.colors;
				if (colours.Length != mesh.vertexCount)
				{
					colours = new Color[mesh.vertexCount];
					for (int i = 0; i < colours.Length; i++)
					{
						colours[i] = Color.white;
					}
				}
				for (int i = 0; i < colours.Length; i++)
				{
					colours[i] = new Color(colour.r, colour.g, colour.b, colours[i].a);
				}
				mesh.colors = colours;
				filter.sharedMesh = mesh;
			}
		}

		/// One length of lining: the Rail Bore graph swept along its points in a frame standing at its middle, as
		/// LayoutEdges lays a run, worked out on a worker and made here; its lamps are the bores' own (BoreLamps)
		private IEnumerator Line(BoreRun run)
		{
			GeometryGraph graph = run.track ? trackGraph : boreGraph;
			if (!graph)
			{
				yield break;
			}
			Vector3 up = recipe.Frame.SurfaceUp(run.middle);
			Quaternion frame = Quaternion.LookRotation(Vector3.ProjectOnPlane(run.points[run.points.Length - 1] - run.points[0], up), up);
			Quaternion inverse = Quaternion.Inverse(frame);
			List<Vector3> local = new List<Vector3>(run.points.Length);
			foreach (Vector3 point in run.points)
			{
				local.Add(inverse * (point - run.middle));
			}
			CurveData curve = new CurveData();
			curve.AddSpline(local, false);
			Dictionary<string, object> inputs = new Dictionary<string, object> { ["Curve"] = new Geometry { Curves = curve }, ["Seed"] = (int)(run.key % 1000) };
			GraphJob job = GraphJob.Start(graph, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return null;
			}
			liningsAsked.Remove(run.key);
			if (job.Result == null || job.Failure != null || !liningHolder)
			{
				if (job.Failure != null)
				{
					Debug.LogWarning($"Dual contour world: {run.label} was not made: {job.Failure.Message}");
				}
				yield break;
			}
			GameObject go = new GameObject(run.label) { layer = liningHolder.gameObject.layer, hideFlags = HideFlags.DontSave };
			go.transform.SetParent(liningHolder, false);
			go.transform.localPosition = run.middle;
			go.transform.localRotation = frame;
			GeometryOutput.From(job.Result).Build(go.transform, run.track ? null : boreMaterials, colliders: true, layer: go.layer);
			if (!run.track)
			{
				boreLamps.Add(go, true);
			}
			linings[run.key] = go;
		}

		/// A mesh of water as an object under the waters' holder; null with no material to draw it in
		private GameObject Drawn(Mesh mesh, Material material)
		{
			if (!material)
			{
				Destroy(mesh);
				return null;
			}
			GameObject go = new GameObject(mesh.name) { layer = waters.gameObject.layer, hideFlags = HideFlags.DontSave };
			go.transform.SetParent(waters, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer drawn = go.AddComponent<MeshRenderer>();
			drawn.sharedMaterial = material;
			drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			go.AddComponent<LocalWater>();
			return go;
		}

		/// The buildings waiting, a few a frame: each composed of its kit's parts as LayoutEdges composes it, a part's
		/// graph made once and drawn instanced, standing on its plot's level with a box to walk into
		private IEnumerator Build()
		{
			building = true;
			int planted = 0;
			while (toBuild.Count > 0)
			{
				PlannedBuilding planned = toBuild.Dequeue();
				if (queued.TryGetValue(planned.cell, out int left))
				{
					if (left > 1)
					{
						queued[planned.cell] = left - 1;
					}
					else
					{
						queued.Remove(planned.cell);
					}
				}
				makingCell = planned.cell;
				CellFeature feature = planned.feature;
				if (!(planned.pier != 0 ? carriedStanding : standingCells).Contains(planned.cell))
				{
					// (its cell went out of reach while it waited)
					continue;
				}
				if (planned.border != EdgeKind.None)
				{
					// A hedge, a wall or a fence: its graph swept along its run on the ground, as LayoutEdges builds a run
					GeometryGraph lineGraph = planned.border == EdgeKind.Wall ? wallGraph : planned.border == EdgeKind.Hedge ? hedgeGraph : gardenGraph;
					Vector3 along = Vector3.ProjectOnPlane(planned.run[planned.run.Length - 1] - planned.run[0], planned.up);
					if (!lineGraph || along.sqrMagnitude < 1e-4f)
					{
						continue;
					}
					Quaternion frame = Quaternion.LookRotation(along, planned.up);
					Quaternion inverse = Quaternion.Inverse(frame);
					List<Vector3> local = new List<Vector3>(planned.run.Length);
					foreach (Vector3 point in planned.run)
					{
						local.Add(inverse * (point - planned.at));
					}
					CurveData curve = new CurveData();
					curve.AddSpline(local, false);
					Dictionary<string, object> lineInputs = new Dictionary<string, object> { ["Curve"] = new Geometry { Curves = curve }, ["Seed"] = Mathf.Abs(planned.label.GetHashCode()) % 1000 };
					if (planned.border == EdgeKind.Fence)
					{
						// (a timber fence: the garden wall's run, thin and in timber, without piers, as LayoutEdges.Run asks it)
						lineInputs["Height"] = 1f;
						lineInputs["Thickness"] = 0.2f;
						lineInputs["Colour"] = new Color(0.50f, 0.34f, 0.20f);
					}
					GraphJob lineJob = GraphJob.Start(lineGraph, lineInputs, Matrix4x4.identity, realise: true);
					while (!lineJob.IsDone)
					{
						yield return null;
					}
					if (lineJob.Result == null || lineJob.Failure != null || !solids || !standingCells.Contains(planned.cell))
					{
						continue;
					}
					GameObject line = new GameObject($"{planned.label}, cell {planned.cell}") { layer = solids.gameObject.layer, hideFlags = HideFlags.DontSave };
					line.transform.SetParent(solids, false);
					line.transform.localPosition = planned.at;
					line.transform.localRotation = frame;
					GeometryOutput.From(lineJob.Result).Build(line.transform, planned.border == EdgeKind.Fence ? LayoutEdges.FenceMaterials : planned.border == EdgeKind.Wall ? LayoutEdges.WallMaterials : LayoutEdges.HedgeMaterials,
						colliders: true, layer: line.layer);
					if (!bordersByCell.TryGetValue(planned.cell, out List<GameObject> lines))
					{
						bordersByCell[planned.cell] = lines = new List<GameObject>();
					}
					lines.Add(line);
					continue;
				}
				if (planned.pier != 0)
				{
					Quaternion stands = Quaternion.LookRotation(planned.forward, planned.up);
					GameObject pierSolid = null;
					if (planned.pier >= GroundShapes.PierTower)
					{
						// A tall viaduct's tower or its head: its model made once for its stone and copied (LayoutEdges.StoneTower)
						string model = planned.pier == GroundShapes.PierTower ? "Rail Tall Pier" : "Rail Pier Head";
						string towerKey = $"{model} in {ColorUtility.ToHtmlStringRGB(planned.stone)}";
						if (!portalTemplates.ContainsKey(towerKey))
						{
							GeometryGraph towerGraph = LayoutEdges.FeatureGraph($"World/Rail/{model}");
							GraphJob towerJob = towerGraph ? GraphJob.Start(towerGraph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true) : null;
							while (towerJob != null && !towerJob.IsDone)
							{
								yield return null;
							}
							if (!portalTemplates.ContainsKey(towerKey) && portalTemplateHolder)
							{
								GameObject made = null;
								if (towerJob != null && towerJob.Result != null && towerJob.Failure == null)
								{
									made = new GameObject(towerKey) { layer = portalTemplateHolder.gameObject.layer, hideFlags = HideFlags.DontSave };
									made.transform.SetParent(portalTemplateHolder, false);
									GeometryOutput output = GeometryOutput.From(towerJob.Result);
									Ada3DBaked.Swap(output, $"World/Rail/{model}");
									output.Build(made.transform, null, colliders: true, layer: made.layer);
									Tint(made, planned.stone);
								}
								portalTemplates[towerKey] = made;
							}
						}
						if (solids && portalTemplates.TryGetValue(towerKey, out GameObject towerTemplate) && towerTemplate && carriedStanding.Contains(planned.cell))
						{
							pierSolid = Instantiate(towerTemplate, solids);
						}
					}
					else
					{
						// A stone pier, an arch or a shop in one: a part of the viaduct kit in the province's stone, made once and
						// drawn with the buildings' tiles (LayoutEdges.KitTile); only its box colliders are an object
						ViaductKit.Part part = (ViaductKit.Part)(planned.pier - 1);
						string partKey = $"Viaduct {part} in {ColorUtility.ToHtmlStringRGB(planned.stone)}";
						if (!kits.ContainsKey(partKey))
						{
							GraphResult partResult = new GraphResult { Geometry = ViaductKit.Build(part, planned.stone, true) };
							kits[partKey] = tiles.AddKit(partKey, GeometryOutput.From(partResult, realiseInstances: false, middleLevel: false), true, null, true);
							yield return null;
						}
						if (kits[partKey] >= 0 && carriedStanding.Contains(planned.cell))
						{
							LayoutTiles.Placed placed = tiles.Add(planned.cell, kits[partKey], Matrix4x4.TRS(planned.at, stands, planned.scale));
							if (placed != null)
							{
								placed.born = float.NegativeInfinity;
							}
							GameObject partSolid = tiles.Colliders(kits[partKey]);
							pierSolid = partSolid && solids ? Instantiate(partSolid, solids) : null;
						}
					}
					if (pierSolid)
					{
						if (!solidsByCell.TryGetValue(planned.cell, out List<GameObject> carried))
						{
							solidsByCell[planned.cell] = carried = new List<GameObject>();
						}
						pierSolid.name = $"{planned.label}, cell {planned.cell}";
						pierSolid.hideFlags = HideFlags.DontSave;
						pierSolid.transform.localPosition = planned.at;
						pierSolid.transform.localRotation = stands;
						pierSolid.transform.localScale = planned.scale;
						pierSolid.SetActive(true);
						carried.Add(pierSolid);
					}
					continue;
				}
				if (planned.turnout != null)
				{
					// A turnout: its model made once and copied, as LayoutEdges copies it (its lamps' and strips' materials are
					// not for instanced drawing, so it is not one of the tiles)
					if (!portalTemplates.ContainsKey(planned.kit))
					{
						GeometryGraph switchGraph = LayoutEdges.FeatureGraph(planned.graph);
						GraphJob switchJob = switchGraph ? GraphJob.Start(switchGraph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true) : null;
						while (switchJob != null && !switchJob.IsDone)
						{
							yield return null;
						}
						if (!portalTemplates.ContainsKey(planned.kit) && portalTemplateHolder)
						{
							GameObject made = null;
							if (switchJob != null && switchJob.Result != null && switchJob.Failure == null)
							{
								made = new GameObject(planned.kit) { layer = portalTemplateHolder.gameObject.layer, hideFlags = HideFlags.DontSave };
								made.transform.SetParent(portalTemplateHolder, false);
								GeometryOutput output = GeometryOutput.From(switchJob.Result);
								Ada3DBaked.Swap(output, planned.graph);
								output.Build(made.transform, portalMaterials, colliders: false, layer: made.layer);
							}
							portalTemplates[planned.kit] = made;
						}
					}
					if (solids && portalTemplates.TryGetValue(planned.kit, out GameObject switchTemplate) && switchTemplate && standingCells.Contains(planned.cell) && planned.forward.sqrMagnitude > 0.5f)
					{
						if (!solidsByCell.TryGetValue(planned.cell, out List<GameObject> switches))
						{
							solidsByCell[planned.cell] = switches = new List<GameObject>();
						}
						GameObject turnout = Instantiate(switchTemplate, solids);
						turnout.name = $"Turnout, cell {planned.cell}";
						turnout.hideFlags = HideFlags.DontSave;
						turnout.transform.localPosition = planned.at;
						turnout.transform.localRotation = Quaternion.LookRotation(planned.forward, planned.up);
						switches.Add(turnout);
					}
					continue;
				}
				if (planned.dressing)
				{
					// One thing of a river's dressing: its kind's seed made once (from its bake where it has one), drawn with the
					// buildings' tiles, only the bigger rocks casting shadows. Or a piece of a river crossing's stonework, the
					// same way: a culvert's face made for its own crossing, a trough's block in its province's stone
					if (!kits.ContainsKey(planned.kit))
					{
						bool stonework = planned.graph.StartsWith("World/");
						GeometryGraph wild = stonework ? LayoutEdges.FeatureGraph(planned.graph) : GameAssets.Load<GeometryGraph>($"Assets/GeometryNodes/{planned.graph}.asset");
						GraphJob growing = wild ? GraphJob.Start(wild, planned.inputs ?? new Dictionary<string, object>(), Matrix4x4.identity, realise: true, context: LevelOfDetailNode.WithoutMiddle()) : null;
						while (growing != null && !growing.IsDone)
						{
							yield return null;
						}
						GeometryOutput grown = growing != null && growing.Result != null && growing.Failure == null ? GeometryOutput.From(growing.Result, middleLevel: false) : null;
						if (planned.bake != null)
						{
							Ada3DBaked.SwapVariant(grown, planned.graph, planned.bake);
						}
						else if (planned.inputs == null)
						{
							Ada3DBaked.Swap(grown, planned.graph);
						}
						if (grown != null && planned.stone.a > 0)
						{
							Stone(grown, planned.stone);
						}
						kits[planned.kit] = grown != null ? tiles.AddKit(planned.kit, grown, planned.shadows, planned.graph == GroundShapes.BankFaceGraph ? LayoutEdges.BankFaceSlots : null, stonework) : -1;
						yield return null;
					}
					if (kits[planned.kit] >= 0 && standingCells.Contains(planned.cell))
					{
						Quaternion lies = Quaternion.LookRotation(planned.forward, planned.up);
						tiles.Add(planned.cell, kits[planned.kit], Matrix4x4.TRS(planned.at, lies, planned.scale)).born = float.NegativeInfinity;
						GameObject walls = tiles.Colliders(kits[planned.kit]);
						if (walls && solids)
						{
							if (!solidsByCell.TryGetValue(planned.cell, out List<GameObject> stones))
							{
								solidsByCell[planned.cell] = stones = new List<GameObject>();
							}
							GameObject stoneSolid = Instantiate(walls, solids);
							stoneSolid.name = $"{planned.label}, cell {planned.cell}";
							stoneSolid.hideFlags = HideFlags.DontSave;
							stoneSolid.transform.localPosition = planned.at;
							stoneSolid.transform.localRotation = lies;
							stoneSolid.transform.localScale = planned.scale;
							stoneSolid.SetActive(true);
							stones.Add(stoneSolid);
						}
					}
					if (planted++ % 200 == 199)
					{
						yield return null;
					}
					continue;
				}
				if (planned.tile != null)
				{
					// A join tile: its graph made once for its look, drawn with the buildings' tiles
					if (!kits.ContainsKey(planned.kit))
					{
						GeometryGraph made = LayoutEdges.FeatureGraph(planned.graph);
						GraphJob making = made ? GraphJob.Start(made, planned.inputs ?? new Dictionary<string, object>(), Matrix4x4.identity, context: LevelOfDetailNode.WithoutMiddle()) : null;
						while (making != null && !making.IsDone)
						{
							yield return null;
						}
						GeometryOutput output = making != null && making.Result != null && making.Failure == null ? GeometryOutput.From(making.Result, realiseInstances: false, middleLevel: false) : null;
						if (planned.bake != null)
						{
							Ada3DBaked.SwapVariant(output, planned.graph, planned.bake);
						}
						else
						{
							Ada3DBaked.Swap(output, planned.graph);
						}
						// (a junction's paving, and an end's, is drawn in the ground with its ways, GroundShapes.Paved: its plate
						// and edges are left out, and its planters, walls and gate stand)
						if (output != null && GroundShapes.PavedInGround(planned.tile))
						{
							static bool Paving(GeometryOutput.MeshPart part) => part.Material == TileKit.PathSlot || part.Material == TileKit.EdgeSlot;
							output.Meshes.RemoveAll(Paving);
							foreach ((string Name, List<GeometryOutput.MeshPart> Meshes) part in output.Parts)
							{
								part.Meshes.RemoveAll(Paving);
							}
							foreach ((string Name, List<GeometryOutput.MeshPart> Meshes, GeometryGraph Source) thing in output.Objects)
							{
								thing.Meshes.RemoveAll(Paving);
							}
						}
						Material[] slots = planned.tile.arms != 0 && planned.tile.depth <= 0 ? LayoutEdges.TownSlots : LayoutEdges.PathSlots;
						kits[planned.kit] = output != null ? tiles.AddKit(planned.kit, output, false, slots, true) : -1;
						yield return null;
					}
					if (kits[planned.kit] >= 0 && standingCells.Contains(planned.cell) && planned.forward.sqrMagnitude > 0.5f)
					{
						Quaternion lies = Quaternion.LookRotation(planned.forward, planned.up);
						tiles.Add(planned.cell, kits[planned.kit], Matrix4x4.TRS(planned.at, lies, Vector3.one)).born = float.NegativeInfinity;
						GameObject template = tiles.Colliders(kits[planned.kit]);
						if (template)
						{
							if (!solidsByCell.TryGetValue(planned.cell, out List<GameObject> plates))
							{
								solidsByCell[planned.cell] = plates = new List<GameObject>();
							}
							GameObject plate = Instantiate(template, solids);
							plate.name = $"{planned.label}, cell {planned.cell}";
							plate.hideFlags = HideFlags.DontSave;
							plate.transform.localPosition = planned.at;
							plate.transform.localRotation = lies;
							plate.SetActive(true);
							plates.Add(plate);
						}
					}
					continue;
				}
				if (planned.whole)
				{
					// One graph, as LayoutEdges builds a feature, its kind made once: a farm's building or a greenhouse on its
					// plot, and whatever is planted (a tree, a signpost, a patch of crop, a wild plant) on the ground as it is
					string label = LayoutEdges.FeatureLabel(feature, planned.index);
					string key = LayoutEdges.FeatureKey(feature, label, out string graphName, out int variant);
					if (!kits.ContainsKey(key))
					{
						bool special = feature.kind is CellFeatureKind.Hero or CellFeatureKind.AncientSite;
						GeometryGraph whole = feature.kind == CellFeatureKind.FarmBuilding ? LayoutEdges.FarmBuildingGraph(feature.species)
							: special ? GameAssets.Load<GeometryGraph>(graphName) : graphName.StartsWith("Trees/") ? LayoutEdges.TreeGraph(graphName) : LayoutEdges.FeatureGraph(graphName);
						// (a hero's civic building stands on a flat ground of its own, its pad levelled under it: Heroes.Ground)
						GraphJob wholeJob = whole ? GraphJob.Start(whole, LayoutEdges.FeatureInputs(feature, variant), Matrix4x4.identity, null, true, null, LevelOfDetailNode.WithoutMiddle(feature.kind == CellFeatureKind.Hero ? Heroes.Ground : null)) : null;
						while (wholeJob != null && !wholeJob.IsDone)
						{
							yield return null;
						}
						GeometryOutput made = wholeJob != null && wholeJob.Result != null && wholeJob.Failure == null ? GeometryOutput.From(wholeJob.Result, middleLevel: false) : null;
						bool onPlot = feature.kind == CellFeatureKind.Hero && (HeroForm)feature.species <= HeroForm.Sculpture;
						Ada3DBaked.SwapVariant(made, graphName, key, onPlot ? feature.size.x : 0, onPlot ? feature.size.z : 0);
						// (a turbine's blades are a kind of their own, about the hub, turned each frame: WindRotors)
						if (made != null && WindRotors.Is(feature))
						{
							GeometryOutput turbineBlades = WindRotors.Take(made, out Vector3 turbineHub);
							if (turbineBlades != null)
							{
								windRotors.Know(key, LayoutEdges.AddFeatureKit(tiles, feature, key, graphName, variant, turbineBlades, key + " Rotor"), turbineHub);
							}
						}
						kits[key] = made != null ? LayoutEdges.AddFeatureKit(tiles, feature, key, graphName, variant, made) : -1;
						yield return null;
					}
					// (a tree's graph is a metre tall: grown to its species' height, a little more or less for each, as LayoutEdges.Feature grows it)
					float grown = feature.kind == CellFeatureKind.Tree ? LaneSides.Heights[feature.species] * (0.9f + 0.1f * variant) : feature.scale > 0 ? feature.scale : 1;
					Vector3 stands = planned.planted ? planned.at : planned.at - planned.up * 0.1f;
					Quaternion faces = Quaternion.LookRotation(planned.forward, planned.up);
					if (kits[key] >= 0 && standingCells.Contains(planned.cell) && LayoutEdges.Moves(feature.kind))
					{
						// (a solar flower's head, set each frame from where the sun is, as the first world's is: SolarFlowers)
						flowers.Add(tiles, planned.cell, kits[key], feature, stands, planned.up, faces);
					}
					else if (kits[key] >= 0 && standingCells.Contains(planned.cell))
					{
						tiles.Add(planned.cell, kits[key], Matrix4x4.TRS(stands, faces, Vector3.one * grown)).born = float.NegativeInfinity;
						if (windRotors.Knows(key, out int rotorKit))
						{
							LayoutTiles.Placed rotor = tiles.Add(planned.cell, rotorKit, windRotors.Start(key, feature, stands, faces, grown));
							if (rotor != null)
							{
								rotor.born = float.NegativeInfinity;
							}
							windRotors.Add(planned.cell, rotor, key, feature, stands, faces, grown);
						}
						GameObject template = tiles.Colliders(kits[key]);
						if (template)
						{
							if (!solidsByCell.TryGetValue(planned.cell, out List<GameObject> wholes))
							{
								solidsByCell[planned.cell] = wholes = new List<GameObject>();
							}
							GameObject walls = Instantiate(template, solids);
							walls.name = $"{label}, cell {planned.cell}";
							walls.hideFlags = HideFlags.DontSave;
							walls.transform.localPosition = stands;
							walls.transform.localRotation = faces;
							walls.transform.localScale = Vector3.one * grown;
							walls.SetActive(true);
							wholes.Add(walls);
						}
					}
					if (planted++ % 200 == 199)
					{
						// (a field's patches come many to the cell, and each is only a matrix)
						yield return null;
					}
					buildingCount += planned.planted ? 0 : 1;
					continue;
				}
				pieces.Clear();
				float height = LayoutEdges.Compose(feature, planned.village, pieces);
				bool skyTower = LayoutEdges.IsSkyTower(feature, planned.village);
				List<TownPiece> mine = new List<TownPiece>(pieces);
				if (planned.levelled)
				{
					// (the ground comes up to the floor all round, so nothing has to reach down to it)
					mine.RemoveAll(piece => LayoutEdges.PartGraph(piece.Part, planned.village).EndsWith("Foundation"));
				}
				if (skyTower)
				{
					// (a sky tower's parts are the skyline's, near and far, as in the first world: LayoutEdges.PlaceTower; only
					// its box to walk into is made here)
					mine.Clear();
				}
				foreach (TownPiece piece in mine)
				{
					string kit = LayoutEdges.PartKit(piece.Part, planned.village, skyTower);
					if (kits.ContainsKey(kit))
					{
						continue;
					}
					string plain = LayoutEdges.PartGraph(piece.Part, planned.village);
					GeometryGraph graph = kit != plain ? LayoutEdges.FeatureGraph(plain) : LayoutEdges.PartGraphWithLevels(piece.Part, planned.village);
					GraphJob job = graph ? GraphJob.Start(graph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true, context: LevelOfDetailNode.WithoutMiddle()) : null;
					while (job != null && !job.IsDone)
					{
						yield return null;
					}
					GeometryOutput output = job != null && job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result, middleLevel: false) : null;
					Ada3DBaked.Swap(output, plain);
					kits[kit] = output != null ? tiles.AddKit(kit, output, true, LayoutEdges.BuildingMaterials, true) : -1;
					yield return null;
				}

				// (sunk a little, as every building is, so its foot never shows a line of light)
				Vector3 at = planned.at - planned.up * 0.1f;
				Quaternion turned = Quaternion.LookRotation(planned.forward, planned.up);
				Matrix4x4 root = Matrix4x4.TRS(at, turned, Vector3.one);
				foreach (TownPiece piece in mine)
				{
					if (kits.TryGetValue(LayoutEdges.PartKit(piece.Part, planned.village, skyTower), out int kit) && kit >= 0)
					{
						tiles.Add(planned.cell, kit, root * piece.Local).born = float.NegativeInfinity;
					}
				}

				GameObject solid = new GameObject($"{(planned.village ? "Village" : "Town")} Building, cell {planned.cell}") { layer = solids.gameObject.layer, hideFlags = HideFlags.DontSave };
				solid.transform.SetParent(solids, false);
				solid.transform.localPosition = at;
				solid.transform.localRotation = turned;
				solid.transform.localScale = new Vector3(feature.size.x, height, feature.size.z);
				BoxCollider box = solid.AddComponent<BoxCollider>();
				box.center = Vector3.up * 0.5f;
				box.size = Vector3.one;
				if (!solidsByCell.TryGetValue(planned.cell, out List<GameObject> list))
				{
					solidsByCell[planned.cell] = list = new List<GameObject>();
				}
				list.Add(solid);
				buildingCount++;
			}
			building = false;
			makingCell = -1;
		}

		/// The buildings drawn where the body stands this frame
		private void LateUpdate()
		{
			if (tiles != null && body && Camera.main)
			{
				flowers.Follow(body.transform);
				windRotors.Turn();
				tiles.Draw(body.transform.localToWorldMatrix);
				boreLamps.Tick(Camera.main, body.transform.position);
			}
		}

		private void TearDown()
		{
			StopAllCoroutines();
			building = false;
			makingCell = -1;
			if (hole != null && body)
			{
				TerrainHoles.Remove(body, hole);
			}
			hole = null;
			if (terrain)
			{
				foreach (int c in hiddenTerrain)
				{
					terrain.Show(c, true);
				}
			}
			hiddenTerrain.Clear();
			if (generator && generator.TerrainMaterial)
			{
				generator.TerrainMaterial.SetVector(ContourHoleId, Vector4.zero);
			}
			foreach (GroundChunk chunk in chunks.Values)
			{
				chunk.Release();
			}
			chunks.Clear();
			mesher?.Dispose();
			mesher = null;
			foreach (GameObject standing in linings.Values)
			{
				if (standing)
				{
					MergedMeshes.DestroyMeshes(standing.transform, _ => false);
				}
			}
			linings.Clear();
			liningsAsked.Clear();
			foreach (GameObject standing in crossingsStanding.Values)
			{
				if (standing)
				{
					MergedMeshes.DestroyMeshes(standing.transform, _ => false);
				}
			}
			crossingsStanding.Clear();
			crossingsAsked.Clear();
			crossings.Clear();
			foreach (GameObject standing in spansStanding.Values)
			{
				if (standing)
				{
					MergedMeshes.DestroyMeshes(standing.transform, _ => false);
				}
			}
			spansStanding.Clear();
			spansAsked.Clear();
			spans.Clear();
			foreach (GameObject made in portalTemplates.Values)
			{
				if (made)
				{
					MergedMeshes.DestroyMeshes(made.transform, _ => false);
				}
			}
			portalTemplates.Clear();
			portalJobs.Clear();
			portalsStanding.Clear();
			portalsAsked.Clear();
			foreach (Transform holder in new[] { ground, waters, solids, liningHolder })
			{
				if (holder)
				{
					Destroy(holder.gameObject);
				}
			}
			if (groundMaterial)
			{
				Destroy(groundMaterial);
				groundMaterial = null;
			}
			if (tintTexture)
			{
				Destroy(tintTexture);
				tintTexture = null;
			}
			foreach (KeyValuePair<Renderer, Material> own in floorMaterials)
			{
				if (own.Key)
				{
					own.Key.sharedMaterial = own.Value;
				}
			}
			floorMaterials.Clear();
			if (floorMaterial)
			{
				Destroy(floorMaterial);
				floorMaterial = null;
			}
			tiles = null;
			lakesDrawn.Clear();
			kits.Clear();
			buildingsByCell.Clear();
			solidsByCell.Clear();
			bordersByCell.Clear();
			standingCells.Clear();
			carriedStanding.Clear();
			carriedByCell.Clear();
			carriedPlanned.Clear();
			// (its stand-ins hang under the buildings' holder, and went with it)
			skyline = null;
			toBuild.Clear();
			queued.Clear();
			plannedCells.Clear();
			buildingCount = 0;
			centred = false;
			rounds = 0;
			if (stage != Stage.Failed)
			{
				stage = recipe != null ? Stage.Loading : Stage.Waiting;
			}
		}

		private void OnDestroy()
		{
			TearDown();
			reader?.Dispose();
			if (Instance == this)
			{
				Instance = null;
			}
			if (Ring == this)
			{
				Ring = null;
			}
		}
	}
}
