using UnityEngine;

[ExecuteInEditMode]
public class BodyPlaceholder : MonoBehaviour
{
	public int terrainResolution = 50;
	public Material material;
	public bool useBodySettings;
	public CelestialBodySettings bodySettings;
	public bool generateCollider;
	private Mesh mesh;

	// OnValidate is the editor's alone, so a build starts true or it never makes the sphere (the sun's surface among them)
	private bool settingsChanged = true;

	private void Update()
	{
		if (settingsChanged)
		{
			settingsChanged = false;
			if (mesh == null)
			{
				// Rebuilt whenever the scene loads, so never write it into the scene file
				mesh = new Mesh { hideFlags = HideFlags.DontSave };
			}
			else
			{
				mesh.Clear();
			}

			SphereMesh s = new SphereMesh(terrainResolution);
			mesh.vertices = s.Vertices;
			mesh.triangles = s.Triangles;
			mesh.RecalculateBounds();
			mesh.RecalculateNormals();

			GameObject g = GetOrCreateMeshObject("Mesh", mesh, material);
			if (generateCollider)
			{
				if (!g.GetComponent<MeshCollider>())
				{
					g.AddComponent<MeshCollider>();
				}

				g.GetComponent<MeshCollider>().sharedMesh = mesh;
			}
		}
	}

	private GameObject GetOrCreateMeshObject(string name, Mesh mesh, Material material)
	{
		// Find/create object
		Transform child = transform.Find(name);
		if (!child)
		{
			child = new GameObject(name).transform;
			child.parent = transform;
			child.localPosition = Vector3.zero;
			child.localRotation = Quaternion.identity;
			child.localScale = Vector3.one;
			child.gameObject.layer = gameObject.layer;
		}

		// Add mesh components
		MeshFilter filter;
		if (!child.TryGetComponent(out filter))
		{
			filter = child.gameObject.AddComponent<MeshFilter>();
		}

		filter.sharedMesh = mesh;

		MeshRenderer renderer;
		if (!child.TryGetComponent(out renderer))
		{
			renderer = child.gameObject.AddComponent<MeshRenderer>();
		}

		renderer.sharedMaterial = material;

		return child.gameObject;
	}

	private void OnValidate()
	{
		settingsChanged = true;
	}

	// The mesh is marked DontSave, so Unity never frees it by itself
	private void OnDestroy()
	{
		if (mesh != null)
		{
			if (Application.isPlaying)
			{
				Destroy(mesh);
			}
			else
			{
				DestroyImmediate(mesh);
			}
		}
	}
}
