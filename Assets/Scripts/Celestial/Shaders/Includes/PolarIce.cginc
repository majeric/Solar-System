// Ice caps and snow for terrestrial worlds cold enough to keep ice (set per body by CelestialBodyShading's polar ice
// settings). The body's own up is its spin axis (PlanetRotation), so latitude comes straight from the object-space
// position. Caps cover everything poleward of the ice line; away from the caps, snow lies on high ground above a
// snow line that comes down towards the poles, meeting the shore at the caps' edge, and slides off steep slopes.

#ifndef POLAR_ICE_PROPERTIES_DECLARED
float _PolarIce;       // 0 off, 1 on
float _IceLatitude;    // sine of the latitude where the caps begin
float _SnowLine;       // height above the shore (0..1 of the way to the highest peaks) where snow lies at the equator
float4 _IceColour;
#endif

// objPos: object-space position; height01: 0 at the shore, 1 at the highest peaks; steepness: 0 flat .. 1 steep;
// noise: -0.5 .. 0.5, to break up the edges
float PolarIceWeight(float3 objPos, float height01, float steepness, float noise)
{
	float lat = abs(normalize(objPos).y);
	float cap = smoothstep(_IceLatitude - 0.015, _IceLatitude + 0.015, lat + noise * 0.05);
	float t = saturate(lat / max(_IceLatitude, 1e-3));
	float snowLine = _SnowLine * (1 - t * t);
	float peaks = smoothstep(snowLine - 0.04, snowLine + 0.04, height01 + noise * 0.1);
	peaks *= 1 - smoothstep(0.45, 0.8, steepness);
	return saturate(max(cap, peaks)) * _PolarIce;
}
