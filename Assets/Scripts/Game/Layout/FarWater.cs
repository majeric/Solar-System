using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Layout
{
	/// The rivers and lakes painted on a planet's ground past its fine ground (docs/cell-loading-plan.md, section 3; the
	/// shader's half is Assets/Rendering/URP/FarWater.hlsl). Out there a river has only the channel the ground edits carve
	/// in the planet's heights and a lake only its hollow, so the ground's own shader paints the water. This gives it what
	/// it needs, from what the game already loads (the ground edits' river lines and the lakes: no bake, and no baked file
	/// is touched), as four textures on the planet's terrain material:
	///
	/// for the meshes that know their triangles' cells (the planet's tiles, the fine ground's border ring), every cell's
	/// stretches of river and its lake's surface, so a pixel looks only at its own cell's and the water is sharp;
	///
	/// for those that don't (the coarse tiles past 8 km, the far mesh), a mask over the cube's six faces of how much of
	/// each 9 m of ground is water, read by direction, with a far coarser one of what the water carries: a river thinner
	/// than a pixel fades by its width, and lakes and wide rivers read to the horizon and from orbit. One mask could not
	/// serve the near ground too: a 6 m river a kilometre off is six pixels wide and less than a texel.
	///
	/// The water's width and colour are the real water's (LayoutRivers: the channel, 0.6 of its banks and 0.3 m; a lake
	/// where its ground stands below its surface; what each carries from WaterCharacter), so the two agree where the fine
	/// ground and its water take over. Worked out once on a worker as the game loads; nothing each frame but a look at
	/// whether the planet's material is still the one given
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

		/// The mask's texels across each face of the cube (about 9 m each on Humble Abode; half as many where a texture
		/// can't be six times as wide), and the tint's (about 150 m: what water carries changes over a kilometre)
		private const int MaskFace = 1024, TintFace = 64;

		/// A lake's triangle is tried at this many points a texel each way for how much of the texel is under water
		private const int LakeSamples = 4;

		private static readonly int PaintId = Shader.PropertyToID("_RiverPaint");
		private static readonly int RadiusId = Shader.PropertyToID("_RiverRadius");
		private static readonly int CellsId = Shader.PropertyToID("_RiverCells");
		private static readonly int CourseId = Shader.PropertyToID("_RiverCourse");
		private static readonly int MaskId = Shader.PropertyToID("_RiverMask");
		private static readonly int TintId = Shader.PropertyToID("_RiverTint");

		/// World Water's colours, and the ground's names for them
		private static readonly (string water, string ground)[] Colours =
		{
			("_Deep", "_RiverDeep"), ("_Shallow", "_RiverShallow"), ("_SiltDeep", "_RiverSiltDeep"), ("_SiltShallow", "_RiverSiltShallow"),
			("_PeatDeep", "_RiverPeatDeep"), ("_PeatShallow", "_RiverPeatShallow"), ("_MilkDeep", "_RiverMilkDeep"), ("_MilkShallow", "_RiverMilkShallow"),
		};

		/// The cube's faces as FarWater.hlsl's FarWaterFaceUV has them (EarthSurface's CoastMetres): each one's outward
		/// direction and the two its texels run along
		private static readonly Vector3[] FaceOut = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
		private static readonly Vector3[] FaceAcross = { Vector3.back, Vector3.forward, Vector3.right, Vector3.right, Vector3.right, Vector3.left };
		private static readonly Vector3[] FaceAlong = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		public string Report { get; private set; } = "";

		/// The body this paints
		public ILayoutHost host;

		private CelestialBody body;

		/// What the worker leaves, everything in the frame the planet's meshes are in: each cell's four numbers (where its
		/// rivers' points start and how many, its lake's surface as a distance from the centre in the meshes' units, what
		/// that lake carries), each point's direction with its packed width and colour, the mask and the tint
		private sealed class Lists
		{
			public float[] cells;
			public readonly List<Vector3> directions = new List<Vector3>();
			public readonly List<float> packed = new List<float>();
			public byte[] mask;
			public int maskFace;
			public byte[] tint;
			public int riverCells;
			public int lakeCells;
			public int lakes;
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

		/// What the worker is given
		private sealed class Asked
		{
			public string cellsPath;
			public string lakesPath;
			public ISurface surface;
			public List<LineEdit> rivers;
			public float radius;
			public Matrix4x4 bodyToUnit;
			public int maskFace;
		}

		private Asked asked;
		private Task<Lists> working;
		private Lists lists;
		private Texture2D cellsTexture;
		private Texture2D courseTexture;
		private Texture2D maskTexture;
		private Texture2D tintTexture;
		private Material painted;
		private readonly List<(int id, Color colour)> waterColours = new List<(int, Color)>();

		/// The other materials that draw each body's ground and are to paint its water too (Also): the fine ground's own copy,
		/// which the border ring's pieces draw with. Kept by body, since a copy may be made before this is
		private static readonly Dictionary<CelestialBody, List<Material>> Others = new Dictionary<CelestialBody, List<Material>>();
		private bool othersChanged;

		/// The number a border piece's vertices carry in the crops' channel (uv2.z) for the ground to paint a cell's water on
		/// it: nought and one are taken (no crop, a field), so a cell's number and two
		public static float BorderMark(int cell) => cell + 2;

		/// Another material drawing a body's ground (a copy of its terrain material) is to paint its water too, now if it
		/// is ready and otherwise when it is. Main thread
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
			if (!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat) || !SystemInfo.SupportsTextureFormat(TextureFormat.R8))
			{
				Stop("No float textures here: the far ground's water is left unpainted");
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
			asked = new Asked
			{
				cellsPath = cellsPath, lakesPath = $"{Folder}/{body.bodyName} Lakes.bytes", surface = host.Surface, rivers = rivers, radius = body.radius,
				maskFace = SystemInfo.maxTextureSize >= MaskFace * 6 ? MaskFace : MaskFace / 2,
			};
		}

		private void Stop(string why)
		{
			Report = why;
			enabled = false;
		}

		private void Update()
		{
			if (!host.Ready)
			{
				return;
			}
			if (lists == null)
			{
				if (working == null)
				{
					// The worker lays everything out in the frame the planet's meshes are in, which its ground gives
					Matrix4x4 bodyToUnit = host.NearGround.UnitToBody.inverse;
					if (asked == null || float.IsNaN(bodyToUnit.m00) || float.IsInfinity(bodyToUnit.m00))
					{
						return;
					}
					Asked given = asked;
					given.bodyToUnit = bodyToUnit;
					asked = null;
					working = Task.Run(() => Work(given));
					return;
				}
				if (!working.IsCompleted)
				{
					return;
				}
				if (working.IsFaulted || working.Result == null)
				{
					Debug.LogWarning($"Far water: {body.bodyName}'s water couldn't be laid out: {working.Exception?.GetBaseException()}");
					Stop("The water couldn't be laid out");
					return;
				}
				lists = working.Result;
				working = null;
			}
			Material material = host.NearGround.Material;
			if (!material)
			{
				return;
			}
			if (!cellsTexture)
			{
				MakeTextures();
			}
			// The planet makes its material again when its ground is made again: the new one is given the water too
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
			foreach (Texture2D texture in new[] { cellsTexture, courseTexture, maskTexture, tintTexture })
			{
				if (texture)
				{
					Destroy(texture);
				}
			}
		}

		/// The water on a material of the ground's shader (one without the shader's properties for it is left alone)
		private void Paint(Material material)
		{
			if (!material.HasProperty(PaintId) || !material.HasProperty(CellsId) || !material.HasProperty(CourseId) || !material.HasProperty(MaskId) ||
			    !material.HasProperty(TintId))
			{
				Report = $"{material.shader.name} paints no water";
				return;
			}
			material.SetTexture(CellsId, cellsTexture);
			material.SetTexture(CourseId, courseTexture);
			material.SetTexture(MaskId, maskTexture);
			material.SetTexture(TintId, tintTexture);
			material.SetFloat(RadiusId, body.radius);
			foreach ((int id, Color colour) in waterColours)
			{
				material.SetColor(id, colour);
			}
			material.SetFloat(PaintId, 1);
		}

		/// The four textures from what the worker left
		private void MakeTextures()
		{
			int cellRows = Mathf.Max(1, lists.cells.Length / 4 / CellsWidth);
			cellsTexture = new Texture2D(CellsWidth, cellRows, TextureFormat.RGBAFloat, false, true)
				{ name = "Water Cells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
			cellsTexture.SetPixelData(lists.cells, 0);
			cellsTexture.Apply(false, true);

			int count = lists.directions.Count;
			int courseRows = Mathf.Max(1, (count + CourseWidth - 1) / CourseWidth);
			float[] course = new float[CourseWidth * courseRows * 4];
			for (int i = 0; i < count; i++)
			{
				Vector3 direction = lists.directions[i];
				course[i * 4] = direction.x;
				course[i * 4 + 1] = direction.y;
				course[i * 4 + 2] = direction.z;
				course[i * 4 + 3] = lists.packed[i];
			}
			courseTexture = new Texture2D(CourseWidth, courseRows, TextureFormat.RGBAFloat, false, true)
				{ name = "River Courses", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
			courseTexture.SetPixelData(course, 0);
			courseTexture.Apply(false, true);

			// The mask with its smaller copies (a face's texels are a power of two, so no copy's texel lies across two faces),
			// read between two copies by the pixel's size
			maskTexture = new Texture2D(lists.maskFace * 6, lists.maskFace, TextureFormat.R8, true, true)
				{ name = "Water Mask", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, hideFlags = HideFlags.DontSave };
			maskTexture.SetPixelData(lists.mask, 0);
			maskTexture.Apply(true, true);
			lists.mask = null;

			tintTexture = new Texture2D(TintFace * 6, TintFace, TextureFormat.RGBA32, false, true)
				{ name = "Water Tint", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
			tintTexture.SetPixelData(lists.tint, 0);
			tintTexture.Apply(false, true);
			lists.tint = null;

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
			Report = $"{lists.riverCells:N0} cells with rivers, {count:N0} points, at most {lists.most} a cell" +
			         (lists.cut > 0 ? $"; {lists.cut} cells over {Most} points kept their widest" : "") +
			         $"; {lists.lakes:N0} lakes over {lists.lakeCells:N0} cells; a mask of {lists.maskFace} texels a face";
			Debug.Log($"Far water: {body.bodyName}: {Report}");
		}

		// ------------------------------------------------------------------ the worker

		/// How far from its middle a river's water reaches at one of its points (m), as LayoutRivers lays it
		private static float WaterHalf(LineEdit line, int i) => line.half[i] + line.sides[i] * LayoutRivers.WaterUpTheBanks + 0.3f;

		/// Everything the ground reads. Pure arithmetic on the layout's files: safe on a worker
		private static Lists Work(Asked asked)
		{
			WorldCells cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(asked.cellsPath));
			cells.Surface = asked.surface;
			int rows = (cells.Count + CellsWidth - 1) / CellsWidth;
			int face = asked.maskFace;
			Lists lists = new Lists
			{
				cells = new float[CellsWidth * Mathf.Max(1, rows) * 4], mask = new byte[face * 6 * face], maskFace = face, tint = new byte[TintFace * 6 * TintFace * 4],
			};
			Tints tints = new Tints();
			Rivers(asked, cells, lists, tints);
			Lakes(asked, cells, lists, tints);
			tints.Write(lists.tint);
			return lists;
		}

		/// Every cell's stretches of river, and the rivers in the mask
		private static void Rivers(Asked asked, WorldCells cells, Lists lists, Tints tints)
		{
			List<Run>[] runs = new List<Run>[cells.Count];
			Dictionary<LineEdit, Vector2[]> carried = new Dictionary<LineEdit, Vector2[]>();
			Dictionary<LineEdit, Vector3[]> directions = new Dictionary<LineEdit, Vector3[]>();
			foreach (LineEdit line in asked.rivers)
			{
				int n = line.points.Length;
				float[] waterHalf = new float[n];
				Vector2[] carries = new Vector2[n];
				Vector3[] turned = new Vector3[n];
				for (int i = 0; i < n; i++)
				{
					waterHalf[i] = WaterHalf(line, i);
					// (the water's level as LayoutRivers gives it to the same sum: its bed and the water's depth)
					float level = float.IsNaN(line.height[i]) ? 0 : line.height[i] + LayoutRivers.WaterDepth;
					carries[i] = WaterCharacter.At(line.points[i].normalized, level);
					turned[i] = asked.bodyToUnit.MultiplyVector(line.points[i]).normalized;
					tints.Add(turned[i], carries[i]);
				}
				carried[line] = carries;
				directions[line] = turned;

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
					MaskSegment(lists, asked.radius, turned[s], turned[s + 1], waterHalf[s], waterHalf[s + 1]);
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
					Vector3[] turned = directions[run.line];
					for (int k = 0; k < take; k++)
					{
						int i = kept[k];
						lists.directions.Add(turned[i]);
						lists.packed.Add(Packed(run.waterHalf[i], carries[i], k == 0));
					}
				}
				int count = lists.directions.Count - start;
				lists.cells[c * 4] = start;
				lists.cells[c * 4 + 1] = count;
				lists.riverCells++;
				lists.most = Mathf.Max(lists.most, count);
			}
		}

		/// A point's width and colour in one number, as FarWater.hlsl takes it apart: the half width in 32nds of a metre
		/// (12 bits), what the water carries in 63rds (6 bits each), and one; negative where a stretch starts. A whole number
		/// under 2^24, which a float holds exactly
		private static float Packed(float waterHalf, Vector2 carried, bool starts)
		{
			int half = Mathf.Clamp(Mathf.RoundToInt(waterHalf * 32), 1, 4095);
			int packed = half + 4096 * LakePacked(carried) + 1;
			return starts ? -packed : packed;
		}

		/// What water carries as one whole number: two of 63rds, the second times 64
		private static int LakePacked(Vector2 carried)
		{
			int x = Mathf.Clamp(Mathf.RoundToInt(carried.x * 63), 0, 63);
			int y = Mathf.Clamp(Mathf.RoundToInt(carried.y * 63), 0, 63);
			return x + 64 * y;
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

		// ------------------------------------------------------------------ lakes

		/// Each cell's lake (the one with most of its water there: its surface and what it carries), and the lakes in the
		/// mask: each of a lake's triangles where its ground stands below its surface, as LayoutRivers draws its water
		private static void Lakes(Asked asked, WorldCells cells, Lists lists, Tints tints)
		{
			if (!System.IO.File.Exists(asked.lakesPath))
			{
				return;
			}
			WorldLakes lakes;
			try
			{
				lakes = WorldLakes.FromBytes(System.IO.File.ReadAllBytes(asked.lakesPath));
			}
			catch (System.Exception e) when (e is System.IO.IOException || e is System.IO.InvalidDataException)
			{
				Debug.LogWarning($"Far water: the lakes can't be read ({e.Message}); they are left unpainted");
				return;
			}
			float seedRadius = cells.Seeds[0].magnitude;
			int face = lists.maskFace;
			byte[] hits = new byte[lists.mask.Length];
			// Each cell's lake so far, and how many of that lake's wet triangles lie in it
			Dictionary<int, (int lake, int wet)> best = new Dictionary<int, (int, int)>();
			Dictionary<long, int> wetIn = new Dictionary<long, int>();
			Vector3[] corners = new Vector3[3];
			float[] ground = new float[3];
			for (int l = 0; l < lakes.Lakes.Length; l++)
			{
				Lake lake = lakes.Lakes[l];
				if (lake.triangles.Length < 3)
				{
					continue;
				}
				lists.lakes++;
				// One character for the whole lake, as LayoutRivers gives its water
				Vector2 carried = WaterCharacter.At(lake.points[0], lake.surface);
				for (int t = 0; t + 2 < lake.triangles.Length; t += 3)
				{
					Vector3 sum = Vector3.zero;
					bool wet = false;
					for (int k = 0; k < 3; k++)
					{
						int i = lake.triangles[t + k];
						sum += lake.points[i];
						ground[k] = lake.ground[i] - lake.surface;
						corners[k] = asked.bodyToUnit.MultiplyVector(lake.points[i]).normalized;
						wet |= ground[k] < 0;
					}
					if (!wet)
					{
						continue;
					}
					// (the cell of the triangle's middle: the planet's tiles label the same triangle the same way)
					int c = cells.CellAt(sum.normalized * seedRadius);
					if (c >= 0)
					{
						long key = (long)c << 24 | (uint)l;
						wetIn.TryGetValue(key, out int count);
						wetIn[key] = ++count;
						if (!best.TryGetValue(c, out (int lake, int wet) held) || count > held.wet)
						{
							best[c] = (l, count);
						}
					}
					MaskTriangle(hits, face, corners, ground);
					tints.Add(corners[0], carried);
				}
			}
			foreach (KeyValuePair<int, (int lake, int wet)> entry in best)
			{
				Lake lake = lakes.Lakes[entry.Value.lake];
				lists.cells[entry.Key * 4 + 2] = 1 + lake.surface / asked.radius;
				lists.cells[entry.Key * 4 + 3] = LakePacked(WaterCharacter.At(lake.points[0], lake.surface));
				lists.lakeCells++;
			}
			int full = LakeSamples * LakeSamples;
			for (int i = 0; i < hits.Length; i++)
			{
				if (hits[i] > 0)
				{
					lists.mask[i] = (byte)Mathf.Max(lists.mask[i], Mathf.Min(255, hits[i] * 255 / full));
				}
			}
		}

		// ------------------------------------------------------------------ the mask

		/// The face of the cube a direction falls on, as FarWater.hlsl finds it
		private static int FaceOf(Vector3 d)
		{
			float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z);
			if (ax >= ay && ax >= az)
			{
				return d.x >= 0 ? 0 : 1;
			}
			if (ay >= az)
			{
				return d.y >= 0 ? 2 : 3;
			}
			return d.z >= 0 ? 4 : 5;
		}

		/// Where a direction falls on a face, in texels of a face that many across (it may fall off the face); false where
		/// it lies too far round the planet from the face to say
		private static bool OnFace(int face, Vector3 d, int texels, out float x, out float y)
		{
			float across = Vector3.Dot(d, FaceOut[face]);
			if (across < 0.3f)
			{
				x = y = 0;
				return false;
			}
			x = (Mathf.Atan(Vector3.Dot(d, FaceAcross[face]) / across) / (Mathf.PI / 4) * 0.5f + 0.5f) * texels;
			y = (Mathf.Atan(Vector3.Dot(d, FaceAlong[face]) / across) / (Mathf.PI / 4) * 0.5f + 0.5f) * texels;
			return true;
		}

		/// The direction of a place on a face, given in texels of a face that many across
		private static Vector3 FromFace(int face, float x, float y, int texels)
		{
			float u = Mathf.Tan((x / texels * 2 - 1) * (Mathf.PI / 4));
			float v = Mathf.Tan((y / texels * 2 - 1) * (Mathf.PI / 4));
			return (FaceOut[face] + FaceAcross[face] * u + FaceAlong[face] * v).normalized;
		}

		/// A stretch of river in the mask: each texel near it takes the share of its width the water covers (the same sum as
		/// the shader's for a pixel), so a river thinner than a texel is fainter, not wider
		private static void MaskSegment(Lists lists, float radius, Vector3 a, Vector3 b, float halfA, float halfB)
		{
			int texels = lists.maskFace;
			float texel = radius * (Mathf.PI / 2) / texels;
			// (a texel is smaller on the ground towards a face's corners, to about 0.7 of this)
			float margin = (Mathf.Max(halfA, halfB) + texel) / (texel * 0.6f) + 1;
			int faceA = FaceOf(a), faceB = FaceOf(b), faceMiddle = FaceOf(a + b);
			for (int face = 0; face < 6; face++)
			{
				if (face != faceA && face != faceB && face != faceMiddle)
				{
					continue;
				}
				if (!OnFace(face, a, texels, out float ax, out float ay) || !OnFace(face, b, texels, out float bx, out float by))
				{
					continue;
				}
				int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - margin)), x1 = Mathf.Min(texels - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + margin));
				int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - margin)), y1 = Mathf.Min(texels - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + margin));
				Vector3 ab = b - a;
				float abSq = Mathf.Max(ab.sqrMagnitude, 1e-14f);
				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++)
					{
						Vector3 p = FromFace(face, x + 0.5f, y + 0.5f, texels) - a;
						float t = Mathf.Clamp01(Vector3.Dot(p, ab) / abSq);
						float away = (p - ab * t).magnitude * radius;
						float half = Mathf.Lerp(halfA, halfB, t);
						float cover = Mathf.Clamp01((Mathf.Min(half, away + texel / 2) - Mathf.Max(-half, away - texel / 2)) / texel);
						if (cover <= 0)
						{
							continue;
						}
						int index = y * texels * 6 + face * texels + x;
						lists.mask[index] = (byte)Mathf.Max(lists.mask[index], Mathf.RoundToInt(cover * 255));
					}
				}
			}
		}

		/// One of a lake's triangles in the count of points under water: each texel it reaches tried at LakeSamples points
		/// each way, a point counting where it lies in the triangle and the ground there (between its corners' heights
		/// over the surface, as the lake's own water is cut) stands below the surface. A triangle is some two texels across,
		/// so on a face it is as good as flat
		private static void MaskTriangle(byte[] hits, int texels, Vector3[] corners, float[] ground)
		{
			int face0 = FaceOf(corners[0]), face1 = FaceOf(corners[1]), face2 = FaceOf(corners[2]);
			for (int face = 0; face < 6; face++)
			{
				if (face != face0 && face != face1 && face != face2)
				{
					continue;
				}
				if (!OnFace(face, corners[0], texels, out float ax, out float ay) || !OnFace(face, corners[1], texels, out float bx, out float by) ||
				    !OnFace(face, corners[2], texels, out float cx, out float cy))
				{
					continue;
				}
				float area = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay);
				if (Mathf.Abs(area) < 1e-9f)
				{
					continue;
				}
				int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, Mathf.Min(bx, cx)))), x1 = Mathf.Min(texels - 1, Mathf.FloorToInt(Mathf.Max(ax, Mathf.Max(bx, cx))));
				int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, Mathf.Min(by, cy)))), y1 = Mathf.Min(texels - 1, Mathf.FloorToInt(Mathf.Max(ay, Mathf.Max(by, cy))));
				int full = LakeSamples * LakeSamples;
				for (int y = y0; y <= y1; y++)
				{
					for (int x = x0; x <= x1; x++)
					{
						int count = 0;
						for (int j = 0; j < LakeSamples; j++)
						{
							for (int i = 0; i < LakeSamples; i++)
							{
								float px = x + (i + 0.5f) / LakeSamples, py = y + (j + 0.5f) / LakeSamples;
								// (the point's shares of the three corners)
								float wb = ((px - ax) * (cy - ay) - (cx - ax) * (py - ay)) / area;
								float wc = ((bx - ax) * (py - ay) - (px - ax) * (by - ay)) / area;
								float wa = 1 - wb - wc;
								if (wa >= 0 && wb >= 0 && wc >= 0 && wa * ground[0] + wb * ground[1] + wc * ground[2] < 0)
								{
									count++;
								}
							}
						}
						if (count > 0)
						{
							int index = y * texels * 6 + face * texels + x;
							hits[index] = (byte)Mathf.Min(full, hits[index] + count);
						}
					}
				}
			}
		}

		/// What the water carries, gathered over a coarse copy of the cube's faces for the ground with no cells: each texel
		/// the mean of the water in it, the texels beside water filled from it (the mask's edge blends into them), the rest
		/// the mean of all
		private sealed class Tints
		{
			private readonly float[] sumX = new float[TintFace * 6 * TintFace];
			private readonly float[] sumY = new float[TintFace * 6 * TintFace];
			private readonly float[] weight = new float[TintFace * 6 * TintFace];

			public void Add(Vector3 direction, Vector2 carried)
			{
				int face = FaceOf(direction);
				if (!OnFace(face, direction, TintFace, out float x, out float y))
				{
					return;
				}
				int index = Mathf.Clamp((int)y, 0, TintFace - 1) * TintFace * 6 + face * TintFace + Mathf.Clamp((int)x, 0, TintFace - 1);
				sumX[index] += carried.x;
				sumY[index] += carried.y;
				weight[index]++;
			}

			public void Write(byte[] tint)
			{
				float allX = 0, allY = 0, all = 0;
				for (int i = 0; i < weight.Length; i++)
				{
					allX += sumX[i];
					allY += sumY[i];
					all += weight[i];
				}
				// Out from the water three times, each face by itself (its neighbours in the row are not its neighbours on
				// the planet)
				for (int pass = 0; pass < 3; pass++)
				{
					float[] nextX = (float[])sumX.Clone(), nextY = (float[])sumY.Clone(), nextWeight = (float[])weight.Clone();
					for (int y = 0; y < TintFace; y++)
					{
						for (int x = 0; x < TintFace * 6; x++)
						{
							int index = y * TintFace * 6 + x;
							if (weight[index] > 0)
							{
								continue;
							}
							int inFace = x % TintFace;
							for (int k = 0; k < 4; k++)
							{
								int dx = k == 0 ? -1 : k == 1 ? 1 : 0, dy = k == 2 ? -1 : k == 3 ? 1 : 0;
								if (inFace + dx < 0 || inFace + dx >= TintFace || y + dy < 0 || y + dy >= TintFace)
								{
									continue;
								}
								int beside = index + dy * TintFace * 6 + dx;
								if (weight[beside] > 0)
								{
									nextX[index] += sumX[beside] / weight[beside];
									nextY[index] += sumY[beside] / weight[beside];
									nextWeight[index]++;
								}
							}
						}
					}
					System.Array.Copy(nextX, sumX, sumX.Length);
					System.Array.Copy(nextY, sumY, sumY.Length);
					System.Array.Copy(nextWeight, weight, weight.Length);
				}
				for (int i = 0; i < weight.Length; i++)
				{
					float x = weight[i] > 0 ? sumX[i] / weight[i] : all > 0 ? allX / all : 0;
					float y = weight[i] > 0 ? sumY[i] / weight[i] : all > 0 ? allY / all : 0;
					tint[i * 4] = (byte)Mathf.RoundToInt(Mathf.Clamp01(x) * 255);
					tint[i * 4 + 1] = (byte)Mathf.RoundToInt(Mathf.Clamp01(y) * 255);
					tint[i * 4 + 3] = 255;
				}
			}
		}
	}
}
