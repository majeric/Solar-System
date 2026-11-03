// A farmed cell's fields in the ground's own colour (FarmPlan.TintAt): x is the crop, y how far in from its parcel's edge the point
// lies (m, less than nothing outside it), z whether it has rows and w the place across them. Ground vertices carry it, so a field
// reads as far as the fine ground goes with no draw of its own. The distance is smooth between vertices, so a field's edge is drawn
// straight however coarse they are. Rows that fall under a pixel fade to their mean rather than shimmer. A mesh without the channel
// must pass zero: don't read the channel on one, as it may not read as zero (RING_FINE_GROUND, FINE_GROUND_CROPS)
#ifndef HELIOPAUSE_CROP_ROWS_INCLUDED
#define HELIOPAUSE_CROP_ROWS_INCLUDED

// How each crop changes the ground, as a share more or less of each channel, in FieldCrop's order: grain, roots, ley. Grain matches
// its standing rows (FieldGraphs), a dull stubble between them, so it reads as calmly at eye level as from above; roots are bare earth
// under their green rows
static const float3 CropTints[3] = { float3(0.35, 0.10, -0.05), float3(0.10, -0.29, -0.31), float3(-0.15, 0.25, -0.20) };

float3 CropRows(float3 albedo, float4 crop)
{
	float edge = max(fwidth(crop.y), 0.05);
	float field = smoothstep(0.2 - edge, 0.2 + edge, crop.y);
	float across = 1 - abs(frac(crop.w) - 0.5) * 2;
	float rows = lerp(smoothstep(0.3, 0.6, across), 0.6, saturate(fwidth(crop.w) * 2.5));
	float shade = crop.z > 0.5 ? lerp(0.8, 1.05, rows) : 1;
	return lerp(albedo, albedo * (1 + CropTints[(int)clamp(crop.x + 0.5, 0, 2)]) * shade, field);
}

#endif
