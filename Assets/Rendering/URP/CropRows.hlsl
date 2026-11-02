// A farmed cell's fields in the ground's own colour (FarmPlan.TintAt): xyz is how the crop changes the ground, as a share more
// or less of each channel, and w the place across its rows. Ground vertices carry it, so a field reads as far as the fine ground
// goes with no draw of its own. Rows that fall under a pixel fade to their mean rather than shimmer. Meshes without this data
// read zero and come out as they went in
#ifndef HELIOPAUSE_CROP_ROWS_INCLUDED
#define HELIOPAUSE_CROP_ROWS_INCLUDED

float3 CropRows(float3 albedo, float4 crop)
{
	float field = saturate(dot(abs(crop.xyz), 1) * 8);
	float across = 1 - abs(frac(crop.w) - 0.5) * 2;
	float rows = smoothstep(0.3, 0.6, across);
	rows = lerp(rows, 0.6, saturate(fwidth(crop.w) * 2.5));
	return albedo * (1 + crop.xyz) * lerp(1, lerp(0.72, 1.05, rows), field);
}

#endif
