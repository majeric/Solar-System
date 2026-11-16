using System.Collections.Generic;
using GeometryNodes;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heliopause.MeshAnalysis.Editor
{
	/// Gathers triangles for the analyser, in world space: from scene objects (each MeshFilter or SkinnedMeshRenderer that is
	/// drawn), from a mesh asset on its own, or from a Geometry Nodes graph built with its defaults. Corners are transformed in
	/// doubles. Submeshes that aren't triangles (lines, points) are left out
	public static class MeshTriangleExtractor
	{
		private static uint Packed(Color32 c) => c.r | (uint)c.g << 8 | (uint)c.b << 16 | (uint)c.a << 24;

		public sealed class Extraction
		{
			public readonly TriangleSet Set = new TriangleSet();
			/// By source: the scene object, or the asset analysed (a mesh or graph)
			public readonly List<Object> Owners = new List<Object>();
			/// Meshes that couldn't be read (Read/Write off on import)
			public readonly List<string> Unreadable = new List<string>();
			/// What was analysed, for the window's title line
			public string Title = "";
			/// Geometry not in the scene (a mesh asset or a graph), drawn at the world origin
			public bool AtOrigin;
			/// Over the caller's triangle limit, so nothing was gathered: how many triangles there were
			public long TooLarge;
		}

		/// The objects given and everything under them; inactive objects and disabled renderers are skipped
		public static Extraction FromGameObjects(IEnumerable<GameObject> roots, string title)
		{
			Extraction e = new Extraction { Title = title };
			HashSet<GameObject> seen = new HashSet<GameObject>();
			foreach (GameObject root in roots)
			{
				if (root == null)
				{
					continue;
				}

				foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(false))
				{
					MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
					if (filter.sharedMesh == null || renderer == null || !renderer.enabled || !seen.Add(filter.gameObject))
					{
						continue;
					}

					Add(e, filter.gameObject, filter.sharedMesh, filter.transform.localToWorldMatrix, null, MaterialKeys(renderer));
				}

				foreach (SkinnedMeshRenderer skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
				{
					if (skinned.sharedMesh == null || !skinned.enabled || !seen.Add(skinned.gameObject))
					{
						continue;
					}

					// The pose as drawn now, scale baked in, so only position and rotation are left to apply
					Mesh baked = new Mesh { name = skinned.sharedMesh.name + " (posed)" };
					skinned.BakeMesh(baked, true);
					Transform t = skinned.transform;
					Add(e, skinned.gameObject, baked, Matrix4x4.TRS(t.position, t.rotation, Vector3.one), null, MaterialKeys(skinned));
					Object.DestroyImmediate(baked);
				}
			}

			return e;
		}

		public static Extraction FromScene(Scene scene) => FromGameObjects(scene.GetRootGameObjects(), scene.name);

		public static Extraction FromMesh(Mesh mesh)
		{
			Extraction e = new Extraction { Title = mesh.name, AtOrigin = true };
			Add(e, mesh, mesh, Matrix4x4.identity);
			return e;
		}

		/// A graph built with its defaults, every piece of its nearest level of detail: the loose meshes, node groups' parts,
		/// named objects and each instanced copy where it was placed. The meshes the build made are destroyed after.
		/// A build of more than maxTriangles (a whole landscape, say) is counted and left out: see Extraction.TooLarge
		public static Extraction FromGraph(GeometryGraph graph, long maxTriangles = long.MaxValue)
		{
			Extraction e = new Extraction { Title = graph.name, AtOrigin = true };
			GeometryOutput output = graph.Build(new Dictionary<string, object>());
			HashSet<Mesh> made = new HashSet<Mesh>();
			List<(Mesh Mesh, Matrix4x4 Transform, string Name, int Material)> pieces = new List<(Mesh, Matrix4x4, string, int)>();
			try
			{
				AddParts(pieces, graph.name, output.Meshes, made);
				foreach ((string name, List<GeometryOutput.MeshPart> meshes) in output.Parts)
				{
					AddParts(pieces, graph.name + "/" + name, meshes, made);
				}

				foreach ((string name, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects)
				{
					AddParts(pieces, graph.name + "/" + name, meshes, made);
				}

				foreach (GeometryOutput.Instance instance in output.Instances)
				{
					if (instance.Mesh == null)
					{
						continue;
					}

					made.Add(instance.Mesh);
					pieces.Add((instance.Mesh, instance.Transform, $"{graph.name}/{instance.Placement ?? instance.Mesh.name} {instance.Copy}", instance.Material));
				}

				long triangles = 0;
				foreach ((Mesh mesh, Matrix4x4 _, string _, int _) in pieces)
				{
					for (int sub = 0; sub < mesh.subMeshCount; sub++)
					{
						if (mesh.GetTopology(sub) == MeshTopology.Triangles)
						{
							triangles += mesh.GetIndexCount(sub) / 3;
						}
					}
				}

				if (triangles > maxTriangles)
				{
					e.TooLarge = triangles;
				}
				else
				{
					foreach ((Mesh mesh, Matrix4x4 transform, string name, int material) in pieces)
					{
						// A graph's material is its slot's number, the same slot in every piece of it (1 up: 0 is "not known")
						Add(e, graph, mesh, transform, name, new[] { material + 1 });
					}
				}
			}
			finally
			{
				foreach (Mesh mesh in made)
				{
					// Prototypes and other meshes saved as assets are shared, never the build's to destroy
					if (mesh != null && !EditorUtility.IsPersistent(mesh))
					{
						Object.DestroyImmediate(mesh);
					}
				}
			}

			return e;
		}

		private static void AddParts(List<(Mesh, Matrix4x4, string, int)> pieces, string name, List<GeometryOutput.MeshPart> parts, HashSet<Mesh> made)
		{
			foreach (GeometryOutput.MeshPart part in parts)
			{
				if (part.Mesh == null || part.Level != 0)
				{
					continue;
				}

				made.Add(part.Mesh);
				pieces.Add((part.Mesh, Matrix4x4.identity, name, part.Material));
			}
		}

		/// A renderer's materials as keys, by submesh
		private static int[] MaterialKeys(Renderer renderer)
		{
			Material[] materials = renderer.sharedMaterials;
			int[] keys = new int[materials.Length];
			for (int i = 0; i < materials.Length; i++)
			{
				keys[i] = materials[i] != null ? materials[i].GetInstanceID() : 0;
			}

			return keys;
		}

		/// materialKeys: what each submesh is drawn with (the last for any beyond them); null when there is one mesh alone,
		/// whose submeshes are then told apart by number
		private static void Add(Extraction e, Object owner, Mesh mesh, Matrix4x4 m, string name = null, int[] materialKeys = null)
		{
			if (!mesh.isReadable)
			{
				e.Unreadable.Add(mesh.name);
				return;
			}

			int source = e.Set.AddSource(name ?? owner.name, mesh.name, m.determinant < 0);
			e.Owners.Add(owner);
			Vector3[] vertices = mesh.vertices;
			Double3[] world = new Double3[vertices.Length];
			for (int i = 0; i < vertices.Length; i++)
			{
				double x = vertices[i].x, y = vertices[i].y, z = vertices[i].z;
				world[i] = new Double3(
					m.m00 * x + m.m01 * y + m.m02 * z + m.m03,
					m.m10 * x + m.m11 * y + m.m12 * z + m.m13,
					m.m20 * x + m.m21 * y + m.m22 * z + m.m23);
			}

			Color32[] colours = mesh.colors32;
			bool coloured = colours.Length == vertices.Length;
			List<int> indices = new List<int>();
			for (int sub = 0; sub < mesh.subMeshCount; sub++)
			{
				if (mesh.GetTopology(sub) != MeshTopology.Triangles)
				{
					continue;
				}

				int material = materialKeys == null ? sub + 1 : materialKeys.Length == 0 ? 0 : materialKeys[Mathf.Min(sub, materialKeys.Length - 1)];
				mesh.GetIndices(indices, sub);
				for (int t = 0; t + 2 < indices.Count; t += 3)
				{
					int i0 = indices[t], i1 = indices[t + 1], i2 = indices[t + 2];
					int look = 0;
					if (material != 0)
					{
						// The three corners' colours whatever their order, with the material
						uint c0 = coloured ? Packed(colours[i0]) : uint.MaxValue, c1 = coloured ? Packed(colours[i1]) : uint.MaxValue, c2 = coloured ? Packed(colours[i2]) : uint.MaxValue;
						unchecked
						{
							look = (material * 31 + (int)(c0 ^ c1 ^ c2)) * 31 + (int)(c0 + c1 + c2);
						}

						if (look == 0)
						{
							look = 1;
						}
					}

					e.Set.Add(source, sub, t / 3, world[i0], world[i1], world[i2], look);
				}
			}
		}
	}
}
