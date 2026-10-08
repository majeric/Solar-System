using System.Collections.Generic;
using System.Linq;
using FairWeather;
using FairWeather.Generation;
using UnityEditor;
using UnityEngine;

/// Leaves are dappled (Majeric, 2026-10-07: dappling "conveys leaves... we can actually communicate the changing of the
/// colours of leaves by mixing the dappling with different colours"), the same on Fair Weather and Humble Abode: the
/// instance library's leaf materials get FairWeather/Instanced's dapple, with Lague's Earth noise. A vertex-coloured
/// mesh (the code-built bushes and trees, the far stand-ins) is dappled only where its vertex alpha is 1, so its bark
/// and stems are 0. Run from the menu once, after which the bakers keep it so.
public static class LeafDapple
{
	public const string NoisePath = "Assets/Celestial Body/Textures/Earth Noise.psd";

	private static readonly int DappleOnId = Shader.PropertyToID("_DappleOn");
	private static readonly int NoiseTexId = Shader.PropertyToID("_NoiseTex");
	private static readonly int UseVertexColourId = Shader.PropertyToID("_UseVertexColour");

	/// Words in the CC0 pack's material names (as the library names its copies) that mean leaves, needles, blossom or
	/// fruit among them, and words that mean they aren't
	private static readonly string[] LeafWords = { "Green", "Orange", "Leaves", "Yellow", "Pink", "StandIn" };
	private static readonly string[] NotLeafWords = { "Wood", "White", "Rock", "Black", "Berry", "Coconut", "Mushroom" };

	/// Whether a library material is leaves (a vertex-coloured one counts: its vertices say which parts are)
	public static bool IsLeaf(Material material) =>
		material && material.shader && material.shader.name == "FairWeather/Instanced" &&
		LeafWords.Any(w => material.name.Contains(w)) && !NotLeafWords.Any(w => material.name.Contains(w));

	/// Turns the dapple on for a leaf material (its strengths are the shader's defaults)
	public static void Apply(Material material)
	{
		if (material.GetFloat(DappleOnId) > 0.5f && material.GetTexture(NoiseTexId))
		{
			return;
		}
		material.SetFloat(DappleOnId, 1);
		material.SetTexture(NoiseTexId, AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath));
		EditorUtility.SetDirty(material);
	}

	[MenuItem("Heliopause/Foliage/Dapple Leaves")]
	public static void ApplyMenu() => Debug.Log(ApplyLibrary());

	/// Dapples every leaf material in the instance library and marks the CC0 trees' far stand-ins' trunks (their vertex
	/// colours that match one of the tree's other materials) as bark. Returns a one-line summary.
	public static string ApplyLibrary()
	{
		InstancePrototypes library = AssetDatabase.LoadAssetAtPath<InstancePrototypes>(PrototypeBaker.LibraryPath);
		if (!library)
		{
			return "No instance library";
		}
		HashSet<Material> leaves = new HashSet<Material>();
		int standIns = 0, barkVertices = 0;
		foreach (InstancePrototypes.Prototype prototype in library.prototypes)
		{
			foreach (InstancePrototypes.Part part in prototype.near.Concat(prototype.far))
			{
				if (IsLeaf(part.material) && leaves.Add(part.material))
				{
					Apply(part.material);
				}
			}
			// A stand-in of the pack's (coloured from the tree's materials): bark where it's the colour of a non-leaf one
			List<Color> other = prototype.near.Where(p => p.material && !IsLeaf(p.material)).Select(p => p.material.color).ToList();
			foreach (InstancePrototypes.Part part in prototype.far)
			{
				if (!part.mesh || !part.material || part.material.GetFloat(UseVertexColourId) < 0.5f || AssetDatabase.GetAssetPath(part.mesh) != PrototypeBaker.LibraryPath)
				{
					continue;
				}
				Color[] colours = part.mesh.colors;
				for (int i = 0; i < colours.Length; i++)
				{
					bool bark = other.Any(o => Mathf.Abs(o.r - colours[i].r) + Mathf.Abs(o.g - colours[i].g) + Mathf.Abs(o.b - colours[i].b) < 0.01f);
					colours[i].a = bark ? 0 : 1;
					barkVertices += bark ? 1 : 0;
				}
				part.mesh.colors = colours;
				standIns++;
			}
		}
		EditorUtility.SetDirty(library);
		AssetDatabase.SaveAssets();
		return $"Leaf dapple: {leaves.Count} leaf materials ({string.Join(", ", leaves.Select(m => m.name).OrderBy(n => n))}); {standIns} stand-ins, {barkVertices} bark vertices";
	}
}
