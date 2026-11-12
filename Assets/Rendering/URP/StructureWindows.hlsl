// Windows lit at night in meshes that carry no window data of their own: the Geometry Nodes buildings (the world kit's
// towns, villages and farms on Humble Abode and Fair Weather, drawn with HumbleAbode/Structure through
// GeometryOutput.DefaultMaterial) and the Landscape scene's (GeometryNodes/Landscape Structure). Glass is vertex alpha 0;
// a window is a cell of it a window wide and a storey high, and a hash of the cell says whether its lamp is on and in
// which light (mostly warm, some white, a few cool). A lit window stands for a lamp inside: emission only, no light cast.
// Night for the kit's buildings comes from globals StructureNight.cs sets for the body each camera is on:
//   _StructureCentre: the body's centre (world), w 1 once set
//   _StructureAxis: a ring's spin axis (world), w 1 for a ring (up towards the axis), 0 for a planet (up from the centre)
//   _StructureToSun: the direction from the body's centre to the sun
//   _StructureWorldToBody: world to the body's own frame (no scale), so a building's choice of lit windows stays put as
//   the floating origin moves and the body turns
#ifndef HELIOPAUSE_STRUCTURE_WINDOWS_INCLUDED
#define HELIOPAUSE_STRUCTURE_WINDOWS_INCLUDED

float4 _StructureCentre, _StructureAxis, _StructureToSun;
float4x4 _StructureWorldToBody;

float StructureHash(float3 c)
{
	return frac(sin(dot(c, float3(127.1, 311.7, 74.7))) * 43758.5453);
}

// Up at a point on the camera's body: away from a planet's centre, towards a ring's axis
float3 StructureUp(float3 positionWS)
{
	float3 fromCentre = positionWS - _StructureCentre.xyz;
	if (_StructureAxis.w > 0.5)
	{
		return -normalize(fromCentre - _StructureAxis.xyz * dot(fromCentre, _StructureAxis.xyz));
	}
	return normalize(fromCentre);
}

// 1 once the sun is below this point's horizon, 0 by day and while nothing has said where the body is
float StructureNight(float3 positionWS)
{
	if (_StructureCentre.w < 0.5 || dot(_StructureToSun.xyz, _StructureToSun.xyz) < 0.5)
	{
		return 0;
	}
	return saturate((0.08 - dot(StructureUp(positionWS), _StructureToSun.xyz)) * 5);
}

// A seed for one placed part (an instance, or a renderer), from its origin in the body's frame: stable while it stands still
float StructureSeed()
{
	float3 origin = mul(_StructureWorldToBody, float4(UNITY_MATRIX_M._m03_m13_m23, 1)).xyz;
	return floor(StructureHash(floor(origin * 0.2)) * 997);
}

// A glass point's window light (0 where its lamp is off), from a frame whose y is up: p a position, n the face's normal,
// width a window's width and storey a floor's height (m), seed telling buildings apart, share the windows lit
float3 WindowCellLight(float3 p, float3 n, float width, float storey, float seed, float share)
{
	// The window's cell: across the wall (whichever horizontal axis it runs along) and by floor
	float along = abs(n.x) > abs(n.z) ? p.z : p.x;
	float3 cell = float3(floor(along / width), floor(p.y / storey), seed);
	float lit = step(StructureHash(cell), share);
	float tint = StructureHash(cell + 17.3);
	float3 light = tint < 0.6 ? float3(1.0, 0.78, 0.45) : tint < 0.88 ? float3(1.0, 0.95, 0.85) : float3(0.65, 0.8, 1.0);
	return light * lit;
}

#endif
