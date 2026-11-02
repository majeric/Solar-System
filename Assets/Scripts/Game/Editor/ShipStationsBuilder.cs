using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// Fits the four-station ship (Assets/Graphics/Models/Ship/Ship.fbx, built by build_ship.py) into the ship prefab:
/// swaps Lague's model instance for the new one, turns the COL_ meshes into convex colliders on the ship's layer and
/// physics material, drops the interior colliders the old model needed, and adds the iris door, the ladder, the
/// station seats and the door controls. The old prefab is copied to "Space Ship (Lague)" first, so the old ship can
/// be put back by swapping the scene's instance. Re-run after re-exporting the model: everything it adds is found by
/// name and rebuilt.
public static class ShipStationsBuilder
{
	private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

	private const string PrefabPath = "Assets/Prefabs/Space Ship.prefab";
	private const string BackupPath = "Assets/Prefabs/Space Ship (Lague).prefab";
	private const string ModelPath = "Assets/Graphics/Models/Ship/Ship.fbx";
	public const string MaterialFolder = "Assets/Graphics/Models/Ship Mat";
	public const string PhysicsMaterialPath = "Assets/Prefabs/Spaceship.physicMaterial";
	private const string ModelName = "Ship Model";

	[MenuItem("Tools/Ship/Build four-station ship prefab")]
	public static void BuildFromMenu() => Debug.Log(Build());

	public static string Build()
	{
		StringBuilder log = new StringBuilder();
		if (!File.Exists(BackupPath))
		{
			AssetDatabase.CopyAsset(PrefabPath, BackupPath);
			log.AppendLine("backed up the old prefab to " + BackupPath);
		}

		EnsureMaterials(log);
		ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
		importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
		importer.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
		importer.SaveAndReimport();
		GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
		PhysicsMaterial physicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMaterialPath);

		GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
		try
		{
			Ship ship = root.GetComponent<Ship>();
			int layer = root.layer;

			// Out with Lague's model instance and the colliders that were shaped for its interior
			foreach (string name in new[] { "Spaceship", ModelName, "Iris Door", "Ladder" })
			{
				Transform old = root.transform.Find(name);
				if (old)
				{
					Object.DestroyImmediate(old.gameObject);
				}
			}

			Transform colliders = root.transform.Find("Collider");
			foreach (string name in new[] { "Floor", "Floor (1)", "Box", "Seat", "Hatch button" })
			{
				Transform old = colliders.Find(name);
				if (old)
				{
					Object.DestroyImmediate(old.gameObject);
				}
			}

			// The dish moved 2.3 m forward to clear the tank housing; its collider goes with it
			Transform antenna = colliders.Find("Antenna");
			if (antenna)
			{
				antenna.localPosition = new Vector3(antenna.localPosition.x, 1.1f, antenna.localPosition.z);
			}
			Transform interactables = root.transform.Find("Interactables");
			Transform hatchControl = interactables.Find("Hatch control");
			if (hatchControl)
			{
				Object.DestroyImmediate(hatchControl.gameObject);
			}

			// In with the new model, where the old one sat (its origin is between the skids at ground level, 3 m
			// under the ship's origin)
			GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
			model.name = ModelName;
			model.transform.localPosition = new Vector3(0, -3, 0);
			// The importer's axis conversion lives in the root node's rotation (Blender's Z up to Unity's Y): keep it
			model.transform.localRotation = modelAsset.transform.localRotation;
			model.transform.localScale = Vector3.one;
			int count = 0;
			foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
			{
				t.gameObject.layer = layer;
				if (!t.name.StartsWith("COL_"))
				{
					continue;
				}
				MeshRenderer renderer = t.GetComponent<MeshRenderer>();
				if (renderer)
				{
					renderer.enabled = false;
				}
				MeshFilter filter = t.GetComponent<MeshFilter>();
				if (!filter || !filter.sharedMesh)
				{
					continue;
				}
				MeshCollider collider = t.GetComponent<MeshCollider>();
				if (!collider)
				{
					collider = t.gameObject.AddComponent<MeshCollider>();
				}
				collider.sharedMesh = filter.sharedMesh;
				collider.convex = true;
				collider.sharedMaterial = physicsMaterial;
				count++;
			}

			log.AppendLine($"{count} COL_ meshes made convex colliders");

			Wire(root.transform, model.transform, ship, layer, log);
			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			log.AppendLine("saved " + PrefabPath);
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(root);
		}

		AssetDatabase.SaveAssets();
		return log.ToString();
	}

	/// Wires the game's parts to the model's named empties and colliders under model: the iris door, the ladder, the
	/// stations' zones and seats, the door's buttons and panels, and the windscreen. Shared with the Geometry Nodes
	/// ship, whose bake makes the same names (graph: its renderer, which the door and ladder then drive).
	public static void Wire(Transform root, Transform model, Ship ship, int layer, StringBuilder log, GeometryNodes.GeometryGraphRenderer graph = null)
	{
		// The iris door, at the centre of its ring (the mean of the blade pivots)
		Transform[] pivots = model.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("IrisPivot_")).OrderBy(t => int.Parse(t.name.Substring(t.name.LastIndexOf('_') + 1))).ToArray();
		Transform tail = Find(model, "Tail_D");
		GameObject doorObject = new GameObject("Iris Door");
		doorObject.layer = layer;
		doorObject.transform.SetParent(tail, false);
		doorObject.transform.position = pivots.Aggregate(Vector3.zero, (a, p) => a + p.position) / pivots.Length;
		doorObject.transform.rotation = root.rotation;
		IrisDoor door = doorObject.AddComponent<IrisDoor>();
		door.pivots = pivots;
		door.blocker = Find(model, "COL_Door").GetComponent<Collider>();
		door.graph = graph;
		ship.door = door;
		ship.hatch = null;
		log.AppendLine($"iris door: {pivots.Length} blades, centre {root.InverseTransformPoint(doorObject.transform.position):F2} in ship space");

		// The ladder, hung from the porch's aft edge (the model's LadderTop empty) and built from code in the ship's
		// own materials; it lives at the ship's root, in the ship's frame
		Transform oldLadder = root.Find("Ladder");
		if (oldLadder)
		{
			Object.DestroyImmediate(oldLadder.gameObject);
		}
		GameObject ladderObject = new GameObject("Ladder");
		ladderObject.layer = layer;
		ladderObject.transform.SetParent(root.transform, false);
		Ladder ladder = ladderObject.AddComponent<Ladder>();
		ladder.graph = graph;
		ladder.top = Find(model, "LadderTop");
		ladder.footZone = Find(model, "Zone_DoorLadder");
		ladderObject.transform.SetPositionAndRotation(ladder.top.position, root.rotation);
		if (graph)
		{
			// The graph's ladder is drawn at the ship's scale: its sections, overlap and the foot's step with it (its width
			// is a person's, ShipGraph.LadderPart)
			float k = Heliopause.GeometryNodes.ShipGraph.ShipScale;
			ladder.sectionLength = Heliopause.GeometryNodes.ShipGraph.LadderSection * k;
			ladder.overlap = 0.25f * k;
			ladder.footClearance = 0.4f * k;
		}
		ladder.railMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Hull Support.mat");
		ladder.rungMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Dark.mat");
		log.AppendLine("ladder: hung at " + root.InverseTransformPoint(ladder.top.position).ToString("F2") + ", up to " + ladder.MaxLength.ToString("F1") + " m");

		// The stations: trigger zones on the model's Zone_ empties, seats on the Seat_ points
		foreach ((string name, ShipStation.Kind kind) in new[] { ("Telescope", ShipStation.Kind.Telescope), ("Comms", ShipStation.Kind.Navigation), ("Engineering", ShipStation.Kind.Engineering) })
		{
			Transform zone = Find(model, "Zone_" + name);
			Transform seat = Find(model, "Seat_" + name + "_Point");
			BoxCollider box = zone.GetComponent<BoxCollider>();
			if (!box)
			{
				box = zone.gameObject.AddComponent<BoxCollider>();
			}
			box.isTrigger = true;
			box.size = new Vector3(1.6f, 1.6f, 2.2f);   // the zone's local z is up
			ShipStation station = zone.GetComponent<ShipStation>();
			if (!station)
			{
				station = zone.gameObject.AddComponent<ShipStation>();
			}
			station.kind = kind;
			// The model's empties keep Blender's axes (Z up, -Y the way they face), so the seat gets a child turned
			// into Unity's convention: forward at the console, up the ship's up
			Transform seatChild = seat.Find("Seat");
			if (!seatChild)
			{
				seatChild = new GameObject("Seat").transform;
				seatChild.SetParent(seat, false);
				seatChild.gameObject.layer = layer;
			}

			seatChild.rotation = Quaternion.LookRotation(-seat.up, seat.forward);
			station.seatPoint = seatChild;
			station.ship = ship;
			station.interactMessage = "#set from script#";
			Vector3 facing = root.InverseTransformDirection(seatChild.forward);
			log.AppendLine($"{name}: seat at {root.InverseTransformPoint(seat.position):F2}, facing {facing:F2}");
		}

		// The door's controls: inside beside the door, on the porch, under the tail, and at the ladder's foot. The
		// zones are kept apart by more than the astronaut's width: a press heard in two zones toggles the door twice.
		// Their sizes are in metres (the graph ship's empties are drawn at its scale), the half-size ship's 0.7 of the
		// full-size ship's, so they stay apart
		float zoneSize = graph ? 0.7f : 1f;
		foreach ((string name, Vector3 size) in new[] { ("Zone_DoorInside", new Vector3(2, 1.5f, 2.2f)), ("Zone_DoorPorch", new Vector3(2.4f, 1, 2.2f)), ("Zone_DoorOutside", new Vector3(3, 3, 2.6f)), ("Zone_DoorLadder", new Vector3(2.5f, 2.5f, 2.5f)) })
		{
			Transform zone = Find(model, name);
			BoxCollider box = zone.GetComponent<BoxCollider>();
			if (!box)
			{
				box = zone.gameObject.AddComponent<BoxCollider>();
			}
			box.isTrigger = true;
			box.size = size * zoneSize * InShip(root, zone);
			if (!zone.GetComponent<DoorButton>())
			{
				zone.gameObject.AddComponent<DoorButton>().interactMessage = "#set from script#";
			}
		}

		// Their panels (the ladder's foot panel is the ladder's own): plates with two buttons, on the model's
		// Panel_ empties, facing the way the empty's name says in the ship's frame
		Material plate = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Dark.mat");
		Material button = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Hull Support.mat");
		foreach ((string name, Vector3 facing) in new[] { ("Panel_DoorInside", Vector3.forward), ("Panel_DoorPorch", Vector3.back) })
		{
			Transform point = Find(model, name);
			GameObject panelObject = new GameObject("Door Panel");
			panelObject.layer = layer;
			panelObject.transform.SetParent(point, false);
			panelObject.transform.SetPositionAndRotation(point.position, root.rotation * Quaternion.LookRotation(facing, Vector3.up));
			// A person's size, whatever the ship's empties are drawn at
			panelObject.transform.localScale = Vector3.one * InShip(root, point);
			DoorPanel panel = panelObject.AddComponent<DoorPanel>();
			panel.plateMaterial = plate;
			panel.buttonMaterial = button;
		}

		// The windscreen Ship hides while piloting, now the new model's
		ship.window = Find(model, "Front Window").gameObject;
		if (!root.GetComponent<ShipModules>())
		{
			root.gameObject.AddComponent<ShipModules>();
		}
		int beds = model.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Bed_"));
		log.AppendLine($"{beds} cat beds");
	}

	/// The materials the interior adds to Lague's set: a console screen and the cat shelves' netting, in the same
	/// shader as the hull
	private static void EnsureMaterials(StringBuilder log)
	{
		Material hull = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Hull.mat");
		foreach ((string name, Color colour, Color emission) in new[] { ("Screen", new Color(0.05f, 0.09f, 0.14f), new Color(0.10f, 0.35f, 0.55f)), ("Netting", new Color(0.82f, 0.82f, 0.80f), Color.black) })
		{
			string path = MaterialFolder + "/" + name + ".mat";
			if (AssetDatabase.LoadAssetAtPath<Material>(path))
			{
				continue;
			}
			Material material = hull ? new Material(hull) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
			material.color = colour;
			if (emission != Color.black)
			{
				material.EnableKeyword("_EMISSION");
				material.SetColor(EmissionColorId, emission);
			}

			AssetDatabase.CreateAsset(material, path);
			log.AppendLine("created " + path);
		}
	}

	/// What undoes a transform's scale within the ship (the graph ship's empties are drawn at its scale): sizes given in
	/// the ship's metres, times this, are those metres under it
	private static float InShip(Transform root, Transform under) => root.lossyScale.x / Mathf.Max(0.0001f, under.lossyScale.x);

	private static Transform Find(Transform root, string name)
	{
		Transform found = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
		if (!found)
		{
			throw new System.Exception("no " + name + " in the model");
		}
		return found;
	}
}
