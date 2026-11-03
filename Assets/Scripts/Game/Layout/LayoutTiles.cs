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
	/// tile costs a draw call per kind in view, not a GameObject. A tile dissolves in on its own, then joins its kind's
	/// batch. Colliders, where a tile has them, are one pooled object a tile (LayoutEdges). Allocates nothing to draw.
	/// The lanes' trees and signposts are drawn the same way: each is a kind added when it is first wanted (AddKit).
	/// Each camera draws them as it is about to cull (CameraEvents.PreCull), a cell at a time: a cell out of its view or
	/// reach is passed over whole, the cells in view are merged into a call per kind, and the cells near enough to cast
	/// go in calls of at most CastSpan, each with its own bounds, so the view and each shadow cascade take or leave each one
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

		private static readonly int AppearId = Shader.PropertyToID("_Appear");

		/// Those asked to draw this frame, which each camera then draws
		private static readonly List<LayoutTiles> Live = new List<LayoutTiles>();

		private class Kit
		{
			/// Each mesh with its material, or null for the default (the lanes' trees, the tiles, the town kit)
			public readonly List<(Mesh mesh, Material material)> meshes = new List<(Mesh, Material)>();
			public readonly List<(Mesh mesh, Matrix4x4 local)> copies = new List<(Mesh, Matrix4x4)>();
			public GameObject colliders;
			public bool shadows = true;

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
		private readonly Matrix4x4[] one = new Matrix4x4[1];
		private readonly Plane[] planes = new Plane[6];
		private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
		private readonly int layer;
		private readonly Transform holder;
		private Matrix4x4 bodyToWorld;
		private int drawnFrame = -1;
		private bool listed;
		private int calls, drawn;

		/// Last frame's instanced draws and tiles drawn, for the main camera
		public int DrawCalls { get; private set; }
		public int Drawn { get; private set; }

		/// graphs: TileKit.All's world graphs, in its order. holder: where the collider templates wait, inactive
		public LayoutTiles(GeometryGraph[] graphs, Transform holder, int layer)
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
				Fill(kits[k], graphs[k].name, GeometryOutput.From(result, realiseInstances: false));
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
				if (copy.Mesh)
				{
					kit.copies.Add((copy.Mesh, copy.Transform));
				}
			}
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

		/// The near level only: the further levels of a graph that has them would draw on top of it
		private static void AddMeshes(Kit kit, List<GeometryOutput.MeshPart> parts, Material[] slots)
		{
			foreach (GeometryOutput.MeshPart part in parts)
			{
				if (part.Level == 0)
				{
					kit.meshes.Add((part.Mesh, slots != null && part.Material >= 0 && part.Material < slots.Length ? slots[part.Material] : null));
				}
			}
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

		/// Readies this frame's tiles where the body stands now; each camera then draws them from where it is (DrawFor), so
		/// camera, the main camera's place, is no longer needed
		public void Draw(Matrix4x4 bodyToWorld, Vector3 camera)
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
				if (kit.meshes.Count == 0 && kit.copies.Count == 0)
				{
					continue;
				}
				int casts = 0, others = 0;
				Bounds castBounds = default, plainBounds = default;
				foreach (Group group in kit.groups)
				{
					if (hidden.Contains(group.cell))
					{
						continue;
					}
					Vector3 centre = bodyToWorld.MultiplyPoint3x4(group.centre);
					float near = Vector3.Distance(centre, eye) - group.radius;
					if (near > DrawReach)
					{
						continue;
					}
					Bounds bounds = new Bounds(centre, Vector3.one * (2 * group.radius));
					if (kit.shadows && near < CastReach)
					{
						// (out of view too: its shadow may fall in it)
						if (casts > 0 && Span(castBounds, bounds) > CastSpan)
						{
							Flush(kit, solid, casting, casts);
							casts = 0;
						}
						castBounds = casts == 0 ? bounds : Union(castBounds, bounds);
						solid.worldBounds = castBounds;
						casts = Gather(kit, group, eye, solid, casting, casts);
					}
					else if (InView(centre, group.radius))
					{
						plainBounds = others == 0 ? bounds : Union(plainBounds, bounds);
						unshadowed.worldBounds = plainBounds;
						others = Gather(kit, group, eye, unshadowed, plain, others);
					}
				}
				Flush(kit, solid, casting, casts);
				Flush(kit, unshadowed, plain, others);
			}
			if (cam == Camera.main)
			{
				DrawCalls = calls;
				Drawn = drawn;
			}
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

		/// A cell's tiles added to the call being filled (worlds, count of them so far), drawing it whenever it is full; a tile
		/// still dissolving in is drawn on its own. Returns the new count
		private int Gather(Kit kit, Group group, Vector3 eye, RenderParams rp, Matrix4x4[] worlds, int count)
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
				float appear = (Time.time - tile.born) / AppearSeconds;
				if (appear < 1)
				{
					Fading(kit, world, rp, appear);
					continue;
				}
				worlds[count++] = world;
				if (count == BatchSize)
				{
					Flush(kit, rp, worlds, count);
					count = 0;
				}
			}
			return count;
		}

		/// One batch of a kind's tiles: its meshes all at once, then each shared part's copies
		private void Flush(Kit kit, RenderParams rp, Matrix4x4[] worlds, int count)
		{
			if (count == 0)
			{
				return;
			}
			foreach ((Mesh mesh, Material material) in kit.meshes)
			{
				Graphics.RenderMeshInstanced(With(rp, material), mesh, 0, worlds, count);
				calls++;
			}
			int filled = 0;
			Mesh current = null;
			foreach ((Mesh mesh, Matrix4x4 local) in kit.copies)
			{
				if (mesh != current || filled + count > BatchSize)
				{
					if (filled > 0)
					{
						Graphics.RenderMeshInstanced(rp, current, 0, buffer, filled);
						calls++;
					}
					current = mesh;
					filled = 0;
				}
				for (int i = 0; i < count; i++)
				{
					buffer[filled++] = worlds[i] * local;
				}
			}
			if (filled > 0)
			{
				Graphics.RenderMeshInstanced(rp, current, 0, buffer, filled);
				calls++;
			}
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

		/// A tile still dissolving in, on its own: a property block would take its whole batch with it
		private void Fading(Kit kit, Matrix4x4 world, RenderParams rp, float appear)
		{
			block.SetFloat(AppearId, appear);
			rp.matProps = block;
			foreach ((Mesh mesh, Material material) in kit.meshes)
			{
				one[0] = world;
				Graphics.RenderMeshInstanced(With(rp, material), mesh, 0, one, 1);
				calls++;
			}
			foreach ((Mesh mesh, Matrix4x4 local) in kit.copies)
			{
				one[0] = world * local;
				Graphics.RenderMeshInstanced(rp, mesh, 0, one, 1);
				calls++;
			}
		}
	}
}
