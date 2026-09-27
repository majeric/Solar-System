using UnityEngine;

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

	private void Awake()
	{
		Spawn(0);
	}

	public void Spawn(int seed)
	{
		var sw = System.Diagnostics.Stopwatch.StartNew();

		var prng = new PRNG(seed);
		var bodies = FindObjectsOfType<CelestialBody>();

		foreach (var body in bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				continue;
			}

			// Bodies with a hand-made model (e.g. a space station) have no placeholder to generate from
			var placeholder = body.gameObject.GetComponentInChildren<BodyPlaceholder>();
			if (!placeholder)
			{
				continue;
			}

			var template = placeholder.bodySettings;

			Destroy(placeholder.gameObject);

			var holder = new GameObject("Body Generator");
			var generator = holder.AddComponent<CelestialBodyGenerator>();
			generator.transform.parent = body.transform;
			generator.gameObject.layer = body.gameObject.layer;
			generator.transform.localRotation = Quaternion.identity;
			generator.transform.localPosition = Vector3.zero;
			generator.transform.localScale = Vector3.one * body.radius;
			generator.resolutionSettings = GetResolutionSettings(body.radius);

			generator.body = template;
		}

		Debug.Log("Generation time: " + sw.ElapsedMilliseconds + " ms.");
	}

	private CelestialBodyGenerator.ResolutionSettings GetResolutionSettings(float radius)
	{
		if (!scaleResolutionWithRadius || referenceRadius <= 0)
		{
			return resolutionSettings;
		}

		// Clamp the multiplier itself (not each LOD) so the ratios between LOD levels are preserved
		var multiplier = Mathf.Clamp(radius / referenceRadius, 1, maxResolution / (float)resolutionSettings.lod0);
		return new CelestialBodyGenerator.ResolutionSettings
		{
			lod0 = Mathf.RoundToInt(resolutionSettings.lod0 * multiplier),
			lod1 = Mathf.RoundToInt(resolutionSettings.lod1 * multiplier),
			lod2 = Mathf.RoundToInt(resolutionSettings.lod2 * multiplier),
			collider = Mathf.Min(maxColliderResolution, Mathf.RoundToInt(resolutionSettings.collider * multiplier))
		};
	}
}