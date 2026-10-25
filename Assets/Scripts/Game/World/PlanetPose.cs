using UnityEngine;

namespace World
{
	/// A planet's pose as physics has it. Humble Abode's rigidbody is interpolated, so the transform that is drawn can
	/// stand a few metres from where its colliders are. Anything that reads the ground with a raycast or a collider
	/// (hit points, normals) must take it into the planet's frame with this pose, never the transform's, or what it
	/// places stands that far above or below the ground (2026-10-25: the floating landscaping). Things that are only
	/// drawn, and anything placed from the height field, belong to the transform and stay as they are.
	public static class PlanetPose
	{
		/// The planet's frame to the world where its colliders are
		public static Matrix4x4 LocalToPhysics(CelestialBody body)
		{
			Rigidbody rb = body.Rigidbody;
			return rb ? Matrix4x4.TRS(rb.position, rb.rotation, body.transform.lossyScale) : body.transform.localToWorldMatrix;
		}

		/// A point in the planet's frame, in the world where its colliders have it (aim a ray with this)
		public static Vector3 ToPhysics(CelestialBody body, Vector3 local)
		{
			return LocalToPhysics(body).MultiplyPoint3x4(local);
		}

		/// A direction in the planet's frame, as physics has it
		public static Vector3 DirectionToPhysics(CelestialBody body, Vector3 local)
		{
			return LocalToPhysics(body).MultiplyVector(local);
		}

		/// A world point (a raycast hit) in the planet's frame
		public static Vector3 ToLocal(CelestialBody body, Vector3 point)
		{
			return LocalToPhysics(body).inverse.MultiplyPoint3x4(point);
		}

		/// A world direction (a hit normal) in the planet's frame
		public static Vector3 DirectionToLocal(CelestialBody body, Vector3 direction)
		{
			return LocalToPhysics(body).inverse.MultiplyVector(direction);
		}
	}
}
