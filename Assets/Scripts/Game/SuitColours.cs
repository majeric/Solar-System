using UnityEngine;

/// The astronaut's suit colours, one per material of Quaternius's spacesuit, set on this body only (a property block
/// per material), so each player can wear their own without touching the shared materials. Change them in the
/// inspector, or set them from code and call Apply.
[ExecuteAlways]
public class SuitColours : MonoBehaviour
{
	[Tooltip("The suit's main panels (SciFi_Main)")]
	public Color main = new(0.043f, 0.071f, 0.067f);
	[Tooltip("The darker panels and joints (SciFi_MainDark)")]
	public Color mainDark = new(0.024f, 0.035f, 0.039f);
	[Tooltip("The light plates on the chest, arms, legs and boots (SciFi_Light)")]
	public Color plates = new(0.357f, 0.314f, 0.294f);
	[Tooltip("The trim: belt, seams, cuffs and the helmet's fittings (SciFi_Light_Accent)")]
	public Color accent = new(0.294f, 0.090f, 0.024f);
	[Tooltip("The helmet, shell and visor (Grey)")]
	public Color helmet = new(0.039f, 0.039f, 0.039f);

	private MaterialPropertyBlock _block;
	private static readonly int ColourId = Shader.PropertyToID("_Color");
	private static readonly int BaseColourId = Shader.PropertyToID("_BaseColor");

	private void OnEnable() => Apply();

	private void OnValidate() => Apply();

	/// Paints every renderer of the body with the colour for each of its materials
	public void Apply()
	{
		_block ??= new MaterialPropertyBlock();
		foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
		{
			Material[] materials = r.sharedMaterials;
			for (int i = 0; i < materials.Length; i++)
			{
				if (materials[i] == null || !For(materials[i].name, out Color colour))
				{
					continue;
				}
				r.GetPropertyBlock(_block, i);
				_block.SetColor(ColourId, colour);
				_block.SetColor(BaseColourId, colour);
				r.SetPropertyBlock(_block, i);
			}
		}
	}

	private bool For(string material, out Color colour)
	{
		switch (material)
		{
			case "SciFi_Main": colour = main; return true;
			case "SciFi_MainDark": colour = mainDark; return true;
			case "SciFi_Light": colour = plates; return true;
			case "SciFi_Light_Accent": colour = accent; return true;
			case "Grey": colour = helmet; return true;
			default: colour = default; return false;
		}
	}
}
