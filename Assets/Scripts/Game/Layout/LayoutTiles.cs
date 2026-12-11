using System.Collections.Generic;
using GeometryNodes;
using Unity.Profiling;
using Heliopause.GeometryNodes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Layout
{
	/// The join tiles standing near the player (docs/world-plan.md, "Paths and where they meet"): each tile of the kit made once, into its meshes and
	/// the copies of its shared parts, and drawn instanced for every tile of the cells built, however many there are, so a
	/// tile costs a draw call per kind in view, not a GameObject. A tile dissolves in within its kind's batch, each
	/// instance by its own share (_ToAppear). Colliders, where a tile has them, are one pooled object a tile (LayoutEdges). Allocates nothing to draw.
	/// The lanes' trees and signposts are drawn the same way: each is a kind added when it is first wanted (AddKit).
	/// Each camera draws them as it is about to cull (CameraEvents.PreCull), a cell at a time: a cell out of its view or
	/// reach is passed over whole, the cells in view are merged into a call per kind, and the cells near enough to cast
	/// go in calls of at most CastSpan, each with its own bounds, so the view and each shadow cascade take or leave each one.
	/// A kind whose graph has levels (a farm building's, LodGraphs) draws in each cell the levels its distances reach,
	/// and the shaders dissolve each tile from one level into the next over the band (_LevelFade).
	/// The distances (Majeric's rules, 2026-11-05, docs/visual-targets.md: "3 m and up would extend out to 1km"; between 0.3 and 3 m
	/// "a measured range distance and then just fade in and out based on that distance"; 0.3 m and under near only, "like how most
	/// video games do grass"): a kind standing LargeHeight or more (at its first tile's scale: a tree's graph is a unit tall) draws
	/// its near level on to where its far one takes over, never its middle one (2026-11-03: "medium distance should just show large
	/// objects at the same complexity as their near models"), and its far one out to FarReach. A lower one is drawn to its own
	/// range (RangeOf: where it stands two pixels tall), or to where its near level ends if that is sooner, dissolving out there; so
	/// one of NearHeight or less is only drawn near. The join tiles are the lanes' own pieces, and a building's parts are drawn as
	/// their building is, so both count as large. Past a small one the ground carries on as its own texture: the fields' rows in
	/// its colours (CropRows), the lanes laid flat on it
	public class LayoutTiles
	{
		private const int BatchSize = 1023;
		private static readonly ProfilerMarker DrawMarker = new("LayoutTiles.Draw");
		private const float AppearSeconds = 1.5f;

		/// Past this from the camera (m) nothing is drawn, as a cell's lanes and walls aren't (ReachLayers)
		private const float DrawReach = FarReach;

		/// Past this (m) a cell casts no shadow: the sun's shadows stop at 90 m, so this is only long shadows from a low sun
		/// reaching in
		private const float CastReach = 150;

		/// The most a call of casting cells spans (m), so that a shadow cascade can leave out the ones it doesn't reach
		private const float CastSpan = 100;

		/// More than a thing stands from its root (m), for a cell's bounds
		private const float Margin = 40;

		/// Half the band over which one level dissolves into the next (m), in the shaders' dither (_LevelFade)
		private const float LevelBand = 10;

		/// A kit is drawn in passes: its near, middle and far levels (a graph's Level of Detail node, as LodGraphs makes them),
		/// then what has no levels, drawn at every distance
		private const int Passes = 4, Far = 2, Whole = 3;

		/// How tall a kind must stand from its root (m) to be drawn through the middle range and out to FarReach: a tree or a
		/// single-storey shed (4 m) is, a fingerpost (2.5 m), a bench, a crop or a roof's solar array isn't
		public const float LargeHeight = 3;

		/// How far a large kind is drawn (m): as far as the fine ground, and the cells built on it, reach (LayoutCellGround.Reach)
		public const float FarReach = 1000;

		/// What stands this high or less (m) is only drawn near (RangeOf: 140 m), as a game's grass is
		public const float NearHeight = 0.3f;

		/// A smaller kind's range for each metre it stands (m): where it is two pixels tall on a screen 1,080 pixels high at a 60
		/// degree view (1080 / (2 x 2 tan 30 degrees)), the distance a size culls at, as Unreal's cull distance volumes give one
		public const float RangePerMetre = 468;

		/// How far the crops and wild plants are drawn (m), however tall: they come in thousands a cell, and the ground's own colours
		/// carry the fields on past them (CropRows)
		public const float PaintedReach = 120;

		private static readonly int ToAppearId = Shader.PropertyToID("_ToAppear");
		private static readonly int LevelFadeId = Shader.PropertyToID("_LevelFade");
		private static readonly int NearToId = Shader.PropertyToID("_NearTo");
		private static readonly Dictionary<(Material, float), Material> NearOnlyCopies = new();

		/// Those asked to draw this frame, which each camera then draws
		private static readonly List<LayoutTiles> Live = new();

		/// The walk as it was before each cell kept its matrices side by side: a tile object at a time. Only for measuring one
		/// against the other in the same view (SpikeFlight); to go once that is done
		public static bool Legacy;

		/// How long the main camera's walk took last frame (ms), every body's tiles together: the cells passed over, the tiles
		/// gathered and their calls handed on. A stopwatch, so a built game can read it
		public static double WalkMs { get; private set; }

		private static double walkSum;
		private static int walkFrame = -1;

		/// The DetailGovernor.Version the merged things' materials were last set by, and each set of kits by
		private static int copiesDetail;
		private int kitsDetail;

		/// For measuring whether the levels pay (docs/frame-rate-governor-plan.md, the models' levels of detail): every kind
		/// with levels drawn as its near model at every distance, here and in the woods. Settable in play. A far level given
		/// by SetFar (a sky tower's) is left as it is: it reaches past where its near model is built
		public static bool NearModelsOnly;

		/// What the kits' ranges were last worked out by: the detail scale's version, and whether the levels are off
		private static int Stamp => DetailGovernor.Version * 2 + (NearModelsOnly ? 1 : 0);

		private class Kit
		{
			public string name = "";

			/// Its tiles handed to the draw in each pass: the main camera's last frame, and the frame being drawn
			public readonly int[] seen = new int[Passes], counting = new int[Passes];

			/// Each pass's meshes with their materials, or null for the default (the lanes' trees, the tiles, the town kit)
			public readonly List<(Mesh mesh, Material material)>[] meshes =
			{
				new(), new(), new(), new(),
			};

			/// Each shared part's mesh for each pass (null where it has none), and its place in the tile
			public readonly List<(Mesh[] passes, Matrix4x4 local)> copies = new();

			public GameObject colliders;
			public bool shadows = true;

			/// Whether it is drawn through the middle range: it stands LargeHeight or more, or is part of something that does
			/// (whole). How tall its meshes stand from its root (m), and whether its first tile has sized it
			public bool large, whole, sized;
			public float height;

			/// How far it is drawn (m): FarReach for a large one, its own range for another (RangeOf), at most most where that is set
			public float reach = PaintedReach, most;

			/// Where its far level takes over (m; SetFar), 0 for none: from there out, with no end, the far pass is drawn, and its
			/// near model ends there
			public float farFrom;

			/// Where its levels change (Has false for a kit without), and for each pass whether it draws anything, from how
			/// far to how far (m), and the shaders' fade for it (a block only for the levels)
			public LodDistances lod;
			public readonly bool[] drawn = new bool[Passes];
			public readonly float[] starts = new float[Passes], ends = new float[Passes];
			public readonly Vector4[] fadeAt = new Vector4[Passes];
			public readonly MaterialPropertyBlock[] fades = new MaterialPropertyBlock[Passes];

			/// Its tiles, a group to each cell
			public readonly List<Group> groups = new();
			public readonly Dictionary<int, Group> byCell = new();
		}

		/// A kind's tiles in one cell, and a sphere round them in the body's frame
		internal class Group
		{
			public int cell;
			public readonly List<Placed> tiles = new();

			/// The tiles' places in the body's frame and when each was added, side by side (count of them), so the walk reads
			/// straight through them without visiting each tile
			public Matrix4x4[] locals = new Matrix4x4[4];
			public float[] born = new float[4];
			public int count;

			/// Until when (Time.time) one of them may still be dissolving in, worked out again when a time has been written
			/// (bornChanged): a town's parts and the crops are given no dissolve straight after they are added
			public float fadesUntil = float.NegativeInfinity;
			public bool bornChanged = true;
			public Vector3 centre;
			public float radius;
			public bool changed = true;

			/// How far from the body's centre its tallest tile's top stands (m), and what the ground's horizon said of it
			/// when last asked, kept until the horizon's table changes (GroundHorizon)
			public float top;
			public object judgedWith;
			public bool groundHides;
		}

		/// A class, so that what moves (SolarFlowers) can keep hold of its own. Its place and its time are kept in its group's
		/// lists as well, which the walk reads
		public class Placed
		{
			public int cell;
			internal Group group;
			internal int index;
			private Matrix4x4 own;
			private float ownBorn;

			public Matrix4x4 local
			{
				get => own;
				set
				{
					own = value;
					if (group != null)
					{
						group.locals[index] = value;
					}
				}
			}

			public float born
			{
				get => ownBorn;
				set
				{
					ownBorn = value;
					if (group != null)
					{
						group.born[index] = value;
						group.bornChanged = true;
					}
				}
			}
		}

		private readonly List<Kit> kits = new();
		private readonly HashSet<int> hidden = new();
		private readonly Matrix4x4[] buffer = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] casting = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] plain = new Matrix4x4[BatchSize];
		private readonly float[] castingLeft = new float[BatchSize];
		private readonly float[] plainLeft = new float[BatchSize];
		private readonly float[] bufferLeft = new float[BatchSize];
		private readonly Plane[] planes = new Plane[6];
		private readonly MaterialPropertyBlock block = new();
		private readonly int layer;
		private readonly Transform holder;
		private Matrix4x4 bodyToWorld;

		/// The body's frame to the world's as its twelve numbers, and the time, read once a camera for the walk
		private float b00, b01, b02, b03, b10, b11, b12, b13, b20, b21, b22, b23, now;
		private int drawnFrame = -1;
		private bool listed;
		private int calls, drawn;

		/// The body these tiles stand on, by name, set by their owner: what the ground hides is then left out (GroundHorizon)
		public string Body;

		/// Cells' worth of a kind left out by the ground, for the main camera's last frame
		public static int GroundHid { get; private set; }

		/// The horizon: good while the view moves HorizonAcross (m) and rises HorizonRise, made again every HorizonAgain
		private const float HorizonAcross = 4, HorizonAgain = 1, HorizonRise = 1;

		private GroundHorizon horizon;
		private bool groundJudges;
		private int groundHid;

		/// Last frame's instanced draws and tiles drawn, for the main camera (a tile in two levels at once counts twice)
		public int DrawCalls { get; private set; }
		public int Drawn { get; private set; }

		/// graphs: TileKit.All's world graphs, in its order. holder: where the collider templates wait, inactive. slots: a material for
		/// each of their material indices, as AddKit's
		public LayoutTiles(GeometryGraph[] graphs, Transform holder, int layer, Material[] slots = null)
		{
			this.layer = layer;
			this.holder = holder;
			for (int k = 0; k < graphs.Length; k++)
			{
				// (a lane's own pieces: drawn as far as the lane)
				kits.Add(new Kit { large = true, whole = true, reach = FarReach });
				if (!graphs[k])
				{
					// (a tile with no graph draws nothing, and nothing else says so)
					Debug.LogWarning($"Layout tiles: {TileKit.All[k].Name}'s world graph is missing, so those tiles won't draw: run Tools > Geometry Nodes > Create Tile Graphs");
					continue;
				}
				GraphResult result = graphs[k].Evaluate(null);
				if (!result.Ok)
				{
					Debug.LogWarning($"Layout tiles: {graphs[k].name} failed: {string.Join("; ", result.Errors)}");
					continue;
				}
				GeometryOutput output = GeometryOutput.From(result, realiseInstances: false, middleLevel: false);
				// (drawn from its Ada3D bake where there is one: Ada3DBaked)
				Ada3DBaked.Swap(output, $"World/Tiles/{graphs[k].name}");
				Fill(kits[k], graphs[k].name, output, slots);
			}
		}

		/// A new kind from a graph's output, for things first wanted while the game runs; returns its number. Slots gives a material to
		/// each of the output's material indices (the Landscape's earth for a village's walls, say); without it, all draw in the default.
		/// partOfLarger: a piece of something else (a building's part, a solar flower's head), drawn through the middle range as that is.
		/// most: the furthest a smaller kind is drawn, whatever its size (PaintedReach: the crops); 0 for its own range.
		/// height: how tall the kind stands as placed (m), where its builder knows it before building (the height index's number,
		/// LayoutEdges.KindHeight): the kind is then drawn to exactly the range it is built at, whichever of its tiles comes first.
		/// 0: sized by its mesh and its first tile's scale, as before
		public int AddKit(string name, GeometryOutput output, bool shadows, Material[] slots = null, bool partOfLarger = false, float most = 0, float height = 0)
		{
			Kit kit = new() { shadows = shadows, large = partOfLarger, whole = partOfLarger, reach = partOfLarger ? FarReach : PaintedReach, most = most };
			if (height > 0 && !float.IsInfinity(height))
			{
				kit.sized = true;
				kit.large = partOfLarger || height >= LargeHeight;
				kit.reach = ReachOf(height, partOfLarger, most);
			}
			Fill(kit, name, output, slots);
			kits.Add(kit);
			return kits.Count - 1;
		}

		private void Fill(Kit kit, string name, GeometryOutput output, Material[] slots = null)
		{
			kit.name = name;
			AddMeshes(kit, output.Meshes, slots);
			foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
			{
				AddMeshes(kit, meshes, slots);
			}
			foreach ((string _, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects)
			{
				AddMeshes(kit, meshes, slots);
			}
			foreach (GeometryOutput.Instance copy in output.Instances)
			{
				if (!copy.HasMesh)
				{
					continue;
				}
				if (copy.Lod.Has)
				{
					kit.lod = copy.Lod;
					kit.copies.Add((new[] { copy.Mesh, copy.Middle, copy.Far, null }, copy.Transform));
				}
				else
				{
					kit.copies.Add((new[] { null, null, null, copy.Mesh }, copy.Transform));
				}
			}
			kit.height = Height(kit);
			Ready(kit);
			if (output.Colliders.Count > 0)
			{
				kit.colliders = new GameObject(name + " Colliders") { layer = layer };
				kit.colliders.transform.SetParent(holder, false);
				output.Build(kit.colliders.transform, null, colliders: true, layer: layer);
				// (at once: a copy may be asked for this very frame)
				foreach (Renderer renderer in kit.colliders.GetComponentsInChildren<Renderer>(true))
				{
					Object.DestroyImmediate(renderer);
				}
			}
		}

		/// Each part into its level's pass, or the pass drawn at every distance
		private static void AddMeshes(Kit kit, List<GeometryOutput.MeshPart> parts, Material[] slots)
		{
			foreach (GeometryOutput.MeshPart part in parts)
			{
				if (part.Lod.Has)
				{
					kit.lod = part.Lod;
				}
				kit.meshes[part.Lod.Has ? part.Level : Whole].Add((part.Mesh, slots != null && part.Material >= 0 && part.Material < slots.Length ? slots[part.Material] : null));
			}
		}

		/// How far its near level (and what has no levels) stands above its root (m), the tile's up being y
		private static float Height(Kit kit)
		{
			float top = 0;
			foreach (int pass in new[] { 0, Whole })
			{
				foreach ((Mesh mesh, Material _) in kit.meshes[pass])
				{
					top = Mathf.Max(top, mesh.bounds.max.y);
				}
			}
			foreach ((Mesh[] passes, Matrix4x4 local) in kit.copies)
			{
				Mesh mesh = passes[0] ? passes[0] : passes[Whole];
				if (!mesh)
				{
					continue;
				}
				Bounds bounds = mesh.bounds;
				for (int corner = 0; corner < 8; corner++)
				{
					Vector3 at = bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2f - 1));
					top = Mathf.Max(top, local.MultiplyPoint3x4(at).y);
				}
			}
			return top;
		}

		/// Which passes a kit draws, where, and their fades (a block only where it fades in or out)
		private static void Ready(Kit kit)
		{
			for (int pass = 0; pass < Passes; pass++)
			{
				bool any = kit.meshes[pass].Count > 0;
				foreach ((Mesh[] passes, Matrix4x4 _) in kit.copies)
				{
					any |= passes[pass] != null;
				}
				kit.drawn[pass] = any && Range(kit, pass, out kit.starts[pass], out kit.ends[pass]);
				float start = kit.starts[pass], end = kit.ends[pass];
				bool fadesIn = start > 0, fadesOut = !float.IsPositiveInfinity(end);
				kit.fadeAt[pass] = Vector4.zero;
				kit.fades[pass] = null;
				if (kit.drawn[pass] && (fadesIn || fadesOut))
				{
					kit.fadeAt[pass] = new Vector4(fadesIn ? start - LevelBand : 0, fadesIn ? start + LevelBand : 0, fadesOut ? end - LevelBand : 0, fadesOut ? end + LevelBand : 0);
					kit.fades[pass] = new MaterialPropertyBlock();
					kit.fades[pass].SetVector(LevelFadeId, kit.fadeAt[pass]);
				}
			}
		}

		/// From how far to how far a pass is drawn (m); false for a level the kit hasn't, and for the middle level, which the
		/// middle range doesn't draw. A distance of 0 is never, as LodGraphs has it
		private static bool Range(Kit kit, int pass, out float start, out float end)
		{
			start = 0;
			end = float.PositiveInfinity;
			if (kit.farFrom > 0 && pass == Far)
			{
				start = kit.farFrom;
				return true;
			}
			// (a smaller kind is drawn to the share of its range the detail scale gives; a large one always to all of it)
			float reach = kit.large ? kit.reach : kit.reach * DetailGovernor.Scale;
			if (pass == Whole)
			{
				end = kit.farFrom > 0 ? Mathf.Min(reach, kit.farFrom) : reach;
				return true;
			}
			if (!kit.lod.Has)
			{
				return false;
			}
			float middle = kit.lod.middle, far = kit.lod.far, cull = kit.lod.cull;
			switch (pass)
			{
				case 0:
					end = Mathf.Min(NearModelsOnly ? First(cull, 0, 0) : kit.large ? First(far, cull, 0) : First(middle, far, cull), reach);
					return true;
				case 1:
					return false;
				default:
					start = far;
					end = Mathf.Min(First(cull, 0, 0), reach);
					return kit.large && far > 0 && !NearModelsOnly;
			}
		}

		/// How far a kind standing this high (m) is drawn: where it stands two pixels tall, and no further than a large one
		public static float RangeOf(float height) => Mathf.Min(height * RangePerMetre, FarReach);

		/// How far a kind standing this high (m) is drawn: a large one, or a part of something larger, to FarReach; a smaller one
		/// to its own range, at most most where that is set (the crops and wild plants). The one rule for drawing and for
		/// building: the kits here and LayoutEdges' height index both ask it
		public static float ReachOf(float height, bool partOfLarger, float most) =>
			partOfLarger || height >= LargeHeight ? FarReach : most > 0 ? Mathf.Min(RangeOf(height), most) : RangeOf(height);

		/// A copy of a material drawn only to reach (m), each pixel dissolving out by its own distance, for the smaller things merged
		/// into a cell's meshes, which have no instance of their own to fade (walls, hedges and fences: LayoutEdges). The detail
		/// scale shortens it, here and whenever it changes (Rescale)
		public static Material NearOnly(Material source, float reach)
		{
			if (!NearOnlyCopies.TryGetValue((source, reach), out Material copy) || !copy)
			{
				copy = new Material(source) { name = $"{source.name} (to {reach:F0} m)" };
				copy.SetFloat(NearToId, reach * DetailGovernor.Scale);
				NearOnlyCopies[(source, reach)] = copy;
			}
			return copy;
		}

		/// The merged things' materials set to the detail scale as it now is, once for each change of it
		private static void Rescale()
		{
			if (copiesDetail == DetailGovernor.Version)
			{
				return;
			}
			copiesDetail = DetailGovernor.Version;
			foreach (KeyValuePair<(Material, float), Material> copy in NearOnlyCopies)
			{
				if (copy.Value)
				{
					copy.Value.SetFloat(NearToId, copy.Key.Item2 * DetailGovernor.Scale);
				}
			}
		}

		private static float First(float a, float b, float c) => a > 0 ? a : b > 0 ? b : c > 0 ? c : float.PositiveInfinity;

		/// A far level for a kind: drawn from from (m) outward with no end, its near model (and what it has without levels) ending
		/// there, the two dissolving into each other over the band by each tile's own distance, on the same tiles (_LevelFade).
		/// A sky tower's stretched parts at the stand-ins' resolution (LayoutEdges.PlaceTower), so one set of tiles draws the
		/// tower near and far and nothing has to hand over from one thing to another
		public void SetFar(int kind, List<GeometryOutput.MeshPart> parts, Material[] slots, float from)
		{
			if (kind < 0 || kind >= kits.Count || parts == null || parts.Count == 0)
			{
				return;
			}
			Kit kit = kits[kind];
			kit.farFrom = from;
			kit.meshes[Far].Clear();
			foreach (GeometryOutput.MeshPart part in parts)
			{
				kit.meshes[Far].Add((part.Mesh, slots != null && part.Material >= 0 && part.Material < slots.Length ? slots[part.Material] : null));
			}
			Ready(kit);
		}

		/// A kind's collider template, or null
		public GameObject Colliders(int kind) => kind < kits.Count ? kits[kind].colliders : null;

		public Placed Add(int cell, int kind, Matrix4x4 local)
		{
			if (kind >= kits.Count)
			{
				return null;
			}
			Kit kit = kits[kind];
			if (!kit.sized)
			{
				// (its first tile's scale up: a kind's tiles are all of a size, give or take a tree's)
				kit.sized = true;
				float height = kit.height * local.GetColumn(1).magnitude;
				kit.large = kit.whole || height >= LargeHeight;
				kit.reach = ReachOf(height, kit.whole, kit.most);
				Ready(kit);
			}
			if (!kit.byCell.TryGetValue(cell, out Group group))
			{
				group = new Group { cell = cell };
				kit.byCell.Add(cell, group);
				kit.groups.Add(group);
			}
			if (group.count == group.locals.Length)
			{
				System.Array.Resize(ref group.locals, group.count * 2);
				System.Array.Resize(ref group.born, group.count * 2);
			}
			Placed tile = new() { cell = cell, group = group, index = group.count++ };
			tile.local = local;
			tile.born = Time.time;
			group.tiles.Add(tile);
			group.changed = true;
			return tile;
		}

		/// One tile taken away by itself (an entry of a cell's height index coming down while the rest of the cell stands:
		/// LayoutEdges): the last of its group takes its place, so the walk still reads straight through
		public void Remove(Placed tile)
		{
			Group group = tile?.group;
			if (group == null)
			{
				return;
			}
			int last = group.count - 1;
			if (tile.index != last)
			{
				Placed moved = group.tiles[last];
				group.tiles[tile.index] = moved;
				group.locals[tile.index] = group.locals[last];
				group.born[tile.index] = group.born[last];
				moved.index = tile.index;
			}
			group.tiles.RemoveAt(last);
			group.count = last;
			group.changed = true;
			group.bornChanged = true;
			tile.group = null;
			if (last > 0)
			{
				return;
			}
			// (a group left empty goes, as a cell's do when it is taken down)
			foreach (Kit kit in kits)
			{
				if (kit.byCell.TryGetValue(group.cell, out Group held) && held == group)
				{
					kit.byCell.Remove(group.cell);
					kit.groups.Remove(group);
					break;
				}
			}
		}

		public void Remove(int cell)
		{
			hidden.Remove(cell);
			foreach (Kit kit in kits)
			{
				if (kit.byCell.Remove(cell, out Group group))
				{
					kit.groups.Remove(group);
				}
			}
		}

		public void Shown(int cell, bool shown)
		{
			if (shown)
			{
				hidden.Remove(cell);
			}
			else
			{
				hidden.Add(cell);
			}
		}

		/// Readies this frame's tiles where the body stands now; each camera then draws them from where it is (DrawFor)
		public void Draw(Matrix4x4 bodyToWorld)
		{
			this.bodyToWorld = bodyToWorld;
			drawnFrame = Time.frameCount;
			horizon ??= GroundHorizon.For(Body, FarReach + 2 * Margin, HorizonAcross, HorizonAgain, HorizonRise);
			Camera view = Camera.main;
			if (horizon != null && view)
			{
				horizon.Look(bodyToWorld.inverse.MultiplyPoint3x4(view.transform.position));
			}
			if (!listed)
			{
				listed = true;
				Live.Add(this);
				CameraEvents.PreCull -= DrawAll;
				CameraEvents.PreCull += DrawAll;
			}
			foreach (Kit kit in kits)
			{
				foreach (Group group in kit.groups)
				{
					if (group.changed)
					{
						Fit(kit, group);
					}
				}
			}
		}

		/// A sphere round a cell's tiles, reaching as far again as a thing stands from its root
		private static void Fit(Kit kit, Group group)
		{
			Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
			float top = 0;
			for (int i = 0; i < group.count; i++)
			{
				Vector3 at = group.locals[i].GetColumn(3);
				min = Vector3.Min(min, at);
				max = Vector3.Max(max, at);
				top = Mathf.Max(top, at.magnitude + kit.height * group.locals[i].GetColumn(1).magnitude);
			}
			group.top = top + 1;
			group.judgedWith = null;
			group.centre = (min + max) * 0.5f;
			group.radius = (max - min).magnitude * 0.5f + Margin;
			group.changed = false;
		}

		/// Every camera that draws the landscape, as it is about to cull: the split's far camera starts past it
		private static void DrawAll(Camera cam)
		{
			if (!cam || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection || cam.nearClipPlane > DrawReach)
			{
				return;
			}
			if (!Application.isPlaying)
			{
				// (play has ended and the frame count stands still: the tiles' meshes are gone, and the scene view would draw them for ever)
				foreach (LayoutTiles left in Live)
				{
					left.listed = false;
				}
				Live.Clear();
				CameraEvents.PreCull -= DrawAll;
				return;
			}
			Rescale();
			for (int i = Live.Count - 1; i >= 0; i--)
			{
				LayoutTiles tiles = Live[i];
				if (tiles.drawnFrame < Time.frameCount - 1)
				{
					// (its owner has stopped asking, or is gone)
					tiles.listed = false;
					Live.RemoveAt(i);
					continue;
				}
				long began = System.Diagnostics.Stopwatch.GetTimestamp();
				using (DrawMarker.Auto())
				{
					tiles.DrawFor(cam);
				}
				if (cam == Camera.main)
				{
					if (walkFrame != Time.frameCount)
					{
						WalkMs = walkSum;
						walkSum = 0;
						walkFrame = Time.frameCount;
					}
					walkSum += (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
				}
			}
		}

		private void DrawFor(Camera cam)
		{
			calls = drawn = 0;
			now = Time.time;
			if (kitsDetail != Stamp)
			{
				// (the detail scale has changed, or the levels been switched: each kit's ranges and fades worked out again)
				kitsDetail = Stamp;
				foreach (Kit kit in kits)
				{
					Ready(kit);
				}
			}
			foreach (Kit kit in kits)
			{
				System.Array.Clear(kit.counting, 0, Passes);
			}
			b00 = bodyToWorld.m00;
			b01 = bodyToWorld.m01;
			b02 = bodyToWorld.m02;
			b03 = bodyToWorld.m03;
			b10 = bodyToWorld.m10;
			b11 = bodyToWorld.m11;
			b12 = bodyToWorld.m12;
			b13 = bodyToWorld.m13;
			b20 = bodyToWorld.m20;
			b21 = bodyToWorld.m21;
			b22 = bodyToWorld.m22;
			b23 = bodyToWorld.m23;
			Vector3 eye = cam.transform.position;
			// (only for a view where the horizon's table was made: the scene view, elsewhere, is hidden nothing)
			groundJudges = horizon != null && horizon.Current != null && horizon.Covers(bodyToWorld.inverse.MultiplyPoint3x4(eye), 0);
			groundHid = 0;
			GeometryUtility.CalculateFrustumPlanes(cam, planes);
			Material material = GeometryOutput.DefaultMaterial;
			RenderParams solid = new(material)
			{
				camera = cam, layer = layer, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true,
			};
			RenderParams unshadowed = new(material)
			{
				camera = cam, layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
			};
			foreach (Kit kit in kits)
			{
				for (int pass = 0; pass < Passes; pass++)
				{
					if (kit.drawn[pass])
					{
						solid.matProps = unshadowed.matProps = kit.fades[pass];
						DrawPass(kit, pass, eye, solid, unshadowed);
					}
				}
			}
			if (cam == Camera.main)
			{
				DrawCalls = calls;
				Drawn = drawn;
				GroundHid = groundHid;
				foreach (Kit kit in kits)
				{
					System.Array.Copy(kit.counting, kit.seen, Passes);
				}
			}
		}

		/// Every kind that has tiles, a line each, for the main camera's last frame: what it costs to draw as it stands. Tabs
		/// between: name, height (m), reach (m), where its levels change (m: middle, far, cull, and a far level's start), its
		/// tiles, then for each pass (near, middle, far, without levels) its triangles a tile and the tiles handed to the draw
		public static void Costs(System.Text.StringBuilder sb)
		{
			foreach (LayoutTiles tiles in Live)
			{
				foreach (Kit kit in tiles.kits)
				{
					int count = 0;
					foreach (Group group in kit.groups)
					{
						count += group.count;
					}
					if (count == 0)
					{
						continue;
					}
					sb.Append($"{kit.name}\t{kit.height:F1}\t{kit.reach:F0}\t{kit.lod.middle:F0}\t{kit.lod.far:F0}\t{kit.lod.cull:F0}\t{kit.farFrom:F0}\t{count}");
					for (int pass = 0; pass < Passes; pass++)
					{
						long triangles = 0;
						foreach ((Mesh mesh, Material _) in kit.meshes[pass])
						{
							triangles += mesh ? mesh.GetIndexCount(0) / 3 : 0;
						}
						foreach ((Mesh[] passes, Matrix4x4 _) in kit.copies)
						{
							triangles += passes[pass] ? passes[pass].GetIndexCount(0) / 3 : 0;
						}
						sb.Append($"\t{triangles}\t{kit.seen[pass]}");
					}
					sb.AppendLine();
				}
			}
		}

		/// A kit's level, or what it has without levels, in the cells whose distances reach it: a cell straddling a change
		/// draws both levels there, and the shaders give each tile one or the other by its own distance
		private void DrawPass(Kit kit, int pass, Vector3 eye, RenderParams solid, RenderParams unshadowed)
		{
			float from = kit.starts[pass] - LevelBand, to = kit.ends[pass] + LevelBand;
			// (a kind with a far level is drawn past the tiles' reach: its far level has no end, SetFar)
			float reach = kit.farFrom > 0 ? float.PositiveInfinity : DrawReach;
			int casts = 0, others = 0;
			Bounds castBounds = default, plainBounds = default;
			foreach (Group group in kit.groups)
			{
				if (hidden.Contains(group.cell))
				{
					continue;
				}
				Vector3 centre = bodyToWorld.MultiplyPoint3x4(group.centre);
				float distance = Vector3.Distance(centre, eye), near = distance - group.radius;
				if (near > reach || near > to || distance + group.radius < from)
				{
					continue;
				}
				Bounds bounds = new(centre, Vector3.one * (2 * group.radius));
				if (kit.shadows && near < CastReach)
				{
					// (out of view too: its shadow may fall in it)
					if (casts > 0 && Span(castBounds, bounds) > CastSpan)
					{
						Flush(kit, pass, solid, casting, castingLeft, casts);
						casts = 0;
					}
					castBounds = casts == 0 ? bounds : Union(castBounds, bounds);
					solid.worldBounds = castBounds;
					casts = Legacy ? GatherLegacy(kit, pass, group, eye, solid, casting, castingLeft, casts) : Gather(kit, pass, group, eye, distance + group.radius <= reach, solid, casting, castingLeft, casts);
				}
				else if (InView(centre, group.radius) && !(groundJudges && HiddenByGround(group)))
				{
					plainBounds = others == 0 ? bounds : Union(plainBounds, bounds);
					unshadowed.worldBounds = plainBounds;
					others = Legacy ? GatherLegacy(kit, pass, group, eye, unshadowed, plain, plainLeft, others) : Gather(kit, pass, group, eye, distance + group.radius <= reach, unshadowed, plain, plainLeft, others);
				}
			}
			Flush(kit, pass, solid, casting, castingLeft, casts);
			Flush(kit, pass, unshadowed, plain, plainLeft, others);
		}

		/// Whether the ground stands between the view and all of a cell's tiles of a kind: asked once for each table of the
		/// horizon's, not each frame
		private bool HiddenByGround(Group group)
		{
			object with = horizon.Current;
			if (group.judgedWith != with)
			{
				group.judgedWith = with;
				group.groundHides = horizon.Hides(group.centre, group.radius, group.top);
			}
			if (group.groundHides)
			{
				groundHid++;
			}
			return group.groundHides;
		}

		private bool InView(Vector3 centre, float radius)
		{
			foreach (Plane plane in planes)
			{
				if (plane.GetDistanceToPoint(centre) < -radius)
				{
					return false;
				}
			}
			return true;
		}

		private static Bounds Union(Bounds a, Bounds b)
		{
			a.Encapsulate(b);
			return a;
		}

		private static float Span(Bounds a, Bounds b)
		{
			Vector3 size = Union(a, b).size;
			return Mathf.Max(size.x, Mathf.Max(size.y, size.z));
		}

		/// A cell's tiles added to the call being filled (worlds, and how much of each is still to dissolve in, lefts; count of
		/// them so far), drawing it whenever it is full. Returns the new count. The cell's matrices are carried from the body's
		/// frame into the world a run at a time, and the dissolve is only worked out while the cell has a tile inside its
		/// AppearSeconds. within: the whole cell is inside the reach; one across it has each tile cut at the reach by its own
		/// distance, as ever
		private int Gather(Kit kit, int pass, Group group, Vector3 eye, bool within, RenderParams rp, Matrix4x4[] worlds, float[] lefts, int count)
		{
			if (group.bornChanged)
			{
				float latest = float.NegativeInfinity;
				for (int i = 0; i < group.count; i++)
				{
					latest = Mathf.Max(latest, group.born[i]);
				}
				group.fadesUntil = latest + AppearSeconds;
				group.bornChanged = false;
			}
			bool fading = group.fadesUntil > now;
			if (!within)
			{
				const float drawSq = DrawReach * DrawReach;
				for (int i = 0; i < group.count; i++)
				{
					ToWorld(group.locals, i, worlds, count, 1);
					ref Matrix4x4 w = ref worlds[count];
					float x = w.m03 - eye.x, y = w.m13 - eye.y, z = w.m23 - eye.z;
					if (x * x + y * y + z * z > drawSq)
					{
						continue;
					}
					drawn++;
					lefts[count++] = fading ? Mathf.Max(0, 1 - (now - group.born[i]) / AppearSeconds) : 0;
					if (count == BatchSize)
					{
						Flush(kit, pass, rp, worlds, lefts, count);
						count = 0;
					}
				}
				return count;
			}
			int at = 0;
			while (at < group.count)
			{
				int run = Mathf.Min(group.count - at, BatchSize - count);
				ToWorld(group.locals, at, worlds, count, run);
				if (fading)
				{
					for (int i = 0; i < run; i++)
					{
						lefts[count + i] = Mathf.Max(0, 1 - (now - group.born[at + i]) / AppearSeconds);
					}
				}
				else
				{
					System.Array.Clear(lefts, count, run);
				}
				drawn += run;
				count += run;
				at += run;
				if (count == BatchSize)
				{
					Flush(kit, pass, rp, worlds, lefts, count);
					count = 0;
				}
			}
			return count;
		}

		/// A run of matrices from the body's frame into the world: the product written out, as both are rigid placings with a
		/// last row of 0, 0, 0, 1 (a general product a tile at a time was most of the walk)
		private void ToWorld(Matrix4x4[] locals, int from, Matrix4x4[] worlds, int to, int run)
		{
			for (int i = 0; i < run; i++)
			{
				ref Matrix4x4 l = ref locals[from + i];
				ref Matrix4x4 w = ref worlds[to + i];
				w.m00 = b00 * l.m00 + b01 * l.m10 + b02 * l.m20;
				w.m01 = b00 * l.m01 + b01 * l.m11 + b02 * l.m21;
				w.m02 = b00 * l.m02 + b01 * l.m12 + b02 * l.m22;
				w.m03 = b00 * l.m03 + b01 * l.m13 + b02 * l.m23 + b03;
				w.m10 = b10 * l.m00 + b11 * l.m10 + b12 * l.m20;
				w.m11 = b10 * l.m01 + b11 * l.m11 + b12 * l.m21;
				w.m12 = b10 * l.m02 + b11 * l.m12 + b12 * l.m22;
				w.m13 = b10 * l.m03 + b11 * l.m13 + b12 * l.m23 + b13;
				w.m20 = b20 * l.m00 + b21 * l.m10 + b22 * l.m20;
				w.m21 = b20 * l.m01 + b21 * l.m11 + b22 * l.m21;
				w.m22 = b20 * l.m02 + b21 * l.m12 + b22 * l.m22;
				w.m23 = b20 * l.m03 + b21 * l.m13 + b22 * l.m23 + b23;
				w.m30 = 0;
				w.m31 = 0;
				w.m32 = 0;
				w.m33 = 1;
			}
		}

		/// A shared part's copies for a run of tiles: each tile's matrix times the part's place in the tile, written out as
		/// ToWorld's is
		private static void Times(Matrix4x4[] worlds, int run, in Matrix4x4 part, Matrix4x4[] copies, int to)
		{
			for (int i = 0; i < run; i++)
			{
				ref Matrix4x4 a = ref worlds[i];
				ref Matrix4x4 w = ref copies[to + i];
				w.m00 = a.m00 * part.m00 + a.m01 * part.m10 + a.m02 * part.m20;
				w.m01 = a.m00 * part.m01 + a.m01 * part.m11 + a.m02 * part.m21;
				w.m02 = a.m00 * part.m02 + a.m01 * part.m12 + a.m02 * part.m22;
				w.m03 = a.m00 * part.m03 + a.m01 * part.m13 + a.m02 * part.m23 + a.m03;
				w.m10 = a.m10 * part.m00 + a.m11 * part.m10 + a.m12 * part.m20;
				w.m11 = a.m10 * part.m01 + a.m11 * part.m11 + a.m12 * part.m21;
				w.m12 = a.m10 * part.m02 + a.m11 * part.m12 + a.m12 * part.m22;
				w.m13 = a.m10 * part.m03 + a.m11 * part.m13 + a.m12 * part.m23 + a.m13;
				w.m20 = a.m20 * part.m00 + a.m21 * part.m10 + a.m22 * part.m20;
				w.m21 = a.m20 * part.m01 + a.m21 * part.m11 + a.m22 * part.m21;
				w.m22 = a.m20 * part.m02 + a.m21 * part.m12 + a.m22 * part.m22;
				w.m23 = a.m20 * part.m03 + a.m21 * part.m13 + a.m22 * part.m23 + a.m23;
				w.m30 = 0;
				w.m31 = 0;
				w.m32 = 0;
				w.m33 = 1;
			}
		}

		/// The walk as it was (Legacy): a tile object at a time, a general product each
		private int GatherLegacy(Kit kit, int pass, Group group, Vector3 eye, RenderParams rp, Matrix4x4[] worlds, float[] lefts, int count)
		{
			const float drawSq = DrawReach * DrawReach;
			foreach (Placed tile in group.tiles)
			{
				Matrix4x4 world = bodyToWorld * tile.local;
				if (((Vector3)world.GetColumn(3) - eye).sqrMagnitude > drawSq)
				{
					continue;
				}
				drawn++;
				worlds[count] = world;
				lefts[count++] = Mathf.Max(0, 1 - (Time.time - tile.born) / AppearSeconds);
				if (count == BatchSize)
				{
					Flush(kit, pass, rp, worlds, lefts, count);
					count = 0;
				}
			}
			return count;
		}

		/// One batch of a kind's tiles in one pass: its meshes all at once, then each shared part's copies. While any of
		/// them is still dissolving in, the batch takes a block giving each instance its own share
		private void Flush(Kit kit, int pass, RenderParams rp, Matrix4x4[] worlds, float[] lefts, int count)
		{
			if (count == 0)
			{
				return;
			}
			kit.counting[pass] += count;
			bool fades = false;
			for (int i = 0; i < count && !fades; i++)
			{
				fades = lefts[i] > 0;
			}
			if (fades)
			{
				block.Clear();
				block.SetVector(LevelFadeId, kit.fadeAt[pass]);
				block.SetFloatArray(ToAppearId, lefts);
				rp.matProps = block;
			}
			foreach ((Mesh mesh, Material material) in kit.meshes[pass])
			{
				Graphics.RenderMeshInstanced(With(rp, material), mesh, 0, worlds, count);
				calls++;
			}
			int filled = 0;
			Mesh current = null;
			foreach ((Mesh[] passes, Matrix4x4 local) in kit.copies)
			{
				Mesh mesh = passes[pass];
				if (mesh == null)
				{
					continue;
				}
				if (mesh != current || filled + count > BatchSize)
				{
					if (filled > 0)
					{
						Copies(rp, current, filled, fades);
					}
					current = mesh;
					filled = 0;
				}
				if (Legacy)
				{
					for (int i = 0; i < count; i++)
					{
						buffer[filled] = worlds[i] * local;
						bufferLeft[filled++] = lefts[i];
					}
				}
				else
				{
					Times(worlds, count, local, buffer, filled);
					System.Array.Copy(lefts, 0, bufferLeft, filled, count);
					filled += count;
				}
			}
			if (filled > 0)
			{
				Copies(rp, current, filled, fades);
			}
		}

		/// One call of a shared part's copies, each with its tile's share still to dissolve in (the block is copied at each call)
		private void Copies(RenderParams rp, Mesh mesh, int filled, bool fades)
		{
			if (fades)
			{
				block.SetFloatArray(ToAppearId, bufferLeft);
			}
			Graphics.RenderMeshInstanced(rp, mesh, 0, buffer, filled);
			calls++;
		}

		/// The same call in a mesh's own material, where it has one
		private static RenderParams With(RenderParams rp, Material material)
		{
			if (material)
			{
				rp.material = material;
			}
			return rp;
		}
	}
}
