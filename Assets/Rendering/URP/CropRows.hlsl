// A farmed cell's fields in the ground (FarmPlan.TintAt): x is the crop (FieldCrop, the Landscape scene's LandscapeMap.Crop), y how
// far in from its parcel's edge the point lies (m, less than nothing outside it), and w the place across its rows. As the Landscape
// scene's ground draws a field (LandscapeTerrainSurface.hlsl): each row a strip of crop, where the plants stand, then a strip of soil,
// in the crop's own colours, the ground's own dapple carried over. Ground vertices carry it, so a field reads as far as the fine
// ground goes with no draw of its own, and the distance keeps its edge straight between them. Rows that fall under a pixel fade to
// their mean rather than shimmer. A mesh without the channel must pass zero: don't read the channel on one, as it may not read as
// zero (RING_FINE_GROUND, FINE_GROUND_CROPS)
#ifndef HELIOPAUSE_CROP_ROWS_INCLUDED
#define HELIOPAUSE_CROP_ROWS_INCLUDED

// LandscapeMap.Palette's soil (low) and crop (high) colours and how strongly the rows show, in FieldCrop's order: ploughed, greens,
// wheat, lavender, fallow, pumpkins, sunflowers, kale, tomatoes
static const float3 CropSoil[9] =
{
	float3(0.50, 0.38, 0.25), float3(0.47, 0.37, 0.25), float3(0.78, 0.66, 0.36), float3(0.42, 0.50, 0.30), float3(0.66, 0.70, 0.36),
	float3(0.47, 0.37, 0.25), float3(0.45, 0.38, 0.24), float3(0.47, 0.37, 0.25), float3(0.47, 0.37, 0.25),
};
static const float3 CropLeaf[9] =
{
	float3(0.40, 0.29, 0.19), float3(0.34, 0.56, 0.22), float3(0.88, 0.74, 0.34), float3(0.56, 0.46, 0.72), float3(0.46, 0.58, 0.27),
	float3(0.30, 0.48, 0.20), float3(0.86, 0.70, 0.20), float3(0.30, 0.45, 0.40), float3(0.38, 0.52, 0.22),
};
static const float CropRowStrength[9] = { 0.8, 1, 0.5, 1, 0, 1, 1, 1, 1 };

float3 CropRows(float3 albedo, float4 crop)
{
	float edge = max(fwidth(crop.y), 0.05);
	float field = smoothstep(0.2 - edge, 0.2 + edge, crop.y);
	int kind = (int)clamp(crop.x + 0.5, 0, 8);
	float3 soil = CropSoil[kind], leaf = CropLeaf[kind];
	float phase = frac(crop.w);
	float row = smoothstep(0.0, 0.08, phase) * (1 - smoothstep(0.42, 0.5, phase));
	row = lerp(row, 0.5, saturate(fwidth(crop.w) * 2.5));
	float3 colour = lerp((soil + leaf) / 2, lerp(soil, leaf, row), CropRowStrength[kind]);
	// The ground's own dapple, as a share of a mean grass, so a field isn't flat
	float dapple = clamp(dot(albedo, float3(0.333, 0.333, 0.333)) / 0.36, 0.75, 1.25);
	return lerp(albedo, colour * dapple, field);
}

#endif
