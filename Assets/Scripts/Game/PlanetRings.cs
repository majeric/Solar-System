using UnityEngine;

/// A flat ring system around a planet (e.g. Saturn). The ring mesh is generated at runtime and in the editor and
/// never saved with the scene; its size is given in planet radii, so it follows the body's radius.
[ExecuteInEditMode]
[RequireComponent(typeof(CelestialBody))]
public class PlanetRings : MonoBehaviour
{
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
		Camera.onPreCull -= UpdateRing;
		Camera.onPreCull += UpdateRing;
	}

	private void OnDisable()
	{
		Camera.onPreCull -= UpdateRing;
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
			var renderer = ring.AddComponent<MeshRenderer>();
			runtimeMaterial = new Material(ringMaterial) { hideFlags = HideFlags.DontSave };
			renderer.sharedMaterial = runtimeMaterial;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		ring.transform.localRotation = Quaternion.Euler(tilt, 0, 0);
		ring.transform.localScale = Vector3.one * body.radius;

		if (sun == null)
		{
			sun = FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		var dirToSun = sun ? (sun.transform.position - transform.position).normalized : Vector3.up;
		runtimeMaterial.SetVector("planetCentre", transform.position);
		runtimeMaterial.SetFloat("planetRadius", body.radius);
		runtimeMaterial.SetVector("dirToSun", dirToSun);
	}

	// Flat annulus in the local XZ plane, in planet radii; uv.x runs from the inner (0) to the outer (1) edge
	private Mesh BuildMesh()
	{
		var mesh = new Mesh { name = "Rings" };
		var verts = new Vector3[(segments + 1) * 2];
		var normals = new Vector3[verts.Length];
		var uvs = new Vector2[verts.Length];
		var tris = new int[segments * 6];
		for (var i = 0; i <= segments; i++)
		{
			var angle = i / (float)segments * Mathf.PI * 2;
			var dir = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			verts[i * 2] = dir * radiusMinMax.x;
			verts[i * 2 + 1] = dir * radiusMinMax.y;
			normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
			uvs[i * 2] = new Vector2(0, i / (float)segments);
			uvs[i * 2 + 1] = new Vector2(1, i / (float)segments);
			if (i < segments)
			{
				var t = i * 6;
				var v = i * 2;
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
