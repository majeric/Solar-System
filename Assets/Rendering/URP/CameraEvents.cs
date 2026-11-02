using UnityEngine;
using UnityEngine.Rendering;

/// Camera.onPreCull and onPostRender for the Universal pipeline, which never raises them: the same moments, each camera
/// about to cull and each camera done
public static class CameraEvents
{
	public static event Camera.CameraCallback PreCull;
	public static event Camera.CameraCallback PostRender;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Hook()
	{
		RenderPipelineManager.beginCameraRendering -= Forward;
		RenderPipelineManager.beginCameraRendering += Forward;
		RenderPipelineManager.endCameraRendering -= Done;
		RenderPipelineManager.endCameraRendering += Done;
	}

	private static void Forward(ScriptableRenderContext context, Camera camera)
	{
		PreCull?.Invoke(camera);
	}

	private static void Done(ScriptableRenderContext context, Camera camera)
	{
		PostRender?.Invoke(camera);
	}
}
