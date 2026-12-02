using UnityEngine;

/// A ladder up an Ark spoke, from its pod's floor to the hub (Majeric, 2026-12-02: "make the ladders climable and they
/// should extend into the ring itself"): climbed by script as the ship's is (Climbable, PlayerController.ClimbLadder),
/// in its ring's frame, so it carries the climber round with the spin. Its place is kept in the ring's own space and
/// read through the ring's physics pose each time.
public class ArkLadder : Climbable
{
	private ArkRing _ring;
	private Vector3 _topLocal;
	private Quaternion _rotationLocal;
	private float _length;

	/// Its ring, the top of its rails and its frame's turn in the ring's own space, and its length down to the floor
	public void Setup(ArkRing ring, Vector3 topLocal, Quaternion rotationLocal, float length)
	{
		_ring = ring;
		_topLocal = topLocal;
		_rotationLocal = rotationLocal;
		_length = length;
	}

	public override bool Deployed => _ring && _ring.Body;
	public override bool GrabWithKey => true;
	public override bool MantleAtTop => false;
	public override float Length => _length;
	public override Quaternion Rotation => _ring.PhysicsRotation * _rotationLocal;
	public override Vector3 Top => _ring.ToWorld(_topLocal);
	public override Vector3 VelocityAt(Vector3 point) => _ring.VelocityAt(point);
}
