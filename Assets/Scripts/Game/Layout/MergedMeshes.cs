using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Layout
{
	/// A built place's many small meshes merged into one mesh per material (and shadow setting), so it is a handful of
	/// draws instead of dozens, each drawn again for every shadow cascade and both cameras (Majeric, 2026-10-28: "merge
	/// first then pool"). The pieces' renderers and meshes go; their colliders stay. The merged meshes come back with
	/// TakeBack when the place goes and are reshaped for the next one instead of made again
	public class MergedMeshes
	{
		/// Spare meshes kept for reuse; more than this are destroyed
		private const int KeptSpare = 64;

		private readonly Stack<Mesh> spare = new Stack<Mesh>();

		/// Meshes made, and meshes reshaped from the spares, for the report
		public int Made { get; private set; }
		public int Reused { get; private set; }

		/// Merges the renderers under root (but not under the transforms skip says to leave, nor any with levels of
		/// detail) into new objects under root, one per material and shadow setting, on a layer; returns the merged meshes
		public List<Mesh> Merge(Transform root, System.Func<Transform, bool> skip, int layer)
		{
			Dictionary<(Material, ShadowCastingMode), List<CombineInstance>> groups = new Dictionary<(Material, ShadowCastingMode), List<CombineInstance>>();
			List<MeshRenderer> merged = new List<MeshRenderer>();
			Matrix4x4 toRoot = root.worldToLocalMatrix;
			foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
			{
				if (Skipped(renderer.transform, root, skip) || renderer.GetComponentInParent<LODGroup>(true))
				{
					continue;
				}
				MeshFilter filter = renderer.GetComponent<MeshFilter>();
				Mesh mesh = filter ? filter.sharedMesh : null;
				if (!mesh)
				{
					continue;
				}
				Material[] materials = renderer.sharedMaterials;
				Matrix4x4 toMerged = toRoot * renderer.transform.localToWorldMatrix;
				for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
				{
					(Material, ShadowCastingMode) key = (materials[i], renderer.shadowCastingMode);
					if (!groups.TryGetValue(key, out List<CombineInstance> list))
					{
						list = new List<CombineInstance>();
						groups[key] = list;
					}
					list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = toMerged });
				}
				merged.Add(renderer);
			}

			List<Mesh> made = new List<Mesh>();
			foreach (KeyValuePair<(Material, ShadowCastingMode), List<CombineInstance>> group in groups)
			{
				Mesh mesh;
				if (spare.Count > 0)
				{
					mesh = spare.Pop();
					mesh.Clear();
					Reused++;
				}
				else
				{
					mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
					Made++;
				}
				string name = $"Merged {(group.Key.Item1 ? group.Key.Item1.name : "Unlit")}" + (group.Key.Item2 == ShadowCastingMode.Off ? "" : " (shadows)");
				mesh.name = name;
				mesh.CombineMeshes(group.Value.ToArray(), true, true);
				GameObject go = new GameObject(name) { layer = layer };
				go.transform.SetParent(root, false);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = go.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = group.Key.Item1;
				renderer.shadowCastingMode = group.Key.Item2;
				made.Add(mesh);
			}

			// The pieces drawn no more: their meshes and renderers go, an object left with nothing else goes too
			foreach (MeshRenderer renderer in merged)
			{
				MeshFilter filter = renderer.GetComponent<MeshFilter>();
				GameObject go = renderer.gameObject;
				Object.Destroy(filter.sharedMesh);
				if (go.transform.childCount == 0 && go.GetComponents<Component>().Length == 3)
				{
					Object.Destroy(go);
				}
				else
				{
					Object.Destroy(renderer);
					Object.Destroy(filter);
				}
			}
			return made;
		}

		/// The meshes of a place taken down before it was merged (meshes aren't destroyed with their objects)
		public static void DestroyMeshes(Transform root, System.Func<Transform, bool> skip)
		{
			foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
			{
				if (filter.sharedMesh && !Skipped(filter.transform, root, skip))
				{
					Object.Destroy(filter.sharedMesh);
				}
			}
		}

		/// The merged meshes of a place that has gone, kept to be reshaped for the next
		public void TakeBack(List<Mesh> meshes)
		{
			foreach (Mesh mesh in meshes)
			{
				if (!mesh)
				{
					continue;
				}
				if (spare.Count < KeptSpare)
				{
					spare.Push(mesh);
				}
				else
				{
					Object.Destroy(mesh);
				}
			}
		}

		/// The spare meshes destroyed (when their owner goes)
		public void Clear()
		{
			while (spare.Count > 0)
			{
				Object.Destroy(spare.Pop());
			}
		}

		private static bool Skipped(Transform t, Transform root, System.Func<Transform, bool> skip)
		{
			for (; t && t != root; t = t.parent)
			{
				if (skip != null && skip(t))
				{
					return true;
				}
			}
			return false;
		}
	}
}
