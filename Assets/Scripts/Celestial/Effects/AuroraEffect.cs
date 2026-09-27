using UnityEngine;

/// Sets up Aurora.shader for one planet (see AuroraSettings)
public class AuroraEffect
{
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
			light = Object.FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		var scale = generator.BodyScale;
		var planetRadius = atmosphere.baseRadius * scale;
		var atmosphereRadius = atmosphere.AtmosphereRadius01 * scale;
		var thickness = atmosphereRadius - planetRadius;

		var t = generator.transform;
		var tilt = Quaternion.AngleAxis(aurora.magneticTiltDirection, Vector3.up) * Quaternion.AngleAxis(aurora.magneticTilt, Vector3.right);
		material.SetVector("planetCentre", t.position);
		material.SetVector("magneticAxis", t.rotation * (tilt * Vector3.up));
		material.SetFloat("planetRadius", planetRadius);
		material.SetFloat("atmosphereRadius", atmosphereRadius);
		material.SetFloat("oceanRadius", generator.GetOceanRadius());
		material.SetFloat("auroraBottom", planetRadius + thickness * aurora.altitudeRange.x);
		material.SetFloat("auroraTop", planetRadius + thickness * aurora.altitudeRange.y);
		material.SetFloat("ovalLatitude", aurora.ovalLatitude * Mathf.Deg2Rad);
		material.SetFloat("ovalWidth", aurora.ovalWidth * Mathf.Deg2Rad);
		material.SetFloat("curtainThickness", aurora.curtainThickness * Mathf.Deg2Rad);
		material.SetColor("greenColour", aurora.green);
		material.SetColor("redColour", aurora.red);
		material.SetColor("violetColour", aurora.violet);
		material.SetFloat("intensity", aurora.intensity);
		material.SetFloat("daySideDimming", aurora.daySideDimming);
		material.SetFloat("speed", aurora.speed);
		material.SetInt("numSteps", aurora.steps);

		// Light passing through the air on its way to the camera is dimmed with the atmosphere's own numbers
		material.SetTexture("_BakedOpticalDepth", atmosphere.OpticalDepthTexture);
		material.SetVector("scatteringCoefficients", atmosphere.ScatteringCoefficients);
		material.SetTexture("_BlueNoise", atmosphere.blueNoise);

		var toSun = light ? (light.transform.position - t.position).normalized : Vector3.up;
		material.SetVector("dirToSun", toSun);
	}

	public Material GetMaterial()
	{
		return material;
	}
}
