#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using GeometryNodes;
using UnityEngine;
using UnityEngine.Rendering;

/// What one model costs to draw at each of its levels of detail, measured on its own (Majeric, 2026-11-29: "Can we
/// get a per model cost at each level? You can create a test scene"). In the scene Assets/Scenes/ModelCostBench.unity,
/// in play: each model's levels are drawn in turn as Copies instanced copies on a grid under one sun with shadows, the
/// same grid and view for every level of a model, and the frame is timed against an empty one. Written a line a level
/// to Snapshots/model-costs-FILTER.tsv as it goes, so a run cut short keeps what it had.
///
/// What is measured is chosen by the editor preference ModelCostBench.Filter: "woods" for the instance library's
/// models (the woods' trees and bushes), or a piece of a levels graph's path ("Trees/Levels", "Village Kit").
/// Run it with python tools/model-costs.py FILTER. Editor only: it finds its graphs through the asset database
public class ModelCostBench : MonoBehaviour
{
	/// Copies of a model drawn at once (two full instanced calls a part)
	private const int Copies = 2046;

	private const int Side = 46;

	/// Frames let pass before timing a level (the engine's timings run some frames behind), and frames timed
	private const int Warm = 10, Sample = 30;

	private class Entry
	{
		public string model, level;
		public long triangles;
		public int materials;
		public Bounds bounds;
		public readonly List<(Mesh mesh, int submesh, Material material, Matrix4x4 local)> parts = new List<(Mesh, int, Material, Matrix4x4)>();
	}

	private struct Timing
	{
		public double main, render, gpu, frame;
	}

	private readonly List<(Mesh mesh, int submesh, Material material, Matrix4x4[] first, Matrix4x4[] second)> drawing =
		new List<(Mesh, int, Material, Matrix4x4[], Matrix4x4[])>();
	private readonly Dictionary<Material, Material> instanced = new Dictionary<Material, Material>();
	private readonly FrameTiming[] timings = new FrameTiming[1];
	private Camera view;

	private IEnumerator Start()
	{
		QualitySettings.vSyncCount = 0;
		Application.targetFrameRate = -1;
		view = Camera.main;
		string filter = UnityEditor.EditorPrefs.GetString("ModelCostBench.Filter", "woods");
		string path = $"Snapshots/model-costs-{filter.Replace('/', '-').Replace(' ', '-')}.tsv";
		System.IO.Directory.CreateDirectory("Snapshots");
		List<Entry> entries = filter == "woods" ? FromLibrary() : FromGraphs(filter);
		StringBuilder sb = new StringBuilder();
		sb.AppendLine($"# {filter}: {entries.Count} levels, {Copies} copies each, ms for every 1,000 copies over an empty frame");
		sb.AppendLine("model\tlevel\ttriangles\tdraws a batch\tmaterials\tmain thread\trender thread\tgpu\tframe");
		System.IO.File.WriteAllText(path, sb.ToString());
		// (the first seconds of play are not the frame it settles to)
		for (int i = 0; i < 120; i++)
		{
			yield return null;
		}
		Timing empty = default;
		yield return Measure(null, t => empty = t);
		System.IO.File.AppendAllText(path, $"# empty frame at the start: main {empty.main:F2} render {empty.render:F2} gpu {empty.gpu:F2} frame {empty.frame:F2} ms\n");
		string placed = null;
		foreach (Entry entry in entries)
		{
			if (entry.model != placed)
			{
				// (one grid and one view for all of a model's levels, by its first: the near one; and the empty frame timed
				// again from that view, since it drifts over a run)
				placed = entry.model;
				Place(entry.bounds);
				yield return Measure(null, t => empty = t);
			}
			Timing taken = default;
			yield return Measure(entry, t => taken = t);
			double per = 1000.0 / Copies;
			System.IO.File.AppendAllText(path, string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\t{5:F3}\t{6:F3}\t{7:F3}\t{8:F3}\n", entry.model, entry.level,
				entry.triangles, entry.parts.Count, entry.materials, (taken.main - empty.main) * per, (taken.render - empty.render) * per, (taken.gpu - empty.gpu) * per,
				(taken.frame - empty.frame) * per));
		}
		Timing after = default;
		yield return Measure(null, t => after = t);
		System.IO.File.AppendAllText(path, $"# empty frame at the end: main {after.main:F2} render {after.render:F2} gpu {after.gpu:F2} frame {after.frame:F2} ms\nDONE\n");
	}

	private float spacing = 1;

	/// The grid's spacing and the camera, for a model this size: all the copies in view from above and behind
	private void Place(Bounds bounds)
	{
		spacing = Mathf.Max(0.5f, Mathf.Max(bounds.size.x, bounds.size.z) * 1.2f);
		float width = Side * spacing;
		view.transform.position = new Vector3(0, width * 0.55f + bounds.size.y, -width * 0.95f);
		view.transform.LookAt(new Vector3(0, bounds.size.y * 0.5f, 0));
		view.nearClipPlane = 0.3f;
		view.farClipPlane = width * 4 + 100;
	}

	private IEnumerator Measure(Entry entry, System.Action<Timing> done)
	{
		drawing.Clear();
		if (entry != null)
		{
			foreach ((Mesh mesh, int submesh, Material material, Matrix4x4 local) in entry.parts)
			{
				Matrix4x4[] first = new Matrix4x4[Copies / 2], second = new Matrix4x4[Copies / 2];
				for (int i = 0; i < Copies; i++)
				{
					Vector3 at = new Vector3((i % Side - Side * 0.5f) * spacing, 0, (i / Side - Side * 0.5f) * spacing);
					(i < Copies / 2 ? first : second)[i % (Copies / 2)] = Matrix4x4.Translate(at) * local;
				}
				drawing.Add((mesh, submesh, Instanced(material), first, second));
			}
		}
		for (int i = 0; i < Warm; i++)
		{
			yield return null;
		}
		Timing sum = default;
		int count = 0;
		for (int i = 0; i < Sample; i++)
		{
			yield return null;
			FrameTimingManager.CaptureFrameTimings();
			if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
			{
				sum.main += timings[0].cpuMainThreadFrameTime;
				sum.render += timings[0].cpuRenderThreadFrameTime;
				sum.gpu += timings[0].gpuFrameTime;
				sum.frame += Time.unscaledDeltaTime * 1000;
				count++;
			}
		}
		count = Mathf.Max(1, count);
		done(new Timing { main = sum.main / count, render = sum.render / count, gpu = sum.gpu / count, frame = sum.frame / count });
	}

	private void Update()
	{
		Bounds all = new Bounds(Vector3.zero, Vector3.one * (Side * spacing * 2 + 200));
		foreach ((Mesh mesh, int submesh, Material material, Matrix4x4[] first, Matrix4x4[] second) in drawing)
		{
			RenderParams rp = new RenderParams(material) { worldBounds = all, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
			Graphics.RenderMeshInstanced(rp, mesh, submesh, first);
			Graphics.RenderMeshInstanced(rp, mesh, submesh, second);
		}
	}

	private Material Instanced(Material material)
	{
		if (!material)
		{
			material = GeometryOutput.DefaultMaterial;
		}
		if (material.enableInstancing)
		{
			return material;
		}
		if (!instanced.TryGetValue(material, out Material copy))
		{
			copy = new Material(material) { enableInstancing = true };
			instanced[material] = copy;
		}
		return copy;
	}

	/// The instance library's models (the woods' trees and bushes among them): each one's near parts, and its far ones
	private static List<Entry> FromLibrary()
	{
		List<Entry> entries = new List<Entry>();
		string[] found = UnityEditor.AssetDatabase.FindAssets("t:InstancePrototypes");
		if (found.Length == 0)
		{
			return entries;
		}
		FairWeather.InstancePrototypes library = UnityEditor.AssetDatabase.LoadAssetAtPath<FairWeather.InstancePrototypes>(UnityEditor.AssetDatabase.GUIDToAssetPath(found[0]));
		foreach (FairWeather.InstancePrototypes.Prototype prototype in library.prototypes)
		{
			Entry near = null;
			foreach ((string level, List<FairWeather.InstancePrototypes.Part> parts) in new[] { ("near", prototype.near), ("far", prototype.far) })
			{
				Entry entry = new Entry { model = prototype.name, level = level };
				HashSet<Material> materials = new HashSet<Material>();
				foreach (FairWeather.InstancePrototypes.Part part in parts)
				{
					if (!part.mesh)
					{
						continue;
					}
					Add(entry, part.mesh, part.submesh, part.material, prototype.model);
					materials.Add(part.material);
				}
				entry.materials = materials.Count;
				if (entry.parts.Count == 0)
				{
					continue;
				}
				near ??= entry;
				entry.bounds = near.bounds;
				entries.Add(entry);
			}
		}
		return entries;
	}

	/// Every levels graph whose path holds the filter: its near, middle and far levels, each with what the graph draws at
	/// every distance, or the one model of a graph that came out without levels
	private static List<Entry> FromGraphs(string filter)
	{
		List<Entry> entries = new List<Entry>();
		foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:GeometryGraph", new[] { "Assets/GeometryNodes" }))
		{
			string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
			if (!path.Contains("/Levels/") || path.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0)
			{
				continue;
			}
			GeometryGraph graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(path);
			GraphResult result = graph ? graph.Evaluate(null) : null;
			if (result == null || !result.Ok)
			{
				Debug.LogWarning($"Model cost bench: {path} gave nothing");
				continue;
			}
			GeometryOutput output = GeometryOutput.From(result, realiseInstances: false);
			List<GeometryOutput.MeshPart> meshes = new List<GeometryOutput.MeshPart>(output.Meshes);
			foreach ((string _, List<GeometryOutput.MeshPart> parts) in output.Parts)
			{
				meshes.AddRange(parts);
			}
			foreach ((string _, List<GeometryOutput.MeshPart> parts, GeometryGraph _) in output.Objects)
			{
				meshes.AddRange(parts);
			}
			string name = path.Substring("Assets/GeometryNodes/".Length).Replace("/Levels/", "/").Replace(".asset", "");
			Entry near = null;
			bool levels = false;
			for (int level = 0; level < 3; level++)
			{
				Entry entry = new Entry { model = name, level = GeometryOutput.LevelNames[level].ToLowerInvariant() };
				HashSet<int> materials = new HashSet<int>();
				bool own = false;
				foreach (GeometryOutput.MeshPart part in meshes)
				{
					if (part.Mesh && (!part.Lod.Has || part.Level == level))
					{
						Add(entry, part.Mesh, 0, null, Matrix4x4.identity);
						materials.Add(part.Material);
						own |= part.Lod.Has;
					}
				}
				foreach (GeometryOutput.Instance copy in output.Instances)
				{
					Mesh mesh = !copy.Lod.Has ? copy.Mesh : level == 0 ? copy.Mesh : level == 1 ? copy.Middle : copy.Far;
					if (mesh)
					{
						Add(entry, mesh, 0, null, copy.Transform);
						materials.Add(copy.Material);
						own |= copy.Lod.Has;
					}
				}
				entry.materials = materials.Count;
				// (a level with nothing of its own is not a level: only what is drawn at every distance came through)
				if (entry.parts.Count == 0 || (level > 0 && !own))
				{
					continue;
				}
				levels |= own;
				if (!own)
				{
					entry.level = "whole";
				}
				near ??= entry;
				entry.bounds = near.bounds;
				entries.Add(entry);
			}
			if (!levels && near == null)
			{
				Debug.LogWarning($"Model cost bench: {path} has no meshes");
			}
		}
		return entries;
	}

	private static void Add(Entry entry, Mesh mesh, int submesh, Material material, Matrix4x4 local)
	{
		entry.parts.Add((mesh, submesh, material, local));
		entry.triangles += mesh.GetIndexCount(submesh) / 3;
		Bounds bounds = GeometryUtility.CalculateBounds(new[] { mesh.bounds.min, mesh.bounds.max }, local);
		if (entry.parts.Count == 1)
		{
			entry.bounds = bounds;
		}
		else
		{
			entry.bounds.Encapsulate(bounds);
		}
	}
}
#endif
