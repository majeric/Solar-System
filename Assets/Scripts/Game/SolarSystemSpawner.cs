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

	/// How a solar system builds its bodies' terrain: everything the spawner holds, in a form a scene without a spawner can
	/// keep. The Planet Workshop builds a body with its own system's (Majeric, 2026-11-11: "an identical copy of what's in the
	/// solar system"), so the two can't come apart: there is one place the numbers are worked out
	[System.Serializable]
	public class Detail
	{
		/// False until read from a spawner
		public bool known;
		public CelestialBodyGenerator.ResolutionSettings resolution = new CelestialBodyGenerator.ResolutionSettings();
		public bool scaleWithRadius;
		public float referenceRadius = 200;
		public int maxResolution = 600;
		public int maxColliderResolution = 290;
		public string[] colliderIsNearMesh = { "Humble Abode" };

		/// A body's mesh resolutions, scaled with its radius
		public CelestialBodyGenerator.ResolutionSettings Scaled(float radius)
		{
			if (!scaleWithRadius || referenceRadius <= 0)
			{
				return resolution;
			}

			// Clamp the multiplier itself (not each LOD) so the ratios between LOD levels are preserved
			float multiplier = Mathf.Clamp(radius / referenceRadius, 1, maxResolution / (float)resolution.lod0);
			return new CelestialBodyGenerator.ResolutionSettings
			{
				lod0 = Mathf.RoundToInt(resolution.lod0 * multiplier),
				lod1 = Mathf.RoundToInt(resolution.lod1 * multiplier),
				lod2 = Mathf.RoundToInt(resolution.lod2 * multiplier),
				collider = Mathf.Min(maxColliderResolution, Mathf.RoundToInt(resolution.collider * multiplier))
			};
		}

		/// A body's own: scaled, and for the bodies walked on most the collider made from the near mesh itself (the generator
		/// does that when their resolutions match; a copy, as unscaled the settings are shared by every body)
		public CelestialBodyGenerator.ResolutionSettings For(string bodyName, float radius)
		{
			CelestialBodyGenerator.ResolutionSettings scaled = Scaled(radius);
			if (colliderIsNearMesh == null || System.Array.IndexOf(colliderIsNearMesh, bodyName) < 0)
			{
				return scaled;
			}
			return new CelestialBodyGenerator.ResolutionSettings { lod0 = scaled.lod0, lod1 = scaled.lod1, lod2 = scaled.lod2, collider = scaled.lod0 };
		}
	}

	/// This spawner's settings
	public Detail Settings => new Detail
	{
		known = true, resolution = resolutionSettings, scaleWithRadius = scaleResolutionWithRadius, referenceRadius = referenceRadius, maxResolution = maxResolution,
		maxColliderResolution = maxColliderResolution, colliderIsNearMesh = colliderIsNearMesh,
	};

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
			generator.resolutionSettings = Settings.For(body.bodyName, body.radius);

			generator.body = template;
		}

		Debug.Log("Generation time: " + sw.ElapsedMilliseconds + " ms.");
	}

	/// A body's mesh resolutions, scaled with its radius (the world layout reads the near mesh's from here too)
	public CelestialBodyGenerator.ResolutionSettings GetResolutionSettings(float radius) => Settings.Scaled(radius);
}