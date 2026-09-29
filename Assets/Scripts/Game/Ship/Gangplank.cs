using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// The telescoping gangplank stowed under the ship's tail. When the ship parks it slides aft out of its recess, a
/// cradle lifts it to the door's threshold, and it hinges down and extends until its foot rests on the ground; when
/// the ship unparks (thrust, or a teleport) it comes back in. The fit is the one worked out in Blender (plank_fit in
/// build_ship.py): the shortest plank that lands at 30 degrees or less, else the full length steepened until the foot
/// is down, up to the astronaut's 50 degree slope limit; failing that there is no plank and the jump-down fallback
/// applies. The sections' colliders belong to the ship's rigidbody (kinematic while parked), so the astronaut's
/// vehicle detection keeps working on the plank.
public class Gangplank : MonoBehaviour
{
	public Transform pivot;
	public Transform cradle;
	[Tooltip("Where the hinge sits when deployed (at the threshold) and when stowed (in the belly recess)")]
	public Transform deployedPoint, stowedPoint;
	[Tooltip("The telescoping sections, root first")]
	public Transform[] sections;
	public float sectionLength = 2.9f;
	public float overlap = 0.3f;
	[Tooltip("The steepest angle the fit prefers, in degrees below the ship's floor")]
	public float preferredAngle = 30;
	[Tooltip("The steepest the plank will go to reach ground that drops away (the astronaut's slope limit)")]
	public float steepestAngle = 50;
	public float shallowestAngle = 5;
	public float slideTime = 1, liftTime = 1, extendTime = 2.5f, retractTime = 1.5f;

	private enum Phase { Stowed, Slide, Lift, Extend, Deployed, Retract }

	private Ship _ship;
	private Rigidbody _rb;
	private Collider[] _colliders;
	private Phase _phase;
	private float _t;
	private float _angle;
	private float _length;
	private float _sign;
	private Quaternion _pivotRest;
	private Vector3 _retractFrom;   // (slide, lift, extend) fractions when the retraction began

	/// Out and resting on the ground
	public bool Deployed => _phase == Phase.Deployed;

	/// Whether the plank should come out when the ship parks. P at a door button toggles it: it retracts at once, and
	/// comes back out (if the ship is parked) when it's wanted again
	public bool Wanted { get; private set; } = true;

	public void Toggle() => Wanted = !Wanted;

	/// Fully stowed in the recess
	public bool Stowed => _phase == Phase.Stowed;

	/// The plank's angle below the floor and its extended length, when deployed
	public float Angle => _angle;
	public float Length => _length;

	/// Where the foot is (the end of the last section), in the world
	public Vector3 Foot => PhysicsPoint(sections.Length > 0 ? sections[sections.Length - 1].TransformPoint(0, sectionLength + 0.2f, 0) : pivot.position);

	/// A point on the rendered ship carried to the ship's physics pose. Parked, the ship is kinematic and interpolated:
	/// its transform trails the physics pose by up to a step, which on a habitat moving at orbital speed is metres, and
	/// rays cast from the rendered hinge met the pad metres off (a 3 m plank ending 2 m in the air)
	private Vector3 PhysicsPoint(Vector3 rendered)
	{
		return _rb.position + _rb.rotation * _ship.transform.InverseTransformPoint(rendered);
	}

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
		// From the hierarchy, not Ship.Rigidbody: Ship's own Awake may not have run yet
		_rb = _ship.GetComponent<Rigidbody>();
		_colliders = sections.SelectMany(s => s.GetComponentsInChildren<Collider>(true)).Where(c => !c.isTrigger).ToArray();
		_pivotRest = pivot.localRotation;
		SetColliders(false);
		Pose(0, 0, 0);
	}

	private void Update()
	{
		var parked = _ship.IsParked && Wanted;
		switch (_phase)
		{
			case Phase.Stowed:
				if (parked && Fit(out _angle, out _length))
				{
					_phase = Phase.Slide;
					_t = 0;
				}

				break;
			case Phase.Slide:
				if (!parked) Retract(_t / slideTime, 0, 0);
				else if (Advance(slideTime, out var s)) _phase = Phase.Lift;
				else Pose(s, 0, 0);
				break;
			case Phase.Lift:
				if (!parked) Retract(1, _t / liftTime, 0);
				else if (Advance(liftTime, out var l)) _phase = Phase.Extend;
				else Pose(1, l, 0);
				break;
			case Phase.Extend:
				if (!parked) Retract(1, 1, _t / extendTime);
				else if (Advance(extendTime, out var e))
				{
					_phase = Phase.Deployed;
					Pose(1, 1, 1);
					SetColliders(true);
				}
				else Pose(1, 1, e);
				break;
			case Phase.Deployed:
				if (!parked) Retract(1, 1, 1);
				break;
			case Phase.Retract:
				// The three motions reverse in order (extension, lift, slide), sharing the retract time between them
				_t += Time.deltaTime / Mathf.Max(0.01f, retractTime);
				var total = _retractFrom.x + _retractFrom.y + _retractFrom.z;
				var left = total * (1 - Mathf.Clamp01(_t));
				Pose(Mathf.Clamp01(left), Mathf.Clamp01(left - _retractFrom.x), Mathf.Clamp01(left - _retractFrom.x - _retractFrom.y));
				if (_t >= 1)
				{
					_phase = Phase.Stowed;
					Pose(0, 0, 0);
				}

				break;
		}
	}

	private bool Advance(float duration, out float fraction)
	{
		_t += Time.deltaTime;
		fraction = Mathf.Clamp01(_t / Mathf.Max(0.01f, duration));
		if (_t < duration) return false;
		_t = 0;
		return true;
	}

	/// Starts bringing the plank in from wherever it got to. Its colliders go at once: a plank still touching the
	/// ground as the ship lifts off would drag the ship about
	private void Retract(float slide, float lift, float extend)
	{
		SetColliders(false);
		_retractFrom = new Vector3(Mathf.Clamp01(slide), Mathf.Clamp01(lift), Mathf.Clamp01(extend));
		_phase = Phase.Retract;
		_t = 0;
	}

	private void SetColliders(bool on)
	{
		foreach (var c in _colliders) c.enabled = on;
	}

	/// The plank's pose from three fractions: slid aft out of the recess, lifted to the threshold, and hinged down and
	/// extended. The hinge's stowed and deployed positions differ along the model's aft (local y) and up (local z)
	private void Pose(float slide, float lift, float extend)
	{
		var stow = stowedPoint.localPosition;
		var dep = deployedPoint.localPosition;
		var p = new Vector3(dep.x, Mathf.Lerp(stow.y, dep.y, slide), Mathf.Lerp(stow.z, dep.z, lift));
		pivot.localPosition = p;
		if (cradle) cradle.localPosition = p;
		if (_sign == 0) _sign = HingeSign();
		pivot.localRotation = _pivotRest * Quaternion.AngleAxis(_sign * _angle * extend, Vector3.right);
		var per = sections.Length > 1 ? Mathf.Clamp((_length - sectionLength) / (sections.Length - 1), 0, sectionLength - overlap) : 0;
		for (var k = 0; k < sections.Length; k++)
		{
			// Stowed, the sections nest forward of the hinge; extending, each slides out along the hinge's aft
			sections[k].localPosition = new Vector3(0, Mathf.Lerp(-sectionLength, per * k, extend), 0);
		}
	}

	/// Which way round the hinge swings the foot down (the model's handedness decides it)
	private float HingeSign()
	{
		var up = _ship.transform.up;
		var hinge = pivot.position;
		var best = 1f;
		var lowest = float.MaxValue;
		foreach (var sign in new[] { 1f, -1f })
		{
			pivot.localRotation = _pivotRest * Quaternion.AngleAxis(sign * 30, Vector3.right);
			var h = Vector3.Dot(pivot.TransformPoint(0, 1, 0) - hinge, up);
			if (h < lowest)
			{
				lowest = h;
				best = sign;
			}
		}

		pivot.localRotation = _pivotRest;
		return best;
	}

	/// The fit: the angle and extension whose foot lands on the ground, preferring the shortest plank at the
	/// preferred angle or shallower, then steepening for ground that drops away. Rays go from the deployed hinge along
	/// the plank's centre line; the ground is anything solid that isn't the ship or the astronaut.
	public bool Fit(out float angle, out float length)
	{
		angle = 0;
		length = 0;
		var up = _rb.rotation * Vector3.up;
		var aft = _rb.rotation * Vector3.back;
		var hinge = PhysicsPoint(deployedPoint.position) + up * 0.08f;
		var lMin = sectionLength;
		var lMax = sectionLength + (sections.Length - 1) * (sectionLength - overlap);
		foreach (var a in Candidates())
		{
			var rad = a * Mathf.Deg2Rad;
			var dir = aft * Mathf.Cos(rad) - up * Mathf.Sin(rad);
			if (!Ground(hinge, dir, lMax + 0.6f, out var d) || d < lMin || d > lMax + 0.4f || !Clear(hinge, dir, d, up)) continue;
			angle = a;
			length = Mathf.Clamp(d - 0.35f, lMin, lMax);
			return true;
		}

		return false;
	}

	private IEnumerable<float> Candidates()
	{
		for (var a = preferredAngle; a >= shallowestAngle; a -= 1) yield return a;
		for (var a = preferredAngle + 1; a <= steepestAngle; a += 1) yield return a;
	}

	private bool Ground(Vector3 from, Vector3 dir, float range, out float distance)
	{
		distance = float.MaxValue;
		foreach (var hit in Physics.RaycastAll(from, dir, range, ~0, QueryTriggerInteraction.Ignore))
		{
			if (hit.rigidbody == _rb || hit.collider.transform.IsChildOf(_ship.transform) || (hit.rigidbody && hit.rigidbody.GetComponent<PlayerController>())) continue;
			distance = Mathf.Min(distance, hit.distance);
		}

		return distance < float.MaxValue;
	}

	/// Nothing along the plank is under the ground (a rock or a pad's rim in the way)
	private bool Clear(Vector3 from, Vector3 dir, float length, Vector3 up)
	{
		for (var s = 1f; s < length - 0.5f; s += 1)
		{
			var p = from + dir * s;
			if (Ground(p + up * 0.35f, -up, 0.35f, out _)) return false;
		}

		return true;
	}
}
