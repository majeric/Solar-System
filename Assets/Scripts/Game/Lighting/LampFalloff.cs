using System.Collections.Generic;
using UnityEngine;

/// Every lamp in the game was tuned for the built-in pipeline's falloff, 1 / (1 + 25 (d / range)^2). The Universal
/// pipeline's is the inverse square of the distance, so those lamps light next to nothing. Past about a fifth of its range
/// the old curve is very nearly (range^2 / 25) / d^2, so a lamp brought up by range^2 / 25 lights its surroundings as it
/// did. UrpLit puts every distance right whatever the factor, but materials on URP's own Lit shader only have this, and
/// were blown out close to a long-range lamp (the flashlight, 80 m), so the factor stops at BrightenedRange's: on those
/// materials a longer lamp is a little dim far off instead. Lamps are made in a dozen places and saved in prefabs, and some
/// scripts set their intensity every frame, so this one class does it for all of them, through the light's colour (gamma
/// lighting: colour and intensity are simply multiplied). A lamp is put right within Every seconds of being made.
public class LampFalloff : MonoBehaviour
{
	private const float Every = 0.5f;
	private const float OldCurve = 25;
	/// The longest range the factor is worked out for (m). UrpLit's LAMP_BRIGHTENED_RANGE must match
	private const float BrightenedRange = 20;

	private struct Seen
	{
		public Color Authored, Written;
		public float Range;
	}

	private static Dictionary<Light, Seen> _seen = new Dictionary<Light, Seen>();
	private Dictionary<Light, Seen> _spare = new Dictionary<Light, Seen>();
	private float _next;
	/// Whether the lamps there from the start have been counted: only ones made later fade in when first seen
	private bool _counted;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_seen = new Dictionary<Light, Seen>();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		GameObject go = new GameObject("Lamp Falloff");
		DontDestroyOnLoad(go);
		go.AddComponent<LampFalloff>();
	}

	/// The colour a lamp was given, for anyone copying one lamp's settings to another
	public static Color Authored(Light light)
	{
		return _seen.TryGetValue(light, out Seen seen) ? seen.Authored : light.color;
	}

	private void Update()
	{
		LampFade.Step(Time.deltaTime);
		if (Time.unscaledTime < _next)
		{
			return;
		}
		_next = Time.unscaledTime + Every;

		_spare.Clear();
		foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (light.type != LightType.Point && light.type != LightType.Spot)
			{
				continue;
			}
			if (!_seen.TryGetValue(light, out Seen seen))
			{
				seen = new Seen { Authored = light.color, Written = light.color, Range = -1 };
				// A lamp made already lit, after the scene's own were first counted: brought up from nothing (LampFade)
				if (_counted)
				{
					LampFade.Begin(light);
				}
			}
			if (light.color != seen.Written)
			{
				seen.Authored = light.color;
				seen.Range = -1;
			}
			if (light.range != seen.Range)
			{
				seen.Range = light.range;
				float range = Mathf.Min(seen.Range, BrightenedRange);
				seen.Written = seen.Authored * (range * range / OldCurve);
				light.color = seen.Written;
			}
			_spare[light] = seen;
		}
		(_seen, _spare) = (_spare, _seen);
		_counted = true;
	}
}
