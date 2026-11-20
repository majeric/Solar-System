using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Layout
{
	/// The rivers painted on a planet's far ground (docs/cell-loading-plan.md, section 3; the shader's half is
	/// Assets/Rendering/URP/FarWater.hlsl). Past the fine ground a river has only the channel the ground edits carve in the
	/// planet's heights, so the ground's own shader paints the water there. This gives it what it needs, from what the game
	/// already loads (the ground edits' river lines: no bake, and no baked file is touched): for every cell the stretches
	/// of river whose water reaches it, as two small textures on the planet's terrain material. The planet's tiles know each
	/// triangle's cell, so a pixel looks only at its own cell's few stretches.
	///
	/// The water's width and colour are the real water's (LayoutRivers: the channel, 0.6 of its banks and 0.3 m; what it
	/// carries from WaterCharacter), so the two agree where the fine ground and its water take over. Worked out once on a
	/// worker as the game loads; nothing each frame but a look at whether the planet's material is still the one given
	public class FarWater : MonoBehaviour
	{
		/// Set false to leave the far ground unpainted
		public static bool Enabled = true;

		/// The most points of river a cell's pixels look at (FarWater.hlsl's FAR_WATER_MOST: keep the two the same). A cell
		/// with more keeps its widest stretches
		public const int Most = 48;

		/// A tile's triangle belongs to the cell its middle lies in, so its far corner can lie this far inside the next cell
		/// (m; the planet's triangles are about 18 m): a stretch is given to every cell its water comes this near
		private const float LabelReach = 20;

		/// A point of a course is left out where the line without it passes within this of it (m), and its width within
		/// this (m): a course has a point every 10 m, far more than its bends need from a kilometre off
		private const float Tolerance = 0.75f, HalfTolerance = 0.5f;

		/// The textures are this many texels wide (the cells' as PlanetRenderTiles' hidden cells)
		private const int CellsWidth = 256, CourseWidth = 256;

		private static readonly int PaintId = Shader.PropertyToID("_RiverPaint");
		private static readonly int RadiusId = Shader.PropertyToID("_RiverRadius");
		private static readonly int CellsId = Shader.PropertyToID("_RiverCells");
		private static readonly int CourseId = Shader.PropertyToID("_RiverCourse");

		/// World Water's colours, and the ground's names for them
		private static readonly (string water, string ground)[] Colours =
		{
			("_Deep", "_RiverDeep"), ("_Shallow", "_RiverShallow"), ("_SiltDeep", "_RiverSiltDeep"), ("_SiltShallow", "_RiverSiltShallow"),
			("_PeatDeep", "_RiverPeatDeep"), ("_PeatShallow", "_RiverPeatShallow"), ("_MilkDeep", "_RiverMilkDeep"), ("_MilkShallow", "_RiverMilkShallow"),
		};

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		public string Report { get; private set; } = "";

		/// The body this paints
		public ILayoutHost host;

		private CelestialBody body;

		/// Every cell's stretches, as the worker leaves them: each cell's start and count (two numbers a cell), and each
		/// point's direction in the body's frame with its packed width and colour
		private sealed class Lists
		{
			public float[] cells;
			public readonly List<Vector3> directions = new List<Vector3>();
			public readonly List<float> packed = new List<float>();
			public int riverCells;
			public int cut;
			public int most;
		}

		/// A run of a river's points whose water reaches one cell
		private struct Run
		{
			public LineEdit line;
			public float[] waterHalf;
			public int first;
			public int last;
			public float widest;
		}

		private Task<Lists> working;
		private Lists lists;
		private Texture2D cellsTexture;
		private Texture2D courseTexture;
		private Material painted;
		private readonly List<(int id, Color colour)> waterColours = new List<(int, Color)>();

		/// The other materials that draw each body's ground and are to paint its rivers too (Also): the fine ground's own copy,
		/// which the border ring's pieces draw with. Kept by body, since a copy may be made before this is
		private static readonly Dictionary<CelestialBody, List<Material>> Others = new Dictionary<CelestialBody, List<Material>>();
		private bool othersChanged;

		/// The number a border piece's vertices carry in the crops' channel (uv2.z) for the ground to paint a cell's rivers on
		/// it: nought and one are taken (no crop, a field), so a cell's number and two
		public static float BorderMark(int cell) => cell + 2;

		/// Another material drawing a body's ground (a copy of its terrain material) is to paint its rivers too, now if they
		/// are ready and otherwise when they are. Main thread
		public static void Also(CelestialBody body, Material material)
		{
			if (!body || !material)
			{
				return;
			}
			if (!Others.TryGetValue(body, out List<Material> list))
			{
				Others[body] = list = new List<Material>();
			}
			list.RemoveAll(m => !m);
			if (!list.Contains(material))
			{
				list.Add(material);
			}
			foreach (FarWater water in body.GetComponentsInChildren<FarWater>())
			{
				water.othersChanged = true;
			}
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			// (the bodies with rivers: the ring's ground edits hold none, and LayoutRivers builds none there)
			Others.Clear();
			foreach (ILayoutHost host in LayoutHosts.All())
			{
				if (!host.Body.GetComponentInChildren<FarWater>())
				{
					FarWater made = new GameObject("Far Water").AddComponent<FarWater>();
					made.host = host;
					made.body = host.Body;
				}
			}
		}

		private void Start()
		{
			transform.SetParent(body.transform, false);
			gameObject.layer = body.gameObject.layer;
			string cellsPath = $"{Folder}/{body.bodyName} Cells.bytes";
			string editsPath = $"{Folder}/{body.bodyName} Ground Edits.bytes";
			if (!System.IO.File.Exists(cellsPath) || !System.IO.File.Exists(editsPath))
			{
				Stop("The world layout isn't built (the World Layout window makes it)");
				return;
			}
			if (!SystemInfo.SupportsTextureFormat(TextureFormat.RGFloat) || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat))
			{
				Stop("No float textures here: the far ground's rivers are left unpainted");
				return;
			}
			List<LineEdit> rivers = new List<LineEdit>();
			try
			{
				foreach (LineEdit line in WorldGroundEdits.FromBytes(System.IO.File.ReadAllBytes(editsPath)).Lines)
				{
					if (!line.railway && line.points.Length >= 2)
					{
						rivers.Add(line);
					}
				}
			}
			catch (System.Exception e) when (e is System.IO.IOException || e is System.IO.InvalidDataException)
			{
				Stop($"The ground edits can't be read ({e.Message})");
				return;
			}
			if (rivers.Count == 0)
			{
				Stop("No rivers in the ground edits");
				return;
			}
			ISurface surface = host.Surface;
			working = Task.Run(() => Work(cellsPath, surface, rivers));
		}

		private void Stop(string why)
		{
			Report = why;
			enabled = false;
		}

		private void Update()
		{
			if (lists == null)
			{
				if (working == null || !working.IsCompleted)
				{
					return;
				}
				if (working.IsFaulted || working.Result == null)
				{
					Debug.LogWarning($"Far water: {body.bodyName}'s rivers couldn't be laid out: {working.Exception?.GetBaseException()}");
					Stop("The rivers couldn't be laid out");
					return;
				}
				lists = working.Result;
				working = null;
			}
			if (!host.Ready)
			{
				return;
			}
			Material material = host.NearGround.Material;
			if (!material)
			{
				return;
			}
			if (!cellsTexture && !MakeTextures())
			{
				return;
			}
			// The planet makes its material again when its ground is made again: the new one is given the rivers too
			if (material != painted || material.GetTexture(CellsId) != cellsTexture)
			{
				painted = material;
				Paint(material);
				othersChanged = true;
			}
			if (othersChanged)
			{
				othersChanged = false;
				if (Others.TryGetValue(body, out List<Material> others))
				{
					foreach (Material other in others)
					{
						if (other)
						{
							Paint(other);
						}
					}
				}
			}
		}

		private void OnDestroy()
		{
			if (painted && painted.HasProperty(PaintId))
			{
				painted.SetFloat(PaintId, 0);
			}
			if (cellsTexture)
			{
				Destroy(cellsTexture);
			}
			if (courseTexture)
			{
				Destroy(courseTexture);
			}
		}

		/// The rivers on a material of the ground's shader (one without the shader's river properties is left alone)
		private void Paint(Material material)
		{
			if (!material.HasProperty(PaintId) || !material.HasProperty(CellsId) || !material.HasProperty(CourseId))
			{
				Report = $"{material.shader.name} paints no rivers";
				return;
			}
			material.SetTexture(CellsId, cellsTexture);
			material.SetTexture(CourseId, courseTexture);
			material.SetFloat(RadiusId, body.radius);
			foreach ((int id, Color colour) in waterColours)
			{
				material.SetColor(id, colour);
			}
			material.SetFloat(PaintId, 1);
		}

		/// The two textures from the worker's lists, the points turned into the frame the planet's meshes are in. False
		/// if the planet's frame can't be read yet
		private bool MakeTextures()
		{
			Matrix4x4 bodyToUnit = host.NearGround.UnitToBody.inverse;
			if (float.IsNaN(bodyToUnit.m00) || float.IsInfinity(bodyToUnit.m00))
			{
				return false;
			}
			int cellRows = Mathf.Max(1, lists.cells.Length / 2 / CellsWidth);
			cellsTexture = new Texture2D(CellsWidth, cellRows, TextureFormat.RGFloat, false, true)
				{ name = "River Cells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
			cellsTexture.SetPixelData(lists.cells, 0);
			cellsTexture.Apply(false, true);

			int count = lists.directions.Count;
			int courseRows = Mathf.Max(1, (count + CourseWidth - 1) / CourseWidth);
			float[] course = new float[CourseWidth * courseRows * 4];
			for (int i = 0; i < count; i++)
			{
				Vector3 direction = bodyToUnit.MultiplyVector(lists.directions[i]).normalized;
				course[i * 4] = direction.x;
				course[i * 4 + 1] = direction.y;
				course[i * 4 + 2] = direction.z;
				course[i * 4 + 3] = lists.packed[i];
			}
			courseTexture = new Texture2D(CourseWidth, courseRows, TextureFormat.RGBAFloat, false, true)
				{ name = "River Courses", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
			courseTexture.SetPixelData(course, 0);
			courseTexture.Apply(false, true);

			// The real water's colours, from the shader LayoutRivers makes its material of
			waterColours.Clear();
			Shader waterShader = Shader.Find("HumbleAbode/World Water");
			if (waterShader)
			{
				Material made = new Material(waterShader);
				foreach ((string water, string ground) in Colours)
				{
					if (made.HasProperty(water))
					{
						waterColours.Add((Shader.PropertyToID(ground), made.GetColor(water)));
					}
				}
				Destroy(made);
			}
			Report = $"{lists.riverCells:N0} cells with rivers, {count:N0} points, at most {lists.most} a cell" + (lists.cut > 0 ? $"; {lists.cut} cells over {Most} points kept their widest" : "");
			Debug.Log($"Far water: {body.bodyName}: {Report}");
			return true;
		}

		// ------------------------------------------------------------------ the worker

		/// How far from its middle a river's water reaches at one of its points (m), as LayoutRivers lays it
		private static float WaterHalf(LineEdit line, int i) => line.half[i] + line.sides[i] * LayoutRivers.WaterUpTheBanks + 0.3f;

		/// Every cell's stretches of river. Pure arithmetic on the layout's files: safe on a worker
		private static Lists Work(string cellsPath, ISurface surface, List<LineEdit> rivers)
		{
			WorldCells cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(cellsPath));
			cells.Surface = surface;
			List<Run>[] runs = new List<Run>[cells.Count];
			Dictionary<LineEdit, Vector2[]> carried = new Dictionary<LineEdit, Vector2[]>();
			foreach (LineEdit line in rivers)
			{
				int n = line.points.Length;
				float[] waterHalf = new float[n];
				Vector2[] carries = new Vector2[n];
				for (int i = 0; i < n; i++)
				{
					waterHalf[i] = WaterHalf(line, i);
					// (the water's level as LayoutRivers gives it to the same sum: its bed and the water's depth)
					float level = float.IsNaN(line.height[i]) ? 0 : line.height[i] + LayoutRivers.WaterDepth;
					carries[i] = WaterCharacter.At(line.points[i].normalized, level);
				}
				carried[line] = carries;

				// The cells each segment's water reaches, then each cell's runs of segments one after another
				SortedDictionary<int, List<int>> segmentsOf = new SortedDictionary<int, List<int>>();
				for (int s = 0; s < n - 1; s++)
				{
					float reach = Mathf.Max(waterHalf[s], waterHalf[s + 1]) + LabelReach;
					foreach (int c in WorldGroundEdits.Reached(cells, line.points[s], line.points[s + 1], reach))
					{
						if (!segmentsOf.TryGetValue(c, out List<int> list))
						{
							segmentsOf[c] = list = new List<int>();
						}
						list.Add(s);
					}
				}
				foreach (KeyValuePair<int, List<int>> entry in segmentsOf)
				{
					List<int> segments = entry.Value;
					int begin = 0;
					while (begin < segments.Count)
					{
						int end = begin;
						while (end + 1 < segments.Count && segments[end + 1] == segments[end] + 1)
						{
							end++;
						}
						Run run = new Run { line = line, waterHalf = waterHalf, first = segments[begin], last = segments[end] + 1 };
						for (int i = run.first; i <= run.last; i++)
						{
							run.widest = Mathf.Max(run.widest, waterHalf[i]);
						}
						(runs[entry.Key] ??= new List<Run>()).Add(run);
						begin = end + 1;
					}
				}
			}

			int rows = (cells.Count + CellsWidth - 1) / CellsWidth;
			Lists lists = new Lists { cells = new float[CellsWidth * Mathf.Max(1, rows) * 2] };
			List<int> kept = new List<int>();
			for (int c = 0; c < cells.Count; c++)
			{
				if (runs[c] == null)
				{
					continue;
				}
				// The widest first: they are what is seen from far, should the cell hold more than a pixel may look at
				runs[c].Sort((a, b) => b.widest.CompareTo(a.widest));
				int start = lists.directions.Count;
				foreach (Run run in runs[c])
				{
					int room = Most - (lists.directions.Count - start);
					if (room < 2)
					{
						lists.cut++;
						break;
					}
					Simplify(run, kept);
					int take = Mathf.Min(kept.Count, room);
					if (take < kept.Count)
					{
						lists.cut++;
					}
					Vector2[] carries = carried[run.line];
					for (int k = 0; k < take; k++)
					{
						int i = kept[k];
						lists.directions.Add(run.line.points[i].normalized);
						lists.packed.Add(Packed(run.waterHalf[i], carries[i], k == 0));
					}
				}
				int count = lists.directions.Count - start;
				lists.cells[c * 2] = start;
				lists.cells[c * 2 + 1] = count;
				lists.riverCells++;
				lists.most = Mathf.Max(lists.most, count);
			}
			return lists;
		}

		/// A point's width and colour in one number, as FarWater.hlsl takes it apart: the half width in 32nds of a metre
		/// (12 bits), what the water carries in 63rds (6 bits each), and one; negative where a stretch starts. A whole number
		/// under 2^24, which a float holds exactly
		private static float Packed(float waterHalf, Vector2 carried, bool starts)
		{
			int half = Mathf.Clamp(Mathf.RoundToInt(waterHalf * 32), 1, 4095);
			int x = Mathf.Clamp(Mathf.RoundToInt(carried.x * 63), 0, 63);
			int y = Mathf.Clamp(Mathf.RoundToInt(carried.y * 63), 0, 63);
			int packed = half + 4096 * (x + 64 * y) + 1;
			return starts ? -packed : packed;
		}

		/// The points of a run worth keeping (Douglas and Peucker's way): its ends, and between two kept points the one the
		/// straight line between them misses by most, in place or in width, while that is more than the tolerance
		private static void Simplify(Run run, List<int> kept)
		{
			kept.Clear();
			Vector3[] points = run.line.points;
			Stack<(int, int)> spans = new Stack<(int, int)>();
			spans.Push((run.first, run.last));
			kept.Add(run.first);
			kept.Add(run.last);
			while (spans.Count > 0)
			{
				(int first, int last) = spans.Pop();
				if (last - first < 2)
				{
					continue;
				}
				Vector3 a = points[first];
				Vector3 ab = points[last] - a;
				float worst = 1;
				int at = -1;
				for (int i = first + 1; i < last; i++)
				{
					float t = Mathf.Clamp01(Vector3.Dot(points[i] - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
					float off = Vector3.Distance(a + ab * t, points[i]) / Tolerance;
					float wide = Mathf.Abs(run.waterHalf[i] - Mathf.Lerp(run.waterHalf[first], run.waterHalf[last], t)) / HalfTolerance;
					float miss = Mathf.Max(off, wide);
					if (miss > worst)
					{
						worst = miss;
						at = i;
					}
				}
				if (at >= 0)
				{
					kept.Add(at);
					spans.Push((first, at));
					spans.Push((at, last));
				}
			}
			kept.Sort();
		}
	}
}
