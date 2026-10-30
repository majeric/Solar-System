using UnityEngine;
using UnityEngine.Rendering;

/// Camera.onPreCull for the Universal pipeline, which never raises it: the same moment, each camera about to cull
public static class CameraEvents
{
	public static event Camera.CameraCallback PreCull;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Hook()
	{
		RenderPipelineManager.beginCameraRendering -= Forward;
		RenderPipelineManager.beginCameraRendering += Forward;
	}

	private static void Forward(ScriptableRenderContext context, Camera camera)
	{
		PreCull?.Invoke(camera);
	}
}
