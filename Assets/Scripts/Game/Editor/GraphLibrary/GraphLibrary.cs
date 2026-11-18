using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

/// The graph library's renders (Majeric, 2026-11-06: "a library of all the graph-based models we have"): each graph listed in
/// Temp/graph-library/job.txt built with its defaults and drawn in a preview scene, so the open scene is never touched, from
/// one three-quarter view framed on its bounds, under one sun on a neutral ground, in the Landscape scene's materials. Thumbnails are written as JPEG (no WebP
/// encoder here), and a line of numbers a graph to records.jsonl. A few graphs a frame, stopping if play starts.
/// tools/graph-library.py drives it, groups the variants, sorts them into categories and writes the journal's page;
/// Tools &gt; Geometry Nodes &gt; Graph Library runs that driver
public static class GraphLibrary
{
	private const string Folder = "Temp/graph-library";
	private const string JobPath = Folder + "/job.txt";
	private const string RecordsPath = Folder + "/records.jsonl";
	private const string ProgressPath = Folder + "/progress.txt";

	/// Drawn at twice the thumbnail's size, then averaged down, for clean edges without anti-aliasing
	private const int RenderSize = 512;
	private const int ThumbSize = 256;

	/// The thumbnails' size for the next Start (pixels; the render is twice it): larger for a look at one graph's variants
	public static int ThumbPixels = ThumbSize;
	private const int JpegQuality = 80;
	/// How long a frame may spend rendering before handing the editor back (seconds)
	private const double FrameBudget = 0.3;
	private const float FieldOfView = 30;

	private static readonly Color Sky = new Color(0.63f, 0.69f, 0.76f);
	private static readonly Color GroundColour = new Color(0.56f, 0.56f, 0.53f);
	/// Where the camera looks from: three-quarters, from the front left and above (the library's view; set another for a look at
	/// one graph, then back)
	public static readonly Vector3 LibraryView = new Vector3(-1f, 0.8f, -1f).normalized;

	public static Vector3 ViewFrom = LibraryView;

	private static List<(string Graph, string Thumb, string Mesh, string Given)> jobs;
	private static int next;
	private static PreviewRenderUtility rig;
	private static Mesh ground;
	private static Material[] materials;

	[MenuItem("Tools/Geometry Nodes/Graph Library")]
	private static void Menu()
	{
		string root = Directory.GetParent(Application.dataPath)!.FullName;
		Directory.CreateDirectory(Path.Combine(root, Folder));
		string log = Path.Combine(root, Folder, "driver.log");
		ProcessStartInfo start = new ProcessStartInfo("cmd.exe", $"/c python tools/graph-library.py > \"{log}\" 2>&1")
		{
			WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true
		};
		Process.Start(start);
		Debug.Log($"Graph library: rendering changed graphs and rebuilding docs/journal/graph-library.html in the background. Progress in {log}");
	}

	/// Called by the driver: renders the graphs the job file lists, a few each frame
	public static string Start()
	{
		// Each line: the graph, its thumbnail (empty: none wanted) and, optionally, where its mesh goes for the page's 3D viewer
		// and inputs to build it with other than its defaults ("Name=number; Name=number")
		jobs = new List<(string, string, string, string)>();
		foreach (string line in File.ReadAllLines(JobPath))
		{
			string[] parts = line.Split('\t');
			if (parts.Length >= 2)
			{
				jobs.Add((parts[0], parts[1], parts.Length > 2 ? parts[2] : "", parts.Length > 3 ? parts[3] : ""));
			}
		}

		next = 0;
		File.WriteAllText(RecordsPath, "");
		File.WriteAllText(ProgressPath, $"0/{jobs.Count}");
		EditorApplication.update -= Step;
		EditorApplication.update += Step;
		return $"queued {jobs.Count}";
	}

	/// A saved mesh's picture, drawn as a graph's is, each submesh in the material of its number (0 structure, 1 plants,
	/// 2 earth): for a model baked from Ada3D (Ada3DBake) beside the graph it copies. Set ThumbPixels and ViewFrom first
	public static string Picture(string meshPath, string thumb)
	{
		Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
		if (mesh == null)
		{
			return $"no mesh at {meshPath}";
		}

		Render(new List<(Mesh, Matrix4x4, int)> { (mesh, Matrix4x4.identity, -1) }, mesh.bounds, thumb);
		rig?.Cleanup();
		rig = null;
		if (ground != null)
		{
			Object.DestroyImmediate(ground);
		}

		return thumb;
	}

	private static void Step()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			Finish($"stopped for play at {next}/{jobs.Count}");
			return;
		}

		Stopwatch frame = Stopwatch.StartNew();
		StringBuilder records = new StringBuilder();
		while (next < jobs.Count && frame.Elapsed.TotalSeconds < FrameBudget)
		{
			(string graph, string thumb, string mesh, string set) = jobs[next++];
			records.Append(RenderOne(graph, thumb, mesh, set)).Append('\n');
		}

		File.AppendAllText(RecordsPath, records.ToString());
		File.WriteAllText(ProgressPath, $"{next}/{jobs.Count}");
		if (next >= jobs.Count)
		{
			Finish($"done {jobs.Count}");
		}
	}

	private static void Finish(string state)
	{
		EditorApplication.update -= Step;
		rig?.Cleanup();
		rig = null;
		if (ground != null)
		{
			Object.DestroyImmediate(ground);
		}

		File.WriteAllText(ProgressPath, state);
	}

	private static string RenderOne(string path, string thumb, string meshPath, string set = "")
	{
		Stopwatch watch = Stopwatch.StartNew();
		List<Mesh> made = new List<Mesh>();
		string given = "";
		try
		{
			GeometryGraph graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(path);
			if (graph == null)
			{
				throw new FileNotFoundException("no graph at " + path);
			}

			Dictionary<string, object> inputs = Inputs(graph, out given);
			foreach (string pair in set.Split(';'))
			{
				string[] named = pair.Split('=');
				if (named.Length == 2)
				{
					inputs[named[0].Trim()] = float.Parse(named[1].Trim(), CultureInfo.InvariantCulture);
					given += (given.Length > 0 ? ", " : "") + pair.Trim();
				}
			}

			GeometryOutput output = graph.Build(inputs);
			List<(Mesh Mesh, Matrix4x4 Matrix, int Material)> draws = new List<(Mesh, Matrix4x4, int)>();
			void AddParts(List<GeometryOutput.MeshPart> parts)
			{
				foreach (GeometryOutput.MeshPart part in parts)
				{
					if (part.Mesh != null && part.Level == 0)
					{
						draws.Add((part.Mesh, Matrix4x4.identity, part.Material));
					}
				}
			}

			AddParts(output.Meshes);
			foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
			{
				AddParts(meshes);
			}

			foreach ((string _, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects)
			{
				AddParts(meshes);
			}

			foreach (GeometryOutput.Instance instance in output.Instances)
			{
				if (instance.Mesh != null)
				{
					draws.Add((instance.Mesh, instance.Transform, instance.Material));
				}
			}

			HashSet<Mesh> seen = new HashSet<Mesh>();
			long triangles = 0;
			bool any = false;
			Bounds bounds = default;
			foreach ((Mesh mesh, Matrix4x4 matrix, int _) in draws)
			{
				if (seen.Add(mesh) && !AssetDatabase.Contains(mesh))
				{
					made.Add(mesh);
				}

				for (int sub = 0; sub < mesh.subMeshCount; sub++)
				{
					triangles += mesh.GetIndexCount(sub) / 3;
				}

				Bounds b = Transform(mesh.bounds, matrix);
				if (any)
				{
					bounds.Encapsulate(b);
				}
				else
				{
					bounds = b;
					any = true;
				}
			}

			if (any && triangles > 0 && !string.IsNullOrEmpty(thumb))
			{
				Render(draws, bounds, thumb);
			}

			bool exported = any && triangles > 0 && !string.IsNullOrEmpty(meshPath) && Export(draws, meshPath);
			string counts = $"\"triangles\": {triangles}, \"parts\": {output.Parts.Count}, \"objects\": {output.Objects.Count}, \"instances\": {output.Instances.Count}, " +
			                $"\"mesh\": {(exported ? "true" : "false")}";
			string size = any ? $"[{Number(bounds.size.x)}, {Number(bounds.size.y)}, {Number(bounds.size.z)}]" : "null";
			return $"{{\"path\": {Quote(path)}, {counts}, \"size\": {size}, \"input\": {Quote(given)}, \"image\": {(any && triangles > 0 ? "true" : "false")}, " +
			       $"\"seconds\": {Number(watch.Elapsed.TotalSeconds)}, \"error\": null}}";
		}
		catch (Exception e)
		{
			return $"{{\"path\": {Quote(path)}, \"triangles\": 0, \"input\": {Quote(given)}, \"image\": false, \"seconds\": {Number(watch.Elapsed.TotalSeconds)}, " +
			       $"\"error\": {Quote(e.GetType().Name + ": " + e.Message)}}}";
		}
		finally
		{
			foreach (Mesh mesh in made)
			{
				Object.DestroyImmediate(mesh);
			}
		}
	}

	/// The defaults tools/manifold-report.py gives: a plot for a Region input (its own size where the town, civic or homes graphs
	/// list one, else 14 x 11 m), an 8 x 6 m rectangle for a Footprint
	private static Dictionary<string, object> Inputs(GeometryGraph graph, out string given)
	{
		Dictionary<string, object> inputs = new Dictionary<string, object>();
		given = "";
		string name = graph.name;
		foreach (GraphParameter input in graph.inputs)
		{
			if (input.kind != ValueKind.Geometry)
			{
				continue;
			}

			if (input.name == "Region")
			{
				if (!TownGraphs.Plots.TryGetValue(name, out Vector2 plot) && !CivicGraphs.Plots.TryGetValue(name, out plot) && !HomesGraphs.PlotSizes.TryGetValue(name, out plot))
				{
					plot = new Vector2(14, 11);
				}

				inputs["Region"] = HomesGraphs.Plot(Vector3.zero, plot.x, plot.y);
				given = $"plot {plot.x:0.#}x{plot.y:0.#}";
			}
			else if (input.name == "Footprint")
			{
				CurveData curves = new CurveData();
				curves.AddSpline(new List<Vector3> { new Vector3(-4, 0, -3), new Vector3(4, 0, -3), new Vector3(4, 0, 3), new Vector3(-4, 0, 3) }, true);
				inputs["Footprint"] = new Geometry { Curves = curves };
				given = "footprint 8x6";
			}
		}

		return inputs;
	}

	private static void Render(List<(Mesh Mesh, Matrix4x4 Matrix, int Material)> draws, Bounds bounds, string thumb)
	{
		if (rig == null)
		{
			rig = new PreviewRenderUtility();
			rig.camera.clearFlags = CameraClearFlags.SolidColor;
			rig.camera.backgroundColor = Sky;
			rig.camera.fieldOfView = FieldOfView;
			// One sun, from the left and above, so the two faces the camera sees differ; the second preview light is off,
			// and the ambient stands for the sky
			rig.lights[0].type = LightType.Directional;
			rig.lights[0].intensity = 1.25f;
			rig.lights[0].color = new Color(1f, 0.96f, 0.9f);
			rig.lights[0].transform.rotation = Quaternion.Euler(50, 70, 0);
			rig.lights[1].intensity = 0;
			rig.ambientColor = new Color(0.3f, 0.33f, 0.38f);
			ground = Ground();
			materials = Materials();
		}

		float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
		float distance = radius / Mathf.Sin(FieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
		Camera camera = rig.camera;
		camera.transform.position = bounds.center + ViewFrom * distance;
		camera.transform.rotation = Quaternion.LookRotation(-ViewFrom);
		camera.nearClipPlane = distance * 0.02f;
		camera.farClipPlane = distance + radius * 6;

		int pixels = Mathf.Max(RenderSize, 2 * ThumbPixels);
		rig.BeginStaticPreview(new Rect(0, 0, pixels, pixels));
		Matrix4x4 floor = Matrix4x4.TRS(new Vector3(bounds.center.x, bounds.min.y - radius * 0.002f, bounds.center.z), Quaternion.identity, Vector3.one * radius * 8);
		rig.DrawMesh(ground, floor, GeometryOutput.DefaultMaterial, 0);
		foreach ((Mesh mesh, Matrix4x4 matrix, int slot) in draws)
		{
			for (int sub = 0; sub < mesh.subMeshCount; sub++)
			{
				// (a slot under 0: each submesh in the material of its own number, as a baked model keeps them)
				Material material = materials[Mathf.Clamp(slot < 0 ? sub : slot, 0, materials.Length - 1)];
				rig.DrawMesh(mesh, matrix, material, sub);
			}
		}

		rig.Render(true, false);
		Texture2D full = rig.EndStaticPreview();
		Texture2D small = Shrink(full, ThumbPixels);
		Directory.CreateDirectory(Path.GetDirectoryName(thumb)!);
		File.WriteAllBytes(thumb, small.EncodeToJPG(JpegQuality));
		Object.DestroyImmediate(full);
		Object.DestroyImmediate(small);
	}

	/// The level-0 model as one triangle list for the page's 3D viewer: every part and instance in place, coloured by its vertex
	/// colours (the Landscape materials have no colour of their own), mirrored instances turned back the right way out. Written
	/// raw, as tools/graph-library.py reads it: "GLM1", the vertex and index counts (int32), then positions (float32 x, y, z),
	/// colours (bytes r, g, b, a) and indices (int32). The driver welds, quantises and bundles them into glTF
	private static bool Export(List<(Mesh Mesh, Matrix4x4 Matrix, int Material)> draws, string meshPath)
	{
		List<Vector3> positions = new List<Vector3>();
		List<Color32> colours = new List<Color32>();
		List<int> indices = new List<int>();
		Color32 plain = new Color32(200, 200, 196, 255);
		List<Vector3> vertices = new List<Vector3>();
		List<Color32> tints = new List<Color32>();
		List<int> sub = new List<int>();
		foreach ((Mesh mesh, Matrix4x4 matrix, int _) in draws)
		{
			mesh.GetVertices(vertices);
			mesh.GetColors(tints);
			int start = positions.Count;
			for (int i = 0; i < vertices.Count; i++)
			{
				positions.Add(matrix.MultiplyPoint3x4(vertices[i]));
				colours.Add(tints.Count == vertices.Count ? tints[i] : plain);
			}

			bool mirrored = matrix.determinant < 0;
			for (int s = 0; s < mesh.subMeshCount; s++)
			{
				if (mesh.GetTopology(s) != MeshTopology.Triangles)
				{
					continue;
				}

				mesh.GetIndices(sub, s);
				for (int i = 0; i + 2 < sub.Count; i += 3)
				{
					indices.Add(start + sub[i]);
					indices.Add(start + sub[mirrored ? i + 2 : i + 1]);
					indices.Add(start + sub[mirrored ? i + 1 : i + 2]);
				}
			}
		}

		if (indices.Count == 0)
		{
			return false;
		}

		Directory.CreateDirectory(Path.GetDirectoryName(meshPath)!);
		using BinaryWriter writer = new BinaryWriter(File.Create(meshPath));
		writer.Write(Encoding.ASCII.GetBytes("GLM1"));
		writer.Write(positions.Count);
		writer.Write(indices.Count);
		foreach (Vector3 p in positions)
		{
			writer.Write(p.x);
			writer.Write(p.y);
			writer.Write(p.z);
		}

		foreach (Color32 c in colours)
		{
			writer.Write(c.r);
			writer.Write(c.g);
			writer.Write(c.b);
			writer.Write(c.a);
		}

		foreach (int index in indices)
		{
			writer.Write(index);
		}

		return true;
	}

	/// The Landscape scene's three materials by slot, as LandscapeBuilder gives its graphs: structure (vertex colours, glass),
	/// then the dappled plants and earth. Graphs carry no materials of their own; these are the ones the target scene uses
	private static Material[] Materials()
	{
		Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/GeometryNodes/Landscape/Terrain/{name}.mat");
		Material[] set = { Load("Landscape Structure"), Load("Landscape Plants"), Load("Landscape Earth") };
		for (int i = 0; i < set.Length; i++)
		{
			if (set[i] == null)
			{
				set[i] = GeometryOutput.DefaultMaterial;
			}
		}

		return set;
	}

	/// A unit square on the ground, its corners grey, for the default material's vertex colours
	private static Mesh Ground()
	{
		Mesh mesh = new Mesh { name = "Graph library ground", hideFlags = HideFlags.HideAndDontSave };
		mesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
		mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
		mesh.colors = new[] { GroundColour, GroundColour, GroundColour, GroundColour };
		mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
		return mesh;
	}

	/// Averages blocks of pixels down to the size wanted (the preview may come back at the screen's scale)
	private static Texture2D Shrink(Texture2D source, int size)
	{
		int step = Mathf.Max(1, source.width / size);
		Color[] pixels = source.GetPixels();
		int width = source.width;
		Color[] result = new Color[size * size];
		for (int y = 0; y < size; y++)
		{
			for (int x = 0; x < size; x++)
			{
				Color sum = Color.clear;
				int count = 0;
				for (int dy = 0; dy < step; dy++)
				{
					for (int dx = 0; dx < step; dx++)
					{
						int sx = x * step + dx, sy = y * step + dy;
						if (sx < source.width && sy < source.height)
						{
							sum += pixels[sy * width + sx];
							count++;
						}
					}
				}

				result[y * size + x] = count > 0 ? sum / count : Sky;
			}
		}

		Texture2D small = new Texture2D(size, size, TextureFormat.RGB24, false);
		small.SetPixels(result);
		small.Apply();
		return small;
	}

	private static Bounds Transform(Bounds b, Matrix4x4 m)
	{
		Vector3 centre = m.MultiplyPoint3x4(b.center);
		Vector3 e = b.extents;
		Vector3 extents = new Vector3(
			Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
			Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
			Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
		return new Bounds(centre, extents * 2);
	}

	private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

	private static string Quote(string text)
	{
		StringBuilder quoted = new StringBuilder("\"");
		foreach (char ch in text ?? "")
		{
			if (ch == '"' || ch == '\\')
			{
				quoted.Append('\\').Append(ch);
			}
			else if (ch < ' ')
			{
				quoted.Append(' ');
			}
			else
			{
				quoted.Append(ch);
			}
		}

		return quoted.Append('"').ToString();
	}
}
