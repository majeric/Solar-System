using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Ada3D.Features.GeometryNodes;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Color = UnityEngine.Color;
using Material = UnityEngine.Material;
using Mesh = UnityEngine.Mesh;

/// Builds the Solarpunk Shuttle's prefab (Assets/Prefabs/Solarpunk Shuttle.prefab) from Majeric's own Ada3D model
/// (Majeric, 2026-11-11: "bring in my new Shuttle model as a 3rd ship. Set it up like the smaller shuttle"). The model's
/// graph is read straight out of the .ada3d document and run on Ada3D's engine here in the editor, with its own
/// inputs, and the meshes are saved with the prefab: the engine takes about half a second for the whole shuttle, too
/// slow for the game to run live. The iris and the boarding stair are baked apart, a row of frames each (ModelFrames),
/// so the doors still move as drawn. Everything else is set up as ShuttleBuilder sets up the smaller shuttle: a Ship
/// flown as the jalopy is, not the crew's, box colliders measured off the model (the hull as a hollow shell you walk
/// inside), the pilot's seat and flight controls, the iris (ShuttleIris) and stair (ShuttleStair) at the rear hatch,
/// the afterburner's real lights in the exhausts, floodlights under the nose, and a berth beside the crew's ship.
/// Tools > Solarpunk Shuttle. Change the model in Ada3D, save, then "Bring in a new model file..." builds again.
/// The Small Shuttle (Majeric, 2026-11-30: the one-seat shuttle "using some of the same geometry strategies" as this
/// one, "the same size and scale as the smaller 1 man ship") is the same graph drawn to the first shuttle's numbers by
/// tools/small-shuttle-ada3d.py, and is built here the same way (Tools > Small Shuttle), keeping the jalopy's mass.
public static class SolarpunkShuttleBuilder
{
	/// One Ada3D shuttle: its model document (and the object in it, named as the shuttle), and where its graph asset,
	/// baked meshes and prefab go
	public sealed class Model
	{
		public string Name;
		public string ModelPath;
		/// Mass grows with the hull's length squared from the jalopy's (the large shuttle); false keeps the jalopy's
		public bool MassFromLength;
		/// How far forward of the tail's last point the hatch's frame reaches (m): its door is the middle of what lies
		/// there. The Small Shuttle's cabin floor runs to its transom, so its window is the frame's own depth
		public float DoorDepth = 1.2f;
		/// The shuttle Heliopause &gt; Start Places puts on its pad (ShuttleBerth.followsStartPlaces); otherwise it berths
		/// beside the crew's ship with its iris open
		public bool FollowsStartPlaces;
		/// The door's opening (half its width) as a share of its frame's half width: the Small Shuttle's frame is a thin
		/// ring round a 2.2 m opening
		public float OpeningShare = 0.6f;
		public string PrefabPath => $"Assets/Prefabs/{Name}.prefab";
		public string GraphPath => $"Assets/Ada3D/{Name}.ada3dgraph";
		public string MeshesPath => $"Assets/Prefabs/{Name}.Baked/{Name} Meshes.asset";
	}

	public static readonly Model Solarpunk = new Model { Name = "Solarpunk Shuttle", ModelPath = "Assets/Ada3D/Solarpunk Shuttle.ada3d", MassFromLength = true };
	public static readonly Model Small = new Model { Name = "Small Shuttle", ModelPath = "Assets/Ada3D/Small Shuttle.ada3d", MassFromLength = false, DoorDepth = 0.5f, FollowsStartPlaces = true, OpeningShare = 0.8f };

	public static string PrefabPath => Solarpunk.PrefabPath;
	public static string ModelPath => Solarpunk.ModelPath;
	public static string GraphPath => Solarpunk.GraphPath;
	private const string JalopyPath = "Assets/Prefabs/Space Ship (Geometry).prefab";
	private const string GlassPath = "Assets/Graphics/Materials/Shuttle/Shuttle Glass.mat";
	private const string GlowPath = "Assets/Graphics/Materials/Shuttle/Shuttle Glow.mat";
	private const string RampInput = "Ramp Open", IrisInput = "Iris Open";
	/// How many steps the stair and the iris are baked in
	private const int StairFrames = 9, IrisFrames = 7;
	/// The smaller shuttle's hull length (m) and the jalopy's mass, which it shares: this one's mass grows with its
	/// hull's length squared (a shell, so with its skin rather than its volume)
	private const float SmallShuttleLength = 8.2f;
	/// The threshold's depth across the door (m): it reaches past the iris and the transom, so an airlock's collar meets it
	private const float ThresholdDepth = 0.34f;

	[MenuItem("Tools/Solarpunk Shuttle/Build the prefab")]
	public static void BuildFromMenu() => Debug.Log(Build());

	[MenuItem("Tools/Solarpunk Shuttle/Bring in a new model file...")]
	public static void ImportFromMenu() => Import(Solarpunk);

	[MenuItem("Tools/Small Shuttle/Build the prefab")]
	public static void BuildSmallFromMenu() => Debug.Log(Build(Small));

	[MenuItem("Tools/Small Shuttle/Bring in a new model file...")]
	public static void ImportSmallFromMenu() => Import(Small);

	private static void Import(Model model)
	{
		string file = EditorUtility.OpenFilePanel($"Majeric's {model.Name} (.ada3d)", "", "ada3d");
		if (string.IsNullOrEmpty(file))
		{
			return;
		}
		File.Copy(file, model.ModelPath, true);
		AssetDatabase.ImportAsset(model.ModelPath);
		Debug.Log(Build(model));
	}

	public static string Build() => Build(Solarpunk);

	public static string Build(Model model)
	{
		StringBuilder log = new StringBuilder();
		string asset = Ada3DDocumentGraph.ToGraphAsset(File.ReadAllText(model.ModelPath), model.Name, out string problem);
		if (asset == null)
		{
			return model.Name + ": " + problem;
		}
		// The graph as an asset beside its model, for the Ada3D Graph component and the engine's own Inspector
		File.WriteAllText(model.GraphPath, JsonNode.Parse(asset).ToJsonString());
		AssetDatabase.ImportAsset(model.GraphPath);

		string hatchPart = Ada3DDocumentGraph.PartTaking(asset, RampInput);
		if (hatchPart == null)
		{
			return $"{model.Name}: no part of the graph takes '{RampInput}'";
		}
		System.Func<HashSet<string>, bool> still = inputs => !inputs.Contains(RampInput) && !inputs.Contains(IrisInput);
		Piece whole = Piece.Run(asset);
		Piece body = Piece.Run(Ada3DDocumentGraph.Cut(asset, null, RampInput, still));
		Piece hull = Piece.Run(Ada3DDocumentGraph.Cut(asset, new[] { "Body" }, null, null));
		Piece hatch = Piece.Run(Ada3DDocumentGraph.Cut(asset, new[] { hatchPart }, RampInput, still));
		Piece cockpit = Piece.Run(Ada3DDocumentGraph.Cut(asset, new[] { "Cockpit" }, null, null));
		string stairGraph = Ada3DDocumentGraph.Cut(asset, new[] { hatchPart }, RampInput, inputs => inputs.Contains(RampInput));
		string irisGraph = Ada3DDocumentGraph.Cut(asset, new[] { hatchPart }, RampInput, inputs => inputs.Contains(IrisInput));
		log.AppendLine($"model: {whole.Triangles / 3} triangles, parts {string.Join(", ", Ada3DDocumentGraph.TopParts(asset))}; problems: {whole.Problem ?? "none"}");

		// The model's frame: Ada3D's nose looks down Unity's -z once the engine has turned it into Unity's numbers, so the
		// model is turned about its up (a turn, not a mirror) to face the ship's forward, and lifted onto its feet
		float feet = whole.Min.y;
		System.Func<Vector3, Vector3> toShip = p => new Vector3(-p.x, p.y - feet, -p.z);

		// Materials: Heliopause's look, as the smaller shuttle's (vertex colours from Majeric's materials, the Structure
		// material for the solid ones, the shuttle's own glass and glow shaders for the see-through and the lit)
		GraphAsset read = GraphAsset.Read(asset);
		Material structure = global::GeometryNodes.GeometryOutput.DefaultMaterial;
		Material glass = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
		Material glow = AssetDatabase.LoadAssetAtPath<Material>(GlowPath);
		List<(Color colour, int group)> slots = new List<(Color, int)>();
		foreach (string id in read.MaterialSlots)
		{
			GraphAssetMaterial m = read.Materials.Find(x => x.Id == id);
			if (m == null)
			{
				slots.Add((Color.white, 0));
			}
			else if (m.Color.Length > 3 && m.Color[3] < 0.99f)
			{
				slots.Add((new Color(m.Color[0], m.Color[1], m.Color[2], m.Color[3]), 1));
			}
			else if (m.Emissive[0] + m.Emissive[1] + m.Emissive[2] > 0)
			{
				slots.Add((new Color(m.Emissive[0], m.Emissive[1], m.Emissive[2], 1), 2));
			}
			else
			{
				slots.Add((new Color(m.Color[0], m.Color[1], m.Color[2], 1), 0));
			}
		}
		Material[] groupMaterials = { structure, glass, glow };

		// The meshes, saved in one asset beside the prefab
		Directory.CreateDirectory(Path.GetDirectoryName(model.MeshesPath));
		AssetDatabase.DeleteAsset(model.MeshesPath);
		Mesh bodyMesh = body.ToMesh($"{model.Name} Body", slots, out Material[] bodyMaterials, groupMaterials);
		AssetDatabase.CreateAsset(bodyMesh, model.MeshesPath);
		Mesh[] stair = Frames(model, stairGraph, RampInput, StairFrames, "Stair", slots, groupMaterials, out Material[] stairMaterials, out Piece stairOut);
		Mesh[] iris = Frames(model, irisGraph, IrisInput, IrisFrames, "Iris", slots, groupMaterials, out Material[] irisMaterials, out _);

		GameObject jalopy = AssetDatabase.LoadAssetAtPath<GameObject>(JalopyPath);
		Ship jalopyShip = jalopy.GetComponent<Ship>();
		PhysicsMaterial physics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ShipStationsBuilder.PhysicsMaterialPath);
		GameObject root = new GameObject(model.Name) { layer = jalopy.layer };
		try
		{
			Rigidbody rigidbody = root.AddComponent<Rigidbody>();
			EditorUtility.CopySerialized(jalopy.GetComponent<Rigidbody>(), rigidbody);
			float length = hull.Max.z - hull.Min.z;
			if (model.MassFromLength)
			{
				rigidbody.mass = Mathf.Round(rigidbody.mass * (length / SmallShuttleLength) * (length / SmallShuttleLength) / 100) * 100;
			}
			log.AppendLine($"hull {length:F1} m long, mass {rigidbody.mass:F0} kg");
			Ship ship = root.AddComponent<Ship>();
			CopyHandling(jalopyShip, ship);
			ship.crewShip = false;
			// As the smaller shuttle: its wings carry it, a third of the jalopy's air drag, and the afterburner (Shift)
			ship.airDamping = 0.15f;
			ship.afterburner = 3;
			root.AddComponent<WingLift>();
			OrbitTeleport jump = root.AddComponent<OrbitTeleport>();
			if (jalopy.GetComponent<OrbitTeleport>())
			{
				EditorUtility.CopySerialized(jalopy.GetComponent<OrbitTeleport>(), jump);
			}
			ShuttleBerth berth = root.AddComponent<ShuttleBerth>();
			// The Solarpunk Shuttle always berths beside the crew's ship, iris open; the Small Shuttle is the one Start
			// Places puts on its pad, as the first shuttle was
			berth.followsStartPlaces = model.FollowsStartPlaces;
			berth.openOnBerth = !model.FollowsStartPlaces;

			// The model, turned to face forward and stood on its feet
			GameObject drawn = Child(root, model.Name + " Model", new Vector3(0, -feet, 0));
			drawn.transform.localRotation = Quaternion.Euler(0, 180, 0);
			// (the Structure material is made at run time and can't be saved in a prefab: its slots are filled as the model wakes)
			drawn.AddComponent<StructureMaterialFill>();
			Drawn(drawn, "Body", bodyMesh, bodyMaterials);
			ModelFrames stairFrames = Drawn(drawn, "Boarding Stair", stair[0], stairMaterials).AddComponent<ModelFrames>();
			stairFrames.input = RampInput;
			stairFrames.frames = stair;
			ModelFrames irisFrames = Drawn(drawn, "Iris", iris[0], irisMaterials).AddComponent<ModelFrames>();
			irisFrames.input = IrisInput;
			irisFrames.frames = iris;

			// The door, from the hatch's frame (its still part, at the rear): its centre and the opening's half width
			Bounds frame = hatch.BoundsWhere(p => p.z > hatch.Max.z - model.DoorDepth);
			Vector3 door = frame.center;
			float opening = frame.extents.x * model.OpeningShare;
			float floor = FloorAt(hatch, new Vector3(0, door.y, door.z - 2), door.y - frame.extents.y);
			log.AppendLine($"door at {toShip(door):F2}, opening {opening * 2:F2} m wide, cabin floor {floor - feet:F2} m up");

			GameObject colliders = Child(root, "Colliders", Vector3.zero);
			List<(string name, Vector3 centre, Vector3 size)> boxes = HullBoxes(hull, hatch, cockpit, floor, door.z - 0.15f);
			Bounds hullEnd = hull.BoundsWhere(p => p.z > door.z - 0.6f);
			float transomTop = door.y + opening;
			boxes.Add(("COL_Transom_Top", new Vector3(0, (transomTop + hullEnd.max.y) / 2, door.z), new Vector3(hullEnd.size.x, hullEnd.max.y - transomTop, 0.25f)));
			foreach (float side in new[] { -1f, 1f })
			{
				float outer = hullEnd.extents.x;
				boxes.Add((side < 0 ? "COL_Transom_Right" : "COL_Transom_Left", new Vector3(side * (opening + outer) / 2, (floor + transomTop) / 2, door.z), new Vector3(outer - opening, transomTop - floor, 0.25f)));
			}
			boxes.Add(("COL_Iris", new Vector3(0, (floor + transomTop) / 2, door.z), new Vector3(opening * 2, transomTop - floor, 0.1f)));
			// The threshold: the cabin floor's slabs stop short of the door and the stair starts behind it, which left a gap
			// under the open iris (the Small Shuttle, 2026-11-30: "I can't get in and out of it")
			boxes.Add(("COL_Threshold", new Vector3(0, floor - 0.05f, door.z), new Vector3(opening * 1.2f, 0.1f, ThresholdDepth)));
			string[] outside = { "Wings", "Fins", "Engines", "Legs" };
			int[] slices = { 3, 2, 1, 2 };
			for (int i = 0; i < outside.Length; i++)
			{
				Piece part = Piece.Run(Ada3DDocumentGraph.Cut(asset, new[] { outside[i] }, null, null));
				boxes.AddRange(part.SideBoxes("COL_" + outside[i].TrimEnd('s'), slices[i]));
			}

			BoxCollider irisBox = null;
			foreach ((string name, Vector3 centre, Vector3 size) in boxes)
			{
				BoxCollider box = Child(colliders, name, toShip(centre)).AddComponent<BoxCollider>();
				box.size = size;
				box.sharedMaterial = physics;
				if (name == "COL_Iris")
				{
					irisBox = box;
				}
			}

			// The stair: one sloped box from the sill to the stair's foot, walked like a ramp, there only while it is out
			Vector3 sill = toShip(new Vector3(0, floor, door.z + 0.15f));
			Vector3 foot = toShip(new Vector3(0, stairOut.Min.y, stairOut.Max.z));
			Vector3 run = foot - sill;
			GameObject ramp = Child(colliders, "COL_Step_Stair", Vector3.zero);
			ramp.transform.localRotation = Quaternion.LookRotation(run, Vector3.up);
			ramp.transform.localPosition = (sill + foot) / 2 - ramp.transform.localRotation * Vector3.up * 0.05f;
			BoxCollider rampBox = ramp.AddComponent<BoxCollider>();
			rampBox.size = new Vector3(Mathf.Min(1.4f, stairOut.Max.x - stairOut.Min.x), 0.1f, run.magnitude);
			rampBox.sharedMaterial = physics;
			log.AppendLine($"{boxes.Count + 1} colliders");

			// The pilot's seat, from the seat in the cockpit: the eye a little forward of its middle, at a seated head's
			// height (as the smaller shuttle's, 1.25 m over the floor, or 0.9 m over the seat's lowest part if that is higher)
			int seatSlot = SlotNamed(read, "Seat Tan");
			Bounds seat = seatSlot < 0 ? cockpit.Bounds : cockpit.BoundsOfSlot(seatSlot);
			Vector3 eye = toShip(new Vector3(0, Mathf.Max(floor + 1.25f, seat.min.y + 0.9f), seat.center.z - 0.1f));
			Transform pilot = Child(root, "Pilot Seat", eye).transform;
			ship.pilotSeatPoint = pilot;
			ship.camViewPoint = pilot;
			GameObject controls = Child(root, "Flight controls", toShip(new Vector3(0, floor + 0.9f, seat.center.z)));
			Trigger(controls, new Vector3(1.6f, 1.8f, 2.2f));
			Interactable flight = controls.AddComponent<Interactable>();
			flight.interactMessage = "Press F to fly the shuttle";
			flight.interactEvent = new UnityEngine.Events.UnityEvent();
			UnityEventTools.AddPersistentListener(flight.interactEvent, ship.TogglePiloting);
			flight.aimPoint = pilot;
			ship.flightControls = flight;

			// The iris's control, reaching both sides of the door; the iris is the ship's door
			GameObject irisControls = Child(root, "Iris controls", toShip(door));
			Trigger(irisControls, new Vector3(2.8f, 2.8f, 3.2f));
			ship.hatch = Child(root, "Iris", toShip(door)).transform;
			// An airlock port's collar meets the threshold's outer edge (there's no porch), with its floor at the cabin's
			ship.dockLatchOffset = ThresholdDepth / 2;
			ship.doorFloorBelow = door.y - floor;
			ship.hatchAngle = 0;
			ShuttleStair stairControl = root.AddComponent<ShuttleStair>();
			stairControl.frames = stairFrames;
			stairControl.input = RampInput;
			stairControl.steps = new Collider[] { rampBox };
			ShuttleIris irisControl = irisControls.AddComponent<ShuttleIris>();
			irisControl.frames = irisFrames;
			irisControl.doorCollider = irisBox;

			// The afterburner's real lights, one behind each engine's exhaust
			Piece engines = Piece.Run(Ada3DDocumentGraph.Cut(asset, new[] { "Engines" }, null, null));
			GameObject burners = Child(root, "Afterburner Lights", Vector3.zero);
			List<Light> lights = new List<Light>();
			foreach (float side in new[] { -1f, 1f })
			{
				Bounds engine = engines.BoundsWhere(p => p.x * side > 0.3f);
				Light flame = Child(burners, side < 0 ? "Right exhaust" : "Left exhaust", toShip(new Vector3(engine.center.x, engine.center.y, engine.max.z + 0.6f))).AddComponent<Light>();
				flame.type = LightType.Point;
				flame.color = new Color(1f, 0.58f, 0.28f);
				flame.range = 14;
				flame.intensity = 0;
				flame.shadows = LightShadows.None;
				flame.enabled = false;
				lights.Add(flame);
			}
			burners.AddComponent<ShuttleBurnerLights>().lights = lights.ToArray();

			// Floodlights under the nose, a third of the hull's length back from its tip, as the smaller shuttle's
			float noseZ = -(hull.Min.z + length / 3);
			log.AppendLine(ShipFloodlights.Add(root.transform, drawn.transform, new[] { (-0.6f, noseZ), (0.6f, noseZ) }, 30, 45, 80));

			PrefabUtility.SaveAsPrefabAsset(root, model.PrefabPath);
			log.AppendLine("saved " + model.PrefabPath);
		}
		finally
		{
			Object.DestroyImmediate(root);
		}
		AssetDatabase.SaveAssets();
		return log.ToString();
	}

	/// Puts a shuttle in the open scene (replacing one already there), beside the crew's ship, to its left (offset
	/// negative) or right. In play its ShuttleBerth sets it down beside the crew's ship wherever the game starts
	[MenuItem("Tools/Solarpunk Shuttle/Place in the open scene")]
	public static void PlaceFromMenu() => Debug.Log(Place(Solarpunk, -30));

	[MenuItem("Tools/Small Shuttle/Place in the open scene")]
	public static void PlaceSmallFromMenu() => Debug.Log(Place(Small, 30));

	public static string Place(float offset) => Place(Solarpunk, offset);

	public static string Place(Model model, float offset)
	{
		Ship main = Ship.Main;
		if (!main)
		{
			return "no crew's ship in the open scene";
		}
		GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(model.PrefabPath);
		foreach (Ship other in Object.FindObjectsByType<Ship>(FindObjectsSortMode.None))
		{
			if (PrefabUtility.GetCorrespondingObjectFromSource(other.gameObject) == prefab)
			{
				Undo.DestroyObjectImmediate(other.gameObject);
			}
		}
		Transform jalopy = main.transform;
		GameObject shuttle = (GameObject)PrefabUtility.InstantiatePrefab(prefab, jalopy.parent ? jalopy.parent : null);
		Undo.RegisterCreatedObjectUndo(shuttle, "Place the " + model.Name);
		shuttle.transform.SetPositionAndRotation(jalopy.position + jalopy.right * offset, jalopy.rotation);
		EditorSceneManager.MarkSceneDirty(shuttle.scene);
		return $"{model.Name} placed {Mathf.Abs(offset)} m to the jalopy's {(offset < 0 ? "left" : "right")} in {shuttle.scene.name}";
	}

	/// Swaps every first shuttle (ShuttleBuilder's prefab) in the open scene for the Small Shuttle (Majeric, 2026-11-30:
	/// "replace the smaller shuttle in the scenes with the new one"): same parent, place, turn and order, and anything in
	/// the scene that pointed at the old one's Ship, Rigidbody, ShuttleBerth, GameObject or Transform points at the new
	/// one's. The scene is marked changed, not saved. The old one's prefab overrides are listed, not carried over
	[MenuItem("Tools/Small Shuttle/Replace the first shuttle in the open scene")]
	public static void ReplaceFromMenu() => Debug.Log(ReplaceFirstShuttle());

	public static string ReplaceFirstShuttle()
	{
		GameObject oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShuttleBuilder.PrefabPath);
		GameObject newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Small.PrefabPath);
		UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
		StringBuilder log = new StringBuilder();
		List<GameObject> olds = new List<GameObject>();
		foreach (Ship ship in Object.FindObjectsByType<Ship>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (ship.gameObject.scene == scene && PrefabUtility.GetCorrespondingObjectFromSource(ship.gameObject) == oldPrefab && PrefabUtility.IsOutermostPrefabInstanceRoot(ship.gameObject))
			{
				olds.Add(ship.gameObject);
			}
		}
		foreach (GameObject old in olds)
		{
			Transform from = old.transform;
			GameObject made = (GameObject)PrefabUtility.InstantiatePrefab(newPrefab, scene);
			Undo.RegisterCreatedObjectUndo(made, "Replace the first shuttle");
			made.transform.SetParent(from.parent, false);
			made.transform.SetLocalPositionAndRotation(from.localPosition, from.localRotation);
			made.transform.SetSiblingIndex(from.GetSiblingIndex());
			made.SetActive(old.activeSelf);
			foreach (PropertyModification change in PrefabUtility.GetPropertyModifications(old) ?? new PropertyModification[0])
			{
				// The root's place and turn, its name and whether it's on are taken across above
				bool rootPlace = change.target == oldPrefab.transform && change.propertyPath.StartsWith("m_Local");
				if (rootPlace || change.propertyPath == "m_Name" || change.propertyPath == "m_IsActive")
				{
					continue;
				}
				log.AppendLine($"  not carried over: {(change.target ? change.target.name + "." + change.target.GetType().Name : "?")} {change.propertyPath} = {change.value}{(change.objectReference ? " " + change.objectReference.name : "")}");
			}

			// What pointed at the old shuttle now points at the new one, by kind
			Dictionary<Object, Object> swap = new Dictionary<Object, Object> { { old, made }, { from, made.transform } };
			foreach (System.Type kind in new[] { typeof(Ship), typeof(Rigidbody), typeof(ShuttleBerth) })
			{
				if (old.GetComponent(kind) && made.GetComponent(kind))
				{
					swap[old.GetComponent(kind)] = made.GetComponent(kind);
				}
			}
			HashSet<Object> inside = new HashSet<Object>();
			foreach (Component c in old.GetComponentsInChildren<Component>(true))
			{
				inside.Add(c);
				inside.Add(c.gameObject);
			}
			foreach (GameObject root in scene.GetRootGameObjects())
			{
				foreach (Component c in root.GetComponentsInChildren<Component>(true))
				{
					if (!c || inside.Contains(c) || c.transform.IsChildOf(made.transform))
					{
						continue;
					}
					SerializedObject so = new SerializedObject(c);
					SerializedProperty p = so.GetIterator();
					bool changed = false;
					while (p.Next(true))
					{
						if (p.propertyType != SerializedPropertyType.ObjectReference || !p.objectReferenceValue || !inside.Contains(p.objectReferenceValue))
						{
							continue;
						}
						if (swap.TryGetValue(p.objectReferenceValue, out Object to))
						{
							p.objectReferenceValue = to;
							changed = true;
							log.AppendLine($"  {c.name}.{c.GetType().Name}.{p.propertyPath} now points at the Small Shuttle");
						}
						else
						{
							log.AppendLine($"  {c.name}.{c.GetType().Name}.{p.propertyPath} pointed inside the old shuttle ({p.objectReferenceValue.name}): left empty");
							p.objectReferenceValue = null;
							changed = true;
						}
					}
					if (changed)
					{
						so.ApplyModifiedProperties();
					}
				}
			}
			log.Insert(0, $"replaced {old.name} at {from.position:F1} with {made.name}" + System.Environment.NewLine);
			Undo.DestroyObjectImmediate(old);
		}
		if (olds.Count > 0)
		{
			EditorSceneManager.MarkSceneDirty(scene);
		}
		return olds.Count == 0 ? $"no first shuttle in {scene.path}" : log.ToString();
	}

	/// The hull as a shell you walk inside: slab by slab along its length, rays out from the cabin's middle find the
	/// inside and outside of the skin, and a floor, a roof and two walls fill the skin's thickness. Where the rays leave
	/// the hull (the nose's tip) the slab is one solid box. The floor stands at the cabin floor, or higher where the
	/// cockpit's console or the skin itself rises above it. A hollow first slab gets a plate across its front
	private const float NosePlate = 0.1f;

	private static List<(string, Vector3, Vector3)> HullBoxes(Piece hull, Piece hatch, Piece cockpit, float floor, float end)
	{
		List<(string, Vector3, Vector3)> boxes = new List<(string, Vector3, Vector3)>();
		const float step = 1f;
		float axis = floor + 0.9f;
		int n = -1;
		float z1 = hull.Min.z;
		while (z1 < end - 0.01f)
		{
			// A slab of a metre, the last taking in what is left when that is under half a metre: a thin last slab sat
			// in the door's frame, and its rays found the frame's ring as a floor 0.6 m up (the Small Shuttle, 2026-11-30)
			float z0 = z1;
			z1 = Mathf.Min(z0 + step, end);
			if (end - z1 < step / 2)
			{
				z1 = end;
			}
			n++;
			float zc = (z0 + z1) / 2, depth = z1 - z0;
			Vector3 at = new Vector3(0, axis, zc);
			if (!Skin(hull, at, Vector3.right, out float inX, out float outX) || !Skin(hull, at, Vector3.up, out float inUp, out float outUp) || !Skin(hull, at, Vector3.down, out float inDown, out float outDown))
			{
				Bounds solid = hull.BoundsWhere(p => p.z >= z0 && p.z <= z1);
				if (solid.size == Vector3.zero)
				{
					continue;
				}
				boxes.Add(($"COL_Hull_{n}", solid.center, solid.size));
				continue;
			}
			float bottom = axis - outDown;
			// The hatch's and the cockpit's own floors raise the slab where they lie near the cabin's floor (at the door) or
			// the hull's, whichever is higher, not what stands on them: from 0.9 m up a ray found the pilot's seat, and a
			// slab 0.9 m high stood across the Small Shuttle's cabin, unseen, and caught the astronaut (Majeric,
			// 2026-12-01: "tell me what I'm caught on"; "I think we should just remove the colliders for the chair")
			float hullFloor = axis - inDown;
			float level = Mathf.Max(hullFloor, floor);
			float top = Mathf.Max(hullFloor, Mathf.Max(FloorNear(hatch, new Vector3(1, axis, zc), level), FloorNear(cockpit, new Vector3(1, axis, zc), level)));
			float roof = axis + inUp;
			if (boxes.Count == 0)
			{
				// The first slab is hollow: the hull's nose is shorter than a slab, so nothing solid stands ahead of the cabin
				// and its front was open, 1.4 m wide on the Small Shuttle (Majeric, 2026-12-02: "you can be flung out of
				// the small shuttle through it's nose"). A plate across it, at the skin ahead where a ray finds it
				bool ahead = Skin(hull, at, Vector3.back, out float inAhead, out float outAhead);
				float back = ahead ? Mathf.Min(zc - inAhead, z1 - 0.1f) : z0 + NosePlate;
				float front = Mathf.Min(ahead ? Mathf.Max(zc - outAhead, z0) : z0, back - NosePlate);
				boxes.Add(("COL_Nose", new Vector3(0, (bottom + axis + outUp) / 2, (front + back) / 2), new Vector3(outX * 2, axis + outUp - bottom, back - front)));
			}
			boxes.Add(($"COL_Floor_{n}", new Vector3(0, (bottom + top) / 2, zc), new Vector3(inX * 2, top - bottom, depth)));
			boxes.Add(($"COL_Roof_{n}", new Vector3(0, (roof + axis + outUp) / 2, zc), new Vector3(inX * 2, axis + outUp - roof, depth)));
			foreach (float side in new[] { -1f, 1f })
			{
				boxes.Add(($"COL_Wall_{(side < 0 ? "Right" : "Left")}_{n}", new Vector3(side * (inX + outX) / 2, (bottom + axis + outUp) / 2, zc), new Vector3(outX - inX, axis + outUp - bottom, depth)));
			}
		}
		return boxes;
	}

	/// The skin's inside and outside along a ray from the cabin; false when the ray leaves without meeting it
	private static bool Skin(Piece hull, Vector3 from, Vector3 direction, out float inside, out float outside)
	{
		List<float> hits = hull.Hits(from, direction);
		inside = hits.Count > 0 ? hits[0] : 0;
		outside = hits.Count > 1 ? hits[1] : inside + 0.15f;
		return hits.Count > 0;
	}

	/// The first surface straight down from a point if it lies near the floor given (at most RaisedFloor over it), else
	/// that floor: furniture standing higher isn't floor
	private static float FloorNear(Piece piece, Vector3 from, float floor)
	{
		float found = FloorAt(piece, from, floor);
		return found - floor <= RaisedFloor ? found : floor;
	}

	/// How far over the hull's floor a part's own floor may stand and still be floor (m): a step, not a seat
	private const float RaisedFloor = 0.3f;

	/// The first surface straight down from a point, or the fallback where there is none
	private static float FloorAt(Piece piece, Vector3 from, float fallback)
	{
		List<float> hits = piece.Hits(from, Vector3.down);
		return hits.Count > 0 ? from.y - hits[0] : fallback;
	}

	private static int SlotNamed(GraphAsset asset, string name)
	{
		GraphAssetMaterial m = asset.Materials.Find(x => x.Name == name);
		return m == null ? -1 : asset.MaterialSlots.IndexOf(m.Id);
	}

	/// A moving part baked at evenly spaced values of its input, saved into the meshes' asset
	private static Mesh[] Frames(Model model, string graph, string input, int count, string name, List<(Color, int)> slots, Material[] groupMaterials, out Material[] materials, out Piece last)
	{
		Mesh[] frames = new Mesh[count];
		materials = null;
		last = null;
		for (int i = 0; i < count; i++)
		{
			float value = i / (float)(count - 1);
			last = Piece.Run(graph, (input, value));
			frames[i] = last.ToMesh($"{model.Name} {name} {value:F2}", slots, out materials, groupMaterials);
			AssetDatabase.AddObjectToAsset(frames[i], model.MeshesPath);
		}
		return frames;
	}

	private static GameObject Drawn(GameObject parent, string name, Mesh mesh, Material[] materials)
	{
		GameObject drawn = Child(parent, name, Vector3.zero);
		drawn.AddComponent<MeshFilter>().sharedMesh = mesh;
		drawn.AddComponent<MeshRenderer>().sharedMaterials = materials;
		return drawn;
	}

	/// The jalopy's handling and keys (everything but its parts), as ShuttleBuilder copies them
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

	/// One run of the graph, in Unity's numbers as the engine gives them (before the builder turns the model round)
	private sealed class Piece
	{
		public float[] Positions;
		public float[] Normals;
		public int[] TriangleIndices;
		public int[] Slots;
		public string Problem;
		public Vector3 Min, Max;

		public int Triangles => TriangleIndices.Length;
		public Bounds Bounds => BoundsWhere(_ => true);

		public static Piece Run(string asset, params (string name, float value)[] inputs)
		{
			GraphAsset read = GraphAsset.Read(asset);
			GraphRunner runner = read.Runner();
			runner.HostFrame = GraphFrame.Unity;
			foreach ((string name, float value) in inputs)
			{
				runner.Set(name, value);
			}
			GraphResult result = read.Evaluate(runner);
			MeshData mesh = result.Mesh;
			Piece piece = new Piece
			{
				Positions = mesh?.Positions ?? new float[0],
				Normals = mesh?.Normals ?? new float[0],
				TriangleIndices = mesh?.Triangles ?? new int[0],
				Slots = mesh?.TriangleMaterials ?? new int[0],
				Problem = result.Problem
			};
			Bounds all = piece.BoundsWhere(_ => true);
			piece.Min = all.min;
			piece.Max = all.max;
			return piece;
		}

		private Vector3 Vertex(int i) => new Vector3(Positions[i * 3], Positions[i * 3 + 1], Positions[i * 3 + 2]);

		/// The bounds of the vertices that pass
		public Bounds BoundsWhere(System.Func<Vector3, bool> keep)
		{
			bool any = false;
			Bounds bounds = new Bounds();
			for (int i = 0; i < Positions.Length / 3; i++)
			{
				Vector3 p = Vertex(i);
				if (!keep(p))
				{
					continue;
				}
				if (any)
				{
					bounds.Encapsulate(p);
				}
				else
				{
					bounds = new Bounds(p, Vector3.zero);
					any = true;
				}
			}
			return bounds;
		}

		public Bounds BoundsOfSlot(int slot)
		{
			HashSet<int> used = new HashSet<int>();
			for (int t = 0; t < Slots.Length; t++)
			{
				if (Slots[t] == slot)
				{
					used.Add(TriangleIndices[t * 3]);
					used.Add(TriangleIndices[t * 3 + 1]);
					used.Add(TriangleIndices[t * 3 + 2]);
				}
			}
			Bounds bounds = new Bounds(Vertex(0), Vector3.zero);
			bool any = false;
			foreach (int v in used)
			{
				if (any)
				{
					bounds.Encapsulate(Vertex(v));
				}
				else
				{
					bounds = new Bounds(Vertex(v), Vector3.zero);
					any = true;
				}
			}
			return bounds;
		}

		/// Every distance along the ray at which it crosses a triangle, either face, nearest first
		public List<float> Hits(Vector3 origin, Vector3 direction)
		{
			List<float> hits = new List<float>();
			for (int t = 0; t + 2 < TriangleIndices.Length; t += 3)
			{
				Vector3 a = Vertex(TriangleIndices[t]), e1 = Vertex(TriangleIndices[t + 1]) - a, e2 = Vertex(TriangleIndices[t + 2]) - a;
				Vector3 p = Vector3.Cross(direction, e2);
				float det = Vector3.Dot(e1, p);
				if (Mathf.Abs(det) < 1e-9f)
				{
					continue;
				}
				Vector3 s = origin - a;
				float u = Vector3.Dot(s, p) / det;
				if (u < 0 || u > 1)
				{
					continue;
				}
				Vector3 q = Vector3.Cross(s, e1);
				float v = Vector3.Dot(direction, q) / det;
				if (v < 0 || u + v > 1)
				{
					continue;
				}
				float d = Vector3.Dot(e2, q) / det;
				if (d > 0)
				{
					hits.Add(d);
				}
			}
			hits.Sort();
			// One skin, one hit: triangles meeting on an edge are both crossed there
			List<float> distinct = new List<float>();
			foreach (float h in hits)
			{
				if (distinct.Count == 0 || h - distinct[distinct.Count - 1] > 0.02f)
				{
					distinct.Add(h);
				}
			}
			return distinct;
		}

		/// Boxes round the piece, one each side of the middle (or one across it) and cut into slices along its length,
		/// each fitting the points of the triangles that fall in it
		public List<(string, Vector3, Vector3)> SideBoxes(string name, int slices)
		{
			List<(string, Vector3, Vector3)> boxes = new List<(string, Vector3, Vector3)>();
			float length = Max.z - Min.z;
			Bounds?[,] bins = new Bounds?[2, slices];
			for (int t = 0; t + 2 < TriangleIndices.Length; t += 3)
			{
				Vector3 a = Vertex(TriangleIndices[t]), b = Vertex(TriangleIndices[t + 1]), c = Vertex(TriangleIndices[t + 2]);
				const int grid = 6;
				for (int i = 0; i <= grid; i++)
				{
					for (int j = 0; i + j <= grid; j++)
					{
						Vector3 p = a + (b - a) * (i / (float)grid) + (c - a) * (j / (float)grid);
						int side = p.x < 0 ? 0 : 1;
						int slice = Mathf.Clamp(Mathf.FloorToInt((p.z - Min.z) / Mathf.Max(length, 0.001f) * slices), 0, slices - 1);
						Bounds bin = bins[side, slice] ?? new Bounds(p, Vector3.zero);
						bin.Encapsulate(p);
						bins[side, slice] = bin;
					}
				}
			}
			for (int side = 0; side < 2; side++)
			{
				for (int slice = 0; slice < slices; slice++)
				{
					if (bins[side, slice] is Bounds bin && bin.size.x > 0.01f)
					{
						// The engine's left half is the ship's right once the model is turned round
						string where = side == 0 ? "Right" : "Left";
						string along = slices == 1 ? "" : slices == 2 ? (slice == 0 ? "_Front" : "_Rear") : $"_{slice + 1}";
						boxes.Add(($"{name}_{where}{along}", bin.center, Vector3.Max(bin.size, Vector3.one * 0.05f)));
					}
				}
			}
			return boxes;
		}

		/// The piece as a Unity mesh, its faces gathered by material (solid, glass, glow), each vertex coloured with its
		/// face's material's colour, Ada3D's own normals kept
		public Mesh ToMesh(string name, List<(Color colour, int group)> slots, out Material[] materials, Material[] groupMaterials)
		{
			int count = Positions.Length / 3;
			Vector3[] positions = new Vector3[count], normals = new Vector3[count];
			Color[] colours = new Color[count];
			for (int i = 0; i < count; i++)
			{
				positions[i] = Vertex(i);
				normals[i] = new Vector3(Normals[i * 3], Normals[i * 3 + 1], Normals[i * 3 + 2]);
				colours[i] = Color.white;
			}
			List<int>[] byGroup = { new List<int>(), new List<int>(), new List<int>() };
			for (int t = 0; t < Slots.Length; t++)
			{
				(Color colour, int group) slot = Slots[t] >= 0 && Slots[t] < slots.Count ? slots[Slots[t]] : (Color.white, 0);
				for (int k = 0; k < 3; k++)
				{
					int v = TriangleIndices[t * 3 + k];
					colours[v] = slot.colour;
					byGroup[slot.group].Add(v);
				}
			}
			Mesh mesh = new Mesh { name = name, indexFormat = count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
			mesh.vertices = positions;
			mesh.normals = normals;
			mesh.colors = colours;
			List<Material> used = new List<Material>();
			List<List<int>> submeshes = new List<List<int>>();
			for (int g = 0; g < byGroup.Length; g++)
			{
				if (byGroup[g].Count > 0)
				{
					submeshes.Add(byGroup[g]);
					used.Add(groupMaterials[g]);
				}
			}
			mesh.subMeshCount = submeshes.Count;
			for (int s = 0; s < submeshes.Count; s++)
			{
				mesh.SetTriangles(submeshes[s], s, false);
			}
			mesh.RecalculateBounds();
			materials = used.ToArray();
			return mesh;
		}
	}
}
