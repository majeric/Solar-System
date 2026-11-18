using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// What a build needs that the editor reaches by path (see GameAssets). Before the build it remakes the catalogue, so
/// it can't go stale; after it, it copies the world layout's files beside the player. A build without them would run
/// with bare planets and no error, so a missing layout stops the build instead.
public class GameAssetsBuildStep : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
	private const string CataloguePath = "Assets/Resources/" + GameAssets.ResourceName + ".asset";
	private const string LayoutFolder = "Assets/Generated/Layout";
	/// The rail kit's materials, wherever GraphFolders keeps its folder now
	private static readonly string RailFolder = GeometryNodes.GraphFolders.ResolveFolder("Assets/GeometryNodes/World/Rail");

	/// The Landscape scene's materials, the earth and plants the village and farm buildings are drawn in
	private const string LandscapeMaterials = "Assets/GeometryNodes/Landscape/Terrain";

	/// After GeometryBakeBuildStep
	public int callbackOrder => 10;

	public void OnPreprocessBuild(BuildReport report)
	{
		if (Directory.GetFiles(LayoutFolder, "* Cells.bytes").Length == 0)
		{
			throw new BuildFailedException("The world layout isn't built: run it from Heliopause > World Layout");
		}

		MakeCatalogue();
	}

	public void OnPostprocessBuild(BuildReport report)
	{
		string exe = report.summary.outputPath;
		string target = Path.Combine(Path.GetDirectoryName(exe)!, Path.GetFileNameWithoutExtension(exe) + "_Data", "StreamingAssets", "Generated", "Layout");
		Directory.CreateDirectory(target);
		long bytes = 0;
		foreach (string file in Directory.GetFiles(LayoutFolder).Where(Shipped))
		{
			File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
			bytes += new FileInfo(file).Length;
		}

		Debug.Log($"Game assets: {bytes / 1048576} MB of world layout copied to {target}");
	}

	/// The files the game reads: not the maps (pictures for the window). The heights were left out as the bakers' own
	/// input until the game read them too (StripHost, FarmPlanner): without them a build loaded neither world
	private static bool Shipped(string file)
	{
		string extension = Path.GetExtension(file);
		return extension == ".bytes" || extension == ".pack" || extension == ".json";
	}

	/// Every graph but the examples (the game asks for kit pieces by name, so following references can't find them)
	/// and the rail kit's materials
	private static void MakeCatalogue()
	{
		string[] graphs = AssetDatabase.FindAssets("t:GeometryGraph", new[] { "Assets/GeometryNodes", "Assets/Resources/HumbleAbode/Ruins" })
			.Select(AssetDatabase.GUIDToAssetPath).Where(p => !p.Contains("/Examples/")).ToArray();
		// (and the paths' own material, asked for by its path: left out, a built game drew every path in the default and warned at each ask)
		string[] materials = AssetDatabase.FindAssets("t:Material", new[] { RailFolder, LandscapeMaterials }).Select(AssetDatabase.GUIDToAssetPath).Append(Layout.LayoutEdges.PathMaterialPath).ToArray();
		// (and the models baked from Ada3D, asked for by the path of the graph each copies: Ada3DBaked)
		string[] baked = AssetDatabase.IsValidFolder("Assets/Ada3D/Baked") ? AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Ada3D/Baked" }).Select(AssetDatabase.GUIDToAssetPath).ToArray() : new string[0];
		List<string> paths = graphs.Concat(materials).Concat(baked).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();

		List<string> missing = World.KitCatalogue.All.Where(k => k.Source == World.KitSource.GraphAsset && !paths.Contains(k.Path)).Select(k => k.Path).ToList();
		foreach (string path in missing)
		{
			Debug.LogWarning("Game assets: this kit graph isn't saved, so it won't be in the build: " + path);
		}

		GameAssets catalogue = AssetDatabase.LoadAssetAtPath<GameAssets>(CataloguePath);
		if (!catalogue)
		{
			catalogue = ScriptableObject.CreateInstance<GameAssets>();
			AssetDatabase.CreateAsset(catalogue, CataloguePath);
		}

		catalogue.paths = paths.ToArray();
		catalogue.assets = paths.Select(AssetDatabase.LoadMainAssetAtPath).ToArray();
		EditorUtility.SetDirty(catalogue);
		AssetDatabase.SaveAssets();
		Debug.Log($"Game assets: {graphs.Length} graphs and {materials.Length} materials in the catalogue, {missing.Count} kit graphs missing");
	}
}
