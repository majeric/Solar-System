// What the dual contouring world's ground draws over its natural colour, the same on every body (Celestial/Earth Contoured on
// Humble Abode, Celestial/Ring Contoured on Fair Weather): the beds of rivers and lakes, and the ways with their kerbs. A vertex
// carries how far it is inside a bed in metres (negative outside; GroundRecipe.Look), and a way's look in the crop channel's
// third number (GroundShapes.WayLook). Include it after the material's CBUFFER (the bed's and way's numbers) and Dapple.cginc.
#ifndef HELIOPAUSE_CONTOURED_GROUND_INCLUDED
#define HELIOPAUSE_CONTOURED_GROUND_INCLUDED

// Each kind of way's surface and each province's kerb stone (GroundShapes.SetWayLooks), the same for every ground
float4 _ContourWayColours[8];
float4 _ContourKerbColours[8];
float _ContourKerbWidth;

// A bed's colour at p (metres, in a frame that doesn't move under the ground) facing n: brown and grey in patches,
// lightened and deepened by the noise, with a scatter of pebbles over it
float3 BedColour(float3 p, float3 n)
{
	float4 patches = DappleTriplanar(p, n, 0.07);
	float4 grain = DappleTriplanar(p, n, 0.45);
	float3 colour = lerp(_BedBrown.rgb, _BedGrey.rgb, smoothstep(0.4, 0.6, patches.r * 0.6 + grain.g * 0.4));
	colour *= 1 + ((patches.b - 0.5) * 2 + (grain.r - 0.5)) * _Dapple;

	float3 a = abs(n);
	float2 plane = (a.y > a.x && a.y > a.z ? p.xz : a.x > a.z ? p.zy : p.xy) / max(_DotSize, 0.01);
	float3 pebble = DappleCircle(plane);
	pebble.z *= 1 - smoothstep(0.35, 0.9, length(fwidth(plane)));
	float3 pebbled = DappleHue(colour * (1 + pebble.x * _DotShade), pebble.y * _DotHue * 6.2832);
	return lerp(colour, saturate(pebbled), pebble.z);
}

// The bed and the way over albedo at metres (as BedColour's p) facing n, where the vertices say the ground is inside one
void ContouredBedAndWay(inout float3 albedo, inout float smoothness, float3 metres, float3 n, float bed, float wayLook)
{
	// The bed, its edge moved in and out by the noise
	if (bed > -_BedRagged - _BedEdge)
	{
		float ragged = (DappleTriplanar(metres, n, 0.9).g * 0.6 + DappleTriplanar(metres, n, 3.1).b * 0.4 - 0.5) * 2 * _BedRagged;
		float edge = max(_BedEdge, 0.001);
		float inBed = smoothstep(-edge, edge, bed + ragged);
		if (inBed > 0)
		{
			albedo = lerp(albedo, BedColour(metres, n), inBed);
			smoothness = lerp(smoothness, _BedGloss, inBed);
		}
	}
	// A way, where the same number says so: clear of any bed it runs under nought, 8 m under at a way's edge and
	// further under the further inside (GroundRecipe.Look). Its edge is neater than a bed's
	if (bed < -8 + _WayRagged + _BedEdge)
	{
		float ragged = (DappleTriplanar(metres, n, 1.3).g - 0.5) * 2 * _WayRagged;
		float edge = max(_BedEdge, 0.001);
		float inside = -8 - bed;
		float way = smoothstep(-edge, edge, inside + ragged);
		if (way > 0)
		{
			float4 grain = DappleTriplanar(metres, n, 0.45);
			// The way's own look: its kind's surface, and a street's kerb, the outermost of it, in its province's stone. A
			// kerb's edges are neat, so the noise leaves them alone
			int look = (int)(wayLook + 0.5);
			float3 colour = look > 0 ? _ContourWayColours[look & 7].rgb : _WayColour.rgb;
			// (64: a junction's paving, a street's surface without its kerb, GroundShapes.NoKerb)
			if ((look & 7) == 7 && look < 64)
			{
				float kerbEdge = max(fwidth(inside), 0.02);
				way = smoothstep(-kerbEdge, kerbEdge, inside);
				colour = lerp(_ContourKerbColours[(look >> 3) & 7].rgb, colour, smoothstep(-kerbEdge, kerbEdge, inside - _ContourKerbWidth));
			}
			albedo = lerp(albedo, colour * (1 + (grain.r - 0.5) * _Dapple), way);
			smoothness = lerp(smoothness, _BedGloss, way);
		}
	}
}

#endif
