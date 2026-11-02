// The landscape ground's colour: the maths of GeometryNodes/Landscape Terrain, apart from the pass plumbing. Include it
// after the material's CBUFFER and Dapple.cginc (DAPPLE_PROPERTIES_DECLARED), with _LowMap and _HighMap declared.
#ifndef LANDSCAPE_TERRAIN_SURFACE_INCLUDED
#define LANDSCAPE_TERRAIN_SURFACE_INCLUDED

// Lague's Math.cginc Blend: 0 below start, 1 above, smooth over blendDst
float LandscapeBlend(float start, float blendDst, float x)
{
	return smoothstep(start - blendDst / 2, start + blendDst / 2, x);
}

float3 LandscapeGround(float3 positionWS, float3 normalWS)
{
	float3 n = normalize(normalWS);
	float2 uv = positionWS.xz / _MapSize;
	float4 low = tex2D(_LowMap, uv);
	float4 high = tex2D(_HighMap, uv);
	float4 noise = DappleTriplanar(positionWS, n, _NoiseScale);
	float4 noise2 = DappleTriplanar(positionWS, n, _NoiseScale2);
	float height01 = saturate((positionWS.y - _MinHeight) / (_MaxHeight - _MinHeight));

	// The dapple: between the low and high colours by the coarse noise, then towards their middle by the fine
	float3 middle = (low.rgb + high.rgb) / 2;
	float weight = saturate(0.5 + (noise.b - 0.5) * _Dapple + (noise2.r - 0.5) * 0.5);
	float3 flat = lerp(low.rgb, high.rgb, weight);
	flat = lerp(flat, middle, noise.a * 0.6);

	// Fields: rows of crop (high) between strips of soil (low), softened at their edges
	float alongX = step(0.75, high.a);
	float across = lerp(positionWS.x, positionWS.z, alongX) / _RowSpacing;
	float phase = frac(across);
	float row = smoothstep(0.0, 0.08, phase) * (1 - smoothstep(0.42, 0.5, phase));
	float3 soil = lerp(low.rgb, middle, noise2.g * 0.4);
	float3 crop = lerp(high.rgb, middle, noise.a * 0.3);
	// Rows only inside a field (the high map's alpha marks fields sharply; the low map's is softened at borders)
	float rowStrength = saturate(low.a * 1.2) * step(0.25, high.a);
	flat = lerp(flat, lerp(soil, crop, row), rowStrength);

	// Circles over the dapple; in fields stretched three to one along the rows, so they follow them
	float2 rowFrame = alongX > 0.5 ? positionWS.xz : positionWS.zx;
	float stretch = lerp(1, 3, rowStrength);
	float3 circle = DappleCircle(float2(rowFrame.x / stretch, rowFrame.y) / max(_DotSize, 0.01));
	float3 dotted = DappleHue(flat * (1 + circle.x * _DotShade), circle.y * _DotHue * 6.2832);
	flat = lerp(flat, saturate(dotted), circle.z);

	// Steep ground: Lague's banded rock
	float steepness = saturate((1 - n.y) / 0.65);
	float3 across3 = n - float3(0, 1, 0) * n.y;
	float horizontal = length(across3);
	float banding = horizontal > 1e-4 ? dot(float3(1, 0, 0), across3 / horizontal) * 0.5 + 0.5 : 0.5;
	banding = floor(banding * (_SteepBands + 1)) / _SteepBands;
	banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
	float3 steep = lerp(_SteepLow.rgb, _SteepHigh.rgb, saturate(height01 + banding));

	float flatNoise = (noise2.r - 0.5) * _FlatToSteepNoise;
	float flatStrength = 1 - LandscapeBlend(_SteepnessThreshold + flatNoise, _FlatToSteepBlend, steepness);
	return lerp(steep, flat, flatStrength);
}

#endif
