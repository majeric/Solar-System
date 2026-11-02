// Water's colour by where it is, for the sea (OceanEffect.shader) and the planet's lakes and rivers (World Water). No
// pipeline's headers, so it moves to any pipeline as it is. HabitatWater.shader leaves it out: the ring's water doesn't change.
#ifndef HELIOPAUSE_WATER_COLOUR_INCLUDED
#define HELIOPAUSE_WATER_COLOUR_INCLUDED

// The sea's two colours at a latitude (degrees): its own in the middle latitudes, tropical below the band edges' first
// pair, cold past their second (x to w: where the climate's bands meet, ClimateSettings.bandEdges)
void WaterClimateColours(float latitude, float4 edges, float4 tropicalShallow, float4 tropicalDeep, float4 coldShallow,
	float4 coldDeep, inout float4 shallow, inout float4 deep)
{
	float warm = 1 - smoothstep(edges.x, edges.y, latitude);
	float cold = smoothstep(edges.z, edges.w, latitude);
	shallow = lerp(lerp(shallow, tropicalShallow, warm), coldShallow, cold);
	deep = lerp(lerp(deep, tropicalDeep, warm), coldDeep, cold);
}

// A river's or lake's colour from what's in it (WaterCharacter): amounts.x is what hangs in the water, amounts.y what's
// dissolved in it or ground fine. Neither: clear; x alone: silt; y alone: peat; both: glacial milk. A square, so
// amounts blend along a river with no steps
float3 WaterTint(float2 amounts, float3 clear, float3 silt, float3 peat, float3 milk)
{
	return lerp(lerp(clear, silt, amounts.x), lerp(peat, milk, amounts.x), amounts.y);
}

// Silt and rock flour hide what's under them; peat stains the water but leaves it clear
float WaterTintAlpha(float2 amounts, float alpha)
{
	return lerp(alpha, 1, amounts.x * 0.5);
}

#endif
