using UnityEngine;

public class OceanEffect
{
	private static readonly int DirToSunId = Shader.PropertyToID("dirToSun");
	private static readonly int GasDensityId = Shader.PropertyToID("gasDensity");
	private static readonly int GasFalloffId = Shader.PropertyToID("gasFalloff");
	private static readonly int GasHazeId = Shader.PropertyToID("gasHaze");
	private static readonly int GasMultipleScatteringId = Shader.PropertyToID("gasMultipleScattering");
	private static readonly int GasMurkColourId = Shader.PropertyToID("gasMurkColour");
	private static readonly int GasTop01Id = Shader.PropertyToID("gasTop01");
	private static readonly int OceanCentreId = Shader.PropertyToID("oceanCentre");
	private static readonly int OceanRadiusId = Shader.PropertyToID("oceanRadius");
	private static readonly int PlanetScaleId = Shader.PropertyToID("planetScale");
	private static readonly int SpinAxisId = Shader.PropertyToID("spinAxis");
	private static readonly int WorldToPlanetId = Shader.PropertyToID("worldToPlanet");
	private static readonly int WaterClimateId = Shader.PropertyToID("waterClimate");
	private static readonly int ColAId = Shader.PropertyToID("colA");
	private static readonly int ColBId = Shader.PropertyToID("colB");

	private Light light;
	protected Material material;

	/// ignoreGas: a gas giant's envelope is hidden (Planet Workshop), so the liquid isn't dimmed by it. surfaceRadius and
	/// depthScale: a lake or river the camera is under (LocalWater), in place of the sea's radius and the planet's scale
	public void UpdateSettings(CelestialBodyGenerator generator, Shader shader, bool ignoreGas = false, float surfaceRadius = 0, float depthScale = 0)
	{
		if (material == null || material.shader != shader)
		{
			material = new Material(shader);
		}

		if (light == null)
		{
			light = Object.FindFirstObjectByType<SunShadowCaster>()?.GetComponent<Light>();
		}

		Vector3 centre = generator.transform.position;
		float radius = surfaceRadius > 0 ? surfaceRadius : generator.GetOceanRadius();
		material.SetVector(OceanCentreId, centre);
		material.SetFloat(OceanRadiusId, radius);

		material.SetFloat(PlanetScaleId, depthScale > 0 ? depthScale : generator.BodyScale);
		if (light)
		{
			// From the sea's own centre, as the air and clouds take it: the light's forward is aimed at the camera, so a
			// sea on a distant planet was lit from another side than its air (the same where the camera stands)
			material.SetVector(DirToSunId, (light.transform.position - centre).normalized);
		}
		else
		{
			material.SetVector(DirToSunId, Vector3.up);
			Debug.Log("No SunShadowCaster found");
		}

		generator.body.shading.SetOceanProperties(material);
		OceanSettings ocean = generator.body.shading.oceanSettings;
		bool climate = surfaceRadius <= 0 && ocean && ocean.climateColours;
		material.SetFloat(WaterClimateId, climate ? 1 : 0);
		if (climate)
		{
			ocean.SetClimateProperties(material, WaterCharacter.Settings);
		}
		// Sea ice round the poles: the body's up is its spin axis
		generator.body.shading.SetPolarIceProperties(material);
		material.SetVector(SpinAxisId, generator.transform.up);
		// The planet's turn, so the waves turn with it (rotation only: positions stay in metres about the centre)
		material.SetMatrix(WorldToPlanetId, Matrix4x4.Rotate(Quaternion.Inverse(generator.transform.rotation)));

		// A liquid under a gas giant's envelope only gets the sunlight that makes it through the gas
		GasGiantSettings gas = generator.body.shading is GasGiantShading gasShading && gasShading.gasSettings && gasShading.gasSettings.enabled ? gasShading.gasSettings : null;
		material.SetFloat(GasTop01Id, gas && !ignoreGas ? 1 + gas.gasScale : 0);
		if (gas)
		{
			material.SetFloat(GasDensityId, gas.density);
			material.SetFloat(GasFalloffId, gas.densityFalloff);
			material.SetFloat(GasHazeId, gas.hazeStrength);
			material.SetFloat(GasMultipleScatteringId, gas.multipleScattering);
			material.SetColor(GasMurkColourId, gas.MurkColour);
		}
	}

	/// A lake's or river's own colours, in place of the sea's
	public void SetColours(Color shallow, Color deep)
	{
		material.SetColor(ColAId, shallow);
		material.SetColor(ColBId, deep);
	}

	public Material GetMaterial()
	{
		return material;
	}
}