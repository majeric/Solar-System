using System.Collections.Generic;
using UnityEngine;

/// The main camera's list of effects. CameraSplitFeature draws them; only PlanetEffects is left, as the pipeline does
/// bloom and FXAA
public class CustomPostProcessing : MonoBehaviour
{
	public PostProcessingEffect[] effects;

	public event System.Action<RenderTexture> onPostProcessingComplete;
	public event System.Action<RenderTexture> onPostProcessingBegin;

	/// The finished picture's moment (CameraSplitFeature)
	public void RaiseComplete(RenderTexture screen) => onPostProcessingComplete?.Invoke(screen);

	// Helper function for blitting a list of materials
	public static void RenderMaterials(RenderTexture source, RenderTexture destination, List<Material> materials)
	{
		List<RenderTexture> temporaryTextures = new List<RenderTexture>();

		RenderTexture currentSource = source;
		RenderTexture currentDestination = null;

		if (materials != null)
		{
			for (int i = 0; i < materials.Count; i++)
			{
				Material material = materials[i];
				if (material != null)
				{
					if (i == materials.Count - 1)
					{
						// last material
						currentDestination = destination;
					}
					else
					{
						// get temporary texture to render this effect into
						currentDestination = TemporaryRenderTexture(destination);
						temporaryTextures.Add(currentDestination);
					}

					Graphics.Blit(currentSource, currentDestination, material);
					currentSource = currentDestination;
				}
			}
		}

		// In case dest texture was not rendered into (due to being provided a null material), copy current src to dest
		if (currentDestination != destination)
		{
			// Plain copy (creating a material here leaked one every frame whenever no effect was drawn)
			Graphics.Blit(currentSource, destination);
		}

		// Release temporary textures
		for (int i = 0; i < temporaryTextures.Count; i++)
		{
			RenderTexture.ReleaseTemporary(temporaryTextures[i]);
		}
	}

	public static RenderTexture TemporaryRenderTexture(RenderTexture template)
	{
		return RenderTexture.GetTemporary(template.descriptor);
	}
}