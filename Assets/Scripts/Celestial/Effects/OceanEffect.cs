using UnityEngine;

public class OceanEffect
{
	private Light light;
	protected Material material;

	/// ignoreGas: a gas giant's envelope is hidden (Planet Workshop), so the liquid isn't dimmed by it
	public void UpdateSettings(CelestialBodyGenerator generator, Shader shader, bool ignoreGas = false)
	{
		if (material == null || material.shader != shader)
		{
			material = new Material(shader);
		}

		if (light == null)
		{
			light = Object.FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		var centre = generator.transform.position;
		var radius = generator.GetOceanRadius();
		material.SetVector("oceanCentre", centre);
		material.SetFloat("oceanRadius", radius);

		material.SetFloat("planetScale", generator.BodyScale);
		if (light)
		{
			material.SetVector("dirToSun", -light.transform.forward);
		}
		else
		{
			material.SetVector("dirToSun", Vector3.up);
			Debug.Log("No SunShadowCaster found");
		}

		generator.body.shading.SetOceanProperties(material);
		// Sea ice round the poles: the body's up is its spin axis
		generator.body.shading.SetPolarIceProperties(material);
		material.SetVector("spinAxis", generator.transform.up);

		// A liquid under a gas giant's envelope only gets the sunlight that makes it through the gas
		var gas = generator.body.shading is GasGiantShading gasShading && gasShading.gasSettings && gasShading.gasSettings.enabled ? gasShading.gasSettings : null;
		material.SetFloat("gasTop01", gas && !ignoreGas ? 1 + gas.gasScale : 0);
		if (gas)
		{
			material.SetFloat("gasDensity", gas.density);
			material.SetFloat("gasFalloff", gas.densityFalloff);
			material.SetFloat("gasHaze", gas.hazeStrength);
			material.SetFloat("gasMultipleScattering", gas.multipleScattering);
			material.SetColor("gasMurkColour", gas.MurkColour);
		}
	}

	public Material GetMaterial()
	{
		return material;
	}
}