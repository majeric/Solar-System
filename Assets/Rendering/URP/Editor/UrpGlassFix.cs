using System.Text;
using UnityEditor;
using UnityEngine;

/// Glass and other see-through saved materials on URP. The Standard-to-Lit move kept _Mode but not the transparent
/// state, so these came out opaque (the ship's window was a solid panel). Fix lists the ones to set; Report lists
/// every material in the project that is, or should be, transparent.
public static class UrpGlassFix
{
	/// Saved materials that were Standard Fade or Transparent on the built-in pipeline
	private static readonly string[] FadeMaterials =
	{
		"Assets/Graphics/Materials/Old/Ship/Window.mat",
		"Assets/Graphics/Models/Ship Mat/Window Inside.mat"
	};

	[MenuItem("Heliopause/URP/Fix Glass Materials")]
	public static string Fix()
	{
		StringBuilder log = new StringBuilder();
		foreach (string path in FadeMaterials)
		{
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				log.AppendLine("missing " + path);
				continue;
			}

			UrpMaterials.MakeTransparent(material, false);
			EditorUtility.SetDirty(material);
			log.AppendLine("transparent " + path);
		}

		AssetDatabase.SaveAssets();
		return log.ToString();
	}

	[MenuItem("Heliopause/URP/Report Transparent Materials")]
	public static string Report()
	{
		StringBuilder log = new StringBuilder();
		foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null || material.shader == null)
			{
				continue;
			}

			bool surface = material.HasProperty("_Surface") && material.GetFloat("_Surface") > 0.5f;
			bool queue = material.renderQueue >= 3000;
			bool alpha = material.HasProperty("_BaseColor") && material.GetColor("_BaseColor").a < 0.99f;
			if (surface || queue || alpha)
			{
				log.AppendLine($"{material.shader.name} | surface {surface} | queue {material.renderQueue} | alpha {alpha} | {path}");
			}
		}

		return log.ToString();
	}
}
