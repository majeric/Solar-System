using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class SolarSystemSpawner : MonoBehaviour
{
	public CelestialBodyGenerator.ResolutionSettings resolutionSettings;

	[Header("Detail scaling")]
	// Bodies larger than the reference radius get proportionally higher mesh resolution,
	// so vertex spacing on large bodies stays close to that of a reference-sized body.
	public bool scaleResolutionWithRadius;
	public float referenceRadius = 200;
	public int maxResolution = 600;
	public int maxColliderResolution = 290;
	[Tooltip("Bodies walked on most, whose collider is their near mesh itself: the ground walked on is exactly the ground " +
	         "drawn (at 290 against 500 they were up to 2-3 m apart, and players sank into it), for a slower collider " +
	         "bake (about 0.7 s instead of 0.2 s)")]
	public string[] colliderIsNearMesh = { "Humble Abode" };

	private void Awake()
	{
		Spawn(0);
	}

	public void Spawn(int seed)
	{
		Stopwatch sw = Stopwatch.StartNew();

		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);

		foreach (CelestialBody body in bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				continue;
			}

			// Bodies with a hand-made model (e.g. a space station) have no placeholder to generate from
			BodyPlaceholder placeholder = body.gameObject.GetComponentInChildren<BodyPlaceholder>();
			if (!placeholder)
			{
				continue;
			}

			CelestialBodySettings template = placeholder.bodySettings;

			Destroy(placeholder.gameObject);

			GameObject holder = new GameObject("Body Generator");
			CelestialBodyGenerator generator = holder.AddComponent<CelestialBodyGenerator>();
			generator.transform.parent = body.transform;
			generator.gameObject.layer = body.gameObject.layer;
			generator.transform.localRotation = Quaternion.identity;
			generator.transform.localPosition = Vector3.zero;
			generator.transform.localScale = Vector3.one * body.radius;
			CelestialBodyGenerator.ResolutionSettings resolution = GetResolutionSettings(body.radius);
			// The generator makes the collider from the near mesh when their resolutions match (a copy: unscaled, the
			// settings are the spawner's own, shared by every body)
			if (System.Array.IndexOf(colliderIsNearMesh, body.bodyName) >= 0)
			{
				resolution = new CelestialBodyGenerator.ResolutionSettings { lod0 = resolution.lod0, lod1 = resolution.lod1, lod2 = resolution.lod2, collider = resolution.lod0 };
			}
			generator.resolutionSettings = resolution;

			generator.body = template;
		}

		Debug.Log("Generation time: " + sw.ElapsedMilliseconds + " ms.");
	}

	/// A body's mesh resolutions, scaled with its radius (the world layout reads the near mesh's from here too)
	public CelestialBodyGenerator.ResolutionSettings GetResolutionSettings(float radius)
	{
		if (!scaleResolutionWithRadius || referenceRadius <= 0)
		{
			return resolutionSettings;
		}

		// Clamp the multiplier itself (not each LOD) so the ratios between LOD levels are preserved
		float multiplier = Mathf.Clamp(radius / referenceRadius, 1, maxResolution / (float)resolutionSettings.lod0);
		return new CelestialBodyGenerator.ResolutionSettings
		{
			lod0 = Mathf.RoundToInt(resolutionSettings.lod0 * multiplier),
			lod1 = Mathf.RoundToInt(resolutionSettings.lod1 * multiplier),
			lod2 = Mathf.RoundToInt(resolutionSettings.lod2 * multiplier),
			collider = Mathf.Min(maxColliderResolution, Mathf.RoundToInt(resolutionSettings.collider * multiplier))
		};
	}
}