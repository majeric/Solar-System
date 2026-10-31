// Fair Weather's ground colour: the maths of FairWeather/Terrain, apart from the pass plumbing. Include it after the
// material's CBUFFER, Math.cginc and FairWeatherBounce.cginc, with _NoiseTex declared.
#ifndef FAIR_WEATHER_TERRAIN_SURFACE_INCLUDED
#define FAIR_WEATHER_TERRAIN_SURFACE_INCLUDED

struct TerrainInput
{
	float4 color;		// painted colour; alpha says how natural the spot is (1 natural, 0 painted)
	float3 ring;		// s, a, h
	float3 kind;		// path weight, crop weight, crop index
	float3 positionWS;
	float3 normalWS;
};

// The noise texture laid flat on the ring, a whole number of times round it so it meets itself seamlessly
float4 RingNoise(float2 sa, float repeats)
{
	float metres = _Circumference / repeats;
	return tex2D(_NoiseTex, sa / metres);
}

float3 EarthColour(TerrainInput IN)
{
	float2 sa = IN.ring.xy;
	float h = IN.ring.z;

	// Steepness: 0 where flat, 1 at the steepest (against "up", towards the spin axis)
	float3 up = FairWeatherUp(IN.positionWS);
	float3 normal = normalize(IN.normalWS);
	float steepness = remap01(1 - dot(up, normal), 0, 0.65);

	// Heights: above the water, as a share of the colour ramp's range
	float aboveShoreHeight01 = remap01(h, _WaterLevel, _WaterLevel + _HeightRange);
	float flatHeight01 = remap01(aboveShoreHeight01, 0, _MaxFlatHeight);

	float4 texNoise = RingNoise(sa, _NoiseRepeats);
	float4 texNoise2 = RingNoise(sa, _NoiseRepeats2);

	// Flat terrain colour A and B (the greens are lifted: the floor is inland, so only the shore sits at the ramp's foot)
	float greenHeight01 = remap01(remap01(h + _GreenLift, _WaterLevel, _WaterLevel + _HeightRange), 0, _MaxFlatHeight);
	float flatColBlendWeight = Blend(0, _FlatColBlend, (greenHeight01 - .5) + (texNoise.b - 0.5) * _FlatColBlendNoise);
	float3 flatTerrainColA = lerp(_FlatLowA.rgb, _FlatHighA.rgb, flatColBlendWeight);
	flatTerrainColA = lerp(flatTerrainColA, (_FlatLowA.rgb + _FlatHighA.rgb) / 2, texNoise.a);
	float3 flatTerrainColB = lerp(_FlatLowB.rgb, _FlatHighB.rgb, flatColBlendWeight);
	flatTerrainColB = lerp(flatTerrainColB, (_FlatLowB.rgb + _FlatHighB.rgb) / 2, texNoise.a);

	// Biomes: broad patches of A and B round the ring
	float biome = RingNoise(sa, _BiomeRepeats).r;
	float biomeWeight = smoothstep(0.4, 0.6, biome);
	float3 flatTerrainCol = lerp(flatTerrainColA, flatTerrainColB, biomeWeight);

	// Shore
	float aboveWater = h - _WaterLevel;
	float shoreBlendWeight = 1 - Blend(_ShoreTop + (texNoise.g - 0.5) * _ShoreBlend, _ShoreBlend, aboveWater);
	float3 shoreCol = lerp(_ShoreLow.rgb, _ShoreHigh.rgb, remap01(aboveWater, 0, _ShoreTop));
	shoreCol = lerp(shoreCol, (_ShoreLow.rgb + _ShoreHigh.rgb) / 2, texNoise.g);
	flatTerrainCol = lerp(flatTerrainCol, shoreCol, shoreBlendWeight);

	// Steep terrain: banded by which way the face turns, relative to the ring's direction of travel
	float3 along = normalize(cross(_FairWeatherAxis, up));
	float3 normalTangent = normalize(normal - up * dot(normal, up) + 1e-5);
	float banding = dot(along, normalTangent) * .5 + .5;
	banding = (int)(banding * (_SteepBands + 1)) / _SteepBands;
	banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
	float3 steepTerrainCol = lerp(_SteepLow.rgb, _SteepHigh.rgb, aboveShoreHeight01 + banding);

	// Flat to steep
	float flatBlendNoise = (texNoise2.r - 0.5) * _FlatToSteepNoise;
	float flatStrength = 1 - Blend(_SteepnessThreshold + flatBlendNoise, _FlatToSteepBlend, steepness);
	float flatHeightFalloff = 1 - Blend(_MaxFlatHeight + flatBlendNoise, _FlatToSteepBlend, aboveShoreHeight01);
	flatStrength *= flatHeightFalloff;

	return lerp(steepTerrainCol, flatTerrainCol, flatStrength);
}

// A crop strip: rows along the ring of dappled leaves over bare soil, the crop glimpsed among them. Far off, where
// the rows are finer than a pixel, it settles to their average colour rather than shimmering.
float3 CropColour(TerrainInput IN, int k)
{
	float3 leaf = 0.5, fruit = 0.5, rows = float3(1.4, 0.6, 0.3);
	if (k == 0) { leaf = _CropLeaf0.rgb; fruit = _CropFruit0.rgb; rows = _CropRows0.xyz; }
	if (k == 1) { leaf = _CropLeaf1.rgb; fruit = _CropFruit1.rgb; rows = _CropRows1.xyz; }
	if (k == 2) { leaf = _CropLeaf2.rgb; fruit = _CropFruit2.rgb; rows = _CropRows2.xyz; }
	if (k == 3) { leaf = _CropLeaf3.rgb; fruit = _CropFruit3.rgb; rows = _CropRows3.xyz; }
	if (k == 4) { leaf = _CropLeaf4.rgb; fruit = _CropFruit4.rgb; rows = _CropRows4.xyz; }
	if (k == 5) { leaf = _CropLeaf5.rgb; fruit = _CropFruit5.rgb; rows = _CropRows5.xyz; }
	if (k == 6) { leaf = _CropLeaf6.rgb; fruit = _CropFruit6.rgb; rows = _CropRows6.xyz; }
	if (k == 7) { leaf = _CropLeaf7.rgb; fruit = _CropFruit7.rgb; rows = _CropRows7.xyz; }
	float2 sa = IN.ring.xy;
	float4 nMid = RingNoise(sa, _NoiseRepeats2);
	float4 nFine = RingNoise(sa, _NoiseRepeats3);

	float across = abs(sa.y) / rows.x;
	float aa = fwidth(across) * 1.5;
	float d = abs(frac(across) - 0.5) * 2;   // 0 on a row's line, 1 midway between rows
	float row = 1 - smoothstep(rows.y - aa, rows.y + aa, d);

	float3 leaves = leaf * lerp(0.82, 1.12, nFine.a);
	leaves = lerp(leaves, leaf, nMid.b * 0.5);
	float glimpse = smoothstep(1 - rows.z * 0.6, 1 - rows.z * 0.6 + 0.08, nFine.g);
	float3 plants = lerp(leaves, fruit, glimpse);
	float3 soil = _Soil.rgb * lerp(0.85, 1.1, nMid.r);
	float3 c = lerp(soil, plants, row);

	float3 average = lerp(soil, lerp(leaf, fruit, rows.z * 0.3), rows.y);
	return lerp(c, average, saturate(aa * 2 - 0.5));
}

// A path or track: dappled between grey and brown, like the grass between its greens
float3 PathColour(TerrainInput IN, float3 painted)
{
	float2 sa = IN.ring.xy;
	float4 nMid = RingNoise(sa, _NoiseRepeats2);
	float4 nFine = RingNoise(sa, _NoiseRepeats3);
	float t = smoothstep(0.3, 0.7, nMid.b + (nFine.a - 0.5) * 0.6);
	float3 dappled = lerp(_PathGrey.rgb, _PathBrown.rgb, t);
	dappled = lerp(dappled, (_PathGrey.rgb + _PathBrown.rgb) / 2, nFine.r * 0.5);
	return lerp(painted, dappled, 0.7);
}

// The ground's albedo: the painted colour, with paths and crops over it, and the Earth rules where it is natural
float3 TerrainAlbedo(TerrainInput IN)
{
	float natural = IN.color.a;
	float3 painted = IN.color.rgb;
	if (IN.kind.x > 0.001)
	{
		painted = lerp(painted, PathColour(IN, painted), IN.kind.x);
	}
	if (IN.kind.y > 0.001)
	{
		painted = lerp(painted, CropColour(IN, (int)round(IN.kind.z)), saturate(IN.kind.y * 4));
	}
	return natural > 0.001 ? lerp(painted, EarthColour(IN), natural) : painted;
}

#endif
