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
	/// The floodlights' brightness by night (ShipLights.nightIntensity; the shuttles keep its 9)
	public const float NightFloodlights = 4.5f;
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
			model.transform.localPosition = new Vector3(0, -3 * ShipGraph.ShipScale, 0);
			FitToScale(root.transform, log);
			GeometryGraphRenderer renderer = model.AddComponent<GeometryGraphRenderer>();
			renderer.graph = graph;
			renderer.materials = new System.Collections.Generic.List<Material>
			{
				null, AssetDatabase.LoadAssetAtPath<Material>(ShipGraph.WindowMaterialPath), AssetDatabase.LoadAssetAtPath<Material>(ShipGraph.WindowInsideMaterialPath),
			};
			renderer.SyncParameters();
			GeometryBaking.BakeInContents(renderer, PrefabPath, root.transform);
			log.AppendLine($"baked: {renderer.savedPieces.Count} moving pieces, {renderer.savedBake.GetComponentsInChildren<Collider>(true).Length} colliders");
			// Two floodlights under the front of the hull, lighting the ground ahead and below (Majeric, 2026-10-07)
			log.AppendLine(ShipFloodlights.Add(root.transform, model.transform, new[] { (-0.7f, 3.2f), (0.7f, 3.2f) }, 35, 45, 80));
			// At half the shuttles' brightness by night (Majeric, 2026-12-03: "tone down the flood lights on the jalopy by
			// half. they are just blowing out the light everywhere it goes")
			root.GetComponent<ShipLights>().nightIntensity = NightFloodlights;
			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			log.AppendLine("saved " + PrefabPath);
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(root);
		}

		return log.ToString();
	}

	/// The prefab's own parts at the ship's scale (ShipGraph.ShipScale, 2026-10-06), from the four-station prefab's
	/// places so a rebuild doesn't shrink them again: the hull's colliders and the flight controls' zone scaled about the
	/// ship's origin, the lights and view points moved in (the cabin light's reach with them), and the pilot's seat
	/// point on the pilot's chair, which keeps a person's size: at the seated eye, 1.17 m over the floor
	private static void FitToScale(Transform root, StringBuilder log)
	{
		float k = ShipGraph.ShipScale;
		GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
		foreach (string name in new[] { "Collider", "Interactables", "Light", "Spot Light", "View Point", "Landing View Point" })
		{
			Transform from = source.transform.Find(name), to = root.Find(name);
			if (!from || !to)
			{
				continue;
			}
			to.localPosition = from.localPosition * k;
			if (name is "Collider" or "Interactables")
			{
				to.localScale = from.localScale * k;
			}
			Light light = to.GetComponent<Light>();
			if (light && light.type == LightType.Point)
			{
				light.range = from.GetComponent<Light>().range * k;
			}
			// (the headlight, a spot light, takes priority with the floodlights while the ship's flown: ShipLights)
			if (light && light.type == LightType.Spot)
			{
				light.renderMode = LightRenderMode.Auto;
			}
		}
		// The hull's lower side slabs lengthened along their slant to overlap the upper ones: between them a band of the
		// walls 0.12 m high had no collider, and ShipCabin's rays out of the cabin through it found no wall, so a passenger
		// at chest height by the wall with the door open counted as outside (network tests, 2026-10-06)
		foreach (string slab in new[] { "Collider/Hull (2)", "Collider/Hull (4)" })
		{
			Transform from = source.transform.Find(slab), to = root.Find(slab);
			if (from && to)
			{
				to.localScale = from.localScale + new Vector3(0.7f, 0, 0);
			}
		}
		Transform seat = root.Find("Pilot Seat");
		if (seat)
		{
			Vector3 eye = ShipGraph.PilotChairAt(new Vector3(ShipGraph.PilotSeatX, ShipGraph.FloorTop + 1.17f, ShipGraph.PilotCushionZ));
			seat.localPosition = eye + new Vector3(0, -3 * k, 0);
		}
		log.AppendLine($"fitted to the ship's scale {k}");
	}

	/// After the ship's graph is baked (any route): colliders on the ship's layer and physics material, then the
	/// game's parts wired to the new anchors (the old ones went with the old bake)
	private static void Rewire(GeometryGraphRenderer renderer)
	{
		Ship ship = renderer.GetComponentInParent<Ship>(true);
		if (!ship || !ship.crewShip || !renderer.savedBake)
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
