using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GeometryNodes.Editor
{
	/// Saves graph bakes with the objects they belong to (Majeric, 2026-09-30): a renderer in a prefab bakes into the
	/// prefab, one loose in a scene into the scene; their meshes go in a ".Baked" folder beside the prefab or scene.
	/// The developer bakes from the renderer's inspector or the graph editor; anything left stale is baked by the
	/// build. Bake folders are kept out of git: each mesh's asset id is worked out from its owner and its place, so a
	/// re-bake gives it the same id and the prefab finds it again; the editor re-bakes missing folders when it loads.
	[InitializeOnLoad]
	public static class GeometryBaking
	{
		public const string Suffix = ".Baked";
		/// What has been baked where (committed, unlike the bakes), so missing folders can be re-made
		public const string ManifestPath = "Assets/GeometryNodes/Bakes.txt";
		/// The renderers' default material as an asset: the one GeometryOutput makes is in memory only, and a saved
		/// prefab can't keep a reference to it (Majeric's magenta ship, 2026-10-01)
		public const string DefaultMaterialPath = "Assets/GeometryNodes/Geometry Nodes Default.mat";
		/// After a renderer is baked (by any route), before its prefab or scene is saved: for wiring game code to what
		/// the bake made (GeometryShipBuilder re-wires the ship's door, ladder and stations)
		public static event System.Action<GeometryGraphRenderer> AfterBake;

		static GeometryBaking()
		{
			GeometryGraphRenderer.IsStale = r => r.savedFrom != Key(r);
			EditorApplication.delayCall += RebakeMissing;
		}

		/// What a renderer's bake depends on: the graph and every group inside it, the inputs baked in, which stay
		/// Live, and how it's built (materials, colliders)
		public static string Key(GeometryGraphRenderer r)
		{
			if (r.graph == null)
			{
				return "";
			}
			var key = new System.Text.StringBuilder();
			key.Append(Fingerprint(r.graph, new HashSet<GeometryGraph>())).Append('|').Append(r.BakeKey()).Append('|').Append(string.Join(",", r.LiveInputs()));
			key.Append('|').Append(r.colliders).Append(r.realiseInstances);
			// Only when instancing, so bakes that never instance keep their keys
			if (r.gpuInstancing)
			{
				key.Append("|copies ").Append(r.copiesAsObjects);
			}
			foreach (var m in r.materials)
			{
				key.Append('|').Append(m ? AssetDatabase.GetAssetPath(m) + m.name : "-");
			}
			return Hash(key.ToString());
		}

		private static readonly Dictionary<GeometryGraph, (string Version, string Print)> Prints = new();

		/// A graph's content, the graphs inside it included (GroupResultCache's key)
		public static string GraphPrint(GeometryGraph graph) => graph == null ? "null" : Fingerprint(graph, new HashSet<GeometryGraph>());

		/// A graph's content, groups inside it included (object references by asset path, not session ids)
		private static string Fingerprint(GeometryGraph graph, HashSet<GeometryGraph> seen)
		{
			if (!seen.Add(graph))
			{
				return "loop";
			}
			var inner = graph.nodes.SelectMany(n => n.defaults).Select(d => d.obj).OfType<GeometryGraph>().Where(g => g != graph).Distinct().ToList();
			var version = EditorUtility.GetDirtyCount(graph) + ":" + string.Join(",", inner.Select(g => g.GetInstanceID() + "." + EditorUtility.GetDirtyCount(g)));
			if (Prints.TryGetValue(graph, out var cached) && cached.Version == version && inner.Count == 0)
			{
				return cached.Print;
			}
			var json = Regex.Replace(JsonUtility.ToJson(graph), "\"instanceID\":-?\\d+", "");
			var text = new System.Text.StringBuilder(json);
			foreach (var d in graph.nodes.SelectMany(n => n.defaults))
			{
				if (d.obj == null)
				{
					continue;
				}
				text.Append('|').Append(d.obj is GeometryGraph g && g != graph ? Fingerprint(g, seen) : d.obj.GetType().Name + ":" + AssetDatabase.GetAssetPath(d.obj) + ":" + d.obj.name);
			}

			var print = Hash(text.ToString());
			Prints[graph] = (version, print);
			return print;
		}

		private static string Hash(string text)
		{
			using var md5 = System.Security.Cryptography.MD5.Create();
			return string.Concat(md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
		}

		/// Whether a renderer's saved bake is missing or out of date
		public static bool NeedsBake(GeometryGraphRenderer r) => r.graph != null && (!r.HasSavedBake || r.savedFrom != Key(r));

		/// Bakes a renderer wherever it lives: into its prefab (an instance bakes its prefab), the prefab being edited,
		/// or its scene
		public static void Bake(GeometryGraphRenderer r)
		{
			var stage = PrefabStageUtility.GetCurrentPrefabStage();
			if (stage != null && stage.IsPartOfPrefabContents(r.gameObject))
			{
				BakeHere(r, FolderFor(stage.assetPath), AssetDatabase.AssetPathToGUID(stage.assetPath), stage.prefabContentsRoot.transform);
				EditorSceneManager.MarkSceneDirty(stage.scene);
				Record(stage.assetPath);
				return;
			}

			if (PrefabUtility.IsPartOfPrefabInstance(r))
			{
				var path = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(PrefabUtility.GetNearestPrefabInstanceRoot(r)));
				BakePrefab(path);
				return;
			}

			if (EditorUtility.IsPersistent(r))
			{
				BakePrefab(AssetDatabase.GetAssetPath(r));
				return;
			}

			var scene = r.gameObject.scene;
			if (string.IsNullOrEmpty(scene.path))
			{
				Debug.LogWarning("Save the scene before baking into it", r);
				return;
			}

			BakeHere(r, FolderFor(scene.path), AssetDatabase.AssetPathToGUID(scene.path), null);
			EditorSceneManager.MarkSceneDirty(scene);
			Record(scene.path);
		}

		/// Bakes a renderer in a prefab's contents being built by code (the caller saves the prefab)
		public static void BakeInContents(GeometryGraphRenderer r, string prefabPath, Transform root)
		{
			BakeHere(r, FolderFor(prefabPath), AssetDatabase.AssetPathToGUID(prefabPath), root);
			Record(prefabPath);
		}

		/// Bakes every renderer in a prefab asset into it
		public static int BakePrefab(string path, bool onlyStale = false)
		{
			var contents = PrefabUtility.LoadPrefabContents(path);
			try
			{
				var count = 0;
				foreach (var r in contents.GetComponentsInChildren<GeometryGraphRenderer>(true))
				{
					if (r.graph == null || onlyStale && !NeedsBake(r))
					{
						continue;
					}
					BakeHere(r, FolderFor(path), AssetDatabase.AssetPathToGUID(path), contents.transform);
					count++;
				}

				if (count > 0)
				{
					PrefabUtility.SaveAsPrefabAsset(contents, path);
					Record(path);
				}

				return count;
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(contents);
			}
		}

		/// Bakes everything that uses a graph: prefabs, and loose renderers in the open scenes (the graph editor's
		/// Bake button)
		public static int BakeGraph(GeometryGraph graph)
		{
			var count = 0;
			foreach (var path in PrefabsWithRenderers())
			{
				var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
				if (prefab.GetComponentsInChildren<GeometryGraphRenderer>(true).Any(r => Uses(r.graph, graph)))
				{
					count += BakePrefab(path);
				}
			}

			foreach (var r in LooseRenderers())
			{
				if (!Uses(r.graph, graph))
				{
					continue;
				}
				Bake(r);
				count++;
			}

			return count;
		}

		/// Bakes whatever is missing or stale: every prefab, and the loose renderers of the given scenes (the build)
		public static int BakeStale(IEnumerable<string> scenes)
		{
			var count = 0;
			foreach (var path in PrefabsWithRenderers())
			{
				var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
				if (prefab.GetComponentsInChildren<GeometryGraphRenderer>(true).Any(NeedsBake))
				{
					count += BakePrefab(path, onlyStale: true);
				}
			}

			foreach (var scenePath in scenes)
			{
				var scene = SceneManager.GetSceneByPath(scenePath);
				var opened = !scene.isLoaded;
				if (opened)
				{
					scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
				}
				var stale = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GeometryGraphRenderer>(true))
					.Where(r => !PrefabUtility.IsPartOfPrefabInstance(r) && NeedsBake(r)).ToList();
				foreach (var r in stale)
				{
					Bake(r);
				}
				if (stale.Count > 0)
				{
					EditorSceneManager.SaveScene(scene);
				}
				if (opened)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
				count += stale.Count;
			}

			return count;
		}

		/// Re-bakes owners whose bake folder has gone (a fresh clone: the folders aren't in git)
		private static void RebakeMissing()
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(ManifestPath))
			{
				return;
			}
			foreach (var owner in File.ReadAllLines(ManifestPath).Where(l => l.Trim().Length > 0))
			{
				if (!File.Exists(owner) || AssetDatabase.IsValidFolder(FolderFor(owner)))
				{
					continue;
				}
				Debug.Log($"Geometry Nodes: re-baking {owner} (its {Suffix} folder is missing)");
				if (owner.EndsWith(".prefab"))
				{
					BakePrefab(owner);
				}
				else
				{
					BakeStale(new[] { owner });
				}
			}
		}

		/// Drops an owner from the manifest (tests clean up with it)
		public static void Forget(string owner)
		{
			if (!File.Exists(ManifestPath))
			{
				return;
			}
			var lines = File.ReadAllLines(ManifestPath).Where(l => l != owner).ToList();
			if (lines.Count == 0)
			{
				AssetDatabase.DeleteAsset(ManifestPath);
			}
			else
			{
				File.WriteAllLines(ManifestPath, lines);
				AssetDatabase.ImportAsset(ManifestPath);
			}
		}

		public static string FolderFor(string ownerPath) => Path.ChangeExtension(ownerPath, null) + Suffix;

		private static void Record(string owner)
		{
			var lines = File.Exists(ManifestPath) ? File.ReadAllLines(ManifestPath).ToList() : new List<string>();
			if (lines.Contains(owner))
			{
				return;
			}
			lines.Add(owner);
			lines.Sort(System.StringComparer.Ordinal);
			File.WriteAllLines(ManifestPath, lines);
			AssetDatabase.ImportAsset(ManifestPath);
		}

		private static bool Uses(GeometryGraph graph, GeometryGraph target, int depth = 0)
		{
			if (graph == null || depth > 16)
			{
				return false;
			}
			if (graph == target)
			{
				return true;
			}
			return graph.nodes.SelectMany(n => n.defaults).Select(d => d.obj).OfType<GeometryGraph>().Any(g => g != graph && Uses(g, target, depth + 1));
		}

		private static IEnumerable<string> PrefabsWithRenderers() => AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
			.Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p)?.GetComponentInChildren<GeometryGraphRenderer>(true) != null).ToList();

		private static IEnumerable<GeometryGraphRenderer> LooseRenderers()
		{
			for (var i = 0; i < SceneManager.sceneCount; i++)
			{
				var scene = SceneManager.GetSceneAt(i);
				if (!scene.isLoaded)
				{
					continue;
				}
				foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GeometryGraphRenderer>(true)))
				{
					if (!PrefabUtility.IsPartOfPrefabInstance(r))
					{
						yield return r;
					}
				}
			}
		}

		/// Bakes one renderer where it stands and saves its meshes under folder; ownerGuid and the renderer's place
		/// (relative to root) name each mesh's asset id
		private static void BakeHere(GeometryGraphRenderer r, string folder, string ownerGuid, Transform root)
		{
			r.Clear();
			if (r.savedBake)
			{
				Object.DestroyImmediate(r.savedBake.gameObject);
			}
			r.savedPieces.Clear();
			var live = r.LiveInputs();
			Physics.SyncTransforms();
			var baked = GraphBaker.Bake(r.graph, r.ParameterValues(), r.transform.localToWorldMatrix, true, live);
			foreach (var p in baked.Problems)
			{
				Debug.LogWarning($"Bake of {r.name}: {p}", r);
			}
			foreach (var e in baked.Errors)
			{
				Debug.LogError($"Bake of {r.name}: {e}", r);
			}
			var holder = new GameObject("Baked " + r.graph.name);
			holder.transform.SetParent(r.transform, false);
			holder.layer = r.gameObject.layer;
			var pieces = new Dictionary<int, Transform>();
			r.BuildBake(holder.transform, baked, GeometryOutput.From(new GraphResult { Geometry = baked.Static }, r.realiseInstances), pieces);
			r.savedInstances = r.LiveBatches ?? new List<InstancedBatch>();
			var place = PathOf(r.transform, root);
			SaveMeshes(holder.transform, folder + (place.Length > 0 ? "/" + Safe(place) : ""), ownerGuid + "/" + place, r.savedInstances);
			r.savedBake = holder.transform;
			r.savedPieces = pieces.Select(kv => new GeometryGraphRenderer.SavedPiece { id = kv.Key, transform = kv.Value }).ToList();
			r.savedLive = live.ToList();
			r.savedFrom = Key(r);
			AfterBake?.Invoke(r);
			EditorUtility.SetDirty(r);
			r.Refresh();
		}

		/// Saves every mesh under holder as an asset in folder, replacing what was there, with ids worked out from
		/// ownerKey and each mesh's place, so a re-bake (or a fresh clone's first bake) keeps them
		private static void SaveMeshes(Transform holder, string folder, string ownerKey, List<InstancedBatch> batches)
		{
			EnsureFolder(folder);
			var saved = new Dictionary<Mesh, Mesh>();
			var used = new HashSet<string>();
			// Each saved mesh's content hash, so an unchanged mesh keeps its asset (no write, no import): a landscape
			// re-bake is thousands of meshes, mostly the same as last time (Majeric, 2026-10-02)
			var hashFile = folder + "/" + MeshHashes;
			var hashes = ReadHashes(hashFile);
			var newHashes = new Dictionary<string, string>();
			Mesh Save(Mesh mesh, Transform at, string named = null)
			{
				// Looked up before the null check: a mesh already saved reads as null (see below) but is still found
				if (ReferenceEquals(mesh, null))
				{
					return null;
				}
				if (saved.TryGetValue(mesh, out var done))
				{
					return done;
				}
				if (mesh == null)
				{
					return null;
				}
				var name = named ?? Safe(PathOf(at, holder));
				var unique = name;
				for (var n = 2; !used.Add(unique); n++)
				{
					unique = name + " " + n;
				}
				var file = folder + "/" + unique + ".asset";
				mesh.name = unique;
				var hash = MeshHash(mesh);
				newHashes[unique] = hash;
				if (hashes.TryGetValue(unique, out var had) && had == hash)
				{
					var kept = AssetDatabase.LoadAssetAtPath<Mesh>(file);
					if (kept != null)
					{
						// The in-memory mesh is left for the scene to unload: something may still point at it
						MeshesKept++;
						return saved[mesh] = kept;
					}
				}

				// A re-bake replaces the asset rather than copying into it: a mesh copied over another with
				// EditorUtility.CopySerialized drew garbled (a greenhouse as a twisted trunk) though its data read back
				// right. Its id is worked out the same way each time, so what refers to it still finds it.
				if (AssetDatabase.LoadAssetAtPath<Mesh>(file) != null)
				{
					AssetDatabase.DeleteAsset(file);
				}
				AssetDatabase.CreateAsset(mesh, file);
				SetGuid(file, Hash(ownerKey + "/" + unique));
				MeshesWritten++;
				return saved[mesh] = AssetDatabase.LoadAssetAtPath<Mesh>(file);
			}

			// Every mesh is read before any is saved: giving a saved mesh its id re-imports it, which unloads the
			// in-memory mesh, so a second filter, batch or collider sharing it would read null afterwards (Barn 2 of
			// three baked with no mesh, now and then)
			var filters = holder.GetComponentsInChildren<MeshFilter>(true);
			var filterMeshes = filters.Select(f => f.sharedMesh).ToArray();
			var colliders = holder.GetComponentsInChildren<MeshCollider>(true);
			var colliderMeshes = colliders.Select(c => c.sharedMesh).ToArray();
			var batchMeshes = batches.Select(b => (b.mesh, b.middle, b.far)).ToArray();
			for (var i = 0; i < filters.Length; i++)
			{
				filters[i].sharedMesh = Save(filterMeshes[i], filters[i].transform);
			}
			// The GPU-instanced copies' meshes, every level of those with levels of detail
			for (var k = 0; k < batches.Count; k++)
			{
				batches[k].mesh = Save(batchMeshes[k].mesh, null, "Instanced " + k);
				batches[k].middle = Save(batchMeshes[k].middle, null, "Instanced " + k + " Middle");
				batches[k].far = Save(batchMeshes[k].far, null, "Instanced " + k + " Far");
			}
			for (var i = 0; i < colliders.Length; i++)
			{
				var collider = colliders[i];
				collider.sharedMesh = Save(colliderMeshes[i], collider.transform);
				// The saved mesh belongs to the asset now, not to the collider
				var owner = collider.GetComponent<GeneratedColliderMesh>();
				if (owner)
				{
					owner.Mesh = null;
					Object.DestroyImmediate(owner);
				}
			}

			// Materials must be assets too: the default becomes the shared default asset, anything else made in
			// memory is saved beside the meshes
			var materials = new Dictionary<Material, Material>();
			Material Keep(Material m)
			{
				if (m == null || EditorUtility.IsPersistent(m))
				{
					return m;
				}
				if (materials.TryGetValue(m, out var done))
				{
					return done;
				}
				if (m == GeometryOutput.DefaultMaterial)
				{
					return materials[m] = DefaultMaterialAsset();
				}
				var file = folder + "/" + Safe(m.name) + ".mat";
				var existing = AssetDatabase.LoadAssetAtPath<Material>(file);
				if (existing != null)
				{
					EditorUtility.CopySerialized(m, existing);
					return materials[m] = existing;
				}

				var copy = new Material(m);
				AssetDatabase.CreateAsset(copy, file);
				SetGuid(file, Hash(ownerKey + "/material/" + m.name));
				used.Add(Path.GetFileNameWithoutExtension(file));
				return materials[m] = AssetDatabase.LoadAssetAtPath<Material>(file);
			}

			foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
			{
				renderer.sharedMaterials = renderer.sharedMaterials.Select(Keep).ToArray();
			}

			// Meshes (and materials) a re-bake no longer makes
			foreach (var file in Directory.GetFiles(folder, "*.asset").Concat(Directory.GetFiles(folder, "*.mat")))
			{
				var asset = file.Replace('\\', '/');
				if (!used.Contains(Path.GetFileNameWithoutExtension(asset)))
				{
					AssetDatabase.DeleteAsset(asset);
				}
			}

			File.WriteAllLines(hashFile, newHashes.Select(kv => kv.Value + " " + kv.Key));
			AssetDatabase.SaveAssets();
		}

		/// How many baked meshes SaveMeshes wrote, and how many it kept as they were (their content unchanged)
		public static int MeshesWritten, MeshesKept;

		/// The bake folder's record of its meshes' content (not an asset type Unity imports)
		private const string MeshHashes = "Mesh Hashes.hashes";

		private static Dictionary<string, string> ReadHashes(string file)
		{
			var hashes = new Dictionary<string, string>();
			if (!File.Exists(file))
			{
				return hashes;
			}
			foreach (var line in File.ReadAllLines(file))
			{
				var space = line.IndexOf(' ');
				if (space > 0)
				{
					hashes[line.Substring(space + 1)] = line.Substring(0, space);
				}
			}

			return hashes;
		}

		/// A mesh's content: its vertices, normals, colours, uvs and every submesh's indices
		private static string MeshHash(Mesh mesh)
		{
			using var md5 = System.Security.Cryptography.MD5.Create();
			using var stream = new MemoryStream();
			using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
			{
				void Vectors(List<Vector3> list)
				{
					w.Write(list.Count);
					foreach (var v in list)
					{
						w.Write(v.x);
						w.Write(v.y);
						w.Write(v.z);
					}
				}

				var v3 = new List<Vector3>();
				mesh.GetVertices(v3);
				Vectors(v3);
				mesh.GetNormals(v3);
				Vectors(v3);
				var colours = new List<Color32>();
				mesh.GetColors(colours);
				w.Write(colours.Count);
				foreach (var c in colours)
				{
					w.Write(c.r);
					w.Write(c.g);
					w.Write(c.b);
					w.Write(c.a);
				}

				var uv = new List<Vector2>();
				mesh.GetUVs(0, uv);
				w.Write(uv.Count);
				foreach (var u in uv)
				{
					w.Write(u.x);
					w.Write(u.y);
				}

				// The extra channels graphs fill from "uv1"-"uv3" (only when there, so other meshes hash as before)
				var extra = new List<Vector4>();
				for (var k = 1; k <= GeometryOutput.ExtraUvChannels; k++)
				{
					if (!mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0 + k))
					{
						continue;
					}
					mesh.GetUVs(k, extra);
					w.Write(k);
					foreach (var u in extra)
					{
						w.Write(u.x);
						w.Write(u.y);
						w.Write(u.z);
						w.Write(u.w);
					}
				}

				w.Write((int)mesh.indexFormat);
				w.Write(mesh.subMeshCount);
				var indices = new List<int>();
				for (var s = 0; s < mesh.subMeshCount; s++)
				{
					mesh.GetIndices(indices, s);
					w.Write((int)mesh.GetTopology(s));
					w.Write(indices.Count);
					foreach (var i in indices)
					{
						w.Write(i);
					}
				}
			}

			return string.Concat(md5.ComputeHash(stream.ToArray()).Select(b => b.ToString("x2")));
		}

		/// The shared default material asset (made once, from GeometryOutput's default)
		public static Material DefaultMaterialAsset()
		{
			var asset = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
			if (asset != null)
			{
				return asset;
			}
			AssetDatabase.CreateAsset(new Material(GeometryOutput.DefaultMaterial) { name = "Geometry Nodes Default" }, DefaultMaterialPath);
			return AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
		}

		/// Gives a new asset the id worked out for it (Unity reads the id from the .meta when it re-imports)
		private static void SetGuid(string file, string guid)
		{
			var meta = file + ".meta";
			var text = File.ReadAllText(meta);
			var changed = Regex.Replace(text, "guid: [0-9a-f]{32}", "guid: " + guid);
			if (changed == text)
			{
				return;
			}
			File.WriteAllText(meta, changed);
			AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceUpdate);
		}

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}
			var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
			if (!string.IsNullOrEmpty(parent))
			{
				EnsureFolder(parent);
			}
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}

		/// A transform's place under root (names and sibling numbers, so twins don't clash)
		private static string PathOf(Transform t, Transform root)
		{
			var steps = new List<string>();
			for (var at = t; at != null && at != root; at = at.parent)
			{
				steps.Add(at.name + (at.parent != null ? "~" + at.GetSiblingIndex() : ""));
			}
			steps.Reverse();
			return string.Join("/", steps);
		}

		private static string Safe(string text) => Regex.Replace(text, "[\\\\/:*?\"<>|]", "_");
	}

	/// The build bakes whatever the developer left stale, so nothing ships out of date
	public class GeometryBakeBuildStep : IPreprocessBuildWithReport
	{
		public int callbackOrder => 0;

		public void OnPreprocessBuild(BuildReport report)
		{
			var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path);
			var count = GeometryBaking.BakeStale(scenes);
			if (count > 0)
			{
				Debug.Log($"Geometry Nodes: baked {count} stale renderers for the build");
			}
		}
	}
}
