using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// Builds a humanoid avatar whose reference pose is a true T-pose, from a model whose own rest pose isn't one.
/// A humanoid avatar's reference pose is what every retargeted clip treats as "all muscles at zero": a leg left
/// staggered or turned out in it is staggered and turned out in every clip. Quaternius's Spacesuit rests in a stance
/// (pelvis turned 27 degrees, the left leg turned out 55 degrees and a foot ahead of the other, arms hanging), so its
/// reference pose is made here, bone by bone, on an instance of the model:
///   hips square to the front (the twist taken out again at the chest), legs straight down with the toes forward,
///   feet level and the soles on the floor, arms straight out to the sides with the palms down, fingers straight.
/// The spine, neck, head, shoulders and thumbs keep the model's own rest, which is how the suit naturally looks.
/// The bone mapping comes from an existing avatar (Unity's automatic mapping of this rig), with one correction: the
/// suit's fingers have a palm bone first, which that mapping took for the first finger joint (see ShiftFingers).
public static class HumanoidTPose
{
	public const string AstronautAvatar = "Assets/Graphics/Models/Spacesuit Humanoid Avatar.asset";

	/// The astronaut's avatar rebuilt from a T-pose, not saved; report says what was turned and where the palms face
	public static Avatar BuildAstronaut(out string report)
	{
		Avatar template = AssetDatabase.LoadAssetAtPath<Avatar>(AstronautAvatar);
		GameObject model = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AnimationSheet.Astronaut));
		try
		{
			Avatar avatar = Build(model, template.humanDescription, out report);
			avatar.name = template.name;
			return avatar;
		}
		finally
		{
			Object.DestroyImmediate(model);
		}
	}

	/// Rebuilds the astronaut's avatar and writes it over the existing asset, keeping its GUID (the prefab refers to it)
	public static string SaveAstronaut()
	{
		Avatar built = BuildAstronaut(out string report);
		if (!built.isValid || !built.isHuman)
		{
			return "not saved: the built avatar isn't a valid humanoid\n" + report;
		}
		Avatar existing = AssetDatabase.LoadAssetAtPath<Avatar>(AstronautAvatar);
		string name = existing.name;
		EditorUtility.CopySerialized(built, existing);
		existing.name = name;
		EditorUtility.SetDirty(existing);
		AssetDatabase.SaveAssets();
		Object.DestroyImmediate(built);
		return "saved " + AstronautAvatar + "\n" + report;
	}

	/// Poses model (an instance, facing +Z, its left at -X) into a T-pose and builds an avatar from it with the bone
	/// mapping and settings of description
	public static Avatar Build(GameObject model, HumanDescription description, out string report)
	{
		StringBuilder log = new StringBuilder();
		Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
		foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
		{
			bones[t.name] = t;
		}
		ShiftFingers(description, bones, log);
		Dictionary<string, Transform> human = new Dictionary<string, Transform>();
		foreach (HumanBone b in description.human)
		{
			if (bones.TryGetValue(b.boneName, out Transform t))
			{
				human[b.humanName] = t;
			}
		}
		Transform Bone(string humanName) => human.TryGetValue(humanName, out Transform t) ? t : null;

		// Hips square to the front: the line between the hip joints along X; the chest put back as it was
		Transform hips = Bone("Hips"), chest = Bone("Chest") ? Bone("Chest") : Bone("Spine");
		Quaternion chestWas = chest.rotation;
		Vector3 across = Flat(Bone("LeftUpperLeg").position - Bone("RightUpperLeg").position);
		float hipsTurn = Vector3.SignedAngle(across, Vector3.left, Vector3.up);
		hips.rotation = Quaternion.AngleAxis(hipsTurn, Vector3.up) * hips.rotation;
		chest.rotation = chestWas;
		log.AppendLine($"hips turned {hipsTurn:F1} degrees");

		foreach (string side in new[] { "Left", "Right" })
		{
			// Legs straight down, then turned about the vertical so the toes point forward
			Transform upper = Bone(side + "UpperLeg"), lower = Bone(side + "LowerLeg"), foot = Bone(side + "Foot");
			Transform toe = Bone(side + "Toes") ? Bone(side + "Toes") : foot.childCount > 0 ? foot.GetChild(0) : null;
			Aim(upper, lower.position, Vector3.down);
			Aim(lower, foot.position, Vector3.down);
			float legTurn = Vector3.SignedAngle(Flat(toe.position - foot.position), Vector3.forward, Vector3.up);
			upper.rotation = Quaternion.AngleAxis(legTurn, Vector3.up) * upper.rotation;
			// The foot level and pointing straight ahead
			Aim(foot, toe.position, Vector3.forward);
			log.AppendLine($"{side} leg turned {legTurn:F1} degrees about the vertical");

			// Arms straight out to the side, hand in line, fingers straight along it
			Vector3 outward = side == "Left" ? Vector3.left : Vector3.right;
			Transform arm = Bone(side + "UpperArm"), forearm = Bone(side + "LowerArm"), hand = Bone(side + "Hand");
			Aim(arm, forearm.position, outward);
			Aim(forearm, hand.position, outward);
			// The hand along the arm: the wrist to the middle finger's knuckle
			Transform middle = Bone(side + " Middle Proximal");
			if (middle)
			{
				Aim(hand, middle.position, outward);
			}
			Transform index = Bone(side + " Index Proximal"), little = Bone(side + " Little Proximal");
			if (index && little && index.childCount > 0 && little.childCount > 0)
			{
				// Where the palm faces: across the knuckles crossed with along the hand
				Vector3 knuckles = little.GetChild(0).position - index.GetChild(0).position;
				Vector3 palm = Vector3.Cross(knuckles, outward).normalized * (side == "Left" ? -1 : 1);
				// Rolled about the arm so the palm faces straight down, as a humanoid T-pose has it
				float roll = Vector3.SignedAngle(palm, Vector3.down, outward);
				arm.rotation = Quaternion.AngleAxis(roll, outward) * arm.rotation;
				log.AppendLine($"{side} palm faced {palm:F2}: arm rolled {roll:F1} degrees to face it down");
			}
			foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
			{
				foreach (string joint in new[] { "Proximal", "Intermediate", "Distal" })
				{
					Transform f = Bone($"{side} {finger} {joint}");
					if (f && f.childCount > 0)
					{
						Aim(f, f.GetChild(0).position, outward);
					}
				}
			}
			Transform thumb = Bone(side + " Thumb Proximal"), thumbEnd = Bone(side + " Thumb Distal");
			if (thumb && thumbEnd && thumbEnd.childCount > 0)
			{
				// Where the thumb points (the library mannequin's: out 0.80, down 0.45, forward 0.42). Not matched on purpose:
				// the suit's thumb starts at the middle of the wrist, not at the palm's edge, so it must point further
				// forward to clear the palm; turned to the library's direction it lay across the palm
				Vector3 t = (thumbEnd.GetChild(0).position - thumb.position).normalized;
				log.AppendLine($"{side} thumb points out {Vector3.Dot(t, outward):F2}, down {-t.y:F2}, forward {t.z:F2}");
			}
		}

		// Straight legs are longer than the stance's bent ones: the hips lifted so the soles are on the floor again, or the
		// avatar's hip height (its scale) is too short for its legs and every clip pushes the feet through the ground
		float lowest = Lowest(model);
		hips.position += Vector3.up * -lowest;
		log.AppendLine($"hips lifted {-lowest:F3} m to put the soles on the floor");

		List<SkeletonBone> skeleton = new List<SkeletonBone>();
		foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
		{
			skeleton.Add(new SkeletonBone { name = t == model.transform ? model.name : t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
		}
		description.skeleton = skeleton.ToArray();
		Avatar avatar = AvatarBuilder.BuildHumanAvatar(model, description);
		log.Append($"avatar valid {avatar.isValid}, human {avatar.isHuman}");
		report = log.ToString();
		return avatar;
	}

	/// Quaternius's Spacesuit has four bones per finger, the first being the palm's bone (the metacarpal, from the wrist
	/// to the knuckle), and Unity's automatic mapping took that for the proximal phalanx: every clip's finger curl then
	/// bent the palm in half at the wrist. A finger whose distal bone still has a bone below it (not just an end
	/// marker) is moved one bone down, so the phalanges are the last three bones; the metacarpal stays unmapped and
	/// keeps its rest. Thumbs (three bones) and already-right mappings are left alone
	private static void ShiftFingers(HumanDescription description, Dictionary<string, Transform> bones, StringBuilder log)
	{
		HumanBone[] human = description.human;
		Dictionary<string, int> slot = new Dictionary<string, int>();
		for (int i = 0; i < human.Length; i++)
		{
			slot[human[i].humanName] = i;
		}
		foreach (string side in new[] { "Left", "Right" })
		{
			foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
			{
				string p = $"{side} {finger} Proximal", m = $"{side} {finger} Intermediate", d = $"{side} {finger} Distal";
				if (!slot.ContainsKey(p) || !slot.ContainsKey(m) || !slot.ContainsKey(d) ||
					!bones.TryGetValue(human[slot[d]].boneName, out Transform distal))
				{
					continue;
				}
				if (distal.childCount == 0 || distal.GetChild(0).childCount == 0)
				{
					continue;
				}
				string was = human[slot[p]].boneName;
				human[slot[p]].boneName = human[slot[m]].boneName;
				human[slot[m]].boneName = human[slot[d]].boneName;
				human[slot[d]].boneName = distal.GetChild(0).name;
				log.AppendLine($"{side} {finger}: {was} is the palm's bone; the phalanges are now {human[slot[p]].boneName}, {human[slot[m]].boneName}, {human[slot[d]].boneName}");
			}
		}
	}

	/// The lowest point of the model's skinned meshes in their current pose
	public static float Lowest(GameObject model)
	{
		float lowest = float.MaxValue;
		Mesh baked = new Mesh();
		foreach (SkinnedMeshRenderer skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
		{
			// useScale false keeps the skin's scale in the vertices (Quaternius's skins are at 100)
			skin.BakeMesh(baked, false);
			Matrix4x4 m = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
			foreach (Vector3 v in baked.vertices)
			{
				lowest = Mathf.Min(lowest, m.MultiplyPoint3x4(v).y);
			}
		}
		Object.DestroyImmediate(baked);
		return lowest;
	}

	private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z).normalized;

	/// Turns bone (the least turn) so the direction to target is direction
	private static void Aim(Transform bone, Vector3 target, Vector3 direction)
	{
		Vector3 now = target - bone.position;
		if (now.sqrMagnitude < 1e-10f)
		{
			return;
		}
		bone.rotation = Quaternion.FromToRotation(now, direction) * bone.rotation;
	}
}
