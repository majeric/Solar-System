using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
///     The models baked from Ada3D (Ada3DBake, Tools &gt; Ada3D), for the game to draw in place of the graph they copy
///     (Majeric, 2026-11-17: "Bake in the editor"; plan: docs/geometry-nodes/ada3d-building-kits-plan.md). A baked mesh
///     sits under Assets/Ada3D/Baked in the folders its graph has under Assets/GeometryNodes, so a graph's name finds
///     it; where there is none the graph is drawn as before, which is how a kit moves over a part at a time. Only the
///     near model is swapped: a graph's far levels, colliders and copies stay its own. Ada3D's engine isn't used here:
///     a baked model is a mesh like any other.
/// </summary>
public static class Ada3DBaked
{
	private const string GraphsRoot = "Assets/GeometryNodes/", ResourcesRoot = "Assets/Resources/", BakedRoot = "Assets/Ada3D/Baked/", Preference = "Ada3DBaked.Use";

	private static readonly Dictionary<string, List<(Mesh Mesh, int Slot)>> Found = new Dictionary<string, List<(Mesh, int)>>();
	private static int use = -1;

	/// <summary>Whether baked models are drawn where they exist (Tools &gt; Ada3D &gt; Draw baked models); kept between runs.</summary>
	public static bool Use
	{
		get
		{
			if (use < 0)
			{
				use = PlayerPrefs.GetInt(Preference, 1);
			}

			return use == 1;
		}
		set
		{
			use = value ? 1 : 0;
			PlayerPrefs.SetInt(Preference, use);
		}
	}

	/// <summary>How many graphs have been drawn from a baked model since the game loaded, for the log and for checking.</summary>
	public static int Swapped => Names.Count;

	/// <summary>Which they were, in the order first drawn: a kit part's graph, or a plot building's with how it was fitted.</summary>
	public static readonly List<string> Names = new List<string>();

	/// <summary>
	///     Where the baked model of one variant of a graph is kept (Majeric, 2026-11-17: "Bake each variant"): a folder
	///     named as the graph is, and in it a file named from what makes the variant a different mesh, which is the
	///     tiles' key for its kind without the graph's name (a size, a seed, a climate). The bake and the game both name
	///     it here, so they agree.
	/// </summary>
	public static string VariantPathFor(string graphName, string key)
	{
		string whole = PathFor(graphName);
		return whole == null ? null : $"{whole.Substring(0, whole.Length - ".asset".Length)}/{VariantFile(graphName, key)}.asset";
	}

	/// <summary>A variant's file name: its key without the graph's name, with anything a file name can't hold made an underscore.</summary>
	public static string VariantFile(string graphName, string key)
	{
		string rest = key.StartsWith(graphName) ? key.Substring(graphName.Length).Trim() : key;
		if (rest.Length == 0)
		{
			return "default";
		}

		System.Text.StringBuilder name = new System.Text.StringBuilder(rest.Length);
		foreach (char c in rest)
		{
			name.Append(char.IsLetterOrDigit(c) || c == ' ' || c == '.' || c == '-' ? c : '_');
		}

		return name.ToString();
	}

	/// <summary>Where a graph's baked model is kept: the graph's own path under Assets/GeometryNodes, under the baked folder.</summary>
	public static string PathFor(string graphName)
	{
		// (the ruins' graphs are kept under Assets/Resources, and named by their whole path: their bakes go under Baked/Resources)
		if (graphName.StartsWith(ResourcesRoot))
		{
			return $"{BakedRoot}Resources/{graphName.Substring(ResourcesRoot.Length)}";
		}

		// (a graph may be named by its whole path, as the heroes' are)
		string graph = GraphFolders.Resolve(graphName.StartsWith(GraphsRoot) ? graphName : $"{GraphsRoot}{graphName}.asset");
		return graph.StartsWith(GraphsRoot) ? BakedRoot + graph.Substring(GraphsRoot.Length) : null;
	}

	/// <summary>
	///     Puts a graph's baked model in place of its near model in what the graph made, when there is one and baked models
	///     are in use. graphName is the graph's name under Assets/GeometryNodes without ".asset" ("World/Town Kit/Band
	///     Straight": old folder names are followed). True when it was swapped.
	/// </summary>
	public static bool Swap(GeometryOutput output, string graphName)
	{
		if (!Use || output == null)
		{
			return false;
		}

		return Replace(output, Meshes(PathFor(graphName), graphName, 0, 0), graphName);
	}

	/// <summary>
	///     The same for one variant of a graph the game gives values to (a farm building at a size and a climate, a tree
	///     by its seed): the variant's own baked model where it has one, else the graph's plain one, else nothing. key is
	///     the tiles' key for the kind. A plot's width over zero centres and fits the model on it, as SwapOnPlot does.
	/// </summary>
	public static bool SwapVariant(GeometryOutput output, string graphName, string key, float plotWidth = 0, float plotDepth = 0)
	{
		if (!Use || output == null)
		{
			return false;
		}

		string plot = plotWidth > 0 ? $" on a plot {plotWidth:0.#} x {plotDepth:0.#}" : "";
		// (a variant with no bake of its own is drawn from its graph: the plain bake is the model at other values. A plot
		// building's plain bake is fitted to the plot, so it serves any plot)
		return Replace(output, Meshes(VariantPathFor(graphName, key), key, plotWidth, plotDepth), $"{key}{plot}")
			|| (plotWidth > 0 && Replace(output, Meshes(PathFor(graphName), graphName, plotWidth, plotDepth), $"{graphName}{plot} (no bake of {VariantFile(graphName, key)})"));
	}

	/// <summary>
	///     The same for a building that stands on a plot (a settlement's hero): the baked model is the building at its own
	///     size wherever its modeller left it, so it is centred on the plot in plan and shrunk in plan, as one, to fit a
	///     metre in from the plot's edges, to three quarters at the least: what the civic graphs do for themselves
	///     (CivicGraphs' Body.Finish). The plot is a rectangle round the origin, its width along x. Not carried over: the
	///     graph's foundation under the ground, and what its seed chose.
	/// </summary>
	public static bool SwapOnPlot(GeometryOutput output, string graphName, float plotWidth, float plotDepth)
	{
		if (!Use || output == null)
		{
			return false;
		}

		return Replace(output, Meshes(PathFor(graphName), graphName, plotWidth, plotDepth), $"{graphName} on a plot {plotWidth:0.#} x {plotDepth:0.#}");
	}

	private static bool Replace(GeometryOutput output, List<(Mesh Mesh, int Slot)> baked, string name)
	{
		if (baked == null)
		{
			return false;
		}

		// The near model goes, wherever the graph filed it; its levels' distances are kept for the baked one
		LodDistances lod = default;
		void Clear(List<GeometryOutput.MeshPart> parts)
		{
			for (int i = parts.Count - 1; i >= 0; i--)
			{
				if (parts[i].Lod.Has && parts[i].Level != 0)
				{
					continue;
				}

				if (parts[i].Lod.Has)
				{
					lod = parts[i].Lod;
				}

				parts.RemoveAt(i);
			}
		}

		Clear(output.Meshes);
		foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
		{
			Clear(meshes);
		}

		// (a bake holds the graph's copies as part of its one mesh, so copies left unrealised, the tiles', go too; a
		// prefab's copy has no mesh and stays)
		output.Instances.RemoveAll(copy => copy.HasMesh);

		foreach ((Mesh mesh, int slot) in baked)
		{
			output.Meshes.Add(new GeometryOutput.MeshPart { Mesh = mesh, Material = slot, Level = 0, Lod = lod });
		}

		Names.Add(name);
		return true;
	}

	/// <summary>How much room a plot building leaves at its plot's edges (m), and the least it shrinks to, as CivicGraphs has them.</summary>
	private const float PlotRoom = 1, LeastFit = 0.75f;

	/// <summary>
	///     A graph's baked model as a mesh for each material slot it uses, or null when it has none. With a plot (a width
	///     over zero), centred on it and fitted to it.
	/// </summary>
	private static List<(Mesh Mesh, int Slot)> Meshes(string path, string graphName, float plotWidth, float plotDepth)
	{
		Mesh whole = path == null ? null : GameAssets.Load<Mesh>(path);
		if (whole == null || whole.vertexCount == 0)
		{
			return null;
		}

		Vector3 centre = Vector3.zero;
		float fit = 1;
		if (plotWidth > 0)
		{
			Bounds bounds = whole.bounds;
			centre = new Vector3(bounds.center.x, 0, bounds.center.z);
			fit = Mathf.Clamp(Mathf.Min((plotWidth - 2 * PlotRoom) / bounds.size.x, (plotDepth - 2 * PlotRoom) / bounds.size.z), LeastFit, 1);
		}

		string key = plotWidth > 0 ? $"{path} fitted {fit:F3}" : path;
		if (Found.TryGetValue(key, out List<(Mesh, int)> known))
		{
			return known;
		}

		List<(Mesh, int)> made = new List<(Mesh, int)>();
		if (whole.subMeshCount == 1 && plotWidth <= 0)
		{
			made.Add((whole, 0));
		}
		else
		{
			// The tiles draw a mesh in one material, so a model in several slots becomes a mesh for each (its submesh's number is its slot)
			for (int slot = 0; slot < whole.subMeshCount; slot++)
			{
				if (whole.GetIndexCount(slot) > 0)
				{
					made.Add((Slice(whole, slot, centre, fit), slot));
				}
			}
		}

		Found[key] = made;
		return made;
	}

	/// <summary>One submesh as a mesh of its own, with only the vertices it uses, moved so centre is the origin and scaled in plan.</summary>
	private static Mesh Slice(Mesh whole, int slot, Vector3 centre, float fit)
	{
		Vector3[] positions = whole.vertices, normals = whole.normals;
		Color32[] colours = whole.colors32;
		int[] triangles = whole.GetTriangles(slot);
		Dictionary<int, int> moved = new Dictionary<int, int>();
		List<Vector3> newPositions = new List<Vector3>(), newNormals = new List<Vector3>();
		List<Color32> newColours = new List<Color32>();
		// (its ground marks go with it, each anchor moved and scaled in plan as its vertex is: GroundFit)
		List<Vector4> marks = new List<Vector4>(), newMarks = new List<Vector4>();
		whole.GetUVs(GroundFit.Channel, marks);
		bool marked = false;
		for (int i = 0; i < triangles.Length; i++)
		{
			if (!moved.TryGetValue(triangles[i], out int index))
			{
				index = newPositions.Count;
				moved[triangles[i]] = index;
				Vector3 p = positions[triangles[i]] - centre, n = normals[triangles[i]];
				newPositions.Add(new Vector3(p.x * fit, p.y, p.z * fit));
				// (a face squeezed in plan leans a little more upright)
				newNormals.Add(new Vector3(n.x / fit, n.y, n.z / fit).normalized);
				newColours.Add(colours.Length > 0 ? colours[triangles[i]] : new Color32(255, 255, 255, 255));
				Vector4 mark = triangles[i] < marks.Count ? marks[triangles[i]] : Vector4.zero;
				newMarks.Add(new Vector4((mark.x - centre.x) * fit, (mark.y - centre.z) * fit, mark.z, 0));
				marked |= mark.z > 0;
			}

			triangles[i] = index;
		}

		Mesh mesh = new Mesh { name = $"{whole.name} (slot {slot})", indexFormat = newPositions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, hideFlags = HideFlags.DontSave };
		mesh.SetVertices(newPositions);
		mesh.SetNormals(newNormals);
		mesh.SetColors(newColours);
		if (marked)
		{
			mesh.SetUVs(GroundFit.Channel, newMarks);
		}

		mesh.SetTriangles(triangles, 0, false);
		mesh.RecalculateBounds();
		return mesh;
	}
}
