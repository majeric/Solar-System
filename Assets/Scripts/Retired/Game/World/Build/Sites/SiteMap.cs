using UnityEngine;

namespace World
{
	/// A flat map of a patch of the planet about a centre direction (the ground edits' gnomonic map): metres east and
	/// north of the centre, in the planet's own space
	public readonly struct SiteMap
	{
		public readonly Vector3 Centre, East, North;
		public readonly float Radius;

		public SiteMap(Vector3 centre, Vector3 eastHint, float radius)
		{
			Centre = centre.normalized;
			East = Vector3.ProjectOnPlane(eastHint, Centre).normalized;
			North = Vector3.Cross(Centre, East);
			Radius = radius;
		}

		public Vector3 Direction(Vector2 map) => (Centre + East * (map.x / Radius) + North * (map.y / Radius)).normalized;

		public Vector2 ToMap(Vector3 direction)
		{
			float c = Vector3.Dot(direction, Centre);
			return new Vector2(Vector3.Dot(direction, East), Vector3.Dot(direction, North)) * (Radius / c);
		}

		/// A tangent at a place, turned yaw degrees about its up from the planet's east
		public static Vector3 EastAt(Vector3 up, float yawDegrees)
		{
			Vector3 u = up.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, u);
			if (east.sqrMagnitude < 1e-6f)
			{
				east = Vector3.right;
			}

			return Quaternion.AngleAxis(yawDegrees, u) * east.normalized;
		}
	}
}
