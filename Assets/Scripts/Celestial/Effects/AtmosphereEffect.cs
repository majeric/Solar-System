using UnityEngine;

public class AtmosphereEffect
{
	private Light light;
	protected Material material;

	public void UpdateSettings(CelestialBodyGenerator generator)
	{
		var shader = generator.body.shading.atmosphereSettings.atmosphereShader;

		if (material == null || material.shader != shader)
		{
			material = new Material(shader);
		}

		if (light == null)
		{
			light = Object.FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		//generator.shading.SetAtmosphereProperties (material);
		generator.body.shading.atmosphereSettings.SetProperties(material, generator.BodyScale);

		material.SetVector("planetCentre", generator.transform.position);
		material.SetFloat("bodyRadius", generator.BodyScale);
		//material.SetFloat ("atmosphereRadius", (1 + 0.5f) * generator.BodyScale);
		var atmosphere = generator.body.shading.atmosphereSettings;
		material.SetFloat("oceanRadius", atmosphere.floorRadius > 0 ? atmosphere.floorRadius * generator.BodyScale : generator.GetOceanRadius());

		if (light)
		{
			var dirFromPlanetToSun = (light.transform.position - generator.transform.position).normalized;
			//Debug.Log(dirFromPlanetToSun);
			material.SetVector("dirToSun", dirFromPlanetToSun);
		}
		else
		{
			material.SetVector("dirToSun", Vector3.up);
			Debug.Log("No SunShadowCaster found");
		}
	}

	public Material GetMaterial()
	{
		return material;
	}
}