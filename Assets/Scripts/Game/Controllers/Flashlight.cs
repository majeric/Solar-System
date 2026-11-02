using UnityEngine;

/// Head-mounted flashlight for the player, toggled with T. The light is created at runtime on the player's
/// camera so it follows where the player looks. It switches off while piloting (the player object is
/// disabled then) and comes back on when the player gets out, if it was on before.
[RequireComponent(typeof(PlayerController))]
public class Flashlight : MonoBehaviour
{
	public KeyCode toggleKey = KeyCode.T;
	public bool startOn;

	[Header("Light")] public Color colour = new(1f, 0.95f, 0.85f);
	public float intensity = 2.5f;
	public float range = 80;
	[Range(1, 179)] public float spotAngle = 55;
	[Range(0, 179)] public float innerSpotAngle = 25;
	public LightShadows shadows = LightShadows.Soft;
	[Tooltip("Brightness in full daylight, as a share of the night's: the lamp plus the sun clipped sunlit ground to flat yellow")]
	[Range(0, 1)] public float dayShare = 0.08f;
	[Tooltip("Seconds for the lamp to change between day and night")]
	public float blendTime = 2.5f;

	private Light _light;
	private bool _on;
	private float _day;
	private float _dayVelocity;

	/// Shining now (on, and the astronaut up and about): for the crew to see (CrewSync)
	public bool Shining => _on && isActiveAndEnabled;

	/// The light itself, as made (for a crewmate's copy)
	public Light Lamp => _light;

	private void Awake()
	{
		_on = startOn;
	}

	private void Start()
	{
		Camera cam = GetComponent<PlayerController>().Camera;
		GameObject holder = new GameObject("Flashlight");
		holder.transform.SetParent(cam.transform, false);
		// Slightly below and to the side of the eyes, like a helmet lamp, so shadows are visible. Ahead of the camera's near
		// plane: Forward+ works out a cone cut by that plane by a shorter route, which may be what cut the lit ground into steps
		holder.transform.localPosition = new Vector3(0.15f, -0.1f, 0.2f);

		_light = holder.AddComponent<Light>();
		_light.type = LightType.Spot;
		_light.color = colour;
		_light.intensity = intensity;
		_light.range = range;
		_light.spotAngle = spotAngle;
		_light.innerSpotAngle = innerSpotAngle;
		_light.shadows = shadows;
		_light.renderMode = LightRenderMode.ForcePixel;
		_light.enabled = _on;
	}

	private void Update()
	{
		if (Input.GetKeyDown(toggleKey) && Time.timeScale > 0)
		{
			_on = !_on;
		}

		if (_light)
		{
			_day = Mathf.SmoothDamp(_day, Daylight.At(_light.transform.position), ref _dayVelocity, blendTime);
			_light.intensity = intensity * Mathf.Lerp(1, dayShare, _day);
			_light.enabled = _on;
		}
	}

	private void OnDisable()
	{
		// The camera (and the light with it) moves to the ship while piloting, so don't light the cockpit
		if (_light)
		{
			_light.enabled = false;
		}
	}
}
