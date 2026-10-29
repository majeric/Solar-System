using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GeometryNodes;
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
	public class LayoutEdges : MonoBehaviour
	{
		/// Set false to leave the edges unbuilt
		public static bool Enabled = true;

		/// How far round the camera cells are built (m), how far it moves before the set is worked out again (m), how far
		/// apart a wall's points follow the ground (m), and how many cells are built a frame
		private const float Reach = 300, Recentre = 60, Step = 4;
		/// Each frame builds for at most this long (ms), a step at a time (a path, a wall, a hedge, a tree)
		private const double Budget = 3;

		/// A border's runs are built in stretches no longer than this (m)
		private const float LongestStretch = 48;

		/// A lane's path follows the ground every so many metres (the fine ground's grid), lifted this much off it (m); laid
		/// on the fine ground's own triangles it needs only enough lift not to flicker against them
		private const float PathStep = 2, PathLift = 0.12f, LaidLift = 0.04f;

		/// Walls, hedges, fences and trees stand this far into the fine ground (m), so their feet meet it between points
		private const float Sink = 0.1f;

		/// Above this height over the planet's radius (m), nothing is built
		private const float Highest = 1500;

		private const string Folder = "Assets/Generated/Layout";
		private const string GraphFolder = "Assets/GeometryNodes/Boundaries";

		public string Report { get; private set; } = "";

		private CelestialBody body;
		private CelestialBodyGenerator generator;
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
		private GeometryGraph viaductDeck;
		private GeometryGraph pier;
		private const int TrackRunPoints = 6;

		/// Where a lane crosses a river or a railway's cutting it leaves the ground for a lane bridge, humped a little in
		/// the middle (this share of its length, at most a metre and a half) and on a pier where it stands high over a long
		/// gap; over the rails on the level, the panels of a level crossing (RailGraphs.Crossings)
		private GeometryGraph laneBridge;
		private GeometryGraph levelCrossing;
		private const float BridgeHump = 0.05f, MostHump = 1.5f, LaneBridgeDepth = 0.5f, PierFrom = 20;

		/// A level crossing's panels along the lane (m), and how far their tops stand over the ballast (RailGraphs)
		private const float CrossingLength = 7, PanelTop = 0.31f;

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
		private int buildingCell = -1;
		private double cellMs;
		private double slowestStepMs;
		private double slowestSettledMs;

		/// What the last step built, and what the slowest settled step was, for the report
		private string lastStep = "";
		private string slowestStep = "";

		/// Each tree's and signpost's built objects, made once and copied (inactive, under Templates)
		private readonly Dictionary<string, GameObject> templates = new Dictionary<string, GameObject>();
		private readonly Dictionary<string, GeometryGraph> featureGraphs = new Dictionary<string, GeometryGraph>();
		private Transform templateHolder;

		/// The copies of the templates, taken back when a cell goes and handed out again (by template)
		private TemplatePool pool;

		/// A built cell's paths and borders merged into a mesh per material once they have dissolved in (MergeAfter
		/// seconds after the cell is done), the merged meshes reshaped for the next cell when it goes
		private const float MergeAfter = 2;
		private readonly MergedMeshes merger = new MergedMeshes();
		private readonly Dictionary<int, List<Mesh>> mergedOf = new Dictionary<int, List<Mesh>>();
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
			foreach (CelestialBody found in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (found.bodyName == "Humble Abode" && found.GetComponent<PlanetRotation>() && !FindFirstObjectByType<LayoutEdges>())
				{
					new GameObject("Layout Edges").AddComponent<LayoutEdges>().body = found;
				}
			}
		}

		private void Start()
		{
			transform.SetParent(body.transform, false);
			gameObject.layer = body.gameObject.layer;
			group = transform;
			generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			string cellsPath = $"{Folder}/{body.bodyName} Cells.bytes";
			string packPath = $"{Folder}/{body.bodyName} Cells Plan.pack";
			if (!System.IO.File.Exists(cellsPath) || !System.IO.File.Exists(packPath))
			{
				Report = "The world layout isn't built (the World Layout window makes it)";
				enabled = false;
				return;
			}
			cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(cellsPath));
			reader = new CellPack.Reader(packPath);
			workerReader = new CellPack.Reader(packPath);
			wall = Graph("Field Wall");
			garden = Graph("Garden Wall");
			hedge = Graph("Hedge Line");
			track = FeatureGraph("World/Rail/Rail Track");
			viaductDeck = FeatureGraph("World/Rail/Rail Viaduct Deck");
			laneBridge = FeatureGraph("World/Rail/Lane Bridge");
			levelCrossing = FeatureGraph("World/Rail/Rail Level Crossing");
			pier = FeatureGraph("World/Rail/Rail Pier");
			// The trees' and signpost's graphs, loaded now while the game loads: the biggest takes a tenth of a second
			System.Diagnostics.Stopwatch loading = System.Diagnostics.Stopwatch.StartNew();
			foreach (string species in LaneSides.Species)
			{
				featureGraphs["Trees/" + species] = FeatureGraph("Trees/" + species);
			}
			featureGraphs["Props/Fingerpost"] = FeatureGraph("Props/Fingerpost");
			// The walls' and hedges' graphs warmed with a short stretch each, so the first one met in play isn't slow
			foreach (GeometryGraph graph in new[] { wall, garden, hedge, track, viaductDeck, laneBridge, levelCrossing })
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

		/// A boundary graph by name: from the asset database in the editor (a player build will want them in Resources,
		/// as World.WorldGraphs notes)
		private static GeometryGraph FeatureGraph(string path)
		{
#if UNITY_EDITOR
			return UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>($"Assets/GeometryNodes/{path}.asset");
#else
			return null;
#endif
		}

		private static GeometryGraph Graph(string graphName)
		{
#if UNITY_EDITOR
			return UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{GraphFolder}/{graphName}.asset");
#else
			return null;
#endif
		}

		private void Update()
		{
			if (!generator || cells == null)
			{
				return;
			}
			MergeDue();

			// The cells in line, a few steps at a time: no more than the frame's budget, at least one step
			System.Diagnostics.Stopwatch frame = System.Diagnostics.Stopwatch.StartNew();
			while (frame.Elapsed.TotalMilliseconds < Budget)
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
				bool more = building.MoveNext();
				bool collected = System.GC.CollectionCount(0) != collections;
				double ms = step.Elapsed.TotalMilliseconds;
				cellMs += ms;
				slowestStepMs = System.Math.Max(slowestStepMs, ms);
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
			}
			// With the fine ground, its cells are the ones built: gathered again whenever they change
			if (!ground && LayoutCellGround.Instance)
			{
				ground = LayoutCellGround.Instance;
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
			if (local.magnitude > body.radius + Highest)
			{
				return;
			}
			Vector3 direction = local.normalized;
			if (centre != Vector3.zero && Vector3.Angle(direction, centre) * Mathf.Deg2Rad * body.radius < Recentre)
			{
				return;
			}
			centre = direction;
			Gather(direction);
		}

		/// The cells within reach of a direction, nearest first: those not built go in line, those built and out of reach
		/// come down
		private void Gather(Vector3 direction)
		{
			float seedRadius = cells.Seeds[0].magnitude;
			Vector3 at = direction * seedRadius;
			int start = cells.CellAt(at);
			HashSet<int> near = new HashSet<int> { start };
			Queue<int> open = new Queue<int>();
			open.Enqueue(start);
			while (open.Count > 0)
			{
				int c = open.Dequeue();
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (!near.Contains(n) && Vector3.Distance(cells.Seeds[n], at) < Reach)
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

		/// A cell's edges taken down (its ways free to be built again by whichever cell reaches them next)
		private void TakeDown(int c)
		{
			if (c == buildingCell && building != null)
			{
				building = null;
			}
			if (built.TryGetValue(c, out GameObject holder) && holder)
			{
				pool?.TakeBack(holder.transform);
				if (mergedOf.TryGetValue(c, out List<Mesh> meshes))
				{
					merger.TakeBack(meshes);
				}
				else
				{
					MergedMeshes.DestroyMeshes(holder.transform, null);
				}
				Destroy(holder);
			}
			built.Remove(c);
			mergedOf.Remove(c);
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
			Vector3 at = cam ? body.transform.InverseTransformPoint(cam.transform.position).normalized * cells.Seeds[0].magnitude : Vector3.zero;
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
		private static readonly Color PathColour = new Color(0.62f, 0.55f, 0.42f);
		private static readonly Color PavingColour = new Color(0.86f, 0.84f, 0.78f);
		private static readonly Color VergeColour = new Color(0.30f, 0.50f, 0.22f);

		/// A town way's planted verge either side (m)
		private const float Verge = 1;

		/// The town's ways and verges built, by key, and each cell's (so they can be built again once it comes down)
		private readonly HashSet<string> builtWays = new HashSet<string>();
		private readonly Dictionary<int, List<string>> waysOf = new Dictionary<int, List<string>>();

		/// One cell's share of the lanes and their sides, under "Cell N": the paths of the lanes it owns (each lane by
		/// the lower-numbered of its two cells), its own borders along its sides, and the trees and signposts it owns
		/// A cell's plan read and laid out as points to ask the ground for: every piece's points along it (a path's three
		/// lines, a border's run), then the features'. Pure arithmetic on its own reader, so it runs on a worker thread
		private class Prepared
		{
			public CellPlan plan;
			public List<(string what, EdgeKind kind, int from, int count, float length)> pieces;
			public List<Vector3> directions;
			public int featureStart;

			/// The railway's runs: where its points are among the directions (so the ground under them is known), the
			/// track's height at each, whether the plan leaves the ground alone there (a viaduct or a tunnel), and on such a
			/// run which of its points stand on piers
			public List<(string what, int from, int count, float[] heights, bool structure, List<int> piers)> rails;

			/// Where the lanes cross rivers and railways: what each is, its points along the lane among the directions, and
			/// the width of the way it carries (and a level crossing's track height, as CellPiece.track)
			public List<(string what, LaneCrossing kind, int from, int count, float width, float track)> crossings;
		}

		private static Prepared Prepare(CellPack.Reader source, int cell)
		{
			CellPlan plan = source.Read(cell);
			float lane = plan.laneWidth > 0 ? plan.laneWidth : 4;
			int count = plan.corners.Length;

			// Every piece as points along it, their directions asked of the planet's height pass in one go
			List<(string what, EdgeKind kind, int from, int count, float length)> pieces = new List<(string, EdgeKind, int, int, float)>();
			List<Vector3> directions = new List<Vector3>();
			List<(string what, LaneCrossing kind, int from, int count, float width, float track)> crossings = new List<(string, LaneCrossing, int, int, float, float)>();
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
					directions.Add(plan.ToWorld(Vector2.Lerp(a, b, i / (float)(n - 1))).normalized);
				}
			}

			int paths = 0;
			int borders = 0;
			for (int k = 0; k < count; k++)
			{
				Vector2 a = plan.corners[k];
				Vector2 b = plan.corners[(k + 1) % count];
				Vector2 along = (b - a).normalized;
				Vector2 normal = new Vector2(-along.y, along.x);
				bool isLane = plan.edges[k] == EdgeKind.Lane;

				// The lane's path, by the lower-numbered cell: its two sides and its middle, from where it leaves one corner's
				// junction to where it meets the next's (the plan's lane ends: Junctions); a plan without them carries it on
				// half its width past each corner, the paths overlapping there
				if (isLane && cell < plan.neighbours[k])
				{
					Vector2 ends = plan.laneEnds != null ? plan.laneEnds[k] : new Vector2(-lane / 2, -lane / 2);
					Vector2 from = a + along * ends.x;
					Vector2 to = b - along * ends.y;
					// Broken at every crossing, which is a piece of its own: a bridge where it leaves the ground (over a river or a
					// cutting), a level crossing's panels over the rails on the level
					float length = (to - from).magnitude;
					List<(float start, float end)> gaps = new List<(float, float)>();
					foreach (CellCrossing crossing in plan.crossings)
					{
						if (crossing.edge != k)
						{
							continue;
						}
						float at = Vector2.Dot(crossing.centre - from, along);
						bool bridge = crossing.kind == LaneCrossing.Ford || crossing.kind == LaneCrossing.LaneBridge || crossing.kind == LaneCrossing.OverBridge;
						float half = bridge ? crossing.span / 2 : Mathf.Min(crossing.span, CrossingLength) / 2;
						float gapStart = Mathf.Max(0, at - half), gapEnd = Mathf.Min(length, at + half);
						if (gapEnd - gapStart < 1)
						{
							continue;
						}
						string name = bridge ? $"Bridge {crossings.Count + 1}" : crossing.kind == LaneCrossing.LevelCrossing ? $"Level crossing {crossings.Count + 1}" : null;
						if (name == null)
						{
							continue;
						}
						gaps.Add((gapStart, gapEnd));
						int n = Mathf.Max(2, Mathf.CeilToInt((gapEnd - gapStart) / (bridge ? 2 : 1)) + 1);
						crossings.Add((name, crossing.kind, directions.Count, n, lane, bridge ? float.NaN : WayCrossings.TrackAt(plan, crossing.centre)));
						for (int i = 0; i < n; i++)
						{
							directions.Add(plan.ToWorld(from + along * Mathf.Lerp(gapStart, gapEnd, i / (float)(n - 1))).normalized);
						}
					}
					gaps.Sort((x, y) => x.start.CompareTo(y.start));
					float laid = 0;
					for (int g = 0; g <= gaps.Count; g++)
					{
						float stop = g < gaps.Count ? gaps[g].start : length;
						if (stop - laid >= 1)
						{
							Vector2 p0 = from + along * laid, p1 = from + along * stop;
							int before = directions.Count;
							Along(p0 + normal * (lane / 2), p1 + normal * (lane / 2), $"Lane {++paths}", EdgeKind.Lane);
							if (directions.Count > before)
							{
								Along(p0, p1, "", EdgeKind.Lane);
								Along(p0 - normal * (lane / 2), p1 - normal * (lane / 2), "", EdgeKind.Lane);
							}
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
			// the town's cells is in both their plans; its key (where its middle is) lets it be built once
			int ways = 0;
			foreach (CellPath way in plan.paths)
			{
				Vector2 along = way.b - way.a;
				if (along.magnitude < 1)
				{
					continue;
				}
				Vector2 dir = along.normalized;
				Vector2 normal = new Vector2(-dir.y, dir.x);
				float half = way.width / 2;
				// From where it leaves the junction at one end to where it meets the next (the plan's ends: Junctions)
				Vector2 from = way.a + dir * way.trimA;
				Vector2 to = way.b - dir * way.trimB;
				Vector3 middle = plan.ToWorld((way.a + way.b) / 2);
				string key = $"{Mathf.RoundToInt(middle.x * 2)},{Mathf.RoundToInt(middle.y * 2)},{Mathf.RoundToInt(middle.z * 2)}";
				string name = way.kind switch { PathKind.Street => "Street", PathKind.Edge => "Edge path", _ => "Terrace path" };
				// Broken, verges too, at every crossing, which is a piece of its own as wide as the way and its verges: a bridge
				// over a river, a level crossing's panels over the rails on the level (over a tunnel or under a viaduct there
				// is nothing to do). The crossing is built by the cell its middle lies in
				List<(float start, float end)> gaps = new List<(float, float)>();
				foreach (WayCrossings.Meeting meeting in WayCrossings.Along(plan, from, to))
				{
					if (meeting.structure)
					{
						continue;
					}
					float at = Vector2.Dot(meeting.centre - way.a, dir);
					float reach = meeting.river ? meeting.span / 2 : Mathf.Min(meeting.span, CrossingLength) / 2;
					float gapStart = Mathf.Max(way.trimA, at - reach), gapEnd = Mathf.Min(along.magnitude - way.trimB, at + reach);
					if (gapEnd - gapStart < 1)
					{
						continue;
					}
					gaps.Add((gapStart, gapEnd));
					// (a street along the edge between two cells is in both their plans: the point is nudged the same way in
					// both, so only one of them owns it)
					Vector3 world = plan.ToWorld(meeting.centre);
					if (!WorldStreets.Inside(plan.corners, CellPlan.ToLocal(plan.seed, world + OwnerNudge)))
					{
						continue;
					}
					int n = Mathf.Max(2, Mathf.CeilToInt((gapEnd - gapStart) / (meeting.river ? 2 : 1)) + 1);
					crossings.Add(($"{(meeting.river ? "Bridge" : "Level crossing")} {crossings.Count + 1}", meeting.river ? LaneCrossing.LaneBridge : LaneCrossing.LevelCrossing, directions.Count, n, way.width + 2 * Verge, meeting.track));
					for (int i = 0; i < n; i++)
					{
						directions.Add(plan.ToWorld(way.a + dir * Mathf.Lerp(gapStart, gapEnd, i / (float)(n - 1))).normalized);
					}
				}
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
							int before = directions.Count;
							for (int o = 0; o < offsets.Length; o++)
							{
								Along(way.a + dir * laid + normal * offsets[o], way.a + dir * stop + normal * offsets[o], o == 0 ? label.Replace("#", $"#{part}") : "", EdgeKind.Lane);
								if (directions.Count == before)
								{
									break;
								}
							}
							part++;
						}
						if (g < gaps.Count)
						{
							laid = Mathf.Max(laid, gaps[g].end);
						}
					}
				}
				ways++;
				Lines(way.trimA, along.magnitude - way.trimB, new[] { half, 0, -half }, $"{name} {ways}|{key}#");
				foreach (float side in new[] { 1f, -1f })
				{
					// Each verge from where its side leaves a junction, so it neither runs into a crossing way's paving
					// nor stops short along a way running straight on
					float start = side > 0 ? way.vergeA.x : way.vergeA.y;
					float end = along.magnitude - (side > 0 ? way.vergeB.x : way.vergeB.y);
					Lines(start, end, new[] { side * half, side * (half + Verge) }, $"Verge {ways}|{key}#{(side > 0 ? "L" : "R")}");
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
				string place = junction.paved ? $"|j{Mathf.RoundToInt(node.x * 2)},{Mathf.RoundToInt(node.y * 2)},{Mathf.RoundToInt(node.z * 2)}" : "";
				pieces.Add(($"{(junction.paved ? "Street junction" : "Junction")} {++junctions}{place}", EdgeKind.Lane, directions.Count, junction.points.Length, 0));
				foreach (Vector2 p in junction.points)
				{
					directions.Add(plan.ToWorld(p).normalized);
				}
			}
			int featureStart = directions.Count;
			foreach (CellFeature feature in plan.features)
			{
				directions.Add(plan.ToWorld(feature.at).normalized);
			}
			// The railway, in runs of a few of the plan's points, each run's last point the next one's first so it carries on:
			// on its bed where the plan's ground edit sets its height (a cutting, a bank or the level), otherwise on a viaduct
			// or in a tunnel (told apart once the ground is known). Its points go after the features' among the directions
			List<(string what, int from, int count, float[] heights, bool structure, List<int> piers)> rails = new List<(string, int, int, float[], bool, List<int>)>();
			foreach (CellPiece piece in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null)
				{
					continue;
				}
				int n = piece.points.Length;
				int start = 0;
				while (start < n - 1)
				{
					bool structure = float.IsNaN(piece.editHeight[start]);
					int end = start;
					while (end + 1 < n && end - start + 1 < TrackRunPoints && float.IsNaN(piece.editHeight[end + 1]) == structure)
					{
						end++;
					}
					// Reaching one point into the next kind, so the track meets the deck where the line leaves its bed
					if (end + 1 < n && float.IsNaN(piece.editHeight[end + 1]) != structure)
					{
						end++;
					}
					if (end > start)
					{
						float[] runHeights = new float[end - start + 1];
						List<int> piers = new List<int>();
						for (int k = start; k <= end; k++)
						{
							runHeights[k - start] = piece.track[k];
							// A pier at every other plan point on the viaduct (20 m apart), a run's last left to the next run
							// but at the piece's end; none on a short span (a lane's underpass), which the deck carries alone
							if (structure && float.IsNaN(piece.editHeight[k]) && k % 2 == 0 && (k < end || k == n - 1) && Stretch(piece.editHeight, k) > ShortSpan)
							{
								piers.Add(k - start);
							}
						}
						rails.Add(($"{(structure ? "Viaduct" : "Track")} {rails.Count + 1}", directions.Count, runHeights.Length, runHeights, structure, piers));
						for (int k = start; k <= end; k++)
						{
							directions.Add(plan.ToWorld(piece.points[k]).normalized);
						}
					}
					// The next run starts where this one ends
					start = end > start ? end : end + 1;
				}
			}
			return new Prepared { plan = plan, pieces = pieces, directions = directions, featureStart = featureStart, rails = rails, crossings = crossings };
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
				yield return null;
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
			ComputeBuffer directionBuffer = new ComputeBuffer(directionArray.Length, sizeof(float) * 3);
			ComputeBuffer heightBuffer = new ComputeBuffer(directionArray.Length, sizeof(float));
			directionBuffer.SetData(directionArray);
			generator.body.shape.RequestPlannedHeights(directionBuffer, heightBuffer, got =>
			{
				heights = got;
				answered = true;
			});
			Spent(1);
			while (!answered)
			{
				yield return null;
			}
			part.Restart();
			directionBuffer.Release();
			heightBuffer.Release();
			if (heights == null)
			{
				Debug.LogWarning($"Layout edges: cell {cell}'s ground couldn't be read");
				yield break;
			}
			System.Threading.Tasks.Task edit = System.Threading.Tasks.Task.Run(() => LayoutGround.Edit(directionArray, heights));
			while (!edit.IsCompleted)
			{
				yield return null;
			}
			part.Restart();
			float scale = generator.BodyScale;
			Vector3[] points = new Vector3[directionArray.Length];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = directionArray[i] * (heights[i] * scale);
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
					yield return null;
				}
				part.Restart();
				if (!standing.IsFaulted)
				{
					for (int i = 0; i < points.Length; i++)
					{
						if (standing.Result[i] != Vector3.zero)
						{
							Vector3 at = unitToBody.MultiplyPoint3x4(standing.Result[i]);
							points[i] = at - at.normalized * Sink;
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
						string key = what.StartsWith("Verge") ? "v" + what.Substring(bar + 1) : what.Substring(bar + 1);
						label = what.Substring(0, bar);
						if (ground)
						{
							// (laid by every cell it lies over, each its own part, once each)
							if (!laidWays.Add(key))
							{
								continue;
							}
						}
						else
						{
							if (!builtWays.Add(key))
							{
								continue;
							}
							if (!waysOf.TryGetValue(cell, out List<string> keys))
							{
								waysOf[cell] = keys = new List<string>();
							}
							keys.Add(key);
						}
					}
					lastStep = $"cell {cell}, the path {label}";
					Color colour = StripColour(label);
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
					IEnumerator run = Run(holder.transform, kind == EdgeKind.Wall ? wall : kind == EdgeKind.Hedge ? hedge : garden, kind, points, from, n, what);
					while (run.MoveNext())
					{
						Spent(kind == EdgeKind.Hedge ? 4 : 3);
						yield return null;
						part.Restart();
					}
					Spent(kind == EdgeKind.Hedge ? 4 : 3);
					yield return null;
					part.Restart();
				}
			}
			// The railway at the plan's height: the track on its bed (cut or banked to it); where the plan leaves the ground
			// alone and the line is above it, a viaduct with piers down to the ground; below it, a tunnel (not built yet)
			// (the plan's track heights are metres above the base surface: as the height pass gives them, multiples of the
			// radius, then scaled to the body's space, as the ground's own points are)
			float bodyRadius = body.radius;
			float bodyScale = generator.BodyScale;
			foreach ((string what, int from, int count, float[] railHeights, bool structure, List<int> piers) in prepared.rails)
			{
				Vector3[] railPoints = new Vector3[count];
				float above = 0;
				for (int i = 0; i < count; i++)
				{
					railPoints[i] = directionArray[from + i] * ((1 + railHeights[i] / bodyRadius) * bodyScale);
					above += railPoints[i].magnitude - points[from + i].magnitude;
				}
				if (structure && above < 0)
				{
					continue;
				}
				GeometryGraph graph = structure ? viaductDeck : track;
				if (!graph)
				{
					continue;
				}
				lastStep = $"cell {cell}, {what}";
				IEnumerator run = Run(holder.transform, graph, EdgeKind.None, railPoints, 0, count, what);
				while (run.MoveNext())
				{
					Spent(3);
					yield return null;
					part.Restart();
				}
				if (structure && pier)
				{
					IEnumerator making = PierTemplate(holder);
					while (making.MoveNext())
					{
						yield return null;
					}
					part.Restart();
					foreach (int p in piers)
					{
						Pier(holder.transform, railPoints, p, points[from + p], $"Pier {p + 1} of {what}");
					}
				}
				Spent(3);
				yield return null;
				part.Restart();
			}
			// Where the lanes cross: a bridge from bank to bank (or rim to rim of a cutting), humped a little, on a pier
			// where it stands high over a long gap; a level crossing's panels on the ballast, ramped at their ends
			foreach ((string what, LaneCrossing kind, int from, int count, float width, float track) in prepared.crossings)
			{
				bool bridge = kind != LaneCrossing.LevelCrossing;
				GeometryGraph graph = bridge ? laneBridge : levelCrossing;
				if (!graph)
				{
					continue;
				}
				Vector3[] deck = new Vector3[count];
				float startHeight = points[from].magnitude, endHeight = points[from + count - 1].magnitude;
				float span = (points[from + count - 1] - points[from]).magnitude;
				float hump = Mathf.Min(MostHump, span * BridgeHump);
				for (int i = 0; i < count; i++)
				{
					float t = i / (float)(count - 1);
					// (a level crossing level at the track's bed, not the ground, which a river beside the line may have cut)
					float level = float.IsNaN(track) ? points[from + i].magnitude : (1 + track / bodyRadius) * bodyScale;
					float height = bridge ? Mathf.Lerp(startHeight, endHeight, t) + hump * 4 * t * (1 - t) : level - (i == 0 || i == count - 1 ? PanelTop : 0);
					deck[i] = directionArray[from + i] * height;
				}
				lastStep = $"cell {cell}, {what}";
				IEnumerator run = Run(holder.transform, graph, EdgeKind.None, deck, 0, count, what, width);
				while (run.MoveNext())
				{
					Spent(3);
					yield return null;
					part.Restart();
				}
				int middle = count / 2;
				if (bridge && span > PierFrom && pier && deck[middle].magnitude - points[from + middle].magnitude > LaneBridgeDepth + PierSink + 1)
				{
					IEnumerator making = PierTemplate(holder);
					while (making.MoveNext())
					{
						yield return null;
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
					yield return null;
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
						LaidStrip(holder.transform, laid, toBody, label);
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
				Vector3 forward = Vector3.ProjectOnPlane(plan.ToWorld(feature.at + facing) - plan.ToWorld(feature.at), at.normalized);
				string label = $"{(feature.kind == CellFeatureKind.Tree ? LaneSides.Species[feature.species] : "Signpost")} {f + 1}";
				// A tree or signpost not seen before: its graph evaluated on a worker (GraphJob), waited for a frame at a
				// time, its meshes made once into a template; every one after is a copy of it
				string key = FeatureKey(feature, label, out string graphName, out int variant);
				if (!templates.ContainsKey(key))
				{
					featureGraphs.TryGetValue(graphName, out GeometryGraph graph);
					lastStep = $"cell {cell}, starting {key}'s job";
					GraphJob job = graph ? GraphJob.Start(graph, new Dictionary<string, object> { ["Seed"] = variant + 1 }, Matrix4x4.identity, realise: true) : null;
					while (job != null && !job.IsDone)
					{
						yield return null;
					}
					part.Restart();
					lastStep = $"cell {cell}, {key}'s template";
					MakeTemplate(key, job != null && job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result) : null, holder.layer);
					yield return null;
					part.Restart();
				}
				lastStep = $"cell {cell}, feature {f + 1} ({feature.kind}, species {feature.species})";
				Feature(holder.transform, feature, at, forward, label);
				Spent(5);
				yield return null;
				part.Restart();
			}
		}

		/// A path's colour by what it is: a town's way paved, its verges planted, a lane rolled earth
		private static Color StripColour(string label)
		{
			if (label.StartsWith("Verge"))
			{
				return VergeColour;
			}
			return label.StartsWith("Street") || label.StartsWith("Edge") || label.StartsWith("Terrace") ? PavingColour : PathColour;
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
					string key = what.StartsWith("Verge") ? "v" + what.Substring(bar + 1) : what.Substring(bar + 1);
					label = what.Substring(0, bar);
					if (!laidWays.Add(key))
					{
						continue;
					}
				}
				strips.Add(($"{label} of cell {other}", StripColour(label), lines.ToArray(), n, directions));
			}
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
				if (lines.Length == 1)
				{
					// A junction's patch: a fan from its first point (the corner) round the rest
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
			renderer.sharedMaterial = GeometryOutput.DefaultMaterial;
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
					vertices[i * across + j] = at + at.normalized * PathLift;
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
			Vector3 up = (vertices[0] + vertices[1]).normalized;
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
			renderer.sharedMaterial = GeometryOutput.DefaultMaterial;
			// A strip lying on the ground casts no shadow worth drawing again for each of the sun's cascades
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			HumbleAbode.Appear.On(go);
		}

		/// A feature's template's name, with its graph and the variant (one of three, by its label)
		private static string FeatureKey(CellFeature feature, string label, out string graphName, out int variant)
		{
			variant = Mathf.Abs(label.GetHashCode()) % 3;
			graphName = feature.kind == CellFeatureKind.Tree ? "Trees/" + LaneSides.Species[feature.species] : "Props/Fingerpost";
			return graphName + variant;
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

		/// A tree or a signpost standing on the ground, turned to face along the lane: a copy of its template
		private void Feature(Transform holder, CellFeature feature, Vector3 at, Vector3 forward, string label)
		{
			string key = FeatureKey(feature, label, out string _, out int variant);
			if (!templates.TryGetValue(key, out GameObject template) || !template)
			{
				return;
			}
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(template, holder);
			go.name = label;
			go.transform.localPosition = at;
			go.transform.localRotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(at, Vector3.up), at.normalized);
			if (feature.kind == CellFeatureKind.Tree)
			{
				// The tree's graph is a metre tall: grown to its species' height, a little more or less for each
				go.transform.localScale = Vector3.one * (LaneSides.Heights[feature.species] * (0.9f + 0.1f * variant));
			}
			else
			{
				// A signpost's thin shadow isn't worth its cost
				foreach (Renderer part in go.GetComponentsInChildren<Renderer>())
				{
					part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				}
			}
			HumbleAbode.Appear.On(go);
		}



		/// How many plan points the stretch of viaduct round a point has (the plan leaving the ground alone)
		private static int Stretch(float[] editHeight, int at)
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

		/// A stretch of viaduct this many plan points long or shorter stands on no piers
		private const int ShortSpan = 3;

		/// The pier's template, made the first time a pier is wanted
		private IEnumerator PierTemplate(GameObject holder)
		{
			if (templates.ContainsKey("Rail Pier"))
			{
				yield break;
			}
			GraphJob job = GraphJob.Start(pier, new Dictionary<string, object>(), Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return null;
			}
			MakeTemplate("Rail Pier", job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result) : null, holder.layer);
		}

		/// A viaduct's pier under the deck at one of its points, a copy of the pier template (a metre tall) stretched down
		/// to the ground and into it, turned across the line
		private void Pier(Transform holder, Vector3[] line, int at, Vector3 ground, string label, float depth = DeckDepth)
		{
			if (!templates.TryGetValue("Rail Pier", out GameObject template) || !template)
			{
				return;
			}
			Vector3 up = line[at].normalized;
			Vector3 top = line[at] - up * depth;
			float height = top.magnitude - ground.magnitude + PierSink;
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

		/// A wall, fence or hedge swept along its points, in a frame standing at its middle (up from the planet): its graph
		/// evaluated on a worker (GraphJob), waited for a frame at a time, then its meshes made here
		private IEnumerator Run(Transform holder, GeometryGraph graph, EdgeKind kind, Vector3[] points, int from, int count, string label, float width = 0)
		{
			Vector3 middle = (points[from] + points[from + count - 1]) / 2;
			Quaternion frame = Quaternion.LookRotation(Vector3.ProjectOnPlane(points[from + count - 1] - points[from], middle.normalized), middle.normalized);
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
			GraphJob job = GraphJob.Start(graph, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return null;
			}
			if (job.Result == null || job.Failure != null || !holder)
			{
				yield break;
			}
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.transform.localPosition = middle;
			go.transform.localRotation = frame;
			GeometryOutput.From(job.Result).Build(go.transform, null, colliders: true, layer: go.layer);
			HumbleAbode.Appear.On(go);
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
				mergedOf[cell] = merger.Merge(holder.transform, t => pool != null && pool.Holds(t));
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
