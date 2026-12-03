using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Jobs;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Layout
{
	/// Fine ground fixed to the world, cell by cell, round the player on Humble Abode (docs/world-plan.md, "The ground and
	/// what lies on it"). Before, one fine patch followed the camera, laid out from wherever it stood, so the same spot
	/// got different triangles at every rebuild and nothing laid on the ground could match it for long.
	///
	/// A cell's fine ground is the planet's own near triangles whose centres lie in the cell (the same test the
	/// generator's hole uses, so the two agree triangle for triangle), each cut Cuts times a side. The cutting is done
	/// one way only, from each triangle's corners in the order of their numbers, so a point on an edge two triangles
	/// share comes out the same to the last bit whichever triangle (or cell) makes it: neighbouring cells meet exactly.
	/// Corners are the near mesh's own vertices. Heights come from the shape's height pass with the layout's edits
	/// (LayoutGround), shading data from the near mesh's corners, normals from the fine triangles round each point,
	/// reaching into the triangles next door, and shared with whichever neighbour is built later (so lighting meets too).
	///
	/// Round the fine cells, a border ring of cells is cut out too and drawn with the near mesh's own triangles, only the
	/// edges that touch a fine cell split at the fine points (each such triangle a fan from its middle): exact against
	/// the fine cells on one side and the planet's untouched triangles on the other. Fine cells never change; only the
	/// border is rebuilt as the player moves. Everything is built before it is shown, then swapped in together: the new
	/// ground dissolves in as the old dissolves out, pixel for pixel (GroundFade), the colliders changing at once.
	///
	/// A cell's rivers are managed with its ground (Majeric, 2026-11-20: "Rivers should be managed at the same time that the
	/// terrain detail is managed"): the round has each fine cell's water and beds made as a step of making its ground
	/// (LayoutRivers knows how; MakeFine says when), and a cell's drawing brings them in and takes them out with it: in the
	/// same swap, dissolving out as it does, put away when the cell is, taken down when it is forgotten. Only fine cells have real water. A border
	/// cell is the planet's own near triangles, not fine ground: the beds are laid on fine triangles and the water's
	/// edge is fitted under them, so on a border cell's chords both would cut through the ground; it shows the carved
	/// channel as the far ground draws it (its painted water, once the far ground has it), and real water starts where
	/// the fine ground does.
	///
	/// Colliders are by nearness (Majeric, 2026-11-11: "Do we care about collision for terrain we aren't over or terrain we
	/// aren't traveling towards?"): a shown cell is drawn whatever, but its collider is on and its hole cut in the planet's
	/// collider only while something that can collide is near it or heading for it (Look). Everywhere else the planet's own
	/// tile is left whole and does the colliding. For every cell at every moment the planet's tile under it is whole or
	/// the cell's own collider is on: a collider goes on before its hole is asked for, and off only once the planet says
	/// the hole is closed again, so nothing can fall through, a mover that arrives without warning included. A cell's
	/// collider is not even baked until something that collides is coming (a wider corridor than the switching on: Look,
	/// StartBake); a bake that is late only leaves the cell colliding on the planet's tile a little longer
	public class LayoutCellGround : MonoBehaviour
	{
		/// Set false to leave the planet's coarse ground alone
		public static bool Enabled = true;

		/// Set true where another world lays a planet's ground and what stands on it (the dual contouring world's scenes): the planets
		/// are left to it, and a ring, which is nobody else's, is built as ever (Majeric, 2026-12-03, in the dual contouring solar
		/// system: "I visited fairweather and didn't see anything")
		public static bool OffOnPlanets;

		/// Whether this streamer runs on a body
		public static bool On(CelestialBody body) => Enabled && !(OffOnPlanets && !body.GetComponent<SpinHabitat>());

		/// Each near triangle (about 19 m across on Humble Abode) is cut this many times a side: about 2 m
		public int Cuts { get; private set; } = 9;

		/// Cells whose seeds are within Reach of the point under the camera are fine (m): settable in play, a new round
		/// following (the search for the best distance, Majeric 2026-10-27). The distances are the loader's
		/// (CellLoader.GroundDistance, GroundWanted: the ground is the exception to its window of view, so speed and
		/// direction play no part). The set is worked out again when that point has moved Recentre (m) since the last round:
		/// the loader judges more often than that, and every round of the ground ends in a swap
		public static float Reach = 1000;
		private const float Recentre = 80;

		/// The most fine cells a round makes before it shows them
		private const int Batch = 12;

		/// How far past the reach a cell already shown stays (m) before it goes
		public const float Margin = 200;

		/// The most fine cells kept built (shown or not), half as many again as are shown; the furthest go first
		private int KeptFine => Mathf.Max(48, shownFine.Count * 3 / 2);

		/// The reach the last round was planned for
		private float plannedReach;

		/// Whether everything wanted is built and shown, nothing waiting
		public bool Settled => !underWay && !replan && plannedReach == ReachHere;

		/// For the debug readout (DebugOverlay): the fine cells this round is making, and those left for the next. A round
		/// always finishes, so the fine ground abandons nothing
		public int Building => underWay ? roundCells : 0;
		public int Waiting => underWay ? roundDeferred : 0;
		private int roundCells, roundDeferred;

		/// How far the fine ground reaches on this body
		private float ReachHere => Mathf.Min(Reach, host.GroundReach);

		/// The planet's tiles are given their cells for at most this long a frame (ms), at the start; the cells themselves
		/// are built within the builders' shared budget (FrameBudget)
		private const double Budget = 3;

		/// The parts of a round, named for the profiler
		private static readonly ProfilerMarker StepMarker = new ProfilerMarker("LayoutCellGround.Step");
		private static readonly ProfilerMarker PlanMarker = new ProfilerMarker("LayoutCellGround.Plan");
		private static readonly ProfilerMarker BorderMarker = new ProfilerMarker("LayoutCellGround.Border");
		private static readonly ProfilerMarker SwapMarker = new ProfilerMarker("LayoutCellGround.Swap");
		private static readonly ProfilerMarker MeshesMarker = new ProfilerMarker("LayoutCellGround.Meshes");

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		public string Report { get; private set; } = "";

		/// The body this streams on
		public ILayoutHost host;

		private CelestialBody body;
		private INearGround near;
		private ISurface surface;
		private WorldCells cells;
		private float seedRadius;
		private float radius;
		private Vector3[] nearVertices;
		private Vector3[] nearNormals;
		private Vector4[] nearShading;

		/// For the farmed cells' parcels, whose crops the fine ground carries in its colour
		private CellPack.Reader reader;

		/// Celestial/Earth reads the crops only with this on: the planet's tiles and coarse mesh share the material and don't
		/// have the channel, so the fine ground has a copy of its own. The ring's fine material has its own keyword already
		private const string CropsKeyword = "FINE_GROUND_CROPS";
		private static readonly int CellHidingId = Shader.PropertyToID("_CellHiding");
		private Material fineMaterial, fineSource;

		private Material FineMaterial
		{
			get
			{
				Material source = near.Material;
				if (!source.shader.keywordSpace.FindKeyword(CropsKeyword).isValid)
				{
					return source;
				}
				if (fineSource != source)
				{
					Destroy(fineMaterial);
					fineSource = source;
					fineMaterial = new Material(source) { name = source.name + " (Fine Ground)", hideFlags = HideFlags.DontSave };
					fineMaterial.EnableKeyword(CropsKeyword);
					fineMaterial.SetFloat(CellHidingId, 0);
					// (the border ring has no real water: its pieces, drawn with this copy, paint their rivers as the far ground does)
					FarWater.Also(body, fineMaterial);
				}
				return fineMaterial;
			}
		}
		private int[] nearTriangles;

		/// Each cell's near triangles (by number), and each near triangle's cell, worked out on a worker at the start
		private int[][] cellTriangles;
		private int[] triangleCell;
		private Task indexing;
		private Transform holder;

		/// One cell's ground: fine or border, its meshes and objects, its hole, and (a border's) the fine neighbours it
		/// was built against
		private class Piece
		{
			public int cell;
			public bool fine;
			public GameObject render;
			public GameObject collider;
			public Mesh renderMesh;
			public Mesh colliderMesh;
			public string around = "";

			/// Its dissolve (GroundFade): when its drawing began to appear and to go (0: never), whether it is on its way
			/// out, whether it is destroyed once out, and whether its renderer holds a block with those times
			public MeshRenderer renderer;
			public float born, died;
			public bool leaving, destroyWhenGone, fading;

			/// A fine cell's ground, for laying things on it exactly
			public FineData data;

			/// A fine cell's rivers (LayoutRivers' holder: water, beds, and the dressing it builds later), made in the round
			/// with the ground and shown, put away and taken down with its drawing; null where the cell has none
			public GameObject water;
			public LayoutRivers rivers;

			/// Taken down while its collider still stood in for a hole in the planet's: the collider goes when the hole has
			/// closed, or when the cell's new piece takes over (Reconcile)
			public bool retired;

			/// Its collider's bake on a job, while it runs (by nearness a collider is baked only when something that collides
			/// is coming: StartBake). Gone: taken down, so a bake still running ends in nothing
			public JobHandle bake;
			public bool baking, gone;
		}

		/// What a fine cell's ground is made of, read-only once made (safe on workers): each of its lattice points by
		/// key, where it is (the generator's unit space) and its normal; and its near triangles with each one's middle
		/// and reach, for finding the triangles under a thing quickly
		public class FineData
		{
			public int cell;
			public Dictionary<long, int> point;
			public Vector3[] positions;
			public Vector3[] normals;
			public int[] triangles;
			public Vector3[] middles;
			public float[] cosReach;
			public float[] sinReach;
		}

		/// A point a fine cell shares with its neighbours (a near vertex or a point on a near triangle's edge): where it
		/// is, its normal and shading data, so the neighbour built later uses the same
		private struct Shared
		{
			public Vector3 position;
			public Vector3 normal;
			public Vector4 shading;
		}

		private readonly Dictionary<int, Piece> fine = new Dictionary<int, Piece>();
		private readonly Dictionary<int, Piece> border = new Dictionary<int, Piece>();
		private readonly Dictionary<long, Shared> shared = new Dictionary<long, Shared>();
		private readonly Dictionary<int, TerrainHoles.Hole> holes = new Dictionary<int, TerrainHoles.Hole>();

		/// The fine and border cells shown now
		private readonly HashSet<int> shownFine = new HashSet<int>();
		private readonly HashSet<int> shownBorder = new HashSet<int>();

		/// The pieces dissolving in or out. Each one's renderer holds a block with its times meanwhile, taken off when it
		/// is whole again: a renderer with a block is not batched with its fellows
		private readonly List<Piece> fading = new List<Piece>();
		private MaterialPropertyBlock fadeBlock;

		private Vector3 centre;

		/// The body's loader: it judges the cells (the flood and each one's distance) and steps the rounds, each one piece
		/// of work in its Ground lane and class, before everything else
		private CellLoader loader;

		/// Whether the near triangles are indexed and the planet's tiles labelled, so rounds may start; whether one is asked
		/// for or under way; how many have been asked for (each one's key)
		private bool ready;
		private bool underWay;

		/// After a round that threw, the next is not asked for until this long has passed (s)
		private const float RetryAfter = 2;
		private float retryAt;

		/// The loader's count of changes to the cells asked for by name (CellLoader.GroundWants) when last looked at
		private int seenWants;
		private int rounds;
		private bool replan;
		private double slowestStepMs;
		private string slowestStep = "";
		private string lastStep = "";
		private int cellsMade;
		private double cellMs;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.WithRing())
			{
				if (On(host.Body) && !host.Body.GetComponentInChildren<LayoutCellGround>())
				{
					LayoutCellGround made = new GameObject("Layout Cell Ground").AddComponent<LayoutCellGround>();
					made.host = host;
					made.body = host.Body;
				}
			}
		}

		private void Start()
		{
			live.Add(this);
			transform.SetParent(body.transform, false);
			near = host.NearGround;
			Cuts = near.Cuts;
			radius = host.UnitMetres;
			string cellsPath = $"{Folder}/{body.bodyName} Cells.bytes";
			if (!System.IO.File.Exists(cellsPath))
			{
				Report = "The world layout isn't built (the World Layout window makes it)";
				enabled = false;
				return;
			}
			cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(cellsPath));
			surface = cells.Surface = host.Surface;
			seedRadius = surface.Level(cells.Seeds[0]);
			string packPath = $"{Folder}/{body.bodyName} Cells Plan.pack";
			reader = System.IO.File.Exists(packPath) ? new CellPack.Reader(packPath, surface) : null;
			// The seed index is made on first use: now, before the workers ask
			cells.CellAt(cells.Seeds[0]);
			loader = CellLoader.For(body);
			if (loader)
			{
				loader.Judged += TryRound;
				loader.Label(FrameBudget.Builder.Ground, () => lastStep);
			}
			else
			{
				Report = "No cell loader on this body: no fine ground";
				enabled = false;
			}
		}

		/// The cell a near triangle belongs to, from its centre as the generator's cut has it (the sum of its corners)
		/// Set false to cut the fine cells from the planet's drawing as holes, as before 2026-10-27, rather than hide them
		/// on the GPU (a switch for comparing; read at the start of play)
		public static bool HideOnGpu = true;

		/// Whether the planet's drawing hides the fine cells itself (their holes then cut only its colliders)
		private bool Hiding => HideOnGpu && near.HidesCells;

		private bool labelled;

		private int CellOf(Vector3 sum)
		{
			return cells.CellAt(surface.At(surface.Foot(sum / 3), seedRadius));
		}

		private void Update()
		{
			GroundFade.Tick();
			StepFades();
			StepCollision();
			if (cells == null || !host.Ready)
			{
				return;
			}
			if (nearVertices == null)
			{
				// The planet's near mesh, once it is made: its arrays read once, each cell's triangles found on a worker
				if (!near.NearReady)
				{
					return;
				}
				nearVertices = near.NearVertices;
				nearNormals = near.NearNormals;
				nearShading = near.NearShading;
				nearTriangles = near.NearTriangles;
				holder = new GameObject("Cells") { layer = near.Layer }.transform;
				holder.SetParent(near.Parent, false);
				indexing = Task.Run(Index);
				return;
			}
			if (!indexing.IsCompleted)
			{
				return;
			}
			if (indexing.IsFaulted)
			{
				Report = "Indexing the near triangles failed: " + indexing.Exception?.GetBaseException().Message;
				Debug.LogWarning("Layout cell ground: " + Report);
				enabled = false;
				return;
			}

			// The planet's tiles given each triangle's cell (built again a few a frame), so the fine cells are hidden
			// from its drawing on the GPU rather than cut as holes, which re-meshed tiles at every move
			if (HideOnGpu && near.WantsCellLabels)
			{
				if (!labelled)
				{
					near.LabelCells(triangleCell, cells.Count);
					labelled = true;
				}
				if (!near.HolesBusy)
				{
					near.RelabelCells(Budget);
				}
				return;
			}

			// The first round, and one that waited for the last or for the planet's cut
			if (!ready)
			{
				ready = true;
				replan = true;
			}
			if (replan && !underWay)
			{
				TryRound();
			}
		}

		/// Asks the loader for a round if one is due: after each of its rounds (Judged), and from Update when one waited.
		/// Due when the point under the camera has moved Recentre since the last round's, the reach was changed, or a round
		/// left cells for the next
		private void TryRound()
		{
			if (ready && loader.Away)
			{
				// The camera has left for another world (Majeric, 2026-11-20: "Take it down"): what is shown goes, by the swap
				// that any round ends with, once the round under way and the planet's cut are done (asked again from Update).
				// A round under way is waited for even with nothing shown yet: what it shows at its end goes too
				if (underWay)
				{
					replan = true;
					return;
				}
				if (shownFine.Count > 0 || shownBorder.Count > 0 || fine.Count > 0)
				{
					if (near.HolesBusy)
					{
						replan = true;
						return;
					}
					RefreshLog.Body = body.transform;
					RefreshLog.Write("fine ground", $"the camera has left: {shownFine.Count} fine and {shownBorder.Count} border cells taken down, {fine.Count} fine cells built forgotten");
					Vector3 left = surface.At(centre, seedRadius);
					Swap(new HashSet<int>(), new HashSet<int>(), new Dictionary<int, Piece>());
					// (none kept for turning round: coming back from another world is a round from nothing either way, and
					// each kept cell holds its rivers with it)
					Forget(left, 0);
					Report = $"{shownFine.Count} fine cells and {shownBorder.Count} border cells shown, {fine.Count} fine built; taken down, the camera away";
				}
				// (and a round from wherever it comes back to, however near the place it left)
				replan = false;
				centre = Vector3.zero;
				return;
			}
			if (!ready || loader.Round == 0 || !loader.GroundInReach)
			{
				return;
			}
			// (after a round that threw, a short wait of the ground's own; the next has a new key, so the loader's longer
			// hold on the old one does not keep the ground back)
			if (Time.unscaledTime < retryAt)
			{
				return;
			}
			RefreshLog.Body = body.transform;
			Vector3 direction = surface.Foot(loader.Centre);
			float moved = centre == Vector3.zero ? 0 : host.Apart(direction, centre);
			if (plannedReach != ReachHere && centre != Vector3.zero)
			{
				replan = true;
			}
			// (the cells asked for along a train's line have changed: CellLoader.WantGround)
			if (loader.GroundWants != seenWants)
			{
				seenWants = loader.GroundWants;
				replan = true;
			}
			if (centre != Vector3.zero && moved < Recentre && !replan)
			{
				return;
			}
			if (underWay || near.HolesBusy)
			{
				// Finish what is being built, and the planet its cut, first; plan again after
				if (!replan)
				{
					RefreshLog.Write("fine ground", $"moved {moved:F0} m from the round's centre; {(underWay ? "the round under way" : "the planet's cut")} finishes first");
				}
				replan = true;
				return;
			}
			RefreshLog.Write("fine ground", $"new round: moved {moved:F0} m from the last centre{(replan ? " (waited for the last round)" : "")}");
			replan = false;
			plannedReach = ReachHere;
			centre = direction;
			underWay = true;
			loader.Ask(FrameBudget.Builder.Ground, ++rounds, LoadClass.Ground, 0, 0, Round, () =>
			{
				// (a step threw: the round is over, and the next is planned afresh)
				underWay = false;
				replan = true;
				retryAt = Time.unscaledTime + RetryAfter;
			});
		}

		/// A round as the loader steps it: each step timed for the report, and the round marked over at its end
		private IEnumerator Round()
		{
			IEnumerator building = Build();
			while (true)
			{
				System.Diagnostics.Stopwatch step = System.Diagnostics.Stopwatch.StartNew();
				bool more;
				using (StepMarker.Auto())
				{
					more = building.MoveNext();
				}
				if (step.Elapsed.TotalMilliseconds > slowestStepMs)
				{
					slowestStepMs = step.Elapsed.TotalMilliseconds;
					slowestStep = lastStep;
				}
				if (!more)
				{
					break;
				}
				yield return building.Current;
			}
			underWay = false;
		}

		/// Each near triangle's cell, and each cell's triangles
		private void Index()
		{
			int triangles = nearTriangles.Length / 3;
			int[] cellOf = new int[triangles];
			Parallel.For(0, triangles, t =>
			{
				Vector3 va = nearVertices[nearTriangles[t * 3]], vb = nearVertices[nearTriangles[t * 3 + 1]], vc = nearVertices[nearTriangles[t * 3 + 2]];
				float x = va.x + vb.x + vc.x, y = va.y + vb.y + vc.y, z = va.z + vb.z + vc.z;
				cellOf[t] = CellOf(new Vector3(x, y, z));
			});
			int[] counts = new int[cells.Count];
			foreach (int c in cellOf)
			{
				// (a ring's triangle past the reach of every seed is no cell's)
				if (c >= 0)
				{
					counts[c]++;
				}
			}
			int[][] lists = new int[cells.Count][];
			for (int c = 0; c < lists.Length; c++)
			{
				lists[c] = new int[counts[c]];
				counts[c] = 0;
			}
			for (int t = 0; t < triangles; t++)
			{
				if (cellOf[t] >= 0)
				{
					lists[cellOf[t]][counts[cellOf[t]]++] = t;
				}
			}
			cellTriangles = lists;
			triangleCell = cellOf;
		}

		// ------------------------------------------------------------------ planning

		/// One round: the fine cells round the point under the camera and the border round them; whatever is missing built
		/// (fine cells first, nearest first, then their water and beds together, then the border), then all swapped in at
		/// once. The cells and their distances are the loader's, as it last judged them (its flood reaches past the
		/// ground's reach and margin)
		private IEnumerator Build()
		{
			if (loader.CameraCell < 0)
			{
				yield break;
			}
			PlanMarker.Begin();
			lastStep = "planning the round";
			Vector3 at = loader.Centre;
			HashSet<int> wantFine = new HashSet<int> { loader.CameraCell };
			foreach (int c in loader.InRound)
			{
				// Within reach, or shown already and not yet Margin beyond it: once made, a cell stays until well past
				// the reach (Majeric, 2026-10-27: "once something is instantiated, there should be a margin before it's
				// destroyed"), so cells on the edge don't come and go
				if (loader.GroundWanted(c) || shownFine.Contains(c) && loader.GroundDistance(c) < ReachHere + Margin)
				{
					wantFine.Add(c);
				}
			}
			// The fine cells missing: the camera's own cell and its neighbours first, then the loader's other guaranteed
			// cells (those asked for along a train's line: nearest first is the order the train reaches them), then the
			// rest, each nearest first
			HashSet<int> own = new HashSet<int> { loader.CameraCell };
			for (int k = 0; k < cells.CornerCount(loader.CameraCell); k++)
			{
				own.Add(cells.Neighbour(loader.CameraCell, k));
			}
			Dictionary<int, int> order = new Dictionary<int, int>();
			List<int> missing = new List<int>();
			foreach (int c in wantFine)
			{
				if (!fine.ContainsKey(c))
				{
					missing.Add(c);
					order[c] = own.Contains(c) ? 0 : loader.Guaranteed(c) ? 1 : 2;
				}
			}
			missing.Sort((a, b) => order[a] != order[b] ? order[a].CompareTo(order[b]) : Vector3.Distance(cells.Seeds[a], at).CompareTo(Vector3.Distance(cells.Seeds[b], at)));
			// A batch at a time, nearest first, each shown as soon as it is made: a round of hundreds (a long reach, or a
			// jump) showed nothing new for a minute. The rest wait for the next round, which follows straight away
			roundCells = Mathf.Min(missing.Count, Batch);
			roundDeferred = missing.Count - roundCells;
			if (missing.Count > Batch)
			{
				for (int i = Batch; i < missing.Count; i++)
				{
					wantFine.Remove(missing[i]);
				}
				missing.RemoveRange(Batch, missing.Count - Batch);
				replan = true;
			}
			HashSet<int> wantBorder = new HashSet<int>();
			foreach (int c in wantFine)
			{
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (!wantFine.Contains(n))
					{
						wantBorder.Add(n);
					}
				}
			}

			RefreshLog.Write("fine ground", $"round: {wantFine.Count} fine wanted, {missing.Count} to make ({string.Join(",", missing)}), {wantBorder.Count} border");
			PlanMarker.End();
			yield return null;
			// The cells' rivers laid out on workers meanwhile (their plans need none of the ground)
			LayoutRivers rivers = LayoutRivers.For(body);
			List<(int cell, Task laid)> watering = new List<(int, Task)>();
			foreach (int c in missing)
			{
				Task laid = rivers ? rivers.StartWater(c, this) : null;
				if (laid != null)
				{
					watering.Add((c, laid));
				}
			}
			foreach (int c in missing)
			{
				lastStep = $"fine cell {c}";
				IEnumerator making = MakeFine(c);
				while (making.MoveNext())
				{
					yield return making.Current;
				}
			}

			// Their water and beds, each laid on its cell's ground just made and left off with it until the swap: a river
			// arrives with its ground. All the round's together, nearest first, so their waits on workers and heights
			// overlap rather than follow one another. A fault in one is its own: the round goes on (the fine ground
			// abandons nothing), and whatever that cell's rivers had made is still its piece's to show and take down
			List<(Piece piece, IEnumerator water)> waters = new List<(Piece, IEnumerator)>();
			foreach ((int c, Task laid) in watering)
			{
				if (fine.TryGetValue(c, out Piece piece))
				{
					waters.Add((piece, rivers.BuildWater(c, laid, this, new GroundSurface(this, new Dictionary<int, FineData> { [c] = piece.data }))));
				}
			}
			while (waters.Count > 0)
			{
				lastStep = $"{waters.Count} cells' water and beds";
				bool waiting = true;
				for (int i = 0; i < waters.Count; i++)
				{
					(Piece piece, IEnumerator water) = waters[i];
					bool more = false;
					try
					{
						more = water.MoveNext();
					}
					catch (System.Exception problem)
					{
						Debug.LogWarning($"Layout cell ground: cell {piece.cell}'s water and beds couldn't be made: {problem.Message}");
					}
					if (!more)
					{
						piece.water = rivers.WaterOf(piece.cell);
						piece.rivers = rivers;
						waters.RemoveAt(i--);
						waiting = false;
					}
					else if (!ReferenceEquals(water.Current, FrameBudget.Wait))
					{
						waiting = false;
					}
					if (!FrameBudget.Has(FrameBudget.Builder.Ground))
					{
						waiting = false;
						break;
					}
				}
				if (waters.Count > 0)
				{
					yield return waiting ? FrameBudget.Wait : null;
				}
			}

			// The border, each against the fine cells beside it now
			Dictionary<int, Piece> newBorder = new Dictionary<int, Piece>();
			List<(int cell, string around)> toMake = new List<(int, string)>();
			foreach (int b in wantBorder)
			{
				string around = Around(b, wantFine);
				if (border.TryGetValue(b, out Piece built) && built.around == around)
				{
					continue;
				}
				RefreshLog.Write("fine ground", built != null ? $"border cell {b} made again: fine neighbours {built.around} -> {around}" : $"border cell {b} made (fine neighbours {around})");
				toMake.Add((b, around));
			}
			if (toMake.Count > 0)
			{
				// Their arrays worked out on a worker, all together (nothing else touches the shared points meanwhile); their
				// meshes made here, a few a frame
				lastStep = $"{toMake.Count} border cells' arrays";
				Task<BorderData[]> bordering = Task.Run(() =>
				{
					BorderData[] all = new BorderData[toMake.Count];
					for (int i = 0; i < all.Length; i++)
					{
						all[i] = BorderArrays(toMake[i].cell, wantFine);
					}
					return all;
				});
				while (!bordering.IsCompleted)
				{
					yield return FrameBudget.Wait;
				}
				if (bordering.IsFaulted)
				{
					Debug.LogWarning($"Layout cell ground: the border cells couldn't be worked out on a worker: {bordering.Exception?.GetBaseException().Message}");
				}
				// Their colliders are baked on jobs, as a fine cell's is (baked in place, each held the main thread about 4 ms), and
				// a cell's objects are made once its own is done
				List<(Piece piece, JobHandle bake)> baking = new List<(Piece, JobHandle)>();
				for (int i = 0; i < toMake.Count; i++)
				{
					(int b, string around) = toMake[i];
					lastStep = $"border cell {b}";
					using (BorderMarker.Auto())
					{
						baking.Add(BorderMeshes(b, around, bordering.IsFaulted ? BorderArrays(b, wantFine) : bordering.Result[i]));
					}
					JobHandle.ScheduleBatchedJobs();
					yield return null;
				}
				foreach ((Piece piece, JobHandle bake) in baking)
				{
					lastStep = $"border cell {piece.cell}'s collider baking";
					while (!bake.IsCompleted)
					{
						yield return FrameBudget.Wait;
					}
					bake.Complete();
					lastStep = $"border cell {piece.cell}'s objects";
					using (BorderMarker.Auto())
					{
						MakeObjects(piece, $"Cell {piece.cell} Border Ground");
					}
					newBorder[piece.cell] = piece;
					yield return null;
				}
			}

			// The planet's last cut finished before this one starts: holes changed mid-cut were cut all over again
			while (near.HolesBusy)
			{
				lastStep = "waiting for the planet's cut";
				yield return FrameBudget.Wait;
			}
			lastStep = "the swap";
			System.Diagnostics.Stopwatch swapTimer = System.Diagnostics.Stopwatch.StartNew();
			using (SwapMarker.Auto())
			{
				Swap(wantFine, wantBorder, newBorder);
			}
			RefreshLog.Write("fine ground", $"the swap took {swapTimer.Elapsed.TotalMilliseconds:F1} ms");
			Forget(at, KeptFine);
			Report = $"{shownFine.Count} fine cells and {shownBorder.Count} border cells shown, {fine.Count} fine built; {cellsMade} made, {cellMs / Mathf.Max(1, cellsMade):F1} ms a fine cell on the main thread, " +
			         $"the slowest step {slowestStepMs:F1} ms ({slowestStep})";
		}

		/// A border cell's fine neighbours, as a key
		private string Around(int b, HashSet<int> wantFine)
		{
			List<int> list = new List<int>();
			for (int k = 0; k < cells.CornerCount(b); k++)
			{
				int n = cells.Neighbour(b, k);
				if (wantFine.Contains(n))
				{
					list.Add(n);
				}
			}
			list.Sort();
			return string.Join(",", list);
		}

		/// Shows the new set. Where the planet hides its own triangles on the GPU (the usual way), the new drawing dissolves
		/// in and the old out from the same moment (GroundFade). Cut as holes instead: the new meshes on and the old ones
		/// off at once where a cell's hole is already cut; where it
		/// is newly cut, on once the planet's own triangles are out (so the two never draw over each other); anything whose
		/// hole closes stays until the planet's own ground is back under it
		private void Swap(HashSet<int> wantFine, HashSet<int> wantBorder, Dictionary<int, Piece> newBorder)
		{
			List<TerrainHoles.Hole> add = new List<TerrainHoles.Hole>();
			List<TerrainHoles.Hole> remove = new List<TerrainHoles.Hole>();
			List<Piece> afterCut = new List<Piece>();
			List<Piece> showAfterCut = new List<Piece>();
			bool hiding = Hiding;
			// The time on the ground's clock from which the new set dissolves in and the old out; 0 for at once (cut as
			// holes, when the drawing changes as each cut is done, or the dissolve switched off)
			float now = hiding && GroundFade.Enabled ? GroundFade.Now : 0;
			string change = $"swap: fine +[{Except(wantFine, shownFine)}] -[{Except(shownFine, wantFine)}], border +[{Except(wantBorder, shownBorder)}] -[{Except(shownBorder, wantBorder)}], {newBorder.Count} border made";

			foreach (int c in wantFine)
			{
				if (hiding || holes.ContainsKey(c))
				{
					Show(fine[c], true, now);
				}
				else
				{
					// The collider in now (nothing to fall through while the planet's is cut), the drawing once it is
					ShowCollider(fine[c]);
					showAfterCut.Add(fine[c]);
				}
			}
			foreach (KeyValuePair<int, Piece> entry in newBorder)
			{
				if (border.TryGetValue(entry.Key, out Piece old))
				{
					Destroy(old, now);
				}
				border[entry.Key] = entry.Value;
			}
			foreach (int b in wantBorder)
			{
				if (hiding || holes.ContainsKey(b))
				{
					Show(border[b], true, now);
				}
				else
				{
					ShowCollider(border[b]);
					showAfterCut.Add(border[b]);
				}
			}
			// Off: fine cells now border or further (kept built), border cells now fine (gone)
			foreach (int c in shownFine)
			{
				if (!wantFine.Contains(c))
				{
					if (wantBorder.Contains(c))
					{
						Show(fine[c], false, now);
					}
					else
					{
						afterCut.Add(fine[c]);
					}
				}
			}
			List<int> goneBorder = new List<int>();
			foreach (KeyValuePair<int, Piece> entry in border)
			{
				if (wantBorder.Contains(entry.Key))
				{
					continue;
				}
				goneBorder.Add(entry.Key);
				if (wantFine.Contains(entry.Key))
				{
					Destroy(entry.Value, now);
				}
				else
				{
					afterCut.Add(entry.Value);
				}
			}
			foreach (int b in goneBorder)
			{
				border.Remove(b);
			}

			// The holes: every fine and border cell cut, no other
			HashSet<int> wantCut = new HashSet<int>(wantFine);
			wantCut.UnionWith(wantBorder);
			if (hiding)
			{
				// The drawing changes from now, all together: the planet's own triangles go from under the new set and come
				// back under what goes, whose drawing goes with them; only their colliders stay until the planet's are back
				near.HideCells(wantCut, now);
				foreach (Piece piece in afterCut)
				{
					FadeOut(piece, now, false);
				}
			}
			// By nearness the holes and the colliders are not the swap's: the look that ends it has them (Look, Reconcile)
			bool byNearness = ByNearness;
			foreach (int c in wantCut)
			{
				if (!byNearness && near.CutsHoles && !holes.ContainsKey(c))
				{
					TerrainHoles.Hole hole = Hole(c);
					holes[c] = hole;
					add.Add(hole);
				}
			}
			List<int> uncut = new List<int>();
			foreach (KeyValuePair<int, TerrainHoles.Hole> entry in holes)
			{
				if (!byNearness && !wantCut.Contains(entry.Key))
				{
					uncut.Add(entry.Key);
					remove.Add(entry.Value);
				}
			}
			foreach (int c in uncut)
			{
				holes.Remove(c);
			}
			if (near.CutsHoles && !byNearness)
			{
				TerrainHoles.Replace(body, add, remove);
			}
			if (byNearness)
			{
				// (a border piece that went: its drawing as it dissolves out, its collider when its hole has closed)
				foreach (Piece piece in afterCut)
				{
					if (!piece.fine)
					{
						Destroy(piece, now);
					}
				}
			}
			else if (afterCut.Count > 0 || showAfterCut.Count > 0)
			{
				near.WhenHolesCut(() =>
				{
					RefreshLog.Write("fine ground", $"holes cut: {showAfterCut.Count} pieces drawn, {afterCut.Count} put away");
					foreach (Piece piece in showAfterCut)
					{
						// (unless it has gone again in the meantime)
						bool current = piece.fine ? shownFine.Contains(piece.cell) && fine.TryGetValue(piece.cell, out Piece f) && f == piece
							: shownBorder.Contains(piece.cell) && border.TryGetValue(piece.cell, out Piece b) && b == piece;
						if (current)
						{
							Show(piece, true);
						}
					}
					foreach (Piece piece in afterCut)
					{
						if (piece.fine)
						{
							// (unless it has come back in the meantime)
							if (!shownFine.Contains(piece.cell))
							{
								Show(piece, false);
							}
						}
						else
						{
							Destroy(piece);
						}
					}
				});
			}
			// The cells whose ground this swap changed: most of a swap is far from anyone
			HashSet<int> changed = new HashSet<int>(wantFine);
			changed.ExceptWith(shownFine);
			HashSet<int> newlyBorder = new HashSet<int>(wantBorder);
			newlyBorder.ExceptWith(shownBorder);
			changed.UnionWith(newlyBorder);
			changed.UnionWith(newBorder.Keys);
			shownFine.Clear();
			shownFine.UnionWith(wantFine);
			shownBorder.Clear();
			shownBorder.UnionWith(wantBorder);
			if (byNearness)
			{
				// The colliders of the new set, where anything is near: in with the swap, and whoever stands there lifted
				Look();
			}
			else
			{
				Physics.SyncTransforms();
				LiftOntoNewGround(changed, wantFine, wantBorder);
			}
			RefreshLog.Write("fine ground", change + $", holes +{add.Count} -{remove.Count}");
			FineChanged?.Invoke();
		}

		// ------------------------------------------------------------------ colliders by nearness

		/// A shown cell collides while it is within CollideNear (m), and its own extent, of the line from a mover to where
		/// it will be in CollideAhead (s), measured along the ground; once colliding, until it is CollideMargin (m) further
		/// off. Looked at every CollideEvery (s), after each swap, and at once when a mover jumps. The planet's holes follow
		/// at most every HoleEvery (s): each change re-cuts whole collider tiles of the planet (a millisecond or two a frame
		/// for several frames, performance plan finding 4), and the colliders never wait for it. Settable in play
		public static float CollideNear = 120, CollideAhead = 4, CollideMargin = 60, CollideEvery = 0.1f, HoleEvery = 1;

		/// A mover's height over a cell's ground counts only past this (m): under it the mover may be standing on something
		/// built there, whose colliders go with the cell's. The tallest model the plan builds stands 94 m (Model
		/// Heights.json, a sky tower); three times that, for scaled models and the ground's own rise inside a cell
		public static float CollideUnder = 300;

		/// A shown cell's collider is baked (on a job) when the cell comes within BakeNear (m) of the line from a mover to
		/// where it will be in BakeAhead (s): wider than the switching on by 80 m and 2 s, which is the time a bake has
		/// before its cell must collide at any speed (on foot, 80 m is 6 s and more). A bake is some milliseconds of a
		/// worker (about 4 ms for a border cell when it was measured on the main thread, performance plan finding 5; a
		/// fine cell has more triangles), finished in the frame after, so 2 s allows for a whole round's cells at once.
		/// Past about 200 m/s both lines are as long as the fine ground reaches and the margin is gone: the cell then
		/// collides on the planet's tile until its bake is in. Settable in play
		public static float BakeNear = 200, BakeAhead = 6;

		/// The most bakes started in one look, nearest a mover first: each start is a mesh made on the main thread, and a
		/// jump or a fast flight can bring a dozen cells into the corridor at once. The cell under a place arrived at is
		/// over and above these. Settable in play
		public static int BakesALook = 3;

		/// Whether colliders are by nearness here: where the planet hides the fine cells' drawing on the GPU (so a hole cuts
		/// only its collider) and the fine ground has colliders of its own. Otherwise every shown cell collides, as before
		private bool ByNearness => near.FineColliders && near.CutsHoles && Hiding;

		/// Something the ground must collide for: a rigidbody, or a place with none (the camera: Majeric's tools and the
		/// game's own raycasts look for the ground where the camera is). Where it was last frame and at the last look (the
		/// body's frame), and its velocity over the land then. Fresh: just met or just jumped, so its velocity is not known
		private class Mover
		{
			public Rigidbody body;
			public Transform place;
			public Vector3 frame, looked, velocity;
			public float lookedAt;
			public bool fresh = true;

			public bool Here => body || place;
			public bool Active => body ? body.gameObject.activeInHierarchy : place && place.gameObject.activeInHierarchy;
			public Vector3 Position => body ? body.position : place.position;
		}

		private readonly List<Mover> movers = new List<Mover>();
		private static readonly List<Rigidbody> Others = new List<Rigidbody>();
		private float moversRead, nextLook, holesDue;
		private bool holesPending;

		/// Places held colliding whoever is near (HoldCollision), in the body's frame, by the number handed out
		private readonly Dictionary<int, Vector3> holds = new Dictionary<int, Vector3>();
		private int holdsMade;

		/// Each colliding cell's piece: its collider is on, and a hole for it is cut or asked for. And the pieces whose
		/// cells have stopped colliding, whose colliders stay on until the planet says their holes are closed (closing: still
		/// to be un-cut; awaiting: un-cut asked, the planet not yet done)
		private readonly Dictionary<int, Piece> colliding = new Dictionary<int, Piece>();
		private readonly List<(int cell, Piece piece)> closing = new List<(int, Piece)>();
		private readonly List<(int cell, Piece piece)> awaiting = new List<(int, Piece)>();
		private readonly HashSet<int> wanted = new HashSet<int>();

		/// The cells whose colliders are to be baked (the wider corridor), the pieces whose bakes are running, the places
		/// arrived at without warning in this look (a jump, a held place: their own cell's bake is not waited for), and the
		/// lent list a render mesh's triangles are read into
		private readonly HashSet<int> toBake = new HashSet<int>();
		private readonly List<Piece> bakes = new List<Piece>();
		private readonly List<Vector3> arrived = new List<Vector3>();
		private readonly List<int> bakeTriangles = new List<int>();
		private readonly List<Vector3> bakePoints = new List<Vector3>();

		/// Where the movers and held places were at this look (the body's frame), and the cells still to bake with how far
		/// each is from the nearest of them: for the order of the starts
		private readonly List<Vector3> lookedFrom = new List<Vector3>();
		private readonly List<(float apart, int cell)> bakeOrder = new List<(float, int)>();

		/// Raised after a look that changed which cells collide: whoever keeps colliders on the ground (LayoutEdges' walls
		/// and buildings) asks CollidesNear for its cells and follows
		public event System.Action CollisionChanged;

		/// Whether a cell's ground collides now, so what stands on it should too. Every shown cell where colliders are not
		/// by nearness
		public bool CollidesNear(int cell) => ByNearness ? colliding.ContainsKey(cell) : shownFine.Contains(cell) || shownBorder.Contains(cell);

		/// Something else with a rigidbody that can meet the ground (the player and every Ship are found without asking):
		/// the ground under and ahead of it collides from the next look. Any body's ground; gone ones are forgotten
		public static void Collides(Rigidbody mover)
		{
			if (mover && !Others.Contains(mover))
			{
				Others.Add(mover);
			}
		}

		/// Whether a piece's collider still stands in for a hole in the planet's
		private bool StandsIn(Piece piece)
		{
			if (colliding.TryGetValue(piece.cell, out Piece standing) && standing == piece)
			{
				return true;
			}
			foreach ((int _, Piece closed) in closing)
			{
				if (closed == piece)
				{
					return true;
				}
			}
			foreach ((int _, Piece closed) in awaiting)
			{
				if (closed == piece)
				{
					return true;
				}
			}
			return false;
		}

		/// Holds the ground colliding round a place (world space) until released, whoever is near: for setting someone
		/// down where nothing stands yet (F7, a test site). Looked at at once; CollisionReady says when it is in
		public int HoldCollision(Vector3 place)
		{
			holds[++holdsMade] = body.transform.InverseTransformPoint(place);
			if (ready && ByNearness)
			{
				holesDue = 0;
				Look();
			}
			return holdsMade;
		}

		public void ReleaseCollision(int hold)
		{
			holds.Remove(hold);
		}

		/// Whether the ground under a place (world space) is the fine ground and collides as drawn: its cell's fine ground
		/// shown, its collider on, and the planet's own tile cut away under it (so a ray down meets the drawn ground and
		/// nothing else). What stands on the cell follows in the same call (CollisionChanged)
		public bool CollisionReady(Vector3 place)
		{
			if (cells == null)
			{
				return false;
			}
			int cell = cells.CellAt(surface.At(surface.Foot(body.transform.InverseTransformPoint(place)), seedRadius));
			if (!IsFine(cell))
			{
				return false;
			}
			// (the piece shown must be the one colliding: a piece it replaced stands in until its own collider is baked)
			return !ByNearness || colliding.TryGetValue(cell, out Piece standing) && standing == Shown(cell) && holes.ContainsKey(cell) && !near.HolesBusy;
		}

		/// Every rigidbody that can meet the ground: the player, every ship and shuttle (parked ones too), and those given
		/// to Collides
		private static List<Rigidbody> Bodies()
		{
			List<Rigidbody> found = new List<Rigidbody>();
			PlayerController player = GameWorld.Current?.Player;
			if (player && player.GetComponent<Rigidbody>())
			{
				found.Add(player.GetComponent<Rigidbody>());
			}
			foreach (Ship ship in FindObjectsByType<Ship>(FindObjectsSortMode.None))
			{
				if (ship.Rigidbody)
				{
					found.Add(ship.Rigidbody);
				}
			}
			Others.RemoveAll(other => !other);
			found.AddRange(Others);
			return found;
		}

		/// The movers found again: every such rigidbody, and the main camera
		private void ReadMovers()
		{
			List<Rigidbody> found = Bodies();
			Camera cam = Camera.main;
			Transform view = cam ? cam.transform : null;
			movers.RemoveAll(mover => mover.body ? !found.Contains(mover.body) : !view || mover.place != view);
			foreach (Rigidbody one in found)
			{
				if (!movers.Exists(mover => mover.body == one))
				{
					movers.Add(new Mover { body = one, frame = body.transform.InverseTransformPoint(one.position) });
					// (a new mover: looked at now, not at the next turn)
					nextLook = 0;
				}
			}
			if (view && !movers.Exists(mover => !mover.body && mover.place == view))
			{
				movers.Add(new Mover { place = view, frame = body.transform.InverseTransformPoint(view.position) });
				nextLook = 0;
			}
		}

		/// Each frame: the movers' places read, to find a jump (a step no flight could make: the loader's measure); a look
		/// when one is due. The sums are in Look, a few times a second, never per frame
		private void StepCollision()
		{
			if (!ready || !ByNearness)
			{
				return;
			}
			float now = Time.unscaledTime;
			if (now >= moversRead)
			{
				moversRead = now + 1;
				ReadMovers();
			}
			if (StepBakes())
			{
				// (a collider is baked: it goes on in this frame's look, if its cell is wanted)
				nextLook = 0;
			}
			float seconds = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
			bool jumped = false;
			foreach (Mover mover in movers)
			{
				if (!mover.Here)
				{
					continue;
				}
				Vector3 at = body.transform.InverseTransformPoint(mover.Position);
				float step = (at - mover.frame).magnitude;
				if (step > CellLoader.JumpStep && step / seconds > CellLoader.JumpSpeed)
				{
					// (a jump: its holes are not kept waiting either)
					mover.fresh = true;
					jumped = true;
					holesDue = 0;
				}
				mover.frame = at;
			}
			if (jumped || now >= nextLook)
			{
				Look();
			}
			else if (holesPending)
			{
				SyncHoles();
			}
		}

		/// One look: the shown cells near each mover and along its course wanted, then the colliders and holes brought to
		/// that (Reconcile). A cost per look of movers times shown cells, some thousands of sums
		private void Look()
		{
			float now = Time.unscaledTime;
			nextLook = now + CollideEvery;
			wanted.Clear();
			toBake.Clear();
			arrived.Clear();
			lookedFrom.Clear();
			float longest = ReachHere + Margin;
			Rigidbody ground = body.GetComponent<Rigidbody>();
			foreach (Mover mover in movers)
			{
				if (!mover.Here || !mover.Active)
				{
					continue;
				}
				Vector3 at = body.transform.InverseTransformPoint(mover.Position);
				lookedFrom.Add(at);
				if (mover.fresh)
				{
					mover.velocity = Vector3.zero;
					arrived.Add(at);
				}
				else if (mover.body && ground)
				{
					// (a body's own speed over the ground, from the physics: places taken apart a tenth of a second, far from the
					// floating origin, gave a parked ship metres of speed that came and went, and its cells' colliders with it)
					mover.velocity = body.transform.InverseTransformDirection(mover.body.linearVelocity - ground.GetPointVelocity(mover.body.position));
				}
				else if (now > mover.lookedAt)
				{
					mover.velocity = (at - mover.looked) / (now - mover.lookedAt);
				}
				mover.fresh = false;
				mover.looked = at;
				mover.lookedAt = now;
				Vector3 ahead = Vector3.ClampMagnitude(mover.velocity * CollideAhead, longest);
				Want(shownFine, at, ahead, wanted, CollideNear, CollideMargin);
				Want(shownBorder, at, ahead, wanted, CollideNear, CollideMargin);
				Vector3 further = Vector3.ClampMagnitude(mover.velocity * BakeAhead, longest);
				Want(shownFine, at, further, toBake, BakeNear, 0);
				Want(shownBorder, at, further, toBake, BakeNear, 0);
			}
			foreach (Vector3 held in holds.Values)
			{
				Want(shownFine, held, Vector3.zero, wanted, CollideNear, CollideMargin);
				Want(shownBorder, held, Vector3.zero, wanted, CollideNear, CollideMargin);
				arrived.Add(held);
				lookedFrom.Add(held);
			}
			Bake();
			Reconcile();
		}

		/// The piece that is a shown cell's ground now: its fine one, or its border one
		private Piece Shown(int cell)
		{
			return shownFine.Contains(cell) && fine.TryGetValue(cell, out Piece f) ? f : shownBorder.Contains(cell) && border.TryGetValue(cell, out Piece b) ? b : null;
		}

		/// The colliders of the cells in the wider corridor, and of every cell wanted now, started baking where they are
		/// not made yet: at most BakesALook a look, the cells wanted now before the rest and the nearest a mover first, so
		/// the main thread's part (a mesh made for each) is spread over the looks. The cell under a place arrived at without
		/// warning is apart from that: started if need be and finished here and now (one cell's bake on the main thread, at
		/// a jump or a hold), so that cell's own collider is on in this same look
		private void Bake()
		{
			bool started = false;
			foreach (Vector3 place in arrived)
			{
				Piece piece = Shown(cells.CellAt(surface.At(surface.Foot(place), seedRadius)));
				if (piece == null || piece.collider)
				{
					continue;
				}
				if (!piece.baking)
				{
					StartBake(piece);
				}
				if (piece.baking)
				{
					FinishBake(piece);
				}
			}
			toBake.UnionWith(wanted);
			bakeOrder.Clear();
			foreach (int cell in toBake)
			{
				Piece piece = Shown(cell);
				if (piece == null || piece.collider || piece.baking)
				{
					continue;
				}
				float apart = float.MaxValue;
				Vector3 middle = loader.Middle(cell);
				foreach (Vector3 from in lookedFrom)
				{
					apart = Mathf.Min(apart, (middle - from).sqrMagnitude);
				}
				// (a cell wanted now sorts before any that is only in the wider corridor)
				bakeOrder.Add((wanted.Contains(cell) ? apart - 1e12f : apart, cell));
			}
			if (bakeOrder.Count > BakesALook)
			{
				bakeOrder.Sort((x, y) => x.apart.CompareTo(y.apart));
			}
			for (int i = 0; i < bakeOrder.Count && i < BakesALook; i++)
			{
				StartBake(Shown(bakeOrder[i].cell));
				started = true;
			}
			if (started)
			{
				JobHandle.ScheduleBatchedJobs();
			}
		}

		/// A piece's collider mesh made from its drawn mesh (the same points and triangles: a fine cell's points are kept
		/// with it, a border cell's are read back) and its bake started on a job. The mesh is made here, on the main
		/// thread, as it was when the cell was made: the work is moved, not added
		private void StartBake(Piece piece)
		{
			if (piece.gone || !piece.renderMesh)
			{
				return;
			}
			piece.renderMesh.GetTriangles(bakeTriangles, 0);
			if (piece.fine && piece.data != null)
			{
				piece.colliderMesh = MakeMesh(ColliderName(piece.cell, true), piece.data.positions, piece.data.positions.Length, ColliderLayout, bakeTriangles, piece.renderMesh.bounds);
			}
			else
			{
				// (a border cell's points read back into a lent list: nothing made anew)
				piece.renderMesh.GetVertices(bakePoints);
				piece.colliderMesh = MakeMesh(ColliderName(piece.cell, piece.fine), bakePoints, bakeTriangles, piece.renderMesh.bounds);
			}
			piece.bake = new BakeJob(piece.colliderMesh.GetInstanceID()).Schedule();
			piece.baking = true;
			bakes.Add(piece);
		}

		/// A bake done (or waited for here): the piece's collider object made, off until Reconcile puts it on. A piece taken
		/// down meanwhile leaves nothing
		private void FinishBake(Piece piece)
		{
			piece.bake.Complete();
			piece.baking = false;
			bakes.Remove(piece);
			if (piece.gone)
			{
				Object.Destroy(piece.colliderMesh);
				piece.colliderMesh = null;
				return;
			}
			MakeCollider(piece);
			if (piece.fine)
			{
				PortalFloors(piece, LayoutGround.For(body)?.PortalsReaching(piece.cell));
			}
		}

		/// The bakes that have finished on their jobs taken in. Each frame, a look at a few handles; true if any came in
		private bool StepBakes()
		{
			bool any = false;
			for (int i = bakes.Count - 1; i >= 0; i--)
			{
				if (bakes[i].bake.IsCompleted)
				{
					FinishBake(bakes[i]);
					any = true;
				}
			}
			return any;
		}

		/// The shown cells near a place and the line ahead of it wanted. Along the ground (both at the seeds' level): a mover
		/// on a tower's roof is in the tower's cell, however high the roof. Its height over a cell's ground counts only
		/// past CollideUnder, where nothing built can be under it
		private void Want(HashSet<int> shown, Vector3 at, Vector3 ahead, HashSet<int> into, float within, float margin)
		{
			Vector3 from = surface.At(surface.Foot(at), seedRadius);
			Vector3 over = surface.At(surface.Foot(at + ahead), seedRadius) - from;
			float levelFrom = surface.Level(at), levelTo = surface.Level(at + ahead);
			float length = over.sqrMagnitude;
			foreach (int cell in shown)
			{
				Vector3 to = cells.Seeds[cell] - from;
				float along = length > 0 ? Mathf.Clamp01(Vector3.Dot(to, over) / length) : 0;
				float flat = (to - over * along).magnitude;
				float above = Mathf.Lerp(levelFrom, levelTo, along) - surface.Level(loader.Middle(cell)) - CollideUnder;
				float apart = (above > 0 ? Mathf.Sqrt(flat * flat + above * above) : flat) - loader.Extent(cell);
				if (apart < within || apart < within + margin && colliding.ContainsKey(cell))
				{
					into.Add(cell);
				}
			}
		}

		/// The colliders and holes brought to the wanted cells, in the order that keeps the planet's tile whole or the
		/// cell's own collider on at every moment: a cell's collider on first and its hole asked for after; a cell let go
		/// has its hole closed first and its collider off only when the planet says it is (SyncHoles). A cell whose piece
		/// a swap replaced hands over at once, new collider on and then the old off
		private void Reconcile()
		{
			HashSet<int> changed = null;
			foreach (int cell in wanted)
			{
				// (a piece whose collider is not baked yet does not collide: its cell keeps the planet's tile, or the piece it
				// replaced, whose collider stays on, until the bake is in)
				Piece now = Shown(cell);
				if (now == null || !now.collider)
				{
					continue;
				}
				colliding.TryGetValue(cell, out Piece old);
				if (old == now)
				{
					continue;
				}
				now.collider.SetActive(true);
				colliding[cell] = now;
				if (old != null)
				{
					Release(old);
				}
				(changed ??= new HashSet<int>()).Add(cell);
			}
			List<int> gone = null;
			foreach (KeyValuePair<int, Piece> entry in colliding)
			{
				if (!wanted.Contains(entry.Key))
				{
					(gone ??= new List<int>()).Add(entry.Key);
				}
			}
			if (gone != null)
			{
				foreach (int cell in gone)
				{
					closing.Add((cell, colliding[cell]));
					colliding.Remove(cell);
				}
			}
			SyncHoles();
			if (changed == null && gone == null)
			{
				return;
			}
			if (changed != null)
			{
				// Whoever stands in a cell whose collider has just come in, or changed, onto the new ground if under it
				Physics.SyncTransforms();
				LiftOntoNewGround(changed, shownFine, shownBorder);
			}
			RefreshLog.Write("fine ground", $"collision: {colliding.Count} cells collide, +{changed?.Count ?? 0} -{gone?.Count ?? 0}");
			CollisionChanged?.Invoke();
		}

		/// A collider that no longer stands in for anything: off, or gone with its piece
		private static void Release(Piece piece)
		{
			if (piece.retired)
			{
				DestroyCollider(piece);
			}
			else if (piece.collider)
			{
				piece.collider.SetActive(false);
			}
		}

		/// The planet's holes brought to the colliding cells, when it is not mid-cut (a cut changed under way is made all
		/// over again). The colliders of cells let go are released when the planet says its tiles are whole there again,
		/// unless they are colliding once more by then
		private void SyncHoles()
		{
			if (near.HolesBusy || Time.unscaledTime < holesDue)
			{
				holesPending = true;
				return;
			}
			holesPending = false;
			List<TerrainHoles.Hole> add = null, remove = null;
			foreach (int cell in colliding.Keys)
			{
				if (!holes.ContainsKey(cell))
				{
					TerrainHoles.Hole hole = Hole(cell);
					holes[cell] = hole;
					(add ??= new List<TerrainHoles.Hole>()).Add(hole);
				}
			}
			List<int> uncut = null;
			foreach (KeyValuePair<int, TerrainHoles.Hole> entry in holes)
			{
				if (!colliding.ContainsKey(entry.Key))
				{
					(uncut ??= new List<int>()).Add(entry.Key);
					(remove ??= new List<TerrainHoles.Hole>()).Add(entry.Value);
				}
			}
			if (uncut != null)
			{
				foreach (int cell in uncut)
				{
					holes.Remove(cell);
				}
			}
			if (add != null || remove != null)
			{
				TerrainHoles.Replace(body, add ?? new List<TerrainHoles.Hole>(), remove ?? new List<TerrainHoles.Hole>());
				holesDue = Time.unscaledTime + HoleEvery;
			}
			if (closing.Count == 0)
			{
				return;
			}
			List<(int cell, Piece piece)> closed = new List<(int, Piece)>(closing);
			closing.Clear();
			awaiting.AddRange(closed);
			near.WhenHolesCut(() =>
			{
				foreach ((int cell, Piece piece) in closed)
				{
					awaiting.Remove((cell, piece));
					// (colliding again meanwhile: its collider never went off, and its hole is asked for again)
					if (colliding.TryGetValue(cell, out Piece standing) && standing == piece)
					{
						continue;
					}
					// (a hole asked for again for the cell's new piece is that piece's: this one is done either way)
					Release(piece);
				}
			});
		}

		/// The cells in one set and not the other, for the log
		private static string Except(HashSet<int> a, HashSet<int> b)
		{
			List<int> list = new List<int>();
			foreach (int c in a)
			{
				if (!b.Contains(c))
				{
					list.Add(c);
				}
			}
			list.Sort();
			return string.Join(",", list);
		}

		// ------------------------------------------------------------------ laying things on the ground

		/// The one on Humble Abode, or null
		/// The fine ground on a body, or null where there is none
		public static LayoutCellGround For(CelestialBody body) => live.Find(ground => ground.body == body);

		private static readonly List<LayoutCellGround> live = new List<LayoutCellGround>();

		/// Raised after each swap, when the fine cells shown have changed
		public event System.Action FineChanged;

		/// Whether a cell's fine ground is shown now
		public bool IsFine(int cell) => shownFine.Contains(cell) && fine.ContainsKey(cell);

		/// The cells whose fine ground is shown now
		public IReadOnlyCollection<int> FineCells => shownFine;

		/// From the generator's unit space (the ground's meshes) to the body's own (main thread: the two move together)
		public Matrix4x4 UnitToBody => near.UnitToBody;

		/// Whether the near triangles are indexed by cell yet (NearTriangleAt and ClipByNearTriangles need it)
		public bool Indexed => cellTriangles != null && triangleCell != null;

		/// A near triangle's corners as one number (lowest first), the same whichever way round its corners are listed
		public static long CornersKey(int a, int b, int c)
		{
			if (a > b)
			{
				(a, b) = (b, a);
			}
			if (b > c)
			{
				(b, c) = (c, b);
			}
			if (a > b)
			{
				(a, b) = (b, a);
			}
			return ((long)a << 42) | ((long)b << 21) | (long)c;
		}

		/// A near triangle's corners as one number
		public long TriangleKey(int triangle) => CornersKey(nearTriangles[triangle * 3], nearTriangles[triangle * 3 + 1], nearTriangles[triangle * 3 + 2]);

		/// The near triangle a direction passes through, or -1 (safe on a worker once Indexed)
		public int NearTriangleAt(Vector3 direction)
		{
			Vector3 d = direction.normalized;
			int cell = cells.CellAt(d * seedRadius);
			for (int k = -1; k < cells.CornerCount(cell); k++)
			{
				int c = k < 0 ? cell : cells.Neighbour(cell, k);
				foreach (int t in cellTriangles[c])
				{
					if (Inside(t, d))
					{
						return t;
					}
				}
			}
			return -1;
		}

		/// Whether a direction passes through a near triangle (its corners' directions, either way round)
		private bool Inside(int t, Vector3 d)
		{
			Vector3 a = nearVertices[nearTriangles[t * 3]], b = nearVertices[nearTriangles[t * 3 + 1]], c = nearVertices[nearTriangles[t * 3 + 2]];
			float s0 = Vector3.Dot(Vector3.Cross(a, b), d), s1 = Vector3.Dot(Vector3.Cross(b, c), d), s2 = Vector3.Dot(Vector3.Cross(c, a), d);
			return s0 >= 0 && s1 >= 0 && s2 >= 0 || s0 <= 0 && s1 <= 0 && s2 <= 0;
		}

		/// Triangles cut along the planet's near triangles' edges, the pieces in the near triangles a test keeps: so a
		/// thing can end exactly where something built on near triangles begins (a river's water at a lake's). Out come
		/// directions (on the unit sphere) with the attributes carried across each input triangle. Safe on a worker
		public GroundSurface.Laid ClipByNearTriangles(IReadOnlyList<Vector3> directions, IReadOnlyList<Vector4> attributes, System.Func<int, bool> keep)
		{
			GroundSurface.Laid cut = new GroundSurface.Laid();
			List<Vector2d> polygon = new List<Vector2d>(8);
			List<Vector2d> clipped = new List<Vector2d>(8);
			for (int tri = 0; tri + 2 < directions.Count; tri += 3)
			{
				Vector3 da = directions[tri].normalized, db = directions[tri + 1].normalized, dc = directions[tri + 2].normalized;
				Vector3 middle = (da + db + dc).normalized;
				float reach = Mathf.Max(Vector3.Angle(middle, da), Mathf.Max(Vector3.Angle(middle, db), Vector3.Angle(middle, dc))) * Mathf.Deg2Rad + 1e-5f;
				ISurfacePlane frame = surface.Plane(middle);
				Vector2d a = Flat(frame, da), b = Flat(frame, db), c = Flat(frame, dc);
				Vector4 wa = attributes[tri], wb = attributes[tri + 1], wc = attributes[tri + 2];
				if (Vector2d.Cross(b - a, c - a) < 0)
				{
					(b, c) = (c, b);
					(wb, wc) = (wc, wb);
				}
				double area = Vector2d.Cross(b - a, c - a);
				if (area <= 0)
				{
					continue;
				}
				int cell = cells.CellAt(middle * seedRadius);
				for (int k = -1; k < cells.CornerCount(cell); k++)
				{
					int around = k < 0 ? cell : cells.Neighbour(cell, k);
					foreach (int t in cellTriangles[around])
					{
						Vector3 ta = nearVertices[nearTriangles[t * 3]].normalized, tb = nearVertices[nearTriangles[t * 3 + 1]].normalized, tc = nearVertices[nearTriangles[t * 3 + 2]].normalized;
						Vector3 tm = (ta + tb + tc).normalized;
						// (near triangles are about 19 m across: within reach of the input's own reach and 20 m)
						if (Vector3.Angle(tm, middle) * Mathf.Deg2Rad > reach + 20 / radius || !keep(t))
						{
							continue;
						}
						Vector2d g0 = Flat(frame, ta), g1 = Flat(frame, tb), g2 = Flat(frame, tc);
						if (Vector2d.Cross(g1 - g0, g2 - g0) < 0)
						{
							(g1, g2) = (g2, g1);
						}
						polygon.Clear();
						polygon.Add(a);
						polygon.Add(b);
						polygon.Add(c);
						ClipLeft(polygon, g0, g1, clipped);
						ClipLeft(clipped, g1, g2, polygon);
						ClipLeft(polygon, g2, g0, clipped);
						if (clipped.Count < 3)
						{
							continue;
						}
						int first = cut.vertices.Count;
						foreach (Vector2d x in clipped)
						{
							UpLine(frame, x, out Vector3d _, out Vector3d direction);
							cut.vertices.Add(direction.ToVector3());
							cut.normals.Add(Vector3.zero);
							double v1 = Vector2d.Cross(c - a, x - a) / -area, v2 = Vector2d.Cross(b - a, x - a) / area;
							cut.attributes.Add(wa * (float)(1 - v1 - v2) + wb * (float)v1 + wc * (float)v2);
						}
						for (int m = 1; m + 1 < clipped.Count; m++)
						{
							cut.triangles.Add(first);
							cut.triangles.Add(first + m);
							cut.triangles.Add(first + m + 1);
						}
					}
				}
			}
			return cut;
		}

		/// Sutherland-Hodgman: the part of a convex polygon on the left of the line from a to b
		private static void ClipLeft(List<Vector2d> input, Vector2d a, Vector2d b, List<Vector2d> output)
		{
			output.Clear();
			if (input.Count == 0)
			{
				return;
			}
			Vector2d edge = b - a;
			for (int k = 0; k < input.Count; k++)
			{
				Vector2d from = input[k], to = input[(k + 1) % input.Count];
				double sf = Vector2d.Cross(edge, from - a), st = Vector2d.Cross(edge, to - a);
				if (sf >= 0)
				{
					output.Add(from);
				}
				if (sf >= 0 != st >= 0)
				{
					output.Add(from + (to - from) * (sf / (sf - st)));
				}
			}
		}

		/// The fine ground shown now, as data to lay things on (read it on a worker; it doesn't change under you)
		public GroundSurface Surface()
		{
			Dictionary<int, FineData> shown = new Dictionary<int, FineData>();
			foreach (int c in shownFine)
			{
				if (fine.TryGetValue(c, out Piece piece) && piece.data != null)
				{
					shown[c] = piece.data;
				}
			}
			return new GroundSurface(this, shown);
		}

		/// One shown cell's fine ground alone, to lay a cell's things on: what lies over other cells is theirs to lay, so no
		/// cell is built again when the cells round it change
		public GroundSurface Surface(int cell)
		{
			Dictionary<int, FineData> shown = new Dictionary<int, FineData>();
			if (shownFine.Contains(cell) && fine.TryGetValue(cell, out Piece piece) && piece.data != null)
			{
				shown[cell] = piece.data;
			}
			return new GroundSurface(this, shown);
		}

		/// The fine ground of the cells shown when it was taken, and how to lay a flat thing on it so that it can never
		/// cross the ground: each piece of it over one of the ground's own small triangles, in that triangle's plane, a
		/// lift above it (straight up); cut at every edge of the ground it crosses (Majeric, 2026-10-27: "where two ground
		/// triangles meet along an edge, if a path runs through it, then there needs to also be an edge in the path that
		/// aligns with that common ground tri edge"). Parts over no fine ground are left out
		public class GroundSurface
		{
			private readonly LayoutCellGround owner;
			private readonly Dictionary<int, FineData> fine;

			public GroundSurface(LayoutCellGround owner, Dictionary<int, FineData> fine)
			{
				this.owner = owner;
				this.fine = fine;
			}

			public bool Covers(int cell) => fine.ContainsKey(cell);

			private int Cuts => owner.Cuts;

			/// What ConformTriangles makes: in the generator's unit space, each vertex with the ground's normal and the
			/// thing's own attribute where it lies
			public class Laid
			{
				public readonly List<Vector3> vertices;
				public readonly List<Vector3> normals;
				public readonly List<Vector4> attributes;
				public readonly List<int> triangles;

				public Laid()
				{
					vertices = new List<Vector3>();
					normals = new List<Vector3>();
					attributes = new List<Vector4>();
					triangles = new List<int>();
				}

				/// A copy just the size of what it holds: what was worked out in lent scratch, handed on
				public Laid(Laid from)
				{
					vertices = new List<Vector3>(from.vertices);
					normals = new List<Vector3>(from.normals);
					attributes = new List<Vector4>(from.attributes);
					triangles = new List<int>(from.triangles);
				}

				public void Clear()
				{
					vertices.Clear();
					normals.Clear();
					attributes.Clear();
					triangles.Clear();
				}
			}

			/// A lattice point of a near triangle, if its cell's fine ground is here
			private bool Point(int t, int p, int q, int r, int i, int j, out Vector3 position, out Vector3 normal)
			{
				position = normal = Vector3.zero;
				if (!fine.TryGetValue(owner.triangleCell[t], out FineData data))
				{
					return false;
				}
				if (!data.point.TryGetValue(owner.PointKey(t, p, q, r, i, j), out int n))
				{
					return false;
				}
				position = data.positions[n];
				normal = data.normals[n];
				return true;
			}

			/// The fine near triangles whose reach meets a cap of the sphere (a middle direction and its reach's cos and sin)
			private void Candidates(Vector3 foot, Vector3 middle, float cosReach, float sinReach, List<int> found)
			{
				found.Clear();
				int cell = owner.cells.CellAt(owner.surface.At(foot, owner.seedRadius));
				for (int k = -1; k < owner.cells.CornerCount(cell); k++)
				{
					int c = k < 0 ? cell : owner.cells.Neighbour(cell, k);
					if (!fine.TryGetValue(c, out FineData data))
					{
						continue;
					}
					for (int n = 0; n < data.triangles.Length; n++)
					{
						// Within reach of each other: the angle between the middles at most the two reaches together
						float cosSum = cosReach * data.cosReach[n] - sinReach * data.sinReach[n];
						if (Vector3.Dot(middle, data.middles[n]) >= cosSum)
						{
							found.Add(data.triangles[n]);
						}
					}
				}
			}

			/// Lays triangles (three directions each, with an attribute at each corner) on the fine ground, a lift above it
			/// (m). Each comes out cut into pieces that each lie over one small triangle of the ground, in its plane
			public Laid ConformTriangles(IReadOnlyList<Vector3> directions, IReadOnlyList<Vector4> attributes, float lift)
			{
				ISurface surface = owner.surface;
				// Worked out in lent scratch (GroundScratch), given back at the end; only the welded result is made new
				GroundScratch scratch = GroundScratch.Take();
				Laid laid = scratch.laid;
				laid.Clear();
				List<int> candidates = scratch.candidates;
				double liftUnit = lift / (double)owner.radius;
				int latticePoints = (Cuts + 1) * (Cuts + 2) / 2;
				Vector2d[] lattice = GroundScratch.Sized(ref scratch.flat, latticePoints);
				Vector3[] latticePositions = GroundScratch.Sized(ref scratch.flatPositions, latticePoints);
				Vector3[] latticeNormals = GroundScratch.Sized(ref scratch.flatNormals, latticePoints);
				bool[] latticeHere = GroundScratch.Sized(ref scratch.flatHere, latticePoints);
				List<Vector2d> polygon = scratch.polygon;
				List<Vector2d> clipped = scratch.clipped;
				for (int tri = 0; tri + 2 < directions.Count; tri += 3)
				{
					Vector3 da = surface.Foot(directions[tri]), db = surface.Foot(directions[tri + 1]), dc = surface.Foot(directions[tri + 2]);
					Vector3 foot = surface.Blend(da, 1, db, 1, dc, 1);
					Vector3 middle = foot.normalized;
					float reach = Mathf.Max(Vector3.Angle(middle, da), Mathf.Max(Vector3.Angle(middle, db), Vector3.Angle(middle, dc))) * Mathf.Deg2Rad * 1.01f + 1e-6f;
					Candidates(foot, middle, Mathf.Cos(reach), Mathf.Sin(reach), candidates);
					if (candidates.Count == 0)
					{
						continue;
					}
					// A flat frame about the triangle's middle: lines on the ground's triangles stay straight in it
					ISurfacePlane frame = surface.Plane(foot);
					Vector2d a = Flat(frame, da), b = Flat(frame, db), c = Flat(frame, dc);
					if (Vector2d.Cross(b - a, c - a) < 0)
					{
						(b, c) = (c, b);
					}
					Vector4 wa = attributes[tri], wb = attributes[tri + 1], wc = attributes[tri + 2];
					bool swapped = Vector2d.Cross(Flat(frame, db) - Flat(frame, da), Flat(frame, dc) - Flat(frame, da)) < 0;
					if (swapped)
					{
						(wb, wc) = (wc, wb);
					}
					double minX = System.Math.Min(a.x, System.Math.Min(b.x, c.x)), maxX = System.Math.Max(a.x, System.Math.Max(b.x, c.x));
					double minY = System.Math.Min(a.y, System.Math.Min(b.y, c.y)), maxY = System.Math.Max(a.y, System.Math.Max(b.y, c.y));
					double area = Vector2d.Cross(b - a, c - a);
					if (area <= 0)
					{
						continue;
					}

					foreach (int t in candidates)
					{
						owner.Sorted(t, out int p, out int q, out int r);
						// The near triangle's lattice in the frame
						int n = 0;
						for (int i = 0; i <= Cuts; i++)
						{
							for (int j = 0; j <= Cuts - i; j++)
							{
								latticeHere[n] = Point(t, p, q, r, i, j, out latticePositions[n], out latticeNormals[n]);
								lattice[n] = latticeHere[n] ? Flat(frame, latticePositions[n]) : default;
								n++;
							}
						}
						for (int i = 0; i < Cuts; i++)
						{
							for (int j = 0; j < Cuts - i; j++)
							{
								Small(Index(i, j), Index(i + 1, j), Index(i, j + 1));
								if (j < Cuts - i - 1)
								{
									Small(Index(i + 1, j), Index(i + 1, j + 1), Index(i, j + 1));
								}
							}
						}
					}

					// One small triangle of the ground (lattice numbers): the thing clipped to it, each corner of what is left
					// put on its plane
					void Small(int s0, int s1, int s2)
					{
						if (!latticeHere[s0] || !latticeHere[s1] || !latticeHere[s2])
						{
							return;
						}
						Vector2d g0 = lattice[s0], g1 = lattice[s1], g2 = lattice[s2];
						if (System.Math.Max(g0.x, System.Math.Max(g1.x, g2.x)) < minX || System.Math.Min(g0.x, System.Math.Min(g1.x, g2.x)) > maxX ||
						    System.Math.Max(g0.y, System.Math.Max(g1.y, g2.y)) < minY || System.Math.Min(g0.y, System.Math.Min(g1.y, g2.y)) > maxY)
						{
							return;
						}
						int i0 = s0, i1 = s1, i2 = s2;
						if (Vector2d.Cross(g1 - g0, g2 - g0) < 0)
						{
							(g1, g2) = (g2, g1);
							(i1, i2) = (i2, i1);
						}
						polygon.Clear();
						polygon.Add(a);
						polygon.Add(b);
						polygon.Add(c);
						Clip(polygon, g0, g1, clipped);
						Clip(clipped, g1, g2, polygon);
						Clip(polygon, g2, g0, clipped);
						if (clipped.Count < 3)
						{
							return;
						}
						// The small triangle's plane, facing out
						Vector3d p0 = new Vector3d(latticePositions[i0]), p1 = new Vector3d(latticePositions[i1]), p2 = new Vector3d(latticePositions[i2]);
						Vector3d normal = Vector3d.Cross(p1 - p0, p2 - p0).Normalized;
						if (Vector3d.Dot(normal, p0) < 0)
						{
							normal = normal * -1;
						}
						double groundArea = Vector2d.Cross(g1 - g0, g2 - g0);
						int first = laid.vertices.Count;
						foreach (Vector2d x in clipped)
						{
							UpLine(frame, x, out Vector3d origin, out Vector3d direction);
							double along = Vector3d.Dot(normal, p0 - origin) / Vector3d.Dot(normal, direction);
							// Lifted straight up (along the direction), not along the triangle's normal: the same height over the
							// ground at every point, and a piece leaning on its normal can't dip into the next triangle's slope
							// where the ground folds up (a channel's floor meeting its bank)
							Vector3d at = origin + direction * (along + liftUnit);
							laid.vertices.Add(at.ToVector3());
							// The ground's own normals across the small triangle, the thing's attributes across itself
							double u1 = Vector2d.Cross(g2 - g0, x - g0) / -groundArea, u2 = Vector2d.Cross(g1 - g0, x - g0) / groundArea;
							Vector3 n0 = latticeNormals[i0], n1 = latticeNormals[i1], n2 = latticeNormals[i2];
							laid.normals.Add((n0 * (float)(1 - u1 - u2) + n1 * (float)u1 + n2 * (float)u2).normalized);
							double v1 = Vector2d.Cross(c - a, x - a) / -area, v2 = Vector2d.Cross(b - a, x - a) / area;
							laid.attributes.Add(wa * (float)(1 - v1 - v2) + wb * (float)v1 + wc * (float)v2);
						}
						for (int k = 1; k + 1 < clipped.Count; k++)
						{
							Vector3 pa = laid.vertices[first], pb = laid.vertices[first + k], pc = laid.vertices[first + k + 1];
							bool outward = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), surface.Up(pa)) > 0;
							laid.triangles.Add(first);
							laid.triangles.Add(outward ? first + k : first + k + 1);
							laid.triangles.Add(outward ? first + k + 1 : first + k);
						}
					}
				}
				Laid welded = Weld(laid, scratch);
				GroundScratch.Give(scratch);
				return welded;
			}

			/// Pieces meeting along an edge each work out the points on it from their own side, a fraction of a millimetre
			/// apart in floats: hairlines the ground shows through. Points within a millionth of the radius (6 mm) of each other become one (and
			/// any triangle that collapses goes)
			private Laid Weld(Laid laid, GroundScratch scratch)
			{
				// Buckets twice the weld distance across; a point is looked for in its own and the 26 round it, so no pair
				// within the distance is missed for falling either side of a bucket's edge. A bucket's points are a chain in the
				// order they came (its first and last here, each point's next in a list), walked as a list of them was
				double distance = 6e-3 / owner.radius, bucket = 2 * distance;
				Laid welded = scratch.welded;
				welded.Clear();
				Dictionary<(long, long, long), (int first, int last)> buckets = scratch.buckets;
				buckets.Clear();
				List<int> next = scratch.next;
				next.Clear();
				int[] remap = GroundScratch.Sized(ref scratch.remap, laid.vertices.Count);
				for (int i = 0; i < laid.vertices.Count; i++)
				{
					Vector3 v = laid.vertices[i];
					long bx = (long)System.Math.Floor(v.x / bucket), by = (long)System.Math.Floor(v.y / bucket), bz = (long)System.Math.Floor(v.z / bucket);
					int at = -1;
					for (long x = bx - 1; x <= bx + 1 && at < 0; x++)
					{
						for (long y = by - 1; y <= by + 1 && at < 0; y++)
						{
							for (long z = bz - 1; z <= bz + 1 && at < 0; z++)
							{
								if (!buckets.TryGetValue((x, y, z), out (int first, int last) near))
								{
									continue;
								}
								for (int w = near.first; w >= 0; w = next[w])
								{
									if ((welded.vertices[w] - v).sqrMagnitude <= distance * distance)
									{
										at = w;
										break;
									}
								}
							}
						}
					}
					if (at < 0)
					{
						at = welded.vertices.Count;
						welded.vertices.Add(v);
						welded.normals.Add(laid.normals[i]);
						welded.attributes.Add(laid.attributes[i]);
						next.Add(-1);
						if (buckets.TryGetValue((bx, by, bz), out (int first, int last) chain))
						{
							next[chain.last] = at;
							buckets[(bx, by, bz)] = (chain.first, at);
						}
						else
						{
							buckets[(bx, by, bz)] = (at, at);
						}
					}
					remap[i] = at;
				}
				for (int t = 0; t < laid.triangles.Count; t += 3)
				{
					int a = remap[laid.triangles[t]], b = remap[laid.triangles[t + 1]], c = remap[laid.triangles[t + 2]];
					if (a != b && b != c && a != c)
					{
						welded.triangles.Add(a);
						welded.triangles.Add(b);
						welded.triangles.Add(c);
					}
				}
				return new Laid(welded);
			}

			/// A lattice point's number in the triangle's rows (i towards q, j towards r)
			private int Index(int i, int j)
			{
				return i * (Cuts + 1) - i * (i - 1) / 2 + j;
			}

			/// The point of the fine ground under (or over) a direction, and its normal; false if no fine ground is there
			public bool GroundAt(Vector3 direction, out Vector3 position, out Vector3 normal)
			{
				position = normal = Vector3.zero;
				Vector3 d = owner.surface.Foot(direction);
				List<int> candidates = new List<int>();
				Candidates(d, d.normalized, 1, 1e-6f, candidates);
				ISurfacePlane frame = owner.surface.Plane(d);
				Vector2d x = new Vector2d(0, 0);
				Vector3 foundPosition = Vector3.zero, foundNormal = Vector3.zero;
				foreach (int t in candidates)
				{
					owner.Sorted(t, out int p, out int q, out int r);
					for (int i = 0; i < Cuts; i++)
					{
						for (int j = 0; j < Cuts - i; j++)
						{
							if (Try(i, j, i + 1, j, i, j + 1) || j < Cuts - i - 1 && Try(i + 1, j, i + 1, j + 1, i, j + 1))
							{
								position = foundPosition;
								normal = foundNormal;
								return true;
							}
						}
					}

					bool Try(int ai, int aj, int bi, int bj, int ci, int cj)
					{
						if (!Point(t, p, q, r, ai, aj, out Vector3 pa, out Vector3 na) || !Point(t, p, q, r, bi, bj, out Vector3 pb, out Vector3 nb) ||
						    !Point(t, p, q, r, ci, cj, out Vector3 pc, out Vector3 nc))
						{
							return false;
						}
						Vector2d g0 = Flat(frame, pa), g1 = Flat(frame, pb), g2 = Flat(frame, pc);
						double area = Vector2d.Cross(g1 - g0, g2 - g0);
						double u1 = Vector2d.Cross(x - g0, g2 - g0) / area, u2 = Vector2d.Cross(g1 - g0, x - g0) / area;
						if (u1 < -1e-6 || u2 < -1e-6 || u1 + u2 > 1 + 1e-6)
						{
							return false;
						}
						Vector3d p0 = new Vector3d(pa);
						Vector3d plane = Vector3d.Cross(new Vector3d(pb) - p0, new Vector3d(pc) - p0).Normalized;
						UpLine(frame, x, out Vector3d origin, out Vector3d up);
						foundPosition = (origin + up * (Vector3d.Dot(plane, p0 - origin) / Vector3d.Dot(plane, up))).ToVector3();
						foundNormal = (na * (float)(1 - u1 - u2) + nb * (float)u1 + nc * (float)u2).normalized;
						return true;
					}
				}
				return false;
			}

			/// Sutherland-Hodgman: the part of a convex polygon on the left of the line from a to b
			private static void Clip(List<Vector2d> input, Vector2d a, Vector2d b, List<Vector2d> output)
			{
				output.Clear();
				if (input.Count == 0)
				{
					return;
				}
				Vector2d edge = b - a;
				for (int k = 0; k < input.Count; k++)
				{
					Vector2d from = input[k], to = input[(k + 1) % input.Count];
					double sf = Vector2d.Cross(edge, from - a), st = Vector2d.Cross(edge, to - a);
					if (sf >= 0)
					{
						output.Add(from);
					}
					if (sf >= 0 != st >= 0)
					{
						output.Add(from + (to - from) * (sf / (sf - st)));
					}
				}
			}
		}

		/// Where a point falls in a plane
		private static Vector2d Flat(ISurfacePlane plane, Vector3 point)
		{
			plane.Project(point, out double x, out double y);
			return new Vector2d(x, y);
		}

		/// The up line through a place in a plane
		private static void UpLine(ISurfacePlane plane, Vector2d place, out Vector3d origin, out Vector3d up)
		{
			plane.Line(place.x, place.y, out global::Vector3d from, out global::Vector3d way);
			origin = new Vector3d(from.x, from.y, from.z);
			up = new Vector3d(way.x, way.y, way.z);
		}

		private readonly struct Vector2d
		{
			public readonly double x, y;

			public Vector2d(double x, double y)
			{
				this.x = x;
				this.y = y;
			}

			public static Vector2d operator +(Vector2d a, Vector2d b) => new Vector2d(a.x + b.x, a.y + b.y);
			public static Vector2d operator -(Vector2d a, Vector2d b) => new Vector2d(a.x - b.x, a.y - b.y);
			public static Vector2d operator *(Vector2d a, double s) => new Vector2d(a.x * s, a.y * s);
			public static double Cross(Vector2d a, Vector2d b) => a.x * b.y - a.y * b.x;
		}

		private readonly struct Vector3d
		{
			public readonly double x, y, z;

			public Vector3d(double x, double y, double z)
			{
				this.x = x;
				this.y = y;
				this.z = z;
			}

			public Vector3d(Vector3 v) : this(v.x, v.y, v.z)
			{
			}

			public double Length => System.Math.Sqrt(x * x + y * y + z * z);
			public Vector3d Normalized => this * (1 / Length);
			public Vector3 ToVector3() => new Vector3((float)x, (float)y, (float)z);
			public static Vector3d operator +(Vector3d a, Vector3d b) => new Vector3d(a.x + b.x, a.y + b.y, a.z + b.z);
			public static Vector3d operator -(Vector3d a, Vector3d b) => new Vector3d(a.x - b.x, a.y - b.y, a.z - b.z);
			public static Vector3d operator *(Vector3d a, double s) => new Vector3d(a.x * s, a.y * s, a.z * s);
			public static double Dot(Vector3d a, Vector3d b) => a.x * b.x + a.y * b.y + a.z * b.z;
			public static Vector3d Cross(Vector3d a, Vector3d b) => new Vector3d(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
		}

		/// Anything standing on the ground a swap replaced is lifted onto the new ground if it now lies under it: a near
		/// triangle cuts a straight chord under the true ground, so where a coarse or border cell turns fine its ground
		/// can come up a metre or two under whoever stands there (an astronaut who had just arrived fell through,
		/// 2026-10-27). Inside the fine cells this never happens: the cell the player is in is already fine. Each collider's
		/// own lowest point is held against the ground under that point: measured from world-aligned bounds, which swell on
		/// a turned craft, and against the ground under its middle, which stands above a sloping craft's low end, every swap
		/// threw a resting shuttle 3.4 m up to fall again, and it never settled to park (Majeric, 2026-11-01: "it kind of
		/// teleports and drops repeatedly"). A parked ship is held in the ground's frame, so lifting it did nothing but show.
		/// Only whoever stands in a changed cell is looked at: run for everyone on every swap, about once a second while the
		/// world loads, any error in it became a hop each time (Majeric, 2026-11-01: "The check every ground swap seems like
		/// the flaw")
		private void LiftOntoNewGround(HashSet<int> changed, HashSet<int> wantFine, HashSet<int> wantBorder)
		{
			List<Rigidbody> bodies = Bodies();
			foreach (Rigidbody rigidbody in bodies)
			{
				if (!rigidbody.gameObject.activeInHierarchy || rigidbody.isKinematic)
				{
					continue;
				}
				Vector3 up = (rigidbody.position - body.Position).normalized;
				Vector3 local = body.transform.InverseTransformPoint(rigidbody.position);
				int cell = cells.CellAt(surface.At(surface.Foot(local), seedRadius));
				if (!changed.Contains(cell))
				{
					continue;
				}
				Piece piece = wantFine.Contains(cell) && fine.TryGetValue(cell, out Piece f) ? f : wantBorder.Contains(cell) && border.TryGetValue(cell, out Piece b) ? b : null;
				if (piece == null || !piece.collider)
				{
					continue;
				}
				// How far its lowest part lies under the new ground (looked for from well below it; sunk less than liftOver it is
				// left to the physics engine: something resting on the old ground meets the new within centimetres)
				const float lowestFrom = 1000;
				const float liftOver = 0.1f;
				MeshCollider ground = piece.collider.GetComponent<MeshCollider>();
				float under = 0;
				foreach (Collider part in rigidbody.GetComponentsInChildren<Collider>())
				{
					if (part.isTrigger || !part.enabled || part is MeshCollider { convex: false })
					{
						continue;
					}
					Vector3 lowest = part.ClosestPoint(rigidbody.position - up * lowestFrom);
					if (ground.Raycast(new Ray(lowest + up * 30, -up), out RaycastHit hit, 60))
					{
						under = Mathf.Max(under, Vector3.Dot(hit.point - lowest, up));
					}
				}
				if (under > liftOver && under < 10)
				{
					rigidbody.position += up * (under + 0.05f);
					rigidbody.transform.position = rigidbody.position;
				}
			}
			Physics.SyncTransforms();
		}

		/// Fine cells beyond the most kept, furthest first, go (those not shown)
		private void Forget(Vector3 at, int most)
		{
			if (fine.Count <= most)
			{
				return;
			}
			List<int> spare = new List<int>();
			foreach (int c in fine.Keys)
			{
				if (!shownFine.Contains(c) && !shownBorder.Contains(c))
				{
					spare.Add(c);
				}
			}
			spare.Sort((a, b) => Vector3.Distance(cells.Seeds[b], at).CompareTo(Vector3.Distance(cells.Seeds[a], at)));
			for (int i = 0; i < spare.Count && fine.Count > most; i++)
			{
				RefreshLog.Write("fine ground", $"fine cell {spare[i]} forgotten");
				Destroy(fine[spare[i]]);
				fine.Remove(spare[i]);
			}
		}

		/// A piece's collider on, ahead of its drawing
		private void ShowCollider(Piece piece)
		{
			EnsureCollider(piece);
			if (piece.collider)
			{
				piece.collider.SetActive(true);
			}
		}

		/// Where every shown cell collides (not by nearness), a piece made without its collider has it baked here and now:
		/// only a piece made while colliders were by nearness and shown after they stopped being so (HideOnGpu switched in
		/// play), so that the old way's hole is never cut over a cell with no collider
		private void EnsureCollider(Piece piece)
		{
			if (piece.collider || !near.FineColliders || piece.gone)
			{
				return;
			}
			if (!piece.baking)
			{
				StartBake(piece);
			}
			if (piece.baking)
			{
				FinishBake(piece);
			}
		}

		/// A piece on or off: its collider at once, its drawing dissolving from a time on the ground's clock (0: at once)
		private void Show(Piece piece, bool on, float now = 0)
		{
			if (on)
			{
				FadeIn(piece, now);
			}
			else
			{
				FadeOut(piece, now, false);
			}
			// (by nearness the colliders are Reconcile's, not the drawing's)
			if (ByNearness)
			{
				return;
			}
			if (on)
			{
				EnsureCollider(piece);
			}
			if (piece.collider)
			{
				piece.collider.SetActive(on);
			}
		}

		/// A piece gone for good: its collider at once, its drawing when it has dissolved out from a time on the ground's
		/// clock (0: at once, or as soon as it has finished going if it is on its way out)
		private void Destroy(Piece piece, float now = 0)
		{
			piece.gone = true;
			if (StandsIn(piece))
			{
				piece.retired = true;
			}
			else
			{
				DestroyCollider(piece);
			}
			FadeOut(piece, now, true);
		}

		private static void DestroyCollider(Piece piece)
		{
			// (a mesh still being baked on its job is destroyed when the job is done: StepBakes)
			if (piece.baking)
			{
				piece.gone = true;
				return;
			}
			if (piece.collider)
			{
				Object.Destroy(piece.collider);
			}
			if (piece.colliderMesh)
			{
				Object.Destroy(piece.colliderMesh);
			}
		}

		/// A piece's drawing on, dissolving in from a time (0: at once), unless it is drawn already. One on its way out
		/// comes back: drawn before it began to go and after it began to return
		private void FadeIn(Piece piece, float now)
		{
			if (!piece.render || (piece.render.activeSelf && !piece.leaving))
			{
				return;
			}
			if (now <= 0)
			{
				Settle(piece);
				piece.render.SetActive(true);
				ShowWater(piece, true, false);
				return;
			}
			piece.born = now;
			if (!piece.leaving)
			{
				piece.died = 0;
			}
			piece.leaving = false;
			piece.render.SetActive(true);
			// (its rivers dissolve in with it; one on its way out still has them, and they stay as they are)
			ShowWater(piece, true, true);
			GiveTimes(piece);
		}

		/// A fine piece's rivers on or off with its drawing
		private static void ShowWater(Piece piece, bool on, bool dissolve)
		{
			if (piece.rivers)
			{
				piece.rivers.ShowWater(piece.water, on, dissolve);
			}
		}

		/// A piece's drawing off, dissolving out from a time (0: at once), then put away, or destroyed. One already on its
		/// way out finishes as it was going
		private void FadeOut(Piece piece, float now, bool destroy)
		{
			piece.destroyWhenGone |= destroy;
			bool drawn = piece.render && piece.render.activeSelf;
			if (drawn && piece.leaving)
			{
				return;
			}
			if (!drawn || now <= 0)
			{
				Gone(piece);
				return;
			}
			piece.died = now;
			piece.leaving = true;
			// (its rivers dissolve out with it, from the same moment)
			if (piece.rivers)
			{
				piece.rivers.LeaveWater(piece.water, now);
			}
			GiveTimes(piece);
		}

		/// A piece's times given to its renderer, in a block of its own until the dissolve is done
		private void GiveTimes(Piece piece)
		{
			fadeBlock ??= new MaterialPropertyBlock();
			fadeBlock.SetVector(GroundFade.TimesId, new Vector4(piece.born, piece.died));
			piece.renderer.SetPropertyBlock(fadeBlock);
			if (!piece.fading)
			{
				piece.fading = true;
				fading.Add(piece);
			}
		}

		/// A piece whole again, or out of sight: its renderer's block off, so that it is batched with its fellows
		private void Settle(Piece piece)
		{
			if (piece.fading)
			{
				piece.fading = false;
				fading.Remove(piece);
				if (piece.renderer)
				{
					piece.renderer.SetPropertyBlock(null);
				}
			}
			piece.born = piece.died = 0;
			piece.leaving = false;
		}

		/// A piece's drawing out of sight: put away, or destroyed if it was to be
		private void Gone(Piece piece)
		{
			bool destroy = piece.destroyWhenGone;
			Settle(piece);
			// Its rivers go when its drawing has gone: put away with it, or taken down with it
			if (!destroy)
			{
				if (piece.render)
				{
					piece.render.SetActive(false);
				}
				ShowWater(piece, false, false);
				return;
			}
			if (piece.rivers)
			{
				piece.rivers.TakeDownWater(piece.cell, piece.water);
			}
			else if (piece.water)
			{
				Object.Destroy(piece.water);
			}
			piece.water = null;
			if (piece.render)
			{
				Object.Destroy(piece.render);
			}
			if (piece.renderMesh)
			{
				Object.Destroy(piece.renderMesh);
			}
		}

		/// The dissolves that have finished, looked for each frame: a piece that came in is whole, one that went is put away
		private void StepFades()
		{
			for (int i = fading.Count - 1; i >= 0; i--)
			{
				Piece piece = fading[i];
				if (!GroundFade.Done(piece.leaving ? piece.died : piece.born))
				{
					continue;
				}
				if (piece.leaving)
				{
					Gone(piece);
				}
				else
				{
					Settle(piece);
				}
			}
		}

		/// A cell's hole: its near triangles exactly (the generator's own centre test against the cell), within a
		/// rectangle about its seed that holds all their corners
		private TerrainHoles.Hole Hole(int cell)
		{
			Vector3 middle = cells.Seeds[cell].normalized;
			Vector3 east = Vector3.Cross(Vector3.up, middle);
			east = east.sqrMagnitude > 1e-8f ? east.normalized : Vector3.right;
			Vector3 north = Vector3.Cross(middle, east);
			float uMin = float.MaxValue, uMax = float.MinValue, vMin = float.MaxValue, vMax = float.MinValue;
			foreach (int t in cellTriangles[cell])
			{
				for (int k = 0; k < 3; k++)
				{
					Vector3 d = nearVertices[nearTriangles[t * 3 + k]];
					float along = Vector3.Dot(d, middle);
					float u = Vector3.Dot(d, east) / along;
					float v = Vector3.Dot(d, north) / along;
					uMin = Mathf.Min(uMin, u);
					uMax = Mathf.Max(uMax, u);
					vMin = Mathf.Min(vMin, v);
					vMax = Mathf.Max(vMax, v);
				}
			}
			const float margin = 1e-5f;
			return new TerrainHoles.Hole
			{
				centre = middle, east = east, north = north, x = new Vector2(uMin - margin, uMax + margin), y = new Vector2(vMin - margin, vMax + margin),
				Only = sum => CellOf(sum) == cell,
				CollidersOnly = Hiding,
			};
		}

		// ------------------------------------------------------------------ the fine lattice

		/// Keys for the points of the fine lattice: a near vertex is its own number; a point on a near triangle's edge is
		/// the edge's two vertices (lower first) and how many steps along from the lower; a point inside, its triangle and
		/// place
		private const long EdgeKeys = 1L << 50, InsideKeys = 1L << 56;

		private static long EdgeKey(int u, int v, int k)
		{
			return EdgeKeys | ((long)u << 25) | ((long)v << 4) | (long)k;
		}

		private static long InsideKey(int triangle, int i, int j)
		{
			return InsideKeys | ((long)triangle << 8) | ((long)i << 4) | (long)j;
		}

		/// A triangle's corners in the order of their numbers
		private void Sorted(int triangle, out int p, out int q, out int r)
		{
			int a = nearTriangles[triangle * 3], b = nearTriangles[triangle * 3 + 1], c = nearTriangles[triangle * 3 + 2];
			if (a > b)
			{
				(a, b) = (b, a);
			}
			if (b > c)
			{
				(b, c) = (c, b);
			}
			if (a > b)
			{
				(a, b) = (b, a);
			}
			p = a;
			q = b;
			r = c;
		}

		/// A lattice point of a triangle (sorted corners p, q, r; i steps towards q, j towards r): its key, and which
		/// near vertices and weights make it (one, two or three)
		private long PointKey(int triangle, int p, int q, int r, int i, int j)
		{
			int a = Cuts - i - j;
			if (i == 0 && j == 0)
			{
				return p;
			}
			if (a == 0 && j == 0)
			{
				return q;
			}
			if (a == 0 && i == 0)
			{
				return r;
			}
			if (a == 0)
			{
				return EdgeKey(q, r, j);
			}
			if (i == 0)
			{
				return EdgeKey(p, r, j);
			}
			if (j == 0)
			{
				return EdgeKey(p, q, i);
			}
			return InsideKey(triangle, i, j);
		}

		/// A lattice point's direction and shading data, made one way only for each key (an edge's from its two vertices,
		/// lower first), so whichever triangle or cell makes it, it is the same
		private void PointOf(long key, int triangle, int p, int q, int r, int i, int j, out Vector3 direction, out Vector4 shading)
		{
			if (key < EdgeKeys)
			{
				int v = (int)key;
				direction = surface.Foot(nearVertices[v]);
				shading = nearShading[v];
				return;
			}
			if (key < InsideKeys)
			{
				int u = (int)((key >> 25) & 0x1FFFFFF);
				int v = (int)((key >> 4) & 0x1FFFFF);
				int k = (int)(key & 0xF);
				direction = surface.Blend(surface.Foot(nearVertices[u]), Cuts - k, surface.Foot(nearVertices[v]), k, Vector3.zero, 0);
				shading = (nearShading[u] * (Cuts - k) + nearShading[v] * k) / Cuts;
				return;
			}
			int a = Cuts - i - j;
			direction = surface.Blend(surface.Foot(nearVertices[p]), a, surface.Foot(nearVertices[q]), i, surface.Foot(nearVertices[r]), j);
			shading = (nearShading[p] * a + nearShading[q] * i + nearShading[r] * j) / Cuts;
		}

		/// The lattice over a set of triangles: every point once (key, direction, shading), and every small triangle as
		/// three point numbers (with which near triangle it belongs to)
		private class Lattice
		{
			public readonly List<long> keys = new List<long>();
			public readonly Dictionary<long, int> index = new Dictionary<long, int>();
			public readonly List<Vector3> directions = new List<Vector3>();
			public readonly List<Vector4> shading = new List<Vector4>();
			public readonly List<int> small = new List<int>();
			public readonly List<int> smallOf = new List<int>();

			public void Clear()
			{
				keys.Clear();
				index.Clear();
				directions.Clear();
				shading.Clear();
				small.Clear();
				smallOf.Clear();
			}
		}

		/// Scratch lent to a worker building ground (docs/gc-recycling-study.md, option B): the lists, arrays and dictionaries a
		/// fine cell, a border cell or a laying on the ground is worked out in, cleared and lent again rather than made afresh
		/// each time, which was most of the garbage made while moving. The rules: whoever takes one clears what it uses before
		/// using it, reads a lent array only as far as it wrote (never its length), hands nothing lent to anyone who keeps it,
		/// and gives it back only where no worker can still be at it. One that is never given back (a making dropped part-way,
		/// an exception) is simply lost to the collector, which is safe
		private class GroundScratch
		{
			private static readonly Stack<GroundScratch> Spare = new Stack<GroundScratch>();

			/// How many are kept between uses: the workers at once are a few fine cells, the borders, and the rivers' and edges' layings
			private const int Kept = 12;

			// A fine cell (MakeFine, Ring, MakeLattice, FineMesh)
			public readonly Lattice lattice = new Lattice();
			public int[,] grid;
			public readonly HashSet<int> own = new HashSet<int>();
			public readonly HashSet<int> ringCorners = new HashSet<int>();
			public readonly List<int> all = new List<int>();
			public readonly List<int> ring = new List<int>();
			public readonly Dictionary<long, Shared> known = new Dictionary<long, Shared>();
			public Vector3[] positions;
			public double[] nx, ny, nz;
			public readonly Dictionary<int, int> meshIndex = new Dictionary<int, int>();
			public readonly List<int> order = new List<int>();
			public readonly List<int> triangles = new List<int>();
			public readonly List<int> mine = new List<int>();
			public readonly int[] corners = new int[3];
			public readonly int[] at = new int[3];
			public RenderVertex[] render;
			public readonly List<(long key, Shared point)> boundary = new List<(long key, Shared point)>();

			// A border cell (BorderArrays): the triangles across each edge as chains (an edge's last entry; each entry's triangle and the one before it)
			public readonly Dictionary<long, int> byEdge = new Dictionary<long, int>();
			public readonly List<int> edgeTriangle = new List<int>();
			public readonly List<int> edgeBefore = new List<int>();
			public readonly HashSet<int> fineTriangles = new HashSet<int>();
			public readonly HashSet<int> fineCorners = new HashSet<int>();
			public readonly List<RenderVertex> vertices = new List<RenderVertex>();
			public readonly Dictionary<long, int> index = new Dictionary<long, int>();
			public readonly List<int> loop = new List<int>();

			// A laying on the fine ground (GroundSurface.ConformTriangles, Weld)
			public readonly GroundSurface.Laid laid = new GroundSurface.Laid();
			public readonly GroundSurface.Laid welded = new GroundSurface.Laid();
			public readonly List<int> candidates = new List<int>();
			public Vector2d[] flat;
			public Vector3[] flatPositions, flatNormals;
			public bool[] flatHere;
			public readonly List<Vector2d> polygon = new List<Vector2d>(8);
			public readonly List<Vector2d> clipped = new List<Vector2d>(8);
			public readonly Dictionary<(long, long, long), (int first, int last)> buckets = new Dictionary<(long, long, long), (int first, int last)>();
			public readonly List<int> next = new List<int>();
			public int[] remap;

			public static GroundScratch Take()
			{
				lock (Spare)
				{
					if (Spare.Count > 0)
					{
						return Spare.Pop();
					}
				}
				return new GroundScratch();
			}

			public static void Give(GroundScratch scratch)
			{
				lock (Spare)
				{
					if (Spare.Count < Kept)
					{
						Spare.Push(scratch);
					}
				}
			}

			/// A lent array at least this long (grown by doubling, never shrunk). What it holds is whatever the last user left
			public static T[] Sized<T>(ref T[] array, int count)
			{
				if (array == null || array.Length < count)
				{
					int size = 64;
					while (size < count)
					{
						size *= 2;
					}
					array = new T[size];
				}
				return array;
			}
		}

		private Lattice MakeLattice(List<int> triangles, GroundScratch scratch)
		{
			Lattice lattice = scratch.lattice;
			lattice.Clear();
			if (scratch.grid == null || scratch.grid.GetLength(0) != Cuts + 1)
			{
				scratch.grid = new int[Cuts + 1, Cuts + 1];
			}
			int[,] grid = scratch.grid;
			foreach (int t in triangles)
			{
				Sorted(t, out int p, out int q, out int r);
				for (int i = 0; i <= Cuts; i++)
				{
					for (int j = 0; j <= Cuts - i; j++)
					{
						long key = PointKey(t, p, q, r, i, j);
						if (!lattice.index.TryGetValue(key, out int n))
						{
							n = lattice.keys.Count;
							lattice.index[key] = n;
							lattice.keys.Add(key);
							PointOf(key, t, p, q, r, i, j, out Vector3 direction, out Vector4 shading);
							lattice.directions.Add(direction);
							lattice.shading.Add(shading);
						}
						grid[i, j] = n;
					}
				}
				for (int i = 0; i < Cuts; i++)
				{
					for (int j = 0; j < Cuts - i; j++)
					{
						lattice.small.Add(grid[i, j]);
						lattice.small.Add(grid[i + 1, j]);
						lattice.small.Add(grid[i, j + 1]);
						lattice.smallOf.Add(t);
						if (j < Cuts - i - 1)
						{
							lattice.small.Add(grid[i + 1, j]);
							lattice.small.Add(grid[i + 1, j + 1]);
							lattice.small.Add(grid[i, j + 1]);
							lattice.smallOf.Add(t);
						}
					}
				}
			}
			return lattice;
		}

		/// A cell's triangles and those next to them (sharing a corner), from its own and its neighbours' lists
		private List<int> Ring(int cell, HashSet<int> own, GroundScratch scratch)
		{
			HashSet<int> corners = scratch.ringCorners;
			corners.Clear();
			foreach (int t in own)
			{
				corners.Add(nearTriangles[t * 3]);
				corners.Add(nearTriangles[t * 3 + 1]);
				corners.Add(nearTriangles[t * 3 + 2]);
			}
			List<int> ring = scratch.ring;
			ring.Clear();
			for (int k = 0; k < cells.CornerCount(cell); k++)
			{
				foreach (int t in cellTriangles[cells.Neighbour(cell, k)])
				{
					if (corners.Contains(nearTriangles[t * 3]) || corners.Contains(nearTriangles[t * 3 + 1]) || corners.Contains(nearTriangles[t * 3 + 2]))
					{
						ring.Add(t);
					}
				}
			}
			return ring;
		}

		// ------------------------------------------------------------------ building

		/// A render vertex as the planet's own: position, normal, tangent and the shading data in UV0
		[StructLayout(LayoutKind.Sequential)]
		private struct RenderVertex
		{
			public Vector3 position, normal;
			public Vector4 tangent, shading, crop;
		}

		private static readonly VertexAttributeDescriptor[] RenderLayout =
		{
			new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
			new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
			new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
		};

		private static readonly VertexAttributeDescriptor[] ColliderLayout = { new VertexAttributeDescriptor(VertexAttribute.Position) };

		/// What a fine cell's worker makes: the mesh's arrays, and the points it shares with its neighbours
		private class FineArrays
		{
			/// Lent (GroundScratch), with the triangles and the boundary: good until the cell's meshes are made. The first count are the cell's
			public RenderVertex[] render;
			public int count;
			public Vector3[] collider;
			public List<int> triangles;
			public Bounds bounds;
			public List<(long key, Shared point)> boundary;
			public FineData data;
		}

		/// A fine cell: its lattice and its neighbours' first ring on a worker, the heights asked of the planet's height
		/// pass (the layout's edits made on a worker), then its points, normals and meshes on a worker, the collider baked
		/// on a job, and the objects made (not shown until the swap)
		private IEnumerator MakeFine(int cell)
		{
			System.Diagnostics.Stopwatch main = new System.Diagnostics.Stopwatch();
			// The cell is worked out in lent scratch (GroundScratch): given back below only where this making ends with no worker
			// still at it. If the making is dropped part-way, so is the scratch
			GroundScratch scratch = GroundScratch.Take();
			HashSet<int> own = scratch.own;
			own.Clear();
			foreach (int t in cellTriangles[cell])
			{
				own.Add(t);
			}
			Task<(Lattice lattice, HashSet<int> mine)> laying = Task.Run(() =>
			{
				List<int> all = scratch.all;
				all.Clear();
				foreach (int t in own)
				{
					all.Add(t);
				}
				all.AddRange(Ring(cell, own, scratch));
				return (MakeLattice(all, scratch), own);
			});
			while (!laying.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (laying.IsFaulted)
			{
				Debug.LogWarning($"Layout cell ground: cell {cell} couldn't be laid out: {laying.Exception?.GetBaseException().Message}");
				GroundScratch.Give(scratch);
				yield break;
			}
			Lattice lattice = laying.Result.lattice;
			List<PadEdit> portals = LayoutGround.For(body)?.PortalsReaching(cell);

			// Heights for every point that isn't a near vertex (those are the near mesh's own)
			main.Start();
			Vector3[] directions = lattice.directions.ToArray();
			float[] heights = null;
			bool answered = false;
			host.AskHeights(directions, got =>
			{
				heights = got;
				answered = true;
			});
			main.Stop();
			while (!answered)
			{
				yield return FrameBudget.Wait;
			}
			if (heights == null)
			{
				Debug.LogWarning($"Layout cell ground: cell {cell}'s heights couldn't be read");
				GroundScratch.Give(scratch);
				yield break;
			}

			// The points a neighbour built already made: theirs, exactly (looked up on the worker: only this round's steps
			// touch the store, one after another, so nothing writes it meanwhile)
			Task<FineArrays> meshing = Task.Run(() =>
			{
				Dictionary<long, Shared> known = scratch.known;
				known.Clear();
				for (int n = 0; n < lattice.keys.Count; n++)
				{
					if (lattice.keys[n] < InsideKeys && shared.TryGetValue(lattice.keys[n], out Shared point))
					{
						known[lattice.keys[n]] = point;
					}
				}
				host.Edit(directions, heights);
				FarmPlan farm = reader != null ? FarmPlanner.Of(reader, surface, cell) : null;
				CellPlan farmPlan = null;
				if (farm != null)
				{
					lock (reader)
					{
						farmPlan = reader.Read(cell);
					}
				}
				return FineMesh(lattice, laying.Result.mine, directions, heights, known, portals, farm, farmPlan, scratch, BankFacesNear(cell));
			});
			while (!meshing.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (meshing.IsFaulted)
			{
				Debug.LogWarning($"Layout cell ground: cell {cell} couldn't be meshed: {meshing.Exception?.GetBaseException().Message}");
				GroundScratch.Give(scratch);
				yield break;
			}
			FineArrays arrays = meshing.Result;

			// The points this cell shares stored for its neighbours, on a worker
			Task storing = Task.Run(() =>
			{
				foreach ((long key, Shared point) in arrays.boundary)
				{
					shared.TryAdd(key, point);
				}
			});
			while (!storing.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (storing.IsFaulted)
			{
				Debug.LogWarning($"Layout cell ground: cell {cell}'s shared points couldn't be stored: {storing.Exception?.GetBaseException().Message}");
			}

			// (by nearness the collider is baked when something that collides is coming, not here: StartBake)
			Mesh colliderMesh = null;
			if (near.FineColliders && !ByNearness)
			{
				main.Start();
				using (MeshesMarker.Auto())
				{
					colliderMesh = MakeMesh(ColliderName(cell, true), arrays.collider, arrays.count, ColliderLayout, arrays.triangles, arrays.bounds);
				}
				JobHandle bake = new BakeJob(colliderMesh.GetInstanceID()).Schedule();
				JobHandle.ScheduleBatchedJobs();
				main.Stop();
				while (!bake.IsCompleted)
				{
					yield return FrameBudget.Wait;
				}
				bake.Complete();
			}

			main.Start();
			arrays.data.cell = cell;
			Piece piece = new Piece { cell = cell, fine = true, colliderMesh = colliderMesh, data = arrays.data };
			using (MeshesMarker.Auto())
			{
				piece.renderMesh = MakeMesh($"Cell {cell} Ground", arrays.render, arrays.count, RenderLayout, arrays.triangles, arrays.bounds);
			}
			// The meshes hold their own copies now, and the workers are done
			GroundScratch.Give(scratch);
			MakeObjects(piece, $"Cell {cell} Ground");
			PortalFloors(piece, portals);
			fine[cell] = piece;
			main.Stop();
			cellsMade++;
			cellMs += main.Elapsed.TotalMilliseconds;
			RefreshLog.Write("fine ground", $"fine cell {cell} made, {main.Elapsed.TotalMilliseconds:F1} ms on the main thread");

		}

		/// Each cell's Bank Faces (LayoutEdges.BankFaceSites), read from its plan once
		private readonly System.Collections.Concurrent.ConcurrentDictionary<int, List<LayoutEdges.BankFaceSite>> bankFaces = new System.Collections.Concurrent.ConcurrentDictionary<int, List<LayoutEdges.BankFaceSite>>();

		/// The Bank Faces built by a cell and its neighbours, whose cuts may reach into it (on a worker: the reader is locked)
		private List<LayoutEdges.BankFaceSite> BankFacesNear(int cell)
		{
			if (reader == null)
			{
				return null;
			}
			List<LayoutEdges.BankFaceSite> near = null;
			int corners = cells.CornerCount(cell);
			for (int k = -1; k < corners; k++)
			{
				int c = k < 0 ? cell : cells.Neighbour(cell, k);
				if (c < 0)
				{
					continue;
				}
				List<LayoutEdges.BankFaceSite> sites = bankFaces.GetOrAdd(c, key =>
				{
					CellPlan plan;
					lock (reader)
					{
						plan = reader.Read(key);
					}
					return plan != null ? LayoutEdges.BankFaceSites(plan) : new List<LayoutEdges.BankFaceSite>();
				});
				if (sites.Count > 0)
				{
					(near ??= new List<LayoutEdges.BankFaceSite>()).AddRange(sites);
				}
			}
			return near;
		}

		/// Whether a point lies where the ground's mesh steps down over a Bank Face's cut: left out, as a portal's step is, so the
		/// arch's mouth shows its barrel and not a slope of turf (the headwall and the coping's back cover the rest)
		private static bool InBankFaceCut(Vector3 point, List<LayoutEdges.BankFaceSite> sites)
		{
			foreach (LayoutEdges.BankFaceSite site in sites)
			{
				if (site.InCut(site.plan.ToLocal(point)))
				{
					return true;
				}
			}
			return false;
		}

		private static bool InPortalHole(Vector3 point, List<PadEdit> portals)
		{
			foreach (PadEdit portal in portals)
			{
				if (WorldTunnels.Hole(point, portal))
				{
					return true;
				}
			}
			return false;
		}

		/// A floor over each portal's hole, part of the ground that made the hole, so there is no way down it even before
		/// the cell's bore is built (in the planet's unit space, as the ground)
		private void PortalFloors(Piece piece, List<PadEdit> portals)
		{
			if (portals == null || !piece.collider)
			{
				return;
			}
			foreach (PadEdit portal in portals)
			{
				if (cells.CellAt(portal.centre) != piece.cell)
				{
					continue;
				}
				Vector3 up = portal.centre.normalized;
				GameObject floor = new GameObject("Portal Floor") { layer = piece.collider.layer };
				floor.transform.SetParent(piece.collider.transform, false);
				floor.transform.localPosition = (up * (radius + portal.height - PortalFloorDepth / 2) + portal.forward * (WorldTunnels.WallDepth + PortalFloorLength / 2)) / radius;
				floor.transform.localRotation = Quaternion.LookRotation(portal.forward, up);
				floor.AddComponent<BoxCollider>().size = new Vector3(2 * WorldTunnels.HoleHalf, PortalFloorDepth, PortalFloorLength) / radius;
			}
		}

		/// A portal's floor under the ballast, how far it runs in from the wall's back and how deep it is (m)
		private const float PortalFloorLength = 8, PortalFloorDepth = 1;

		/// A fine cell's meshes from its lattice: positions (the near vertices themselves at the corners), normals from
		/// every small triangle round each point (the neighbours' first ring included), unless a neighbour already made
		/// them; only the cell's own small triangles go in the mesh
		private FineArrays FineMesh(Lattice lattice, HashSet<int> own, Vector3[] directions, float[] heights, Dictionary<long, Shared> known, List<PadEdit> portals, FarmPlan farm, CellPlan farmPlan,
			GroundScratch scratch, List<LayoutEdges.BankFaceSite> bankFaceSites = null)
		{
			int count = lattice.keys.Count;
			Vector3[] positions = GroundScratch.Sized(ref scratch.positions, count);
			for (int n = 0; n < count; n++)
			{
				long key = lattice.keys[n];
				positions[n] = key < EdgeKeys ? nearVertices[(int)key] : known.TryGetValue(key, out Shared point) ? point.position : surface.At(directions[n], heights[n]);
			}
			// Normals in metres (double), about the first point: unit space is too fine to difference in floats
			Vector3 origin = positions[0];
			double[] nx = GroundScratch.Sized(ref scratch.nx, count), ny = GroundScratch.Sized(ref scratch.ny, count), nz = GroundScratch.Sized(ref scratch.nz, count);
			System.Array.Clear(nx, 0, count);
			System.Array.Clear(ny, 0, count);
			System.Array.Clear(nz, 0, count);
			for (int s = 0; s < lattice.smallOf.Count; s++)
			{
				int a = lattice.small[s * 3], b = lattice.small[s * 3 + 1], c = lattice.small[s * 3 + 2];
				double ax = (positions[a].x - origin.x) * (double)radius, ay = (positions[a].y - origin.y) * (double)radius, az = (positions[a].z - origin.z) * (double)radius;
				double bx = (positions[b].x - origin.x) * (double)radius - ax, by = (positions[b].y - origin.y) * (double)radius - ay, bz = (positions[b].z - origin.z) * (double)radius - az;
				double cx = (positions[c].x - origin.x) * (double)radius - ax, cy = (positions[c].y - origin.y) * (double)radius - ay, cz = (positions[c].z - origin.z) * (double)radius - az;
				double fx = by * cz - bz * cy, fy = bz * cx - bx * cz, fz = bx * cy - by * cx;
				// Facing up from the ground
				Vector3 up = surface.Up(positions[a]);
				if (fx * up.x + fy * up.y + fz * up.z < 0)
				{
					fx = -fx;
					fy = -fy;
					fz = -fz;
				}
				nx[a] += fx;
				ny[a] += fy;
				nz[a] += fz;
				nx[b] += fx;
				ny[b] += fy;
				nz[b] += fz;
				nx[c] += fx;
				ny[c] += fy;
				nz[c] += fz;
			}

			// The ground stepping up behind a railway portal's wall is left out, so the bore opens through it (WorldTunnels)
			float baseRadius = cells.Seeds[0].magnitude;

			// The cell's own points, in the mesh's order
			Dictionary<int, int> meshIndex = scratch.meshIndex;
			meshIndex.Clear();
			List<int> order = scratch.order;
			order.Clear();
			List<int> triangles = scratch.triangles;
			triangles.Clear();
			int[] corners = scratch.corners;
			int[] at = scratch.at;
			for (int s = 0; s < lattice.smallOf.Count; s++)
			{
				if (!own.Contains(lattice.smallOf[s]))
				{
					continue;
				}
				int a = lattice.small[s * 3], b = lattice.small[s * 3 + 1], c = lattice.small[s * 3 + 2];
				corners[0] = a;
				corners[1] = b;
				corners[2] = c;
				for (int k = 0; k < 3; k++)
				{
					if (!meshIndex.TryGetValue(corners[k], out at[k]))
					{
						at[k] = meshIndex[corners[k]] = order.Count;
						order.Add(corners[k]);
					}
				}
				Vector3 pa = positions[a], pb = positions[b], pc = positions[c];
				if (portals != null && InPortalHole((pa.normalized + pb.normalized + pc.normalized).normalized * baseRadius, portals))
				{
					continue;
				}
				if (bankFaceSites != null && InBankFaceCut((pa.normalized + pb.normalized + pc.normalized).normalized * baseRadius, bankFaceSites))
				{
					continue;
				}
				bool outward = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), surface.Up(pa)) > 0;
				triangles.Add(at[0]);
				triangles.Add(outward ? at[1] : at[2]);
				triangles.Add(outward ? at[2] : at[1]);
			}

			scratch.boundary.Clear();
			FineArrays arrays = new FineArrays
			{
				render = GroundScratch.Sized(ref scratch.render, order.Count), count = order.Count, collider = new Vector3[order.Count], triangles = triangles,
				boundary = scratch.boundary,
			};
			Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
			for (int m = 0; m < order.Count; m++)
			{
				int n = order[m];
				long key = lattice.keys[n];
				Vector3 normal;
				Vector4 shading = lattice.shading[n];
				if (key < InsideKeys && known.TryGetValue(key, out Shared point))
				{
					normal = point.normal;
					shading = point.shading;
				}
				else
				{
					// (uncut, the fine ground stands on the near mesh's own points, and shades as it does)
					normal = Cuts == 1 ? nearNormals[(int)key] : new Vector3((float)nx[n], (float)ny[n], (float)nz[n]).normalized;
					if (key < InsideKeys)
					{
						arrays.boundary.Add((key, new Shared { position = positions[n], normal = normal, shading = shading }));
					}
				}
				Vector3 tangent = Vector3.Cross(normal, Vector3.up);
				tangent = tangent.sqrMagnitude > 1e-8f ? tangent.normalized : Vector3.right;
				arrays.render[m] = new RenderVertex { position = positions[n], normal = normal, tangent = new Vector4(tangent.x, tangent.y, tangent.z, 1), shading = near.ShadingBeside(shading, lattice.shading[order[0]]) };
				if (farm != null)
				{
					arrays.render[m].crop = farm.TintAt(farmPlan.ToLocal(surface.At(directions[n], seedRadius)));
				}
				arrays.collider[m] = positions[n];
				min = Vector3.Min(min, positions[n]);
				max = Vector3.Max(max, positions[n]);
			}
			arrays.bounds.SetMinMax(min, max);

			// The ground as data, for laying things on it
			FineData data = new FineData { point = new Dictionary<long, int>(order.Count), positions = arrays.collider, normals = new Vector3[order.Count] };
			for (int m = 0; m < order.Count; m++)
			{
				data.point[lattice.keys[order[m]]] = m;
				data.normals[m] = arrays.render[m].normal;
			}
			List<int> mine = scratch.mine;
			mine.Clear();
			foreach (int t in own)
			{
				mine.Add(t);
			}
			data.triangles = mine.ToArray();
			data.middles = new Vector3[mine.Count];
			data.cosReach = new float[mine.Count];
			data.sinReach = new float[mine.Count];
			for (int k = 0; k < mine.Count; k++)
			{
				int t = mine[k];
				Vector3 a = surface.Foot(nearVertices[nearTriangles[t * 3]]).normalized, b = surface.Foot(nearVertices[nearTriangles[t * 3 + 1]]).normalized, c = surface.Foot(nearVertices[nearTriangles[t * 3 + 2]]).normalized;
				Vector3 middle = (a + b + c).normalized;
				float reach = Mathf.Max(Vector3.Angle(middle, a), Mathf.Max(Vector3.Angle(middle, b), Vector3.Angle(middle, c))) * Mathf.Deg2Rad * 1.01f;
				data.middles[k] = middle;
				data.cosReach[k] = Mathf.Cos(reach);
				data.sinReach[k] = Mathf.Sin(reach);
			}
			arrays.data = data;
			return arrays;
		}

		/// A border cell: the near mesh's own triangles, those with an edge on a fine cell split along it at the fine
		/// cell's own points (from what the fine cell shared) as a fan from the triangle's middle. Small: made in one step
		private BorderData BorderArrays(int cell, HashSet<int> wantFine)
		{
			// The triangles across each edge, from this cell's and its neighbours' lists, and the corners of fine triangles
			// (in lent scratch, given back at the end: an edge's triangles are a chain, its last entry here and each entry's
			// triangle and the entry before it in two lists; only whether any is fine is asked of them, so their order is nothing)
			GroundScratch scratch = GroundScratch.Take();
			Dictionary<long, int> byEdge = scratch.byEdge;
			byEdge.Clear();
			List<int> edgeTriangle = scratch.edgeTriangle, edgeBefore = scratch.edgeBefore;
			edgeTriangle.Clear();
			edgeBefore.Clear();
			HashSet<int> fineTriangles = scratch.fineTriangles;
			fineTriangles.Clear();
			HashSet<int> fineCorners = scratch.fineCorners;
			fineCorners.Clear();
			void AddEdges(int t)
			{
				for (int k = 0; k < 3; k++)
				{
					int u = nearTriangles[t * 3 + k], v = nearTriangles[t * 3 + (k + 1) % 3];
					long edge = u < v ? ((long)u << 21) | (long)v : ((long)v << 21) | (long)u;
					edgeBefore.Add(byEdge.TryGetValue(edge, out int before) ? before : -1);
					byEdge[edge] = edgeTriangle.Count;
					edgeTriangle.Add(t);
				}
			}
			foreach (int t in cellTriangles[cell])
			{
				AddEdges(t);
			}
			for (int k = 0; k < cells.CornerCount(cell); k++)
			{
				int n = cells.Neighbour(cell, k);
				bool isFine = wantFine.Contains(n);
				foreach (int t in cellTriangles[n])
				{
					AddEdges(t);
					if (isFine)
					{
						fineTriangles.Add(t);
						fineCorners.Add(nearTriangles[t * 3]);
						fineCorners.Add(nearTriangles[t * 3 + 1]);
						fineCorners.Add(nearTriangles[t * 3 + 2]);
					}
				}
			}

			List<RenderVertex> vertices = scratch.vertices;
			vertices.Clear();
			List<int> triangles = scratch.triangles;
			triangles.Clear();
			Dictionary<long, int> index = scratch.index;
			index.Clear();
			int missingPoints = 0;
			int Vertex(long key, Vector3 position, Vector3 normal, Vector4 shading)
			{
				if (key >= 0 && index.TryGetValue(key, out int at))
				{
					return at;
				}
				at = vertices.Count;
				if (key >= 0)
				{
					index[key] = at;
				}
				Vector3 tangent = Vector3.Cross(normal, Vector3.up);
				tangent = tangent.sqrMagnitude > 1e-8f ? tangent.normalized : Vector3.right;
				vertices.Add(new RenderVertex { position = position, normal = normal, tangent = new Vector4(tangent.x, tangent.y, tangent.z, 1), shading = near.ShadingBeside(shading, vertices.Count > 0 ? vertices[0].shading : shading),
					crop = new Vector4(0, 0, FarWater.BorderMark(cell), 0) });
				return at;
			}
			int Corner(int v)
			{
				// A corner a fine cell touches takes the fine cell's normal; any other the near mesh's
				if (fineCorners.Contains(v) && shared.TryGetValue(v, out Shared point))
				{
					return Vertex(v, point.position, point.normal, point.shading);
				}
				return Vertex(v, nearVertices[v], nearNormals[v], nearShading[v]);
			}
			void Triangle(int a, int b, int c)
			{
				Vector3 pa = vertices[a].position, pb = vertices[b].position, pc = vertices[c].position;
				bool outward = Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), surface.Up(pa)) > 0;
				triangles.Add(a);
				triangles.Add(outward ? b : c);
				triangles.Add(outward ? c : b);
			}

			int[] corner = scratch.corners;
			List<int> loop = scratch.loop;
			foreach (int t in cellTriangles[cell])
			{
				corner[0] = nearTriangles[t * 3];
				corner[1] = nearTriangles[t * 3 + 1];
				corner[2] = nearTriangles[t * 3 + 2];
				// Each edge's points from one corner to the next, the corner first
				loop.Clear();
				bool split = false;
				for (int k = 0; k < 3; k++)
				{
					int u = corner[k], v = corner[(k + 1) % 3];
					loop.Add(Corner(u));
					long edge = u < v ? ((long)u << 21) | (long)v : ((long)v << 21) | (long)u;
					bool onFine = false;
					for (int entry = byEdge[edge]; entry >= 0; entry = edgeBefore[entry])
					{
						int other = edgeTriangle[entry];
						onFine |= other != t && fineTriangles.Contains(other);
					}
					if (!onFine)
					{
						continue;
					}
					split = true;
					for (int s = 1; s < Cuts; s++)
					{
						// Steps along from u towards v: the key counts from the lower-numbered end
						int k2 = u < v ? s : Cuts - s;
						long key = EdgeKey(Mathf.Min(u, v), Mathf.Max(u, v), k2);
						if (shared.TryGetValue(key, out Shared point))
						{
							loop.Add(Vertex(key, point.position, point.normal, point.shading));
						}
						else
						{
							missingPoints++;
						}
					}
				}
				if (!split)
				{
					Triangle(loop[0], loop[1], loop[2]);
					continue;
				}
				// A fan from the middle, on the near triangle's own plane
				Vector3 middle = (nearVertices[corner[0]] + nearVertices[corner[1]] + nearVertices[corner[2]]) / 3;
				Vector3 middleNormal = (nearNormals[corner[0]] + nearNormals[corner[1]] + nearNormals[corner[2]]).normalized;
				Vector4 middleShading = (nearShading[corner[0]] + nearShading[corner[1]] + nearShading[corner[2]]) / 3;
				int centre = Vertex(-1, middle, middleNormal, middleShading);
				for (int k = 0; k < loop.Count; k++)
				{
					Triangle(centre, loop[k], loop[(k + 1) % loop.Count]);
				}
			}
			if (missingPoints > 0)
			{
				Debug.LogWarning($"Layout cell ground: border cell {cell} met {missingPoints} fine points not made yet");
			}

			RenderVertex[] render = vertices.ToArray();
			Vector3[] collider = new Vector3[render.Length];
			Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
			for (int i = 0; i < render.Length; i++)
			{
				collider[i] = render[i].position;
				min = Vector3.Min(min, collider[i]);
				max = Vector3.Max(max, collider[i]);
			}
			Bounds bounds = new Bounds();
			bounds.SetMinMax(min, max);
			int[] indices = triangles.ToArray();
			GroundScratch.Give(scratch);
			return new BorderData { render = render, collider = collider, indices = indices, bounds = bounds };
		}

		/// A border cell's arrays: worked out on a worker, made into meshes on the main thread
		private class BorderData
		{
			public RenderVertex[] render;
			public Vector3[] collider;
			public int[] indices;
			public Bounds bounds;
		}

		/// A border cell's meshes from its arrays, and its collider's bake started on a job: its objects are made when that is
		/// done (MakeObjects), so the collider takes a mesh already baked
		private (Piece piece, JobHandle bake) BorderMeshes(int cell, string around, BorderData arrays)
		{
			Piece piece = new Piece { cell = cell, fine = false, around = around };
			piece.renderMesh = MakeMesh($"Cell {cell} Border Ground", arrays.render, RenderLayout, arrays.indices, arrays.bounds);
			JobHandle bake = default;
			if (near.FineColliders && !ByNearness)
			{
				piece.colliderMesh = MakeMesh(ColliderName(cell, false), arrays.collider, ColliderLayout, arrays.indices, arrays.bounds);
				bake = new BakeJob(piece.colliderMesh.GetInstanceID()).Schedule();
			}
			return (piece, bake);
		}

		/// The render and collider objects under the generator (its unit space), off until the swap
		private void MakeObjects(Piece piece, string label)
		{
			int layer = near.Layer;
			piece.render = new GameObject(label) { layer = layer };
			piece.render.SetActive(false);
			piece.render.transform.SetParent(holder, false);
			piece.render.AddComponent<MeshFilter>().sharedMesh = piece.renderMesh;
			piece.renderer = piece.render.AddComponent<MeshRenderer>();
			piece.renderer.sharedMaterial = FineMaterial;
			if (piece.colliderMesh)
			{
				MakeCollider(piece);
			}
		}

		private static string ColliderName(int cell, bool isFine) => isFine ? $"Cell {cell} Ground Collider" : $"Cell {cell} Border Ground Collider";

		/// A piece's collider object from its baked mesh, off until it is wanted
		private void MakeCollider(Piece piece)
		{
			piece.collider = new GameObject(ColliderName(piece.cell, piece.fine)) { layer = near.Layer };
			piece.collider.SetActive(false);
			piece.collider.transform.SetParent(holder, false);
			piece.collider.AddComponent<MeshCollider>().sharedMesh = piece.colliderMesh;
		}

		/// A mesh from lent arrays (GroundScratch): the first so many vertices, and a list's triangles. One copy each, as below
		private static Mesh MakeMesh<T>(string meshName, T[] vertices, int vertexCount, VertexAttributeDescriptor[] layout, List<int> triangles, Bounds bounds) where T : struct
		{
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
			Mesh mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
			mesh.SetVertexBufferParams(vertexCount, layout);
			mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, quiet);
			mesh.SetIndexBufferParams(triangles.Count, IndexFormat.UInt32);
			mesh.SetIndexBufferData(triangles, 0, 0, triangles.Count, quiet);
			mesh.subMeshCount = 1;
			mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Count) { bounds = bounds, vertexCount = vertexCount }, quiet);
			mesh.bounds = bounds;
			return mesh;
		}

		/// A collider's mesh from lent lists of points and triangles
		private static Mesh MakeMesh(string meshName, List<Vector3> vertices, List<int> triangles, Bounds bounds)
		{
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
			Mesh mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
			mesh.SetVertexBufferParams(vertices.Count, ColliderLayout);
			mesh.SetVertexBufferData(vertices, 0, 0, vertices.Count, 0, quiet);
			mesh.SetIndexBufferParams(triangles.Count, IndexFormat.UInt32);
			mesh.SetIndexBufferData(triangles, 0, 0, triangles.Count, quiet);
			mesh.subMeshCount = 1;
			mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Count) { bounds = bounds, vertexCount = vertices.Count }, quiet);
			mesh.bounds = bounds;
			return mesh;
		}

		/// A mesh straight from packed arrays: one copy each, no validation or recalculation on the main thread
		private static Mesh MakeMesh<T>(string meshName, T[] vertices, VertexAttributeDescriptor[] layout, int[] triangles, Bounds bounds) where T : struct
		{
			const MeshUpdateFlags quiet = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers;
			Mesh mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
			mesh.SetVertexBufferParams(vertices.Length, layout);
			mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length, 0, quiet);
			mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt32);
			mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, quiet);
			mesh.subMeshCount = 1;
			mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Length) { bounds = bounds, vertexCount = vertices.Length }, quiet);
			mesh.bounds = bounds;
			return mesh;
		}

		/// The check that what is laid on the ground never crosses it (for a test or an eval): every vertex of the meshes
		/// under a root whose names pass a test, measured straight down to the fine ground as drawn. Laid things should
		/// all stand their lift above it (LayoutEdges' and LayoutRivers' 4 cm); none below
		public string CheckLaid(Transform root, System.Func<string, bool> which)
		{
			GroundSurface laidOn = Surface();
			Matrix4x4 toUnit = UnitToBody.inverse;
			int checkedCount = 0, below = 0, off = 0;
			float lowest = float.MaxValue, highest = float.MinValue;
			foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
			{
				if (!which(filter.name))
				{
					continue;
				}
				foreach (Vector3 v in filter.sharedMesh.vertices)
				{
					// (the meshes are in the body's frame under their holders)
					Vector3 unit = toUnit.MultiplyPoint3x4(body.transform.InverseTransformPoint(filter.transform.TransformPoint(v)));
					if (!laidOn.GroundAt(unit, out Vector3 ground, out Vector3 _))
					{
						off++;
						continue;
					}
					float over = (surface.Level(unit) - surface.Level(ground)) * radius;
					checkedCount++;
					lowest = Mathf.Min(lowest, over);
					highest = Mathf.Max(highest, over);
					below += over < 0 ? 1 : 0;
				}
			}
			return $"{checkedCount} vertices over the fine ground: {lowest:F4} to {highest:F4} m above it, {below} below it; {off} over no fine ground";
		}

		/// The check that the cells meet exactly (for a test or an eval): every vertex on the open edge of a shown fine
		/// cell's mesh must be a vertex of another shown cell's, with the same normal, to the last bit. Returns a line
		/// per fine cell and a summary
		public string CheckSeams()
		{
			List<(string name, Dictionary<Vector3, Vector3> normals)> shown = new List<(string, Dictionary<Vector3, Vector3>)>();
			List<(string name, Mesh mesh)> fineMeshes = new List<(string, Mesh)>();
			foreach (Transform t in holder)
			{
				if (!t.gameObject.activeSelf || !t.TryGetComponent(out MeshFilter filter))
				{
					continue;
				}
				Mesh mesh = filter.sharedMesh;
				Vector3[] vertices = mesh.vertices;
				Vector3[] normals = mesh.normals;
				Dictionary<Vector3, Vector3> byPosition = new Dictionary<Vector3, Vector3>();
				for (int i = 0; i < vertices.Length; i++)
				{
					byPosition[vertices[i]] = normals[i];
				}
				shown.Add((t.name, byPosition));
				if (!t.name.Contains("Border"))
				{
					fineMeshes.Add((t.name, mesh));
				}
			}
			System.Text.StringBuilder report = new System.Text.StringBuilder();
			int totalEdge = 0, totalUnmatched = 0, totalNormals = 0;
			foreach ((string name, Mesh mesh) in fineMeshes)
			{
				int[] triangles = mesh.triangles;
				Vector3[] vertices = mesh.vertices;
				Vector3[] normals = mesh.normals;
				Dictionary<long, int> uses = new Dictionary<long, int>();
				for (int i = 0; i < triangles.Length; i += 3)
				{
					for (int k = 0; k < 3; k++)
					{
						int a = triangles[i + k], b = triangles[i + (k + 1) % 3];
						long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
						uses[key] = uses.TryGetValue(key, out int n) ? n + 1 : 1;
					}
				}
				HashSet<int> edge = new HashSet<int>();
				foreach (KeyValuePair<long, int> entry in uses)
				{
					if (entry.Value == 1)
					{
						edge.Add((int)(entry.Key >> 32));
						edge.Add((int)(entry.Key & 0xFFFFFFFF));
					}
				}
				int unmatched = 0, normalsOff = 0;
				foreach (int i in edge)
				{
					bool found = false;
					bool sameNormal = false;
					foreach ((string other, Dictionary<Vector3, Vector3> byPosition) in shown)
					{
						if (other != name && byPosition.TryGetValue(vertices[i], out Vector3 normal))
						{
							found = true;
							sameNormal |= normal == normals[i];
						}
					}
					unmatched += found ? 0 : 1;
					normalsOff += found && !sameNormal ? 1 : 0;
				}
				totalEdge += edge.Count;
				totalUnmatched += unmatched;
				totalNormals += normalsOff;
				report.AppendLine($"{name}: {edge.Count} edge vertices, {unmatched} unmatched, {normalsOff} with another normal");
			}
			report.AppendLine($"{fineMeshes.Count} fine cells: {totalEdge} edge vertices, {totalUnmatched} unmatched, {totalNormals} with another normal");
			return report.ToString();
		}

		private void OnDestroy()
		{
			live.Remove(this);
			foreach (Piece piece in bakes)
			{
				piece.bake.Complete();
			}
			if (loader)
			{
				loader.Judged -= TryRound;
				loader.CancelAll(FrameBudget.Builder.Ground);
			}
			reader?.Dispose();
			Destroy(fineMaterial);
			if (body && holes.Count > 0)
			{
				TerrainHoles.RemoveRange(body, holes.Values);
			}
		}
	}
}
