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

#endif
