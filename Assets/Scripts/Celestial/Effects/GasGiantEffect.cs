using UnityEngine;

public class GasGiantEffect
{
	private Light light;
	protected Material material;

	public void UpdateSettings(CelestialBodyGenerator generator, GasGiantSettings settings)
	{
		if (material == null || material.shader != settings.gasShader)
		{
			material = new Material(settings.gasShader);
		}

		if (light == null)
		{
			light = Object.FindObjectOfType<SunShadowCaster>()?.GetComponent<Light>();
		}

		settings.SetProperties(material, generator.BodyScale, generator.GetOceanRadius());

		// The generator's local space is a unit sphere (its scale is the body radius), so the shader samples
		// noise in body-local coordinates: the swirls move with the planet and ignore floating origin shifts.
		material.SetVector("planetCentre", generator.transform.position);
		material.SetFloat("planetRadius", generator.BodyScale);
		material.SetMatrix("worldToPlanet", generator.transform.worldToLocalMatrix);

		var dirToSun = light ? (light.transform.position - generator.transform.position).normalized : Vector3.up;
		material.SetVector("dirToSun", generator.transform.InverseTransformDirection(dirToSun).normalized);
	}

	public Material GetMaterial()
	{
		return material;
	}
}
