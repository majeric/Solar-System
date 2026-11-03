using System.Collections.Generic;
using GeometryNodes;
using Unity.Profiling;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// The join tiles standing near the player (docs/world-tiles.md): each tile of the kit made once, into its meshes and
	/// the copies of its shared parts, and drawn instanced for every tile of the cells built, however many there are, so a
	/// tile costs a draw call per kind in view, not a GameObject. A tile dissolves in on its own, then joins its kind's
	/// batch. Colliders, where a tile has them, are one pooled object a tile (LayoutEdges). Allocates nothing to draw.
	/// The lanes' trees and signposts are drawn the same way: each is a kind added when it is first wanted (AddKit)
	public class LayoutTiles
	{
		private const int BatchSize = 1023;
		private static readonly ProfilerMarker DrawMarker = new ProfilerMarker("LayoutTiles.Draw");
		private const float AppearSeconds = 1.5f;

		/// Past this from the camera (m) nothing is drawn, as a cell's lanes and walls aren't (ReachLayers)
		private const float DrawReach = ReachLayers.LandscapeReach;

		/// Past this (m) a thing casts no shadow: a call goes to every shadow cascade it touches whole, and the sun's
		/// shadows stop at 90 m, so this is only long shadows from a low sun reaching in
		private const float CastReach = 150;

		/// More than a thing stands from its root (m), for the bounds of a call
		private const float Margin = 40;

		private static readonly int AppearId = Shader.PropertyToID("_Appear");

		private class Kit
		{
			/// Each mesh with its material, or null for the default (the lanes' trees, the tiles, the town kit)
			public readonly List<(Mesh mesh, Material material)> meshes = new List<(Mesh, Material)>();
			public readonly List<(Mesh mesh, Matrix4x4 local)> copies = new List<(Mesh, Matrix4x4)>();
			public GameObject colliders;
			public bool shadows = true;
		}

		/// A class, so that what moves (SolarFlowers) can keep hold of its own
		public class Placed
		{
			public int cell;
			public Matrix4x4 local;
			public float born;
		}

		private readonly List<Kit> kits = new List<Kit>();
		private readonly List<List<Placed>> placed = new List<List<Placed>>();
		private readonly HashSet<int> hidden = new HashSet<int>();
		private readonly Matrix4x4[] buffer = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] casting = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] plain = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] one = new Matrix4x4[1];
		private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
		private readonly int layer;
		private readonly Transform holder;

		/// Last frame's instanced draws and tiles drawn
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
				placed.Add(new List<Placed>());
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
			placed.Add(new List<Placed>());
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
			if (kind >= placed.Count)
			{
				return null;
			}
			Placed tile = new Placed { cell = cell, local = local, born = Time.time };
			placed[kind].Add(tile);
			return tile;
		}

		public void Remove(int cell)
		{
			hidden.Remove(cell);
			foreach (List<Placed> list in placed)
			{
				for (int i = list.Count - 1; i >= 0; i--)
				{
					if (list[i].cell == cell)
					{
						list.RemoveAt(i);
					}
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

		/// Draws every tile shown near the camera, this frame
		public void Draw(Matrix4x4 bodyToWorld, Vector3 camera)
		{
			using (DrawMarker.Auto())
			{
				DrawTiles(bodyToWorld, camera);
			}
		}

		private void DrawTiles(Matrix4x4 bodyToWorld, Vector3 camera)
		{
			DrawCalls = Drawn = 0;
			Material material = GeometryOutput.DefaultMaterial;
			RenderParams solid = new RenderParams(material)
			{
				layer = layer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true,
				worldBounds = new Bounds(camera, Vector3.one * (2 * (CastReach + Margin))),
			};
			RenderParams unshadowed = new RenderParams(material)
			{
				layer = layer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true,
				worldBounds = new Bounds(camera, Vector3.one * (2 * (DrawReach + Margin))),
			};
			float drawSq = DrawReach * DrawReach, castSq = CastReach * CastReach;
			for (int k = 0; k < kits.Count; k++)
			{
				Kit kit = kits[k];
				if (kit.meshes.Count == 0 && kit.copies.Count == 0)
				{
					continue;
				}
				List<Placed> list = placed[k];
				int casts = 0, others = 0;
				for (int i = 0; i < list.Count; i++)
				{
					Placed tile = list[i];
					if (hidden.Contains(tile.cell))
					{
						continue;
					}
					Matrix4x4 world = bodyToWorld * tile.local;
					float distanceSq = ((Vector3)world.GetColumn(3) - camera).sqrMagnitude;
					if (distanceSq > drawSq)
					{
						continue;
					}
					Drawn++;
					bool shadows = kit.shadows && distanceSq < castSq;
					float appear = (Time.time - tile.born) / AppearSeconds;
					if (appear < 1)
					{
						Fading(kit, world, shadows ? solid : unshadowed, appear);
						continue;
					}
					if (shadows)
					{
						casting[casts++] = world;
						if (casts == BatchSize)
						{
							Flush(kit, solid, casting, casts);
							casts = 0;
						}
					}
					else
					{
						plain[others++] = world;
						if (others == BatchSize)
						{
							Flush(kit, unshadowed, plain, others);
							others = 0;
						}
					}
				}
				Flush(kit, solid, casting, casts);
				Flush(kit, unshadowed, plain, others);
			}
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
				DrawCalls++;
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
						DrawCalls++;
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
				DrawCalls++;
			}
		}

		/// A tile still dissolving in, on its own: a property block would take its whole batch with it
		/// The same call in a mesh's own material, where it has one
		private static RenderParams With(RenderParams rp, Material material)
		{
			if (material)
			{
				rp.material = material;
			}
			return rp;
		}

		private void Fading(Kit kit, Matrix4x4 world, RenderParams rp, float appear)
		{
			block.SetFloat(AppearId, appear);
			rp.matProps = block;
			foreach ((Mesh mesh, Material material) in kit.meshes)
			{
				one[0] = world;
				Graphics.RenderMeshInstanced(With(rp, material), mesh, 0, one, 1);
				DrawCalls++;
			}
			foreach ((Mesh mesh, Matrix4x4 local) in kit.copies)
			{
				one[0] = world * local;
				Graphics.RenderMeshInstanced(rp, mesh, 0, one, 1);
				DrawCalls++;
			}
		}
	}
}
