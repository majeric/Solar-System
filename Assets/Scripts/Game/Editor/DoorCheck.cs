using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// The Door Check: walks the astronaut's own capsule through each ship's door in edit mode, out and in, at several
/// offsets from the door's middle, and lists every place it is stopped and by what (Majeric, 2026-12-03: "I have
/// repeatedly asked for fixes that address this that solve it universally"). Whether a lip is stepped over is asked of
/// PlayerController.IsStep, the game's own test; the walk itself is a plain one (forward 5 cm at a time, slid along a
/// wall, settled onto the ground), so it finds what stops a walk, not how the game's physics would feel. Each ship's
/// prefab is stood far from the open scene with its door open, twice: docked (a floor outside at the sill's height,
/// the stair's colliders off), at an airlock's own collar where the port would hold it, and, where it has a stair, on the ground. Nothing is saved; it takes a second or two.
public static class DoorCheck
{
	private const string PlayerPath = "Assets/Prefabs/Player.prefab";
	private static readonly Vector3 Place = new Vector3(0, 20000, 0);
	private const float Pace = 0.05f, Skin = 0.01f;
	private static readonly float[] Offsets = { -0.4f, -0.3f, -0.2f, -0.1f, 0, 0.1f, 0.2f, 0.3f, 0.4f };

	private static float _half, _radius, _stepHeight, _maxSlope;

	[MenuItem("Heliopause/Checks/Ship Doors")]
	public static void FromMenu() => Debug.Log(Run());

	public static string Run()
	{
		if (EditorApplication.isPlaying)
		{
			return "Door Check: not while the game is playing (it stands ships in the open scene)";
		}
		GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
		CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
		PlayerController controller = player.GetComponent<PlayerController>();
		_radius = capsule.radius;
		_half = Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
		_stepHeight = controller.stepHeight;
		_maxSlope = controller.maxSlopeAngle;
		StringBuilder log = new StringBuilder();
		log.AppendLine($"Door Check: a capsule {capsule.height:F2} m tall, {capsule.radius:F2} m radius, steps up to {_stepHeight:F2} m, slopes to {_maxSlope:F0} deg");
		foreach (string path in new[] { GeometryShipBuilder.PrefabPath, SolarpunkShuttleBuilder.Solarpunk.PrefabPath, SolarpunkShuttleBuilder.Small.PrefabPath })
		{
			Check(path, log);
		}
		Directory.CreateDirectory("Temp/DoorCheck");
		File.WriteAllText("Temp/DoorCheck/report.txt", log.ToString());
		return log.ToString();
	}

	private static void Check(string path, StringBuilder log)
	{
		GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
		if (!prefab)
		{
			log.AppendLine($"{path}: no prefab");
			return;
		}
		GameObject ship = Object.Instantiate(prefab, Place, Quaternion.identity);
		ship.hideFlags = HideFlags.HideAndDontSave;
		List<GameObject> made = new List<GameObject> { ship };
		try
		{
			Collider threshold = null;
			List<Collider> stair = new List<Collider>();
			Bounds all = new Bounds(Place, Vector3.zero);
			foreach (Collider c in ship.GetComponentsInChildren<Collider>(true))
			{
				// The door stands open
				if (c.name == "COL_Door" || c.name == "COL_Iris")
				{
					c.enabled = false;
				}
				else if (c.name == "COL_Threshold")
				{
					threshold = c;
				}
				else if (c.name.StartsWith("COL_Step"))
				{
					stair.Add(c);
				}
				if (c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy)
				{
					all.Encapsulate(c.bounds);
				}
			}
			Physics.SyncTransforms();
			if (!threshold)
			{
				log.AppendLine($"{prefab.name}: no COL_Threshold to find the door by");
				return;
			}
			Bounds sill = threshold.bounds;
			Vector3 door = new Vector3(sill.center.x, sill.max.y, sill.center.z);
			log.AppendLine($"{prefab.name}: door at {door - Place:F2} (the sill's top), {stair.Count} stair colliders");

			// Docked: a floor outside at the sill's height, the stair away
			foreach (Collider c in stair)
			{
				c.enabled = false;
			}
			GameObject floor = Slab("Door Check Dock Floor", new Vector3(door.x, door.y - 0.1f, sill.min.z - 1.5f), new Vector3(3, 0.2f, 3), made);
			Physics.SyncTransforms();
			Walks("docked, a flat floor at the sill", door, 1.2f, 1.5f, log);
			floor.SetActive(false);

			// At an airlock: the port's own collar, the ship stood where the port holds it, the collar out a little and
			// out a long way
			Ship held = ship.GetComponent<Ship>();
			if (held && held.TryGetDoorLocal(out Vector3 doorLocal))
			{
				foreach (float gap in new[] { 0.02f, 0.6f, 2f })
				{
					Vector3 centre = ship.transform.TransformPoint(doorLocal);
					Vector3 at = centre - new Vector3(0, held.doorFloorBelow - AirlockPort.FloorBelowAxis, AirlockPort.RetractedEnd + gap + held.dockLatchOffset);
					GameObject port = new GameObject("Door Check Airlock Port") { hideFlags = HideFlags.HideAndDontSave };
					port.transform.position = at;
					made.Add(port);
					port.AddComponent<AirlockPort>().BuildPreview(gap);
					foreach (Transform child in port.GetComponentsInChildren<Transform>(true))
					{
						child.gameObject.hideFlags = HideFlags.HideAndDontSave;
					}
					Physics.SyncTransforms();
					float collarFloor = at.y - AirlockPort.FloorBelowAxis;
					log.AppendLine($"  at an airlock, the collar out {gap:F2} m: the collar's floor {collarFloor - door.y:+0.000;-0.000} m from the sill's top, its tongue's tip {door.z - sill.extents.z - (at.z + AirlockPort.RetractedEnd + gap + 0.25f):F2} m short of the sill");
					Walks($"at an airlock, the collar out {gap:F2} m", door, 1.2f, held.dockLatchOffset + 1.5f, log);
					port.SetActive(false);
				}
			}
			else
			{
				log.AppendLine("  no door on the ship to stand it at an airlock by");
			}
			if (stair.Count > 0)
			{
				float reach = 0;
				foreach (Collider c in stair)
				{
					c.enabled = true;
					reach = Mathf.Max(reach, door.z - c.bounds.min.z);
				}
				Slab("Door Check Ground", new Vector3(door.x, all.min.y - 0.1f, door.z), new Vector3(30, 0.2f, 30), made);
				Physics.SyncTransforms();
				Walks("on the ground, by the stair", door, 1.2f, reach + 0.8f, log);
			}
		}
		finally
		{
			foreach (GameObject go in made)
			{
				Object.DestroyImmediate(go);
			}
		}
	}

	private static GameObject Slab(string name, Vector3 centre, Vector3 size, List<GameObject> made)
	{
		GameObject go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
		go.transform.position = centre;
		go.AddComponent<BoxCollider>().size = size;
		made.Add(go);
		return go;
	}

	/// Out and in at each offset; the door looks aft (-z), as every ship's does
	private static void Walks(string label, Vector3 door, float inside, float outside, StringBuilder log)
	{
		foreach (bool leaving in new[] { true, false })
		{
			int passed = 0;
			StringBuilder stops = new StringBuilder();
			foreach (float x in Offsets)
			{
				Vector3 direction = leaving ? Vector3.back : Vector3.forward;
				Vector3 start = door + Vector3.right * x + (leaving ? Vector3.forward * inside : Vector3.back * outside);
				string stopped = Walk(start, direction, inside + outside, door);
				if (stopped == null)
				{
					passed++;
				}
				else
				{
					stops.AppendLine($"      {x:+0.0;-0.0; 0.0} m off the middle: {stopped}");
				}
			}
			log.AppendLine($"  {label}, {(leaving ? "going out" : "coming in")}: {passed} of {Offsets.Length} pass");
			log.Append(stops);
		}
	}

	/// Null when the capsule gets the whole way; else where it stopped (metres from the door's plane along the walk,
	/// negative before it) and why
	private static string Walk(Vector3 start, Vector3 direction, float distance, Vector3 door)
	{
		Vector3 up = Vector3.up;
		float minUp = Mathf.Cos(_maxSlope * Mathf.Deg2Rad);
		// Stood at the start: down from knee height over the sill
		Vector3 centre = start + up * (0.4f + _radius + _half);
		if (Physics.CheckCapsule(centre - up * _half, centre + up * _half, _radius - Skin, ~0, QueryTriggerInteraction.Ignore))
		{
			centre = start + up * (0.05f + _radius + _half);
		}
		if (!Cast(centre, -up, 4, out RaycastHit ground))
		{
			return "no ground at the start";
		}
		centre -= up * (ground.distance - Skin);
		float startAlong = Vector3.Dot(centre, direction), doorAlong = Vector3.Dot(door, direction);
		for (int i = 0; i < 400; i++)
		{
			float along = Vector3.Dot(centre, direction);
			if (along - startAlong >= distance)
			{
				return null;
			}
			string where = $"{along - doorAlong:+0.00;-0.00} m from the door's plane";
			Vector3 move = direction;
			if (Cast(centre, direction, Pace + Skin, out RaycastHit hit))
			{
				float tilt = Vector3.Dot(hit.normal, up);
				Vector3 across = Vector3.ProjectOnPlane(hit.normal, up);
				string what = $"{hit.collider.name}, met {Vector3.Dot(hit.point - Feet(centre), up):F2} m over the feet";
				if (tilt >= minUp)
				{
					// A slope to walk up
					move = Vector3.ProjectOnPlane(direction, hit.normal).normalized;
					centre += up * Skin;
				}
				else if (tilt < -0.03f || across.sqrMagnitude < 1e-4f)
				{
					return $"{where}: the head meets {what}";
				}
				else if (PlayerController.IsStep(centre, _half, _radius, across.normalized, up, _stepHeight, _maxSlope, out float lift, out string why))
				{
					centre += up * lift;
					if (Cast(centre, direction, Pace + Skin, out RaycastHit still))
					{
						return $"{where}: stepped {lift:F2} m over {what}, then stopped by {still.collider.name} {Vector3.Dot(still.point - Feet(centre), up):F2} m over the feet";
					}
				}
				else
				{
					// A wall: slid along, as the game does, if that still goes forward
					across.Normalize();
					Vector3 slide = direction - across * Vector3.Dot(direction, across);
					if (slide.magnitude < 0.3f || Cast(centre, slide.normalized, Pace + Skin, out RaycastHit _))
					{
						return $"{where}: {what}: {why}";
					}
					move = slide.normalized;
				}
			}
			centre += move * Pace;
			// Onto the ground again: down a step's height, or a fall
			if (Cast(centre, -up, _stepHeight + 0.1f, out ground))
			{
				centre -= up * (ground.distance - Skin);
			}
			else if (Cast(centre, -up, 6, out ground))
			{
				return $"{where}: a drop of {ground.distance:F2} m";
			}
			else
			{
				return $"{where}: no ground ahead";
			}
		}
		return "slid along walls without getting through";
	}

	private static Vector3 Feet(Vector3 centre) => centre - Vector3.up * (_half + _radius);

	private static bool Cast(Vector3 centre, Vector3 direction, float distance, out RaycastHit hit)
	{
		Vector3 up = Vector3.up;
		return Physics.CapsuleCast(centre - up * _half, centre + up * _half, _radius - Skin * 0.5f, direction, out hit, distance, ~0, QueryTriggerInteraction.Ignore);
	}
}
