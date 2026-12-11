using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using FairWeather;
using HumbleAbode;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Layout
{
	/// The world layout's woods, built while the game runs from the plan's cells (no bake): round the camera each wooded
	/// cell's ground is read, its stands planned on a worker (WoodStands) and its plants joined to one list per model, drawn
	/// instanced in the planet's frame through FairWeather/Instanced as the wild is: a draw call per model in view, however
	/// many cells, and no GameObject per tree. The lists hold planet-frame matrices, so a frame only hands them over; they
	/// are made again when the camera has moved or turned far enough. Trunks near the walker and the ship get pooled
	/// capsules. Set Enabled false to leave the woods out.
	///
	/// WHEN a cell's woods are built is the body's CellLoader's to say (docs/cell-loading-plan.md): the woods gather
	/// nothing and step nothing themselves. After each of its rounds (Judged) they ask it for work on the Woods lane and
	/// take back what it no longer keeps. A wooded cell has three entries, tallest first, each drawn to a range of the
	/// woods' own, and that one range is also what it is built by (against CellLoader.LeastRange, as a wood is drawn
	/// further than LayoutTiles.RangeOf gives anything): the canopy (every tree, to the host's WoodReach less
	/// TreeEndShort), the understorey (the shrubs and stools, to SmallEnd) and the woodland paths (to PathReach). The
	/// trunks' capsules are no entry: they are pooled from the canopy's trees round the walker and the ship.
	///
	/// The canopy's cost is the cell's plan: a read of the planet's heights and the stands planned on a worker, a few
	/// short steps on the main thread. The understorey cannot be planned apart from it (the shrubs stand by the trees and
	/// round the stands' outlines), so the one plan gives both, and the understorey's entry is whether its plants are in
	/// the lists: a cell not built down to it is not walked plant by plant when the lists are made. The paths are a
	/// second read of heights and a mesh made on the main thread, built only once the cell is built down to them
	public class LayoutWoods : MonoBehaviour
	{
		public static bool Enabled = true;

		/// A world whose ground is not the planet's heights with the layout's edits seats the woods on its own (the dual
		/// contouring world): given each point's direction and its height as the planet has it (the ground's whole radius there, in the host's units: ILayoutHost.AskHeights), it puts the height its ground has there, or not a number where
		/// nothing should stand. Called on a worker, after the layout's own edits
		public static System.Action<Vector3[], float[], float> Seat;

		/// The woods on a body, or null where there are none
		public static LayoutWoods For(CelestialBody body) => live.Find(woods => woods.body == body);

		private static readonly List<LayoutWoods> live = new();
		private static readonly ProfilerMarker DrawMarker = new("LayoutWoods.Draw");

		/// How many cells are planned at once
		private const int AtOnce = 4;

		/// A cell's pieces of work on the loader's Woods lane: its plan (the canopy, and the understorey's plants with
		/// it) is keyed by the cell's number, its paths' strip by this much more
		private const long PathsKey = 1L << 32;

		/// Trees: full meshes this near, cross-fading over the band; stand-ins out to the end. Shrubs and stools the same,
		/// nearer: they're small, and far fewer of them can be seen
		private const float TreeNear = 150, TreeBand = 15, EndFade = 150;
		private const float SmallNear = 85, SmallBand = 10, SmallEnd = 950;

		/// How far short of the woods' reach the trees end (m)
		private const float TreeEndShort = 50;

		/// Stand-ins cast shadows this near (m), so a wood seen from low down sits on the ground: each cascade draws them again,
		/// and the sun's shadows stop at 90 m, so this is only long shadows from a low sun reaching in
		private const float FarShadows = 200;

		/// More than the tallest tree stands from its root (m)
		private const float CasterHeight = 80;

		/// The most a call of casting plants spans (m), so that a shadow cascade can leave out the ones it doesn't reach
		private const float CastSpan = 100;

		/// A stand-in has no self-shadowing, so it reads pale and minty beside the full trees: its albedo is brought down
		/// to theirs (a material's colour, no light added)
		private static readonly Color FarTint = new(0.68f, 0.76f, 0.56f);

		/// The lists are made again when the camera has moved this far (m) or turned this far (degrees)
		private const float MoveAgain = 15, TurnAgain = 12;

		/// A cell is left out of the lists when it is outside the view by this much (degrees), past this distance (m)
		private const float ConeMargin = 18, ConeFrom = 220;

		private const int BatchSize = 1023;

		/// How far a woodland path's strip is drawn (m): past that the trees hide it; how far it stands over the ground (m), as a
		/// lane does (LayoutEdges.GroundToTop)
		private const float PathReach = 600, PathLift = 0.04f;

		/// How far into the ground a plant stands (m), plus this much for each unit of slope under a metre-wide trunk
		private const float Sink = 0.3f;

		/// Capsules kept this near the walker and the ship (m), at most Capsules of them, looked at every so often (s)
		private const float TrunkReach = 40, TrunkEvery = 0.3f;
		private const int Capsules = 48;

		private static readonly int HabitatToWorld = Shader.PropertyToID("_HabitatToWorld");
		private static readonly int FadeModeId = Shader.PropertyToID("_FadeMode");
		private static readonly int FadeRangeId = Shader.PropertyToID("_FadeRange");
		private static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");
		private static readonly int UseVertexColourId = Shader.PropertyToID("_UseVertexColour");
		private static readonly int OcclusionId = Shader.PropertyToID("_Occlusion");
		private static readonly int ColorId = Shader.PropertyToID("_Color");
		private static readonly int DappleOnId = Shader.PropertyToID("_DappleOn");

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		private class Part
		{
			public Mesh mesh;
			public int submesh;
			public Material material;
			public int triangles;
		}

		/// One model of the kit: its levels, and the lists of what stands in view
		private class Model
		{
			public string name;
			public Part[] near, far;
			public float height;
			public float trunkRadius;
			public Matrix4x4 local = Matrix4x4.identity;
			public bool small;
			public readonly List<Matrix4x4> nearList = new();
			public readonly List<Matrix4x4> farList = new();
			public readonly List<Matrix4x4> farShadowList = new();

			/// Each list's plants by cell, in order, with their bounds
			public readonly List<Run> nearRuns = new();
			public readonly List<Run> farRuns = new();
			public readonly List<Run> farShadowRuns = new();
		}

		/// One cell's plants in a list: from start to the next run's start, their roots within min and max in the planet's frame
		private struct Run
		{
			public int cell;
			public int start;
			public Vector3 min, max;
		}

		/// A plant placed: its model and its matrix in the planet's frame
		private struct Placed
		{
			public int model;
			public Matrix4x4 matrix;
			public Vector3 position;
			public float trunk;
		}

		private class Built
		{
			public Vector3 centre;
			public float radius;

			/// How far from the body's centre its highest plant's foot stands, and how tall its tallest is (m): what the
			/// ground's horizon is asked (GroundHorizon)
			public float highest, tallest;

			/// The canopy (every plant drawn as a tree) and the understorey (the shrubs and stools, drawn to SmallEnd), each
			/// in the plan's order
			public Placed[] trees;
			public Placed[] small;

			/// Whether the cell is built down to its understorey: its small plants are in the lists
			public bool low;

			/// The woodland paths down its rides, each a line of points in the planet's frame on the base surface, and the strip
			/// laid along them once the cell is built down to its paths and the ground under them is known (null till then)
			public List<Vector3[]> paths;
			public Mesh pathStrip;

			/// The strip is being laid
			public bool laying;

			/// Its distance from the camera, while the lists are made
			public float distance;
		}

		/// The cells in view while the lists are made, nearest first, so that a call's runs lie near each other
		private readonly List<Built> listing = new();
		private static readonly System.Comparison<Built> Nearer = (a, b) => a.distance.CompareTo(b.distance);

		/// The body this streams on
		public ILayoutHost host;

		public CelestialBody body;
		private WorldCells cells;
		private WorldCover cover;
		private WorldLandUse landUse;
		private ClaimRules rules;
		private WoodSeeding seeding;
		private CellPack.Reader reader;
		private InstancePrototypes library;
		private float seedLevel, seaLevel, treeEnd;

		private Model[] models;
		private readonly Dictionary<string, int> modelIndex = new();
		private readonly Dictionary<int, Built> built = new();
		private readonly HashSet<int> planning = new();
		private readonly HashSet<int> replan = new();
		private readonly Dictionary<int, WoodField> fields = new();
		/// The cells whose points are being made, each with the cell whose plan is making them
		private readonly Dictionary<int, int> fieldsMaking = new();

		/// The loader that says when: the cells asked of it and not yet planned, those whose plan came to nothing (no wood
		/// after all: not asked for again until planned afresh), and the tallest tree each kind of cover grows (m)
		private CellLoader loader;
		private readonly HashSet<int> wanted = new();
		private readonly HashSet<int> none = new();
		private readonly List<int> scratch = new();
		private float[] tallest;
		private int askedRound;
		private bool wantRound;

		/// For the debug readout (DebugOverlay): the pieces of work under way on the loader's Woods lane, and those waiting
		/// there or to be planned again. A plan once started always finishes, so the woods abandon nothing
		public int Building => loader ? loader.UnderWay(FrameBudget.Builder.Woods) : 0;
		public int Waiting => (loader ? loader.Waiting(FrameBudget.Builder.Woods) : 0) + replan.Count;
		private readonly Dictionary<(Material, string), Material> materials = new();
		private readonly Dictionary<(Mesh, string), Mesh> recoloured = new();

		private Vector3 listedAt = new(float.MaxValue, 0, 0);
		private Vector3 listedLook;
		private bool listsStale = true;

		/// What the ground hides is left out of the lists. They stand while the view moves MoveAgain, so the table must
		/// hold that much further than where they were made; listedCeiling is how high the view may rise before they are
		/// made again (0: made with nothing hidden)
		private const float HorizonAcross = 24, HorizonAgain = 6, HorizonRise = 4;

		private GroundHorizon horizon;
		private float listedCeiling;

		/// Cells left out of the last lists by the ground
		public int GroundHid { get; private set; }
		private MaterialPropertyBlock[] blocks;
		private float nextTrunks;
		private CapsuleCollider[] capsules;

		/// Last frame's instanced draws, plants drawn and triangles (the camera's own; shadows add to the near ones)
		public int DrawCalls { get; private set; }
		public int DrawnInstances { get; private set; }
		public long DrawnTriangles { get; private set; }

		/// The cells built, the plants in them, and the slowest single step on the main thread and the worst planning (ms)
		public int CellsBuilt => built.Count;

		/// Of those, the cells built down to their understorey, and those whose paths are laid
		public int CellsLow { get; private set; }
		public int CellsWithPaths { get; private set; }
		public int Plants { get; private set; }
		public double SlowestStepMs { get; private set; }
		public double SlowestWorkerMs { get; private set; }
		public double ListMs { get; private set; }

		/// Woods across cells on this body, and the cells' points as they're known, for a report
		public WoodSeeding Seeding => seeding;
		public IReadOnlyDictionary<int, WoodField> Fields => fields;

		public string Report => $"Woods: {CellsBuilt} cells ({CellsLow} down to the understorey, {CellsWithPaths} with paths laid), {Plants} plants; " +
		                        $"last frame {DrawCalls} draws, {DrawnInstances} instances, {DrawnTriangles} triangles; " +
		                        $"slowest step {SlowestStepMs:F1} ms, worker {SlowestWorkerMs:F1} ms, lists {ListMs:F2} ms; under way {Building}, waiting {Waiting}";

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.WithRing())
			{
				if (!host.Body.GetComponentInChildren<LayoutWoods>())
				{
					LayoutWoods made = new GameObject("Layout Woods").AddComponent<LayoutWoods>();
					made.host = host;
					made.body = host.Body;
				}
			}
		}

		private void Start()
		{
			transform.SetParent(body.transform, false);
			gameObject.layer = body.gameObject.layer;
			string name = body.bodyName;
			string packPath = $"{Folder}/{name} Cells Plan.pack";
			if (!System.IO.File.Exists(packPath))
			{
				enabled = false;
				return;
			}
			cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{name} Cells.bytes"));
			cells.Surface = host.Surface;
			cover = WorldCover.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{name} Cover.bytes"));
			landUse = WorldLandUse.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{name} Land Use.bytes"));
			rules = ClaimRules.Load(name);
			// (asked once here so its lookup is made before the workers read it)
			rules.Excludes(ClaimKind.Lane, false, Occupant.Tree);
			reader = new CellPack.Reader(packPath, host.Surface);
			seeding = new WoodSeeding(cells, cover, landUse, rules);
			seedLevel = host.Surface.Level(cells.Seeds[0]);
			treeEnd = host.WoodReach - TreeEndShort;
			live.Add(this);
			loader = CellLoader.For(body);
			if (loader)
			{
				// Several plans at once, each stepped once a frame: their steps are short and they wait on workers
				loader.SetLane(FrameBudget.Builder.Woods, AtOnce, true);
				loader.Judged += OnJudged;
			}
		}

		/// The instance library, and the models made from it the first time they're wanted, once the scene has it
		private bool Ready()
		{
			if (models != null)
			{
				return true;
			}
			if (!host.Ready || !host.TerrainReady)
			{
				return false;
			}
			if (!library)
			{
				library = PlantLibrary.Find();
				if (!library)
				{
					InstancePrototypes[] loaded = Resources.FindObjectsOfTypeAll<InstancePrototypes>();
					library = loaded.Length > 0 ? loaded[0] : null;
				}
				if (!library)
				{
					return false;
				}
			}
			seaLevel = host.SeaLevel;
			MakeModels();
			GameObject holder = new("Trunk Colliders") { layer = gameObject.layer };
			holder.transform.SetParent(transform, false);
			capsules = new CapsuleCollider[Capsules];
			for (int k = 0; k < Capsules; k++)
			{
				GameObject trunk = new($"Trunk {k + 1}") { layer = gameObject.layer };
				trunk.transform.SetParent(holder.transform, false);
				capsules[k] = trunk.AddComponent<CapsuleCollider>();
				trunk.SetActive(false);
			}
			blocks = new MaterialPropertyBlock[4];
			for (int k = 0; k < blocks.Length; k++)
			{
				blocks[k] = new MaterialPropertyBlock();
			}
			Fades(blocks[0], blocks[1], TreeNear, TreeBand, treeEnd);
			Fades(blocks[2], blocks[3], SmallNear, SmallBand, SmallEnd);
			return true;
		}

		private static void Fades(MaterialPropertyBlock near, MaterialPropertyBlock far, float at, float band, float end)
		{
			near.SetFloat(FadeModeId, 1);
			near.SetVector(FadeRangeId, new Vector4(at - band, at + band, 0, 0));
			near.SetVector(FadeEndId, Vector4.zero);
			far.SetFloat(FadeModeId, -1);
			far.SetVector(FadeRangeId, new Vector4(at - band, at + band, 0, 0));
			far.SetVector(FadeEndId, new Vector4(end - EndFade, end, 0, 0));
		}

		/// Every model some recipe names: from the instance library with the wild's own material copies (no bounced light,
		/// the wild's palette), and the two made in code on the wild trees' leaf material
		private void MakeModels()
		{
			List<Model> list = new();
			HashSet<string> names = new();
			foreach (Cover kind in new[] { Cover.Coppice, Cover.Oak, Cover.Beech, Cover.Pine, Cover.Birch, Cover.Evergreen, Cover.Rainforest, Cover.Mangrove, Cover.Bamboo })
			{
				foreach (ClimateBand band in new[] { ClimateBand.Tropical, ClimateBand.Warm, ClimateBand.Temperate, ClimateBand.Boreal })
				{
					WoodRecipe recipe = WoodRecipes.For(kind, band, 99);
					Collect(recipe.trees, names);
					Collect(recipe.standards, names);
					Collect(recipe.edge, names);
					Collect(recipe.floor, names);
				}
			}
			foreach (string name in names)
			{
				int index = library.IndexOf(name);
				if (index < 0)
				{
					Debug.LogWarning($"Layout woods: no model {name} in the instance library");
					continue;
				}
				InstancePrototypes.Prototype source = library.prototypes[index];
				string family = WildPalette.Family(name);
				Model model = new()
				{
					name = name, near = Parts(source.near, family), far = Parts(source.far, family, true), height = Mathf.Max(0.01f, source.height), trunkRadius = source.trunkRadius,
					local = source.model, small = name.StartsWith("WildBush"),
				};
				if (name.StartsWith("PalmTree_"))
				{
					PalmFar(model, source);
				}
				list.Add(model);
			}
			Material leaves = LeafMaterial();
			if (leaves)
			{
				WoodKit.MakeBamboo(out Mesh bambooNear, out Mesh bambooFar);
				WoodKit.MakeMangrove(out Mesh mangroveNear, out Mesh mangroveFar);
				list.Add(CodeModel(WoodKit.Bamboo, bambooNear, bambooFar, leaves, 0.02f));
				list.Add(CodeModel(WoodKit.Mangrove, mangroveNear, mangroveFar, leaves, 0.04f));
			}
			models = list.ToArray();
			for (int m = 0; m < models.Length; m++)
			{
				modelIndex[models[m].name] = m;
			}
			Heights();
		}

		/// The tallest tree each kind of cover grows (m), from the recipes, so a cell's canopy has a height before it is
		/// planned: it gives the cell its place in the loader's order (the bigger on screen first), nothing else. A cell's
		/// band isn't known until its plan is read, so it is the tallest of the kind in any band; the last is of them all,
		/// for a planted cell that is no wood itself
		private void Heights()
		{
			Cover[] kinds = (Cover[])System.Enum.GetValues(typeof(Cover));
			int most = 0;
			foreach (Cover kind in kinds)
			{
				most = Mathf.Max(most, (int)kind);
			}
			tallest = new float[most + 2];
			foreach (Cover kind in kinds)
			{
				if (!WoodRecipes.Wooded(kind))
				{
					continue;
				}
				foreach (ClimateBand band in new[] { ClimateBand.Tropical, ClimateBand.Warm, ClimateBand.Temperate, ClimateBand.Boreal })
				{
					WoodRecipe recipe = WoodRecipes.For(kind, band, 99);
					if (recipe == null)
					{
						continue;
					}
					float high = Mathf.Max(TallestOf(recipe.trees), TallestOf(recipe.standards));
					tallest[(int)kind] = Mathf.Max(tallest[(int)kind], high);
					tallest[most + 1] = Mathf.Max(tallest[most + 1], high);
				}
			}
		}

		private static float TallestOf(WoodSpecies[] species)
		{
			float high = 0;
			if (species != null)
			{
				foreach (WoodSpecies one in species)
				{
					high = Mathf.Max(high, one.high);
				}
			}
			return high;
		}

		/// The height of a cell's canopy before it is planned (m)
		private float CanopyHeight(int cell)
		{
			float high = tallest[(int)cover.Covers[cell]];
			return high > 0 ? high : tallest[tallest.Length - 1];
		}

		/// Swaps the palm's cone stand-in (shared with Fair Weather and the wild scatter, which keep it) for an umbrella
		/// crown as tall and wide as the near model, measured from its meshes
		private void PalmFar(Model model, InstancePrototypes.Prototype source)
		{
			if (model.far.Length == 0)
			{
				return;
			}
			Bounds bounds = new();
			bool first = true;
			foreach (InstancePrototypes.Part part in source.near)
			{
				if (!part.mesh)
				{
					continue;
				}
				Bounds box = part.mesh.bounds;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 point = source.model.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, ((corner & 4) >> 1) - 1)));
					if (first)
					{
						bounds = new Bounds(point, Vector3.zero);
						first = false;
					}
					else
					{
						bounds.Encapsulate(point);
					}
				}
			}
			if (first)
			{
				return;
			}
			int variant = int.TryParse(model.name.Substring(model.name.LastIndexOf('_') + 1), out int number) ? number : 0;
			float spread = Mathf.Max(bounds.extents.x, bounds.extents.z);
			Mesh mesh = WoodKit.MakePalmFar(model.name + " Far", bounds.max.y, new Vector2(bounds.center.x, bounds.center.z), spread, variant, source.model.inverse);
			Part stand = model.far[0];
			model.far = new[] { new Part { mesh = mesh, submesh = 0, material = stand.material, triangles = mesh.triangles.Length / 3 } };
		}

		private static void Collect(WoodSpecies[] species, HashSet<string> names)
		{
			if (species == null)
			{
				return;
			}
			foreach (WoodSpecies one in species)
			{
				names.UnionWith(one.models);
			}
			names.Remove(WoodKit.Bamboo);
			names.Remove(WoodKit.Mangrove);
		}

		private static Model CodeModel(string name, Mesh near, Mesh far, Material material, float trunk)
		{
			return new Model
			{
				name = name, height = 1, trunkRadius = trunk,
				near = new[] { new Part { mesh = near, material = material, triangles = (int)(near.GetIndexCount(0) / 3) } },
				far = new[] { new Part { mesh = far, material = material, triangles = (int)(far.GetIndexCount(0) / 3) } },
			};
		}

		/// The wild trees' own leaf material, vertex coloured and dappled
		private Material LeafMaterial()
		{
			int index = library.IndexOf("WildTree_Larch_1");
			return index >= 0 ? Parts(library.prototypes[index].near, WildPalette.Family("WildTree_Larch_1"))[0].material : null;
		}

		private static bool VertexColoured(Material material) => material.HasProperty(UseVertexColourId) && material.GetFloat(UseVertexColourId) > 0.5f;

		private Part[] Parts(List<InstancePrototypes.Part> parts, string family, bool far = false)
		{
			List<Part> list = new();
			foreach (InstancePrototypes.Part part in parts)
			{
				if (!part.mesh || !part.material)
				{
					continue;
				}
				string key = far ? family + " far" : family;
				if (!materials.TryGetValue((part.material, key), out Material material))
				{
					material = new Material(part.material) { name = part.material.name + " (woods)", enableInstancing = true };
					if (material.HasProperty(OcclusionId))
					{
						material.SetFloat(OcclusionId, 0);
					}
					if (material.HasProperty(ColorId) && !VertexColoured(material))
					{
						material.SetColor(ColorId, WildPalette.Map(family, material.GetColor(ColorId)));
					}
					if (far && material.HasProperty(ColorId))
					{
						material.SetColor(ColorId, material.GetColor(ColorId) * FarTint);
					}
					materials[(part.material, key)] = material;
				}
				int submesh = Mathf.Clamp(part.submesh, 0, part.mesh.subMeshCount - 1);
				list.Add(new Part { mesh = Recoloured(part.mesh, material, family), submesh = submesh, material = material, triangles = (int)(part.mesh.GetIndexCount(submesh) / 3) });
			}
			return list.ToArray();
		}

		/// A vertex-coloured stand-in in the wild's palette: a copy made once per family
		private Mesh Recoloured(Mesh mesh, Material material, string family)
		{
			if (!VertexColoured(material) || !mesh.isReadable || family.StartsWith("WildBush") || family.StartsWith("WildTree"))
			{
				return mesh;
			}
			if (!recoloured.TryGetValue((mesh, family), out Mesh copy))
			{
				copy = Instantiate(mesh);
				copy.name = mesh.name + " (woods)";
				Color[] colours = copy.colors;
				for (int i = 0; i < colours.Length; i++)
				{
					colours[i] = WildPalette.Map(family, colours[i]);
				}
				copy.colors = colours;
				recoloured[(mesh, family)] = copy;
			}
			return copy;
		}

		private void Update()
		{
			if (cells == null || !loader)
			{
				return;
			}
			bool ready = models != null;
			if (!Ready())
			{
				return;
			}
			// The loader's rounds so far found the woods not ready, or something is to be planned again: a round of
			// their own (asked here, never from the Judged handler)
			if (!ready || wantRound)
			{
				wantRound = false;
				loader.Rejudge();
			}
			if (Time.time >= nextTrunks)
			{
				nextTrunks = Time.time + TrunkEvery;
				Trunks();
			}
		}

		/// Whether a cell has woods to plan at all
		private bool Wooded(int cell) => WoodRecipes.Holds(landUse.Uses[cell], cover.Covers[cell]) || seeding.Plants(cell);

		/// After each of the loader's rounds: every wooded cell it judged is asked for down to the least range worth
		/// building there, and what stands is taken back as far as the loader no longer keeps it. A sum or two a cell a
		/// round, never per plant or per frame
		private void OnJudged()
		{
			if (models == null)
			{
				return;
			}
			askedRound = loader.Round;
			foreach (int cell in loader.InRound)
			{
				if (!Wooded(cell))
				{
					continue;
				}
				float least = loader.LeastRange(cell);
				bool stands = built.TryGetValue(cell, out Built wood);
				if (stands)
				{
					// Down the index: the understorey into the lists, then the paths laid
					if (!wood.low && least <= SmallEnd)
					{
						wood.low = true;
						listsStale |= wood.small.Length > 0;
					}
					if (wood.paths.Count > 0 && !wood.pathStrip && !wood.laying)
					{
						if (loader.Failed(FrameBudget.Builder.Woods, PathsKey + cell))
						{
							// (its laying threw: the loader refuses it for a while, and it is asked for again after)
						}
						else if (least <= PathReach)
						{
							AskFor(cell, PathsKey + cell, PathReach, PathHeight, wood);
						}
						else
						{
							// (asked for when nearer and not yet begun: no longer worth laying)
							loader.Cancel(FrameBudget.Builder.Woods, PathsKey + cell);
						}
					}
				}
				// Its plan under way (or the paths laid at that plan's end) is only moved in the order
				bool under = loader.Running(FrameBudget.Builder.Woods, cell);
				if (loader.Failed(FrameBudget.Builder.Woods, cell))
				{
					// (its plan threw: the loader refuses the cell for a while; it is not waited for, and asked for again after)
					wanted.Remove(cell);
				}
				else if (replan.Contains(cell) && !under || !stands && least <= treeEnd && !none.Contains(cell))
				{
					if (!under)
					{
						wanted.Add(cell);
					}
					AskFor(cell, cell, treeEnd, CanopyHeight(cell), null);
				}
			}
			// What was asked for and is wanted no longer: taken back if its plan hasn't started (one under way finishes)
			scratch.Clear();
			foreach (int cell in wanted)
			{
				if (!replan.Contains(cell) && !planning.Contains(cell) && !(loader.LeastRange(cell) <= treeEnd))
				{
					scratch.Add(cell);
				}
			}
			foreach (int cell in scratch)
			{
				loader.Cancel(FrameBudget.Builder.Woods, cell);
				wanted.Remove(cell);
			}
			// What stands: back up the index as far as the loader keeps it no longer (out of view for its grace)
			scratch.Clear();
			int low = 0, withPaths = 0;
			foreach (KeyValuePair<int, Built> pair in built)
			{
				Built wood = pair.Value;
				float keep = loader.KeepRange(pair.Key);
				if (treeEnd < keep)
				{
					scratch.Add(pair.Key);
					continue;
				}
				if (wood.pathStrip && PathReach < keep)
				{
					Destroy(wood.pathStrip);
					wood.pathStrip = null;
				}
				if (wood.low && SmallEnd < keep)
				{
					wood.low = false;
					listsStale |= wood.small.Length > 0;
				}
				low += wood.low ? 1 : 0;
				withPaths += wood.pathStrip ? 1 : 0;
			}
			foreach (int cell in scratch)
			{
				if (planning.Contains(cell))
				{
					// (being planned again: it comes down once that plan is in, if still unkept)
					continue;
				}
				loader.Cancel(FrameBudget.Builder.Woods, cell);
				loader.Cancel(FrameBudget.Builder.Woods, PathsKey + cell);
				TakeDown(cell);
			}
			CellsLow = low;
			CellsWithPaths = withPaths;
		}

		/// A path reads by its width, not a height: for the loader's order only (the bigger on screen first)
		private const float PathHeight = 1;

		/// Asks the loader for a piece of a cell's work, or moves it in the order: the camera's own cell and its
		/// neighbours first, then what enters view soonest (at the range the entry is drawn to), the bigger on screen first
		private void AskFor(int cell, long key, float range, float height, Built wood)
		{
			LoadClass rank = loader.Guaranteed(cell) ? LoadClass.Guarantee : LoadClass.View;
			float enters = loader.Enters(cell, range);
			float size = height / Mathf.Max(1, loader.Distance(cell)) * loader.Weight(cell);
			if (loader.Reorder(FrameBudget.Builder.Woods, key, rank, enters, size))
			{
				return;
			}
			if (wood != null)
			{
				loader.Ask(FrameBudget.Builder.Woods, key, rank, enters, size, () => Paths(cell, wood), () => wood.laying = false);
			}
			else
			{
				loader.Ask(FrameBudget.Builder.Woods, key, rank, enters, size, () => Begin(cell), () => Abandoned(cell));
			}
		}

		/// A built cell's paths as the loader starts them; null (nothing to do after all) if the cell has been planned
		/// again or taken down since, or its strip is laid or being laid
		private IEnumerator Paths(int cell, Built wood)
		{
			if (!built.TryGetValue(cell, out Built stands) || stands != wood || wood.pathStrip || wood.laying)
			{
				return null;
			}
			return Timed(LayPaths(cell, wood));
		}

		/// A cell's plan as the loader starts it; null (nothing to do after all) if it stands already and isn't to be
		/// planned again, or is being planned
		private IEnumerator Begin(int cell)
		{
			wanted.Remove(cell);
			bool again = replan.Remove(cell);
			if (built.ContainsKey(cell) && !again || !planning.Add(cell))
			{
				return null;
			}
			return Timed(Planner(cell));
		}

		/// A step of the loader's on the woods' work, timed for the report
		private IEnumerator Timed(IEnumerator work)
		{
			while (true)
			{
				System.Diagnostics.Stopwatch step = System.Diagnostics.Stopwatch.StartNew();
				bool more = work.MoveNext();
				SlowestStepMs = System.Math.Max(SlowestStepMs, step.Elapsed.TotalMilliseconds);
				if (!more)
				{
					yield break;
				}
				yield return work.Current;
			}
		}

		/// A plan the loader gave up on (it threw): what it held is let go, so the cell may be asked for again and no
		/// other cell waits for points it was making
		private void Abandoned(int cell)
		{
			planning.Remove(cell);
			scratch.Clear();
			foreach (KeyValuePair<int, int> making in fieldsMaking)
			{
				if (making.Value == cell)
				{
					scratch.Add(making.Key);
				}
			}
			foreach (int field in scratch)
			{
				fieldsMaking.Remove(field);
			}
			if (built.TryGetValue(cell, out Built wood))
			{
				wood.laying = false;
			}
		}

		/// A built cell's woods taken away whole
		private void TakeDown(int cell)
		{
			if (!built.TryGetValue(cell, out Built wood))
			{
				return;
			}
			Plants -= wood.trees.Length + wood.small.Length;
			if (wood.pathStrip)
			{
				Destroy(wood.pathStrip);
			}
			built.Remove(cell);
			replan.Remove(cell);
			wanted.Remove(cell);
			listsStale = true;
		}

		/// Whether every wooded cell within reach (m) of the camera, as the loader last judged it, is planned and placed:
		/// what the loading screen waits for (Frontend), as the woods reach much further than can be seen from the ground.
		/// False until the woods have answered the loader's latest round
		public bool SettledWithin(float reach)
		{
			if (cells == null || !loader)
			{
				return cells != null;
			}
			if (models == null || askedRound == 0 || askedRound != loader.Round || wantRound)
			{
				return false;
			}
			return !AnyWithin(wanted, reach) && !AnyWithin(planning, reach) && !AnyWithin(replan, reach);
		}

		private bool AnyWithin(IEnumerable<int> list, float reach)
		{
			Vector3 camera = loader.Window.Camera;
			foreach (int cell in list)
			{
				if ((cells.Seeds[cell] - camera).sqrMagnitude < reach * reach)
				{
					return true;
				}
			}
			return false;
		}

		/// Plans a built cell over again, its old plants standing until the new ones are ready (LiveTuning)
		public static void Replan(string bodyName, int cell)
		{
			foreach (LayoutWoods woods in live)
			{
				if (woods.body.bodyName == bodyName)
				{
					woods.Replan(cell);
				}
			}
		}

		/// The same for every built Energy garden, as their planting has changed; which cells
		public static List<int> ReplanEnergyGardens()
		{
			List<int> cells = new();
			foreach (LayoutWoods woods in live)
			{
				foreach (int cell in woods.built.Keys)
				{
					if (woods.landUse.Uses[cell] == LandUse.EnergyGardens)
					{
						woods.replan.Add(cell);
						cells.Add(cell);
					}
				}
				woods.wantRound = true;
			}
			return cells;
		}

		private void Replan(int cell)
		{
			none.Remove(cell);
			if (built.ContainsKey(cell) || planning.Contains(cell))
			{
				replan.Add(cell);
			}
			// (LiveTuning's CellLoader.Rebuild brings a round too; the woods keep their own way in, Replan, and so do
			// not listen to the loader's Rebuilt as well)
			wantRound = true;
		}

		private IEnumerator Planner(int cell) => seeding.Plants(cell) ? BuildSeeded(cell) : Build(cell);

		/// Works out every wood across cells again from nothing, with each cell's ground asked afresh (LiveTuning). backwards:
		/// the cells near each one taken the other way round, which must change nothing
		public static void ReplanSeeded(bool backwards = false)
		{
			foreach (LayoutWoods woods in live)
			{
				woods.seeding.Backwards = backwards;
				woods.fields.Clear();
				woods.none.Clear();
				foreach (int cell in woods.built.Keys)
				{
					if (woods.seeding.Plants(cell))
					{
						woods.replan.Add(cell);
					}
				}
				woods.wantRound = true;
			}
		}

		/// One cell: its plan read and lattice laid on a worker, the ground asked of the planet's shape (the same heights
		/// as the fine ground, the layout's edits made on them), its stands planned on a worker, and its plants joined
		private IEnumerator Build(int cell)
		{
			Cover kind = cover.Covers[cell];
			float reach = landUse.Reach[cell];
			int wooded = 0, neighbours = cells.CornerCount(cell);
			for (int k = 0; k < neighbours; k++)
			{
				wooded += WoodRecipes.Wooded(cover.Covers[cells.Neighbour(cell, k)]) ? 1 : 0;
			}
			Task<(CellPlan plan, WoodGround ground, Vector3[] directions)> reading = Task.Run(() =>
			{
				CellPlan plan;
				lock (reader)
				{
					plan = reader.Read(cell);
				}
				WoodGround ground = WoodGround.Over(plan);
				Vector3[] directions = new Vector3[ground.Points.Count];
				for (int i = 0; i < directions.Length; i++)
				{
					directions[i] = plan.surface.Foot(plan.ToWorld(ground.Points[i]));
				}
				return (plan, ground, directions);
			});
			while (!reading.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			(CellPlan plan, WoodGround ground, Vector3[] directions) read = reading.Result;
			if (read.directions.Length == 0)
			{
				planning.Remove(cell);
				none.Add(cell);
				yield break;
			}
			float[] heights = null;
			bool answered = false;
			host.AskHeights(read.directions, got =>
			{
				heights = got;
				answered = true;
			});
			while (!answered)
			{
				yield return FrameBudget.Wait;
			}
			if (heights == null)
			{
				planning.Remove(cell);
				yield break;
			}
			float scale = host.Scale;
			float sea = seaLevel;
			Task<Built> planningTask = Task.Run(() =>
			{
				System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
				host.Edit(read.directions, heights);
				Seat?.Invoke(read.directions, heights, scale);
				float[] metres = new float[heights.Length];
				for (int i = 0; i < metres.Length; i++)
				{
					metres[i] = heights[i] * scale;
				}
				read.ground.Metres = metres;
				WoodRecipe recipe = WoodRecipes.For(read.plan.use, kind, read.plan.band, reach);
				if (recipe == null)
				{
					return null;
				}
				float half = read.plan.use == LandUse.Wild ? 0.5f : 1;
				List<List<Vector2>> paths = new();
				List<WoodPlant> plants = WoodStands.Plan(read.plan, read.ground, recipe, rules, sea, wooded, neighbours, half, paths);
				Built result = Place(read.plan, read.ground, plants);
				foreach (List<Vector2> path in paths)
				{
					result.paths.Add(path.ConvertAll(p => read.plan.surface.Foot(read.plan.ToWorld(p))).ToArray());
				}
				SlowestWorkerMs = System.Math.Max(SlowestWorkerMs, clock.Elapsed.TotalMilliseconds);
				return result;
			});
			while (!planningTask.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			Finish(cell, planningTask);
			Built made = planningTask.IsCompletedSuccessfully ? planningTask.Result : null;
			// Its paths at once if the cell is built down to them already; otherwise when the loader's judgement comes to them
			if (made != null && made.paths.Count > 0 && loader.LeastRange(cell) <= PathReach)
			{
				IEnumerator laying = LayPaths(cell, made);
				while (laying.MoveNext())
				{
					yield return laying.Current;
				}
				// (asked to be planned again while its paths were laid: a round, to ask for it)
				wantRound |= replan.Contains(cell);
			}
		}

		/// A cell's woodland paths as one strip in the paths' material and look (PathStyle), on the ground's own heights, with
		/// the layout's edits made on them, as the lanes are laid
		private IEnumerator LayPaths(int cell, Built made)
		{
			made.laying = true;
			ISurface surface = host.Surface;
			float half = Heliopause.GeometryNodes.Socket.WoodlandPath.WayWidth / 2;
			List<Vector3> directions = new();
			foreach (Vector3[] path in made.paths)
			{
				for (int i = 0; i < path.Length; i++)
				{
					Vector3 point = surface.At(path[i], seedLevel);
					Vector3 along = surface.At(path[Mathf.Min(i + 1, path.Length - 1)], seedLevel) - surface.At(path[Mathf.Max(i - 1, 0)], seedLevel);
					Vector3 across = Vector3.Cross(surface.Up(point), along).normalized * half;
					directions.Add(surface.Foot(point + across));
					directions.Add(surface.Foot(point - across));
				}
			}
			Vector3[] feet = directions.ToArray();
			float[] heights = null;
			bool answered = false;
			host.AskHeights(feet, got =>
			{
				heights = got;
				answered = true;
			});
			while (!answered)
			{
				yield return FrameBudget.Wait;
			}
			if (heights == null)
			{
				made.laying = false;
				yield break;
			}
			float scale = host.Scale;
			Task edit = Task.Run(() => host.Edit(feet, heights));
			while (!edit.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			Vector3[] vertices = new Vector3[feet.Length];
			Color[] colours = new Color[feet.Length];
			Color earth = Heliopause.GeometryNodes.PathStyle.Surface(Heliopause.GeometryNodes.SocketKind.WoodlandPath);
			for (int i = 0; i < feet.Length; i++)
			{
				vertices[i] = surface.At(feet[i], heights[i] * scale + PathLift);
				colours[i] = earth;
			}
			List<int> triangles = new();
			int first = 0;
			foreach (Vector3[] path in made.paths)
			{
				for (int i = 0; i + 1 < path.Length; i++)
				{
					int a = first + 2 * i, b = a + 2;
					bool up = Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[a + 1] - vertices[a]), surface.Up(vertices[a])) > 0;
					triangles.AddRange(up ? new[] { a, b, a + 1, a + 1, b, b + 1 } : new[] { a, a + 1, b, a + 1, b + 1, b });
				}
				first += 2 * path.Length;
			}
			Mesh strip = new() { name = "Woodland paths", indexFormat = IndexFormat.UInt32, vertices = vertices, colors = colours };
			strip.SetTriangles(triangles, 0);
			strip.RecalculateNormals();
			strip.RecalculateBounds();
			made.laying = false;
			// (planned again or taken down while the strip was being laid: it is no one's)
			if (!built.TryGetValue(cell, out Built stands) || stands != made)
			{
				Destroy(strip);
				yield break;
			}
			made.pathStrip = strip;
			CellsWithPaths++;
		}

		private void Finish(int cell, Task<Built> planningTask)
		{
			planning.Remove(cell);
			// (asked to be planned again while this plan was being made: a round, to ask for it)
			wantRound |= replan.Contains(cell);
			if (planningTask.IsFaulted)
			{
				// Failed work, not a cell with no wood: thrown to the loader, which logs it, calls Abandoned and refuses the
				// cell for its back-off (CellLoader.FailBackOff); OnJudged asks for it again after
				throw new System.InvalidOperationException($"Layout woods: cell {cell} couldn't be planned", planningTask.Exception?.GetBaseException());
			}
			if (planningTask.Result == null)
			{
				none.Add(cell);
				return;
			}
			Built made = planningTask.Result;
			// Built down to the understorey if the loader's last judgement of the cell says so, or the wood it replaces was
			made.low = loader.LeastRange(cell) <= SmallEnd;
			if (built.TryGetValue(cell, out Built old))
			{
				made.low |= old.low;
				bool again = replan.Contains(cell);
				// (its paths asked for and not yet laid are the old wood's: the new one's are asked for afresh)
				loader.Cancel(FrameBudget.Builder.Woods, PathsKey + cell);
				TakeDown(cell);
				if (again)
				{
					replan.Add(cell);
				}
			}
			built[cell] = made;
			Plants += made.trees.Length + made.small.Length;
			CellsLow += made.low ? 1 : 0;
			listsStale = true;
			// (the camera has gone since the plan began, a jump say, and the loader keeps nothing here: a round, to take it down)
			wantRound |= treeEnd < loader.KeepRange(cell);
		}

		/// A cell of a wood across cells: the ground of every planted cell that can reach it, then the seeding on a worker
		private IEnumerator BuildSeeded(int cell)
		{
			Dictionary<int, WoodField> near = new();
			foreach (int other in seeding.Near(cell))
			{
				IEnumerator making = MakeField(other, cell);
				while (making.MoveNext())
				{
					yield return making.Current;
				}
				if (!fields.TryGetValue(other, out WoodField field))
				{
					planning.Remove(cell);
					yield break;
				}
				near[other] = field;
			}
			Task<Built> planningTask = Task.Run(() =>
			{
				System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
				List<WoodPlant> plants = seeding.Plan(cell, near);
				Built result = Place(near[cell].plan, near[cell].ground, plants);
				SlowestWorkerMs = System.Math.Max(SlowestWorkerMs, clock.Elapsed.TotalMilliseconds);
				return result;
			});
			while (!planningTask.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			Finish(cell, planningTask);
		}

		/// One planted cell's points, once, however many cells want them. wanting: the cell whose plan asks, which holds the
		/// making until it is done (Abandoned lets go of it)
		private IEnumerator MakeField(int cell, int wanting)
		{
			while (!fields.ContainsKey(cell) && !fieldsMaking.TryAdd(cell, wanting))
			{
				yield return FrameBudget.Wait;
			}
			if (fields.ContainsKey(cell))
			{
				yield break;
			}
			Task<WoodField> reading = Task.Run(() => seeding.Read(cell, reader));
			while (!reading.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (reading.IsFaulted)
			{
				Debug.LogWarning($"Layout woods: cell {cell} couldn't be read: {reading.Exception?.GetBaseException()}");
				fieldsMaking.Remove(cell);
				yield break;
			}
			WoodField field = reading.Result;
			float[] heights = null;
			bool answered = false;
			host.AskHeights(field.directions, got =>
			{
				heights = got;
				answered = true;
			});
			while (!answered)
			{
				yield return FrameBudget.Wait;
			}
			if (heights == null)
			{
				fieldsMaking.Remove(cell);
				yield break;
			}
			float scale = host.Scale;
			float sea = seaLevel;
			Task settling = Task.Run(() =>
			{
				host.Edit(field.directions, heights);
				Seat?.Invoke(field.directions, heights, scale);
				float[] metres = new float[heights.Length];
				for (int i = 0; i < metres.Length; i++)
				{
					metres[i] = heights[i] * scale;
				}
				field.ground.Metres = metres;
				seeding.Settle(field, sea);
			});
			while (!settling.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			fieldsMaking.Remove(cell);
			if (settling.IsFaulted)
			{
				Debug.LogWarning($"Layout woods: cell {cell}'s ground couldn't be worked out: {settling.Exception?.GetBaseException()}");
				yield break;
			}
			fields[cell] = field;
		}

		/// Each plant's matrix in the planet's frame: standing straight up from the planet's centre, sunk a little, more on a
		/// slope. The plan's plants in two lists, each in the plan's order: the canopy, and the understorey (the models drawn
		/// as small ones), so a cell not built down to its understorey is never walked through it
		private Built Place(CellPlan plan, WoodGround ground, List<WoodPlant> plants)
		{
			List<Placed> trees = new(plants.Count), small = new();
			ISurface surface = plan.surface;
			float radius = 0, highest = 0, tallest = 0;
			foreach (WoodPlant plant in plants)
			{
				if (!modelIndex.TryGetValue(plant.model, out int m))
				{
					continue;
				}
				Model model = models[m];
				float height = plant.metres > 0 ? plant.metres : ground.At(plant.at);
				if (float.IsNaN(height))
				{
					continue;
				}
				Vector3 point = plan.ToWorld(plant.at);
				Vector3 up = surface.Up(point);
				float scale = plant.height / model.height;
				float trunk = plant.solid ? model.trunkRadius * scale : 0;
				Vector3 position = surface.At(surface.Foot(point), height - Sink - ground.Slope(plant.at) * 0.4f);
				Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, up).normalized, up) * Quaternion.Euler(0, plant.yaw, 0);
				(model.small ? small : trees).Add(new Placed
				{
					model = m, matrix = Matrix4x4.TRS(position, rotation, Vector3.one * scale) * model.local, position = position, trunk = trunk,
				});
				radius = Mathf.Max(radius, plant.at.magnitude);
				highest = Mathf.Max(highest, position.magnitude);
				tallest = Mathf.Max(tallest, plant.height);
			}
			return new Built
			{
				centre = surface.At(surface.Foot(plan.seed), surface.Level(plan.seed)), radius = radius, trees = trees.ToArray(), small = small.ToArray(),
				highest = highest, tallest = tallest,
				paths = new List<Vector3[]>(),
			};
		}

		/// The lists of what stands in view, by model and level: only when the camera has moved or turned enough
		private void MakeLists(Vector3 camera, Vector3 look, float halfView)
		{
			System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
			listedAt = camera;
			listedLook = look;
			listsStale = false;
			foreach (Model model in models)
			{
				model.nearList.Clear();
				model.farList.Clear();
				model.farShadowList.Clear();
				model.nearRuns.Clear();
				model.farRuns.Clear();
				model.farShadowRuns.Clear();
			}
			float cone = Mathf.Min(89, halfView + ConeMargin);
			float horizon = host.HorizonFrom(camera) + 600;
			float end = Mathf.Min(treeEnd, horizon);
			// (only with a table that holds for as far as these lists will stand)
			bool groundJudges = this.horizon != null && this.horizon.Current != null && this.horizon.Covers(camera, MoveAgain);
			listedCeiling = groundJudges ? this.horizon.Ceiling : 0;
			GroundHid = 0;
			listing.Clear();
			foreach (Built cell in built.Values)
			{
				Vector3 toCell = cell.centre - camera;
				float distance = toCell.magnitude;
				if (distance - cell.radius > end)
				{
					continue;
				}
				// Out only when the whole cell is: its centre's bearing less the angle its plants spread round it. By the centre
				// alone, a wood flown up to at its edge vanished whole a few metres short, as its centre swung out of the cone
				// (Majeric, 2026-11-03)
				float spread = Mathf.Asin(Mathf.Min(1, (cell.radius + CasterHeight) / Mathf.Max(distance, 1))) * Mathf.Rad2Deg;
				if (distance > ConeFrom && Vector3.Angle(toCell, look) > cone + spread)
				{
					continue;
				}
				if (groundJudges && this.horizon.Hides(cell.centre, cell.radius, cell.highest + cell.tallest + 1))
				{
					GroundHid++;
					continue;
				}
				cell.distance = distance;
				listing.Add(cell);
			}
			listing.Sort(Nearer);
			for (int c = 0; c < listing.Count; c++)
			{
				Built cell = listing[c];
				float distance = cell.distance;
				bool wholeFar = distance - cell.radius > TreeNear + TreeBand + MoveAgain;
				ListPlants(cell.trees, c, camera, distance, wholeFar);
				// (the understorey only of a cell built down to it: the loader's judgement, made once a round)
				if (cell.low)
				{
					ListPlants(cell.small, c, camera, distance, wholeFar);
				}
			}
			ListMs = clock.Elapsed.TotalMilliseconds;
		}

		/// One of a cell's lists of plants (its canopy, its understorey) into the models' lists by distance
		private void ListPlants(Placed[] plants, int c, Vector3 camera, float distance, bool wholeFar)
		{
			foreach (Placed plant in plants)
			{
				Model model = models[plant.model];
				float near = model.small ? SmallNear : TreeNear;
				float band = (model.small ? SmallBand : TreeBand) + MoveAgain;
				float d = wholeFar && !model.small ? distance : (plant.position - camera).magnitude;
				if (model.small && d > SmallEnd)
				{
					continue;
				}
				if (d < near + band)
				{
					Listed(model.nearList, model.nearRuns, c, plant);
				}
				if (d > near - band)
				{
					if (d < FarShadows)
					{
						Listed(model.farShadowList, model.farShadowRuns, c, plant);
					}
					else
					{
						Listed(model.farList, model.farRuns, c, plant);
					}
				}
			}
		}

		/// A plant added to a list, in its cell's run, whose box is round the plants' roots
		private static void Listed(List<Matrix4x4> list, List<Run> runs, int cell, Placed plant)
		{
			int last = runs.Count - 1;
			if (last < 0 || runs[last].cell != cell)
			{
				runs.Add(new Run { cell = cell, start = list.Count, min = plant.position, max = plant.position });
			}
			else
			{
				Run run = runs[last];
				run.min = Vector3.Min(run.min, plant.position);
				run.max = Vector3.Max(run.max, plant.position);
				runs[last] = run;
			}
			list.Add(plant.matrix);
		}

		private void LateUpdate()
		{
			using (DrawMarker.Auto())
			{
				DrawWoods();
			}
		}

		private void DrawWoods()
		{
			Camera cam = Camera.main;
			DrawCalls = DrawnInstances = 0;
			DrawnTriangles = 0;
			if (!cam || models == null || blocks == null)
			{
				return;
			}
			Vector3 camera = transform.InverseTransformPoint(cam.transform.position);
			// (as high as the loader judges anything: above it nothing is built or drawn)
			if (Mathf.Abs(host.Surface.Level(camera) - seedLevel) > CellLoader.Highest)
			{
				return;
			}
			Vector3 look = transform.InverseTransformDirection(cam.transform.forward);
			horizon ??= GroundHorizon.For(body ? body.bodyName : null, treeEnd, HorizonAcross, HorizonAgain, HorizonRise);
			horizon?.Look(camera);
			// (risen past what the lists' table allowed: what it hid may show)
			listsStale |= listedCeiling > 0 && camera.magnitude > listedCeiling;
			if (listsStale || (camera - listedAt).sqrMagnitude > MoveAgain * MoveAgain || Vector3.Angle(look, listedLook) > TurnAgain)
			{
				float halfView = Mathf.Atan(Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Mathf.Max(1, cam.aspect)) * Mathf.Rad2Deg;
				MakeLists(camera, look, halfView);
			}
			Matrix4x4 bodyToWorld = transform.localToWorldMatrix;
			foreach (MaterialPropertyBlock block in blocks)
			{
				block.SetMatrix(HabitatToWorld, bodyToWorld);
			}
			// A call is one thing to the view and to each shadow cascade, so the casters' calls are kept to CastSpan
			foreach (Model model in models)
			{
				int fade = model.small ? 2 : 0;
				Submit(bodyToWorld, model.near, model.nearList, model.nearRuns, CastSpan, ShadowCastingMode.On, blocks[fade]);
				Part[] far = model.far.Length > 0 && !LayoutTiles.NearModelsOnly ? model.far : model.near;
				Submit(bodyToWorld, far, model.farShadowList, model.farShadowRuns, CastSpan, ShadowCastingMode.On, blocks[fade + 1]);
				Submit(bodyToWorld, far, model.farList, model.farRuns, float.PositiveInfinity, ShadowCastingMode.Off, blocks[fade + 1]);
			}
			DrawPaths(camera, bodyToWorld);
		}

		/// Every model of the woods, a line each, as last listed for the camera: what it costs to draw as it stands. Tabs
		/// between: name, height (m), small or tree, its near level's triangles and its far level's (0: it has none), then
		/// the plants listed near, far and casting a shadow, and far without
		public void Costs(System.Text.StringBuilder sb)
		{
			if (models == null)
			{
				return;
			}
			foreach (Model model in models)
			{
				long near = 0, far = 0;
				foreach (Part part in model.near)
				{
					near += part.triangles;
				}
				foreach (Part part in model.far)
				{
					far += part.triangles;
				}
				sb.AppendLine($"{model.name}\t{model.height:F1}\t{(model.small ? "small" : "tree")}\t{near}\t{far}\t{model.nearList.Count}\t{model.farShadowList.Count}\t{model.farList.Count}");
			}
		}

		/// The woodland paths of the cells near enough to see them
		private void DrawPaths(Vector3 camera, Matrix4x4 bodyToWorld)
		{
			RenderParams draw = new(LayoutEdges.PathStripMaterial) { layer = gameObject.layer, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
			foreach (Built cell in built.Values)
			{
				if (cell.pathStrip && (cell.centre - camera).sqrMagnitude < (PathReach + cell.radius) * (PathReach + cell.radius))
				{
					Graphics.RenderMesh(draw, cell.pathStrip, 0, bodyToWorld);
					DrawCalls++;
				}
			}
		}

		/// A list drawn in calls of consecutive runs, as many as fit a batch and span at most span, each with its runs' bounds
		private void Submit(Matrix4x4 bodyToWorld, Part[] parts, List<Matrix4x4> matrices, List<Run> runs, float span, ShadowCastingMode shadows,
			MaterialPropertyBlock block)
		{
			if (matrices.Count == 0)
			{
				return;
			}
			int first = 0;
			while (first < runs.Count)
			{
				int start = runs[first].start;
				Vector3 min = runs[first].min, max = runs[first].max;
				int next = first + 1;
				while (next < runs.Count && End(runs, next, matrices.Count) - start <= BatchSize)
				{
					Vector3 low = Vector3.Min(min, runs[next].min), high = Vector3.Max(max, runs[next].max);
					Vector3 size = high - low;
					if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > span)
					{
						break;
					}
					min = low;
					max = high;
					next++;
				}
				int end = End(runs, next - 1, matrices.Count);
				// (the span is the roots'; the bounds reach as far again as the tallest tree)
				Bounds bounds = ToWorld(bodyToWorld, min - Vector3.one * CasterHeight, max + Vector3.one * CasterHeight);
				foreach (Part part in parts)
				{
					RenderParams rp = new(part.material)
					{
						worldBounds = bounds, matProps = block, shadowCastingMode = shadows, receiveShadows = true, layer = gameObject.layer,
					};
					for (int at = start; at < end; at += BatchSize)
					{
						int count = Mathf.Min(BatchSize, end - at);
						Graphics.RenderMeshInstanced(rp, part.mesh, part.submesh, matrices, count, at);
						DrawCalls++;
						DrawnTriangles += (long)part.triangles * count;
					}
				}
				first = next;
			}
			DrawnInstances += matrices.Count;
		}

		/// Where a run's plants end in its list
		private static int End(List<Run> runs, int run, int total) => run + 1 < runs.Count ? runs[run + 1].start : total;

		/// A box in the planet's frame, as a box in the world
		private static Bounds ToWorld(Matrix4x4 bodyToWorld, Vector3 min, Vector3 max)
		{
			Vector3 half = (max - min) * 0.5f;
			Vector3 extents = new(
				Mathf.Abs(bodyToWorld.m00) * half.x + Mathf.Abs(bodyToWorld.m01) * half.y + Mathf.Abs(bodyToWorld.m02) * half.z,
				Mathf.Abs(bodyToWorld.m10) * half.x + Mathf.Abs(bodyToWorld.m11) * half.y + Mathf.Abs(bodyToWorld.m12) * half.z,
				Mathf.Abs(bodyToWorld.m20) * half.x + Mathf.Abs(bodyToWorld.m21) * half.y + Mathf.Abs(bodyToWorld.m22) * half.z);
			return new Bounds(bodyToWorld.MultiplyPoint3x4((min + max) * 0.5f), extents * 2);
		}

		/// Pooled capsules on the trunks nearest the walker and the ship
		private void Trunks()
		{
			int used = 0;
			PlayerController player = GameWorld.CurrentOrScene.Player;
			if (player)
			{
				used = TrunksRound(transform.InverseTransformPoint(player.transform.position), used);
			}
			if (Ship.Main)
			{
				used = TrunksRound(transform.InverseTransformPoint(Ship.Main.transform.position), used);
			}
			for (int k = used; k < capsules.Length; k++)
			{
				if (capsules[k].gameObject.activeSelf)
				{
					capsules[k].gameObject.SetActive(false);
				}
			}
		}

		private int TrunksRound(Vector3 at, int used)
		{
			foreach (Built cell in built.Values)
			{
				if ((cell.centre - at).sqrMagnitude > (cell.radius + TrunkReach) * (cell.radius + TrunkReach))
				{
					continue;
				}
				used = TrunksOf(cell.trees, at, used);
				used = TrunksOf(cell.small, at, used);
			}
			return used;
		}

		private int TrunksOf(Placed[] plants, Vector3 at, int used)
		{
			foreach (Placed plant in plants)
			{
				if (plant.trunk <= 0 || used >= capsules.Length || (plant.position - at).sqrMagnitude > TrunkReach * TrunkReach)
				{
					continue;
				}
				CapsuleCollider capsule = capsules[used++];
				Transform trunk = capsule.transform;
				trunk.localPosition = plant.position;
				trunk.localRotation = Quaternion.FromToRotation(Vector3.up, host.Surface.Up(plant.position));
				capsule.radius = plant.trunk;
				capsule.height = Mathf.Max(plant.trunk * 2, 6);
				capsule.center = Vector3.up * 3;
				if (!capsule.gameObject.activeSelf)
				{
					capsule.gameObject.SetActive(true);
				}
			}
			return used;
		}

		/// The best cell to go and see a wood at, for TestSites' "wood-&lt;kind&gt;": woods all round it, on the gentlest
		/// ground. Bamboo is the tropical woods near places (WoodRecipes). -1 if there's none
		public static int SiteCell(string kind)
		{
			string name = "Humble Abode";
			WorldCells cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{name} Cells.bytes"));
			WorldCover cover = WorldCover.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{name} Cover.bytes"));
			WorldLandUse landUse = WorldLandUse.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{name} Land Use.bytes"));
			bool bamboo = kind == "bamboo";
			if (!System.Enum.TryParse(bamboo ? "Rainforest" : kind, true, out Cover wanted))
			{
				return -1;
			}
			int best = -1;
			float bestScore = float.NegativeInfinity;
			for (int c = 0; c < cells.Count; c++)
			{
				bool nearPlace = landUse.Reach[c] <= WoodRecipes.BambooWithin;
				if (cover.Covers[c] != wanted || landUse.Uses[c] != LandUse.Woodland || wanted == Cover.Rainforest && bamboo != nearPlace)
				{
					continue;
				}
				int wooded = 0;
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					wooded += WoodRecipes.Wooded(cover.Covers[cells.Neighbour(c, k)]) ? 1 : 0;
				}
				// (a mangrove's on the shore, where the highest cell is the likeliest to be land)
				float score = wanted == Cover.Mangrove ? cells.Mean[c] : wooded * 40f / cells.CornerCount(c) - (cells.High[c] - cells.Low[c]);
				if (score > bestScore)
				{
					bestScore = score;
					best = c;
				}
			}
			return best;
		}

		/// A spot among a built cell's plants (between two of its trees) in the planet's frame, to stand a visitor in the
		/// wood rather than on the cell's middle; false until the cell is built
		public bool StandIn(int cell, out Vector3 spot)
		{
			spot = Vector3.zero;
			if (!built.TryGetValue(cell, out Built wood))
			{
				return false;
			}
			Placed[] plants = wood.trees.Length >= 2 ? wood.trees : wood.small;
			if (plants.Length < 2)
			{
				return false;
			}
			int middle = plants.Length / 2;
			spot = (plants[middle].position + plants[middle - 1].position) / 2;
			return true;
		}

		private void OnDestroy()
		{
			if (loader)
			{
				loader.Judged -= OnJudged;
				loader.CancelAll(FrameBudget.Builder.Woods);
			}
			reader?.Dispose();
			foreach (Material material in materials.Values)
			{
				if (material)
				{
					Destroy(material);
				}
			}
			live.Remove(this);
		}
	}
}
