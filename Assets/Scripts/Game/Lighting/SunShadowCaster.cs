using UnityEngine;

/// Aims the sun's directional light from the sun at the camera, so its light and shadows fall the right way where the
/// camera is. Every camera gets its own aim just before it renders (Camera.onPreCull): a review render's camera at
/// another planet or a station used to be lit as if the sun shone towards the main camera, 27 degrees off and dark in
/// its own shadow (2026-10-08). Between renders it follows the main camera, for anything reading the light's direction.
///
/// It also tells the planet shaders where the shadows are being drawn and how wide the sun looks from there
/// (FarSunShadow.cginc), so a body too far off for its shadow's dark core to reach the camera casts none: the point-sun
/// shadow map put the elevator's base in a hard, black eclipse under Fiery Twin, 500 km away (2026-10-29).
///
/// And it tells the glass how much of the sun a body hides from the camera: transparent surfaces get no shadow maps and
/// the point sun has none, so the sun's highlight showed in a train's window after sunset (Majeric, 2026-10-31).
public class SunShadowCaster : MonoBehaviour
{
	private static readonly int SunShadowFocusId = Shader.PropertyToID("_SunShadowFocus");
	private static readonly int SunHiddenId = Shader.PropertyToID("_SunHidden");

	/// Where the line to the sun starts to go behind a body, and where it's fully hidden, as its nearest pass over the
	/// body's centre in radii: seen from the ground, that's from the horizon to about 6 degrees below it
	private const float HidingFrom = 1, HiddenBy = 0.995f;

	private CelestialBody _sun;

	private void OnEnable()
	{
		Camera.onPreCull += Aim;
	}

	private void OnDisable()
	{
		Camera.onPreCull -= Aim;
	}

	private void LateUpdate()
	{
		Camera main = Camera.main;
		if (main)
		{
			transform.LookAt(main.transform.position);
		}
	}

	private void Aim(Camera cam)
	{
		if (cam && cam.cameraType != CameraType.Preview)
		{
			transform.LookAt(cam.transform.position);
			SetFocus(cam.transform.position);
		}
	}

	/// The camera's position, and in w the sun's angular diameter from there (radians): a body's shadow has a dark core
	/// about its diameter over that long, and FarSunShadow.cginc folds a body further away than that out of the shadow map
	private void SetFocus(Vector3 position)
	{
		if (!_sun)
		{
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					_sun = body;
				}
			}
		}

		float distance = Vector3.Distance(position, transform.position);
		float sunRadius = _sun ? _sun.radius : 0;
		float angle = distance > sunRadius && sunRadius > 0 ? 2 * Mathf.Asin(sunRadius / distance) : 0;
		Shader.SetGlobalVector(SunShadowFocusId, new Vector4(position.x, position.y, position.z, angle));
		Shader.SetGlobalFloat(SunHiddenId, SunHidden(position));
	}

	/// How much of the sun the bodies hide from a point: 0 in sight, 1 behind one
	private float SunHidden(Vector3 position)
	{
		CelestialBody[] bodies = GameWorld.CurrentOrScene.Bodies;
		if (bodies == null)
		{
			return 0;
		}
		Vector3 toSun = transform.position - position;
		float distance = toSun.magnitude;
		toSun /= distance;
		float hidden = 0;
		foreach (CelestialBody body in bodies)
		{
			if (!body || body == _sun || body.radius <= 0)
			{
				continue;
			}
			Vector3 toBody = body.Position - position;
			float along = Vector3.Dot(toBody, toSun);
			if (along <= 0 || along >= distance)
			{
				continue;
			}
			float pass = Mathf.Sqrt(Mathf.Max(0, toBody.sqrMagnitude - along * along)) / body.radius;
			hidden = Mathf.Max(hidden, Mathf.InverseLerp(HidingFrom, HiddenBy, pass));
		}
		return hidden;
	}
}
