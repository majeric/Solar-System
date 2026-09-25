using UnityEngine;

public class OceanEffect
{
	private Light light;
	protected Material material;

	public void UpdateSettings(CelestialBodyGenerator generator, Shader shader)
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
	}

	public Material GetMaterial()
	{
		return material;
	}
}