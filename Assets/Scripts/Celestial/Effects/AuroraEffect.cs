using UnityEngine;

/// Sets up Aurora.shader for one planet (see AuroraSettings)
public class AuroraEffect
{
	private static readonly int BakedOpticalDepthId = Shader.PropertyToID("_BakedOpticalDepth");
	private static readonly int BlueNoiseId = Shader.PropertyToID("_BlueNoise");
	private static readonly int AtmosphereRadiusId = Shader.PropertyToID("atmosphereRadius");
	private static readonly int AuroraBottomId = Shader.PropertyToID("auroraBottom");
	private static readonly int AuroraTopId = Shader.PropertyToID("auroraTop");
	private static readonly int CurtainThicknessId = Shader.PropertyToID("curtainThickness");
	private static readonly int DaySideDimmingId = Shader.PropertyToID("daySideDimming");
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int GreenColourId = Shader.PropertyToID("greenColour");
	private static readonly int IntensityId = Shader.PropertyToID("intensity");
	private static readonly int MagneticAxisId = Shader.PropertyToID("magneticAxis");
	private static readonly int NumStepsId = Shader.PropertyToID("numSteps");
	private static readonly int OceanRadiusId = Shader.PropertyToID("oceanRadius");
	private static readonly int OvalLatitudeId = Shader.PropertyToID("ovalLatitude");
	private static readonly int OvalWidthId = Shader.PropertyToID("ovalWidth");
	private static readonly int PlanetCentreId = Shader.PropertyToID("planetCentre");
	private static readonly int PlanetRadiusId = Shader.PropertyToID("planetRadius");
	private static readonly int RedColourId = Shader.PropertyToID("redColour");
	private static readonly int ScatteringCoefficientsId = Shader.PropertyToID("scatteringCoefficients");
	private static readonly int SpeedId = Shader.PropertyToID("speed");
	private static readonly int VioletColourId = Shader.PropertyToID("violetColour");

	private Material material;
	private Light light;

	public void UpdateSettings(CelestialBodyGenerator generator, AuroraSettings aurora, AtmosphereSettings atmosphere)
	{
		if (material == null || material.shader != aurora.shader)
		{
			material = new Material(aurora.shader);
		}

		if (light == null)
		{
			light = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		}

		float scale = generator.BodyScale;
		float planetRadius = atmosphere.baseRadius * scale;
		float atmosphereRadius = atmosphere.AtmosphereRadius01 * scale;
		float thickness = atmosphereRadius - planetRadius;

		Transform t = generator.transform;
		Quaternion tilt = Quaternion.AngleAxis(aurora.magneticTiltDirection, Vector3.up) * Quaternion.AngleAxis(aurora.magneticTilt, Vector3.right);
		material.SetVector(PlanetCentreId, t.position);
		material.SetVector(MagneticAxisId, t.rotation * (tilt * Vector3.up));
		material.SetFloat(PlanetRadiusId, planetRadius);
		material.SetFloat(AtmosphereRadiusId, atmosphereRadius);
		material.SetFloat(OceanRadiusId, generator.GetOceanRadius());
		material.SetFloat(AuroraBottomId, planetRadius + thickness * aurora.altitudeRange.x);
		material.SetFloat(AuroraTopId, planetRadius + thickness * aurora.altitudeRange.y);
		material.SetFloat(OvalLatitudeId, aurora.ovalLatitude * Mathf.Deg2Rad);
		material.SetFloat(OvalWidthId, aurora.ovalWidth * Mathf.Deg2Rad);
		material.SetFloat(CurtainThicknessId, aurora.curtainThickness * Mathf.Deg2Rad);
		material.SetColor(GreenColourId, aurora.green);
		material.SetColor(RedColourId, aurora.red);
		material.SetColor(VioletColourId, aurora.violet);
		material.SetFloat(IntensityId, aurora.intensity);
		material.SetFloat(DaySideDimmingId, aurora.daySideDimming);
		material.SetFloat(SpeedId, aurora.speed);
		material.SetInt(NumStepsId, aurora.steps);

		// Light passing through the air on its way to the camera is dimmed with the atmosphere's own numbers
		material.SetTexture(BakedOpticalDepthId, atmosphere.OpticalDepthTexture);
		material.SetVector(ScatteringCoefficientsId, atmosphere.ScatteringCoefficients);
		material.SetTexture(BlueNoiseId, atmosphere.blueNoise);

		Vector3 toSun = light ? (light.transform.position - t.position).normalized : Vector3.up;
		material.SetVector(DirToSunId, toSun);
	}

	public Material GetMaterial()
	{
		return material;
	}
}
