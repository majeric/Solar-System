// Keeps distant bodies out of the sun's shadow map. The sun's directional light draws its shadows as if the sun were a
// point, so anything on the line to it threw a hard, black shadow: Fiery Twin, 500 km away, put the elevator's base
// in total darkness at noon (2026-10-29), though from there it covers about a fourteenth of the sun's disc (the sun is
// some 9 degrees across from Humble Abode) and dims it by about 7 percent, a soft partial eclipse at most. A shadow's
// dark core (the umbra) reaches only the body's diameter over the sun's angular diameter behind it, so a body further
// than that from the camera the shadows are drawn for (SunShadowCaster sets both in _SunShadowFocus) folds to its
// centre in the sun's shadow map; a moon close enough for a total eclipse still casts. The camera's depth texture,
// drawn with the same pass, keeps it: the sea and air on that body read it.
#ifndef HELIOPAUSE_FAR_SUN_SHADOW_INCLUDED
#define HELIOPAUSE_FAR_SUN_SHADOW_INCLUDED

float4 _SunShadowFocus; // xyz: the camera the sun's shadows are being drawn for, w: the sun's angular diameter there (radians)

// The fold itself, for a vertex function that is only ever the shadow pass's (the Universal pipeline's ShadowCaster pass)
void FoldFarSunShadowCaster(inout float4 vertex)
{
	// A directional light's shadow map is drawn with an orthographic projection; the depth texture and the point and
	// spot lights' shadows with a perspective one
	if (_SunShadowFocus.w > 0 && UNITY_MATRIX_P[3][3] > 0.5)
	{
		float3 centre = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
		// The meshes are in body radii, peaks a little past 1
		float radius = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0))) * 1.2;
		float umbra = 2 * radius / _SunShadowFocus.w;
		if (distance(centre, _SunShadowFocus.xyz) - radius > umbra)
		{
			vertex = float4(0, 0, 0, 1);
		}
	}
}

// Call first in a surface shader's vertex function (with addshadow, so it runs in the shadow pass too)
void FoldFarSunShadow(inout float4 vertex)
{
	#if defined(UNITY_PASS_SHADOWCASTER)
	FoldFarSunShadowCaster(vertex);
	#endif
}

#endif
