using UnityEngine;

[ExecuteInEditMode]
[ImageEffectAllowedInSceneView]
public class Atmosphere : CustomImageEffect
{
	private static readonly int BlueNoiseId = Shader.PropertyToID("_BlueNoise");
	private static readonly int ColorId = Shader.PropertyToID("_Color");
	private static readonly int FalloffId = Shader.PropertyToID("_Falloff");
	private static readonly int NumStepsId = Shader.PropertyToID("numSteps");
	private static readonly int ParamsId = Shader.PropertyToID("params");
	private static readonly int PlanetRadiusId = Shader.PropertyToID("planetRadius");
	private static readonly int SpheresId = Shader.PropertyToID("spheres");

	public CelestialBodyGenerator planet;
	[Range(0, 1)] public float atmosphereScale = 0.2f;

	public Color color;
	public Vector4 testParams;
	private ComputeBuffer buffer;
	private Texture2D falloffTex;
	public Gradient falloff;
	public int gradientRes = 10;
	public int numSteps = 10;
	public Texture2D blueNoise;

	public struct Sphere
	{
		public Vector3 centre;
		public float radius;
		public float waterRadius;

		public static int Size => sizeof(float) * 5;
	}

	public override Material GetMaterial()
	{
		// Validate inputs
		if (material == null || material.shader != shader)
		{
			if (shader == null)
			{
				shader = Shader.Find("Unlit/Texture");
			}

			material = new Material(shader);
		}

		// Set
		Sphere sphere = new Sphere() { centre = planet.transform.position, radius = (1 + atmosphereScale) * planet.BodyScale, waterRadius = planet.GetOceanRadius() };

		buffer = new ComputeBuffer(1, Sphere.Size);
		buffer.SetData(new[] { sphere });
		material.SetBuffer(SpheresId, buffer);
		material.SetVector(ParamsId, testParams);
		material.SetColor(ColorId, color);
		material.SetFloat(PlanetRadiusId, planet.BodyScale);

		CelestialBodyShading.TextureFromGradient(ref falloffTex, gradientRes, falloff);
		material.SetTexture(FalloffId, falloffTex);
		material.SetTexture(BlueNoiseId, blueNoise);
		material.SetInt(NumStepsId, numSteps);
		return material;
	}

	public override void Release()
	{
		buffer.Release();
	}
}