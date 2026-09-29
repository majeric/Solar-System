// The scene's depth for the planet effects, with the camera split in two (CameraSplit): the near camera, whose image
// effects these are, sees only out to the split; the far camera behind it draws everything beyond and leaves its
// depth (eye depth, in metres) in _FarEyeDepth. Where the near camera saw nothing, the far camera's depth stands in,
// so an atmosphere or ocean on a distant planet still stops at its surface. Both cameras share their position,
// orientation and projection, so eye depths match. Without the split, it is the camera's own depth.
#ifndef SCENE_DEPTH_INCLUDED
#define SCENE_DEPTH_INCLUDED

sampler2D _CameraDepthTexture;
sampler2D _FarEyeDepth;
float _CameraSplit;   // 1 while the split is on

float SceneEyeDepth(float2 uv)
{
	float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
	// Nothing drawn by the near camera: its depth is still the cleared value. Tested on the raw depth, a couple of steps
	// of a 24-bit buffer from it, because as eye depth even an empty pixel read 95 km on a 100 km camera
	#if defined(UNITY_REVERSED_Z)
	bool empty = raw < 1.5e-7;
	#else
	bool empty = raw > 1 - 1.5e-7;
	#endif
	if (_CameraSplit > 0.5 && empty)
	{
		return tex2D(_FarEyeDepth, uv).r;
	}
	return LinearEyeDepth(raw);
}

#endif
