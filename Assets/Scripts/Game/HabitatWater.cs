using System.Collections.Generic;
using UnityEngine;

/// The water inside a spinning ring habitat: one level everywhere, a cylinder just below the floor, so the canal's bed
/// and every lake basin fill themselves. Drawn by PlanetEffects with the planets' ocean shading (HabitatWater.shader),
/// before the habitat's air so the air hazes it.
[RequireComponent(typeof(SpinHabitat))]
public class HabitatWater : MonoBehaviour
{
	private static readonly int AxisId = Shader.PropertyToID("axis");
	private static readonly int CentreId = Shader.PropertyToID("centre");
	private static readonly int DepthScaleId = Shader.PropertyToID("depthScale");
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int FloorRadiusId = Shader.PropertyToID("floorRadius");
	private static readonly int HabitatToWorldId = Shader.PropertyToID("habitatToWorld");
	private static readonly int HalfWidthId = Shader.PropertyToID("halfWidth");
	private static readonly int RimRadiusId = Shader.PropertyToID("rimRadius");
	private static readonly int WallThicknessId = Shader.PropertyToID("wallThickness");
	private static readonly int WaterRadiusId = Shader.PropertyToID("waterRadius");
	private static readonly int WorldToHabitatId = Shader.PropertyToID("worldToHabitat");

	public static readonly List<HabitatWater> All = new();

	public Shader shader;
	[Tooltip("The look of the water: the planets' ocean settings")]
	public OceanSettings ocean;
	[Tooltip("The water's level, metres above the flat floor (negative: below it). Matches FairWeather.GroundSpace.Ring.WaterLevel")]
	public float waterLevel = -1f;
	[Tooltip("Metres standing in for a planet's radius in the ocean settings' depth and wave scales")]
	public float depthScale = 60;
	[Tooltip("Thickness of the ring's side walls, in metres")]
	public float wallThickness = 20;

	private SpinHabitat _habitat;
	private CelestialBody _sun;
	private Material _material;

	/// Radius of the water's surface from the spin axis
	public float SurfaceRadius => _habitat ? _habitat.floorRadius - waterLevel : 0;

	private void OnEnable() => All.Add(this);
	private void OnDisable() => All.Remove(this);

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

	public bool IsVisible(Plane[] frustum)
	{
		float r = _habitat.floorRadius;
		return GeometryUtility.TestPlanesAABB(frustum, new Bounds(transform.position, Vector3.one * (2 * r)));
	}

	public Material GetMaterial()
	{
		if (!shader || !ocean)
		{
			return null;
		}

		if (_material == null)
		{
			_material = new Material(shader) { hideFlags = HideFlags.DontSave };
		}

		ocean.SetProperties(_material, 0, false);
		// The rendered (interpolated) pose, to match the rendered scene
		_material.SetVector(CentreId, transform.position);
		_material.SetVector(AxisId, transform.up);
		_material.SetFloat(WaterRadiusId, SurfaceRadius);
		_material.SetFloat(FloorRadiusId, _habitat.floorRadius);
		_material.SetFloat(RimRadiusId, _habitat.floorRadius - _habitat.wallHeight);
		_material.SetFloat(HalfWidthId, _habitat.halfWidth);
		_material.SetFloat(WallThicknessId, wallThickness);
		_material.SetFloat(DepthScaleId, depthScale);
		_material.SetMatrix(WorldToHabitatId, transform.worldToLocalMatrix);
		_material.SetMatrix(HabitatToWorldId, transform.localToWorldMatrix);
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
