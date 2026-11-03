// Humble Abode's and the rocky worlds' ground colour: the maths of Celestial/Earth with nothing of a render pipeline in
// it (only HLSL and tex2D), so it survives a change of pipeline. The shader declares the properties and calls EarthSurface.
#ifndef HELIOPAUSE_EARTH_SURFACE_INCLUDED
#define HELIOPAUSE_EARTH_SURFACE_INCLUDED

struct EarthInput
{
	float3 vertPos;
	float3 normal;
	float4 terrainData;
	float fresnel;
};

struct EarthOutput
{
	float3 albedo;
	float smoothness;
	float metallic;

	// The dapple's noise at its two scales, for the fields drawn over the ground (CropRows) to dapple as it does
	float4 noise;
	float4 noise2;
};

// How much rain a latitude gets, 0 dry .. 1 wet. Air rises and rains at the equator and again at the polar
// front, and sinks dry between them and over the poles: that belt of sinking air near 30 degrees is where
// Earth keeps the Sahara, the Arabian, the Kalahari and the Australian deserts. Kept in step with
// Climate.Rainfall on the CPU, which the plants read
float Rainfall(float latitude)
{
	float equator = exp(-pow(latitude / max(1, _RainEquatorWidth), 2));
	float front = exp(-pow((latitude - _RainFrontLatitude) / max(1, _RainFrontWidth), 2));
	return saturate(_RainBase + (1 - _RainBase) * max(equator, front));
}

// How far a place lies from the sea, in metres: the baked field (HumbleAbode's CoastMapBaker), its six
// cube-sphere faces laid out in a row, a texel a cell. The face and the place on it are found exactly as
// CubeSphereGrid.Locate finds them on the CPU, so the ground agrees with the plants standing on it

float CoastMetres(float3 d)
{
	float3 a = abs(d);
	float3 n, u, v;
	float face;
	if (a.x >= a.y && a.x >= a.z)
	{
		face = d.x >= 0 ? 0 : 1;
		n = float3(d.x >= 0 ? 1 : -1, 0, 0);
		u = float3(0, 0, d.x >= 0 ? -1 : 1);
		v = float3(0, 1, 0);
	}
	else if (a.y >= a.z)
	{
		face = d.y >= 0 ? 2 : 3;
		n = float3(0, d.y >= 0 ? 1 : -1, 0);
		u = float3(1, 0, 0);
		v = float3(0, 0, d.y >= 0 ? -1 : 1);
	}
	else
	{
		face = d.z >= 0 ? 4 : 5;
		n = float3(0, 0, d.z >= 0 ? 1 : -1);
		u = float3(d.z >= 0 ? 1 : -1, 0, 0);
		v = float3(0, 1, 0);
	}
	float across = dot(d, n);
	float s = atan(dot(d, u) / across) / (PI / 4);
	float t = atan(dot(d, v) / across) / (PI / 4);
	// Half a cell in from the face's own border, so the filter never blends one face into the next: a texel of
	// the whole row is a sixth of a cell of one face
	float inset = _CoastMap_TexelSize.x * 3;
	float2 st = clamp(float2(s, t) * 0.5 + 0.5, inset, 1 - inset);
	return tex2D(_CoastMap, float2((face + st.x) / 6, st.y)).r;
}

// How wet a place is, 0 dry .. 1 wet: what the circulation brings its latitude, with the sea's damp on top, so
// a coast stays green inside the dry belt while the interior goes to sand. Climate.Sample on the CPU does the
// same sum for the plants
float Wetness(float latitude, float3 d)
{
	float coast = _HasCoastMap > 0.5 ? exp(-CoastMetres(d) / max(1, _CoastReach)) : 0;
	return saturate(lerp(Rainfall(latitude), 1, coast * _CoastDamp));
}


EarthOutput EarthSurface(EarthInput IN)
{
	// Calculate steepness: 0 where totally flat, 1 at max steepness
	float3 sphereNormal = normalize(IN.vertPos);
	float steepness = 1 - dot (sphereNormal, IN.normal);
	steepness = remap01(steepness, 0, 0.65);

	// Calculate heights
	float terrainHeight = length(IN.vertPos);
	float shoreHeight = lerp(heightMinMax.x, 1, oceanLevel);
	float aboveShoreHeight01 = remap01(terrainHeight, shoreHeight, heightMinMax.y);
	float flatHeight01 = remap01(aboveShoreHeight01, 0, _MaxFlatHeight);

	// Sample noise texture at two different scales
	float4 texNoise = triplanar(IN.vertPos, IN.normal, _NoiseScale, _NoiseTex);
	float4 texNoise2 = triplanar(IN.vertPos, IN.normal, _NoiseScale2, _NoiseTex);

	// Flat terrain colour A and B
	float flatColBlendWeight = Blend(0, _FlatColBlend, (flatHeight01-.5) + (texNoise.b - 0.5) * _FlatColBlendNoise);
	float3 flatTerrainColA = lerp(_FlatLowA, _FlatHighA, flatColBlendWeight);
	flatTerrainColA = lerp(flatTerrainColA, (_FlatLowA + _FlatHighA) / 2, texNoise.a);
	float3 flatTerrainColB = lerp(_FlatLowB, _FlatHighB, flatColBlendWeight);
	flatTerrainColB = lerp(flatTerrainColB, (_FlatLowB + _FlatHighB) / 2, texNoise.a);
	float3 flatTerrainColC = lerp(_FlatLowC, _FlatHighC, flatColBlendWeight);
	flatTerrainColC = lerp(flatTerrainColC, (_FlatLowC + _FlatHighC) / 2, texNoise.a);

	// Biome: the warm palette (A) gives way to the cold one (B) towards the poles. The sine of the latitude
	// about the spin axis, as PolarIce.cginc takes it, with the noise wobbling the edge so the change is not a
	// clean ring (Climate.cs wobbles its own bands the same way). It used to blend on _TestParams, which
	// nothing ever set, so every latitude took the same colour
	float sinLatitude = abs(normalize(IN.vertPos).y);
	float biomeWeight = Blend(_BiomeLatitude, _BiomeBlend, sinLatitude + (texNoise.r - 0.5) * _BiomeNoise);

	// The dry belt: warm ground parches where there is no rain to keep it, so the lush palette gives way to the
	// dry one (C) before the cold one (B) takes over towards the poles. The sea's damp holds a green strip along
	// the shore inside the belt, which is why Earth's Mediterranean coast is not the Sahara behind it
	float latitude = degrees(asin(saturate(sinLatitude)));
	float dryness = saturate((1 - Wetness(latitude, normalize(IN.vertPos))) * _DryStrength + (texNoise.g - 0.5) * _DryNoise);
	float3 warmTerrainCol = lerp(flatTerrainColA, flatTerrainColC, dryness);
	float3 flatTerrainCol = lerp(warmTerrainCol, flatTerrainColB, biomeWeight);

	// The dapple above draws a circle towards the palette's middle, so where the height already sits on that
	// middle (about 210 m up on Humble Abode, the pad's meadows among it) it had nothing to draw and the ground
	// went flat. There the circles shade the colour instead, fading out as the dapple above takes over
	float dappleGap = 1 - abs(flatColBlendWeight * 2 - 1);
	flatTerrainCol *= 1 + (0.54 - texNoise.a) * _DappleFill * dappleGap;

	// Shore
	float shoreBlendWeight = 1-Blend(_ShoreHeight, _ShoreBlend, flatHeight01);
	float4 shoreCol = lerp(_ShoreLow, _ShoreHigh, remap01(aboveShoreHeight01, 0, _ShoreHeight));
	shoreCol = lerp(shoreCol, (_ShoreLow + _ShoreHigh) / 2, texNoise.g);
	flatTerrainCol = lerp(flatTerrainCol, shoreCol, shoreBlendWeight);

	// Steep terrain colour
	float3 sphereTangent = normalize(float3(-sphereNormal.z, 0, sphereNormal.x));
	float3 normalTangent = normalize(IN.normal - sphereNormal * dot(IN.normal, sphereNormal));
	float banding = dot(sphereTangent, normalTangent) * .5 + .5;
	banding = (int)(banding * (_SteepBands + 1)) / _SteepBands;
	banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
	float3 steepTerrainCol = lerp(_SteepLow, _SteepHigh, aboveShoreHeight01 + banding);
	
	// Flat to steep colour transition
	float flatBlendNoise = (texNoise2.r - 0.5) * _FlatToSteepNoise;
	float flatStrength = 1 - Blend(_SteepnessThreshold + flatBlendNoise, _FlatToSteepBlend, steepness);
	float flatHeightFalloff = 1 - Blend(_MaxFlatHeight + flatBlendNoise, _FlatToSteepBlend, aboveShoreHeight01);
	flatStrength *= flatHeightFalloff;
	
	// Snowy poles
	float3 snowCol = 0;
	float snowWeight = 0;
	float snowLineNoise = IN.terrainData.y * _SnowNoiseA * 0.01 + (texNoise.b-0.5) * _SnowNoiseB * 0.01;
	snowWeight = Blend(_SnowLongitude, _SnowBlend, abs(IN.vertPos.y + snowLineNoise)) * _UseSnowyPoles;
	float snowSpeckle = 1 - texNoise2.g * 0.5 * 0.1;
	snowCol = _SnowCol * lerp (1, _SnowHighlight, aboveShoreHeight01 + banding) * snowSpeckle;

	// Polar ice caps and snow on the peaks, about the spin axis
	float ice = PolarIceWeight(IN.vertPos, aboveShoreHeight01, steepness, texNoise.b - 0.5);
	snowCol = lerp(snowCol, _IceColour.rgb * lerp(1, _SnowHighlight, aboveShoreHeight01 + banding) * snowSpeckle, ice);
	snowWeight = max(snowWeight, ice);

	// Set surface colour
	float3 compositeCol = lerp(steepTerrainCol, flatTerrainCol, flatStrength);
	compositeCol = lerp(compositeCol, snowCol, snowWeight);
	compositeCol = lerp(compositeCol, _FresnelCol, IN.fresnel);

	EarthOutput o;
	o.albedo = compositeCol;
	o.noise = texNoise;
	o.noise2 = texNoise2;
	float glossiness = dot(o.albedo, 1) / 3 * _Glossiness;
	glossiness = max(glossiness, snowWeight * lerp(_SnowSpecular, 0.35, ice));
	o.smoothness = glossiness;
	o.metallic = _Metallic;
	return o;
}

#endif
