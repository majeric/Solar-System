using UnityEngine;

[CreateAssetMenu(menuName = "Celestial Body/Ocean")]
public class OceanSettings : ScriptableObject
{
	private static readonly int AlphaMultiplierId = Shader.PropertyToID("alphaMultiplier");
	private static readonly int ColAId = Shader.PropertyToID("colA");
	private static readonly int ColBId = Shader.PropertyToID("colB");
	private static readonly int DepthDarkeningId = Shader.PropertyToID("depthDarkening");
	private static readonly int DepthMultiplierId = Shader.PropertyToID("depthMultiplier");
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int SmoothnessId = Shader.PropertyToID("smoothness");
	private static readonly int SpecularColId = Shader.PropertyToID("specularCol");
	private static readonly int WaveNormalAId = Shader.PropertyToID("waveNormalA");
	private static readonly int WaveNormalBId = Shader.PropertyToID("waveNormalB");
	private static readonly int WaveNormalScaleId = Shader.PropertyToID("waveNormalScale");
	private static readonly int WaveSpeedId = Shader.PropertyToID("waveSpeed");
	private static readonly int WaveStrengthId = Shader.PropertyToID("waveStrength");

	public float depthMultiplier = 10;
	public float alphaMultiplier = 70;
	public Color colA;
	public Color colB;
	public Color specularCol = Color.white;
	[Header("Waves")] public Texture2D waveNormalA;
	public Texture2D waveNormalB;
	[Range(0, 1)] public float waveStrength = 0.15f;
	public float waveScale = 15;
	public float waveSpeed = 0.5f;

	//[Header("")]
	[Range(0, 1)] public float smoothness = 0.92f;
	[Tooltip("How quickly everything darkens as the camera goes deeper below the surface (0 = no darkening)")]
	public float depthDarkening;
	public Vector4 testParams;

	public void SetProperties(Material material, int seed, bool randomize)
	{
		material.SetFloat(DepthMultiplierId, depthMultiplier);
		material.SetFloat(AlphaMultiplierId, alphaMultiplier);

		material.SetTexture(WaveNormalAId, waveNormalA);
		material.SetTexture(WaveNormalBId, waveNormalB);
		material.SetFloat(WaveStrengthId, waveStrength);
		material.SetFloat(WaveNormalScaleId, waveScale);
		material.SetFloat(WaveSpeedId, waveSpeed);
		material.SetFloat(SmoothnessId, smoothness);
		material.SetFloat(DepthDarkeningId, depthDarkening);
		material.SetVector(ParamsId, testParams);

		if (randomize)
		{
			PRNG random = new PRNG(seed);
			Color randomColA = Color.HSVToRGB(random.Value(), random.Range(0.6f, 0.8f), random.Range(0.65f, 1));
			Color randomColB = ColourHelper.TweakHSV(randomColA, random.SignedValue() * 0.2f, random.SignedValue() * 0.2f, random.Range(-0.5f, -0.4f));

			material.SetColor(ColAId, randomColA);
			material.SetColor(ColBId, randomColB);
			material.SetColor(SpecularColId, Color.white);
		}
		else
		{
			material.SetColor(ColAId, colA);
			material.SetColor(ColBId, colB);
			material.SetColor(SpecularColId, specularCol);
		}
	}
}