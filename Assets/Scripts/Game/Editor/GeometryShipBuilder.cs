using System.IO;
using System.Text;
using GeometryNodes;
using Heliopause.GeometryNodes;
using GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;

/// Builds "Space Ship (Geometry)": a copy of the ship prefab with the Geometry Nodes ship in place of Ship.fbx
/// (Majeric, 2026-09-30). The graph's bake makes the model's names (anchors, COL_ colliders, the Front Window), so
/// ShipStationsBuilder.Wire fits the same door, ladder, stations and buttons; the door and ladder drive the graph's
/// Iris Open and Ladder Down. Every re-bake (the Bake buttons, the build) re-wires them. The real prefab is untouched.
[InitializeOnLoad]
public static class GeometryShipBuilder
{
	private const string SourcePath = "Assets/Prefabs/Space Ship.prefab";
	public const string PrefabPath = "Assets/Prefabs/Space Ship (Geometry).prefab";
	public const string GraphPath = "Assets/Graphics/Models/Ship/Ship Graph.asset";
	private const string ModelName = "Ship Model";

	static GeometryShipBuilder()
	{
		GeometryBaking.AfterBake += Rewire;
	}

	[MenuItem("Tools/Ship/Build Geometry Nodes ship prefab")]
	public static void BuildFromMenu() => Debug.Log(Build());

	public static string Build()
	{
		StringBuilder log = new StringBuilder();
		GeometryGraph graph = GeometryNodesExamples.CreateGraphAt(GraphPath, ShipGraph.Build);
		AssetDatabase.SaveAssets();
		if (!File.Exists(PrefabPath))
		{
			AssetDatabase.CopyAsset(SourcePath, PrefabPath);
			log.AppendLine("copied " + SourcePath);
		}

		GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
		try
		{
			// Out with the model and what hangs on it; in with the graph, where the model sat (its origin between the
			// skids at ground level, 3 m under the ship's origin; the graph's frame is the model's)
			foreach (string name in new[] { ModelName, "Ladder", "Iris Door" })
			{
				Transform old = root.transform.Find(name);
				if (old)
				{
					Object.DestroyImmediate(old.gameObject);
				}
			}

			GameObject model = new GameObject(ModelName) { layer = root.layer };
			model.transform.SetParent(root.transform, false);
			model.transform.localPosition = new Vector3(0, -3, 0);
			GeometryGraphRenderer renderer = model.AddComponent<GeometryGraphRenderer>();
			renderer.graph = graph;
			renderer.materials = new System.Collections.Generic.List<Material>
			{
				null, AssetDatabase.LoadAssetAtPath<Material>(ShipGraph.WindowMaterialPath), AssetDatabase.LoadAssetAtPath<Material>(ShipGraph.WindowInsideMaterialPath),
			};
			renderer.SyncParameters();
			GeometryBaking.BakeInContents(renderer, PrefabPath, root.transform);
			log.AppendLine($"baked: {renderer.savedPieces.Count} moving pieces, {renderer.savedBake.GetComponentsInChildren<Collider>(true).Length} colliders");
			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			log.AppendLine("saved " + PrefabPath);
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(root);
		}

		return log.ToString();
	}

	/// After the ship's graph is baked (any route): colliders on the ship's layer and physics material, then the
	/// game's parts wired to the new anchors (the old ones went with the old bake)
	private static void Rewire(GeometryGraphRenderer renderer)
	{
		Ship ship = renderer.GetComponentInParent<Ship>(true);
		if (!ship || !renderer.savedBake)
		{
			return;
		}
		int layer = ship.gameObject.layer;
		PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ShipStationsBuilder.PhysicsMaterialPath);
		foreach (Transform t in renderer.savedBake.GetComponentsInChildren<Transform>(true))
		{
			t.gameObject.layer = layer;
		}
		foreach (Collider c in renderer.savedBake.GetComponentsInChildren<Collider>(true))
		{
			if (!c.isTrigger)
			{
				c.sharedMaterial = material;
			}
		}
		StringBuilder log = new StringBuilder();
		ShipStationsBuilder.Wire(ship.transform, renderer.savedBake, ship, layer, log, renderer);
		Debug.Log("Geometry Nodes ship wired:\n" + log);
	}
}
