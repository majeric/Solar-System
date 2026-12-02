using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The tall things seen from afar (docs/cell-loading-plan.md, section 5; docs/settlement-plan.html, "Performance": "the skyline
	/// is what makes a city read from afar"): the cities' sky towers, the settlements' heroes and the landmarks, the wind turbines
	/// and the railways' viaducts each have a coarse stand-in on the planet's coarse heights, drawn wherever the real thing isn't
	/// built or is past the tiles' reach, as far as the thing itself stands two pixels tall and the horizon lets it be seen.
	///
	/// WHAT. A catalogue of the cells that hold such things is made once on a worker as the layout starts (CitySkyline.Catalogue),
	/// from the baked plan alone. A sky tower's stand-in is the tower put together as CityComposer puts it, each part at a low
	/// resolution; a hero's or a turbine's is its baked model; a viaduct's is its deck and piers as boxes, one mesh for a cell's
	/// stretch of a line.
	///
	/// WHEN. After each of the loader's rounds every catalogued cell is judged by the round's window (ViewWindow.Passes at the
	/// cell's tallest thing's own range, less where the horizon hides it), and its stand-ins asked of the loader on the StandIns
	/// lane: a cell a piece of work, by when it enters view and its size. Higher than the loader judges anything, the same
	/// judgement is made here by distance alone, twice a second at most, so a city's towers stand from high flight and orbit.
	///
	/// DRAWN IN AREAS. Past the hand-over's band the stand-ins of an area (AreaSize across) are merged into one mesh a material,
	/// and their own objects hidden; a cell that comes into the band takes its area's merge apart, so each of its stand-ins can
	/// hand over alone.
	///
	/// THE HAND-OVER. A stand-in stays until its real thing has finished building and has had time to dissolve in, goes then if
	/// the real thing is within the tiles' reach, and comes back the moment the real thing is taken away again or passes out of
	/// the tiles' reach (Majeric, 2026-11-18, snapshot QW37: the towers "showed up initially and then poppped back in"). Only the
	/// cells within a little more than the tiles' reach are asked this, each frame: a handful
	public partial class CitySkyline
	{
		/// The least a thing stands to have a stand-in (m), the one number that decides what has one. Each is then drawn as far
		/// as it stands two pixels tall (its height times LayoutTiles.RangePerMetre, the rule the tiles draw by, without their
		/// cap), less where the horizon hides it: at 8.5 m, from 4 km. Settable in play
		public static float LeastHeight = 8.5f;

		/// How long a stand-in stays after its real thing is built (s): the time the real thing takes to dissolve in. Settable in play
		public static float Dissolve = 1.5f;

		/// How far across an area is whose far stand-ins are drawn as one (m). Settable before play
		public static float AreaSize = 2000;

		/// How many cells' stand-ins are made at once: each waits a frame or two on the ground's heights
		private const int AtOnce = 4;

		/// The real thing is drawn to the tiles' reach, its far level dissolving out there as the stand-in comes in
		private const float HandOver = LayoutTiles.FarReach - 10;

		/// Cells within this of the hand-over (m) are asked each frame whether their real things stand: more than the camera
		/// moves between two rounds
		private const float EdgeBand = 150;

		/// A cell's stand-ins are kept this far past the range that asked for them (m), so a camera at the edge makes none twice
		private const float KeepPast = 200;

		/// A stand-in whose cell can't be read thrice is given up
		private const int MostTries = 3;

		/// The resolution of a sky tower's parts round their plan
		private const int Resolution = 12;

		/// An area is merged again once nothing in it has changed for this long (s), and at the latest after the second
		private const float MergeAfter = 0.5f, MergeAtLatest = 3;

		/// Above the loader's rounds, the judgement here is made again when the camera has moved this far (m), and no sooner
		/// than this (s)
		private const float OwnStep = 250, OwnEvery = 0.5f;

		/// Whether a cell's real things standing at least so high (m) are all built and showing: LayoutEdges.BuiltDownTo
		public System.Func<int, float, bool> RealBuilt;

		/// The tiles and their kinds a sky tower's parts are drawn by, near and far (the edges' own, or the dual contouring
		/// world's): set by whoever made this, before its first tick. Without them no tower is drawn
		public LayoutTiles Tiles;
		public Dictionary<string, int> Kits;

		/// Whether every catalogued cell within the tiles' reach of the camera that has been asked for has had its tall things
		/// made: what the loading screen waits for with the edges, since the sky towers there are drawn only by this. A cell the
		/// window has not asked for (out of view) is not waited for
		public bool NearSettled
		{
			get
			{
				if (loader == null || destroyed)
				{
					return true;
				}
				if (sites == null)
				{
					return cataloguing == null;
				}
				Vector3 camera = loader.WindowNow.Camera;
				foreach (Site site in sites)
				{
					if (site.state == State.Asked && (site.middle - camera).magnitude - site.extent < LayoutTiles.FarReach)
					{
						return false;
					}
				}
				return true;
			}
		}

		/// Whether the real viaduct over a cell's stretch of a line is built and showing: the cell, the line (its corridor's number
		/// in WorldCorridors, -1 unknown) and the stretch's first and last points along it. LayoutEdges.ViaductBuilt
		public System.Func<int, int, int, int, bool> RailBuilt;

		private enum Kind
		{
			SkyTower,
			Hero,
			Turbine,
			Viaduct,
		}

		private static readonly string[] GroupNames = { "Sky Towers", "Heroes", "Turbines", "Viaducts", "Far Areas" };
		private const int FarAreas = 4;

		private enum State
		{
			/// Nothing made, nothing asked
			Idle,

			/// Asked of the loader, waiting or under way
			Asked,

			Made,

			/// Nothing here stands tall enough, or it couldn't be made
			Empty,
		}

		/// A feature with a stand-in: the plan's own feature, where it stands and faces, how tall
		private sealed class Tall
		{
			public Kind kind;
			public CellFeature feature;
			public Vector3 foot, ahead;
			public float height;
			public string name, graph, key;
		}

		/// A cell's stretch of a viaduct: the line and its first point's number along it, each point's foot and track height
		/// (m over the base surface), the tallest the whole viaduct stands and its stone
		private sealed class Run
		{
			public int line, first;
			public Vector3[] feet;
			public float[] track;
			public float tallest;
			public Color32 stone;
		}

		/// A cell with tall things
		private sealed class Site
		{
			public int cell;
			public readonly List<Tall> things = new List<Tall>();
			public readonly List<Run> runs = new List<Run>();
			public float tallest;
			public Vector3 middle;
			public float extent, horizon;
			public State state;
			public int tries;
			public Area area;

			/// Whether it is within the hand-over's band, its stand-ins each an object of their own
			public bool inBand;
			public readonly List<Stand> stands = new List<Stand>();

			/// Its sky towers' parts in the tiles, near and far: one set of tiles for each tower at every distance, never handed
			/// over (LayoutEdges.PlaceTower)
			public readonly List<LayoutTiles.Placed> tower = new List<LayoutTiles.Placed>();
		}

		/// One stand-in: its own object, hidden while it is part of its area's merged mesh
		private sealed class Stand
		{
			public Site site;
			public GameObject shown;
			public Mesh mesh, own;
			public Material[] materials;
			public Vector3 local;
			public float height;
			public bool rail, merged;
			public int line, first, last;

			/// A turbine's rotor, turned each frame about its own z from where it rests (WindRotors); never merged
			public bool turns;
			public Quaternion rest;
			public float phase, rate;

			/// When its real thing was first found built (NaN: it isn't)
			public float realSince = float.NaN;
		}

		/// The cells of one part of the body, whose far stand-ins are drawn as one mesh a material
		private sealed class Area
		{
			public Vector3Int key;
			public readonly List<Site> sites = new List<Site>();
			public GameObject merged;
			public readonly List<Mesh> meshes = new List<Mesh>();
			public readonly List<Stand> inMerge = new List<Stand>();
			public bool dirty;
			public float dirtyAt, dirtyFrom;
		}

		private readonly ILayoutHost host;
		private readonly Transform holder;
		private readonly Transform[] groups = new Transform[GroupNames.Length];
		private readonly int layer;
		private readonly Material[] drawn;
		private readonly Material[] plain;
		private readonly CellLoader loader;
		private System.Threading.Tasks.Task<List<Site>> cataloguing;
		private List<Site> sites;
		private readonly Dictionary<int, Site> siteOf = new Dictionary<int, Site>();
		private readonly Dictionary<Vector3Int, Area> areas = new Dictionary<Vector3Int, Area>();
		private readonly List<Area> dirtyAreas = new List<Area>();
		private readonly List<Site> band = new List<Site>();

		/// The turbines' rotors among the stand-ins, each its own object so it can turn
		private readonly List<Stand> turning = new List<Stand>();
		private float leastJudged, furthest;
		private bool anyLive, ownDue, destroyed;
		private Vector3 ownAt;
		private float ownNext;
		private Dictionary<int, GameObject> builtCells;
		private int buildingCell = -1;

		/// Each tower part at the stand-ins' resolution, by its kit index, as meshes by material slot
		private static readonly Dictionary<int, List<GeometryNodes.GeometryOutput.MeshPart>> Low = new Dictionary<int, List<GeometryNodes.GeometryOutput.MeshPart>>();

		/// Starts the catalogue of the body's tall things on a worker; the stand-ins are made as the loader's rounds ask for them,
		/// drawn in the kit's materials. reader is not read here (the worker opens the pack for itself)
		public CitySkyline(CellPack.Reader reader, ILayoutHost host, Transform parent, int layer, Material[] materials)
		{
			this.host = host;
			this.layer = layer;
			drawn = new[] { materials[0] ? materials[0] : GeometryNodes.GeometryOutput.DefaultMaterial, materials[1] ? materials[1] : GeometryNodes.GeometryOutput.DefaultMaterial, materials[2] ? materials[2] : GeometryNodes.GeometryOutput.DefaultMaterial };
			plain = new[] { drawn[0] };
			holder = new GameObject("Stand-ins") { layer = layer }.transform;
			holder.SetParent(parent, false);
			// (nothing else calls Destroy: the stand-ins go with the object they hang under)
			holder.gameObject.AddComponent<StandInsLifetime>().Skyline = this;
			loader = CellLoader.For(host.Body);
			if (loader == null || loader.Cells == null)
			{
				return;
			}
			LayoutEdges edges = parent.GetComponent<LayoutEdges>();
			if (edges)
			{
				RealBuilt = edges.BuiltDownTo;
				RailBuilt = (cell, _, _, _) => edges.ViaductBuilt(cell);
			}
			leastJudged = LeastHeight;
			string folder = GameAssets.Data("Assets/Generated/Layout");
			string name = host.Body.bodyName;
			ISurface surface = host.Surface;
			WorldCells cells = loader.Cells;
			// (asked here: the roles' and the heights' files are found on the main thread)
			List<int> towerCells = CityRoles.CellsOf(surface, CellRole.Towers);
			HeightTable.Load();
			cataloguing = System.Threading.Tasks.Task.Run(() => Catalogue(folder, name, surface, cells, towerCells));
			loader.SetLane(FrameBudget.Builder.StandIns, AtOnce);
			loader.Judged += OnJudged;
			loader.Rebuilt += OnRebuilt;
		}

		// ------------------------------------------------------------------ the judgement, a round

		/// After the loader's round: by its window, or by distance alone where the camera is higher than the loader judges
		private void OnJudged()
		{
			Judge(loader.CameraCell >= 0 ? loader.Window : new ViewWindow(loader.Window.Camera, Vector3.zero));
		}

		/// Each catalogued cell against a window: its stand-ins asked for where they are due, kept a while past their range,
		/// and taken down beyond; and whether it is within the hand-over's band. Some hundreds of cells, a few sums each: a cost
		/// a round, not a frame
		private void Judge(ViewWindow window)
		{
			if (sites == null || !holder)
			{
				return;
			}
			float least = LeastHeight;
			float fromCamera = host.HorizonFrom(window.Camera);
			band.Clear();
			anyLive = false;
			foreach (Site site in sites)
			{
				if (site.state == State.Empty || site.tallest < least && site.state == State.Idle)
				{
					continue;
				}
				// As far as its tallest thing stands two pixels tall, less where the horizon hides it; never less than the
				// tiles draw the real thing, which may not be built there
				float reach = Mathf.Max(LayoutTiles.FarReach, Mathf.Min(Height(site.tallest) * LayoutTiles.RangePerMetre, fromCamera + site.horizon));
				float inView = window.InViewRange(site.middle, site.extent);
				bool wanted = site.tallest >= least && window.Passes(site.middle, site.extent, reach);
				bool gone = inView > reach + KeepPast;
				switch (site.state)
				{
					case State.Idle:
						if (wanted)
						{
							Ask(site, window, reach);
						}
						break;
					case State.Asked:
						if (wanted)
						{
							Ask(site, window, reach);
						}
						else if (gone)
						{
							loader.Cancel(FrameBudget.Builder.StandIns, site.cell);
							TakeDown(site);
						}
						break;
					case State.Made:
						if (!wanted && gone)
						{
							TakeDown(site);
							break;
						}
						Band(site, inView < LayoutTiles.FarReach + EdgeBand, window.Camera);
						break;
				}
				anyLive |= site.state is State.Asked or State.Made;
			}
		}

		/// A made cell in the hand-over's band or out of it. Coming in, its area's merged mesh is taken apart so each of its
		/// stand-ins is its own again; going out, they are all drawn, and its area is merged again in a moment
		private void Band(Site site, bool inBand, Vector3 camera)
		{
			if (inBand)
			{
				if (!site.inBand)
				{
					site.inBand = true;
					Unmerge(site.area);
					// (at once, not at the next frame's hand-over: one whose real thing stands near is never drawn over it)
					Settle(site, camera, Time.time, true);
				}
				band.Add(site);
				return;
			}
			if (site.inBand)
			{
				site.inBand = false;
				Dirty(site.area);
			}
			foreach (Stand stand in site.stands)
			{
				stand.realSince = float.NaN;
				Show(stand, !stand.merged);
			}
		}

		private static float Height(float height) => float.IsInfinity(height) ? UnknownHeight : height;

		/// A cell's stand-ins asked of the loader, or moved in its order: by when the cell enters view at its range, the taller
		/// and nearer first. Never as due now (enters over nought), so the loading screen doesn't wait for a horizon
		private void Ask(Site site, ViewWindow window, float reach)
		{
			window.Sees(site.middle, site.extent, reach, out float enters, out float _);
			enters = Mathf.Max(enters, 0.001f);
			float size = Height(site.tallest) / Mathf.Max(1, window.Distance(site.middle)) * window.Weight(site.middle);
			// (within the tiles' reach a cell's towers are drawn by nothing else: guaranteed, and waited for by the loading screen)
			LoadClass rank = window.InViewRange(site.middle, site.extent) < LayoutTiles.FarReach ? LoadClass.Guarantee : LoadClass.View;
			if (loader.Reorder(FrameBudget.Builder.StandIns, site.cell, rank, enters, size))
			{
				site.state = State.Asked;
				return;
			}
			// (work that threw is refused a while: the cell stays idle and is asked again by a later round)
			if (loader.Failed(FrameBudget.Builder.StandIns, site.cell))
			{
				site.state = State.Idle;
				return;
			}
			site.state = State.Asked;
			loader.Ask(FrameBudget.Builder.StandIns, site.cell, rank, enters, size, () => Make(site), () => TakeDown(site));
		}

		/// A cell built again as its tuning changed (LiveTuning): its stand-ins come down, and the round that follows asks again
		private void OnRebuilt(int cell)
		{
			if (siteOf.TryGetValue(cell, out Site site) && site.state != State.Empty)
			{
				loader.Cancel(FrameBudget.Builder.StandIns, cell);
				TakeDown(site);
			}
		}

		// ------------------------------------------------------------------ making a cell's stand-ins

		/// A cell's stand-ins: the ground under every one asked of the body's coarse heights in one go (a frame or two), the
		/// layout's edits made on them on a worker, then one stand-in a step. A build hitch at most a tower's mesh long (some
		/// milliseconds, once a tower); nothing per frame after
		private IEnumerator Make(Site site)
		{
			List<Vector3> asked = new List<Vector3>();
			foreach (Tall thing in site.things)
			{
				asked.Add(thing.foot);
			}
			foreach (Run run in site.runs)
			{
				asked.AddRange(run.feet);
			}
			Vector3[] feet = asked.ToArray();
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
			if (!holder)
			{
				yield break;
			}
			if (heights == null || heights.Length != feet.Length)
			{
				// (the ground couldn't be read: asked again by a later round, a few times)
				site.state = ++site.tries >= MostTries ? State.Empty : State.Idle;
				yield break;
			}
			System.Threading.Tasks.Task editing = System.Threading.Tasks.Task.Run(() => host.Edit(feet, heights));
			while (!editing.IsCompleted)
			{
				yield return FrameBudget.Wait;
			}
			if (!holder)
			{
				yield break;
			}
			if (editing.IsFaulted)
			{
				site.state = ++site.tries >= MostTries ? State.Empty : State.Idle;
				yield break;
			}
			float least = LeastHeight;
			float scale = host.Scale;
			ISurface surface = host.Surface;
			for (int i = 0; i < site.things.Count; i++)
			{
				Tall thing = site.things[i];
				if (thing.height < least)
				{
					continue;
				}
				Vector3 at = surface.At(feet[i], heights[i] * scale);
				Vector3 up = surface.Up(at);
				Vector3 forward = Vector3.ProjectOnPlane(thing.ahead, up);
				Quaternion turned = Quaternion.LookRotation(forward.sqrMagnitude > 1e-6f ? forward : Vector3.Cross(up, Vector3.up), up);
				if (thing.kind == Kind.SkyTower)
				{
					// The tower itself, near and far, in the tiles: never a stand-in handed over to it
					if (Tiles == null || Kits == null)
					{
						continue;
					}
					IEnumerator placing = LayoutEdges.PlaceTower(Tiles, Kits, TowerGroup(site.cell), thing.feature, Matrix4x4.TRS(at - up * LayoutEdges.TowerSink, turned, Vector3.one), site.tower);
					while (placing.MoveNext())
					{
						yield return placing.Current;
					}
				}
				else
				{
					// (a thing with no baked model has no stand-in: nothing else gives its shape or its colours)
					Mesh mesh = Model(thing, out Vector3 centre, out Vector3 size);
					if (mesh)
					{
						Vector3 stands = at - turned * Vector3.Scale(centre, size);
						Material[] slots = Slots(mesh);
						// (a turbine's blades are a stand-in of their own, about the hub, turned each frame as the near rotor is)
						if (WindRotors.Is(thing.feature) && WindRotors.Take(mesh, out Mesh still, out Mesh blades, out Vector3 hub))
						{
							Place(site, thing.kind, thing.name, still, null, slots, stands, turned, size, thing.height);
							Stand rotor = Place(site, thing.kind, thing.name + " Rotor", blades, null, slots, stands + turned * Vector3.Scale(hub, size), turned, size, thing.height);
							rotor.turns = true;
							rotor.rest = turned;
							rotor.phase = WindRotors.Phase(thing.feature);
							rotor.rate = WindRotors.RateOf(thing.feature.scale);
							turning.Add(rotor);
						}
						else
						{
							Place(site, thing.kind, thing.name, mesh, null, slots, stands, turned, size, thing.height);
						}
					}
				}
				yield return null;
				if (!holder)
				{
					yield break;
				}
			}
			int from = site.things.Count;
			foreach (Run run in site.runs)
			{
				int count = run.feet.Length;
				if (run.tallest >= least)
				{
					Vector3[] rail = new Vector3[count], ground = new Vector3[count];
					float[] over = new float[count];
					for (int i = 0; i < count; i++)
					{
						float track = host.HeightOf(run.track[i]);
						rail[i] = surface.At(run.feet[i], track * scale);
						ground[i] = surface.At(run.feet[i], heights[from + i] * scale);
						over[i] = (track - heights[from + i]) * scale;
					}
					Mesh mesh = Viaduct(rail, ground, over, run.first, run.stone, surface);
					if (mesh)
					{
						int last = run.first + count - 1;
						string line = run.line >= 0 ? $"Line {run.line + 1}" : "A line";
						Stand stand = Place(site, Kind.Viaduct, $"{line}, points {run.first} to {last}, in cell {site.cell}", mesh, mesh, plain, rail[0], Quaternion.identity, Vector3.one, run.tallest);
						stand.local = rail[count / 2];
						stand.rail = true;
						stand.line = run.line;
						stand.first = run.first;
						stand.last = last;
					}
					yield return null;
					if (!holder)
					{
						yield break;
					}
				}
				from += count;
			}
			if (site.stands.Count == 0 && site.tower.Count == 0)
			{
				site.state = State.Empty;
				yield break;
			}
			// (tallest first: the hand-over asks down the heights and stops at the first not built)
			site.stands.Sort((a, b) => b.height.CompareTo(a.height));
			site.state = State.Made;
			anyLive = true;
			// Each as it should be now: one whose real thing already stands near never shows
			Vector3 camera = loader.WindowNow.Camera;
			site.inBand = Mathf.Max(0, (site.middle - camera).magnitude - site.extent) < LayoutTiles.FarReach + EdgeBand;
			if (site.inBand)
			{
				band.Add(site);
				Settle(site, camera, Time.time, true);
			}
			else
			{
				foreach (Stand stand in site.stands)
				{
					Show(stand, true);
				}
				Dirty(site.area);
			}
		}

		private Stand Place(Site site, Kind kind, string name, Mesh mesh, Mesh own, Material[] materials, Vector3 at, Quaternion turned, Vector3 size, float height)
		{
			GameObject stand = new GameObject(name) { layer = layer };
			stand.transform.SetParent(Group((int)kind), false);
			stand.transform.localPosition = at;
			stand.transform.localRotation = turned;
			stand.transform.localScale = size;
			stand.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = stand.AddComponent<MeshRenderer>();
			renderer.sharedMaterials = materials;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			// (not shown until settled, at the end of its cell's making)
			stand.SetActive(false);
			Stand made = new Stand { site = site, shown = stand, mesh = mesh, own = own, materials = materials, local = at, height = height };
			site.stands.Add(made);
			return made;
		}

		/// A cell's sky towers' group in the tiles: past every cell's own number and the groups the edges number after them (a
		/// solar flower's), so the edges' hiding and taking down of their cell never reaches its towers
		private int TowerGroup(int cell) => loader.Cells.Count * 4 + cell;

		/// Stand-ins > Sky Towers, Heroes, Turbines, Viaducts, Far Areas
		private Transform Group(int group)
		{
			if (!groups[group])
			{
				groups[group] = new GameObject(GroupNames[group]) { layer = layer }.transform;
				groups[group].SetParent(holder, false);
			}
			return groups[group];
		}

		/// A baked model's materials, a slot each submesh, as the buildings' kits are drawn
		private Material[] Slots(Mesh mesh)
		{
			if (mesh.subMeshCount <= 1)
			{
				return plain;
			}
			Material[] slots = new Material[mesh.subMeshCount];
			for (int s = 0; s < slots.Length; s++)
			{
				slots[s] = drawn[s < drawn.Length ? s : 0];
			}
			return slots;
		}

		private void TakeDown(Site site)
		{
			foreach (Stand stand in site.stands)
			{
				if (stand.merged)
				{
					Unmerge(site.area);
					break;
				}
			}
			band.Remove(site);
			site.inBand = false;
			turning.RemoveAll(rotor => rotor.site == site);
			foreach (Stand stand in site.stands)
			{
				if (stand.shown)
				{
					Object.Destroy(stand.shown);
				}
				if (stand.own)
				{
					Object.Destroy(stand.own);
				}
			}
			site.stands.Clear();
			foreach (LayoutTiles.Placed tile in site.tower)
			{
				Tiles?.Remove(tile);
			}
			site.tower.Clear();
			if (site.state != State.Empty)
			{
				site.state = State.Idle;
			}
		}

		// ------------------------------------------------------------------ drawn in areas

		private void Dirty(Area area)
		{
			float now = Time.unscaledTime;
			if (!area.dirty)
			{
				area.dirty = true;
				area.dirtyFrom = now;
				dirtyAreas.Add(area);
			}
			area.dirtyAt = now;
		}

		/// An area's merged mesh taken apart: its stand-ins each drawn as their own again, at once, and the area to be merged
		/// again, without the cells now in the band, in a moment
		private void Unmerge(Area area)
		{
			if (!area.merged && area.inMerge.Count == 0)
			{
				return;
			}
			Split(area);
			Dirty(area);
		}

		private static void Split(Area area)
		{
			foreach (Stand stand in area.inMerge)
			{
				stand.merged = false;
				Show(stand, true);
			}
			area.inMerge.Clear();
			if (area.merged)
			{
				Object.Destroy(area.merged);
			}
			foreach (Mesh mesh in area.meshes)
			{
				Object.Destroy(mesh);
			}
			area.meshes.Clear();
			area.merged = null;
		}

		/// Whether a stand-in's mesh can go into a merged one: its arrays can be read, and it has the colours and normals the
		/// others have (a mesh without would be merged black)
		private static bool Mergeable(Stand stand) => !stand.turns && stand.mesh && stand.mesh.isReadable && stand.mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color) &&
		                                              stand.mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal);

		/// An area's far stand-ins as one mesh a material, about the first of them, their own objects hidden: a draw a material
		/// for the area in place of one or three for each stand-in. A build hitch of a millisecond or so, when an area has
		/// changed and settled; nothing per frame
		private void Merge(Area area)
		{
			Split(area);
			foreach (Site site in area.sites)
			{
				if (site.state != State.Made || site.inBand)
				{
					continue;
				}
				foreach (Stand stand in site.stands)
				{
					if (stand.shown && Mergeable(stand))
					{
						area.inMerge.Add(stand);
					}
				}
			}
			if (area.inMerge.Count < 2)
			{
				area.inMerge.Clear();
				return;
			}
			Vector3 origin = area.inMerge[0].shown.transform.localPosition;
			Dictionary<Material, List<CombineInstance>> byMaterial = new Dictionary<Material, List<CombineInstance>>();
			foreach (Stand stand in area.inMerge)
			{
				Transform at = stand.shown.transform;
				Matrix4x4 local = Matrix4x4.Translate(-origin) * Matrix4x4.TRS(at.localPosition, at.localRotation, at.localScale);
				for (int s = 0; s < stand.mesh.subMeshCount; s++)
				{
					Material material = stand.materials[Mathf.Min(s, stand.materials.Length - 1)];
					if (!byMaterial.TryGetValue(material, out List<CombineInstance> parts))
					{
						byMaterial[material] = parts = new List<CombineInstance>();
					}
					parts.Add(new CombineInstance { mesh = stand.mesh, subMeshIndex = s, transform = local });
				}
			}
			area.merged = new GameObject($"Area {area.key.x}, {area.key.y}, {area.key.z}") { layer = layer };
			area.merged.transform.SetParent(Group(FarAreas), false);
			area.merged.transform.localPosition = origin;
			foreach (KeyValuePair<Material, List<CombineInstance>> entry in byMaterial)
			{
				Mesh mesh = new Mesh { name = $"Stand-ins in {entry.Key.name}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				mesh.CombineMeshes(entry.Value.ToArray(), true, true);
				mesh.RecalculateBounds();
				area.meshes.Add(mesh);
				GameObject part = new GameObject($"In {entry.Key.name}") { layer = layer };
				part.transform.SetParent(area.merged.transform, false);
				part.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = part.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = entry.Key;
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			foreach (Stand stand in area.inMerge)
			{
				stand.merged = true;
				Show(stand, false);
			}
		}

		// ------------------------------------------------------------------ the hand-over

		/// A cell's stand-ins shown or hidden, each hidden only while its real thing stands, has had its time to dissolve in,
		/// and is within the tiles' reach of the camera (in the stand-ins' own frame). The edges are asked once for the cell's
		/// viaducts and once a height down its stand-ins, tallest first, stopping at the first height not built (what is
		/// shorter is then not built either): so a cell being built is walked once a frame, and one built costs nothing
		private void Settle(Site site, Vector3 camera, float now, bool fresh = false)
		{
			bool railAsked = false, railReal = false, above = true, answer = false;
			float askedAt = float.NaN;
			foreach (Stand stand in site.stands)
			{
				if (!stand.shown)
				{
					continue;
				}
				bool real;
				if (stand.rail && RailBuilt != null)
				{
					if (!railAsked)
					{
						railAsked = true;
						railReal = RailBuilt(site.cell, stand.line, stand.first, stand.last);
					}
					real = railReal;
				}
				else if (!stand.rail && RealBuilt != null)
				{
					if (above && stand.height != askedAt)
					{
						askedAt = stand.height;
						// (a little under its height, so its own entry counts whatever a rounding does; one of unknown height is
						// the index's tallest: HeightTable.Unknown)
						answer = RealBuilt(site.cell, float.IsInfinity(stand.height) ? float.MaxValue : stand.height * 0.98f);
						above = answer;
					}
					real = above && answer;
				}
				else
				{
					// (without the edges' answers: the cells Tick was given as built)
					real = site.cell != buildingCell && builtCells != null && builtCells.TryGetValue(site.cell, out GameObject built) && built && built.activeInHierarchy;
				}
				if (!real)
				{
					stand.realSince = float.NaN;
					Show(stand, true);
					continue;
				}
				if (float.IsNaN(stand.realSince))
				{
					// (a stand-in made beside a real thing that already stands has nothing to wait for)
					stand.realSince = fresh ? now - Dissolve : now;
				}
				bool near = (stand.local - camera).sqrMagnitude < HandOver * HandOver;
				Show(stand, !(near && now - stand.realSince >= Dissolve));
			}
		}

		private static void Show(Stand stand, bool show)
		{
			if (stand.shown && stand.shown.activeSelf != show)
			{
				stand.shown.SetActive(show);
			}
		}

		/// Once a frame (LayoutEdges.Update). built and building are read only where RealBuilt isn't set: the cells whose real
		/// things stand, and the one being built (-1: none), which doesn't count yet
		public void Tick(Dictionary<int, GameObject> built, int building, Camera cam)
		{
			builtCells = built;
			buildingCell = building;
			Tick(cam);
		}

		/// Once a frame: the catalogue taken when its worker ends; everything made again when LeastHeight is set in play; the
		/// judgement by distance where the loader makes no rounds; one settled area merged; and the hand-over of the few cells
		/// near the tiles' reach
		public void Tick(Camera cam)
		{
			if (loader == null || !holder || destroyed)
			{
				return;
			}
			foreach (Stand rotor in turning)
			{
				if (rotor.shown && rotor.shown.activeSelf)
				{
					rotor.shown.transform.localRotation = rotor.rest * Quaternion.AngleAxis(WindRotors.Angle(rotor.phase, rotor.rate), Vector3.forward);
				}
			}
			if (cataloguing != null && cataloguing.IsCompleted)
			{
				Land();
			}
			if (sites == null)
			{
				return;
			}
			if (!Mathf.Approximately(leastJudged, LeastHeight))
			{
				leastJudged = LeastHeight;
				loader.CancelAll(FrameBudget.Builder.StandIns);
				foreach (Site site in sites)
				{
					TakeDown(site);
					site.state = State.Idle;
					site.tries = 0;
				}
				ownDue = true;
				loader.Rejudge();
			}
			if (!cam)
			{
				return;
			}
			Vector3 camera = holder.InverseTransformPoint(cam.transform.position);
			float clock = Time.unscaledTime;
			if (loader.CameraCell < 0 && clock >= ownNext && (ownDue || (camera - ownAt).sqrMagnitude > OwnStep * OwnStep))
			{
				// Higher than the loader judges anything, it makes no rounds. Far from the body with nothing standing, nothing
				// can come into range either: no judgement at all
				ownNext = clock + OwnEvery;
				ownAt = camera;
				ownDue = false;
				if (anyLive || Mathf.Abs(host.Surface.Level(camera) - host.BaseLevel) < furthest)
				{
					Judge(new ViewWindow(camera, Vector3.zero));
				}
			}
			for (int i = 0; i < dirtyAreas.Count; i++)
			{
				Area area = dirtyAreas[i];
				if (clock - area.dirtyAt >= MergeAfter || clock - area.dirtyFrom >= MergeAtLatest)
				{
					area.dirty = false;
					dirtyAreas.RemoveAt(i);
					Merge(area);
					break;
				}
			}
			float now = Time.time;
			foreach (Site site in band)
			{
				Settle(site, camera, now);
			}
		}

		/// The catalogue from its worker: each cell's place for the judgement, its area, and how far over the horizon its
		/// tallest thing shows
		private void Land()
		{
			System.Threading.Tasks.Task<List<Site>> done = cataloguing;
			cataloguing = null;
			if (done.IsFaulted || done.Result == null)
			{
				Debug.LogWarning($"Stand-ins: {host.Body.bodyName}'s tall things couldn't be catalogued, so none are drawn ({done.Exception?.GetBaseException().Message})");
				return;
			}
			sites = done.Result;
			ISurface surface = host.Surface;
			WorldCells cells = loader.Cells;
			float size = Mathf.Max(100, AreaSize);
			foreach (Site site in sites)
			{
				site.middle = loader.Middle(site.cell);
				site.extent = loader.Extent(site.cell);
				float lift = cells.High != null && cells.Mean != null ? Mathf.Max(0, cells.High[site.cell] - cells.Mean[site.cell]) : 0;
				float tall = Height(site.tallest);
				site.horizon = host.HorizonFrom(surface.At(surface.Foot(site.middle), surface.Level(site.middle) + lift + tall));
				furthest = Mathf.Max(furthest, tall * LayoutTiles.RangePerMetre);
				Vector3Int key = new Vector3Int(Mathf.FloorToInt(site.middle.x / size), Mathf.FloorToInt(site.middle.y / size), Mathf.FloorToInt(site.middle.z / size));
				if (!areas.TryGetValue(key, out Area area))
				{
					areas[key] = area = new Area { key = key };
				}
				area.sites.Add(site);
				site.area = area;
				siteOf[site.cell] = site;
			}
			ownDue = true;
			loader.Rejudge();
		}

		/// What the stand-ins are doing, for a debug readout: the cells catalogued, those made, the stand-ins standing and what
		/// is drawn now (single objects and merged areas) with its draws (a material slot each) and triangles
		public string Report
		{
			get
			{
				if (sites == null)
				{
					return cataloguing != null ? "stand-ins: cataloguing" : "stand-ins: none";
				}
				int made = 0, standing = 0, single = 0, draws = 0, merged = 0;
				long triangles = 0;
				foreach (Site site in sites)
				{
					made += site.state == State.Made ? 1 : 0;
					foreach (Stand stand in site.stands)
					{
						standing++;
						if (!stand.shown || !stand.shown.activeSelf || !stand.mesh)
						{
							continue;
						}
						single++;
						for (int s = 0; s < stand.mesh.subMeshCount; s++)
						{
							draws++;
							triangles += stand.mesh.GetIndexCount(s) / 3;
						}
					}
				}
				foreach (KeyValuePair<Vector3Int, Area> entry in areas)
				{
					merged += entry.Value.merged ? 1 : 0;
					foreach (Mesh mesh in entry.Value.meshes)
					{
						draws++;
						triangles += mesh.GetIndexCount(0) / 3;
					}
				}
				return $"stand-ins: {sites.Count} cells catalogued, {made} made, {standing} standing as {single} single and {merged} merged areas, {draws} draws and {triangles} triangles, things from {LeastHeight:F1} m, {band.Count} cells at the hand-over";
			}
		}

		/// Everything taken away. Called when the stand-ins' object goes (StandInsLifetime), with the edges it hangs under
		public void Destroy()
		{
			if (destroyed)
			{
				return;
			}
			destroyed = true;
			if (loader)
			{
				loader.Judged -= OnJudged;
				loader.Rebuilt -= OnRebuilt;
				loader.CancelAll(FrameBudget.Builder.StandIns);
			}
			if (sites != null)
			{
				foreach (Site site in sites)
				{
					TakeDown(site);
				}
				sites = null;
			}
			foreach (KeyValuePair<Vector3Int, Area> entry in areas)
			{
				Split(entry.Value);
			}
			areas.Clear();
			dirtyAreas.Clear();
			siteOf.Clear();
			band.Clear();
			if (holder)
			{
				Object.Destroy(holder.gameObject);
			}
		}
	}
}
