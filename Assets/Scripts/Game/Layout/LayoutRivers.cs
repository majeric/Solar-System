using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GeometryNodes;
using Unity.Profiling;
using UnityEngine;

namespace Layout
{
	/// The rivers round the player on Humble Abode, built from the cell plans by the river's recipe (docs/world-plan.md,
	/// Recipes): the water a ribbon a little below the banks of the channel the ground edits carve, over a bed of dappled
	/// browns and greys, river grass grown
	/// in clumps along the banks by Kerr's seeding (thickest on the inside of bends), and rocks where a river leaves
	/// them (Majeric, 2026-10-26): gravel on the inside of bends, bigger rocks at the foot of the cut bank on the outside,
	/// boulders in the stream on steep stretches, a gravel bar below a confluence. Each stretch of a river is built by
	/// the cell its middle lies in, so neighbouring cells meet without overlapping. The grass and rocks of a cell are
	/// combined into meshes per material from templates made once from the Wild graphs.
	///
	/// A river is managed with its ground (Majeric, 2026-11-20: "Rivers should be managed at the same time that the
	/// terrain detail is managed"): the fine ground's round (LayoutCellGround.MakeFine) has each fine cell's water and
	/// beds made here as a step of its own (StartWater, BuildWater), shows them in the same swap as the cell's ground and
	/// puts them away or takes them down with it (ShowWater, TakeDownWater). The river and lake beds are laid on that
	/// cell's own triangles (cut at each of its edges, each piece in its triangle's plane a few centimetres above: never
	/// through the ground), and the grass and stones stand on the ground as drawn. Each cell lays the beds and stands the
	/// things that lie over its own ground, its neighbours' included (the water stays with the cell that owns its
	/// stretch), so it is built once however the fine cells round it change. Real water starts where the fine ground
	/// starts: the border ring and the ground beyond show the carved channel as the far ground draws it.
	///
	/// The grass, reeds and stones are not ground: each cell's are kept as entries by height, tallest first, built down
	/// to a least height (DressDownTo) and taken back above one (DressBackAbove), each dissolving in as it is made
	/// (HumbleAbode.Appear). The body's loader says how far down and when (CellLoader: OnJudged asks it for each fine
	/// cell's dressing down to the least height worth building there, and takes back what its keep rule lets go)
	public class LayoutRivers : MonoBehaviour
	{
		/// Set false to leave the rivers unbuilt
		public static bool Enabled = true;

		/// The dressing is built a step at a time by the loader, in its Rivers lane; a step named for the profiler
		private static readonly ProfilerMarker StepMarker = new ProfilerMarker("LayoutRivers.Step");

		/// The water stands this far above the channel's bed (m; the channel is cut 2 m below the banks), at points this
		/// far apart along it (m)
		public const float WaterDepth = 1.2f;
		private const float WaterStep = 2.5f;

		/// How far up its banks a river's water stands, as a share of them
		public const float WaterUpTheBanks = 0.6f;

		/// A bend this sharp (radians a metre) or sharper sorts the river's stones; a bed falling this steeply (m a metre)
		/// is a rapid
		private const float Bend = 1 / 80f, Rapid = 0.03f;

		/// Rocks this big or bigger (their scale) cast shadows; nothing smaller does
		private const float ShadowFrom = 0.6f;

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		/// The plants and stones, from the Wild graphs: river grass, reeds and two kinds of rock
		private static readonly string[] Kinds = { "Tussock", "Reeds", "Rock", "Mossy Rock" };
		private const int Tussock = 0, Reeds = 1, Rock = 2, MossyRock = 3;

		/// Variants of each, by seed
		private const int Variants = 3;

		/// The key a kind's variant's bake is filed under (Ada3DBaked)
		private static string BakeKey(int kind, int variant) => $"Wild/{Kinds[kind]} seed {variant + 1}";

		/// Every variant the rivers place, for the list of bakes (Ada3DVariants): its graph, its key and its values
		public static IEnumerable<(string graph, string key, Dictionary<string, object> inputs)> BakeVariants()
		{
			for (int kind = 0; kind < Kinds.Length; kind++)
			{
				for (int variant = 0; variant < Variants; variant++)
				{
					yield return ($"Wild/{Kinds[kind]}", BakeKey(kind, variant), new Dictionary<string, object> { ["Seed"] = variant + 1 });
				}
			}
		}

		public string Report { get; private set; } = "";

		/// The body this streams on
		public ILayoutHost host;

		private CelestialBody body;
		private WorldCells cells;

		/// The fine ground: its round has the water and beds made, and says which cells are shown
		private LayoutCellGround ground;

		/// A bed laid on the fine ground needs only enough lift not to flicker against it (m)
		private const float LaidLift = 0.04f;

		/// The lakes and ponds (WorldLakes), and each cell's share of their triangles (each built by the cell its middle
		/// lies in)
		private WorldLakes lakes;
		private string lakesPath;
		private bool lakesLoaded;

		/// The lakes being read, on a worker: every cell's water waits for it before it reads them
		private Task lakesLoading;

		/// Every lake triangle by its corners (LayoutCellGround.CornersKey), with its lake: where a river's water gives way
		/// to a lake's
		private readonly Dictionary<long, int> lakeTriangles = new Dictionary<long, int>();

		/// Off for now: cutting the water of rivers flowing into a confluence out of the river below's (ShapeWater) left
		/// gaps and steps at the first one tried (2026-10-27); until it is right, rivers meeting overlap as before
		public static bool ShapeConfluences = false;

		/// A river's water eases to a lake's surface over this much of its length before it meets it (m)
		private const float MeetLake = 25;
		private readonly Dictionary<int, List<(int lake, int triangle)>> lakeParts = new Dictionary<int, List<(int, int)>>();
		private CellPack.Reader workerReader;

		/// What each claim keeps off its ground (ClaimRules): no reed or tussock on a lane, crossing, bridge or town path
		private ClaimRules rules;
		private Material water;
		private Material bedMaterial;
		/// Each cell's holder ("Cell 12") with its water, beds and dressing under it: made in the fine ground's round, then
		/// shown, put away and taken down by the ground with the cell's own
		private readonly Dictionary<int, GameObject> built = new Dictionary<int, GameObject>();

		/// What stands by each cell's rivers and lakes, by height
		private readonly Dictionary<int, Dressing> dressings = new Dictionary<int, Dressing>();

		/// The body's loader: it judges each cell's least height and steps the dressing's building in its Rivers lane
		private CellLoader loader;

		/// Whether the dressing due now is built: the camera's own cell's and its neighbours', and what is in view by the
		/// loader's rule, nothing of it waiting or under way. The water and beds are the ground's to answer for
		/// (LayoutCellGround.Settled: they are made in its round)
		public bool Settled => !loader || loader.DueIn(FrameBudget.Builder.Rivers) == 0;

		/// For the debug readout (DebugOverlay): the cells whose dressing is being built and those asked for and waiting, and
		/// the dressings taken down with their ground while they were being built, on every body since the game loaded
		public int Building => loader ? loader.UnderWay(FrameBudget.Builder.Rivers) : 0;
		public int Waiting => loader ? loader.Waiting(FrameBudget.Builder.Rivers) : 0;
		public static int Abandoned { get; private set; }

		private int cellsMade;
		private double totalMs;
		private double slowestStepMs;
		private double cellMs;

		/// The water and beds made in the ground's rounds: how many cells', and the main thread's time they took (ms)
		private int watersMade;
		private double waterMs;

		/// What the dressing's step under way is doing, and what the slowest one was, for the report
		private string lastStep = "";
		private string slowestStep = "";

		private static readonly List<LayoutRivers> live = new List<LayoutRivers>();

		/// The rivers on a body, or null where there are none
		public static LayoutRivers For(CelestialBody body) => live.Find(rivers => rivers.body == body);

		/// Each kind's variants' meshes and materials, made once (null until made, empty if its graph failed)
		private List<(Mesh mesh, Material material, Matrix4x4 local)>[,] templates;

		/// How high each stands from its root (m), known once it is made: a thing's height is this by its scale
		private float[,] templateHeights;

		/// The Wild graphs, loaded while the game loads (the first load of each takes tens of milliseconds)
		private GeometryGraph[] graphs;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.All())
			{
				if (!host.Body.GetComponentInChildren<LayoutRivers>())
				{
					LayoutRivers made = new GameObject("Layout Rivers").AddComponent<LayoutRivers>();
					made.host = host;
					made.body = host.Body;
				}
			}
		}

		private void Start()
		{
			live.Add(this);
			transform.SetParent(body.transform, false);
			gameObject.layer = body.gameObject.layer;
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
			workerReader = new CellPack.Reader(packPath, host.Surface);
			rules = ClaimRules.Load(body.bodyName);
			lakesPath = $"{Folder}/{body.bodyName} Lakes.bytes";
			Shader shader = Shader.Find("HumbleAbode/World Water");
			if (shader)
			{
				water = new Material(shader) { name = "River Water" };
			}
			else
			{
				Debug.LogWarning("Layout rivers: no HumbleAbode/World Water shader");
			}
			// The bed: the ruins' dappled stone material (its noise texture set), with bigger, bolder circles for pebbles
			Material stone = Resources.Load<Material>("HumbleAbode/Ruins/Ruin Stone");
			if (stone)
			{
				bedMaterial = new Material(stone) { name = "River Bed" };
				bedMaterial.SetFloat("_DotSize", 0.22f);
				bedMaterial.SetFloat("_DotShade", 0.22f);
				bedMaterial.SetFloat("_DotHue", 0.03f);
				bedMaterial.SetFloat("_DotCover", 0.85f);
				bedMaterial.SetFloat("_Dapple", 0.22f);
				bedMaterial.SetFloat("_EdgeFade", 1);
			}
			else
			{
				Debug.LogWarning("Layout rivers: no Ruin Stone material for the beds");
			}
			templates = new List<(Mesh, Material, Matrix4x4)>[Kinds.Length, Variants];
			templateHeights = new float[Kinds.Length, Variants];
			graphs = new GeometryGraph[Kinds.Length];
			for (int k = 0; k < Kinds.Length; k++)
			{
				graphs[k] = WildGraph(Kinds[k]);
			}
		}

		private void Update()
		{
			if (!host.Ready || cells == null)
			{
				return;
			}
			StepLeaving();
			if (!ground)
			{
				LayoutCellGround found = LayoutCellGround.For(body);
				loader = CellLoader.For(body);
				if (!found || !loader)
				{
					return;
				}
				// (the loader makes a round of its own at every swap of the ground, so cells whose water was made since
				// its last round are asked for then)
				ground = found;
				loader.Judged += OnJudged;
				loader.Label(FrameBudget.Builder.Rivers, () => lastStep);
				OnJudged();
			}
		}

		private void WriteReport()
		{
			Report = $"{built.Count} cells' rivers built; water and beds in the ground's round: {watersMade} cells', " +
				$"{waterMs / Mathf.Max(1, watersMade):F1} ms a cell on the main thread; dressing: {Waiting} cells waiting, {cellsMade} built to, {totalMs / Mathf.Max(1, cellsMade):F1} ms a time over frames, " +
				$"the slowest step {slowestStepMs:F1} ms ({slowestStep})";
		}

		/// After each of the loader's rounds: every cell's dressing set against the loader's answers. A cell's whose ground
		/// is fine or wanted (asked ahead: the loader starts it once the ground is fine) is asked for down to the least
		/// height worth building there (class Guarantee in the camera's own cell and its neighbours, where that is all of
		/// it; the rest by when its tallest entry left enters view, the bigger on screen first). Work that threw is left
		/// until the loader takes its key again (Failed). What already stands is taken back only by the loader's keep rule (out of
		/// view for a grace), which never asks for less than is wanted: nothing comes and goes at a boundary. Whatever a
		/// dressing lacks is asked for again here, so one whose building ended early is never left
		private void OnJudged()
		{
			if (!loader || !ground || loader.Round == 0)
			{
				return;
			}
			foreach (KeyValuePair<int, Dressing> pair in dressings)
			{
				int cell = pair.Key;
				Dressing dressed = pair.Value;
				float least = ground.IsFine(cell) || loader.GroundWanted(cell) ? loader.LeastHeight(cell) : float.PositiveInfinity;
				dressed.target = least;
				bool sorted = dressed.entries != null;
				bool wanted = !float.IsPositiveInfinity(least) && (!sorted || dressed.built < dressed.entries.Count && dressed.entries[dressed.built].height >= least);
				if (wanted && loader.Failed(FrameBudget.Builder.Rivers, cell))
				{
					continue;
				}
				if (wanted)
				{
					float tallest = sorted ? dressed.entries[dressed.built].height : TallFrom;
					LoadClass rank = loader.Guaranteed(cell) ? LoadClass.Guarantee : LoadClass.View;
					float enters = loader.Enters(cell, DressingRange(tallest));
					float size = tallest / Mathf.Max(1, loader.Distance(cell)) * loader.Weight(cell);
					if (!loader.Reorder(FrameBudget.Builder.Rivers, cell, rank, enters, size))
					{
						loader.Ask(FrameBudget.Builder.Rivers, cell, rank, enters, size, () => Dress(cell), () => Tidy(cell), cell);
					}
				}
				else if (loader.Asked(FrameBudget.Builder.Rivers, cell) && !loader.Running(FrameBudget.Builder.Rivers, cell))
				{
					loader.Cancel(FrameBudget.Builder.Rivers, cell);
				}
				// (a range the keep rule lets go, as a height: the dressing's ranges are all from heights)
				float keep = loader.KeepRange(cell) / LayoutTiles.RangePerMetre;
				// (a cell put away with its ground keeps its dressing as it was, to come back whole: only a shown cell's is taken back)
				if (ground.IsFine(cell) && sorted && dressed.built > 0 && dressed.entries[dressed.built - 1].height < keep)
				{
					DressBackAbove(cell, keep);
				}
			}
		}

		/// A cell's dressing whose building was cancelled or threw: the entry part built is taken down, to be built again
		private void Tidy(int cell)
		{
			if (!dressings.TryGetValue(cell, out Dressing dressed) || dressed.entries == null)
			{
				return;
			}
			dressed.version++;
			for (int e = dressed.built; e < dressed.entries.Count; e++)
			{
				foreach (GameObject go in dressed.entries[e].objects)
				{
					if (go)
					{
						Destroy(go.GetComponent<MeshFilter>().sharedMesh);
						Destroy(go);
					}
				}
				dressed.entries[e].objects.Clear();
			}
		}

		/// A cell's dressing as the loader steps it: built down to its target, each step timed for the report
		private IEnumerator Dress(int cell)
		{
			if (!dressings.TryGetValue(cell, out Dressing dressed))
			{
				yield break;
			}
			IEnumerator building = DressDownTo(cell, dressed.target);
			double spent = 0;
			while (true)
			{
				System.Diagnostics.Stopwatch step = System.Diagnostics.Stopwatch.StartNew();
				bool more;
				using (StepMarker.Auto())
				{
					more = building.MoveNext();
				}
				double ms = step.Elapsed.TotalMilliseconds;
				spent += ms;
				if (ms > slowestStepMs)
				{
					slowestStepMs = ms;
					slowestStep = lastStep;
				}
				if (!more)
				{
					break;
				}
				yield return building.Current;
			}
			if (dressings.TryGetValue(cell, out Dressing now) && now == dressed)
			{
				cellsMade++;
				totalMs += spent;
			}
			else
			{
				Abandoned++;
			}
			WriteReport();
		}

		/// The lakes and ponds, their points moved to the planet's near mesh vertices they stand for (the height grid's
		/// corners sit metres from them at a few: the water and bed follow the ground as drawn), and each lake triangle
		/// given to the cell its middle lies in, by the same sum of corners the fine ground's cells use. On a worker: seventy
		/// thousand triangles each asking for its cell took a tenth of a second of the first round's frame. The near mesh's
		/// vertices are handed in, as only the main thread may ask for them
		private void LoadLakes(Vector3[] near)
		{
			if (!System.IO.File.Exists(lakesPath))
			{
				return;
			}
			WorldLakes read;
			try
			{
				read = WorldLakes.FromBytes(System.IO.File.ReadAllBytes(lakesPath));
			}
			catch (System.IO.InvalidDataException e)
			{
				Debug.LogWarning($"Layout rivers: the lakes can't be read ({e.Message}); find them again in the World Layout window");
				return;
			}
			try
			{
				ShareLakes(read, near);
				lakes = read;
			}
			catch (System.Exception e)
			{
				// (a fault here leaves the world without lakes' water rather than every cell's water faulting on it)
				Debug.LogWarning($"Layout rivers: the lakes couldn't be shared out among the cells ({e.Message})");
				lakeTriangles.Clear();
				lakeParts.Clear();
			}
		}

		private void ShareLakes(WorldLakes lakes, Vector3[] near)
		{
			float seedRadius = cells.Seeds[0].magnitude;
			for (int l = 0; l < lakes.Lakes.Length; l++)
			{
				Lake lake = lakes.Lakes[l];
				for (int i = 0; i < lake.points.Length; i++)
				{
					lake.points[i] = near[lake.pointCorners[i]].normalized * lake.points[i].magnitude;
				}
				for (int t = 0; t < lake.triangles.Length; t += 3)
				{
					lakeTriangles[LayoutCellGround.CornersKey(lake.pointCorners[lake.triangles[t]], lake.pointCorners[lake.triangles[t + 1]], lake.pointCorners[lake.triangles[t + 2]])] = l;
					Vector3 va = near[lake.pointCorners[lake.triangles[t]]], vb = near[lake.pointCorners[lake.triangles[t + 1]]], vc = near[lake.pointCorners[lake.triangles[t + 2]]];
					Vector3 sum = new Vector3(va.x + vb.x + vc.x, va.y + vb.y + vc.y, va.z + vb.z + vc.z);
					int c = cells.CellAt(sum.normalized * seedRadius);
					if (!lakeParts.TryGetValue(c, out List<(int, int)> parts))
					{
						lakeParts[c] = parts = new List<(int, int)>();
					}
					parts.Add((l, t));
				}
			}
		}

		/// A cell's holder once the ground's round has had its water made: null where the cell has no river, lake or
		/// dressing
		public GameObject WaterOf(int cell) => built.TryGetValue(cell, out GameObject holder) ? holder : null;

		/// The holders dissolving out with their ground: since when on the ground's clock, and their renderers
		private readonly List<(GameObject holder, float began, Renderer[] parts)> leaving = new List<(GameObject, float, Renderer[])>();
		private MaterialPropertyBlock leavingBlock;
		private static readonly int AppearId = Shader.PropertyToID("_Appear");

		/// A cell's rivers begin to go with its ground's drawing, dissolving out over the same time from the same moment
		/// on the ground's clock (GroundFade): the ground puts them away when its own drawing has gone (ShowWater)
		public void LeaveWater(GameObject holder, float began)
		{
			if (!holder || !holder.activeSelf)
			{
				return;
			}
			Stay(holder);
			// (anything still dissolving in stops there: one dissolve drives a renderer at a time)
			foreach (HumbleAbode.Appear appearing in holder.GetComponentsInChildren<HumbleAbode.Appear>())
			{
				Destroy(appearing);
			}
			leaving.Add((holder, began, holder.GetComponentsInChildren<Renderer>()));
		}

		/// A holder no longer going: whole again
		private void Stay(GameObject holder)
		{
			for (int i = leaving.Count - 1; i >= 0; i--)
			{
				if (leaving[i].holder != holder)
				{
					continue;
				}
				foreach (Renderer part in leaving[i].parts)
				{
					if (part)
					{
						part.SetPropertyBlock(null);
					}
				}
				leaving.RemoveAt(i);
			}
		}

		/// The dissolves out, moved on: a cost each frame only while a swap's ground is going (a second and a half), a
		/// property block on each renderer of the cells that left
		private void StepLeaving()
		{
			if (leaving.Count == 0)
			{
				return;
			}
			leavingBlock ??= new MaterialPropertyBlock();
			for (int i = leaving.Count - 1; i >= 0; i--)
			{
				(GameObject holder, float began, Renderer[] parts) = leaving[i];
				if (!holder)
				{
					leaving.RemoveAt(i);
					continue;
				}
				float gone = Mathf.Clamp01((GroundFade.Now - began) / Mathf.Max(0.01f, GroundFade.Seconds));
				leavingBlock.SetFloat(AppearId, 1 - Mathf.SmoothStep(0, 1, gone));
				foreach (Renderer part in parts)
				{
					if (part)
					{
						part.SetPropertyBlock(leavingBlock);
					}
				}
			}
		}

		/// A cell's rivers shown or put away with its ground (LayoutCellGround's swap). Shown as the ground dissolves in,
		/// everything under the holder dissolves in over the same time; one that was on its way out is whole again
		public void ShowWater(GameObject holder, bool on, bool dissolve)
		{
			if (!holder)
			{
				return;
			}
			Stay(holder);
			if (holder.activeSelf == on)
			{
				return;
			}
			holder.SetActive(on);
			if (on && dissolve)
			{
				foreach (Transform part in holder.transform)
				{
					HumbleAbode.Appear.On(part.gameObject, GroundFade.Seconds);
				}
			}
		}

		/// A cell's rivers taken down with its ground: the water, the beds and the dressing, their meshes with them
		public void TakeDownWater(int cell, GameObject holder)
		{
			if (built.TryGetValue(cell, out GameObject standing) && standing == holder)
			{
				built.Remove(cell);
			}
			if (dressings.TryGetValue(cell, out Dressing dressed) && dressed.holder == holder)
			{
				dressings.Remove(cell);
				if (loader)
				{
					loader.Cancel(FrameBudget.Builder.Rivers, cell);
				}
			}
			if (holder)
			{
				Stay(holder);
				foreach (MeshFilter filter in holder.GetComponentsInChildren<MeshFilter>(true))
				{
					Destroy(filter.sharedMesh);
				}
				Destroy(holder);
			}
			WriteReport();
		}

		/// What stands by a cell's rivers and lakes: each thing with its footing on the cell's fine ground (the body's
		/// frame), and its entries by height, tallest first, of which the first few stand (built). The entries are made
		/// when the things' templates are (a thing's height is its template's)
		private class Dressing
		{
			public GameObject holder;
			public List<(Thing thing, Vector3 at)> things;
			public List<Entry> entries;
			public int built;

			/// The least height it is being built down to (m): the loader's answer at its last round, read as the building
			/// goes, so it may move meanwhile
			public float target;

			/// Raised when entries are taken back, so a build under way knows to stop
			public int version;
		}

		/// One entry of a cell's dressing: the things of a band of heights, built and taken back together, as the meshes
		/// they are combined into
		private class Entry
		{
			public string name;

			/// Its tallest thing's height (m), at most TallFrom: what stands taller is drawn no further
			public float height;
			public readonly List<int> things = new List<int>();
			public readonly List<GameObject> objects = new List<GameObject>();
		}

		/// How far a thing of the dressing this tall is drawn, and so from how far it is worth building (m): its own range
		/// (LayoutTiles.RangeOf), and no further than the camera draws the layer it is on (ReachLayers.DetailReach). The
		/// one number for both
		public static float DressingRange(float height) => Mathf.Min(LayoutTiles.RangeOf(height), ReachLayers.DetailReach);

		/// The bands of height a cell's dressing is built in (m): what stands TallFrom or more is drawn to the layer's
		/// whole reach (the reeds, the tussocks, the bigger rocks), then the low things, then the gravel
		private static readonly float TallFrom = ReachLayers.DetailReach / LayoutTiles.RangePerMetre;
		private const float LowFrom = 0.15f;
		private static readonly string[] Bands = { "tall", "low", "smallest" };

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

		/// A point along a river's water: where on the base surface, its direction of flow and across (to its left), the
		/// water's and the channel's half widths, the banks' reach beyond, the bed's height (m), how sharply it bends
		/// (radians a metre, positive to the left), how steeply the bed falls (m a metre) and how far along it is (m)
		private struct Station
		{
			public Vector3 at;
			public Vector3 across;
			public float waterHalf;

			/// Where the water's edge lies to its left (along across) and right (m): waterHalf until it is fitted to the ground
			/// (Fit)
			public float left, right;
			public float channelHalf;
			public float banks;
			public float bed;

			/// Where it passes under a railway's bank (LayoutEdges.BankFaceSite): 1 on the bank, between the headwalls' outer faces,
			/// where the water runs on through the barrel at its own width; 2 just before a face, where the ground opened at the
			/// cut gives the probes nothing to find; 0 elsewhere
			public int underBank;

			/// The water's level (m): its bed and WaterDepth, or eased to a lake's surface where it meets one
			public float water;
			public float bend;
			public float fall;
			public float along;

			/// How far along its mouth at the sea, 0 upstream of it to 1 at the waterline: the water and bed thin away. The
			/// same at the head of a river left above its lake (MeetLakes), there 1 at its first point
			public float mouth;

			/// Whether this is the river's very first point
			public bool rises;
		}

		/// What stands by the river: which kind and variant, where on the base surface, turned how far (radians), and how
		/// big
		private struct Thing
		{
			public int kind;
			public int variant;
			public Vector3 at;
			public float turn;
			public float scale;
		}

		/// A cell's rivers laid out: the water's runs of stations, and the grass and stones. Pure arithmetic on its own
		/// reader, so it runs on a worker thread
		private class Prepared
		{
			/// The cell's plan, whose claims say what may stand where, and its own with its neighbours' (their lanes, paths
			/// and junctions reach over its ground)
			public CellPlan plan;
			public List<CellPlan> near;

			/// Whether no claim in this cell's or its neighbours' plans keeps this occupant off a point
			public bool Allows(ClaimRules rules, Vector3 point, Occupant who)
			{
				foreach (CellPlan one in near ?? new List<CellPlan> { plan })
				{
					if (!rules.Allows(one, point, who))
					{
						return false;
					}
				}
				return true;
			}

			public readonly List<List<Station>> runs = new List<List<Station>>();
			public readonly List<Thing> things = new List<Thing>();

			/// The riverbeds' points on the base surface, BedAcross to a station, and each run's first point and stations
			public readonly List<Vector3> bed = new List<Vector3>();
			public readonly List<(int from, int stations)> beds = new List<(int, int)>();

			/// Each run's bed's name and the seed of its colours (by the cell it comes from, so it looks the same whoever
			/// lays it)
			public readonly List<(string name, int seed)> bedLooks = new List<(string, int)>();

			/// This cell's lake triangles, each with where its bed's points start in lakeBed (each triangle cut LakeCuts
			/// times a side)
			public readonly List<(int lake, int triangle, int from)> lakeParts = new List<(int, int, int)>();
			public readonly List<Vector3> lakeBed = new List<Vector3>();

			/// Each of those lakes' surfaces (m), by number
			public readonly Dictionary<int, float> surfaces = new Dictionary<int, float>();

			/// Each run's water cut where it enters a lake (directions, and its level, place across and along in the
			/// attribute), or null where nothing was cut and the run's own ribbon stands
			public readonly List<LayoutCellGround.GroundSurface.Laid> waters = new List<LayoutCellGround.GroundSurface.Laid>();

			/// Each run's confluence (or null), and where its stations' probes of the ground start in probes (Fit)
			public readonly List<Confluence> confluences = new List<Confluence>();
			public readonly List<int> probeFrom = new List<int>();
			public readonly List<Vector3> probes = new List<Vector3>();

			/// How much of the bed is left at each of its points: 1, thinning to nothing at a river's mouth
			public readonly List<float> bedLeft = new List<float>();
		}

		/// A lake's bed follows the ground closer than the height grid's triangles (18 m) do: each is cut this many times
		/// a side
		private const int LakeCuts = 4;

		/// A lake's bed reaches this far up its shore (m above the water), thinning out into the grass; its shore grass
		/// grows from a little under the water to ShoreGrass above it
		private const float ShoreBed = 0.6f, ShoreGrass = 2f;

		/// The bank's spots apart (m), and how far a shore's spot may move from its ground point (m)
		private const float BankStep = 1.25f, ShoreStep = 1.5f;

		/// Kerr's seeding for reeds and bank grass: weak seed that fades fast, to under half the ground, so it grows in
		/// clumps with open bank between them, as the energy gardens' planting does
		private const float ClumpSeed = 0.25f, ClumpDecay = 0.45f, ClumpCover = 0.35f;

		/// A riverbed's points across, from bank to bank, and how far past the water's edge it reaches up the banks (m):
		/// over its outermost stretch either side it thins out into the grass, ragged (the shader's edge fade), so the
		/// bank isn't a hard line (Majeric, 2026-10-26: "the land to river transition is a bit severe")
		private const int BedAcross = 15;
		private const float BedBeyond = 2.5f;

		/// The bed's colours: browns and greys (Majeric, 2026-10-26: "Riverbeds should have a different dappled
		/// texture. Browns and greys"), mixed point by point and dappled by the shader
		private static readonly Color[] BedColours =
		{
			new Color(0.42f, 0.34f, 0.25f), new Color(0.35f, 0.28f, 0.21f), new Color(0.50f, 0.42f, 0.32f),
			new Color(0.47f, 0.47f, 0.45f), new Color(0.38f, 0.39f, 0.38f), new Color(0.56f, 0.55f, 0.52f),
		};

		private static Prepared Prepare(CellPack.Reader source, int cell, WorldLakes lakes, List<(int lake, int triangle)> lakeParts, LayoutCellGround ground,
			Dictionary<long, int> lakeTriangles, ClaimRules rules)
		{
			CellPlan plan = source.Read(cell);
			Prepared prepared = new Prepared { plan = plan };
			if (lakes != null && lakeParts != null)
			{
				foreach ((int l, int t) in lakeParts)
				{
					Lake lake = lakes.Lakes[l];
					prepared.surfaces[l] = lake.surface;
					prepared.lakeParts.Add((l, t, prepared.lakeBed.Count));
					Vector3 a = lake.points[lake.triangles[t]];
					Vector3 b = lake.points[lake.triangles[t + 1]];
					Vector3 c = lake.points[lake.triangles[t + 2]];
					for (int i = 0; i <= LakeCuts; i++)
					{
						for (int j = 0; j <= LakeCuts - i; j++)
						{
							prepared.lakeBed.Add((a * (LakeCuts - i - j) + b * i + c * j) / LakeCuts);
						}
					}
				}
			}
			System.Random random = new System.Random(cell * 7919 + 17);
			// (where the stream passes under a railway's bank its bed is the Bank Face's own: laid on the ground, it ran up over the
			// bank's turf from toe to toe; LayoutEdges.BankFaceSites)
			List<LayoutEdges.BankFaceSite> bankFaces = LayoutEdges.BankFaceSites(plan, false);
			// (and the neighbours' own: a stream leaving a face runs on into the next cell, whose plan may hold no piece of the railway)
			if (plan.pieces.Exists(piece => piece.kind == ClaimKind.River) && plan.neighbours != null)
			{
				foreach (int neighbour in plan.neighbours)
				{
					CellPlan next = neighbour >= 0 ? source.Read(neighbour) : null;
					if (next == null)
					{
						continue;
					}
					foreach (LayoutEdges.BankFaceSite site in LayoutEdges.BankFaceSites(next))
					{
						// (into this plan's frame, its ways across turned with it)
						Vector2 at = plan.ToLocal(next.ToWorld(site.at));
						site.side = (plan.ToLocal(next.ToWorld(site.at + site.side)) - at).normalized;
						site.across = (plan.ToLocal(next.ToWorld(site.at + site.across)) - at).normalized;
						site.at = at;
						site.plan = plan;
						bankFaces.Add(site);
					}
				}
			}
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece.kind != ClaimKind.River || piece.points.Length < 2 || piece.editHeight == null)
				{
					continue;
				}
				foreach (List<Station> run in Runs(plan, piece))
				{
					for (int i = 0; i < run.Count && bankFaces.Count > 0; i++)
					{
						Station s = run[i];
						Vector2 local = plan.ToLocal(s.at);
						s.underBank = bankFaces.Exists(f => f.OnBank(local)) ? 1 : bankFaces.Exists(f => f.Near(local, BankFaceApproach)) ? 2 : 0;
						run[i] = s;
					}
					prepared.runs.Add(run);
					// (the water itself is shaped once the ground under it is known: BuildWater, ShapeWater)
					prepared.confluences.Add(ShapeConfluences && !ReferenceEquals(ground, null) ? ConfluenceAt(plan, piece, run) : null);
					prepared.probeFrom.Add(prepared.probes.Count);
					AddProbes(run, prepared.probes);
					prepared.bedLooks.Add(($"River Bed {prepared.beds.Count + 1}", cell * 31 + prepared.beds.Count));
					prepared.beds.Add((prepared.bed.Count, run.Count));
					foreach (Station s in run)
					{
						for (int j = 0; j < BedAcross; j++)
						{
							float side = 1 - 2f * j / (BedAcross - 1);
							prepared.bed.Add(s.at + s.across * (side * (s.waterHalf + BedBeyond)));
							prepared.bedLeft.Add(Mathf.Clamp01(1 - s.mouth * (1 + Mathf.Abs(side) * MouthRound)) * (s.underBank == 1 ? 0 : 1));
						}
					}
					Grass(run, random, prepared.things, cell, plan, rules);
					Stones(run, random, prepared.things);
				}
			}
			// A gravel bar where rivers join, by the cell it lies in
			foreach (CellSpot spot in plan.spots)
			{
				if (spot.kind != ClaimKind.Confluence || !WorldStreets.Inside(plan.corners, spot.centre))
				{
					continue;
				}
				Vector3 middle = plan.ToWorld(spot.centre);
				Vector3 up = middle.normalized;
				Vector3 east = Vector3.Cross(up, Vector3.up).normalized;
				Vector3 north = Vector3.Cross(east, up);
				for (int i = 0; i < 18; i++)
				{
					float angle = Range(random, 0, Mathf.PI * 2);
					float distance = Mathf.Sqrt(Range(random, 0, 1)) * spot.radius * 0.5f;
					Vector3 at = middle + (east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * distance;
					prepared.things.Add(Stone(random, Rock, at, 0.12f, 0.32f));
				}
			}
			// A cap of rocks where a river rises (Majeric, 2026-10-28): boulders round the spring, pebbles in its mouth
			foreach (CellSpot spot in plan.spots)
			{
				if (spot.kind != ClaimKind.Spring || !WorldStreets.Inside(plan.corners, spot.centre))
				{
					continue;
				}
				Vector3 middle = plan.ToWorld(spot.centre);
				Vector3 up = middle.normalized;
				Vector3 east = Vector3.Cross(up, Vector3.up).normalized;
				Vector3 north = Vector3.Cross(east, up);
				int boulders = 6 + random.Next(4);
				float turn = Range(random, 0, Mathf.PI * 2);
				for (int i = 0; i < boulders; i++)
				{
					float angle = turn + (i + Range(random, -0.25f, 0.25f)) * Mathf.PI * 2 / boulders;
					float distance = spot.radius * Range(random, 0.35f, 0.55f);
					Vector3 at = middle + (east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * distance;
					prepared.things.Add(Stone(random, random.NextDouble() < 0.5 ? Rock : MossyRock, at, 0.6f, 1.2f));
				}
				for (int i = 0; i < 10; i++)
				{
					float angle = Range(random, 0, Mathf.PI * 2);
					float distance = Mathf.Sqrt(Range(random, 0, 1)) * spot.radius * 0.3f;
					Vector3 at = middle + (east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * distance;
					prepared.things.Add(Stone(random, Rock, at, 0.12f, 0.3f));
				}
			}
			return prepared;
		}

		/// The stretches of a river piece this cell builds (those whose middle lies in it), as runs of stations every
		/// WaterStep metres along a smooth curve through the plan's points
		private static List<List<Station>> Runs(CellPlan plan, CellPiece piece, bool owned = true)
		{
			int n = piece.points.Length;
			Vector3[] points = new Vector3[n];
			for (int i = 0; i < n; i++)
			{
				points[i] = plan.ToWorld(piece.points[i]);
			}
			// How sharply it turns at each point (radians a metre, positive to the left), eased over its neighbours
			float[] turn = new float[n];
			for (int i = 1; i < n - 1; i++)
			{
				Vector3 before = points[i] - points[i - 1];
				Vector3 after = points[i + 1] - points[i];
				float angle = Vector3.SignedAngle(before, after, points[i].normalized) * Mathf.Deg2Rad;
				turn[i] = angle / Mathf.Max(1, (before.magnitude + after.magnitude) / 2);
			}
			float[] bend = new float[n];
			for (int i = 0; i < n; i++)
			{
				bend[i] = (turn[Mathf.Max(0, i - 1)] + turn[i] * 2 + turn[Mathf.Min(n - 1, i + 1)]) / 4;
			}

			List<List<Station>> runs = new List<List<Station>>();
			List<Station> run = null;
			float along = 0;
			for (int i = 0; i < n - 1; i++)
			{
				if (owned && !WorldStreets.Inside(plan.corners, (piece.points[i] + piece.points[i + 1]) / 2))
				{
					run = null;
					continue;
				}
				if (run == null)
				{
					run = new List<Station>();
					runs.Add(run);
				}
				Vector3 p0 = points[Mathf.Max(0, i - 1)];
				Vector3 p1 = points[i];
				Vector3 p2 = points[i + 1];
				Vector3 p3 = points[Mathf.Min(n - 1, i + 2)];
				float length = Vector3.Distance(p1, p2);
				float fall = Mathf.Max(0, piece.editHeight[i] - piece.editHeight[i + 1]) / Mathf.Max(1, length);
				float mouthFrom = WorldGroundEdits.MouthShare(piece.editHalf[i], piece.widths[i]);
				float mouthTo = WorldGroundEdits.MouthShare(piece.editHalf[i + 1], piece.widths[i + 1]);
				int steps = Mathf.Max(1, Mathf.CeilToInt(length / WaterStep));
				// The segment's last point is the next one's first: added only at the run's end
				bool last = i + 1 >= n - 1 || owned && !WorldStreets.Inside(plan.corners, (piece.points[i + 1] + piece.points[Mathf.Min(n - 1, i + 2)]) / 2);
				for (int s = 0; s <= steps; s++)
				{
					if (s == steps && !last)
					{
						break;
					}
					float t = s / (float)steps;
					Vector3 at = CatmullRom(p0, p1, p2, p3, t);
					Vector3 flow = CatmullRom(p0, p1, p2, p3, Mathf.Min(1, t + 0.01f)) - CatmullRom(p0, p1, p2, p3, Mathf.Max(0, t - 0.01f));
					Vector3 up = at.normalized;
					Vector3 across = Vector3.Cross(up, flow).normalized;
					float channel = Mathf.Lerp(piece.editHalf[i], piece.editHalf[i + 1], t);
					float banks = Mathf.Lerp(piece.editSides[i], piece.editSides[i + 1], t);
					// The water reaches into the banks until they rise past it, and no further
					float waterHalf = channel + banks * WaterUpTheBanks + 0.3f;
					run.Add(new Station
					{
						at = at, across = across, channelHalf = channel, banks = banks, waterHalf = waterHalf, left = waterHalf, right = waterHalf,
						bed = Mathf.Lerp(piece.editHeight[i], piece.editHeight[i + 1], t),
						water = Mathf.Lerp(piece.editHeight[i], piece.editHeight[i + 1], t) + WaterDepth,
						bend = Mathf.Lerp(bend[i], bend[i + 1], t), fall = fall, along = along + length * t, mouth = Mathf.Lerp(mouthFrom, mouthTo, t),
						rises = piece.firstPoint + i == 0 && s == 0,
					});
				}
				along += length;
			}
			runs.RemoveAll(r => r.Count < 2);
			return runs;
		}

		/// Where a river flowing in meets the river below a confluence: the river below's level where it starts, and the
		/// water a run must leave out (the river below's first stretch, and the other rivers flowing in that are wider, at
		/// their last), each as four corners on the base surface
		private class Confluence
		{
			public Vector3 at;
			public float level;
			public readonly List<Vector3[]> taken = new List<Vector3[]>();
		}

		/// The confluence a run flows into, if its piece ends at one in the plan and the run reaches that end
		private static Confluence ConfluenceAt(CellPlan plan, CellPiece piece, List<Station> run)
		{
			Vector2 end = piece.points[piece.points.Length - 1];
			foreach (CellSpot spot in plan.spots)
			{
				if (spot.kind != ClaimKind.Confluence || (spot.centre - end).magnitude > 2)
				{
					continue;
				}
				Vector3 at = plan.ToWorld(spot.centre);
				if (Vector3.Distance(run[run.Count - 1].at, at) > 3)
				{
					return null;
				}
				Confluence confluence = new Confluence { at = at, level = float.NaN };
				float width = piece.widths[piece.widths.Length - 1];
				int me = plan.pieces.IndexOf(piece);
				for (int k = 0; k < plan.pieces.Count; k++)
				{
					CellPiece other = plan.pieces[k];
					if (k == me || other.kind != ClaimKind.River || other.points.Length < 2 || other.editHeight == null)
					{
						continue;
					}
					bool below = (other.points[0] - spot.centre).magnitude <= 2;
					bool alsoIn = (other.points[other.points.Length - 1] - spot.centre).magnitude <= 2;
					float otherWidth = alsoIn ? other.widths[other.widths.Length - 1] : 0;
					// The river below always keeps its water; of two flowing in, the wider (or, as wide, the first listed)
					if (!below && !(alsoIn && (otherWidth > width || otherWidth == width && k < me)))
					{
						continue;
					}
					List<List<Station>> whole = Runs(plan, other, false);
					if (whole.Count == 0)
					{
						continue;
					}
					List<Station> stations = whole[0];
					if (below)
					{
						confluence.level = stations[0].water;
					}
					// Its stretch near the confluence, each quad between two stations
					float reach = (stations[0].waterHalf + run[run.Count - 1].waterHalf) * 2 + 10;
					for (int i = 0; i + 1 < stations.Count; i++)
					{
						Station a = stations[i], b = stations[i + 1];
						if (Vector3.Distance(a.at, at) > reach && Vector3.Distance(b.at, at) > reach)
						{
							continue;
						}
						confluence.taken.Add(new[]
						{
							a.at + a.across * a.waterHalf, a.at - a.across * a.waterHalf, b.at - b.across * b.waterHalf, b.at + b.across * b.waterHalf,
						});
					}
				}
				return confluence;
			}
			return null;
		}

		/// A river's water shaped where it meets other water: a lake (MeetLakes, below) and a confluence (eased to the
		/// river below's level over its last MeetLake metres, then the water of the river below and of wider rivers
		/// flowing in cut out of it: each convex piece taken from each convex piece exactly, so the waters meet edge to
		/// edge). Null when the run's own ribbon stands as it is
		private static LayoutCellGround.GroundSurface.Laid ShapeWater(List<Station> run, LayoutCellGround ground, WorldLakes lakes, Dictionary<long, int> lakeTriangles,
			Confluence confluence, float[] heights, int probesFrom)
		{
			bool startLake = false;
			if (lakes != null && ground.Indexed)
			{
				startLake = MeetLakes(run, ground, lakes, lakeTriangles);
			}
			Fit(run, heights, probesFrom, lakes);
			bool joins = confluence != null && confluence.taken.Count > 0;
			if (joins && !float.IsNaN(confluence.level))
			{
				float length = run[run.Count - 1].along - run[0].along;
				for (int i = 0; i < run.Count; i++)
				{
					Station s = run[i];
					float toEnd = run[run.Count - 1].along - s.along;
					s.water = Mathf.Lerp(confluence.level, s.water, Mathf.Clamp01(toEnd / Mathf.Min(MeetLake, length)));
					run[i] = s;
				}
			}
			if (!startLake && !joins || run.Count < 2)
			{
				return null;
			}
			// The ribbon as triangles, three points across; each point's level, place across (0 to 1) and along (m / 4)
			List<Vector3> triangles = new List<Vector3>();
			List<Vector4> attributes = new List<Vector4>();
			void Point(int i, int j)
			{
				Station s = run[i];
				triangles.Add(s.at + s.across * (j == 0 ? s.left : j == 2 ? -s.right : 0));
				attributes.Add(new Vector4(s.water, j * 0.5f, s.along / 4, s.mouth));
			}
			for (int i = 0; i < run.Count - 1; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					Point(i, j);
					Point(i, j + 1);
					Point(i + 1, j);
					Point(i, j + 1);
					Point(i + 1, j + 1);
					Point(i + 1, j);
				}
			}
			if (joins)
			{
				Subtract(triangles, attributes, confluence);
			}
			if (startLake)
			{
				return ground.ClipByNearTriangles(triangles, attributes, t => !lakeTriangles.ContainsKey(ground.TriangleKey(t)));
			}
			LayoutCellGround.GroundSurface.Laid laid = new LayoutCellGround.GroundSurface.Laid();
			for (int i = 0; i < triangles.Count; i++)
			{
				laid.vertices.Add(triangles[i].normalized);
				laid.normals.Add(Vector3.zero);
				laid.attributes.Add(attributes[i]);
				laid.triangles.Add(i);
			}
			return laid;
		}

		/// Set false to lay the water to the river's own width and level again, whatever the ground beside it does (for
		/// comparing)
		public static bool FitToGround = true;

		/// Each station probes the ground this many points either side of its middle, out to the channel's banks' top
		private const int ProbeSide = 10;

		/// How far before a Bank Face's outer face a station is taken as the face's approach (m): the apron's reach and a probe's
		/// sideways reach into the ground opened at the cut
		private const float BankFaceApproach = 6;

		/// How far under the ground the water's edge lies (m): the fine ground's 2 m triangles cut the corner where a bank
		/// meets the field by up to about this, and a water edge laid exactly on the ground showed a sliver of sky under it
		private const float EdgeCover = 0.25f;

		/// The least water a station keeps over its bed when its level comes down (m)
		private const float LeastDepth = 0.2f;

		/// How far either side of its middle a station's probes reach (m): the channel and its banks, the river's own ground
		private static float ProbeReach(Station s) => s.channelHalf + s.banks;

		/// Each station's probes, from its right bank's top to its left's, on the base surface
		private static void AddProbes(List<Station> run, List<Vector3> probes)
		{
			foreach (Station s in run)
			{
				float reach = ProbeReach(s);
				for (int k = -ProbeSide; k <= ProbeSide; k++)
				{
					probes.Add(s.at + s.across * (reach * k / ProbeSide));
				}
			}
		}

		/// The water fitted to the ground as it really is once every edit is made, the ways' seats included (Majeric,
		/// 2026-11-12: "Rivers need to be manifold with their beds"): its edge either side where the ground has risen EdgeCover
		/// over it, so the bank closes over the water's edge all the way along. Where a side's ground never rises that far
		/// within the river's own banks (a way's seat or a railway's bank cut lower, the valley falling away across), the
		/// water comes down instead, to EdgeCover under that side's top, and never spills over what lies beside the river.
		/// A station raised to a lake or opening into the sea keeps its level (the other water sets it)
		private static void Fit(List<Station> run, float[] heights, int from, WorldLakes lakes)
		{
			if (!FitToGround || heights == null)
			{
				return;
			}
			int across = ProbeSide * 2 + 1;
			for (int i = 0; i < run.Count; i++)
			{
				Station s = run[i];
				int middle = from + i * across + ProbeSide;
				if (middle + ProbeSide >= heights.Length)
				{
					return;
				}
				// (under a railway's bank the water runs on through the Bank Face's barrel at its own width and level, the bank's
				// ground over it; it was narrowed to nothing there, and the ribbon tapered to a point in the arch's mouth)
				if (s.underBank == 1)
				{
					s.left = s.right = s.waterHalf;
					run[i] = s;
					continue;
				}
				float reach = ProbeReach(s);
				float level = s.water;
				float left = Edge(heights, middle, 1, level, reach);
				float right = Edge(heights, middle, -1, level, reach);
				bool keep = s.mouth > 0 || s.water > s.bed + WaterDepth + 0.01f || HeldByLake(s, lakes);
				if (!keep && (float.IsNaN(left) || float.IsNaN(right)))
				{
					float top = float.PositiveInfinity;
					for (int sign = -1; sign <= 1; sign += 2)
					{
						if (float.IsNaN(sign > 0 ? left : right))
						{
							float highest = float.NegativeInfinity;
							for (int k = 1; k <= ProbeSide; k++)
							{
								highest = Mathf.Max(highest, heights[middle + sign * k]);
							}
							top = Mathf.Min(top, highest);
						}
					}
					level = Mathf.Max(Mathf.Min(level, top - EdgeCover), s.bed + LeastDepth);
					left = Edge(heights, middle, 1, level, reach);
					right = Edge(heights, middle, -1, level, reach);
				}
				s.water = level;
				// (before a Bank Face a side that found no rise found the ground opened at the cut, not a falling valley: the water keeps
				// to its own width there rather than spreading over the gravel to the probes' reach)
				float none = s.underBank == 2 ? s.waterHalf : reach;
				s.left = float.IsNaN(left) ? none : left;
				s.right = float.IsNaN(right) ? none : right;
				run[i] = s;
			}
		}

		/// Whether a lake's water sets a station's level: a lake within reach whose surface stands as high as the water (its bed
		/// was held up to it, WorldGroundEdits.MeetLakes), so the two waters meet at one level
		private static bool HeldByLake(Station s, WorldLakes lakes)
		{
			if (lakes == null)
			{
				return false;
			}
			float surface = lakes.SurfaceAt(s.at, LakeHolds);
			return !float.IsNaN(surface) && surface >= s.water - 0.05f;
		}

		/// How near a lake a station must be for its level to be the lake's (m: as near as a river's end is at a lake,
		/// WorldGroundEdits.LakeReach, and the eased stretch past it)
		private const float LakeHolds = 22 + MeetLake;

		/// How far out from a station's middle, one way, the ground first stands EdgeCover over the water (m), between the
		/// probes either side of it; NaN if it never does within reach
		private static float Edge(float[] heights, int middle, int sign, float level, float reach)
		{
			float wanted = level + EdgeCover;
			float step = reach / ProbeSide;
			if (heights[middle] >= wanted)
			{
				return 0;
			}
			for (int k = 1; k <= ProbeSide; k++)
			{
				float h = heights[middle + sign * k];
				if (h >= wanted)
				{
					float before = heights[middle + sign * (k - 1)];
					return step * (k - 1 + (wanted - before) / Mathf.Max(1e-4f, h - before));
				}
			}
			return float.NaN;
		}

		/// One cross-section of a river's water as the builder lays it, for checks (RiverSeamCheck): its middle and across
		/// (to its left) on the base surface, its edges either side (m), its level, bed, channel's half width and banks (m),
		/// how far into a mouth it is and whether it is the river's first
		public struct WaterSection
		{
			public Vector3 at, across;
			public float left, right, level, bed, channelHalf, banks, mouth;
			public bool rises, held;
		}

		/// A plan's rivers' runs (those whose middles lie in the cell) as the builder lays their water, fitted to the ground
		/// edited asks for at points on the base surface (null: not fitted). The lakes' and confluences' shaping is left out:
		/// it needs the fine ground
		public static List<WaterSection[]> Sections(CellPlan plan, System.Func<Vector3[], float[]> edited, WorldLakes lakes = null)
		{
			List<WaterSection[]> found = new List<WaterSection[]>();
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece.kind != ClaimKind.River || piece.points.Length < 2 || piece.editHeight == null)
				{
					continue;
				}
				foreach (List<Station> run in Runs(plan, piece))
				{
					if (edited != null)
					{
						List<Vector3> probes = new List<Vector3>();
						AddProbes(run, probes);
						Fit(run, edited(probes.ToArray()), 0, lakes);
					}
					WaterSection[] sections = new WaterSection[run.Count];
					for (int i = 0; i < run.Count; i++)
					{
						Station s = run[i];
						sections[i] = new WaterSection
						{
							at = s.at, across = s.across, left = s.left, right = s.right, level = s.water, bed = s.bed, channelHalf = s.channelHalf, banks = s.banks, mouth = s.mouth,
							rises = s.rises, held = HeldByLake(s, lakes),
						};
					}
					found.Add(sections);
				}
			}
			return found;
		}

		/// Takes the confluence's other water out of triangles (in place): each triangle and each quad convex, A minus B is
		/// the parts of A outside each of B's edges in turn (and inside the ones before), so the pieces are convex too and
		/// end exactly on B's edges. Worked in a gnomonic frame about the confluence, in doubles; the attributes carried
		/// across each original triangle
		private static void Subtract(List<Vector3> triangles, List<Vector4> attributes, Confluence confluence)
		{
			Vector3 middle = confluence.at.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, middle);
			east = east.sqrMagnitude > 1e-8f ? east.normalized : Vector3.right;
			Vector3 north = Vector3.Cross(middle, east);
			(double x, double y) Project(Vector3 p)
			{
				double along = Vector3.Dot(p, middle);
				return (Vector3.Dot(p, east) / along, Vector3.Dot(p, north) / along);
			}
			Vector3 Unproject((double x, double y) q, float radius)
			{
				return (middle + east * (float)q.x + north * (float)q.y).normalized * radius;
			}
			double Cross((double x, double y) a, (double x, double y) b) => a.x * b.y - a.y * b.x;
			(double x, double y) Minus((double x, double y) a, (double x, double y) b) => (a.x - b.x, a.y - b.y);

			// The quads, counter-clockwise
			List<(double x, double y)[]> quads = new List<(double x, double y)[]>();
			foreach (Vector3[] quad in confluence.taken)
			{
				(double x, double y)[] q = { Project(quad[0]), Project(quad[1]), Project(quad[2]), Project(quad[3]) };
				if (Cross(Minus(q[1], q[0]), Minus(q[2], q[0])) < 0)
				{
					System.Array.Reverse(q);
				}
				quads.Add(q);
			}
			float radius = triangles.Count > 0 ? triangles[0].magnitude : 1;
			List<Vector3> outTriangles = new List<Vector3>();
			List<Vector4> outAttributes = new List<Vector4>();
			for (int t = 0; t + 2 < triangles.Count; t += 3)
			{
				(double x, double y) a = Project(triangles[t]), b = Project(triangles[t + 1]), c = Project(triangles[t + 2]);
				Vector4 wa = attributes[t], wb = attributes[t + 1], wc = attributes[t + 2];
				if (Cross(Minus(b, a), Minus(c, a)) < 0)
				{
					(b, c) = (c, b);
					(wb, wc) = (wc, wb);
				}
				double area = Cross(Minus(b, a), Minus(c, a));
				if (area <= 0)
				{
					continue;
				}
				List<List<(double x, double y)>> pieces = new List<List<(double x, double y)>> { new List<(double x, double y)> { a, b, c } };
				foreach ((double x, double y)[] q in quads)
				{
					List<List<(double x, double y)>> next = new List<List<(double x, double y)>>();
					foreach (List<(double x, double y)> piece in pieces)
					{
						List<(double x, double y)> remaining = piece;
						for (int e = 0; e < 4 && remaining.Count >= 3; e++)
						{
							(double x, double y) from = q[e], to = q[(e + 1) % 4];
							List<(double x, double y)> outside = Half(remaining, to, from);
							if (outside.Count >= 3)
							{
								next.Add(outside);
							}
							remaining = Half(remaining, from, to);
						}
					}
					pieces = next;
				}
				foreach (List<(double x, double y)> piece in pieces)
				{
					for (int k = 1; k + 1 < piece.Count; k++)
					{
						foreach ((double x, double y) p in new[] { piece[0], piece[k], piece[k + 1] })
						{
							outTriangles.Add(Unproject(p, radius));
							double v1 = Cross(Minus(p, a), Minus(c, a)) / area, v2 = Cross(Minus(b, a), Minus(p, a)) / area;
							outAttributes.Add(wa * (float)(1 - v1 - v2) + wb * (float)v1 + wc * (float)v2);
						}
					}
				}
			}
			triangles.Clear();
			triangles.AddRange(outTriangles);
			attributes.Clear();
			attributes.AddRange(outAttributes);

			// The part of a convex polygon on the left of the line from a to b
			List<(double x, double y)> Half(List<(double x, double y)> input, (double x, double y) a, (double x, double y) b)
			{
				List<(double x, double y)> output = new List<(double x, double y)>();
				(double x, double y) edge = Minus(b, a);
				for (int k = 0; k < input.Count; k++)
				{
					(double x, double y) from = input[k], to = input[(k + 1) % input.Count];
					double sf = Cross(edge, Minus(from, a)), st = Cross(edge, Minus(to, a));
					if (sf >= 0)
					{
						output.Add(from);
					}
					if (sf >= 0 != st >= 0)
					{
						double f = sf / (sf - st);
						output.Add((from.x + (to.x - from.x) * f, from.y + (to.y - from.y) * f));
					}
				}
				return output;
			}
		}

		/// Where a river meets a lake, the two waters meet by numbers. Flowing in, a river becomes lake where its level comes
		/// down to the lake's surface: its ribbon ends there, its last cross-section at exactly the surface (cut between the
		/// two stations either side); the lake's own water carries on from it. Flowing out, the channel through the lake's
		/// ring of shore triangles lies under the surface and the lake's water fills it: the ribbon is cut along the
		/// planet's near triangles' edges where the lake's triangles end, its level eased from the surface over its first
		/// MeetLake metres, so it starts exactly where the lake's water stops, at the same level. Null when no ribbon needs
		/// cutting (the run's own, perhaps shortened, is drawn). True when the run starts in a lake (its ribbon then cut
		/// along the near triangles by ShapeWater)
		private static bool MeetLakes(List<Station> run, LayoutCellGround ground, WorldLakes lakes, Dictionary<long, int> lakeTriangles)
		{
			int LakeAt(Vector3 direction)
			{
				int t = ground.NearTriangleAt(direction);
				return t >= 0 && lakeTriangles.TryGetValue(ground.TriangleKey(t), out int lake) ? lake : -1;
			}
			int endLake = LakeAt(run[run.Count - 1].at);
			int startLake = LakeAt(run[0].at);
			if (endLake >= 0)
			{
				// The water never stands under the lake it runs into, and the ribbon goes on until it is over the lake's
				// triangles, where the lake's own water takes over
				float surface = lakes.Lakes[endLake].surface;
				for (int i = 0; i < run.Count; i++)
				{
					Station s = run[i];
					s.water = Mathf.Max(s.water, surface);
					run[i] = s;
				}
			}
			if (startLake < 0 || run.Count < 2)
			{
				return endLake >= 0;
			}
			float length = run[run.Count - 1].along - run[0].along;
			// A lake let down by a railway (WorldLakesBaker.LetDown) lies under its old outlet: eased up from the lake, the
			// water stayed under the ground for most of MeetLake, over a dry bed. The river starts where it stands instead,
			// thinning in from nothing at its head
			if (run[0].water - lakes.Lakes[startLake].surface > OutletDrop)
			{
				for (int i = 0; run[0].rises && i < run.Count; i++)
				{
					Station s = run[i];
					s.mouth = Mathf.Max(s.mouth, 1 - (s.along - run[0].along) / HeadFade);
					run[i] = s;
				}
				return endLake >= 0;
			}
			for (int i = 0; i < run.Count; i++)
			{
				Station s = run[i];
				float fromStart = s.along - run[0].along;
				s.water = Mathf.Lerp(lakes.Lakes[startLake].surface, s.water, Mathf.Clamp01(fromStart / Mathf.Min(MeetLake, length)));
				run[i] = s;
			}
			return true;
		}

		/// How far a river's start may stand over its lake and still flow from it (m), and how far a river left above its lake
		/// takes to thin in (m)
		private const float OutletDrop = 0.5f, HeadFade = 6;

		private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
		{
			float t2 = t * t;
			float t3 = t2 * t;
			return 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
		}

		/// River grass along both banks, grown by Kerr's seeding over spots every metre and a quarter, each moved up to a step
		/// by chance so no rows show (Majeric, 2026-11-03: "distributed uniformly in rows. It should be using the seeding
		/// model"): a few plants to start, each seeding those near it, weakly, so it gathers in clumps with open bank between them. The band it may grow in starts up the bank, reaches
		/// further out on the inside of a bend and starts higher on the outside, where the bank is cut steep; reeds by
		/// the water, tussocks further up
		private static void Grass(List<Station> run, System.Random random, List<Thing> things, int cell, CellPlan plan, ClaimRules rules)
		{
			// Each bank grown on its own, so both have their clumps
			Bank(run, 1, random, things, cell * 2, plan, rules);
			Bank(run, -1, random, things, cell * 2 + 1, plan, rules);
		}

		/// (a spot can grow only where no claim covering it keeps bank plants off: ClaimRules)
		private static void Bank(List<Station> run, float side, System.Random random, List<Thing> things, int seed, CellPlan plan, ClaimRules rules)
		{
			List<Vector3> spots = new List<Vector3>();
			List<bool> canGrow = new List<bool>();
			List<float> fromWater = new List<float>();
			float length = run[run.Count - 1].along - run[0].along;
			for (int i = 0; i < run.Count; i++)
			{
				Station s = run[i];
				if (s.mouth > MouthBare)
				{
					continue;
				}
				bool inside = s.bend * side > Bend;
				bool outside = s.bend * side < -Bend;
				float from = s.channelHalf + s.banks * (outside ? 1f : 0.4f);
				float to = s.channelHalf + s.banks + (inside ? 4 : 1.5f);
				for (float offset = from; offset <= to; offset += BankStep)
				{
					Vector3 spot = s.at + s.across * (side * offset);
					spot += Vector3.ProjectOnPlane(new Vector3(Range(random, -1, 1), Range(random, -1, 1), Range(random, -1, 1)), spot.normalized) * BankStep;
					spots.Add(spot);
					canGrow.Add(rules.Allows(plan, spot, Occupant.BankPlant));
					fromWater.Add(offset - s.waterHalf);
				}
			}
			if (spots.Count == 0)
			{
				return;
			}
			int starts = Mathf.Max(1, Mathf.RoundToInt(length / 20));
			int[] planted = Heliopause.GeometryNodes.KerrSeedingNode.Grow(spots.ToArray(), canGrow.ToArray(), starts, 3f, ClumpSeed, ClumpDecay, ClumpCover, 80, seed, out int _, out float _);
			for (int i = 0; i < planted.Length; i++)
			{
				if (planted[i] < 0)
				{
					continue;
				}
				bool reeds = fromWater[i] < 1.2f;
				things.Add(new Thing
				{
					kind = reeds ? Reeds : Tussock, variant = random.Next(Variants), at = spots[i], turn = Range(random, 0, Mathf.PI * 2),
					scale = reeds ? Range(random, 1.1f, 1.8f) : Range(random, 0.8f, 1.4f),
				});
			}
		}

		/// Stones where the river leaves them: gravel on the inside of a bend where the water slows, bigger rocks at the
		/// foot of the cut bank on the outside where it is fastest, boulders in the stream where the bed falls steeply
		private static void Stones(List<Station> run, System.Random random, List<Thing> things)
		{
			for (int i = 0; i < run.Count; i++)
			{
				Station s = run[i];
				if (s.mouth > MouthBare)
				{
					continue;
				}
				if (Mathf.Abs(s.bend) > Bend)
				{
					float inside = Mathf.Sign(s.bend);
					if (random.NextDouble() < 0.6)
					{
						for (int k = random.Next(3, 8); k > 0; k--)
						{
							float offset = inside * Range(random, s.channelHalf - 1, s.channelHalf + s.banks * 0.5f);
							things.Add(Stone(random, Rock, s.at + s.across * offset + Along(run, i) * Range(random, -1, 1), 0.12f, 0.3f));
						}
					}
					if (random.NextDouble() < 0.45)
					{
						float offset = -inside * Range(random, s.channelHalf, s.channelHalf + s.banks * 0.3f);
						things.Add(Stone(random, random.NextDouble() < 0.5 ? Rock : MossyRock, s.at + s.across * offset, 0.7f, 1.4f));
					}
				}
				if (s.fall > Rapid && random.NextDouble() < 0.35)
				{
					float offset = Range(random, -1, 1) * s.channelHalf * 0.7f;
					things.Add(Stone(random, Rock, s.at + s.across * offset, 0.8f, 1.6f));
				}
			}
		}

		/// A cell's rivers laid out with its neighbours' joined (around: their beds and things reach over its ground), and
		/// every thing asked of this cell's claims and its neighbours' (a lane on an edge meeting its corner, a junction
		/// another cell owns), so no grass stands on a lane, path or crossing whoever's plan holds it
		private static Prepared PrepareWithNeighbours(CellPack.Reader source, int cell, int[] around, int[] neighbours, WorldLakes lakes,
			List<(int lake, int triangle)> parts, LayoutCellGround meet, Dictionary<long, int> lakeTriangles, ClaimRules rules)
		{
			Prepared own = Prepare(source, cell, lakes, parts, meet, lakeTriangles, rules);
			List<CellPlan> plans = new List<CellPlan> { own.plan };
			foreach (int n in around)
			{
				Prepared other = Prepare(source, n, lakes, null, null, lakeTriangles, rules);
				plans.Add(other.plan);
				Join(own, other, n);
			}
			foreach (int n in neighbours)
			{
				if (System.Array.IndexOf(around, n) < 0)
				{
					plans.Add(source.Read(n));
				}
			}
			own.near = plans;
			if (!ReferenceEquals(meet, null))
			{
				KeepBedOffWays(own, source, plans);
			}
			own.things.RemoveAll(thing => !own.Allows(rules, thing.at, OccupantOf(thing.kind)));
			return own;
		}

		/// The river grass, reeds and stones a cell would stand (its own and its neighbours', the claims' rules asked as
		/// when it is built), each with what it is to the rules: for the layout's tests
		public static List<(Vector3 at, Occupant what)> RiverThings(CellPack.Reader source, int cell, int[] around, ClaimRules rules)
		{
			List<(Vector3, Occupant)> found = new List<(Vector3, Occupant)>();
			foreach (Thing thing in PrepareWithNeighbours(source, cell, around, around, null, null, null, null, rules).things)
			{
				found.Add((thing.at, OccupantOf(thing.kind)));
			}
			return found;
		}

		/// One thing of a cell's dressing, for a world that stands it on its own ground (the dual contouring world): its
		/// graph, the key of its seed's bake and the seed, where it stands on the base surface, how far it is turned
		/// (radians) and how big, and whether it casts a shadow (the bigger rocks alone)
		public struct Dressed
		{
			public string graph, key;
			public int seed;
			public Vector3 at;
			public float turn, scale;
			public bool shadows;
		}

		/// The river grass, reeds and stones of a cell's own stretches of river, as this builder would stand them: the
		/// same seeding and the same rules, its neighbours' claims asked too. A lake's shore isn't among them (that is
		/// placed on the fine ground, which such a world doesn't have)
		public static List<Dressed> DressingOf(CellPack.Reader source, WorldCells cells, int cell, ClaimRules rules)
		{
			int[] neighbours = new int[cells.CornerCount(cell)];
			for (int k = 0; k < neighbours.Length; k++)
			{
				neighbours[k] = cells.Neighbour(cell, k);
			}
			List<Dressed> found = new List<Dressed>();
			foreach (Thing thing in PrepareWithNeighbours(source, cell, new int[0], neighbours, null, null, null, null, rules).things)
			{
				found.Add(AsDressed(thing));
			}
			return found;
		}

		/// A river's bed gives way to what is laid beside or along it: a way by a river stands on its seat clear of the water
		/// (WaySeats), and a bed laid on the same ground lay level with it and showed through it in patches. So the bed
		/// thins away round every way, verge and junction patch as they are really laid, gaps at crossings and all
		private static void KeepBedOffWays(Prepared prepared, CellPack.Reader source, List<CellPlan> plans)
		{
			if (prepared.bed.Count == 0)
			{
				return;
			}
			Dictionary<Vector3Int, List<Vector3>> laid = new Dictionary<Vector3Int, List<Vector3>>();
			List<(Vector3 hub, float reach)> patches = new List<(Vector3, float)>();
			foreach (CellPlan plan in plans)
			{
				// (each cell's ways kept once worked out, LaneWays: preparing a cell's edges whole for them, seven cells a water,
				// was a twelfth of the garbage made while moving)
				LaneWays ways = LaneWays.Of(source, plan.cell);
				patches.AddRange(ways.patches);
				foreach (Vector3 at in ways.points)
				{
					Vector3Int box = Vector3Int.FloorToInt(at / (BedClear + BedThin));
					if (!laid.TryGetValue(box, out List<Vector3> points))
					{
						laid[box] = points = new List<Vector3>();
					}
					points.Add(at);
				}
			}
			for (int i = 0; i < prepared.bed.Count; i++)
			{
				Vector3 at = prepared.bed[i];
				float nearest = float.PositiveInfinity;
				Vector3Int box = Vector3Int.FloorToInt(at / (BedClear + BedThin));
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							if (laid.TryGetValue(box + new Vector3Int(x, y, z), out List<Vector3> points))
							{
								foreach (Vector3 point in points)
								{
									nearest = Mathf.Min(nearest, (point - at).magnitude);
								}
							}
						}
					}
				}
				foreach ((Vector3 hub, float reach) in patches)
				{
					nearest = Mathf.Min(nearest, (hub - at).magnitude - reach);
				}
				prepared.bedLeft[i] *= Mathf.Clamp01((nearest - BedClear) / BedThin);
			}
		}

		/// How far into a mouth (0 to 1) grass and stones stop: its banks open wide of the river, out past the shoreline
		private const float MouthBare = 0.1f;

		/// How much sooner a mouth's bed thins at its sides than down its middle, so it ends in a tongue, not a straight
		/// line across the channel with the water dark on one side and pale on the other
		private const float MouthRound = 2;

		/// How far the bed stands off the lines a way is laid along (m), past its edges wherever a point lies between them,
		/// and over how much further it comes back (m)
		private const float BedClear = 3, BedThin = 2;

		/// A neighbour's beds and things joined to a cell's, to be laid and stood only where they lie over its ground (not
		/// its water, which its own cell builds whole)
		private static void Join(Prepared into, Prepared other, int otherCell)
		{
			int offset = into.bed.Count;
			into.bed.AddRange(other.bed);
			into.bedLeft.AddRange(other.bedLeft);
			for (int b = 0; b < other.beds.Count; b++)
			{
				into.beds.Add((other.beds[b].from + offset, other.beds[b].stations));
				into.bedLooks.Add(($"{other.bedLooks[b].name} of cell {otherCell}", other.bedLooks[b].seed));
			}
			into.things.AddRange(other.things);
		}

		/// Which way the river runs at a station
		private static Vector3 Along(List<Station> run, int i)
		{
			return (run[Mathf.Min(run.Count - 1, i + 1)].at - run[Mathf.Max(0, i - 1)].at).normalized;
		}

		/// What a thing is, to the claims' rules: the grass and reeds bank plants, the stones rocks
		private static Occupant OccupantOf(int kind) => kind == Tussock || kind == Reeds ? Occupant.BankPlant : Occupant.Rock;

		private static Thing Stone(System.Random random, int kind, Vector3 at, float smallest, float biggest)
		{
			return new Thing { kind = kind, variant = random.Next(Variants), at = at, turn = Range(random, 0, Mathf.PI * 2), scale = Range(random, smallest, biggest) };
		}

		private static float Range(System.Random random, float from, float to)
		{
			return from + (float)random.NextDouble() * (to - from);
		}

		/// A cell's rivers begun, by the fine ground's round as it starts on the cell's ground (LayoutCellGround.MakeFine):
		/// the plans read and the rivers laid out on a worker while the ground's own workers run, to hand to BuildWater.
		/// Null where there is nothing for this body's rivers to build
		public Task StartWater(int cell, LayoutCellGround on)
		{
			if (!Enabled || cells == null || !on.Indexed)
			{
				return null;
			}
			if (!lakesLoaded)
			{
				// The lakes need the planet's near mesh (their points are its vertices), which a round of the ground has
				// (the cells' index is made here, on the main thread, so the worker only reads it)
				Vector3[] near = host.NearGround.NearVertices;
				cells.CellAt(cells.Seeds[0]);
				lakesLoading = Task.Run(() => LoadLakes(near));
				lakesLoaded = true;
			}
			int[] neighbours = Neighbours(cell);
			Task loading = lakesLoading;
			return Task.Run(() =>
			{
				loading.Wait();
				lock (workerReader)
				{
					lakeParts.TryGetValue(cell, out List<(int, int)> parts);
					return PrepareWithNeighbours(workerReader, cell, neighbours, neighbours, lakes, parts, on, lakeTriangles, rules);
				}
			});
		}

		/// A cell's water and beds made, as a step of the fine ground's round once the cell's own fine ground is (surface:
		/// that ground alone), under a holder left off until the ground's swap shows it (WaterOf, ShowWater). The lakes'
		/// water, the rivers' water fitted to the ground, the beds laid on the fine triangles; and every thing of the
		/// dressing given its footing and kept for DressDownTo. Stepped by the ground, on the ground's share of the budget
		public IEnumerator BuildWater(int cell, Task started, LayoutCellGround on, LayoutCellGround.GroundSurface surface)
		{
			Task<Prepared> task = (Task<Prepared>)started;
			while (!task.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (task.IsFaulted)
			{
				Debug.LogWarning($"Layout rivers: cell {cell} couldn't be laid out: {task.Exception?.GetBaseException().Message}");
				yield break;
			}
			Prepared prepared = task.Result;
			if (prepared.runs.Count == 0 && prepared.beds.Count == 0 && prepared.things.Count == 0 && prepared.lakeParts.Count == 0)
			{
				yield break;
			}
			System.Diagnostics.Stopwatch main = System.Diagnostics.Stopwatch.StartNew();
			GameObject holder = new GameObject($"Cell {cell}") { layer = gameObject.layer };
			holder.SetActive(false);
			holder.transform.SetParent(transform, false);
			built[cell] = holder;
			float scale = host.Scale;
			float radius = body.radius;
			LakeWater(holder.transform, prepared, radius, scale);
			main.Stop();
			yield return null;

			// The ground under the grass, the stones and the beds, asked of the planet's height pass with the layout's edits
			// made, as the lanes do (LayoutEdges): the things' points first, then the beds', the lakes' beds', and the probes the
			// water is fitted to
			main.Start();
			int thingCount = prepared.things.Count;
			int lakeFrom = thingCount + prepared.bed.Count;
			int probesFrom = lakeFrom + prepared.lakeBed.Count;
			Vector3[] directions = new Vector3[probesFrom + prepared.probes.Count];
			for (int i = 0; i < prepared.probes.Count; i++)
			{
				directions[probesFrom + i] = prepared.probes[i].normalized;
			}
			for (int i = 0; i < thingCount; i++)
			{
				directions[i] = prepared.things[i].at.normalized;
			}
			for (int i = 0; i < prepared.bed.Count; i++)
			{
				directions[thingCount + i] = prepared.bed[i].normalized;
			}
			for (int i = 0; i < prepared.lakeBed.Count; i++)
			{
				directions[lakeFrom + i] = prepared.lakeBed[i].normalized;
			}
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
			if (heights == null || !holder)
			{
				yield break;
			}
			Task edit = Task.Run(() => host.Edit(directions, heights));
			while (!edit.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}

			// The water, fitted to that ground and shaped where it meets other water, on a worker
			float[] edited = new float[prepared.probes.Count];
			for (int i = 0; i < edited.Length; i++)
			{
				edited[i] = (heights[probesFrom + i] - 1) * radius;
			}
			Task shaping = Task.Run(() =>
			{
				prepared.waters.Clear();
				for (int r = 0; r < prepared.runs.Count; r++)
				{
					prepared.waters.Add(ShapeWater(prepared.runs[r], on, lakes, lakeTriangles, prepared.confluences[r], edited, prepared.probeFrom[r]));
				}
			});
			while (!shaping.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (shaping.IsFaulted || !holder)
			{
				Debug.LogWarning($"Layout rivers: cell {cell}'s water couldn't be shaped: {shaping.Exception?.GetBaseException().Message}");
				yield break;
			}
			for (int r = 0; r < prepared.runs.Count; r++)
			{
				main.Start();
				if (prepared.waters[r] != null)
				{
					CutWater(holder.transform, prepared.waters[r], radius, scale, $"River Water {r + 1}");
				}
				else
				{
					Water(holder.transform, prepared.runs[r], radius, scale, $"River Water {r + 1}");
				}
				main.Stop();
				if (!FrameBudget.Has(FrameBudget.Builder.Ground))
				{
					yield return null;
					if (!holder)
					{
						yield break;
					}
				}
			}
			// The grass and stones round the lakes' shores (their ground known now, so placed here), and the beds'
			// triangles: pure arithmetic, on a worker
			List<(Thing thing, Vector3 at)> shore = new List<(Thing, Vector3)>();
			List<(string label, List<Vector3> triangles, List<Vector4> attributes)> beds = null;
			Task working = Task.Run(() =>
			{
				if (prepared.lakeParts.Count > 0)
				{
					Shores(prepared, directions, heights, lakeFrom, radius, scale, cell, shore);
				}
				beds = BedInputs(prepared, directions, heights, thingCount, lakeFrom, radius, cell);
			});
			while (!working.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (working.IsFaulted || !holder)
			{
				Debug.LogWarning($"Layout rivers: cell {cell}'s shores and beds couldn't be worked out: {working.Exception?.GetBaseException().Message}");
				yield break;
			}
			// The beds laid on this cell's fine ground, and every thing's footing found on it, on a worker (what lies over
			// other cells is theirs)
			main.Start();
			Matrix4x4 toBody = on.UnitToBody;
			Matrix4x4 toUnit = toBody.inverse;
			Vector3[] standing = new Vector3[prepared.things.Count + shore.Count];
			for (int i = 0; i < standing.Length; i++)
			{
				standing[i] = i < prepared.things.Count ? directions[i] : toUnit.MultiplyPoint3x4(shore[i - prepared.things.Count].at).normalized;
			}
			main.Stop();
			Task<(List<(string, LayoutCellGround.GroundSurface.Laid)> laid, Vector3[] feet)> laying = Task.Run(() =>
			{
				List<(string, LayoutCellGround.GroundSurface.Laid)> laid = new List<(string, LayoutCellGround.GroundSurface.Laid)>();
				foreach ((string label, List<Vector3> triangles, List<Vector4> attributes) in beds)
				{
					LayoutCellGround.GroundSurface.Laid one = surface.ConformTriangles(triangles, attributes, LaidLift);
					if (one.triangles.Count > 0)
					{
						laid.Add((label, one));
					}
					// (the bed's triangles were lent: BedInputs)
					Lent<Vector3>.Give(triangles);
					Lent<Vector4>.Give(attributes);
				}
				Vector3[] feet = new Vector3[standing.Length];
				for (int i = 0; i < standing.Length; i++)
				{
					feet[i] = surface.GroundAt(standing[i], out Vector3 position, out Vector3 _) ? position : Vector3.zero;
				}
				return (laid, feet);
			});
			while (!laying.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (laying.IsFaulted || !holder)
			{
				yield break;
			}
			foreach ((string label, LayoutCellGround.GroundSurface.Laid laid) in laying.Result.laid)
			{
				main.Start();
				LaidBed(holder.transform, laid, toBody, label);
				main.Stop();
				if (!FrameBudget.Has(FrameBudget.Builder.Ground))
				{
					yield return null;
					if (!holder)
					{
						yield break;
					}
				}
			}
			// The dressing kept for its own building (DressDownTo): things off this cell's fine ground are left out, the
			// rest stand on it
			main.Start();
			List<(Thing thing, Vector3 at)> stood = new List<(Thing, Vector3)>();
			for (int i = 0; i < standing.Length; i++)
			{
				if (laying.Result.feet[i] != Vector3.zero)
				{
					stood.Add((i < prepared.things.Count ? prepared.things[i] : shore[i - prepared.things.Count].thing, toBody.MultiplyPoint3x4(laying.Result.feet[i])));
				}
			}
			if (stood.Count > 0)
			{
				dressings[cell] = new Dressing { holder = holder, things = stood };
			}
			main.Stop();
			watersMade++;
			waterMs += main.Elapsed.TotalMilliseconds;
			RefreshLog.Write("rivers", $"cell {cell}'s water and beds made in the ground's round, {main.Elapsed.TotalMilliseconds:F1} ms on the main thread; {stood.Count} things to dress it");
			WriteReport();
		}

		/// Whether a cell's dressing still stands as it did: not taken down with its ground, nor taken back since
		private bool Stands(int cell, Dressing dressed, int version)
		{
			return dressed.holder && dressed.version == version && dressings.TryGetValue(cell, out Dressing now) && now == dressed;
		}

		/// A cell's dressing built down to a least height (m), tallest first: every entry that tall or taller not standing
		/// yet. 0 builds it all. One call; in the loader's Rivers lane. The height may be moved while it builds (OnJudged)
		public IEnumerator DressDownTo(int cell, float least)
		{
			if (!dressings.TryGetValue(cell, out Dressing dressed) || !dressed.holder)
			{
				yield break;
			}
			dressed.target = least;
			int version = dressed.version;
			if (dressed.entries == null)
			{
				// The templates this cell needs, made once each: a thing's height is its template's, so the entries follow
				HashSet<(int, int)> needed = new HashSet<(int, int)>();
				foreach ((Thing thing, Vector3 _) in dressed.things)
				{
					needed.Add((thing.kind, thing.variant));
				}
				foreach ((int kind, int variant) in needed)
				{
					if (templates[kind, variant] != null)
					{
						continue;
					}
					lastStep = $"cell {cell}, starting {Kinds[kind]} {variant}'s job";
					GeometryGraph graph = graphs[kind];
					GraphJob job = graph ? GraphJob.Start(graph, new Dictionary<string, object> { ["Seed"] = variant + 1 }, Matrix4x4.identity, realise: true) : null;
					while (job != null && !job.IsDone)
					{
						yield return FrameBudget.Wait;
					}
					// (another cell's build may have made it meanwhile)
					if (templates[kind, variant] != null)
					{
						continue;
					}
					lastStep = $"cell {cell}, {Kinds[kind]} {variant}'s template";
					GeometryOutput output = job != null && job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result) : null;
					// (drawn from this seed's Ada3D bake where there is one: Ada3DBaked)
					Ada3DBaked.SwapVariant(output, $"Wild/{Kinds[kind]}", BakeKey(kind, variant));
					templates[kind, variant] = Template(output);
					templateHeights[kind, variant] = Top(templates[kind, variant]);
					yield return null;
				}
				if (!Stands(cell, dressed, version))
				{
					yield break;
				}
				dressed.entries ??= Entries(dressed.things);
			}

			// Each entry's things combined into one mesh per material, standing on the ground: the big rocks apart, as only
			// they cast shadows (a shadow is drawn again for each of the sun's cascades it touches; the grass's, reeds' and
			// gravel's are too small to see for what they cost)
			while (dressed.built < dressed.entries.Count && dressed.entries[dressed.built].height >= dressed.target)
			{
				Entry entry = dressed.entries[dressed.built];
				lastStep = $"cell {cell}, placing {entry.things.Count} {entry.name} things";
				Dictionary<(Material, bool), List<CombineInstance>> byMaterial = new Dictionary<(Material, bool), List<CombineInstance>>();
				for (int n = 0; n < entry.things.Count; n++)
				{
					if (n % 64 == 63 && !FrameBudget.Has(FrameBudget.Builder.Rivers))
					{
						yield return null;
						if (!Stands(cell, dressed, version))
						{
							yield break;
						}
					}
					(Thing thing, Vector3 at) = dressed.things[entry.things[n]];
					Vector3 up = at.normalized;
					Vector3 forward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(thing.turn * Mathf.Rad2Deg, up) * Vector3.Cross(up, Vector3.right), up);
					Matrix4x4 place = Matrix4x4.TRS(at, Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.forward), up), Vector3.one * thing.scale);
					bool shadows = (thing.kind == Rock || thing.kind == MossyRock) && thing.scale >= ShadowFrom;
					foreach ((Mesh mesh, Material material, Matrix4x4 local) in templates[thing.kind, thing.variant])
					{
						if (!byMaterial.TryGetValue((material, shadows), out List<CombineInstance> list))
						{
							byMaterial[(material, shadows)] = list = new List<CombineInstance>();
						}
						list.Add(new CombineInstance { mesh = mesh, transform = place * local });
					}
				}
				foreach (KeyValuePair<(Material material, bool shadows), List<CombineInstance>> made in byMaterial)
				{
					string label = made.Key.shadows ? "River Rocks" : "River Grass and Gravel";
					lastStep = $"cell {cell}, combining {made.Value.Count} for {label}, {entry.name}";
					Mesh combined = new Mesh { name = label, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
					combined.CombineMeshes(made.Value.ToArray(), true, true);
					GameObject go = new GameObject($"{label}, {entry.name} ({made.Key.material.name})") { layer = ReachLayers.Detail };
					go.transform.SetParent(dressed.holder.transform, false);
					go.AddComponent<MeshFilter>().sharedMesh = combined;
					MeshRenderer renderer = go.AddComponent<MeshRenderer>();
					renderer.sharedMaterial = made.Key.material;
					renderer.shadowCastingMode = made.Key.shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
					entry.objects.Add(go);
					HumbleAbode.Appear.On(go);
					yield return null;
					if (!Stands(cell, dressed, version))
					{
						yield break;
					}
				}
				dressed.built++;
			}
		}

		/// A cell's dressing taken back above a least height (m): every entry shorter than it taken down, its meshes with
		/// it, shortest first, and any entry part built. One call for the loader; DressDownTo builds them again
		public void DressBackAbove(int cell, float least)
		{
			if (!dressings.TryGetValue(cell, out Dressing dressed) || dressed.entries == null)
			{
				return;
			}
			int keep = dressed.built;
			while (keep > 0 && dressed.entries[keep - 1].height < least)
			{
				keep--;
			}
			// Nothing to take back leaves a build under way alone: only a change stops it (its version)
			bool partBuilt = dressed.built < dressed.entries.Count && dressed.entries[dressed.built].objects.Count > 0 && dressed.entries[dressed.built].height < least;
			if (keep == dressed.built && !partBuilt)
			{
				return;
			}
			dressed.version++;
			dressed.built = keep;
			for (int e = dressed.built; e < dressed.entries.Count; e++)
			{
				foreach (GameObject go in dressed.entries[e].objects)
				{
					if (go)
					{
						Destroy(go.GetComponent<MeshFilter>().sharedMesh);
						Destroy(go);
					}
				}
				dressed.entries[e].objects.Clear();
			}
		}

		/// The least height a cell's dressing is built down to now (m): its last standing entry's; infinity with none
		public float DressedTo(int cell)
		{
			return dressings.TryGetValue(cell, out Dressing dressed) && dressed.entries != null && dressed.built > 0 ? dressed.entries[dressed.built - 1].height : float.PositiveInfinity;
		}

		/// A cell's things as entries by height, tallest first: a band of heights each (Bands), at its tallest thing's height
		private List<Entry> Entries(List<(Thing thing, Vector3 at)> things)
		{
			Entry[] bands = new Entry[Bands.Length];
			for (int i = 0; i < things.Count; i++)
			{
				Thing thing = things[i].thing;
				float height = templateHeights[thing.kind, thing.variant] * thing.scale;
				int band = height >= TallFrom ? 0 : height >= LowFrom ? 1 : 2;
				bands[band] ??= new Entry { name = Bands[band] };
				bands[band].things.Add(i);
				bands[band].height = Mathf.Max(bands[band].height, Mathf.Min(height, TallFrom));
			}
			List<Entry> entries = new List<Entry>();
			foreach (Entry entry in bands)
			{
				if (entry != null)
				{
					entries.Add(entry);
				}
			}
			return entries;
		}

		/// How high a template stands from its root (m)
		private static float Top(List<(Mesh mesh, Material material, Matrix4x4 local)> parts)
		{
			float top = 0;
			foreach ((Mesh mesh, Material _, Matrix4x4 local) in parts)
			{
				Bounds bounds = mesh.bounds;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 at = bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
					top = Mathf.Max(top, local.MultiplyPoint3x4(at).y);
				}
			}
			return top;
		}

		/// A Wild graph by name
		private static GeometryGraph WildGraph(string graphName)
		{
			return GameAssets.Load<GeometryGraph>($"Assets/GeometryNodes/Wild/{graphName}.asset");
		}

		/// A graph's meshes, each with its material and where it sits in the graph's own frame, built once under an
		/// inactive holder and read back
		private List<(Mesh, Material, Matrix4x4)> Template(GeometryOutput output)
		{
			List<(Mesh, Material, Matrix4x4)> parts = new List<(Mesh, Material, Matrix4x4)>();
			if (output == null)
			{
				return parts;
			}
			GameObject template = new GameObject("River Template");
			template.SetActive(false);
			template.transform.SetParent(transform, false);
			output.Build(template.transform, null, colliders: false, layer: gameObject.layer);
			foreach (MeshFilter filter in template.GetComponentsInChildren<MeshFilter>(true))
			{
				MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
				// Only the near level of a graph built with levels: the banks are only built near the player
				if (!filter.sharedMesh || !renderer || filter.name == GeometryOutput.LevelNames[1] || filter.name == GeometryOutput.LevelNames[2])
				{
					continue;
				}
				Matrix4x4 local = template.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
				Material[] materials = renderer.sharedMaterials;
				for (int sub = 0; sub < filter.sharedMesh.subMeshCount && sub < materials.Length; sub++)
				{
					Mesh mesh = filter.sharedMesh;
					if (mesh.subMeshCount > 1)
					{
						// A part per material: one sub-mesh each, so they combine by material
						mesh = Instantiate(filter.sharedMesh);
						mesh.SetTriangles(filter.sharedMesh.GetTriangles(sub), 0);
						mesh.subMeshCount = 1;
					}
					parts.Add((mesh, materials[sub], local));
				}
			}
			return parts;
		}

		/// This cell's lakes' water: each lake's triangles flat at its surface, deeper and less clear where the ground under
		/// it lies deeper (by the height grid's corners); the ground rising through it round the edge makes the shore
		private void LakeWater(Transform holder, Prepared prepared, float radius, float scale)
		{
			if (!water || prepared.lakeParts.Count == 0)
			{
				return;
			}
			Dictionary<int, List<int>> byLake = new Dictionary<int, List<int>>();
			foreach ((int l, int t, int _) in prepared.lakeParts)
			{
				if (!byLake.TryGetValue(l, out List<int> list))
				{
					byLake[l] = list = new List<int>();
				}
				list.Add(t);
			}
			foreach (KeyValuePair<int, List<int>> entry in byLake)
			{
				Lake lake = lakes.Lakes[entry.Key];
				float level = 1 + lake.surface / radius;
				// One character for the whole lake, whichever cell builds which part of it
				Vector2 carried = WaterCharacter.At(lake.points[0], lake.surface);
				List<Vector3> vertices = new List<Vector3>();
				List<Vector3> normals = new List<Vector3>();
				List<Color> colours = new List<Color>();
				List<int> triangles = new List<int>();
				foreach (int t in entry.Value)
				{
					for (int k = 0; k < 3; k++)
					{
						int i = lake.triangles[t + k];
						Vector3 up = lake.points[i].normalized;
						float depth = lake.surface - lake.ground[i];
						triangles.Add(vertices.Count);
						vertices.Add(up * (level * scale));
						normals.Add(up);
						// The river's own scale (0.3 at the edge to 0.9 in the middle, see ShapeWater), so the two match where they meet
						float middle = Mathf.Clamp01(depth / 2);
						colours.Add(new Color(Mathf.Lerp(0.3f, 0.9f, middle), carried.x, carried.y, Mathf.Lerp(0.6f, 0.92f, middle)));
					}
				}
				FaceUp(vertices, triangles);
				string label = lake.depth >= 3 ? "Lake Water" : "Pond Water";
				Mesh mesh = new Mesh { name = label };
				mesh.SetVertices(vertices);
				mesh.SetNormals(normals);
				mesh.SetColors(colours);
				mesh.SetUVs(0, new Vector2[vertices.Count]);
				mesh.SetTriangles(triangles, 0);
				mesh.RecalculateBounds();
				GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
				go.transform.SetParent(holder, false);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = go.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = water;
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				go.AddComponent<LocalWater>();
			}
		}

		/// Turns every triangle to face up from the planet, whichever way round its corners came
		private static void FaceUp(List<Vector3> vertices, List<int> triangles)
		{
			for (int t = 0; t < triangles.Count; t += 3)
			{
				Vector3 a = vertices[triangles[t]];
				if (Vector3.Dot(Vector3.Cross(vertices[triangles[t + 1]] - a, vertices[triangles[t + 2]] - a), a) < 0)
				{
					(triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
				}
			}
		}

		/// The beds as triangles to lay on the fine ground: each river run's strip (stations by BedAcross) and each lake
		/// triangle's cut lattice (only the triangles reaching the shore's cover), a colour mixed point by point in the
		/// attribute's first three and the cover (1 whole, 0 thinned into the grass) in its fourth
		private static List<(string label, List<Vector3> triangles, List<Vector4> attributes)> BedInputs(Prepared prepared, Vector3[] directions, float[] heights,
			int thingCount, int lakeFrom, float radius, int cell)
		{
			List<(string, List<Vector3>, List<Vector4>)> beds = new List<(string, List<Vector3>, List<Vector4>)>();
			for (int b = 0; b < prepared.beds.Count; b++)
			{
				System.Random random = new System.Random(prepared.bedLooks[b].seed);
				(int from, int stations) = prepared.beds[b];
				int first = thingCount + from;
				// (the corners in a lent array, the triangles in lent lists, given back once they are laid: BuildWater)
				int corners = stations * BedAcross;
				Vector4[] corner = Lent<Vector4>.Array(corners);
				for (int i = 0; i < corners; i++)
				{
					Color colour = BedColours[random.Next(BedColours.Length)];
					int across = i % BedAcross;
					corner[i] = new Vector4(colour.r, colour.g, colour.b, (across == 0 || across == BedAcross - 1 ? 0 : 1) * prepared.bedLeft[from + i]);
				}
				List<Vector3> triangles = Lent<Vector3>.List();
				List<Vector4> attributes = Lent<Vector4>.List();
				void Add(int x, int y, int z)
				{
					triangles.Add(directions[first + x]);
					triangles.Add(directions[first + y]);
					triangles.Add(directions[first + z]);
					attributes.Add(corner[x]);
					attributes.Add(corner[y]);
					attributes.Add(corner[z]);
				}
				for (int i = 0; i < stations - 1; i++)
				{
					for (int j = 0; j < BedAcross - 1; j++)
					{
						int v = i * BedAcross + j;
						Add(v, v + 1, v + BedAcross);
						Add(v + 1, v + BedAcross + 1, v + BedAcross);
					}
				}
				beds.Add((prepared.bedLooks[b].name, triangles, attributes));
				Lent<Vector4>.Give(corner);
			}
			if (prepared.lakeParts.Count > 0)
			{
				System.Random random = new System.Random(cell * 37 + 5);
				List<Vector3> triangles = Lent<Vector3>.List();
				List<Vector4> attributes = Lent<Vector4>.List();
				int perTriangle = (LakeCuts + 1) * (LakeCuts + 2) / 2;
				Vector4[] corner = new Vector4[perTriangle];
				int[,] grid = new int[LakeCuts + 1, LakeCuts + 1];
				foreach ((int l, int _, int from) in prepared.lakeParts)
				{
					float surface = prepared.surfaces[l];
					int n = 0;
					for (int i = 0; i <= LakeCuts; i++)
					{
						for (int j = 0; j <= LakeCuts - i; j++)
						{
							int d = lakeFrom + from + n;
							float groundMetres = (heights[d] - 1) * radius;
							Color colour = BedColours[random.Next(BedColours.Length)];
							corner[n] = new Vector4(colour.r, colour.g, colour.b, Mathf.Clamp01((surface + ShoreBed - groundMetres) / ShoreBed));
							grid[i, j] = n++;
						}
					}
					void Add(int x, int y, int z)
					{
						if (corner[x].w <= 0 && corner[y].w <= 0 && corner[z].w <= 0)
						{
							return;
						}
						triangles.Add(directions[lakeFrom + from + x]);
						triangles.Add(directions[lakeFrom + from + y]);
						triangles.Add(directions[lakeFrom + from + z]);
						attributes.Add(corner[x]);
						attributes.Add(corner[y]);
						attributes.Add(corner[z]);
					}
					for (int i = 0; i < LakeCuts; i++)
					{
						for (int j = 0; j < LakeCuts - i; j++)
						{
							Add(grid[i, j], grid[i + 1, j], grid[i, j + 1]);
							if (j < LakeCuts - i - 1)
							{
								Add(grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]);
							}
						}
					}
				}
				if (triangles.Count > 0)
				{
					beds.Add(("Lake Bed", triangles, attributes));
				}
				else
				{
					Lent<Vector3>.Give(triangles);
					Lent<Vector4>.Give(attributes);
				}
			}
			return beds;
		}

		/// A bed laid on the fine ground made into its mesh in the body's frame: the ground's normals, the colours and the
		/// cover (uv2) carried from the attributes
		private void LaidBed(Transform holder, LayoutCellGround.GroundSurface.Laid laid, Matrix4x4 toBody, string label)
		{
			if (!bedMaterial)
			{
				return;
			}
			int count = laid.vertices.Count;
			Vector3[] vertices = new Vector3[count];
			Vector3[] normals = new Vector3[count];
			Color[] colours = new Color[count];
			Vector2[] cover = new Vector2[count];
			for (int i = 0; i < count; i++)
			{
				vertices[i] = toBody.MultiplyPoint3x4(laid.vertices[i]);
				normals[i] = toBody.MultiplyVector(laid.normals[i]).normalized;
				Vector4 a = laid.attributes[i];
				colours[i] = new Color(a.x, a.y, a.z, 1);
				cover[i] = new Vector2(a.w, 0);
			}
			Mesh mesh = new Mesh { name = label, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.vertices = vertices;
			mesh.normals = normals;
			mesh.colors = colours;
			mesh.uv2 = cover;
			mesh.SetTriangles(laid.triangles, 0);
			mesh.RecalculateBounds();
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = bedMaterial;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		/// Grass round this cell's lakes' shores, grown by Kerr's seeding over the bed's points from a little under the
		/// water to ShoreGrass above it (reeds in the shallows and at the edge, tussocks above), and a little gravel at
		/// the water's edge
		private void Shores(Prepared prepared, Vector3[] directions, float[] heights, int lakeFrom, float radius, float scale, int cell,
			List<(Thing thing, Vector3 at)> shore)
		{
			List<Vector3> spots = new List<Vector3>();
			List<float> above = new List<float>();
			HashSet<Vector3Int> taken = new HashSet<Vector3Int>();
			int perTriangle = (LakeCuts + 1) * (LakeCuts + 2) / 2;
			foreach ((int l, int _, int from) in prepared.lakeParts)
			{
				float surface = lakes.Lakes[l].surface;
				for (int n = 0; n < perTriangle; n++)
				{
					int d = lakeFrom + from + n;
					float rise = (heights[d] - 1) * radius - surface;
					if (rise < -0.3f || rise > ShoreGrass)
					{
						continue;
					}
					// Triangles share their edges' points: each spot once
					Vector3 at = directions[d] * (heights[d] * scale);
					if (taken.Add(Vector3Int.RoundToInt(at * 2)))
					{
						spots.Add(at);
						above.Add(rise);
					}
				}
			}
			shore.AddRange(ShoreThings(spots, above, scale, cell, (at, who) => prepared.Allows(rules, at, who)));
		}

		/// A shore's spots seeded (each where it lies and how far over the lake's surface, m): moved a little by chance,
		/// grown in clumps by Kerr's seeding where the claims allow a bank plant, reeds low and tussocks above, and a
		/// little gravel at the water's edge. One routine for every world that dresses a shore
		private static List<(Thing thing, Vector3 at)> ShoreThings(List<Vector3> spots, List<float> above, float scale, int cell, System.Func<Vector3, Occupant, bool> allows)
		{
			List<(Thing thing, Vector3 at)> shore = new List<(Thing thing, Vector3 at)>();
			if (spots.Count == 0)
			{
				return shore;
			}
			System.Random random = new System.Random(cell * 41 + 9);
			// The ground's own points lie in rows: each moved up to a step by chance first, so the clumps don't show them
			for (int i = 0; i < spots.Count; i++)
			{
				spots[i] += Vector3.ProjectOnPlane(new Vector3(Range(random, -1, 1), Range(random, -1, 1), Range(random, -1, 1)), spots[i].normalized) * (ShoreStep * scale);
			}
			// Only where no claim covering the spot keeps bank plants off (ClaimRules: a lane, crossing or path by the shore)
			bool[] canGrow = new bool[spots.Count];
			for (int i = 0; i < canGrow.Length; i++)
			{
				canGrow[i] = allows(spots[i], Occupant.BankPlant);
			}
			int starts = Mathf.Max(1, spots.Count / 60);
			int[] planted = Heliopause.GeometryNodes.KerrSeedingNode.Grow(spots.ToArray(), canGrow, starts, 3f * scale, ClumpSeed, ClumpDecay, ClumpCover, 80, cell + 7, out int _, out float _);
			for (int i = 0; i < spots.Count; i++)
			{
				if (planted[i] >= 0)
				{
					bool reeds = above[i] < 0.5f;
					shore.Add((new Thing
					{
						kind = reeds ? Reeds : Tussock, variant = random.Next(Variants), turn = Range(random, 0, Mathf.PI * 2),
						scale = reeds ? Range(random, 1.1f, 1.8f) : Range(random, 0.8f, 1.4f),
					}, spots[i]));
				}
				else if (Mathf.Abs(above[i]) < 0.3f && random.NextDouble() < 0.06 && allows(spots[i], Occupant.Rock))
				{
					shore.Add((Stone(random, Rock, Vector3.zero, 0.15f, 0.4f), spots[i]));
				}
			}
			return shore;
		}

		/// How far apart a shore's spots are asked for (m), and the band of ground they are taken from: from this far
		/// under a lake's surface to this far over it
		public const float ShoreSpots = ShoreStep, ShoreUnder = 0.3f, ShoreOver = ShoreGrass;

		/// A lake's shore dressed for a world that finds the shore's spots itself (the dual contouring world): each spot
		/// in the body's metres with how far it lies over the lake's surface, seeded as this builder seeds its own
		public static List<Dressed> ShoreDressing(List<Vector3> spots, List<float> above, int cell, System.Func<Vector3, Occupant, bool> allows)
		{
			List<Dressed> found = new List<Dressed>();
			foreach ((Thing thing, Vector3 at) in ShoreThings(spots, above, 1, cell, allows))
			{
				Thing placed = thing;
				placed.at = at;
				found.Add(AsDressed(placed));
			}
			return found;
		}

		private static Dressed AsDressed(Thing thing) => new Dressed
		{
			graph = $"Wild/{Kinds[thing.kind]}", key = BakeKey(thing.kind, thing.variant), seed = thing.variant + 1, at = thing.at, turn = thing.turn, scale = thing.scale,
			shadows = (thing.kind == Rock || thing.kind == MossyRock) && thing.scale >= ShadowFrom,
		};

		/// A run's water cut where it meets a lake (MeetLakes): each piece at its own level, deeper and less clear in the
		/// middle as the ribbon is
		private void CutWater(Transform holder, LayoutCellGround.GroundSurface.Laid cut, float radius, float scale, string label)
		{
			if (!water || cut.triangles.Count == 0)
			{
				return;
			}
			int n = cut.vertices.Count;
			Vector3[] vertices = new Vector3[n];
			Vector3[] normals = new Vector3[n];
			Vector2[] uvs = new Vector2[n];
			Color[] colours = new Color[n];
			for (int i = 0; i < n; i++)
			{
				Vector4 a = cut.attributes[i];
				Vector3 direction = cut.vertices[i].normalized;
				Vector2 carried = WaterCharacter.At(direction, a.x);
				vertices[i] = direction * ((1 + a.x / radius) * scale);
				normals[i] = direction;
				uvs[i] = new Vector2(a.y, a.z);
				float middle = (1 - Mathf.Abs(a.y * 2 - 1)) * (1 - a.w);
				colours[i] = new Color(Mathf.Lerp(0.3f, 0.9f, middle), carried.x, carried.y, Mathf.Lerp(0.6f, 0.92f, middle) * (1 - a.w));
			}
			List<int> triangles = new List<int>(cut.triangles);
			List<Vector3> list = new List<Vector3>(vertices);
			FaceUp(list, triangles);
			Mesh mesh = new Mesh { name = label, vertices = vertices, normals = normals, uv = uvs, colors = colours };
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = water;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			go.AddComponent<LocalWater>();
		}

		/// A run of the river's water: a ribbon three points across (its banks and its middle), deeper and less clear in
		/// the middle, its uv running along it in metres over 4 for the water's flow, and thinning away in a mouth at the sea
		private void Water(Transform holder, List<Station> run, float radius, float scale, string label)
		{
			if (!water)
			{
				return;
			}
			int n = run.Count;
			Vector3[] vertices = new Vector3[n * 3];
			Vector3[] normals = new Vector3[n * 3];
			Vector2[] uvs = new Vector2[n * 3];
			Color[] colours = new Color[n * 3];
			for (int i = 0; i < n; i++)
			{
				Station s = run[i];
				float level = 1 + s.water / radius;
				Vector2 carried = WaterCharacter.At(s.at, s.water);
				for (int j = 0; j < 3; j++)
				{
					Vector3 direction = (s.at + s.across * (j == 0 ? s.left : j == 2 ? -s.right : 0)).normalized;
					vertices[i * 3 + j] = direction * (level * scale);
					normals[i * 3 + j] = direction;
					uvs[i * 3 + j] = new Vector2(j * 0.5f, s.along / 4);
					float left = 1 - s.mouth;
					colours[i * 3 + j] = j == 1 ? new Color(Mathf.Lerp(0.3f, 0.9f, left), carried.x, carried.y, 0.92f * left) : new Color(0.3f, carried.x, carried.y, 0.6f * left);
				}
			}
			int[] triangles = new int[(n - 1) * 12];
			int next = 0;
			for (int i = 0; i < n - 1; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					int v = i * 3 + j;
					triangles[next++] = v;
					triangles[next++] = v + 1;
					triangles[next++] = v + 3;
					triangles[next++] = v + 1;
					triangles[next++] = v + 4;
					triangles[next++] = v + 3;
				}
			}
			// Facing up from the planet, each triangle for itself: a tight bend can fold the first one over, and everything
			// flipped by that one faced the ground and went unseen (Majeric, 2026-11-01: a whole cell's water missing)
			List<int> faced = new List<int>(triangles);
			FaceUp(new List<Vector3>(vertices), faced);
			Mesh mesh = new Mesh { name = label, vertices = vertices, normals = normals, uv = uvs, colors = colours };
			mesh.SetTriangles(faced, 0);
			mesh.RecalculateBounds();
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = water;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			go.AddComponent<LocalWater>();
		}

		private void OnDestroy()
		{
			live.Remove(this);
			if (loader)
			{
				loader.Judged -= OnJudged;
				loader.CancelAll(FrameBudget.Builder.Rivers);
			}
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
