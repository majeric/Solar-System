using UnityEngine;

/// Aims the sun's directional light from the sun at the camera, so its light and shadows fall the right way where the
/// camera is. Every camera gets its own aim just before it renders (Camera.onPreCull): a review render's camera at
/// another planet or a station used to be lit as if the sun shone towards the main camera, 27 degrees off and dark in
/// its own shadow (2026-10-08). Between renders it follows the main camera, for anything reading the light's direction.
public class SunShadowCaster : MonoBehaviour
{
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
		}
	}
}
