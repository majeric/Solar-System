// Where the dual contouring world's ground stands in place of the planet's own (DualContourWorld.MoveHole): inside
// one circle round the point under the view only the contoured ground is drawn, outside it only the planet's, with a few
// metres drawn by both. Before this the two overlapped across 200 m and more (the planet's hole is cut by whole
// triangles, the contoured ground comes in whole boxes), and fought for the depth: triangles of one through the other
// on every hillside (Majeric, 2026-12-01: "both land LODs are loaded at the same time"). A place is xyz, the way up at
// the circle's middle, and w, the circle's radius, both in the ground's object space; w is 0 for none
#ifndef HELIOPAUSE_CONTOUR_HOLE_INCLUDED
#define HELIOPAUSE_CONTOUR_HOLE_INCLUDED

// How far a point is from the circle's axis, measured across the ground as the contoured ground's reach is
float ContourAcross(float4 place, float3 positionOS)
{
	float along = dot(positionOS, place.xyz);
	return along > 0 ? length(positionOS - place.xyz * along) : 3.402823466e+38;
}

// The planet's own ground: not drawn inside the circle
void ContourHoleClipInside(float4 place, float3 positionOS)
{
	if (place.w > 0)
	{
		clip(ContourAcross(place, positionOS) - place.w);
	}
}

// The contoured ground: not drawn outside it
void ContourHoleClipOutside(float4 place, float3 positionOS)
{
	if (place.w > 0)
	{
		clip(place.w - ContourAcross(place, positionOS));
	}
}

#endif
