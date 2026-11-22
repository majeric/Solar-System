using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Ada3D.Features.GeometryNodes;
using Ada3D.Models.Document;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Color = UnityEngine.Color;
using Mesh = UnityEngine.Mesh;

/// Bakes a model Majeric keeps in Ada3D (.ada3d) to a mesh asset the game draws like any of its own (Majeric,
/// 2026-11-17: "Bake in the editor"): the object's graph is read out of the document and run once on Ada3D's engine
/// here in the editor, so the engine never runs in the game. The mesh comes out in Heliopause's look: every face flat
/// on its own vertices, each vertex coloured with what the graph painted (Set Color) or, unpainted, its material's
/// colour, one submesh for each material slot in use. Documents live in Assets/Ada3D/Models and their meshes in
/// Assets/Ada3D/Baked under the same folders, one for each object carrying a graph, named as the object is. The report says what a part's
/// contract needs checked: size, triangles, slots, colours and open edges, beside the Heliopause graph of the same
/// name when there is one. Plan: docs/geometry-nodes/ada3d-building-kits-plan.md. Tools > Ada3D.
public static class Ada3DBake
{
	public const string ModelsFolder = "Assets/Ada3D/Models";
	public const string BakedFolder = "Assets/Ada3D/Baked";
	private const string GraphsFolder = "Assets/GeometryNodes";

	/// One run of a graph, flat shaded, in Unity's frame
	public sealed class Baked
	{
		public readonly List<Vector3> Positions = new List<Vector3>();
		public readonly List<Vector3> Normals = new List<Vector3>();
		public readonly List<Color32> Colours = new List<Color32>();
		/// The triangles of each material slot in use, in slot order
		public readonly List<List<int>> Submeshes = new List<List<int>>();
		/// The material's name for each submesh ("slot 1" where the graph named none)
		public readonly List<string> SlotNames = new List<string>();
		public string Problem;
		public int Triangles, OpenEdges, DistinctColours;
		/// Each vertex's ground mark (Ada3DGroundMarks: the anchor's x and z, and the mode), and how many carry one
		public readonly List<Vector4> Ground = new List<Vector4>();
		public int GroundVertices;
		public Bounds Bounds;

		public Mesh ToMesh(string name)
		{
			Mesh mesh = new Mesh { name = name, indexFormat = Positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
			mesh.SetVertices(Positions);
			mesh.SetNormals(Normals);
			mesh.SetColors(Colours);
			if (GroundVertices > 0)
			{
				mesh.SetUVs(Ada3DGroundMarks.Channel, Ground);
			}

			mesh.subMeshCount = Submeshes.Count;
			for (int s = 0; s < Submeshes.Count; s++)
			{
				mesh.SetTriangles(Submeshes[s], s, false);
			}

			mesh.RecalculateBounds();
			return mesh;
		}
	}

	private const string UseMenu = "Tools/Ada3D/Draw baked models";

	/// Whether the game draws a baked model in place of the graph it copies (Ada3DBaked.Use): off to see the game as it was
	[MenuItem(UseMenu)]
	private static void ToggleUse()
	{
		Ada3DBaked.Use = !Ada3DBaked.Use;
		Debug.Log($"Ada3D: baked models are {(Ada3DBaked.Use ? "drawn where they exist" : "not drawn; every graph is drawn as before")}. Takes effect the next time the game loads.");
	}

	[MenuItem(UseMenu, true)]
	private static bool ToggleUseShown()
	{
		Menu.SetChecked(UseMenu, Ada3DBaked.Use);
		return true;
	}

	[MenuItem("Tools/Ada3D/Bake all models")]
	public static void BakeAllFromMenu() => Debug.Log(BakeAll());

	[MenuItem("Tools/Ada3D/Bring in and bake a model file...")]
	public static void ImportFromMenu()
	{
		string file = EditorUtility.OpenFilePanel("A model from Ada3D (.ada3d)", "", "ada3d");
		if (string.IsNullOrEmpty(file))
		{
			return;
		}

		Directory.CreateDirectory(ModelsFolder);
		string path = ModelsFolder + "/" + Path.GetFileName(file);
		File.Copy(file, path, true);
		AssetDatabase.ImportAsset(path);
		Debug.Log(BakeDocument(path));
		Layout.Ada3DVariants.WriteHeights();
	}

	/// Every document in the models folder, baked; the report for all of them
	public static string BakeAll()
	{
		if (!Directory.Exists(ModelsFolder))
		{
			return $"Ada3D bake: no models yet. Put .ada3d documents in {ModelsFolder}, or use Tools > Ada3D > Bring in and bake a model file.";
		}

		StringBuilder report = new StringBuilder();
		foreach (string file in Directory.GetFiles(ModelsFolder, "*.ada3d", SearchOption.AllDirectories))
		{
			report.AppendLine(BakeDocument(file.Replace('\\', '/')));
		}

		// The cell loading sorts by the models' heights (HeightTable), which a bake may have changed
		Layout.Ada3DVariants.WriteHeights();
		return report.Length == 0 ? $"Ada3D bake: no .ada3d documents in {ModelsFolder}." : report.ToString().TrimEnd();
	}

	private const string JobFolder = "Temp/ada3d-bake";
	private static Queue<string> waiting;
	private static StringBuilder jobReport;
	private static int jobTotal;

	/// Every document in the models folder (or only those under a folder of it), baked a document a frame so the editor
	/// stays answering: an eval has five seconds, and forty documents take longer. Progress is written to
	/// Temp/ada3d-bake/progress.txt ("3/42", then "done 42") and the report to Temp/ada3d-bake/report.txt.
	/// tools/ada3d-copy.py starts it and waits
	public static string StartAll(string under = "")
	{
		Directory.CreateDirectory(JobFolder);
		waiting = new Queue<string>();
		variantList = null;
		References.Clear();
		string folder = string.IsNullOrEmpty(under) ? ModelsFolder : $"{ModelsFolder}/{under}";
		if (Directory.Exists(folder))
		{
			foreach (string file in Directory.GetFiles(folder, "*.ada3d", SearchOption.AllDirectories))
			{
				waiting.Enqueue(file.Replace('\\', '/'));
			}
		}

		jobTotal = waiting.Count;
		jobReport = new StringBuilder();
		File.WriteAllText($"{JobFolder}/progress.txt", $"0/{jobTotal}");
		EditorApplication.update -= Step;
		EditorApplication.update += Step;
		return $"queued {jobTotal}";
	}

	private static void Step()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode || waiting == null || waiting.Count == 0)
		{
			EditorApplication.update -= Step;
			bool finished = waiting != null && waiting.Count == 0;
			if (finished && !EditorApplication.isPlayingOrWillChangePlaymode)
			{
				Layout.Ada3DVariants.WriteHeights();
			}
			File.WriteAllText($"{JobFolder}/report.txt", jobReport?.ToString() ?? "");
			File.WriteAllText($"{JobFolder}/reference.json", References.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
			File.WriteAllText($"{JobFolder}/progress.txt", finished ? $"done {jobTotal}" : $"stopped for play at {jobTotal - (waiting?.Count ?? 0)}/{jobTotal}");
			return;
		}

		string document = waiting.Dequeue();
		try
		{
			jobReport.AppendLine(BakeDocument(document));
		}
		catch (System.Exception e)
		{
			jobReport.AppendLine($"Ada3D bake: {document}: FAILED, {e.GetType().Name}: {e.Message}");
		}

		File.WriteAllText($"{JobFolder}/progress.txt", $"{jobTotal - waiting.Count}/{jobTotal}");
	}

	/// Every object of one document that carries a graph, baked to a mesh asset each; the report
	public static string BakeDocument(string documentPath)
	{
		string json = File.ReadAllText(documentPath);
		List<string> objects = ObjectsWithGraphs(json);
		StringBuilder report = new StringBuilder($"Ada3D bake: {documentPath}");
		if (objects.Count == 0)
		{
			return report.Append(": no object in it carries exactly one Geometry Nodes modifier").ToString();
		}

		// A document keeps its place: Models/Props/Village/X.ada3d bakes to Baked/Props/Village, beside the graph
		// it copies at Assets/GeometryNodes/Props/Village, as Ada3D's converter lays its documents out
		string folder = Path.GetDirectoryName(documentPath)?.Replace('\\', '/') ?? "";
		string place = folder.StartsWith(ModelsFolder + "/") ? folder.Substring(ModelsFolder.Length) : "";
		Directory.CreateDirectory(BakedFolder + place);
		foreach (string name in objects)
		{
			string asset = Ada3DDocumentGraph.ToGraphAsset(json, name, out string problem);
			if (asset == null)
			{
				report.Append($"\n  {name}: not baked, {problem}");
				continue;
			}

			Baked baked = Run(asset);
			if (baked.Triangles == 0)
			{
				report.Append($"\n  {name}: not baked, {baked.Problem ?? "the graph made no mesh"}");
				continue;
			}

			string path = $"{BakedFolder}{place}/{name}.asset";
			Save(baked.ToMesh(name), path);
			report.Append($"\n  {name} -> {path}\n    {Describe(baked)}");
			if (baked.Problem != null)
			{
				report.Append($"\n    the graph reported: {baked.Problem}");
			}

			string original = OriginalOf(name, place);
			if (original != null)
			{
				report.Append($"\n    {Compare(baked, original, null)}");
			}

			// Each variant the world places of it (Ada3DVariants' list), with the values the game builds it with
			foreach ((string file, List<(string, object)> values, bool geometry) in VariantsOf($"{place.TrimStart('/')}/{name}".TrimStart('/')))
			{
				Baked variant = Run(asset, values);
				if (variant.Triangles == 0)
				{
					report.Append($"\n    variant {file}: not baked, {variant.Problem ?? "the graph made no mesh"}");
					continue;
				}

				Directory.CreateDirectory($"{BakedFolder}{place}/{name}");
				Save(variant.ToMesh($"{name} {file}"), $"{BakedFolder}{place}/{name}/{file}.asset");
				// (a variant given a plot or a curve is not compared: the original would be built on another)
				string compared = original == null || geometry ? "" : "; " + Compare(variant, original, values);
				report.Append($"\n    variant {file}: {variant.Triangles} triangles, open edges: {variant.OpenEdges}{compared}");
			}
		}

		AssetDatabase.SaveAssets();
		return report.ToString();
	}

	/// A graph asset (.ada3dgraph text) run once with its own values, or with the inputs given
	public static Baked Run(string graphAsset, params (string name, float value)[] inputs)
	{
		List<(string, object)> values = new List<(string, object)>();
		foreach ((string name, float value) in inputs)
		{
			values.Add((name, value));
		}

		return Run(graphAsset, values);
	}

	/// The same with inputs of any kind the engine takes from outside: a float, an int, a bool or a Color. One the graph
	/// hasn't got is passed over, as the game's own graphs pass over an input they don't declare
	public static Baked Run(string graphAsset, List<(string name, object value)> inputs)
	{
		Baked baked = new Baked();
		List<MeshPrimitive> runs;
		GraphAsset asset;
		// The ground mark of each face the graph's marked nodes made, by the face's id (Ada3DGroundMarks)
		Dictionary<int, (int Mode, string Piece)> markOfFace = new Dictionary<int, (int, string)>();
		try
		{
			asset = GraphAsset.Read(graphAsset);
			GraphRunner runner = asset.Runner();
			runner.HostFrame = GraphFrame.Unity;
			foreach ((string name, object value) in inputs)
			{
				switch (value)
				{
					case float f:
						runner.Set(name, f);
						break;
					case int i:
						runner.Set(name, i);
						break;
					case bool b:
						runner.Set(name, b);
						break;
					case Color c:
						runner.Set(name, new System.Numerics.Vector4(c.r, c.g, c.b, c.a));
						break;
					case Vector3 v:
						runner.Set(name, new System.Numerics.Vector3(v.x, v.y, v.z));
						break;
				}
			}

			GraphHost host = asset.Host();
			EditableMesh made;
			using (Work.Under(System.Threading.CancellationToken.None))
			using (FaceMaker.As(0))
			{
				made = GeometryNodeGraphs.Run(runner.Graph, asset.Input ?? new EditableMesh(), host, out baked.Problem, out _, runner.Groups, runner.Frame);
			}

			if (made == null)
			{
				baked.Problem ??= "the graph made no mesh";
				return baked;
			}

			runs = Ada3D.Models.Document.MeshTopology.Triangulate(made);
			Dictionary<string, int> marks = Ada3DGroundMarks.Marked(graphAsset);
			for (int f = 0; marks.Count > 0 && f < made.FaceIds.Count; f++)
			{
				// (a face made inside a node group is its group's node at the top of the graph)
				(string Object, string Path, string Node)? maker = FaceMaker.Lookup(made.FaceMakerOf(f));
				string top = maker == null ? null : string.IsNullOrEmpty(maker.Value.Path) ? maker.Value.Node : maker.Value.Path.Split('/')[0];
				if (top != null && marks.TryGetValue(top, out int mode))
				{
					markOfFace[made.FaceIds[f]] = (mode, top);
				}
			}
		}
		catch (System.Exception e)
		{
			baked.Problem = "the graph failed: " + e.Message;
			return baked;
		}

		// A run is the triangles of one colour and one slot. Each face gets its own vertices and one normal, so a
		// quad stays four vertices and no shading runs round a corner
		// A submesh for every material slot up to the highest in use (an unused one stays empty), so a submesh's number is its
		// slot and the game can give slot 1 (plants) its own material (Ada3DBaked)
		int highest = 0;
		foreach (MeshPrimitive run in runs)
		{
			highest = Mathf.Max(highest, run.MaterialSlot);
		}

		Dictionary<int, int> submeshOf = new Dictionary<int, int>();
		for (int slot = 0; slot <= highest; slot++)
		{
			submeshOf[slot] = baked.Submeshes.Count;
			baked.Submeshes.Add(new List<int>());
			string named = MaterialOf(slot, asset)?.Name;
			baked.SlotNames.Add(string.IsNullOrEmpty(named) ? $"slot {slot}" : named);
		}

		Dictionary<(int Run, int Face, int Vertex), int> corners = new Dictionary<(int, int, int), int>();
		Dictionary<(int Run, int Face), Vector3> normalOf = new Dictionary<(int, int), Vector3>();
		List<(int Run, int Face)> faceOf = new List<(int, int)>();
		List<string> pieces = new List<string>();
		HashSet<Color32> colours = new HashSet<Color32>();
		for (int r = 0; r < runs.Count; r++)
		{
			MeshPrimitive run = runs[r];
			Color32 colour = ColourOf(run, asset);
			colours.Add(colour);
			int submesh = submeshOf[Mathf.Max(0, run.MaterialSlot)];

			for (int t = 0; t + 2 < run.Indices.Count; t += 3)
			{
				// (a face the engine doesn't name stands alone)
				int face = t / 3 < run.TriangleFaces.Count ? run.TriangleFaces[t / 3] : -1 - t / 3;
				// Unity's frame: z turned over, and so the winding with it
				int[] corner = { run.Indices[t], run.Indices[t + 2], run.Indices[t + 1] };
				Vector3 a = Point(run, corner[0]), b = Point(run, corner[1]), c = Point(run, corner[2]);
				normalOf.TryGetValue((r, face), out Vector3 sum);
				normalOf[(r, face)] = sum + Vector3.Cross(b - a, c - a);
				for (int k = 0; k < 3; k++)
				{
					if (!corners.TryGetValue((r, face, corner[k]), out int index))
					{
						index = baked.Positions.Count;
						corners[(r, face, corner[k])] = index;
						baked.Positions.Add(Point(run, corner[k]));
						baked.Colours.Add(colour);
						faceOf.Add((r, face));
						markOfFace.TryGetValue(face, out (int Mode, string Piece) mark);
						Vector3 here = Point(run, corner[k]);
						baked.Ground.Add(new Vector4(here.x, here.z, mark.Mode, 0));
						pieces.Add(mark.Mode == Ada3DGroundMarks.RootedMode ? mark.Piece : null);
					}

					baked.Submeshes[submesh].Add(index);
				}

				baked.Triangles++;
			}
		}

		foreach ((int Run, int Face) face in faceOf)
		{
			baked.Normals.Add(normalOf[face].normalized);
		}

		baked.DistinctColours = colours.Count;
		baked.GroundVertices = markOfFace.Count == 0 ? 0 : Ada3DGroundMarks.Anchor(baked.Positions, baked.Ground, pieces, baked.Submeshes);
		baked.OpenEdges = OpenEdges(baked);
		if (baked.Positions.Count > 0)
		{
			Bounds bounds = new Bounds(baked.Positions[0], Vector3.zero);
			foreach (Vector3 p in baked.Positions)
			{
				bounds.Encapsulate(p);
			}

			baked.Bounds = bounds;
		}

		return baked;
	}

	private static Vector3 Point(MeshPrimitive run, int i) => new Vector3(run.Positions[i * 3], run.Positions[i * 3 + 1], -run.Positions[i * 3 + 2]);

	private static GraphAssetMaterial MaterialOf(int slot, GraphAsset asset)
	{
		if (slot < 0 || slot >= asset.MaterialSlots.Count)
		{
			return null;
		}

		string id = asset.MaterialSlots[slot];
		return asset.Materials.Find(m => m.Id == id);
	}

	/// What the graph painted; unpainted (0), the slot's material's colour; with neither, white, as Heliopause's own
	/// graphs leave an unpainted face
	private static Color32 ColourOf(MeshPrimitive run, GraphAsset asset)
	{
		if (run.Color != 0)
		{
			System.Numerics.Vector4 c = PaintColor.Unpack(run.Color);
			return new Color(c.X, c.Y, c.Z, c.W);
		}

		GraphAssetMaterial material = MaterialOf(run.MaterialSlot, asset);
		if (material?.Color == null || material.Color.Length < 3)
		{
			return Color.white;
		}

		return new Color(material.Color[0], material.Color[1], material.Color[2], material.Color.Length > 3 ? material.Color[3] : 1);
	}

	/// Edges not shared by exactly two triangles running opposite ways along them, with vertices at the same place counted
	/// as one (to a tenth of a millimetre): 0 for a closed, manifold solid with every face the right way out.
	/// tools/manifold-report.py stays the check before a commit
	private static int OpenEdges(Baked baked)
	{
		Dictionary<Vector3Int, int> welded = new Dictionary<Vector3Int, int>();
		int[] weld = new int[baked.Positions.Count];
		for (int i = 0; i < weld.Length; i++)
		{
			Vector3 p = baked.Positions[i] * 10000f;
			Vector3Int key = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
			if (!welded.TryGetValue(key, out int id))
			{
				id = welded.Count;
				welded[key] = id;
			}

			weld[i] = id;
		}

		Dictionary<(int, int), int> uses = new Dictionary<(int, int), int>();
		foreach (List<int> submesh in baked.Submeshes)
		{
			for (int t = 0; t + 2 < submesh.Count; t += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					int a = weld[submesh[t + k]], b = weld[submesh[t + (k + 1) % 3]];
					uses.TryGetValue((a, b), out int count);
					uses[(a, b)] = count + 1;
				}
			}
		}

		int open = 0;
		foreach (KeyValuePair<(int, int), int> edge in uses)
		{
			(int a, int b) = edge.Key;
			uses.TryGetValue((b, a), out int back);
			if (edge.Value != 1 || back != 1)
			{
				open++;
			}
		}

		return open;
	}

	internal static string Describe(Baked baked)
	{
		Vector3 size = baked.Bounds.size, centre = baked.Bounds.center;
		List<string> slots = new List<string>();
		for (int s = 0; s < baked.Submeshes.Count; s++)
		{
			slots.Add($"{baked.SlotNames[s]} {baked.Submeshes[s].Count / 3}");
		}

		return $"{baked.Triangles} triangles, {baked.Positions.Count} vertices, size {size.x:0.###} x {size.y:0.###} x {size.z:0.###} m, centre ({centre.x:0.###}, {centre.y:0.###}, {centre.z:0.###}), "
			+ $"{baked.DistinctColours} colours, slots: {string.Join(", ", slots)}, open edges: {baked.OpenEdges}"
			+ (baked.GroundVertices > 0 ? $", ground parts: {baked.GroundVertices} vertices marked" : "");
	}

	/// The Heliopause graph asset of the same name in the same place under Assets/GeometryNodes; failing that, the
	/// only one of that name anywhere under it
	private static string OriginalOf(string name, string place)
	{
		// (a document filed under Models/Resources copies a graph kept under Assets/Resources: the ruins)
		string beside = place.StartsWith("/Resources/") ? $"Assets{place}/{name}.asset" : $"{GraphsFolder}{place}/{name}.asset";
		if (File.Exists(beside))
		{
			return beside;
		}

		string found = null;
		foreach (string guid in AssetDatabase.FindAssets($"\"{name}\" t:GeometryGraph", new[] { GraphsFolder }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			if (Path.GetFileNameWithoutExtension(path) != name)
			{
				continue;
			}

			if (found != null)
			{
				return null;
			}

			found = path;
		}

		return found;
	}

	/// The baked mesh's size and triangles beside the original graph's nearest level, built with its own values
	private static JsonNode variantList;

	/// What each original graph measured when a bake was last compared with it, in Unity's frame: its triangles, bounds and
	/// the area of each colour (#rrggbbaa, m2), with the values it was built with, and what the bake measured beside it.
	/// A bake job writes them to Temp/ada3d-bake/reference.json, so Ada3D's own checks can hold a graph's result against
	/// Heliopause's without the Unity editor
	private static readonly JsonArray References = new JsonArray();

	/// The variants listed for a graph (its path under Assets/GeometryNodes without ".asset"): each one's file name, its
	/// values, and whether it is also given geometry, which a bake cannot take
	private static List<(string File, List<(string, object)> Values, bool Geometry)> VariantsOf(string graph)
	{
		List<(string, List<(string, object)>, bool)> found = new List<(string, List<(string, object)>, bool)>();
		const string list = "Assets/Ada3D/Models/variants.json";
		if (variantList == null && File.Exists(list))
		{
			variantList = JsonNode.Parse(File.ReadAllText(list));
		}

		if (variantList?["graphs"]?[graph] is not JsonArray variants)
		{
			return found;
		}

		foreach (JsonNode variant in variants)
		{
			List<(string, object)> values = new List<(string, object)>();
			bool geometry = false;
			foreach (KeyValuePair<string, JsonNode> input in variant["inputs"].AsObject())
			{
				switch (input.Value)
				{
					case JsonArray c:
						values.Add((input.Key, new Color((float)c[0], (float)c[1], (float)c[2], (float)c[3])));
						break;
					case JsonValue v when v.TryGetValue(out bool b):
						values.Add((input.Key, b));
						break;
					case JsonValue v when v.TryGetValue(out string _):
						geometry = true;
						break;
					case JsonValue v when v.TryGetValue(out int i) && !v.ToJsonString().Contains("."):
						values.Add((input.Key, i));
						break;
					case JsonValue v:
						values.Add((input.Key, (float)v.GetValue<double>()));
						break;
				}
			}

			found.Add(((string)variant["file"], values, geometry));
		}

		return found;
	}

	private static string Compare(Baked baked, string originalPath, List<(string, object)> inputs)
	{
		global::GeometryNodes.GeometryGraph graph = AssetDatabase.LoadAssetAtPath<global::GeometryNodes.GeometryGraph>(originalPath);
		Dictionary<string, object> given = null;
		if (inputs != null)
		{
			given = new Dictionary<string, object>();
			foreach ((string name, object value) in inputs)
			{
				given[name] = value;
			}
		}

		global::GeometryNodes.GraphResult result = graph.Evaluate(given);
		if (!result.Ok)
		{
			return $"original {originalPath}: failed, {string.Join("; ", result.Errors)}";
		}

		global::GeometryNodes.GeometryOutput output = global::GeometryNodes.GeometryOutput.From(result);
		int triangles = 0;
		bool any = false;
		Bounds bounds = default;
		// (a graph's node groups hand their faces out as named parts, apart from the loose meshes)
		List<global::GeometryNodes.GeometryOutput.MeshPart> parts = new List<global::GeometryNodes.GeometryOutput.MeshPart>(output.Meshes);
		foreach ((string Name, List<global::GeometryNodes.GeometryOutput.MeshPart> Meshes) named in output.Parts)
		{
			parts.AddRange(named.Meshes);
		}

		// (and what a Named Object node sets apart, a train's doors: built as objects of their own, and part of the model)
		foreach ((string Name, List<global::GeometryNodes.GeometryOutput.MeshPart> Meshes, global::GeometryNodes.GeometryGraph Source) named in output.Objects)
		{
			parts.AddRange(named.Meshes);
		}

		foreach (global::GeometryNodes.GeometryOutput.MeshPart part in parts)
		{
			if (part.Mesh == null || part.Level != 0)
			{
				continue;
			}

			for (int s = 0; s < part.Mesh.subMeshCount; s++)
			{
				triangles += (int)(part.Mesh.GetIndexCount(s) / 3);
			}

			if (any)
			{
				bounds.Encapsulate(part.Mesh.bounds);
			}
			else
			{
				bounds = part.Mesh.bounds;
				any = true;
			}
		}

		// How much of each colour there is, the surest quick sign that a copy is painted as its original
		Dictionary<Color32, float> was = new Dictionary<Color32, float>(), now = new Dictionary<Color32, float>();
		foreach (global::GeometryNodes.GeometryOutput.MeshPart part in parts)
		{
			if (part.Mesh != null && part.Level == 0)
			{
				AddAreas(was, part.Mesh.vertices, part.Mesh.colors32, part.Mesh.triangles);
			}
		}

		foreach (List<int> submesh in baked.Submeshes)
		{
			AddAreas(now, baked.Positions, baked.Colours, submesh);
		}

		List<string> colours = new List<string>();
		foreach (Color32 colour in new HashSet<Color32>(was.Keys.Concat(now.Keys)))
		{
			was.TryGetValue(colour, out float before);
			now.TryGetValue(colour, out float after);
			if (Mathf.Abs(before - after) > 0.01f + 0.01f * before)
			{
				colours.Add($"#{colour.r:x2}{colour.g:x2}{colour.b:x2} {before:0.##} -> {after:0.##} m2");
			}
		}

		// What the original measures, kept for Ada3D's own checks to hold its results against without Unity (References)
		JsonObject areas = new JsonObject();
		foreach (KeyValuePair<Color32, float> area in was.OrderBy(a => a.Key.r << 16 | a.Key.g << 8 | a.Key.b))
		{
			areas[$"#{area.Key.r:x2}{area.Key.g:x2}{area.Key.b:x2}{area.Key.a:x2}"] = Mathf.Round(area.Value * 1000f) / 1000f;
		}

		JsonObject values = new JsonObject();
		foreach ((string name, object value) in inputs ?? new List<(string, object)>())
		{
			values[name] = value switch
			{
				int i => i,
				bool b => b,
				Color c => new JsonArray(c.r, c.g, c.b, c.a),
				_ => JsonNode.Parse(((float)value).ToString("0.0######", System.Globalization.CultureInfo.InvariantCulture))
			};
		}

		References.Add(new JsonObject
		{
			["graph"] = originalPath,
			["inputs"] = values,
			["triangles"] = triangles,
			["min"] = new JsonArray(bounds.min.x, bounds.min.y, bounds.min.z),
			["max"] = new JsonArray(bounds.max.x, bounds.max.y, bounds.max.z),
			["colourAreas"] = areas,
			["baked"] = new JsonObject
			{
				["triangles"] = baked.Triangles,
				["min"] = new JsonArray(baked.Bounds.min.x, baked.Bounds.min.y, baked.Bounds.min.z),
				["max"] = new JsonArray(baked.Bounds.max.x, baked.Bounds.max.y, baked.Bounds.max.z)
			}
		});
		string painted = colours.Count == 0 ? "painted the same" : "colours differ: " + string.Join(", ", colours);
		Vector3 size = bounds.size;
		float apart = Mathf.Max((bounds.min - baked.Bounds.min).magnitude, (bounds.max - baked.Bounds.max).magnitude);
		string verdict = apart >= 0.001f ? $"DIFFERENT SIZE: bounds up to {apart:0.####} m apart, {baked.Triangles - triangles:+0;-0;0} triangles"
			: triangles == baked.Triangles ? "the same size and triangles" : $"the same size, {baked.Triangles - triangles:+0;-0;0} triangles";
		return $"original {originalPath}: {triangles} triangles, size {size.x:0.###} x {size.y:0.###} x {size.z:0.###} m; {verdict}; {painted}";
	}

	private static void AddAreas(Dictionary<Color32, float> areas, IList<Vector3> positions, IList<Color32> colours, IList<int> triangles)
	{
		for (int t = 0; t + 2 < triangles.Count; t += 3)
		{
			float area = Vector3.Cross(positions[triangles[t + 1]] - positions[triangles[t]], positions[triangles[t + 2]] - positions[triangles[t]]).magnitude / 2;
			Color32 colour = triangles[t] < colours.Count ? colours[triangles[t]] : new Color32(255, 255, 255, 255);
			areas.TryGetValue(colour, out float sum);
			areas[colour] = sum + area;
		}
	}

	/// The mesh written over the one already at the path, so whatever points at that asset keeps pointing at it
	private static void Save(Mesh mesh, string path)
	{
		Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
		if (existing == null)
		{
			AssetDatabase.CreateAsset(mesh, path);
			return;
		}

		EditorUtility.CopySerialized(mesh, existing);
		existing.name = mesh.name;
		EditorUtility.SetDirty(existing);
		Object.DestroyImmediate(mesh);
	}

	/// The names of a document's objects that carry exactly one Geometry Nodes modifier, in the scene's order
	internal static List<string> ObjectsWithGraphs(string documentJson)
	{
		List<string> names = new List<string>();
		Walk(JsonNode.Parse(documentJson)?["scene"]?["rootNodes"] as JsonArray, names);
		return names;
	}

	private static void Walk(JsonArray nodes, List<string> names)
	{
		if (nodes == null)
		{
			return;
		}

		foreach (JsonNode node in nodes)
		{
			string name = (string)node?["name"];
			if (node?["modifiers"] is JsonArray modifiers && modifiers.Count == 1 && (string)modifiers[0]?["kind"] == "nodes" && !string.IsNullOrEmpty(name) && !names.Contains(name))
			{
				names.Add(name);
			}

			Walk(node?["children"] as JsonArray, names);
		}
	}
}
