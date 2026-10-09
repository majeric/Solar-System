using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// The astronaut's hands, made in code. Quaternius's Universal Animation Library clenches both fists tight in every
/// standing and driving clip (idle, walk, jog, sprint, driving), which on a glove reads as angry or tense. A "Hands"
/// layer in the Spacesuit controller, masked to the fingers and synced to the base layer, plays these instead:
///   Hands Relaxed (idle and walk): a loose, natural curl, each finger a little more than the one before;
///   Hands Loose Fist (jog and sprint): a runner's loose fist.
/// Sitting, driving and the jump keep their clips' own hands (resting on the thighs, gripping, open).
/// Each pose is given as joint bends in degrees (knuckle, middle joint, tip) and turned into humanoid muscle values:
/// the library's straight T-pose fingers are muscle 0.67 at the knuckle and 0.81 at the other joints, and its fist
/// (77 degrees at every joint) is -0.9, so a degree is about 1/49 of a muscle at the knuckle and 1/45 elsewhere.
public static class HandPoses
{
	public const string Controller = "Assets/Graphics/Models/Spacesuit.controller";
	public const string Folder = "Assets/Graphics/Models/";
	private const string LayerName = "Hands";

	private static readonly string[] Fingers = { "Index", "Middle", "Ring", "Little" };

	private struct Pose
	{
		/// Per finger (index, middle, ring, little): the knuckle, middle and tip joints' bends in degrees
		public float[,] Bends;
		/// Per finger: the spread muscle
		public float[] Spread;
		/// The thumb's muscles: 1 Stretched, Spread, 2 Stretched, 3 Stretched
		public float[] Thumb;
	}

	private static readonly Pose Relaxed = new Pose
	{
		Bends = new float[,] { { 15, 20, 10 }, { 22, 27, 14 }, { 27, 32, 16 }, { 32, 36, 18 } },
		Spread = new[] { -0.39f, -0.5f, -0.43f, -0.53f },
		Thumb = new[] { -1.7f, -0.45f, 0.4f, 0.3f },
	};

	private static readonly Pose LooseFist = new Pose
	{
		Bends = new float[,] { { 45, 55, 30 }, { 50, 60, 35 }, { 55, 62, 38 }, { 60, 65, 40 } },
		Spread = new[] { -0.36f, -0.41f, -0.21f, -0.6f },
		Thumb = new[] { -1.9f, -0.55f, 0.2f, -0.6f },
	};

	/// Writes the two hand clips and the fingers' mask, and puts the Hands layer into the Spacesuit controller (replacing
	/// one already there). Run it when not playing
	public static string Build()
	{
		StringBuilder log = new StringBuilder();
		AnimationClip relaxed = WriteClip("Hands Relaxed", Relaxed, log);
		AnimationClip fist = WriteClip("Hands Loose Fist", LooseFist, log);
		AvatarMask mask = WriteMask(log);

		AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
		List<AnimatorControllerLayer> layers = new List<AnimatorControllerLayer>(controller.layers);
		layers.RemoveAll(l => l.name == LayerName);
		foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(Controller))
		{
			if (o is BlendTree t && t.name == "Hands Locomotion")
			{
				Object.DestroyImmediate(t, true);
			}
		}
		AnimatorControllerLayer hands = new AnimatorControllerLayer
		{
			name = LayerName,
			defaultWeight = 1,
			avatarMask = mask,
			blendingMode = AnimatorLayerBlendingMode.Override,
			syncedLayerIndex = 0,
			syncedLayerAffectsTiming = false,
			stateMachine = new AnimatorStateMachine { name = LayerName, hideFlags = HideFlags.HideInHierarchy },
		};
		AssetDatabase.AddObjectToAsset(hands.stateMachine, controller);

		foreach (ChildAnimatorState child in layers[0].stateMachine.states)
		{
			AnimatorState state = child.state;
			if (state.motion is BlendTree tree)
			{
				// The locomotion blend: the same thresholds, relaxed hands while idle or walking, a loose fist when running
				BlendTree handsTree = new BlendTree
				{
					name = "Hands Locomotion",
					blendType = tree.blendType,
					blendParameter = tree.blendParameter,
					useAutomaticThresholds = false,
					hideFlags = HideFlags.HideInHierarchy,
				};
				AssetDatabase.AddObjectToAsset(handsTree, controller);
				foreach (ChildMotion m in tree.children)
				{
					bool slow = m.motion && (m.motion.name.StartsWith("Idle") || m.motion.name.StartsWith("Walk"));
					handsTree.AddChild(slow ? relaxed : fist, m.threshold);
					log.AppendLine($"{state.name}: {(m.motion ? m.motion.name : "none")} at {m.threshold} plays {(slow ? relaxed.name : fist.name)}");
				}
				hands.SetOverrideMotion(state, handsTree);
			}
			else
			{
				hands.SetOverrideMotion(state, state.motion);
				log.AppendLine($"{state.name}: keeps {(state.motion ? state.motion.name : "none")}'s hands");
			}
		}
		layers.Add(hands);
		controller.layers = layers.ToArray();
		EditorUtility.SetDirty(controller);
		AssetDatabase.SaveAssets();
		log.Append($"layer {LayerName} added: {controller.layers.Length} layers");
		return log.ToString();
	}

	private static AnimationClip WriteClip(string name, Pose pose, StringBuilder log)
	{
		string path = Folder + name + ".anim";
		AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
		if (!clip)
		{
			clip = new AnimationClip { name = name };
			AssetDatabase.CreateAsset(clip, path);
		}
		clip.ClearCurves();
		foreach (string side in new[] { "LeftHand", "RightHand" })
		{
			for (int f = 0; f < Fingers.Length; f++)
			{
				string finger = $"{side}.{Fingers[f]}.";
				Set(clip, finger + "1 Stretched", 0.67f - pose.Bends[f, 0] / 49f);
				Set(clip, finger + "2 Stretched", 0.81f - pose.Bends[f, 1] / 45f);
				Set(clip, finger + "3 Stretched", 0.81f - pose.Bends[f, 2] / 45f);
				Set(clip, finger + "Spread", pose.Spread[f]);
			}
			Set(clip, side + ".Thumb.1 Stretched", pose.Thumb[0]);
			Set(clip, side + ".Thumb.Spread", pose.Thumb[1]);
			Set(clip, side + ".Thumb.2 Stretched", pose.Thumb[2]);
			Set(clip, side + ".Thumb.3 Stretched", pose.Thumb[3]);
		}
		AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
		settings.loopTime = true;
		AnimationUtility.SetAnimationClipSettings(clip, settings);
		EditorUtility.SetDirty(clip);
		log.AppendLine($"{path}: humanoid {clip.humanMotion}");
		return clip;
	}

	private static void Set(AnimationClip clip, string muscle, float value)
	{
		clip.SetCurve("", typeof(Animator), muscle, AnimationCurve.Constant(0, 1, value));
	}

	private static AvatarMask WriteMask(StringBuilder log)
	{
		string path = Folder + "Spacesuit Fingers.mask";
		AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
		if (!mask)
		{
			mask = new AvatarMask { name = "Spacesuit Fingers" };
			AssetDatabase.CreateAsset(mask, path);
		}
		for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
		{
			mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
		}
		mask.transformCount = 0;
		EditorUtility.SetDirty(mask);
		log.AppendLine($"{path}: the fingers only");
		return mask;
	}
}
