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
			/// A graph some of whose geometry has levels of detail: its middle and far levels are other meshes, to be read too
			public bool HasLevels;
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
		/// A build of more than maxTriangles (a whole landscape, say) is counted and left out: see Extraction.TooLarge.
		/// level picks the level of detail: 0 the nearest, 1 the middle, 2 the far; what has no levels is in every one
		public static Extraction FromGraph(GeometryGraph graph, long maxTriangles = long.MaxValue, int level = 0)
		{
			Extraction e = new Extraction { Title = graph.name, AtOrigin = true };
			GeometryOutput output = graph.Build(new Dictionary<string, object>());
			HashSet<Mesh> made = new HashSet<Mesh>();
			List<(Mesh Mesh, Matrix4x4 Transform, string Name, int Material)> pieces = new List<(Mesh, Matrix4x4, string, int)>();
			try
			{
				e.HasLevels = AddParts(pieces, graph.name, output.Meshes, made, level);
				foreach ((string name, List<GeometryOutput.MeshPart> meshes) in output.Parts)
				{
					e.HasLevels |= AddParts(pieces, graph.name + "/" + name, meshes, made, level);
				}

				foreach ((string name, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects)
				{
					e.HasLevels |= AddParts(pieces, graph.name + "/" + name, meshes, made, level);
				}

				foreach (GeometryOutput.Instance instance in output.Instances)
				{
					foreach (Mesh every in new[] { instance.Mesh, instance.Middle, instance.Far })
					{
						if (every != null)
						{
							made.Add(every);
						}
					}

					// A copy with levels is drawn at one of them; one without is its only mesh at every distance
					bool levelled = instance.Middle != null || instance.Far != null;
					e.HasLevels |= levelled;
					Mesh shown = !levelled || level == 0 ? instance.Mesh : level == 1 ? instance.Middle : instance.Far;
					if (shown == null)
					{
						continue;
					}

					pieces.Add((shown, instance.Transform, $"{graph.name}/{instance.Placement ?? shown.name} {instance.Copy}", instance.Material));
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

		/// Adds the parts of one level; returns whether any of them has levels
		private static bool AddParts(List<(Mesh, Matrix4x4, string, int)> pieces, string name, List<GeometryOutput.MeshPart> parts, HashSet<Mesh> made, int level)
		{
			bool levels = false;
			foreach (GeometryOutput.MeshPart part in parts)
			{
				levels |= part.Lod.Has;
				// Geometry without levels (Lod.Has false) is drawn at every distance, so it is in every level
				if (part.Mesh == null || part.Level != (part.Lod.Has ? level : 0))
				{
					continue;
				}

				made.Add(part.Mesh);
				pieces.Add((part.Mesh, Matrix4x4.identity, name, part.Material));
			}

			return levels;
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
					e.Set.Add(source, sub, t / 3, world[i0], world[i1], world[i2], material, coloured ? Packed(colours[i0]) : uint.MaxValue,
						coloured ? Packed(colours[i1]) : uint.MaxValue, coloured ? Packed(colours[i2]) : uint.MaxValue);
				}
			}
		}
	}
}
