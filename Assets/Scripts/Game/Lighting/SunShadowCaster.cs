using UnityEngine;

/// Aims the sun's directional light from the sun at the camera, so its light and shadows fall the right way where the
/// camera is. Every camera gets its own aim just before it renders (Camera.onPreCull): a review render's camera at
/// another planet or a station used to be lit as if the sun shone towards the main camera, 27 degrees off and dark in
/// its own shadow (2026-10-08). Between renders it follows the main camera, for anything reading the light's direction.
///
/// It also tells the planet shaders where the shadows are being drawn and how wide the sun looks from there
/// (FarSunShadow.cginc), so a body too far off for its shadow's dark core to reach the camera casts none: the point-sun
/// shadow map put the elevator's base in a hard, black eclipse under Fiery Twin, 500 km away (2026-10-29).
public class SunShadowCaster : MonoBehaviour
{
	private static readonly int SunShadowFocusId = Shader.PropertyToID("_SunShadowFocus");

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
	}
}
