using UnityEngine;

/// Flying into a star: instead of the inside of a hollow shell, a glowing ocean of hot gas all round (SunInterior
/// shader). The view fades within a few kilometres into the gas's own glow, white-yellow deep down and orange near
/// the surface, with slow currents rolling past and shafts of brighter light falling from the surface. Runs as the
/// last image effect on the main camera, and only while the camera is inside a star: the sun, or the red dwarf Ember
/// (BinaryStar), which is cooler, so its gas glows orange deep down and deep red near the surface.
[RequireComponent(typeof(Camera))]
public class SunInterior : MonoBehaviour
{
	private static readonly int BrightnessId = Shader.PropertyToID("brightness");
	private static readonly int ChurnId = Shader.PropertyToID("churn");
	private static readonly int DeepColourId = Shader.PropertyToID("deepColour");
	private static readonly int SunCentreId = Shader.PropertyToID("sunCentre");
	private static readonly int SunRadiusId = Shader.PropertyToID("sunRadius");
	private static readonly int SurfaceColourId = Shader.PropertyToID("surfaceColour");
	private static readonly int VisibilityId = Shader.PropertyToID("visibility");

	[Tooltip("Metres of gas through which the view fades into the glow")]
	public float visibility = 3000;
	public Color deepColour = new(1f, 0.78f, 0.42f);
	public Color surfaceColour = new(1f, 0.55f, 0.18f);
	[Tooltip("HDR: how bright the glowing gas is (the bloom does the rest)")]
	public float brightness = 0.85f;
	[Tooltip("How fast the currents roll")]
	public float churn = 0.05f;
	[Header("Red dwarf (Ember)")]
	public Color dwarfDeepColour = new(1f, 0.45f, 0.2f);
	public Color dwarfSurfaceColour = new(0.85f, 0.16f, 0.06f);
	public float dwarfBrightness = 0.6f;

	private Material _material;
	private CelestialBody _sun;
	private CelestialBody _inside;   // the star the camera is in this frame, if any

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		Camera main = Camera.main;
		if (main && !main.GetComponent<SunInterior>() && FindFirstObjectByType<NBodySimulation>())
		{
			main.gameObject.AddComponent<SunInterior>();
		}
	}

	private void Start()
	{
		Shader shader = Shader.Find("Hidden/SunInterior");
		if (shader)
		{
			_material = new Material(shader) { hideFlags = HideFlags.DontSave };
		}
		foreach (CelestialBody body in GameWorld.Current.Bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body;
			}
		}
	}

	/// Whether the camera is inside a star (or just at its surface)
	public bool Inside => _inside;

	private void LateUpdate()
	{
		// Ember joins the simulation after this starts, so look through the bodies each frame (there are only a dozen)
		_inside = null;
		foreach (CelestialBody body in GameWorld.Current.Bodies)
		{
			if (body.bodyType != CelestialBody.BodyType.Sun && body.bodyType != CelestialBody.BodyType.Star)
			{
				continue;
			}
			if ((transform.position - body.Position).magnitude < body.radius * 1.01f)
			{
				_inside = body;
			}
		}
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		if (!_material || !_inside)
		{
			Graphics.Blit(source, destination);
			return;
		}

		bool dwarf = _inside != _sun;
		_material.SetVector(SunCentreId, _inside.Position);
		_material.SetFloat(SunRadiusId, _inside.radius);
		_material.SetFloat(VisibilityId, visibility);
		_material.SetColor(DeepColourId, dwarf ? dwarfDeepColour : deepColour);
		_material.SetColor(SurfaceColourId, dwarf ? dwarfSurfaceColour : surfaceColour);
		_material.SetFloat(BrightnessId, dwarf ? dwarfBrightness : brightness);
		_material.SetFloat(ChurnId, churn);
		Graphics.Blit(source, destination, _material);
	}

	private void OnDestroy()
	{
		if (_material)
		{
			Destroy(_material);
		}
	}
}
