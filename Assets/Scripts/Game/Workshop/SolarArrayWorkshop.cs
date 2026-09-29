using FairWeather;
using UnityEngine;

/// A builder scene for Fair Weather's solar array, like the Building Workshop: the flower head, its boom and the
/// despun elbow, rebuilt the moment a setting changes in the Inspector, under a sun, without loading the solar system.
/// The shape numbers are the array's own (copy them onto Fair Weather's SolarArray once they look right). The head
/// faces the sun, as it does on the station. Make the scene with Tools > Fair Weather > Solar Array Workshop.
[ExecuteAlways]
public class SolarArrayWorkshop : MonoBehaviour
{
	public float mastRadius = 9;
	[Tooltip("From the elbow out to the back of the flower head")]
	public float boomLength = 360;
	[Range(3, 64)] public int petals = 24;
	public float innerRadius = 70;
	public float outerRadius = 720;
	[Tooltip("How far the petal tips curl forward, towards the sun")]
	public float cup = 70;
	[Tooltip("The sun's light, which the head turns to face")]
	public Light sun;
	public Material panel;
	public Material frame;

	private Transform _elbow, _head;
	private Mesh _elbowMesh, _headMesh;
	private bool _dirty = true;

	private void OnValidate() => _dirty = true;

	private void OnEnable() => _dirty = true;

	private void OnDisable() => Clear();

	private void Update()
	{
		if (_dirty) Rebuild();
		if (!_head) return;
		// The head looks at the sun: against the light's direction
		var toSun = sun ? -sun.transform.forward : Vector3.forward;
		_elbow.SetPositionAndRotation(transform.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(toSun, Vector3.up).normalized, Vector3.up));
		_head.SetPositionAndRotation(transform.position + toSun * boomLength, Quaternion.LookRotation(toSun, Vector3.up));
	}

	private void Rebuild()
	{
		_dirty = false;
		Clear();
		_elbowMesh = SolarArray.BuildElbow(mastRadius);
		_headMesh = SolarArray.BuildHead(boomLength, petals, innerRadius, Mathf.Max(innerRadius + 10, outerRadius), cup);
		_elbow = Part("Elbow", _elbowMesh);
		_head = Part("Flower Head", _headMesh);
	}

	private Transform Part(string name, Mesh mesh)
	{
		var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = HideFlags.DontSave };
		go.transform.SetParent(transform, false);
		go.GetComponent<MeshFilter>().sharedMesh = mesh;
		go.GetComponent<MeshRenderer>().sharedMaterials = new[] { frame, panel };
		return go.transform;
	}

	private void Clear()
	{
		foreach (var t in new[] { _elbow, _head })
		{
			if (t) DestroyImmediate(t.gameObject);
		}

		foreach (var m in new[] { _elbowMesh, _headMesh })
		{
			if (m) DestroyImmediate(m);
		}

		_elbow = _head = null;
	}
}
