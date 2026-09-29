using UnityEngine;

namespace Asteroids
{
	/// A rock near the ship made real: a kinematic body with a convex collider, carried along its orbit by the belt
	/// (AsteroidProxies), so it can be bumped into, landed on and walked on. It's one of a small pool, handed from rock to
	/// rock as the ship moves through the belt.
	public class AsteroidProxy : MonoBehaviour
	{
		/// The rock it stands for (-1 when it's back in the pool)
		public int Index { get; internal set; } = -1;

		public Rigidbody Rigidbody { get; internal set; }
		public MeshFilter Filter { get; internal set; }
		public MeshRenderer Renderer { get; internal set; }
		public MeshCollider Collider { get; internal set; }
		public MaterialPropertyBlock Block { get; internal set; }

		/// Its velocity (orbit, plus the sun's own motion) and spin, set every physics step
		public Vector3 Velocity { get; internal set; }
		public Vector3 AngularVelocity { get; internal set; }
		public float MeanRadius { get; internal set; }

		/// Velocity of the rock's surface at a point. A kinematic rigidbody moved with MovePosition doesn't report the
		/// velocity it moves with, so the astronaut asks this instead (PlayerController.VelocityOf), as for the ship
		public Vector3 VelocityAt(Vector3 point)
		{
			return Velocity + Vector3.Cross(AngularVelocity, point - Rigidbody.position);
		}
	}
}
