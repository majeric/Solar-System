using UnityEngine;

/// Poses Quaternius's cat (Animal Pack Vol.2, CC0) asleep: the model comes with only Idle and Walking, so the sleeping
/// pose is made here from its skeleton. A loaf: body lowered onto the ground, front paws tucked forward under the
/// chest, back legs folded under, head down on the paws and turned towards the tail, tail curled flat round the side. Each bone is
/// turned so its child points at a target in the model's own space (the bones' local axes aren't known, only where
/// they sit), then the chest rises and falls slowly as it breathes.
public class CatPose : MonoBehaviour
{
	[Tooltip("Breaths per minute")]
	public float breathing = 22;
	[Tooltip("How much the chest swells on each breath")]
	public float breathDepth = 0.035f;

	private Transform _model;       // the model's root, whose space the targets are in (head along -x, up +y)
	private Transform _spine;
	private Vector3 _spineScale;
	private float _phase;

	private Transform Bone(string name)
	{
		foreach (var t in GetComponentsInChildren<Transform>())
		{
			if (t.name == name) return t;
		}

		return null;
	}

	/// Turns bone so its child (the next bone in the chain) points at target, in model space
	private void Aim(string bone, string child, Vector3 target)
	{
		var b = Bone(bone);
		var c = Bone(child);
		if (!b || !c) return;
		var from = c.position - b.position;
		var to = _model.TransformPoint(target) - b.position;
		b.rotation = Quaternion.FromToRotation(from, to) * b.rotation;
	}

	private void Start()
	{
		var animator = GetComponentInChildren<Animator>();
		if (animator) animator.enabled = false;
		_model = transform.childCount > 0 ? transform.GetChild(0) : transform;
		_phase = Random.value * 10;

		// Lower the whole body: the hips drop about as far as the legs are long, less the belly's thickness
		var hips = Bone("Bone");
		if (hips) hips.position -= _model.TransformVector(new Vector3(0, 1.25f, 0));

		// Spine and head: the chest settles, the neck bends down and the head rests on the paws, turned a little
		Aim("Bone.001", "Bone.002", new Vector3(-0.9f, 0.8f, 0.3f));
		Aim("Bone.002", "Bone.003", new Vector3(-1.6f, 0.8f, 0.8f));
		Aim("Bone.003", "Bone.003_end", new Vector3(-2.1f, 0.5f, 1.4f));

		// Front legs tucked forward along the ground under the chest
		foreach (var side in new[] { ("Bone.014", "Bone.015", "Bone.016", "Bone.016_end", 0.4f), ("Bone.017", "Bone.018", "Bone.019", "Bone.019_end", -0.4f) })
		{
			Aim(side.Item1, side.Item2, new Vector3(-1.3f, 0.35f, side.Item5));
			Aim(side.Item2, side.Item3, new Vector3(-2.1f, 0.15f, side.Item5 * 0.9f));
			Aim(side.Item3, side.Item4, new Vector3(-2.5f, 0.1f, side.Item5 * 0.9f));
		}

		// Back legs folded under the haunches, feet forward beside the belly
		foreach (var side in new[] { ("Bone.008", "Bone.009", "Bone.010", "Bone.010_end", -0.55f), ("Bone.011", "Bone.012", "Bone.013", "Bone.013_end", 0.55f) })
		{
			Aim(side.Item1, side.Item2, new Vector3(0.6f, 0.35f, side.Item5 * 1.25f));
			Aim(side.Item2, side.Item3, new Vector3(1.35f, 0.12f, side.Item5 * 1.3f));
			Aim(side.Item3, side.Item4, new Vector3(0.7f, 0.08f, side.Item5 * 1.3f));
		}

		// Tail curled round the side along the ground towards the paws
		Aim("Bone.004", "Bone.005", new Vector3(2.05f, 0.18f, 0.55f));
		Aim("Bone.005", "Bone.006", new Vector3(1.5f, 0.1f, 1.15f));
		Aim("Bone.006", "Bone.007", new Vector3(0.6f, 0.1f, 1.3f));
		Aim("Bone.007", "Bone.007_end", new Vector3(-0.3f, 0.1f, 1.2f));

		_spine = Bone("Bone.001");
		if (_spine) _spineScale = _spine.localScale;
	}

	private void LateUpdate()
	{
		if (!_spine) return;
		var breath = Mathf.Sin((Time.time + _phase) * breathing / 60 * 2 * Mathf.PI);
		_spine.localScale = _spineScale * (1 + breath * breathDepth);
	}
}
