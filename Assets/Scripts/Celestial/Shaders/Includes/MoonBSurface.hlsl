// The smooth moons' ground (Celestial/MoonB): colour and a tangent-space normal, with nothing of a render pipeline in
// it. The shader declares the properties and calls MoonBSurface.
#ifndef HELIOPAUSE_MOON_B_SURFACE_INCLUDED
#define HELIOPAUSE_MOON_B_SURFACE_INCLUDED

struct MoonBInput
{
	float3 vertPos;
	float3 normal;
	float4 terrainData;
	float4 tangent;
	float4 craterUV;
	float fresnel;
};

struct MoonBOutput
{
	float3 albedo;
	float smoothness;
	float metallic;
	float3 normalTS;
};

MoonBOutput MoonBSurface(MoonBInput IN)
{
	float4 texNoise = triplanar(IN.vertPos, IN.normal, _MainTexScale, _MainTex);
	float height01 = remap01(length(IN.vertPos), heightMinMax.x, heightMinMax.y);

	float biomeWeight = Blend(_AvgBiomeNoiseDst * _BiomeWeight, _BiomeBlendStrength, IN.terrainData.w + IN.terrainData.z * _BiomeWarpStrength);
	float3 colA = lerp(_PrimaryColA.rgb, _SecondaryColA.rgb, height01);
	float3 colB = lerp(_PrimaryColB.rgb, _SecondaryColB.rgb, height01);

	float3 compositeCol = lerp(colA, colB, biomeWeight);
	compositeCol = lerp(compositeCol, _SteepCol.rgb, Blend(0.5, 0.18, height01));
	compositeCol = lerp(compositeCol, _FresnelCol.rgb, IN.fresnel);

	float3 normalMapFlat = triplanarNormalTangentSpace(IN.vertPos, IN.normal, _NormalMapFlatScale, IN.tangent, _NormalMapFlat);

	MoonBOutput o;
	o.albedo = compositeCol;
	o.metallic = 0;
	o.smoothness = 0;
	o.normalTS = lerp(float3(0, 0, 1), normalMapFlat, _NormalMapStrength);
	return o;
}

#endif
