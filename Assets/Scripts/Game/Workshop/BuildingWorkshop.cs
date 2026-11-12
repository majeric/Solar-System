using System.Collections.Generic;
using FairWeather;
using UnityEngine;

/// A builder scene for Fair Weather's building grammar, like the Planet Workshop for planets: one building of any
/// form, rebuilt the moment a setting changes in the Inspector, standing on a plain floor under a sun, without
/// loading the solar system. The grammar works in ring space (the ring's curve, its up towards the axis), so the
/// building is made at the ring's start (s 0, a 0) and the whole thing is turned and moved to stand upright at the
/// world's origin. Where the grammar asks for plants (terrace edges, roofs) small green markers show. Make the scene
/// with Tools &gt; Fair Weather &gt; Building Workshop.
[ExecuteAlways]
public class BuildingWorkshop : MonoBehaviour
{
	private static readonly int FairWeatherAxisId = Shader.PropertyToID("_FairWeatherAxis");
	private static readonly int FairWeatherBounceId = Shader.PropertyToID("_FairWeatherBounce");
	private static readonly int FairWeatherCentreId = Shader.PropertyToID("_FairWeatherCentre");
	private static readonly int FairWeatherSkyId = Shader.PropertyToID("_FairWeatherSky");
	private static readonly int FairWeatherToSunId = Shader.PropertyToID("_FairWeatherToSun");
	private static readonly int StructureAxisId = Shader.PropertyToID("_StructureAxis");
	private static readonly int StructureCentreId = Shader.PropertyToID("_StructureCentre");
	private static readonly int StructureToSunId = Shader.PropertyToID("_StructureToSun");

	public Buildings.Form form = Buildings.Form.GlassTower;
	public Buildings.Purpose purpose = Buildings.Purpose.Work;
	[Tooltip("Along its front (a round one: its diameter), metres")]
	public float length = 30;
	[Tooltip("Front to back, metres")]
	public float depth = 24;
	[Range(1, 40)] public int floors = 12;
	[Tooltip("Total height, for towers, needles and silos (0: from the floors)")]
	public float height;
	[Tooltip("How far a curved block bows, metres")]
	public float curve;
	[Tooltip("Houses in a terrace row")]
	[Range(1, 12)] public int units = 4;
	[Tooltip("Picks its tint, its crown, its window lights and the grammar's other choices")]
	public int seed = 1;
	[Tooltip("Turn the building (degrees)")]
	public float yaw;
	[Tooltip("Night: the windows lit as they would be after dark")]
	public bool night;
	[Tooltip("Show where the grammar asks for plants")]
	public bool showPlantings = true;
	public Material material;

	private GameObject _model;
	private Mesh _mesh;
	private readonly List<Vector3> _plantings = new();
	private bool _dirty = true;

	private void OnEnable() => _dirty = true;
	private void OnValidate() => _dirty = true;

	private void OnDisable()
	{
		if (_model)
		{
			DestroyImmediate(_model);
		}
		if (_mesh)
		{
			DestroyImmediate(_mesh);
		}
	}

	private void Update()
	{
		SetLighting();
		if (!_dirty)
		{
			return;
		}
		_dirty = false;
		Rebuild();
	}

	/// Stands the ring's start upright at the origin: ring space to this object's space
	private static Matrix4x4 Placing()
	{
		Vector3 up = GroundSpace.Ring.Up(0);
		Quaternion turn = Quaternion.FromToRotation(up, Vector3.up);
		return Matrix4x4.TRS(-(turn * GroundSpace.Ring.ToLocal(0, 0, 0)), turn, Vector3.one);
	}

	public void Rebuild()
	{
		if (!material)
		{
			return;
		}
		Buildings.Building building = new Buildings.Building
		{
			form = form,
			purpose = purpose,
			s = 0,
			a = 0,
			yaw = yaw,
			length = length,
			depth = depth,
			floors = floors,
			height = height > 0 ? height : floors * Buildings.FloorHeight + 6,
			curve = curve,
			units = units,
			seed = seed,
			ground = 0,
			plinth = 0,
			jetty = form == Buildings.Form.Boathouse ? 10 : 0,
		};

		MeshKit kit = new MeshKit(GroundSpace.Ring);
		TownGrammar grammar = new TownGrammar(kit);
		grammar.Build(building);
		if (_mesh)
		{
			DestroyImmediate(_mesh);
		}
		_mesh = kit.ToMesh("Workshop Building");
		_mesh.hideFlags = HideFlags.DontSave;

		if (!_model)
		{
			_model = new GameObject("Building") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
			_model.transform.SetParent(transform, false);
			_model.AddComponent<MeshFilter>();
			_model.AddComponent<MeshRenderer>();
		}

		Matrix4x4 placing = Placing();
		_model.transform.localPosition = placing.GetColumn(3);
		_model.transform.localRotation = placing.rotation;
		_model.GetComponent<MeshFilter>().sharedMesh = _mesh;
		_model.GetComponent<MeshRenderer>().sharedMaterial = material;

		_plantings.Clear();
		foreach (Vector4 p in grammar.Plantings)
		{
			_plantings.Add(placing.MultiplyPoint3x4(GroundSpace.Ring.ToLocal(p.x, p.y, p.z)) + Vector3.up * 0.5f * p.w);
		}
	}

	/// The structure shader lights windows where the ring's floor faces away from the sun: aim the "sun" to make it
	/// day or night here
	private void SetLighting()
	{
		Matrix4x4 placing = Placing();
		Vector3 centre = placing.MultiplyPoint3x4(Vector3.zero);
		Vector3 axis = placing.MultiplyVector(Vector3.up);
		Shader.SetGlobalVector(FairWeatherCentreId, transform.TransformPoint(centre));
		Shader.SetGlobalVector(FairWeatherAxisId, transform.TransformDirection(axis));
		Shader.SetGlobalVector(FairWeatherToSunId, night ? Vector3.down : Vector3.up);
		Shader.SetGlobalVector(FairWeatherBounceId, new Color(0.34f, 0.38f, 0.30f));
		Shader.SetGlobalVector(FairWeatherSkyId, new Color(0.62f, 0.66f, 0.74f));
		// The same for the world kit's buildings (HumbleAbode/Structure's kit windows): a planet far below the floor
		Shader.SetGlobalVector(StructureCentreId, new Vector4(0, -1e6f, 0, 1));
		Shader.SetGlobalVector(StructureAxisId, Vector4.zero);
		Shader.SetGlobalVector(StructureToSunId, night ? Vector3.down : Vector3.up);
	}

	private void OnDrawGizmos()
	{
		if (!showPlantings)
		{
			return;
		}
		Gizmos.color = new Color(0.3f, 0.8f, 0.3f);
		foreach (Vector3 p in _plantings)
		{
			Gizmos.DrawSphere(transform.TransformPoint(p), 0.6f);
		}
	}
}
