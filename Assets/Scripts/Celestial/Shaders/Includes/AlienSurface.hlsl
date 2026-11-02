// The alien worlds' ground colour: the maths of Celestial/Alien with nothing of a render pipeline in it. The shader
// declares the properties and calls AlienSurface.
#ifndef HELIOPAUSE_ALIEN_SURFACE_INCLUDED
#define HELIOPAUSE_ALIEN_SURFACE_INCLUDED

struct AlienInput
{
	float3 vertPos;
	float3 normal;
	float4 terrainData;
	float fresnel;
};

struct AlienOutput
{
	float3 albedo;
	float smoothness;
	float metallic;
};

float AlienBlend2(float startHeight, float blendDst, float height)
{
	return remap01(height, startHeight, startHeight + blendDst / 2);
}

AlienOutput AlienSurface(AlienInput IN)
{
	// Steepness: 0 where totally flat, 1 at max steepness
	float3 sphereNormal = normalize(IN.vertPos);
	float steepness = 1 - dot(sphereNormal, IN.normal);
	steepness = remap01(steepness, 0, 0.65);

	float terrainHeight = length(IN.vertPos);
	float shoreHeight = lerp(heightMinMax.x, 1, oceanLevel);
	float aboveShoreHeight01 = remap01(terrainHeight, shoreHeight, heightMinMax.y);
	float flatHeight01 = remap01(aboveShoreHeight01, 0, _MaxFlatHeight);

	float4 texNoise = triplanar(IN.vertPos, IN.normal, _NoiseScale, _NoiseTex);

	// Flat terrain colour
	float biomeWeight = saturate(Blend(0, 0.5, IN.terrainData.x + IN.terrainData.y * -0.15));
	float channelBlend = Blend(0, 1, IN.terrainData.w);
	float flatBlendA = lerp(texNoise.r, texNoise.b, channelBlend);
	float spotBlend = lerp(-0.7, 0.7, Blend(0, 2, IN.terrainData.w));

	float3 flatColA = lerp(_FlatColA.rgb, _FlatColA2.rgb, saturate(flatHeight01 + (flatBlendA - 0.5) * spotBlend));
	float3 flatColB = lerp(_FlatColB.rgb, _FlatColB2.rgb, saturate(flatHeight01 + (flatBlendA - 0.5) * spotBlend));
	float3 flatTerrainCol = lerp(flatColA, flatColB, biomeWeight);
	float shoreBlendWeight = 1 - Blend(_ShoreHeight, _ShoreBlend, flatHeight01);
	flatTerrainCol = lerp(flatTerrainCol, _ShoreCol.rgb, shoreBlendWeight);

	// Steep terrain colour
	float3 sphereTangent = normalize(float3(-sphereNormal.z, 0, sphereNormal.x));
	float3 normalTangent = normalize(IN.normal - sphereNormal * dot(IN.normal, sphereNormal));
	float banding = dot(sphereTangent, normalTangent) * .5 + .5;
	banding += (texNoise.a - 0.5) * 0.1;
	banding = (int)(banding * (_SteepBands + 1)) / _SteepBands;
	banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
	float3 steepTerrainCol = lerp(_SteepColA.rgb, _SteepColB.rgb, aboveShoreHeight01 + banding);

	// Flat to steep colour transition
	float flatBlendNoise = (texNoise.b - 0.5) * -_FlatToSteepNoise;
	float flatStrength = 1 - AlienBlend2(_SteepnessThreshold + flatBlendNoise, saturate(_FlatToSteepBlend), steepness);

	float3 compositeCol = lerp(steepTerrainCol, flatTerrainCol, flatStrength);
	compositeCol = lerp(compositeCol, _FresnelCol.rgb, IN.fresnel);

	AlienOutput o;
	o.albedo = compositeCol;
	o.smoothness = max(steepness * _Glossiness, _GlossinessFlat);
	o.metallic = _Metallic;
	return o;
}

#endif
