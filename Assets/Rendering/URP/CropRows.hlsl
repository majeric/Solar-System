// A farmed cell's fields in the ground (FarmPlan.TintAt): x is the crop (FieldCrop, the Landscape scene's LandscapeMap.Crop), y how
// far in from its parcel's edge the point lies (m, less than nothing outside it), and w the place across its rows. As the Landscape
// scene's ground draws a field (LandscapeTerrainSurface.hlsl): each row a strip of crop, where the plants stand, then a strip of soil,
// in the crop's own colours. The ground's dapple goes on over them, its own noise at its own scales, so a field is the same ground
// texture in the crop's colours and reads as crops with no plants on it (Majeric, 2026-11-03: "the rows of crops just change the
// dappling colour"). Ground vertices carry it, so a field reads as far as the fine
// ground goes with no draw of its own, and the distance keeps its edge straight between them. Rows that fall under a pixel fade to
// their mean rather than shimmer. A mesh without the channel must pass zero: don't read the channel on one, as it may not read as
// zero (RING_FINE_GROUND, FINE_GROUND_CROPS)
#ifndef HELIOPAUSE_CROP_ROWS_INCLUDED
#define HELIOPAUSE_CROP_ROWS_INCLUDED

// LandscapeMap.Palette's soil (low) and crop (high) colours and how strongly the rows show, in FieldCrop's order: ploughed, greens,
// wheat, lavender, fallow, pumpkins, sunflowers, kale, tomatoes; then a house yard's lawn and gravel (HouseYards), with no rows
static const float3 CropSoil[11] =
{
	float3(0.50, 0.38, 0.25), float3(0.47, 0.37, 0.25), float3(0.78, 0.66, 0.36), float3(0.42, 0.50, 0.30), float3(0.66, 0.70, 0.36),
	float3(0.47, 0.37, 0.25), float3(0.45, 0.38, 0.24), float3(0.47, 0.37, 0.25), float3(0.47, 0.37, 0.25),
	float3(0.40, 0.58, 0.26), float3(0.74, 0.71, 0.64),
};
static const float3 CropLeaf[11] =
{
	float3(0.40, 0.29, 0.19), float3(0.34, 0.56, 0.22), float3(0.88, 0.74, 0.34), float3(0.56, 0.46, 0.72), float3(0.46, 0.58, 0.27),
	float3(0.30, 0.48, 0.20), float3(0.86, 0.70, 0.20), float3(0.30, 0.45, 0.40), float3(0.38, 0.52, 0.22),
	float3(0.34, 0.54, 0.22), float3(0.66, 0.64, 0.58),
};
static const float CropRowStrength[11] = { 0.8, 1, 0.5, 1, 0, 1, 1, 1, 1, 0, 0 };

// The ground's dapple (EarthSurface's) on a colour: between a darker and a lighter shade of it by the coarse noise, pulled back to it
// in the blotches, and shaded by them, as the ground's own palette is
float3 CropDapple(float3 colour, float4 noise, float4 noise2)
{
	float3 dappled = lerp(colour * 0.84, colour * 1.14, saturate(0.5 + (noise.b - 0.5) * 2 + (noise2.r - 0.5) * 0.5));
	dappled = lerp(dappled, colour, noise.a * 0.6);
	return dappled * (1 + (0.54 - noise.a) * 0.35);
}

// noise and noise2: the ground's dapple noise at its coarse and fine scales, as its own colour samples them
float3 CropRows(float3 albedo, float4 crop, float4 noise, float4 noise2)
{
	float edge = max(fwidth(crop.y), 0.05);
	float field = smoothstep(0.2 - edge, 0.2 + edge, crop.y);
	int kind = (int)clamp(crop.x + 0.5, 0, 10);
	float3 middle = (CropSoil[kind] + CropLeaf[kind]) / 2;
	// As the Landscape's fields: the soil and the crop each drawn a little towards their middle by the noise
	float3 soil = lerp(CropSoil[kind], middle, noise2.g * 0.4), leaf = lerp(CropLeaf[kind], middle, noise.a * 0.3);
	float phase = frac(crop.w);
	float row = smoothstep(0.0, 0.08, phase) * (1 - smoothstep(0.42, 0.5, phase));
	row = lerp(row, 0.5, saturate(fwidth(crop.w) * 2.5));
	float3 colour = lerp(middle, lerp(soil, leaf, row), CropRowStrength[kind]);
	return lerp(albedo, CropDapple(colour, noise, noise2), field);
}

#endif
