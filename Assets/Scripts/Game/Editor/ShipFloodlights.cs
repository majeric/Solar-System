using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Floodlights under a ship's hull for the prefab builders (Majeric, 2026-10-07: "Add flood lights to the jalopy and the
/// shuttle. I feel like we've lost the lights"): at each spot (x, z in the ship's frame) a real spot light just under the
/// hull's underside, found by a ray up through the baked model's own triangles, tilted forward and down to light the
/// ground ahead and below, with a glowing lens of the street lamps' lamp glass where the light comes from.
public static class ShipFloodlights
{
	private const string LensPath = "Assets/Graphics/Materials/Elysium/Elysium_LampGlassOn.mat";

	/// Adds the floodlights under a group named "Floodlights" (replacing one already there); returns what it did
	public static string Add(Transform root, Transform model, (float x, float z)[] spots, float tiltDown, float range, float angle)
	{
		Transform old = root.Find("Floodlights");
		if (old)
		{
			Object.DestroyImmediate(old.gameObject);
		}
		// Priority while the ship's flown (ShipLights: the planet's ground takes only the four most important lights near
		// it, and ordinary floodlights lit the bushes but left the ground black)
		if (!root.GetComponent<ShipLights>())
		{
			root.gameObject.AddComponent<ShipLights>();
		}
		GameObject group = new GameObject("Floodlights") { layer = root.gameObject.layer };
		group.transform.SetParent(root, false);
		Material lens = AssetDatabase.LoadAssetAtPath<Material>(LensPath);
		List<string> placed = new List<string>();
		foreach ((float x, float z) in spots)
		{
			if (!Underside(root, model, x, z, out float y))
			{
				placed.Add($"no hull over ({x}, {z})");
				continue;
			}
			string side = x < 0 ? "Left" : x > 0 ? "Right" : "Middle";
			GameObject lamp = new GameObject($"Floodlight {side}") { layer = root.gameObject.layer };
			lamp.transform.SetParent(group.transform, false);
			lamp.transform.localPosition = new Vector3(x, y - 0.08f, z);
			lamp.transform.localRotation = Quaternion.Euler(tiltDown, 0, 0);
			Light light = lamp.AddComponent<Light>();
			light.type = LightType.Spot;
			light.color = new Color(1f, 0.94f, 0.84f);
			light.intensity = 3;
			light.range = range;
			light.spotAngle = angle;
			light.innerSpotAngle = angle * 0.6f;
			light.shadows = LightShadows.None;
			// Not the ships themselves (their layer): with no shadows the light passed through the hull and lit up the
			// cabin and the nose from inside (Majeric, 2026-10-08: "the flood lights are entering the cockpit")
			light.cullingMask = ~(1 << root.gameObject.layer);

			// The lamp's lens, facing the way it shines, just behind the light
			GameObject glass = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			glass.name = "Lens";
			glass.layer = root.gameObject.layer;
			Object.DestroyImmediate(glass.GetComponent<Collider>());
			glass.transform.SetParent(lamp.transform, false);
			glass.transform.localPosition = new Vector3(0, 0, -0.03f);
			glass.transform.localScale = new Vector3(0.22f, 0.22f, 0.06f);
			glass.GetComponent<MeshRenderer>().sharedMaterial = lens;
			placed.Add($"{lamp.name} at {lamp.transform.localPosition:F2}");
		}
		return "floodlights: " + string.Join("; ", placed);
	}

	/// The lowest point of the model's surface straight above (x, z) in the root's frame: where the hull's underside is
	private static bool Underside(Transform root, Transform model, float x, float z, out float y)
	{
		y = float.MaxValue;
		Vector3 origin = new Vector3(x, -50, z);
		foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
		{
			Mesh mesh = filter.sharedMesh;
			if (!mesh)
			{
				continue;
			}
			Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
			Vector3[] vertices = mesh.vertices;
			int[] triangles = mesh.triangles;
			for (int t = 0; t + 2 < triangles.Length; t += 3)
			{
				Vector3 a = toRoot.MultiplyPoint3x4(vertices[triangles[t]]);
				Vector3 b = toRoot.MultiplyPoint3x4(vertices[triangles[t + 1]]);
				Vector3 c = toRoot.MultiplyPoint3x4(vertices[triangles[t + 2]]);
				if (RayUp(origin, a, b, c, out float height) && height < y)
				{
					y = height;
				}
			}
		}
		return y < float.MaxValue;
	}

	/// Where a ray straight up from origin crosses the triangle (its height), if it does
	private static bool RayUp(Vector3 origin, Vector3 a, Vector3 b, Vector3 c, out float height)
	{
		height = 0;
		// In plan (x, z): is the point inside the triangle?
		Vector2 p = new Vector2(origin.x, origin.z), pa = new Vector2(a.x, a.z), pb = new Vector2(b.x, b.z), pc = new Vector2(c.x, c.z);
		float d = (pb.y - pc.y) * (pa.x - pc.x) + (pc.x - pb.x) * (pa.y - pc.y);
		if (Mathf.Abs(d) < 1e-9f)
		{
			return false;
		}
		float u = ((pb.y - pc.y) * (p.x - pc.x) + (pc.x - pb.x) * (p.y - pc.y)) / d;
		float v = ((pc.y - pa.y) * (p.x - pc.x) + (pa.x - pc.x) * (p.y - pc.y)) / d;
		float w = 1 - u - v;
		if (u < 0 || v < 0 || w < 0)
		{
			return false;
		}
		height = u * a.y + v * b.y + w * c.y;
		return height > origin.y;
	}
}
