using HumbleAbode;
using UnityEngine;

/// What a river or lake carries, from the climate where it lies, so a river's water changes as the country does: rock
/// flour from cold high ground, peat from wet cool lowland, silt from warm dry country, clear elsewhere. The amounts go in
/// the water mesh's vertex colour, green and blue (WaterColour.hlsl has the square they make)
public static class WaterCharacter
{
	/// Metres above the sea where cold water starts to come off high ground, and where it all does
	private const float HighFrom = 60, HighAt = 160;
	/// The size of the country a character holds to (m), and how much of it stays clear
	private const float PatchScale = 900, ClearFrom = 0.32f, ClearTo = 0.58f;

	private static readonly ClimateSettings DefaultClimate = new ClimateSettings();

	/// The climate table in use
	public static ClimateSettings Settings => WildScatter.Instance ? WildScatter.Instance.climate : DefaultClimate;

	/// x and y of the square at a direction in the planet's frame, height metres above the sea
	public static Vector2 At(Vector3 direction, float heightAboveSea)
	{
		ClimateSettings settings = Settings;
		ClimateSample here = Climate.Sample(direction, heightAboveSea, -1, settings);
		float high = Mathf.InverseLerp(HighFrom, HighAt, heightAboveSea);
		float milk = (here.boreal + here.polar) * high;
		float peat = (here.temperate + here.boreal) * (1 - high) * Mathf.InverseLerp(0.45f, 0.8f, here.wetness);
		float silt = (here.tropical + here.warm) * (1 - Mathf.InverseLerp(0.35f, 0.7f, here.wetness));
		Vector3 country = direction.normalized * (settings.planetRadius / PatchScale);
		float strength = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ClearFrom, ClearTo, ClimateNoise.Value(country, settings.seed + 29)));
		return new Vector2(Mathf.Clamp01(silt + milk), Mathf.Clamp01(peat + milk)) * strength;
	}
}
