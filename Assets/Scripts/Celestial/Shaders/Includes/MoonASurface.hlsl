// The cratered moons' ground (Celestial/MoonA): colour, finish and a tangent-space normal, with nothing of a render
// pipeline in it. The shader declares the properties and calls MoonASurface.
#ifndef HELIOPAUSE_MOON_A_SURFACE_INCLUDED
#define HELIOPAUSE_MOON_A_SURFACE_INCLUDED

struct MoonAInput
{
	float3 vertPos;
	float3 normal;
	float4 terrainData;
	float4 tangent;
	float4 craterUV;
	float fresnel;
};

struct MoonAOutput
{
	float3 albedo;
	float smoothness;
	float metallic;
	float3 normalTS;
};

MoonAOutput MoonASurface(MoonAInput IN)
{
	float4 terrainData = IN.terrainData;
	float height01 = remap01(length(IN.vertPos), heightMinMax.x, heightMinMax.y);

	// Steepness: 0 where totally flat, 1 at max steepness
	const float maxSteepnessApprox = 0.3;
	float steepness = 1 - dot(IN.normal, normalize(IN.vertPos));
	steepness = remap01(steepness, 0, maxSteepnessApprox);

	float warpNoise = Blend(0, 3, IN.terrainData.z);
	float4 texNoise = triplanar(IN.vertPos, IN.normal, _MainTexScale, _MainTex);

	// Two normal maps, one for steep slopes like mountains and crater walls, one for flat regions; flat regions blend
	// between them to add variety
	float3 normalMapFlat = triplanarNormalTangentSpace(IN.vertPos, IN.normal, _NormalMapFlatScale, IN.tangent, _NormalMapFlat);
	float3 normalMapSteep = triplanarNormalTangentSpace(IN.vertPos, IN.normal, _NormalMapSteepScale, IN.tangent, _NormalMapSteep);
	float normalBlend = lerp(texNoise.r, texNoise.g, Blend(0, 2, terrainData.z));
	float3 flatAndSteepNormal = lerp(normalMapFlat, normalMapSteep, normalBlend);
	float3 normal = lerp(flatAndSteepNormal, normalMapSteep, steepness);
	normal = lerp(float3(0, 0, 1), normal, _NormalMapStrength);

	// Blend between primary and secondary colours by height (plus some noise)
	float heightNoiseA = -texNoise.g * steepness - (texNoise.b - 0.5) * 0.7 + (texNoise.a - 0.5) * _RandomBiomeValues.x;
	float heightNoiseB = (texNoise.g - 0.5) * _RandomBiomeValues.y + (texNoise.r - 0.5) * _RandomBiomeValues.z;
	float heightBlendWeightA = Blend(0.5, 0.6, height01 + heightNoiseA) * warpNoise;
	float heightBlendWeightB = Blend(0.5, 0.6, height01 + heightNoiseB) * warpNoise;
	float3 colBiomeA = lerp(_PrimaryColA.rgb, _SecondaryColA.rgb, heightBlendWeightA);
	float3 colBiomeB = lerp(_PrimaryColB.rgb, _SecondaryColB.rgb, heightBlendWeightB);

	// Blend between colour A and B based on terrain data noise
	float biomeNoise = dot(texNoise.ga - 0.5, _RandomBiomeValues.zw) * 4;
	float biomeWeight = Blend(_AvgBiomeNoiseDst * 0.8 + terrainData.z * _BiomeWarpStrength, _BiomeBlendStrength + warpNoise * 15, terrainData.w + biomeNoise);
	float3 biomeCol = lerp(colBiomeA, colBiomeB, biomeWeight);

	// Crater ejecta
	float ejecta = tex2D(_CraterRay, IN.craterUV.xy).r;
	float craterAlpha = abs(IN.terrainData.y) < 0.5;
	float3 compositeCol = lerp(biomeCol, _EjectaCol.rgb, saturate(ejecta * 1.5) * craterAlpha * _UseEjecta);
	// Polar ice caps and frost on the peaks, about the spin axis (Mars)
	float ice = PolarIceWeight(IN.vertPos, height01, steepness, texNoise.b - 0.5);
	compositeCol = lerp(compositeCol, _IceColour.rgb * (1 - texNoise.g * 0.08), ice);
	compositeCol = lerp(compositeCol, _FresnelCol.rgb, IN.fresnel);

	MoonAOutput o;
	o.albedo = compositeCol;
	o.metallic = lerp(_MetallicA, _MetallicB, biomeWeight);
	float smoothness = lerp(_SmoothnessA, _SmoothnessB, biomeWeight);
	smoothness = lerp(smoothness, _SmoothnessEjecta, saturate(ejecta * 1.5) * craterAlpha);
	o.smoothness = lerp(smoothness, 0.3, ice);
	o.normalTS = normal;
	return o;
}

#endif
