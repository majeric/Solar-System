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

	public Vector3 Up => Rotation * Vector3.up;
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
			if (!c.Deployed)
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
}
