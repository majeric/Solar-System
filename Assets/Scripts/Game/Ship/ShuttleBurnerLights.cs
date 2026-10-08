using UnityEngine;

/// The shuttle's afterburner glow: a real light in each engine's exhaust, lit while the afterburner burns
/// (Ship.Afterburning) and fading in and out over a fraction of a second. Only real light: the burn lights what's
/// behind the shuttle and nothing pretends to glow.
public class ShuttleBurnerLights : MonoBehaviour
{
	[Tooltip("The lights in the exhausts")]
	public Light[] lights;
	[Tooltip("Their intensity at full burn")]
	public float intensity = 3;
	[Tooltip("How long they take to come up or die away (s)")]
	public float fade = 0.15f;

	private Ship _ship;
	private float _level;

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
		Apply();
	}

	private void Update()
	{
		float target = _ship && _ship.Afterburning ? 1 : 0;
		if (Mathf.Approximately(_level, target))
		{
			return;
		}
		_level = Mathf.MoveTowards(_level, target, Time.deltaTime / fade);
		Apply();
	}

	private void Apply()
	{
		foreach (Light light in lights)
		{
			if (!light)
			{
				continue;
			}
			light.enabled = _level > 0.01f;
			light.intensity = intensity * _level;
		}
	}
}
