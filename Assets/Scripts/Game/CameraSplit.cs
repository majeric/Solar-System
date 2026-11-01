using UnityEngine;
using UnityEngine.Rendering;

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

	/// The far camera reads the depth buffer it has just drawn instead of drawing everything again for a depth texture.
	/// Only this camera can: the near camera's depth pass is what Unity builds the sun's cascaded shadows on, so it runs
	/// whether we ask for it or not. A depth buffer with MSAA can't be read, so the far camera goes without; FXAA still
	/// smooths its edges. Switch for comparing (false: the depth texture and MSAA, as before)
	public static bool FarDepthFromBuffer = true;

	private Camera _near;
	private Camera _far;
	private Material _depthMaterial;
	private RenderTexture _farDepth;
	private static readonly int FarEyeDepthId = Shader.PropertyToID("_FarEyeDepth");
	private static readonly int FarRawDepthId = Shader.PropertyToID("_FarRawDepth");
	private static readonly int CameraDepthTextureId = Shader.PropertyToID("_CameraDepthTexture");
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
		_near.depthTextureMode |= DepthTextureMode.Depth;
		Transform existing = transform.Find("Far Camera");
		if (existing)
		{
			// A copy of the split camera: adopt the far camera that came with it
			_far = existing.GetComponent<Camera>();
			ReachLayers.Apply(_far);
			_far.GetComponent<FarPass>().split = this;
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
		ReachLayers.Apply(_far);
		go.AddComponent<FarPass>().split = this;

		_near.farClipPlane = splitDistance;
		_near.clearFlags = CameraClearFlags.Depth;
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
			_far.targetTexture = target;
			_far.Render();
			_far.targetTexture = null;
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
		_far.fieldOfView = _near.fieldOfView;
		_far.aspect = _near.aspect;
		_far.rect = _near.rect;
		_far.cullingMask = _near.cullingMask;
		_far.allowHDR = _near.allowHDR;
		_far.allowMSAA = !FarDepthFromBuffer && _near.allowMSAA;
		_far.depthTextureMode = FarDepthFromBuffer ? DepthTextureMode.None : DepthTextureMode.Depth;
	}

	private void OnPreCull()
	{
		if (_far)
		{
			Sync();
		}
	}

	/// The far camera's own work: no shadows (they are the near camera's), and its depth kept for the near camera
	private class FarPass : MonoBehaviour
	{
		public CameraSplit split;
		private float _shadowDistance;

		private void OnPreCull()
		{
			_shadowDistance = QualitySettings.shadowDistance;
			QualitySettings.shadowDistance = 0;
		}

		private void OnPostRender()
		{
			QualitySettings.shadowDistance = _shadowDistance;
		}

		private void OnRenderImage(RenderTexture source, RenderTexture destination)
		{
			CameraSplit s = split;
			if (!s._farDepth || s._farDepth.width != source.width || s._farDepth.height != source.height)
			{
				if (s._farDepth)
				{
					s._farDepth.Release();
				}
				s._farDepth = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.RFloat)
					{ name = "Far Eye Depth", hideFlags = HideFlags.DontSave };
			}

			if (FarDepthFromBuffer)
			{
				s._depthMaterial.SetTexture(FarRawDepthId, source, RenderTextureSubElement.Depth);
			}
			else
			{
				s._depthMaterial.SetTexture(FarRawDepthId, Shader.GetGlobalTexture(CameraDepthTextureId));
			}
			Graphics.Blit(source, s._farDepth, s._depthMaterial);
			Shader.SetGlobalTexture(FarEyeDepthId, s._farDepth);
			Graphics.Blit(source, destination);
		}
	}
}
