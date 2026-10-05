using System.Collections.Generic;
using UnityEngine;

/// The visible air inside a spinning ring habitat: drawn by PlanetEffects as a post-processing pass alongside the
/// planets' atmospheres (see HabitatAtmosphere.shader).
[RequireComponent(typeof(SpinHabitat))]
public class HabitatAtmosphere : MonoBehaviour
{
	private static readonly int BlueNoiseId = Shader.PropertyToID("_BlueNoise");
	private static readonly int AxisId = Shader.PropertyToID("axis");
	private static readonly int CentreId = Shader.PropertyToID("centre");
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int FadeHeightId = Shader.PropertyToID("fadeHeight");
	private static readonly int FloorRadiusId = Shader.PropertyToID("floorRadius");
	private static readonly int HalfWidthId = Shader.PropertyToID("halfWidth");
	private static readonly int NumStepsId = Shader.PropertyToID("numSteps");
	private static readonly int RimRadiusId = Shader.PropertyToID("rimRadius");
	private static readonly int ScatteringId = Shader.PropertyToID("scattering");
	private static readonly int SunIntensityId = Shader.PropertyToID("sunIntensity");
	private static readonly int WallThicknessId = Shader.PropertyToID("wallThickness");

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
		foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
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
		float r = _habitat.floorRadius;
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
		_material.SetVector(CentreId, transform.position);
		_material.SetVector(AxisId, transform.up);
		_material.SetFloat(FloorRadiusId, _habitat.floorRadius);
		_material.SetFloat(RimRadiusId, _habitat.floorRadius - _habitat.wallHeight);
		_material.SetFloat(HalfWidthId, _habitat.halfWidth);
		_material.SetFloat(WallThicknessId, wallThickness);
		_material.SetFloat(FadeHeightId, fadeHeight);
		_material.SetVector(ScatteringId, Scattering);
		_material.SetFloat(SunIntensityId, sunIntensity);
		_material.SetInt(NumStepsId, steps);
		_material.SetTexture(BlueNoiseId, blueNoise);
		Vector3 toSun = _sun ? (_sun.transform.position - transform.position).normalized : Vector3.up;
		_material.SetVector(DirToSunId, toSun);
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
