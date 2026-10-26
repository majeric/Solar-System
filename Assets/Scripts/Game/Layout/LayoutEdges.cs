using System.Collections.Generic;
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
	/// within Reach of the camera are built, one each frame, nearest first; cells left behind are taken down
	public class LayoutEdges : MonoBehaviour
	{
		/// Set false to leave the edges unbuilt
		public static bool Enabled = true;

		/// How far round the camera cells are built (m), how far it moves before the set is worked out again (m), how far
		/// apart a wall's points follow the ground (m), and how many cells are built a frame
		private const float Reach = 300, Recentre = 60, Step = 4;
		private const int CellsPerFrame = 1;

		/// A hedge's pieces are about this long (m), each standing on the ground at its middle
		private const float HedgePiece = 6;

		/// A lane's path follows the ground every so many metres (the fine ground's grid), lifted this much off it (m)
		private const float PathStep = 2, PathLift = 0.12f;

		/// Above this height over the planet's radius (m), nothing is built
		private const float Highest = 1500;

		private const string Folder = "Assets/Generated/Layout";
		private const string GraphFolder = "Assets/GeometryNodes/Boundaries";

		public string Report { get; private set; } = "";

		private CelestialBody body;
		private CelestialBodyGenerator generator;
		private WorldCells cells;
		private CellPack.Reader reader;
		private GeometryGraph wall;
		private GeometryGraph garden;
		private GeometryGraph hedge;
		private readonly Dictionary<int, GameObject> built = new Dictionary<int, GameObject>();
		private readonly List<int> waiting = new List<int>();
		private readonly Dictionary<int, GeometryOutput> hedgePieces = new Dictionary<int, GeometryOutput>();
		private readonly Dictionary<string, GeometryOutput> features = new Dictionary<string, GeometryOutput>();
		private Vector3 centre;
		private float nextCheck;
		private int cellsMade;
		private double slowestMs;
		private double totalMs;
		private Transform group;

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
			wall = Graph("Field Wall");
			garden = Graph("Garden Wall");
			hedge = Graph("Hedge Run");
			if (!wall || !garden || !hedge)
			{
				Report = $"The boundary graphs aren't saved in {GraphFolder} (BoundaryGraphs.CreateAll)";
				Debug.LogWarning("Layout edges: " + Report);
				enabled = false;
			}
		}

		/// A boundary graph by name: from the asset database in the editor (a player build will want them in Resources,
		/// as World.WorldGraphs notes)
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
			for (int n = 0; n < CellsPerFrame && waiting.Count > 0; n++)
			{
				int cell = waiting[0];
				waiting.RemoveAt(0);
				if (!built.ContainsKey(cell))
				{
					System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
					built[cell] = Build(cell);
					double ms = timer.Elapsed.TotalMilliseconds;
					cellsMade++;
					totalMs += ms;
					slowestMs = System.Math.Max(slowestMs, ms);
					Report = $"{built.Count} cells' edges built, {waiting.Count} waiting; {cellsMade} made, {totalMs / cellsMade:F1} ms a cell on average, the slowest {slowestMs:F1} ms";
				}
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
				if (built[c])
				{
					Destroy(built[c]);
				}
				built.Remove(c);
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

		/// The colour of a lane's path: rolled earth and gravel
		private static readonly Color PathColour = new Color(0.62f, 0.55f, 0.42f);

		/// One cell's share of the lanes and their sides, under "Cell N": the paths of the lanes it owns (each lane by
		/// the lower-numbered of its two cells), its own borders along its sides, and the trees and signposts it owns
		private GameObject Build(int cell)
		{
			CellPlan plan = reader.Read(cell);
			GameObject holder = new GameObject($"Cell {cell}") { layer = gameObject.layer };
			holder.transform.SetParent(group, false);
			float lane = plan.laneWidth > 0 ? plan.laneWidth : 4;
			int count = plan.corners.Length;

			// Every piece as points along it, their directions asked of the planet's height pass in one go
			List<(string what, EdgeKind kind, int from, int count, float length)> pieces = new List<(string, EdgeKind, int, int, float)>();
			List<Vector3> directions = new List<Vector3>();
			void Along(Vector2 a, Vector2 b, string what, EdgeKind kind)
			{
				float length = (b - a).magnitude;
				if (length < 1)
				{
					return;
				}
				float step = kind == EdgeKind.Lane ? PathStep : Step;
				int n = kind == EdgeKind.Hedge ? Mathf.Max(1, Mathf.RoundToInt(length / HedgePiece)) : Mathf.Max(1, Mathf.CeilToInt(length / step)) + 1;
				pieces.Add((what, kind, directions.Count, n, length));
				for (int i = 0; i < n; i++)
				{
					float s = kind == EdgeKind.Hedge ? (i + 0.5f) / n : i / (float)(n - 1);
					directions.Add(plan.ToWorld(Vector2.Lerp(a, b, s)).normalized);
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
				// Into this cell: toward its seed, the frame's origin
				Vector2 inward = Vector2.Dot(-a, normal) >= 0 ? normal : -normal;
				bool isLane = plan.edges[k] == EdgeKind.Lane;

				// The lane's path, by the lower-numbered cell: its two sides and its middle, carried on half its width past
				// each corner so the paths meeting there overlap and the way runs on unbroken
				if (isLane && cell < plan.neighbours[k])
				{
					Vector2 from = a - along * (lane / 2);
					Vector2 to = b + along * (lane / 2);
					int before = directions.Count;
					Along(from + normal * (lane / 2), to + normal * (lane / 2), $"Lane {++paths}", EdgeKind.Lane);
					if (directions.Count > before)
					{
						Along(from, to, "", EdgeKind.Lane);
						Along(from - normal * (lane / 2), to - normal * (lane / 2), "", EdgeKind.Lane);
					}
				}

				// This cell's border on its side: back from the path along a lane, on the edge between two fields; kept
				// short of the corners by as much, so it never stands across another lane's path
				EdgeSide side = plan.sides != null ? plan.sides[k] : null;
				if (side == null || side.kind == EdgeKind.None)
				{
					continue;
				}
				float back = isLane ? lane / 2 + 0.8f : 0;
				float trim = isLane ? lane / 2 + 0.8f : 0.5f;
				Vector2 start = a + inward * back + along * trim;
				Vector2 end = b + inward * back - along * trim;
				if (Vector2.Dot(end - start, along) <= 1)
				{
					continue;
				}
				foreach (Vector2 run in side.runs)
				{
					Along(Vector2.Lerp(start, end, run.x), Vector2.Lerp(start, end, run.y), $"{side.kind} {++borders}", side.kind);
				}
			}
			int featureStart = directions.Count;
			foreach (CellFeature feature in plan.features)
			{
				directions.Add(plan.ToWorld(feature.at).normalized);
			}
			if (directions.Count == 0)
			{
				return holder;
			}

			// The ground at every point (metres from the planet's centre), then each piece
			Vector3[] points = Ground(directions);
			for (int p = 0; p < pieces.Count; p++)
			{
				(string what, EdgeKind kind, int from, int n, float length) = pieces[p];
				if (kind == EdgeKind.Lane)
				{
					// A path is three lines of points, a side, its middle and the other side, one after another
					(string _, EdgeKind _, int middle, int _, float _) = pieces[++p];
					(string _, EdgeKind _, int other, int _, float _) = pieces[++p];
					Path(holder.transform, points, new[] { from, middle, other }, n, what);
				}
				else if (kind == EdgeKind.Hedge)
				{
					Hedge(holder.transform, points, from, n, length / n, what);
				}
				else
				{
					Run(holder.transform, kind == EdgeKind.Wall ? wall : garden, kind, points, from, n, what);
				}
			}
			for (int f = 0; f < plan.features.Count; f++)
			{
				CellFeature feature = plan.features[f];
				Vector3 at = points[featureStart + f];
				Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
				Vector3 forward = Vector3.ProjectOnPlane(plan.ToWorld(feature.at + facing) - plan.ToWorld(feature.at), at.normalized);
				Feature(holder.transform, feature, at, forward, $"{(feature.kind == CellFeatureKind.Tree ? LaneSides.Species[feature.species] : "Signpost")} {f + 1}");
			}
			return holder;
		}

		/// A lane's path: a strip over its lines of points (a side, its middle, the other side), lifted a little off the
		/// ground so the ground under it doesn't show through
		private void Path(Transform holder, Vector3[] points, int[] lines, int n, string label)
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
					colours[i * across + j] = PathColour;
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
			go.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
		}

		/// A tree or a signpost standing on the ground, turned to face along the lane
		private void Feature(Transform holder, CellFeature feature, Vector3 at, Vector3 forward, string label)
		{
			int variant = Mathf.Abs(label.GetHashCode()) % 3;
			string graphName = feature.kind == CellFeatureKind.Tree ? "Trees/" + LaneSides.Species[feature.species] : "Props/Fingerpost";
			string key = graphName + variant;
			if (!features.TryGetValue(key, out GeometryOutput output))
			{
				GeometryGraph graph = null;
#if UNITY_EDITOR
				graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>($"Assets/GeometryNodes/{graphName}.asset");
#endif
				output = graph ? graph.Build(new Dictionary<string, object> { ["Seed"] = variant + 1 }) : null;
				features[key] = output;
			}
			if (output == null)
			{
				return;
			}
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.transform.localPosition = at;
			go.transform.localRotation = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(at, Vector3.up), at.normalized);
			if (feature.kind == CellFeatureKind.Tree)
			{
				// The tree's graph is a metre tall: grown to its species' height, a little more or less for each
				go.transform.localScale = Vector3.one * (LaneSides.Heights[feature.species] * (0.9f + 0.1f * variant));
			}
			output.Build(go.transform, null, colliders: true, layer: go.layer);
		}

		/// The ground under each direction (body-local, metres), read from the planet's height pass on the GPU
		private Vector3[] Ground(List<Vector3> directions)
		{
			CelestialBodyShape shape = generator.body.shape;
			ComputeBuffer buffer = null;
			Vector3[] points = new Vector3[directions.Count];
			try
			{
				// (the first dispatch after a while can read back zeros, so one first: PatchGround.ReadTrue)
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				ComputeHelper.CreateStructuredBuffer(ref buffer, directions.ToArray());
				float[] heights = shape.CalculateHeights(buffer);
				for (int i = 0; i < points.Length; i++)
				{
					points[i] = directions[i] * (heights[i] * generator.BodyScale);
				}
			}
			finally
			{
				ComputeHelper.Release(buffer);
			}
			return points;
		}

		/// A wall or fence swept along its points, in a frame standing at its middle (up from the planet)
		private void Run(Transform holder, GeometryGraph graph, EdgeKind kind, Vector3[] points, int from, int count, string label)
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
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.transform.localPosition = middle;
			go.transform.localRotation = frame;
			graph.Build(inputs).Build(go.transform, null, colliders: true, layer: go.layer);
		}

		/// A hedge in pieces, each standing on the ground at its middle and turned along the edge (the graph builds a
		/// piece across x, centred)
		private void Hedge(Transform holder, Vector3[] points, int from, int count, float piece, string label)
		{
			int key = Mathf.RoundToInt(piece * 4);
			if (!hedgePieces.TryGetValue(key, out GeometryOutput output))
			{
				output = hedge.Build(new Dictionary<string, object> { ["Length"] = key / 4f + 0.1f });
				hedgePieces[key] = output;
			}
			GameObject run = new GameObject(label) { layer = holder.gameObject.layer };
			run.transform.SetParent(holder, false);
			for (int i = 0; i < count; i++)
			{
				Vector3 at = points[from + i];
				Vector3 along = count > 1 ? points[from + Mathf.Min(i + 1, count - 1)] - points[from + Mathf.Max(i - 1, 0)] : Vector3.Cross(at, Vector3.up);
				Vector3 up = at.normalized;
				Vector3 x = Vector3.ProjectOnPlane(along, up).normalized;
				GameObject go = new GameObject($"Piece {i + 1}") { layer = run.layer };
				go.transform.SetParent(run.transform, false);
				go.transform.localPosition = at;
				go.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(x, up), up);
				output.Build(go.transform, null, colliders: true, layer: go.layer);
			}
		}

		private void OnDestroy()
		{
			reader?.Dispose();
		}
	}
}
