using System.Collections.Generic;
using UnityEngine;

/// Something the astronaut climbs by script (PlayerController.ClimbLadder): the ship's telescoping ladder (Ladder), the
/// Ark's spoke ladders (ArkLadder). Each has a frame from its physics pose: x across the rungs, y up the rails, and
/// "outward" (its -z) away from the wall it stands on, where the climber hangs; the origin at the top of the rails.
/// At the top the climber goes on over the edge, back towards the wall; at the foot they are let go.
public abstract class Climbable : MonoBehaviour
{
	/// Everything climbable in the scene, for the astronaut to find one
	public static readonly List<Climbable> All = new();

	/// Out and climbable (the ship's ladder is stowed while the ship flies)
	public abstract bool Deployed { get; }

	/// From the top of the rails to the foot
	public abstract float Length { get; }

	/// The frame's turn, and the top of the rails, from the physics pose
	public abstract Quaternion Rotation { get; }
	public abstract Vector3 Top { get; }

	/// How the rails move through the world at a point on them
	public abstract Vector3 VelocityAt(Vector3 point);

	/// How far above the ground under it the foot stops
	public virtual float FootClearance => 0;

	/// Taken hold of with F from within reach (floating up to it or standing by it) and let go with F, rather than by
	/// walking into it; the climber is turned to face it, feet to its foot (the Ark's: Majeric, 2026-12-02, "the auto
	/// attach is kind of arbitrary")
	public virtual bool GrabWithKey => false;

	/// Whether climbing past the top carries on over the edge (the ship's porch); otherwise the climb stops there
	public virtual bool MantleAtTop => true;

	public Vector3 Up => Rotation * Vector3.up;

	/// Towards the wall it stands on
	public Vector3 Inward => Rotation * Vector3.forward;
	public Vector3 Outward => Rotation * Vector3.back;

	public void Local(Vector3 world, out float across, out float along, out float outward)
	{
		Vector3 l = Quaternion.Inverse(Rotation) * (world - Top);
		across = l.x;
		along = l.y;
		outward = -l.z;
	}

	public Vector3 Offset(float across, float along, float outward) => Rotation * new Vector3(across, along, -outward);

	protected virtual void OnEnable() => All.Add(this);

	protected virtual void OnDisable() => All.Remove(this);

	/// The climbable the astronaut (feet at this point) is in front of: a hand's reach either side of the rails, from
	/// just over the top's edge to a stride out, and from the ground under the foot to a little over the top
	public static Climbable Near(Vector3 feet)
	{
		foreach (Climbable c in All)
		{
			if (!c.Deployed || c.GrabWithKey)
			{
				continue;
			}
			c.Local(feet, out float across, out float along, out float outward);
			if (Mathf.Abs(across) <= 0.7f && outward >= -0.35f && outward <= 1.3f && along >= -c.Length - c.FootClearance - 0.35f && along <= 0.35f)
			{
				return c;
			}
		}

		return null;
	}

	/// The nearest climbable taken hold of with F that the astronaut (body's middle at this point) can reach: within an
	/// arm and a half of its rails, on the climbing side, anywhere from its foot to a little over its top
	public static Climbable InReach(Vector3 middle)
	{
		Climbable best = null;
		float nearest = float.MaxValue;
		foreach (Climbable c in All)
		{
			if (!c.Deployed || !c.GrabWithKey)
			{
				continue;
			}
			c.Local(middle, out float across, out float along, out float outward);
			if (Mathf.Abs(across) > 1.2f || outward < -0.3f || outward > 1.8f || along < -c.Length - 0.5f || along > 1.5f)
			{
				continue;
			}
			float distance = across * across + outward * outward;
			if (distance < nearest)
			{
				nearest = distance;
				best = c;
			}
		}

		return best;
	}
}
