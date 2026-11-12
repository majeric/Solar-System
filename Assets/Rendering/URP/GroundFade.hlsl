// The ground's dissolve, shared by every shader that draws ground (Celestial/Earth, FairWeather/Terrain), so that what
// comes and what goes keep or drop the very same pixels: see GroundFade.cs. A thing's times are when it began to appear
// (x) and when it began to go (y), on the ground's clock; 0 for never
#ifndef HELIOPAUSE_GROUND_FADE_INCLUDED
#define HELIOPAUSE_GROUND_FADE_INCLUDED

// Set each frame by GroundFade.Tick
float _GroundFadeClock, _GroundFadeSeconds;

// How far a change begun at a time has come, 0 to 1
float GroundFadeCome(float began)
{
	float t = saturate((_GroundFadeClock - began) / max(_GroundFadeSeconds, 0.01));
	return t * t * (3 - 2 * t);
}

// Whether a pixel is kept, by its dither (0 to 1). Appeared and then gone: kept between the two. Gone and then back:
// kept outside them. An earlier change has always come further than a later one, so the two never cross
bool GroundFadeKeeps(float2 times, float dither)
{
	float appeared = times.x > 0 ? GroundFadeCome(times.x) : 1;
	float gone = times.y > 0 ? GroundFadeCome(times.y) : 0;
	if (times.y <= 0 || times.x <= times.y)
	{
		return dither < appeared && dither >= gone;
	}
	return dither < appeared || dither >= gone;
}

// Whether the thing has wholly gone, so that its vertices can fold away
bool GroundFadeGone(float2 times)
{
	return times.y > 0 && times.x <= times.y && GroundFadeCome(times.y) >= 1;
}

// Whether the thing casts a shadow: the one or the other, changing at the middle of the dissolve, as a dither in the
// shadow map would leave holes in it
bool GroundFadeCasts(float2 times)
{
	return GroundFadeKeeps(times, 0.5);
}

// Drops the pixels of a thing that its dissolve doesn't keep: the same interleaved-gradient dither as the appear dissolve
void GroundFadeClip(float2 times, float4 positionCS)
{
	// (nothing has ever changed, as nearly always: no dither worked out)
	if (times.x <= 0 && times.y <= 0)
	{
		return;
	}
	float2 pixel = floor(positionCS.xy);
	float dither = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
	clip(GroundFadeKeeps(times, dither) ? 1 : -1);
}

#endif
