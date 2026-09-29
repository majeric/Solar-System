#ifndef ASTEROID_NEAR_LIT_INCLUDED
#define ASTEROID_NEAR_LIT_INCLUDED

// The lit passes of "Celestial/Asteroid Near": an ordinary renderer, so Unity's own shadow and light macros apply
#define ASTEROID_OBJECT
#include "UnityCG.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
#include "AsteroidCommon.cginc"

struct appdata
{
	float4 vertex : POSITION;
	float3 normal : NORMAL;
	float4 colour : COLOR;
};

struct v2f
{
	float4 pos : SV_POSITION;
	float3 worldPos : TEXCOORD0;
	float3 normal : TEXCOORD1;
	float3 albedo : TEXCOORD2;
	SHADOW_COORDS(3)
};

v2f vertLit(appdata v)
{
	v2f o;
	float3 tint;
	AsteroidTransform(v.vertex.xyz, v.normal, 0, o.worldPos, o.normal, tint);
	o.pos = UnityObjectToClipPos(v.vertex);
	o.albedo = tint * v.colour.rgb;
	TRANSFER_SHADOW(o);
	return o;
}

#endif
