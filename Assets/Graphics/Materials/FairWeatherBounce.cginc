#ifndef FAIR_WEATHER_BOUNCE
#define FAIR_WEATHER_BOUNCE

// Light bounced off Fair Weather's sunlit floor. Inside the ring the ground is a vast, bright, green-and-pale
// reflector: where the sun is up, walls and the undersides of things facing away from the sun are still lit by it,
// most of all those facing down towards it. Only the ring's own shaders use this (the planets keep their true
// darkness), and only where that part of the ring is in daylight. Set each frame by FairWeatherTown:
//   _FairWeatherCentre, _FairWeatherAxis: the ring's centre and spin axis (world)
//   _FairWeatherToSun: the direction from the centre to the sun
//   _FairWeatherBounce: the floor's reflected light (rgb), 0 when unset
//   _FairWeatherSky: the sunlit air's scattered light (rgb), 0 when unset

float3 _FairWeatherCentre, _FairWeatherAxis, _FairWeatherToSun;
float4 _FairWeatherBounce;
float4 _FairWeatherSky;

// Up at a point in the ring: towards the spin axis
float3 FairWeatherUp(float3 worldPos)
{
	float3 toAxis = _FairWeatherCentre - worldPos;
	return normalize(toAxis - _FairWeatherAxis * dot(toAxis, _FairWeatherAxis));
}

// How far the sun is above this point's horizon (0 at night)
float FairWeatherDaylight(float3 worldPos)
{
	if (dot(_FairWeatherAxis, _FairWeatherAxis) < 0.5) return 0;
	return saturate(dot(FairWeatherUp(worldPos), _FairWeatherToSun) * 2);
}

// Night, for windows and lanterns: 1 once the sun is below the horizon
float FairWeatherNight(float3 worldPos)
{
	if (dot(_FairWeatherAxis, _FairWeatherAxis) < 0.5) return 0;
	return saturate((0.08 - dot(FairWeatherUp(worldPos), _FairWeatherToSun)) * 5);
}

// The light a surface receives from its surroundings, times its albedo (add to emission). Two real sources, both only
// where that part of the ring is in daylight: sunlight bounced off the floor, which reaches faces turned down towards
// it, and skylight, the sunlit air between the walls scattering light down onto faces turned up towards the axis, the
// way the sky lights a white wall on Earth.
float3 FairWeatherBounceLight(float3 worldPos, float3 worldNormal, float3 albedo)
{
	float facingUp = dot(normalize(worldNormal), FairWeatherUp(worldPos));
	float facingFloor = saturate(0.5 - 0.5 * facingUp);
	float facingSky = saturate(0.5 + 0.5 * facingUp);
	return albedo * (_FairWeatherBounce.rgb * facingFloor + _FairWeatherSky.rgb * facingSky) * FairWeatherDaylight(worldPos);
}

#endif
