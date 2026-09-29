using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// Fits the four-station ship (Assets/Graphics/Models/Ship/Ship.fbx, built by build_ship.py) into the ship prefab:
/// swaps Lague's model instance for the new one, turns the COL_ meshes into convex colliders on the ship's layer and
/// physics material, drops the interior colliders the old model needed, and adds the iris door, the gangplank, the
/// station seats and the door controls. The old prefab is copied to "Space Ship (Lague)" first, so the old ship can
/// be put back by swapping the scene's instance. Re-run after re-exporting the model: everything it adds is found by
/// name and rebuilt.
public static class ShipStationsBuilder
{
	private const string PrefabPath = "Assets/Prefabs/Space Ship.prefab";
	private const string BackupPath = "Assets/Prefabs/Space Ship (Lague).prefab";
	private const string ModelPath = "Assets/Graphics/Models/Ship/Ship.fbx";
	private const string MaterialFolder = "Assets/Graphics/Models/Ship Mat";
	private const string PhysicsMaterialPath = "Assets/Prefabs/Spaceship.physicMaterial";
	private const string ModelName = "Ship Model";

	[MenuItem("Tools/Ship/Build four-station ship prefab")]
	public static void BuildFromMenu() => Debug.Log(Build());

	public static string Build()
	{
		var log = new StringBuilder();
		if (!File.Exists(BackupPath))
		{
			AssetDatabase.CopyAsset(PrefabPath, BackupPath);
			log.AppendLine("backed up the old prefab to " + BackupPath);
		}

		EnsureMaterials(log);
		var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
		importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
		importer.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
		importer.SaveAndReimport();
		var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
		var physicsMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMaterialPath);

		var root = PrefabUtility.LoadPrefabContents(PrefabPath);
		try
		{
			var ship = root.GetComponent<Ship>();
			var layer = root.layer;

			// Out with Lague's model instance and the colliders that were shaped for its interior
			foreach (var name in new[] { "Spaceship", ModelName, "Iris Door" })
			{
				var old = root.transform.Find(name);
				if (old) Object.DestroyImmediate(old.gameObject);
			}

			var colliders = root.transform.Find("Collider");
			foreach (var name in new[] { "Floor", "Floor (1)", "Box", "Seat", "Hatch button" })
			{
				var old = colliders.Find(name);
				if (old) Object.DestroyImmediate(old.gameObject);
			}

			// The dish moved 2.3 m forward to clear the tank housing; its collider goes with it
			var antenna = colliders.Find("Antenna");
			if (antenna) antenna.localPosition = new Vector3(antenna.localPosition.x, 1.1f, antenna.localPosition.z);
			var interactables = root.transform.Find("Interactables");
			var hatchControl = interactables.Find("Hatch control");
			if (hatchControl) Object.DestroyImmediate(hatchControl.gameObject);

			// In with the new model, where the old one sat (its origin is between the skids at ground level, 3 m
			// under the ship's origin)
			var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
			model.name = ModelName;
			model.transform.localPosition = new Vector3(0, -3, 0);
			// The importer's axis conversion lives in the root node's rotation (Blender's Z up to Unity's Y): keep it
			model.transform.localRotation = modelAsset.transform.localRotation;
			model.transform.localScale = Vector3.one;
			var count = 0;
			foreach (var t in model.GetComponentsInChildren<Transform>(true))
			{
				t.gameObject.layer = layer;
				if (!t.name.StartsWith("COL_")) continue;
				var renderer = t.GetComponent<MeshRenderer>();
				if (renderer) renderer.enabled = false;
				var filter = t.GetComponent<MeshFilter>();
				if (!filter || !filter.sharedMesh) continue;
				var collider = t.GetComponent<MeshCollider>();
				if (!collider) collider = t.gameObject.AddComponent<MeshCollider>();
				collider.sharedMesh = filter.sharedMesh;
				collider.convex = true;
				collider.sharedMaterial = physicsMaterial;
				count++;
			}

			log.AppendLine($"{count} COL_ meshes made convex colliders");

			// The iris door, at the centre of its ring (the mean of the blade pivots)
			var pivots = model.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("IrisPivot_")).OrderBy(t => int.Parse(t.name.Substring(t.name.LastIndexOf('_') + 1))).ToArray();
			var tail = Find(model.transform, "Tail_D");
			var doorObject = new GameObject("Iris Door");
			doorObject.layer = layer;
			doorObject.transform.SetParent(tail, false);
			doorObject.transform.position = pivots.Aggregate(Vector3.zero, (a, p) => a + p.position) / pivots.Length;
			doorObject.transform.rotation = root.transform.rotation;
			var door = doorObject.AddComponent<IrisDoor>();
			door.pivots = pivots;
			door.blocker = Find(model.transform, "COL_Door").GetComponent<Collider>();
			ship.door = door;
			ship.hatch = null;
			log.AppendLine($"iris door: {pivots.Length} blades, centre {root.transform.InverseTransformPoint(doorObject.transform.position):F2} in ship space");

			// The gangplank
			var plankObject = new GameObject("Gangplank");
			plankObject.layer = layer;
			plankObject.transform.SetParent(tail, false);
			var plank = plankObject.AddComponent<Gangplank>();
			plank.pivot = Find(model.transform, "PlankPivot_D");
			plank.cradle = Find(model.transform, "PlankCradle_D");
			plank.deployedPoint = Find(model.transform, "PlankDep");
			plank.stowedPoint = Find(model.transform, "PlankStow");
			plank.sections = Enumerable.Range(0, 4).Select(k => Find(model.transform, "Plank_D_" + k)).ToArray();
			log.AppendLine("gangplank: hinge deployed at " + root.transform.InverseTransformPoint(plank.deployedPoint.position).ToString("F2") + ", stowed at " + root.transform.InverseTransformPoint(plank.stowedPoint.position).ToString("F2"));

			// The stations: trigger zones on the model's Zone_ empties, seats on the Seat_ points
			foreach (var (name, kind) in new[] { ("Telescope", ShipStation.Kind.Telescope), ("Comms", ShipStation.Kind.Communications), ("Engineering", ShipStation.Kind.Engineering) })
			{
				var zone = Find(model.transform, "Zone_" + name);
				var seat = Find(model.transform, "Seat_" + name + "_Point");
				var box = zone.GetComponent<BoxCollider>();
				if (!box) box = zone.gameObject.AddComponent<BoxCollider>();
				box.isTrigger = true;
				box.size = new Vector3(1.6f, 1.6f, 2.2f);   // the zone's local z is up
				var station = zone.GetComponent<ShipStation>();
				if (!station) station = zone.gameObject.AddComponent<ShipStation>();
				station.kind = kind;
				// The model's empties keep Blender's axes (Z up, -Y the way they face), so the seat gets a child turned
				// into Unity's convention: forward at the console, up the ship's up
				var seatChild = seat.Find("Seat");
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
				var facing = root.transform.InverseTransformDirection(seatChild.forward);
				log.AppendLine($"{name}: seat at {root.transform.InverseTransformPoint(seat.position):F2}, facing {facing:F2}");
			}

			// The door's controls: inside by the engineering bench, outside under the tail, and at the plank's foot
			foreach (var (name, size) in new[] { ("Zone_DoorInside", new Vector3(1.6f, 1.6f, 2.2f)), ("Zone_DoorOutside", new Vector3(3, 3, 2.6f)), ("Zone_DoorPlank", new Vector3(2.5f, 2.5f, 2.5f)) })
			{
				var zone = Find(model.transform, name);
				var box = zone.GetComponent<BoxCollider>();
				if (!box) box = zone.gameObject.AddComponent<BoxCollider>();
				box.isTrigger = true;
				box.size = size;
				if (!zone.GetComponent<DoorButton>()) zone.gameObject.AddComponent<DoorButton>().interactMessage = "#set from script#";
			}

			// The windscreen Ship hides while piloting, now the new model's
			ship.window = Find(model.transform, "Front Window").gameObject;
			if (!root.GetComponent<ShipModules>()) root.AddComponent<ShipModules>();
			var beds = model.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Bed_"));
			log.AppendLine($"{beds} cat beds");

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

	/// The materials the interior adds to Lague's set: a console screen and the cat shelves' netting, in the same
	/// shader as the hull
	private static void EnsureMaterials(StringBuilder log)
	{
		var hull = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Hull.mat");
		foreach (var (name, colour, emission) in new[] { ("Screen", new Color(0.05f, 0.09f, 0.14f), new Color(0.10f, 0.35f, 0.55f)), ("Netting", new Color(0.82f, 0.82f, 0.80f), Color.black) })
		{
			var path = MaterialFolder + "/" + name + ".mat";
			if (AssetDatabase.LoadAssetAtPath<Material>(path)) continue;
			var material = hull ? new Material(hull) : new Material(Shader.Find("Standard"));
			material.color = colour;
			if (emission != Color.black)
			{
				material.EnableKeyword("_EMISSION");
				material.SetColor("_EmissionColor", emission);
			}

			AssetDatabase.CreateAsset(material, path);
			log.AppendLine("created " + path);
		}
	}

	private static Transform Find(Transform root, string name)
	{
		var found = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
		if (!found) throw new System.Exception("no " + name + " in the model");
		return found;
	}
}
