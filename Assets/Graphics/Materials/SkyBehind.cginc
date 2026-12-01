// Last frame's picture as the stars and the galaxy read it (Hidden/SkyCopy): its alpha says which pixels were sky.
// Only those count towards how bright the sky is, so a lit building in last frame's picture dims nothing where it stood.
#ifndef SKY_BEHIND_INCLUDED
#define SKY_BEHIND_INCLUDED

// The least brightness of the sky on a ring of samples; 1e5 where none of them was sky
float SkyRing(sampler2D previous, float2 uv, float2 radius, int count)
{
	float least = 1e5;
	for (int k = 0; k < count; k++)
	{
		float a = k * 6.2831853 / count;
		float4 c = tex2Dlod(previous, float4(uv + float2(cos(a), sin(a)) * radius, 0, 0));
		if (c.a > 0.9)
		{
			least = min(least, dot(c.rgb, 1) / 3);
		}
	}
	return least;
}

// How bright the sky is round a point of the screen: the least of a ring (so last frame's stars are not mistaken for
// a bright sky), then of wider rings where something solid stood, then the sky's own light where nothing near was sky
float SkyBehind(sampler2D previous, float2 uv, float pixels, int count)
{
	float2 radius = pixels / _ScreenParams.xy;
	float least = SkyRing(previous, uv, radius, count);
	if (least > 1e4)
	{
		least = SkyRing(previous, uv, radius * 8, 8);
	}
	if (least > 1e4)
	{
		least = SkyRing(previous, uv, radius * 32, 8);
	}
	return least > 1e4 ? dot(unity_AmbientSky.rgb, 1) / 3 : least;
}

#endif
