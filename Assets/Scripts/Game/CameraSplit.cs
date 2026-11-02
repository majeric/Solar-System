using UnityEngine;
using UnityEngine.Rendering.Universal;

/// The view split between two cameras, so shadows work. With one camera reaching from 10 cm to 12,000 km (the
/// solar system's far planets), the sun's shadows went wrong round the player: the deck by the ship went grey with a
/// lit wedge that swung with the sun, even with nothing in the scene casting a shadow (tested 2026-09-27: a far plane
/// of 100 or 1,000 km fixed it, 3,000 km broke it). So the main camera now draws only out to the split, with the
/// shadows and every image effect, and a far camera behind it, drawn first, draws everything beyond with no shadows.
/// The far camera leaves its depth for the main camera's planet effects (SceneDepth.cginc), so an atmosphere or ocean
/// on a distant planet still stops at its surface.
[DefaultExecutionOrder(-1000)]
public class CameraSplit : MonoBehaviour
{
	[Tooltip("Where the near camera hands over to the far one (m)")]
	public float splitDistance = 100_000;
	[Tooltip("How far the far camera starts short of the split, so nothing falls in a gap between them")]
	public float overlap = 0.1f;

	/// The whole view's far distance (the far camera's), for things placed at the edge of the view (the stars)
	public static float FarDistance { get; private set; }
	public static bool Active { get; private set; }

	private Camera _near;
	private Camera _far;
	private Material _depthMaterial;
	private RenderTexture _farDepth;
	private RenderTexture _farColour;
	private static readonly int CameraSplitId = Shader.PropertyToID("_CameraSplit");
	private static readonly int CameraSplitDistanceId = Shader.PropertyToID("_CameraSplitDistance");

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		Camera main = Camera.main;
		if (main && !main.GetComponent<CameraSplit>())
		{
			main.gameObject.AddComponent<CameraSplit>();
		}
	}

	/// The game's own split (a copy of the main camera, for a review render, brings its own far camera along)
	private static CameraSplit _primary;

	private void Awake()
	{
		_near = GetComponent<Camera>();
		ReachLayers.Apply(_near);
		// The planet effects read the camera's depth. With one camera it always came along with the sun's shadows; the
		// near camera looking out into space draws nothing with shadows, so without asking for it there would be no
		// depth of its own and the effects would read the far camera's instead
		_near.GetUniversalAdditionalCameraData().requiresDepthOption = CameraOverrideOption.On;
		_near.GetUniversalAdditionalCameraData().requiresColorOption = CameraOverrideOption.Off;
		// Bloom and FXAA (UrpLook), over the whole view: the far camera's picture is in this one by then
		_near.GetUniversalAdditionalCameraData().renderPostProcessing = true;
		_near.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.FastApproximateAntialiasing;
		Transform existing = transform.Find("Far Camera");
		if (existing)
		{
			// A copy of the split camera: adopt the far camera that came with it
			_far = existing.GetComponent<Camera>();
			ReachLayers.Apply(_far);
			Shader shaderCopy = Shader.Find("Hidden/FarEyeDepth");
			if (shaderCopy)
			{
				_depthMaterial = new Material(shaderCopy) { hideFlags = HideFlags.DontSave };
			}
			return;
		}

		_primary = this;
		FarDistance = _near.farClipPlane;
		if (FarDistance <= splitDistance * 1.5f)
		{
			return; // a small scene needs no split
		}
		// Out far enough for the companion star (BinaryStar, 20,000 km from the sun) from anywhere in the system
		if (FindFirstObjectByType<NBodySimulation>())
		{
			FarDistance = Mathf.Max(FarDistance, 4e7f);
		}

		Shader shader = Shader.Find("Hidden/FarEyeDepth");
		if (!shader)
		{
			return;
		}
		_depthMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };

		GameObject go = new GameObject("Far Camera");
		go.transform.SetParent(transform, false);
		_far = go.AddComponent<Camera>();
		_far.CopyFrom(_near);
		_far.nearClipPlane = splitDistance * (1 - overlap);
		_far.farClipPlane = FarDistance;
		_far.depth = _near.depth - 1;
		// The far camera draws into its own picture, no shadows (they are the near camera's); CameraSplitFeature draws
		// that picture in behind the near camera's and keeps its depth
		UniversalAdditionalCameraData farData = _far.GetUniversalAdditionalCameraData();
		farData.requiresDepthOption = CameraOverrideOption.On;
		farData.requiresColorOption = CameraOverrideOption.Off;
		farData.renderShadows = false;
		farData.renderPostProcessing = false;
		_far.allowMSAA = false;
		EnsureTargets();
		ReachLayers.Apply(_far);

		_near.farClipPlane = splitDistance;
		_near.clearFlags = CameraClearFlags.SolidColor;
		_near.backgroundColor = Color.black;
		Active = true;
		Shader.SetGlobalFloat(CameraSplitId, 1);
		// For glows drawn by both cameras (SunCorona.shader): the far camera leaves the overlap to the near one
		Shader.SetGlobalFloat(CameraSplitDistanceId, splitDistance);
	}

	private void OnDestroy()
	{
		if (_primary == this)
		{
			Active = false;
			Shader.SetGlobalFloat(CameraSplitId, 0);
			Shader.SetGlobalFloat(CameraSplitDistanceId, 0);
		}

		if (_farDepth)
		{
			_farDepth.Release();
		}
		if (_farColour)
		{
			_farColour.Release();
		}
		if (_depthMaterial)
		{
			Destroy(_depthMaterial);
		}
		if (_far)
		{
			Destroy(_far.gameObject);
		}
	}

	/// Renders the whole view, far camera then near, into a texture (for review renders from a copy of this camera)
	public void RenderInto(RenderTexture target)
	{
		if (_far)
		{
			Sync();
			EnsureTargets();
			_far.Render();
		}

		_near.targetTexture = target;
		_near.Render();
		_near.targetTexture = null;
	}

	private void LateUpdate()
	{
		if (_far)
		{
			Sync();
		}
	}

	/// The far camera sees exactly what the near one does, beyond it: same view, so their depths line up pixel for pixel
	private void Sync()
	{
		EnsureTargets();
		_far.fieldOfView = _near.fieldOfView;
		_far.aspect = _near.aspect;
		_far.cullingMask = _near.cullingMask;
		_far.allowHDR = _near.allowHDR;
		// Without MSAA the pipeline copies the depth buffer it has just drawn rather than drawing everything again
		_far.allowMSAA = false;
	}

	private void OnPreCull()
	{
		if (_far)
		{
			Sync();
		}
	}

	/// Whether this is this split's far camera
	public bool IsFar(Camera camera)
	{
		return camera == _far;
	}

	public RenderTexture FarColour => _far ? _farColour : null;
	public Material DepthMaterial => _depthMaterial;

	public RenderTexture FarEyeDepthTarget()
	{
		EnsureTargets();
		return _farDepth;
	}

	/// The far camera's picture and depth, the size of the near camera's view
	private void EnsureTargets()
	{
		int width = Mathf.Max(1, _near.pixelWidth), height = Mathf.Max(1, _near.pixelHeight);
		if (_farColour && _farColour.width == width && _farColour.height == height)
		{
			return;
		}
		if (_farColour)
		{
			_far.targetTexture = null;
			_farColour.Release();
			_farDepth.Release();
		}
		// With a depth buffer: the pipeline warns every frame about a camera's target without one, and the stack trace costs time
		_farColour = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR) { name = "Far Colour", hideFlags = HideFlags.DontSave };
		_farDepth = new RenderTexture(width, height, 0, RenderTextureFormat.RFloat) { name = "Far Eye Depth", hideFlags = HideFlags.DontSave };
		_far.targetTexture = _farColour;
	}
}
