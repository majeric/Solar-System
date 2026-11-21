using System.Collections.Generic;
using UnityEngine;

/// Renders of a railway portal from the same spots every time, for before and after: at eye level on the track, from
/// 30 m up, close over the roof, and from inside the bore looking out. Portals by number, as the tunnel-portal-N test sites
public static class PortalViews
{
	/// Eye level on the track this far out from the face, up and back for the view from above, and how far inside (m)
	private const float Out = 28, Eye = 1.8f, AboveUp = 30, AboveOut = 36, Inside = 26;

	/// The close view of the roof: this far out from the face and up over the ballast (m)
	private const float RoofOut = 9, RoofUp = 20;

	/// A bore's lamps over the ballast (m)
	private const float LampHeight = 4.5f;

	/// The four renders into a folder, named with the label; what was done
	public static string Shots(int number, string folder, string label)
	{
		CelestialBody body = System.Array.Find(Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None), b => b.bodyName == "Humble Abode");
		List<Layout.PadEdit> portals = new List<Layout.PadEdit>(Layout.LayoutGround.PortalsOf(body));
		IRotatingFrame frame = body ? RotatingFrame.Of(body) : null;
		if (frame == null || number < 0 || number >= portals.Count)
		{
			return $"no portal {number} of {portals.Count}";
		}
		Layout.PadEdit portal = portals[number];
		Vector3 up = frame.PhysicsRotation * portal.centre.normalized;
		Vector3 forward = frame.PhysicsRotation * portal.forward;
		Vector3 face = frame.ToWorld(portal.centre.normalized * (body.radius + portal.height));
		void Shot(Vector3 from, Vector3 to, string name) => SceneCapture.CaptureFrom(from, Quaternion.LookRotation(to - from, up), $"{folder}/{label}-{name}.png");

		Vector3 opening = face + up * 3;
		// On the ground out there: the line climbs or falls towards the portal
		Vector3 eyeLevel = face - forward * Out + up * Eye;
		if (Physics.Raycast(face - forward * Out + up * 200, -up, out RaycastHit ground, 400, ~0, QueryTriggerInteraction.Ignore))
		{
			eyeLevel = ground.point + up * Eye;
		}
		Shot(eyeLevel, opening, "eye");
		Shot(face - forward * AboveOut + up * AboveUp, opening, "above");
		// Down onto the roof behind the wall, where the hill's cut edge meets the slab (the gap of 2026-11-20 showed here)
		Shot(face - forward * RoofOut + up * RoofUp, face + forward * 5 + up * Layout.WorldTunnels.WallTop, "roof");
		// Inside, by the lamp nearest the spot: the line climbs or falls in there, and a lamp knows how high it is
		Vector3 spot = face + forward * Inside;
		Light nearest = null;
		foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (light.name.StartsWith("Lamp") && (!nearest || (light.transform.position - spot).sqrMagnitude < (nearest.transform.position - spot).sqrMagnitude))
			{
				nearest = light;
			}
		}
		Vector3 eye = nearest ? nearest.transform.position - up * (LampHeight - Eye) : spot + up * Eye;
		Shot(eye, face + up * Eye, "inside");
		return $"portal {number}: face at {face}, sides {portal.sides:F0} m";
	}
}
