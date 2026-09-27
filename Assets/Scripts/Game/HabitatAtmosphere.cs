using System.Collections.Generic;
using UnityEngine;

/// The visible air inside a spinning ring habitat: drawn by PlanetEffects as a post-processing pass alongside the
/// planets' atmospheres (see HabitatAtmosphere.shader).
[RequireComponent(typeof(SpinHabitat))]
public class HabitatAtmosphere : MonoBehaviour
{
	public static readonly List<HabitatAtmosphere> All = new();

	public Shader shader;
	public Texture2D blueNoise;

	[Tooltip("Wavelengths used for Rayleigh scattering, in nanometres (red, green, blue)")]
	public Vector3 wavelengths = new(680, 550, 440);
	[Tooltip("Multiplier on sea-level air's scattering. 1 is real air: a faint haze over the kilometres across the ring")]
	public float scatteringStrength = 3;
	[Tooltip("Brightness of sunlit air")]
	public float sunIntensity = 6;
	[Tooltip("The air thins out over this many metres just below the rim")]
	public float fadeHeight = 25;
	[Tooltip("Thickness of the ring's side walls, in metres")]
	public float wallThickness = 20;
	[Range(4, 64)] public int steps = 24;

	private SpinHabitat _habitat;
	private CelestialBody _sun;
	private Material _material;

	private void OnEnable()
	{
		All.Add(this);
	}

	private void OnDisable()
	{
		All.Remove(this);
	}

	private void Awake()
	{
		_habitat = GetComponent<SpinHabitat>();
		foreach (var body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body;
			}
		}
	}

	/// Rayleigh scattering coefficients of sea-level air, per metre: 5.8e-6, 13.5e-6, 33.1e-6 at 680, 550, 440 nm,
	/// scaling as 1 / wavelength^4
	private Vector3 Scattering
	{
		get
		{
			const float blueAt440 = 33.1e-6f;
			Vector3 k = new(Mathf.Pow(440 / wavelengths.x, 4), Mathf.Pow(440 / wavelengths.y, 4), Mathf.Pow(440 / wavelengths.z, 4));
			return k * (blueAt440 * scatteringStrength);
		}
	}

	/// Whether the ring could be in view: the camera's frustum touches its bounds
	public bool IsVisible(Plane[] frustum)
	{
		var r = _habitat.floorRadius;
		return GeometryUtility.TestPlanesAABB(frustum, new Bounds(transform.position, Vector3.one * (2 * r)));
	}

	public Material GetMaterial()
	{
		if (!shader)
		{
			return null;
		}

		if (_material == null)
		{
			_material = new Material(shader) { hideFlags = HideFlags.DontSave };
		}

		// The rendered (interpolated) pose, to match the rendered scene
		_material.SetVector("centre", transform.position);
		_material.SetVector("axis", transform.up);
		_material.SetFloat("floorRadius", _habitat.floorRadius);
		_material.SetFloat("rimRadius", _habitat.floorRadius - _habitat.wallHeight);
		_material.SetFloat("halfWidth", _habitat.halfWidth);
		_material.SetFloat("wallThickness", wallThickness);
		_material.SetFloat("fadeHeight", fadeHeight);
		_material.SetVector("scattering", Scattering);
		_material.SetFloat("sunIntensity", sunIntensity);
		_material.SetInt("numSteps", steps);
		_material.SetTexture("_BlueNoise", blueNoise);
		var toSun = _sun ? (_sun.transform.position - transform.position).normalized : Vector3.up;
		_material.SetVector("dirToSun", toSun);
		return _material;
	}

	private void OnDestroy()
	{
		if (_material)
		{
			Destroy(_material);
		}
	}
}
