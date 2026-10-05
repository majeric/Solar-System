using UnityEngine;

public class AtmosphereEffect
{
	private static readonly int BodyRadiusId = Shader.PropertyToID("bodyRadius");
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int OceanRadiusId = Shader.PropertyToID("oceanRadius");
	private static readonly int PlanetCentreId = Shader.PropertyToID("planetCentre");

	private Light light;
	protected Material material;

	public void UpdateSettings(CelestialBodyGenerator generator)
	{
		Shader shader = generator.body.shading.atmosphereSettings.atmosphereShader;

		if (material == null || material.shader != shader)
		{
			material = new Material(shader);
		}

		if (light == null)
		{
			light = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		}

		//generator.shading.SetAtmosphereProperties (material);
		generator.body.shading.atmosphereSettings.SetProperties(material, generator.BodyScale);

		material.SetVector(PlanetCentreId, generator.transform.position);
		material.SetFloat(BodyRadiusId, generator.BodyScale);
		//material.SetFloat ("atmosphereRadius", (1 + 0.5f) * generator.BodyScale);
		AtmosphereSettings atmosphere = generator.body.shading.atmosphereSettings;
		material.SetFloat(OceanRadiusId, atmosphere.floorRadius > 0 ? atmosphere.floorRadius * generator.BodyScale : generator.GetOceanRadius());

		if (light)
		{
			Vector3 dirFromPlanetToSun = (light.transform.position - generator.transform.position).normalized;
			//Debug.Log(dirFromPlanetToSun);
			material.SetVector(DirToSunId, dirFromPlanetToSun);
		}
		else
		{
			material.SetVector(DirToSunId, Vector3.up);
			Debug.Log("No SunShadowCaster found");
		}
	}

	public Material GetMaterial()
	{
		return material;
	}
}