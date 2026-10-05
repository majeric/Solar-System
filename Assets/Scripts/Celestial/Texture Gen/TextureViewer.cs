using UnityEngine;

[ExecuteInEditMode]
public class TextureViewer : MonoBehaviour
{
	private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

	public TextureGenerator generator;

	[Header("Preview Settings")] [Range(1, 10)]
	public int tiling = 1;

	public Material previewMaterial;
	public MeshRenderer[] previewObjects;

	private void Update()
	{
		UpdateTexture();
	}

	public void UpdateTexture()
	{
		if (generator)
		{
			RenderTexture renderTexture = generator.GenerateTexture();
			DisplayPreview(renderTexture);
		}
	}

	private void DisplayPreview(RenderTexture renderTexture)
	{
		if (previewMaterial == null)
		{
			previewMaterial = new Material(Shader.Find("Unlit/Texture"));
		}

		previewMaterial.SetTexture(MainTexId, renderTexture);
		previewMaterial.mainTextureScale = new Vector2(tiling, tiling);
		if (previewObjects != null)
		{
			foreach (MeshRenderer previewObject in previewObjects)
			{
				if (previewObject)
				{
					previewObject.sharedMaterial = previewMaterial;
				}
			}
		}
	}

	public void SaveTexture(string path)
	{
		if (generator)
		{
			RenderTexture renderTexture = generator.GenerateTexture();
			RenderTexture oldRT = RenderTexture.active;

			Texture2D tex2D = new Texture2D(renderTexture.width, renderTexture.height);
			RenderTexture.active = renderTexture;
			tex2D.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
			tex2D.Apply();

			System.IO.File.WriteAllBytes(System.IO.Path.Combine(path, renderTexture.name + ".png"), tex2D.EncodeToPNG());
			RenderTexture.active = oldRT;
		}
	}
}