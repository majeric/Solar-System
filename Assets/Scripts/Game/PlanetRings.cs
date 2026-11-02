using UnityEngine;

/// A flat ring system around a planet (e.g. Saturn). The ring mesh is generated at runtime and in the editor and
/// never saved with the scene; its size is given in planet radii, so it follows the body's radius.
[ExecuteInEditMode]
[RequireComponent(typeof(CelestialBody))]
public class PlanetRings : MonoBehaviour
{
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int PlanetCentreId = Shader.PropertyToID("planetCentre");
	private static readonly int PlanetRadiusId = Shader.PropertyToID("planetRadius");

	public Material ringMaterial;
	[Tooltip("Inner and outer edge of the rings, in planet radii")]
	public Vector2 radiusMinMax = new(1.25f, 2.3f);
	[Tooltip("Tilt of the ring plane relative to the orbital plane, in degrees")]
	public float tilt = 27;
	[Range(32, 512)] public int segments = 256;

	private CelestialBody body;
	private GameObject ring;
	private Material runtimeMaterial;
	private Light sun;

	private void OnEnable()
	{
		body = GetComponent<CelestialBody>();
		CameraEvents.PreCull -= UpdateRing;
		CameraEvents.PreCull += UpdateRing;
	}

	private void OnDisable()
	{
		CameraEvents.PreCull -= UpdateRing;
		if (ring)
		{
			DestroyImmediate(ring);
		}

		if (runtimeMaterial)
		{
			DestroyImmediate(runtimeMaterial);
		}
	}

	private void OnValidate()
	{
		if (ring)
		{
			ring.GetComponent<MeshFilter>().sharedMesh = BuildMesh();
		}
	}

	private void UpdateRing(Camera cam)
	{
		if (!ringMaterial)
		{
			return;
		}

		if (!ring)
		{
			ring = new GameObject("Rings") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
			ring.transform.SetParent(transform, false);
			ring.AddComponent<MeshFilter>().sharedMesh = BuildMesh();
			MeshRenderer renderer = ring.AddComponent<MeshRenderer>();
			runtimeMaterial = new Material(ringMaterial) { hideFlags = HideFlags.DontSave };
			renderer.sharedMaterial = runtimeMaterial;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		ring.transform.localRotation = Quaternion.Euler(tilt, 0, 0);
		ring.transform.localScale = Vector3.one * body.radius;

		if (sun == null)
		{
			sun = FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		}

		Vector3 dirToSun = sun ? (sun.transform.position - transform.position).normalized : Vector3.up;
		runtimeMaterial.SetVector(PlanetCentreId, transform.position);
		runtimeMaterial.SetFloat(PlanetRadiusId, body.radius);
		runtimeMaterial.SetVector(DirToSunId, dirToSun);
	}

	// Flat annulus in the local XZ plane, in planet radii; uv.x runs from the inner (0) to the outer (1) edge
	private Mesh BuildMesh()
	{
		Mesh mesh = new Mesh { name = "Rings" };
		Vector3[] verts = new Vector3[(segments + 1) * 2];
		Vector3[] normals = new Vector3[verts.Length];
		Vector2[] uvs = new Vector2[verts.Length];
		int[] tris = new int[segments * 6];
		for (int i = 0; i <= segments; i++)
		{
			float angle = i / (float)segments * Mathf.PI * 2;
			Vector3 dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			verts[i * 2] = dir * radiusMinMax.x;
			verts[i * 2 + 1] = dir * radiusMinMax.y;
			normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
			uvs[i * 2] = new Vector2(0, i / (float)segments);
			uvs[i * 2 + 1] = new Vector2(1, i / (float)segments);
			if (i < segments)
			{
				int t = i * 6;
				int v = i * 2;
				tris[t] = v;
				tris[t + 1] = v + 1;
				tris[t + 2] = v + 2;
				tris[t + 3] = v + 1;
				tris[t + 4] = v + 3;
				tris[t + 5] = v + 2;
			}
		}

		mesh.vertices = verts;
		mesh.normals = normals;
		mesh.uv = uvs;
		mesh.triangles = tris;
		mesh.RecalculateBounds();
		return mesh;
	}
}
