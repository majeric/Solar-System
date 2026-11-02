using System.Collections.Generic;
using System.Text;
using GeometryNodes;
using GeometryNodes.Editor;
using Heliopause.GeometryNodes;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Builds the shuttle's prefab (Assets/Prefabs/Shuttle.prefab) from its graph (Majeric, 2026-10-05: "Lets get this ship
/// working. I want to test it"): a Ship flown as the jalopy is (its handling copied from the jalopy's) but not the crew's
/// ship, the baked graph with its glass and glow materials, the box colliders in ShuttleGraph.Colliders, the pilot's
/// seat and flight controls, and the iris's control (ShuttleIris). Tools > Shuttle > Build shuttle prefab; Place beside
/// the crew's ship puts one in the open scene, parked on the ground beside the jalopy.
public static class ShuttleBuilder
{
	public const string PrefabPath = "Assets/Prefabs/Shuttle.prefab";
	public const string GraphPath = "Assets/Graphics/Models/Shuttle/Shuttle Graph.asset";
	private const string JalopyPath = "Assets/Prefabs/Space Ship (Geometry).prefab";
	private const string GlassPath = "Assets/Graphics/Materials/Shuttle/Shuttle Glass.mat";
	/// The canopy's inside faces: the same glass, matt, so the sky isn't mirrored inside the cockpit (Majeric, 2026-10-06)
	private const string GlassInsidePath = "Assets/Graphics/Materials/Shuttle/Shuttle Glass Inside.mat";
	private const string GlowPath = "Assets/Graphics/Materials/Shuttle/Shuttle Glow.mat";

	[MenuItem("Tools/Shuttle/Build shuttle prefab")]
	public static void BuildFromMenu() => Debug.Log(Build());

	public static string Build()
	{
		StringBuilder log = new StringBuilder();
		GeometryGraph graph = GeometryNodesExamples.CreateGraphAt(GraphPath, ShuttleGraph.Build);
		AssetDatabase.SaveAssets();
		GameObject jalopy = AssetDatabase.LoadAssetAtPath<GameObject>(JalopyPath);
		Ship jalopyShip = jalopy.GetComponent<Ship>();
		PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ShipStationsBuilder.PhysicsMaterialPath);
		Material glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);

		GameObject root = new GameObject("Shuttle") { layer = jalopy.layer };
		try
		{
			EditorUtility.CopySerialized(jalopy.GetComponent<Rigidbody>(), root.AddComponent<Rigidbody>());
			Ship ship = root.AddComponent<Ship>();
			CopyHandling(jalopyShip, ship);
			ship.crewShip = false;
			// Sleeker than the jalopy: its wings carry it (WingLift), and a third of the jalopy's air drag lets it reach
			// flying speed (with 22 m/s² of thrust it tops out near 150 m/s in sea-level air)
			ship.airDamping = 0.15f;
			// The afterburner (Shift): three times the main engines' thrust, a real light in each exhaust while it burns
			ship.afterburner = 3;
			GameObject burners = Child(root, "Afterburner Lights", Vector3.zero);
			List<Light> lights = new List<Light>();
			foreach (float side in new[] { -1f, 1f })
			{
				Light flame = Child(burners, side < 0 ? "Left exhaust" : "Right exhaust", new Vector3(side * 1.68f, 2.5f, -4.9f)).AddComponent<Light>();
				flame.type = LightType.Point;
				flame.color = new Color(1f, 0.58f, 0.28f);
				flame.range = 10;
				flame.intensity = 0;
				flame.shadows = LightShadows.None;
				flame.enabled = false;
				lights.Add(flame);
			}
			burners.AddComponent<ShuttleBurnerLights>().lights = lights.ToArray();
			root.AddComponent<WingLift>();
			// The debug jump (J), as the jalopy has it (its settings, when its prefab carries one: the scene's may add it)
			OrbitTeleport jump = root.AddComponent<OrbitTeleport>();
			if (jalopy.GetComponent<OrbitTeleport>())
			{
				EditorUtility.CopySerialized(jalopy.GetComponent<OrbitTeleport>(), jump);
			}
			root.AddComponent<ShuttleBerth>();

			GameObject model = Child(root, "Shuttle Model", Vector3.zero);
			GeometryGraphRenderer renderer = model.AddComponent<GeometryGraphRenderer>();
			renderer.graph = graph;
			renderer.materials = new List<Material> { null, glass, AssetDatabase.LoadAssetAtPath<Material>(GlassInsidePath), AssetDatabase.LoadAssetAtPath<Material>(GlowPath) };
			renderer.SyncParameters();

			GameObject colliders = Child(root, "Colliders", Vector3.zero);
			BoxCollider iris = null;
			foreach ((string name, Vector3 centre, Vector3 size) in ShuttleGraph.Colliders)
			{
				BoxCollider box = Child(colliders, name, centre).AddComponent<BoxCollider>();
				box.size = size;
				box.sharedMaterial = material;
				if (name == "COL_Iris")
				{
					iris = box;
				}
			}
			log.AppendLine($"{ShuttleGraph.Colliders.Length} colliders");

			// The pilot's seat: the seated camera, and the zone round the seat whose F flies the shuttle
			Transform seat = Child(root, "Pilot Seat", ShuttleGraph.EyePoint).transform;
			ship.pilotSeatPoint = seat;
			ship.camViewPoint = seat;
			GameObject controls = Child(root, "Flight controls", new Vector3(0, ShuttleGraph.AxisHeight + ShuttleGraph.FloorY + 0.8f, ShuttleGraph.SeatZ));
			Trigger(controls, new Vector3(1.4f, 1.6f, 1.8f));
			Interactable flight = controls.AddComponent<Interactable>();
			flight.interactMessage = "Press F to fly the shuttle";
			flight.interactEvent = new UnityEngine.Events.UnityEvent();
			UnityEventTools.AddPersistentListener(flight.interactEvent, ship.TogglePiloting);
			flight.aimPoint = seat;
			ship.flightControls = flight;

			// The iris's control: its zone reaches both sides of the door
			GameObject door = Child(root, "Iris controls", ShuttleGraph.DoorCentre + new Vector3(0, ShuttleGraph.AxisHeight, 0));
			Trigger(door, new Vector3(2.4f, 2.4f, 3.2f));
			// The ship's door is the iris (its centre), for docking, the cabin's air and the docking view
			ship.hatch = Child(root, "Iris", ShuttleGraph.DoorCentre + new Vector3(0, ShuttleGraph.AxisHeight, 0)).transform;
			ship.hatchAngle = 0;
			// The boarding stair, out only while parked on the ground
			ShuttleStair stair = root.AddComponent<ShuttleStair>();
			stair.model = renderer;
			stair.steps = System.Array.FindAll(colliders.GetComponentsInChildren<BoxCollider>(), c => c.name.StartsWith("COL_Step"));
			stair.dockSill = System.Array.Find(colliders.GetComponentsInChildren<BoxCollider>(), c => c.name == "COL_Dock_Sill");
			stair.dockSill.enabled = false;
			ShuttleIris control = door.AddComponent<ShuttleIris>();
			control.model = renderer;
			control.doorCollider = iris;
			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
		}
		finally
		{
			Object.DestroyImmediate(root);
		}

		// The graph baked into the prefab (its meshes saved with it), on the shuttle's layer
		GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
		try
		{
			GeometryGraphRenderer renderer = contents.GetComponentInChildren<GeometryGraphRenderer>();
			GeometryBaking.BakeInContents(renderer, PrefabPath, contents.transform);
			foreach (Transform t in renderer.savedBake.GetComponentsInChildren<Transform>(true))
			{
				t.gameObject.layer = contents.layer;
			}
			log.AppendLine($"baked: {renderer.savedPieces.Count} moving pieces");
			// Two floodlights under the nose, lighting the ground ahead and below (Majeric, 2026-10-07)
			log.AppendLine(ShipFloodlights.Add(contents.transform, renderer.transform, new[] { (-0.45f, 1.9f), (0.45f, 1.9f) }, 30, 45, 80));
			PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
			log.AppendLine("saved " + PrefabPath);
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(contents);
		}

		return log.ToString();
	}

	/// Puts a shuttle in the open scene beside the crew's ship, side by side and facing the same way, set down on the
	/// ground found under that spot (offset along the jalopy's right, in metres). In play its ShuttleBerth sets it down
	/// beside the jalopy wherever the game starts it, so in the game scene (whose ground is built in play) this only puts
	/// it in the scene
	[MenuItem("Tools/Shuttle/Place beside the crew's ship")]
	public static void PlaceFromMenu() => Debug.Log(Place(24));

	public static string Place(float offset)
	{
		Ship main = Ship.Main;
		if (!main)
		{
			return "no crew's ship in the open scene";
		}
		foreach (Ship other in Object.FindObjectsByType<Ship>(FindObjectsSortMode.None))
		{
			if (!other.crewShip)
			{
				Undo.DestroyObjectImmediate(other.gameObject);
			}
		}

		Transform jalopy = main.transform;
		Vector3 up = jalopy.up;
		Vector3 above = jalopy.position + jalopy.right * offset + up * 30;
		GameObject shuttle = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), jalopy.parent ? jalopy.parent : null);
		Undo.RegisterCreatedObjectUndo(shuttle, "Place the shuttle");
		Vector3 at = jalopy.position + jalopy.right * offset;
		string ground = "no ground found: left level with the jalopy";
		if (Physics.Raycast(above, -up, out RaycastHit hit, 80, ~0, QueryTriggerInteraction.Ignore))
		{
			at = hit.point + up * 0.05f;
			ground = $"on {hit.collider.name}, {Vector3.Dot(hit.point - jalopy.position, up):F1} m from the jalopy's level";
		}
		shuttle.transform.SetPositionAndRotation(at, jalopy.rotation);
		EditorSceneManager.MarkSceneDirty(shuttle.scene);
		return $"shuttle placed {offset} m to the jalopy's right, {ground}";
	}

	/// The jalopy's handling and keys (everything but its parts, which are its own)
	private static void CopyHandling(Ship from, Ship to)
	{
		SerializedObject source = new SerializedObject(from);
		SerializedObject target = new SerializedObject(to);
		SerializedProperty p = source.GetIterator();
		bool enter = true;
		while (p.NextVisible(enter))
		{
			enter = false;
			if (p.name == "m_Script" || p.propertyType == SerializedPropertyType.ObjectReference && p.name != "inputSettings")
			{
				continue;
			}
			target.CopyFromSerializedProperty(p);
		}
		target.ApplyModifiedPropertiesWithoutUndo();
	}

	private static GameObject Child(GameObject parent, string name, Vector3 local)
	{
		GameObject child = new GameObject(name) { layer = parent.layer };
		child.transform.SetParent(parent.transform, false);
		child.transform.localPosition = local;
		return child;
	}

	private static void Trigger(GameObject zone, Vector3 size)
	{
		BoxCollider box = zone.AddComponent<BoxCollider>();
		box.isTrigger = true;
		box.size = size;
	}
}
