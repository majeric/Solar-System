using UnityEngine;

public class GasGiantEffect
{
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int PlanetCentreId = Shader.PropertyToID("planetCentre");
	private static readonly int PlanetRadiusId = Shader.PropertyToID("planetRadius");
	private static readonly int WorldToPlanetId = Shader.PropertyToID("worldToPlanet");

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
			light = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		}

		settings.SetProperties(material, generator.BodyScale, generator.GetOceanRadius());

		// The generator's local space is a unit sphere (its scale is the body radius), so the shader samples
		// noise in body-local coordinates: the swirls move with the planet and ignore floating origin shifts.
		material.SetVector(PlanetCentreId, generator.transform.position);
		material.SetFloat(PlanetRadiusId, generator.BodyScale);
		material.SetMatrix(WorldToPlanetId, generator.transform.worldToLocalMatrix);

		Vector3 dirToSun = light ? (light.transform.position - generator.transform.position).normalized : Vector3.up;
		material.SetVector(DirToSunId, generator.transform.InverseTransformDirection(dirToSun).normalized);
	}

	public Material GetMaterial()
	{
		return material;
	}
}
