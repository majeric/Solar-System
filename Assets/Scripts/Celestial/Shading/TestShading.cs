using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Shading/Test")]
public class TestShading : CelestialBodyShading
{
	private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
	private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
	private static readonly int HeightMinMaxId = Shader.PropertyToID("heightMinMax");
	private static readonly int RemapMinMaxId = Shader.PropertyToID("remapMinMax");

	public Color colorA = Color.black;
	public Color colorB = Color.white;
	public Vector2 remapMinMax = new(0, 1);

	public override void SetTerrainProperties(Material material, Vector2 heightMinMax, float bodyScale)
	{
		material.SetColor(ColorAId, colorA);
		material.SetColor(ColorBId, colorB);
		material.SetVector(HeightMinMaxId, heightMinMax);
		material.SetVector(RemapMinMaxId, remapMinMax);
	}
}