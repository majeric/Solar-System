using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// The join tiles standing near the player (docs/world-tiles.md): each tile of the kit made once, into its meshes and
	/// the copies of its shared parts, and drawn instanced for every tile of the cells built, however many there are, so a
	/// tile costs a draw call per kind in view, not a GameObject. A tile dissolves in on its own, then joins its kind's
	/// batch. Colliders, where a tile has them, are one pooled object a tile (LayoutEdges). Allocates nothing to draw
	public class LayoutTiles
	{
		private const int BatchSize = 1023;
		private const float AppearSeconds = 1.5f;

		/// How far round the camera instances are kept for culling (m): past the cells built
		private const float Reach = 2000;

		private static readonly int AppearId = Shader.PropertyToID("_Appear");

		private class Kit
		{
			public readonly List<Mesh> meshes = new List<Mesh>();
			public readonly List<(Mesh mesh, Matrix4x4 local)> copies = new List<(Mesh, Matrix4x4)>();
			public GameObject colliders;
		}

		private struct Placed
		{
			public int cell;
			public Matrix4x4 local;
			public float born;
		}

		private readonly Kit[] kits;
		private readonly List<Placed>[] placed;
		private readonly HashSet<int> hidden = new HashSet<int>();
		private readonly Matrix4x4[] buffer = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] worlds = new Matrix4x4[BatchSize];
		private readonly Matrix4x4[] one = new Matrix4x4[1];
		private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
		private readonly int layer;

		/// Last frame's instanced draws and tiles drawn
		public int DrawCalls { get; private set; }
		public int Drawn { get; private set; }

		/// graphs: TileKit.All's world graphs, in its order. holder: where the collider templates wait, inactive
		public LayoutTiles(GeometryGraph[] graphs, Transform holder, int layer)
		{
			this.layer = layer;
			kits = new Kit[graphs.Length];
			placed = new List<Placed>[graphs.Length];
			for (int k = 0; k < graphs.Length; k++)
			{
				kits[k] = new Kit();
				placed[k] = new List<Placed>();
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
				GeometryOutput output = GeometryOutput.From(result, realiseInstances: false);
				foreach (GeometryOutput.MeshPart part in output.Meshes)
				{
					kits[k].meshes.Add(part.Mesh);
				}
				foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
				{
					foreach (GeometryOutput.MeshPart part in meshes)
					{
						kits[k].meshes.Add(part.Mesh);
					}
				}
				foreach (GeometryOutput.Instance copy in output.Instances)
				{
					if (copy.Mesh)
					{
						kits[k].copies.Add((copy.Mesh, copy.Transform));
					}
				}
				if (output.Colliders.Count > 0)
				{
					kits[k].colliders = new GameObject(graphs[k].name + " Colliders") { layer = layer };
					kits[k].colliders.transform.SetParent(holder, false);
					output.Build(kits[k].colliders.transform, null, colliders: true, layer: layer);
					foreach (Renderer renderer in kits[k].colliders.GetComponentsInChildren<Renderer>(true))
					{
						Object.Destroy(renderer);
					}
				}
			}
		}

		/// A kind's collider template, or null
		public GameObject Colliders(int kind) => kind < kits.Length ? kits[kind].colliders : null;

		public void Add(int cell, int kind, Matrix4x4 local)
		{
			if (kind < placed.Length)
			{
				placed[kind].Add(new Placed { cell = cell, local = local, born = Time.time });
			}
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

		/// Draws every tile shown, this frame
		public void Draw(Matrix4x4 bodyToWorld, Vector3 camera)
		{
			DrawCalls = Drawn = 0;
			Material material = GeometryOutput.DefaultMaterial;
			RenderParams solid = new RenderParams(material)
			{
				layer = layer, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(camera, Vector3.one * Reach),
			};
			for (int k = 0; k < kits.Length; k++)
			{
				Kit kit = kits[k];
				if (kit.meshes.Count == 0 && kit.copies.Count == 0)
				{
					continue;
				}
				List<Placed> list = placed[k];
				int count = 0;
				for (int i = 0; i < list.Count; i++)
				{
					Placed tile = list[i];
					if (hidden.Contains(tile.cell))
					{
						continue;
					}
					Matrix4x4 world = bodyToWorld * tile.local;
					Drawn++;
					float appear = (Time.time - tile.born) / AppearSeconds;
					if (appear < 1)
					{
						Fading(kit, world, solid, appear);
						continue;
					}
					worlds[count++] = world;
					if (count == BatchSize)
					{
						Flush(kit, solid, count);
						count = 0;
					}
				}
				Flush(kit, solid, count);
			}
		}

		/// One batch of a kind's tiles: its meshes all at once, then each shared part's copies
		private void Flush(Kit kit, RenderParams rp, int count)
		{
			if (count == 0)
			{
				return;
			}
			foreach (Mesh mesh in kit.meshes)
			{
				Graphics.RenderMeshInstanced(rp, mesh, 0, worlds, count);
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
		private void Fading(Kit kit, Matrix4x4 world, RenderParams rp, float appear)
		{
			block.SetFloat(AppearId, appear);
			rp.matProps = block;
			foreach (Mesh mesh in kit.meshes)
			{
				one[0] = world;
				Graphics.RenderMeshInstanced(rp, mesh, 0, one, 1);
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
