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
	private const string GraphsRoot = "Assets/GeometryNodes/", BakedRoot = "Assets/Ada3D/Baked/", Preference = "Ada3DBaked.Use";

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
	public static int Swapped { get; private set; }

	/// <summary>Where a graph's baked model is kept: the graph's own path under Assets/GeometryNodes, under the baked folder.</summary>
	public static string PathFor(string graphName)
	{
		string graph = GraphFolders.Resolve($"{GraphsRoot}{graphName}.asset");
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

		List<(Mesh Mesh, int Slot)> baked = Meshes(graphName);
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

		foreach ((Mesh mesh, int slot) in baked)
		{
			output.Meshes.Add(new GeometryOutput.MeshPart { Mesh = mesh, Material = slot, Level = 0, Lod = lod });
		}

		Swapped++;
		return true;
	}

	/// <summary>A graph's baked model as a mesh for each material slot it uses, or null when it has none.</summary>
	private static List<(Mesh Mesh, int Slot)> Meshes(string graphName)
	{
		if (Found.TryGetValue(graphName, out List<(Mesh, int)> known))
		{
			return known;
		}

		string path = PathFor(graphName);
		Mesh whole = path == null ? null : GameAssets.Load<Mesh>(path);
		List<(Mesh, int)> made = null;
		if (whole != null && whole.vertexCount > 0)
		{
			made = new List<(Mesh, int)>();
			if (whole.subMeshCount == 1)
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
						made.Add((Slice(whole, slot), slot));
					}
				}
			}
		}

		Found[graphName] = made;
		return made;
	}

	/// <summary>One submesh as a mesh of its own, with only the vertices it uses.</summary>
	private static Mesh Slice(Mesh whole, int slot)
	{
		Vector3[] positions = whole.vertices, normals = whole.normals;
		Color32[] colours = whole.colors32;
		int[] triangles = whole.GetTriangles(slot);
		Dictionary<int, int> moved = new Dictionary<int, int>();
		List<Vector3> newPositions = new List<Vector3>(), newNormals = new List<Vector3>();
		List<Color32> newColours = new List<Color32>();
		for (int i = 0; i < triangles.Length; i++)
		{
			if (!moved.TryGetValue(triangles[i], out int index))
			{
				index = newPositions.Count;
				moved[triangles[i]] = index;
				newPositions.Add(positions[triangles[i]]);
				newNormals.Add(normals[triangles[i]]);
				newColours.Add(colours.Length > 0 ? colours[triangles[i]] : new Color32(255, 255, 255, 255));
			}

			triangles[i] = index;
		}

		Mesh mesh = new Mesh { name = $"{whole.name} (slot {slot})", indexFormat = newPositions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16, hideFlags = HideFlags.DontSave };
		mesh.SetVertices(newPositions);
		mesh.SetNormals(newNormals);
		mesh.SetColors(newColours);
		mesh.SetTriangles(triangles, 0, false);
		mesh.RecalculateBounds();
		return mesh;
	}
}
