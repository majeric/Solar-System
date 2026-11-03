// What the vertex-coloured shaders share: the mesh data and the appear dither (Structure, Dappled)
#ifndef HELIOPAUSE_URP_VERTEX_COLOUR_INCLUDED
#define HELIOPAUSE_URP_VERTEX_COLOUR_INCLUDED

struct Attributes
{
	float4 positionOS : POSITION;
	float3 normalOS : NORMAL;
	float4 color : COLOR;
	float2 uv0 : TEXCOORD0;
	float2 uv1 : TEXCOORD1;
	UNITY_VERTEX_INPUT_INSTANCE_ID
};

// The same interleaved-gradient dither as the wild's fades
void AppearClip(float appear, float4 positionCS)
{
	if (appear < 0.999)
	{
		float2 pixel = floor(positionCS.xy);
		clip(appear - frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.0001);
	}
}

// How much of an instance has appeared, for instanced draws (LayoutTiles) that give each instance its own _ToAppear,
// how much of it is still to dissolve in (0 when not given). Only the instanced variant has it: not a material property,
// so the SRP Batcher's variants and every renderer drawn with them are as they were
#if defined(UNITY_INSTANCING_ENABLED)
UNITY_INSTANCING_BUFFER_START(LayoutInstances)
	UNITY_DEFINE_INSTANCED_PROP(float, _ToAppear)
UNITY_INSTANCING_BUFFER_END(LayoutInstances)

float InstanceAppear(float appear)
{
	return min(appear, 1 - UNITY_ACCESS_INSTANCED_PROP(LayoutInstances, _ToAppear));
}
#else
float InstanceAppear(float appear)
{
	return appear;
}
#endif

// Levels of detail drawn instanced (LayoutTiles), each level a draw with its own _LevelFade, off while that is all zero:
// the level fades in from .x to .y metres from the camera and out from .z to .w, an instance as one, by its origin.
// Returns how much to keep, and 1 on the fading-in side, which takes the dither's complement, so that two neighbouring
// levels share their band's pixels rather than both drawing or neither
float2 LevelKeep(float4 fade)
{
	if (fade.y <= 0 && fade.w <= 0)
	{
		return float2(1, 0);
	}
	float d = distance(UNITY_MATRIX_M._m03_m13_m23, _WorldSpaceCameraPos);
	if (fade.y > 0 && d < fade.y)
	{
		return float2(smoothstep(fade.x, fade.y, d), 1);
	}
	if (fade.w > 0 && d > fade.z)
	{
		return float2(1 - smoothstep(fade.z, fade.w, d), 0);
	}
	return float2(1, 0);
}

// A vertex of an instance whose level is wholly gone here, put outside the view so that its triangles draw nothing
float4 LevelVertex(float2 level, float4 positionCS)
{
	return level.x <= 0.0001 ? float4(2, 2, 2, 1) : positionCS;
}

// A shadow is cast by one level or the other, changing at the middle of the band, as a dither in the shadow map would
// leave holes in it
float4 LevelCast(float2 level, float4 positionCS)
{
	return level.x < 0.5 ? float4(2, 2, 2, 1) : positionCS;
}

void LevelClip(float2 level, float4 positionCS)
{
	if (level.x < 0.999)
	{
		float2 pixel = floor(positionCS.xy);
		float dither = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
		clip(level.x - lerp(dither, 1 - dither, level.y) - 0.0001);
	}
}

// A material drawn only near the camera (nearTo, m; 0 for everywhere), as the small things merged into a cell's mesh are (a
// fence: LayoutTiles.NearOnly): each pixel dissolves out by its own distance over the levels' band either side of it, in their dither
void NearClip(float nearTo, float3 positionWS, float4 positionCS)
{
	if (nearTo > 0)
	{
		LevelClip(float2(1 - smoothstep(nearTo - 10, nearTo + 10, distance(positionWS, _WorldSpaceCameraPos)), 0), positionCS);
	}
}

#endif
