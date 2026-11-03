using System.Collections.Generic;
using GeometryNodes;
using Unity.Profiling;
using Heliopause.GeometryNodes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Layout
{
	/// The join tiles standing near the player (docs/world-tiles.md): each tile of the kit made once, into its meshes and
	/// the copies of its shared parts, and drawn instanced for every tile of the cells built, however many there are, so a
	/// tile costs a draw call per kind in view, not a GameObject. A tile dissolves in within its kind's batch, each
	/// instance by its own share (_ToAppear). Colliders, where a tile has them, are one pooled object a tile (LayoutEdges). Allocates nothing to draw.
	/// The lanes' trees and signposts are drawn the same way: each is a kind added when it is first wanted (AddKit).
	/// Each camera draws them as it is about to cull (CameraEvents.PreCull), a cell at a time: a cell out of its view or
	/// reach is passed over whole, the cells in view are merged into a call per kind, and the cells near enough to cast
	/// go in calls of at most CastSpan, each with its own bounds, so the view and each shadow cascade take or leave each one.
	/// A kind whose graph has levels (a farm building's, LodGraphs) draws in each cell the levels its distances reach,
	/// and the shaders dissolve each tile from one level into the next over the band (_LevelFade)
	public class LayoutTiles
	{
		private const int BatchSize = 1023;
		private static readonly ProfilerMarker DrawMarker = new ProfilerMarker("LayoutTiles.Draw");
		private const float AppearSeconds = 1.5f;

		/// Past this from the camera (m) nothing is drawn, as a cell's lanes and walls aren't (ReachLayers)
		private const float DrawReach = ReachLayers.LandscapeReach;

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
		private const int Passes = 4, Whole = 3;

		private static readonly int ToAppearId = Shader.PropertyToID("_ToAppear");
		private static readonly int LevelFadeId = Shader.PropertyToID("_LevelFade");

		/// Those asked to draw this frame, which each camera then draws
		private static readonly List<LayoutTiles> Live = new List<LayoutTiles>();

		private class Kit
		{
			/// Each pass's meshes with their materials, or null for the default (the lanes' trees, the tiles, the town kit)
			public readonly List<(Mesh mesh, Material material)>[] meshes =
			{
				new List<(Mesh, Material)>(), new List<(Mesh, Material)>(), new List<(Mesh, Material)>(), new List<(Mesh, Material)>(),
			};

			/// Each shared part's mesh for each pass (null where it has none), and its place in the tile
			public readonly List<(Mesh[] passes, Matrix4x4 local)> copies = new List<(Mesh[], Matrix4x4)>();

			public GameObject colliders;
			public bool shadows = true;

			/// Where its levels change (Has false for a kit without), and for each pass whether it draws anything, from how
			/// far to how far (m), and the shaders' fade for it (a block only for the levels)
			public LodDistances lod;
			public readonly bool[] drawn = new bool[Passes];
			public readonly float[] starts = new float[Passes], ends = new float[Passes];
			public readonly Vector4[] fadeAt = new Vector4[Passes];
			public readonly MaterialPropertyBlock[] fades = new MaterialPropertyBlock[Passes];

			/// Its tiles, a group to each cell
			public readonly List<Group> groups = new List<Group>();
			public readonly Dictionary<int, Group> byCell = new Dictionary<int, Group>();
		}

		/// A kind's tiles in one cell, and a sphere round them in the body's frame
		private class Group
		{
			public int cell;
			public readonly List<Placed> tiles = new List<Placed>();
			public Vector3 centre;
			public float radius;
			public bool changed = true;
		}

		/// A class, so that what moves (SolarFlowers) can keep hold of its own
		public class Placed
		{
			public int cell;
			public Matrix4x4 local;
			public float born;
		}

		private readonly List<Kit> kits = new List<Kit>();
		private readonly HashSet<int> hidden = new HashSet<int>();
		private readonly Matrix4x4[] buffer = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] casting = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] plain = new Matrix4x4[BatchSize];
		private readonly float[] castingLeft = new float[BatchSize];
		private readonly float[] plainLeft = new float[BatchSize];
		private readonly float[] bufferLeft = new float[BatchSize];
		private readonly Plane[] planes = new Plane[6];
		private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
		private readonly int layer;
		private readonly Transform holder;
		private Matrix4x4 bodyToWorld;
		private int drawnFrame = -1;
		private bool listed;
		private int calls, drawn;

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
				kits.Add(new Kit());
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
				Fill(kits[k], graphs[k].name, GeometryOutput.From(result, realiseInstances: false), slots);
			}
		}

		/// A new kind from a graph's output, for things first wanted while the game runs; returns its number. Slots gives a material to
		/// each of the output's material indices (the Landscape's earth for a village's walls, say); without it, all draw in the default
		public int AddKit(string name, GeometryOutput output, bool shadows, Material[] slots = null)
		{
			Kit kit = new Kit { shadows = shadows };
			Fill(kit, name, output, slots);
			kits.Add(kit);
			return kits.Count - 1;
		}

		private void Fill(Kit kit, string name, GeometryOutput output, Material[] slots = null)
		{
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

		/// Which passes a kit draws, where, and their fades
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
				if (kit.drawn[pass] && pass != Whole)
				{
					float start = kit.starts[pass], end = kit.ends[pass];
					bool fadesIn = start > 0, fadesOut = !float.IsPositiveInfinity(end);
					kit.fadeAt[pass] = new Vector4(fadesIn ? start - LevelBand : 0, fadesIn ? start + LevelBand : 0, fadesOut ? end - LevelBand : 0, fadesOut ? end + LevelBand : 0);
					kit.fades[pass] = new MaterialPropertyBlock();
					kit.fades[pass].SetVector(LevelFadeId, kit.fadeAt[pass]);
				}
			}
		}

		/// From how far to how far a pass is drawn (m); false for a level the kit hasn't. A distance of 0 is never, as LodGraphs has it
		private static bool Range(Kit kit, int pass, out float start, out float end)
		{
			start = 0;
			end = float.PositiveInfinity;
			if (pass == Whole)
			{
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
					end = First(middle, far, cull);
					return true;
				case 1:
					start = middle;
					end = First(far, cull, 0);
					return middle > 0;
				default:
					start = far;
					end = First(cull, 0, 0);
					return far > 0;
			}
		}

		private static float First(float a, float b, float c) => a > 0 ? a : b > 0 ? b : c > 0 ? c : float.PositiveInfinity;

		/// A kind's collider template, or null
		public GameObject Colliders(int kind) => kind < kits.Count ? kits[kind].colliders : null;

		public Placed Add(int cell, int kind, Matrix4x4 local)
		{
			if (kind >= kits.Count)
			{
				return null;
			}
			Kit kit = kits[kind];
			if (!kit.byCell.TryGetValue(cell, out Group group))
			{
				group = new Group { cell = cell };
				kit.byCell.Add(cell, group);
				kit.groups.Add(group);
			}
			Placed tile = new Placed { cell = cell, local = local, born = Time.time };
			group.tiles.Add(tile);
			group.changed = true;
			return tile;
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
						Fit(group);
					}
				}
			}
		}

		/// A sphere round a cell's tiles, reaching as far again as a thing stands from its root
		private static void Fit(Group group)
		{
			Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
			foreach (Placed tile in group.tiles)
			{
				Vector3 at = tile.local.GetColumn(3);
				min = Vector3.Min(min, at);
				max = Vector3.Max(max, at);
			}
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
				using (DrawMarker.Auto())
				{
					tiles.DrawFor(cam);
				}
			}
		}

		private void DrawFor(Camera cam)
		{
			calls = drawn = 0;
			Vector3 eye = cam.transform.position;
			GeometryUtility.CalculateFrustumPlanes(cam, planes);
			Material material = GeometryOutput.DefaultMaterial;
			RenderParams solid = new RenderParams(material)
			{
				camera = cam, layer = layer, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true,
			};
			RenderParams unshadowed = new RenderParams(material)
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
			}
		}

		/// A kit's level, or what it has without levels, in the cells whose distances reach it: a cell straddling a change
		/// draws both levels there, and the shaders give each tile one or the other by its own distance
		private void DrawPass(Kit kit, int pass, Vector3 eye, RenderParams solid, RenderParams unshadowed)
		{
			float from = kit.starts[pass] - LevelBand, to = kit.ends[pass] + LevelBand;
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
				if (near > DrawReach || near > to || distance + group.radius < from)
				{
					continue;
				}
				Bounds bounds = new Bounds(centre, Vector3.one * (2 * group.radius));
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
					casts = Gather(kit, pass, group, eye, solid, casting, castingLeft, casts);
				}
				else if (InView(centre, group.radius))
				{
					plainBounds = others == 0 ? bounds : Union(plainBounds, bounds);
					unshadowed.worldBounds = plainBounds;
					others = Gather(kit, pass, group, eye, unshadowed, plain, plainLeft, others);
				}
			}
			Flush(kit, pass, solid, casting, castingLeft, casts);
			Flush(kit, pass, unshadowed, plain, plainLeft, others);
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
		/// them so far), drawing it whenever it is full. Returns the new count
		private int Gather(Kit kit, int pass, Group group, Vector3 eye, RenderParams rp, Matrix4x4[] worlds, float[] lefts, int count)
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
				for (int i = 0; i < count; i++)
				{
					buffer[filled] = worlds[i] * local;
					bufferLeft[filled++] = lefts[i];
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
