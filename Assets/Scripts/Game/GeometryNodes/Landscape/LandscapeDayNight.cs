using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The landscape test scene's time of day: turns the sun through the sky (rising in the east, south at noon), dims
	/// it and the sky's ambient as it sets, and at night lights the windows (LandscapeStructure.shader's
	/// _LandscapeNight) and switches the lamps' real lights on (they're off by day). Only real lights at night: the
	/// lamps and the lit windows' glow; no fill.
	[ExecuteAlways]
	public class LandscapeDayNight : MonoBehaviour
	{
		[Tooltip("Hour of the day: 6 sunrise, 12 noon, 18 sunset, 0 midnight")]
		[Range(0, 24)] public float hour = 15;

		[Tooltip("Hours per real second while playing (0 holds the hour)")]
		public float hoursPerSecond;

		[Tooltip("The sun's highest angle above the horizon at noon (degrees)")]
		[Range(10, 90)] public float noonElevation = 58;

		[Tooltip("The sun's light at full day")]
		public float dayIntensity = 1.1f;

		[Tooltip("Where the lamps are: the generated landscape (every Light under it but the sun is a lamp)")]
		public Transform lamps;

		private Light _sun;
		private float _lastNight = -1;
		private static readonly int Night = Shader.PropertyToID("_LandscapeNight");
		private Color _skyDay, _equatorDay, _groundDay;
		private bool _haveDay;

		private void OnEnable()
		{
			_sun = GetComponent<Light>();
			if (!_haveDay)
			{
				_skyDay = RenderSettings.ambientSkyColor;
				_equatorDay = RenderSettings.ambientEquatorColor;
				_groundDay = RenderSettings.ambientGroundColor;
				_haveDay = true;
			}

			_lastNight = -1;
			Apply();
		}

		private void OnDisable()
		{
			Shader.SetGlobalFloat(Night, 0);
		}

		private void Update()
		{
			if (Application.isPlaying && hoursPerSecond != 0)
			{
				hour = Mathf.Repeat(hour + hoursPerSecond * Time.deltaTime, 24);
			}
			Apply();
		}

		private void OnValidate() => Apply();

		/// The sun's place and light, the sky's, and the night's lights for the hour
		private void Apply()
		{
			// The sun's path: up in the east at 6, south (towards -z) at noon, down in the west at 18; the light shines
			// the other way (west in the morning, north at noon, east in the evening)
			float day = (hour - 6) / 12 * Mathf.PI;
			float elevation = Mathf.Sin(day) * noonElevation;
			transform.rotation = Quaternion.Euler(elevation, (hour - 12) * 15, 0);
			float up = Mathf.Clamp01((elevation + 4) / 12);
			if (_sun)
			{
				_sun.intensity = dayIntensity * up;
				_sun.color = Color.Lerp(new Color(1f, 0.62f, 0.38f), new Color(1f, 0.96f, 0.88f), Mathf.Clamp01(elevation / 25));
				_sun.enabled = up > 0;
			}

			float night = 1 - Mathf.Clamp01((elevation + 6) / 10);
			if (_haveDay)
			{
				float dim = Mathf.Lerp(1, 0.08f, night);
				RenderSettings.ambientSkyColor = _skyDay * dim;
				RenderSettings.ambientEquatorColor = _equatorDay * dim;
				RenderSettings.ambientGroundColor = _groundDay * dim;
			}

			Shader.SetGlobalFloat(Night, night);
			if (Mathf.Abs(night - _lastNight) < 1e-3f)
			{
				return;
			}
			_lastNight = night;
			if (!lamps)
			{
				return;
			}
			foreach (Light lamp in lamps.GetComponentsInChildren<Light>(true))
			{
				if (lamp != _sun)
				{
					lamp.enabled = night > 0.5f;
				}
			}
		}
	}
}
