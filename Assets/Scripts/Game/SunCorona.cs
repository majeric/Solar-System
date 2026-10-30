using UnityEngine;

/// Draws the sun's corona: a quad centred on the sun that always faces the camera, sized in sun radii.
/// The quad is created at runtime (and in the editor) and never saved with the scene.
[ExecuteInEditMode]
[RequireComponent(typeof(CelestialBody))]
public class SunCorona : MonoBehaviour
{
	private static readonly int ExtentId = Shader.PropertyToID("_Extent");

	public Material coronaMaterial;
	[Tooltip("Must match the material's Extent: how far the corona reaches, in sun radii")]
	public float extent = 3.2f;

	private CelestialBody body;
	private GameObject quad;

	private void OnEnable()
	{
		body = GetComponent<CelestialBody>();
		CameraEvents.PreCull -= FaceCamera;
		CameraEvents.PreCull += FaceCamera;
	}

	private void OnDisable()
	{
		CameraEvents.PreCull -= FaceCamera;
		if (quad)
		{
			DestroyImmediate(quad);
		}
	}

	private void EnsureQuad()
	{
		if (quad || !coronaMaterial)
		{
			return;
		}

		quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
		quad.name = "Corona";
		quad.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
		DestroyImmediate(quad.GetComponent<Collider>());
		quad.transform.SetParent(transform, false);
		MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
		renderer.sharedMaterial = coronaMaterial;
		renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		renderer.receiveShadows = false;
	}

	// Turn the quad to face whichever camera is about to render (game or scene view)
	private void FaceCamera(Camera cam)
	{
		EnsureQuad();
		if (!quad)
		{
			return;
		}

		Vector3 toCamera = cam.transform.position - transform.position;
		quad.transform.rotation = Quaternion.LookRotation(-toCamera, cam.transform.up);
		quad.transform.position = transform.position;
		float size = body.radius * extent * 2;
		quad.transform.localScale = Vector3.one * size / Mathf.Max(1e-5f, transform.lossyScale.x);
		coronaMaterial.SetFloat(ExtentId, extent);
	}
}
