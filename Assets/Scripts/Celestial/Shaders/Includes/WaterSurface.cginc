// The water's surface, shared by the planets' oceans (OceanEffect.shader) and Fair Weather's lakes (HabitatWater.shader)
// (Majeric, 2026-10-07: "the way the water travels and the way the surface looks is awkward"; docs/water-strategy.html).
// Everything here works in the water body's own frame (metres), so the sea turns with its planet or ring:
//   - the wind: rough and calm patches across the sea, blowing east-west, turned region by region (WaterRoughness)
//   - travelling waves: ten Gerstner-style waves, long swells faster than short chop (deep-water speed), along directions
//     spread round the sphere, gathered into groups, stronger along the wind, each one's crests bent at its own
//     scale so they wander and break up; no tiling
//   - one normal map kept as fine detail, at two sizes, drifting with the wind
//   - detail by distance: waves smaller than a pixel fade out, and the glint widens by the slope they took with them
//   - Fresnel reflection of the real sky's colour (SkyLight's ambient), lit by nothing else
//   - foam on the shore and lines of surf rolling in, from the water's depth over the sea bed, lit by the sun and sky
// From high up the sea looked like corduroy (Majeric, 2026-10-07: "make the bump of the water irregular, because high
// up it looks too regular"): the waves' directions were all at right angles to the spin axis, so near the equator every
// one ran east-west with its crests parallel, at the same strength everywhere, in wavelengths 0.6 apart
// It came back (2026-10-20): the directions were spread, but the crests were only bent by one field at the swell's
// scale, which shifts a 3 m wave bodily instead of bending it, so every short wave still ran straight to the
// horizon. Each wave is now bent at its own scale
#ifndef HELIOPAUSE_WATER_SURFACE_INCLUDED
#define HELIOPAUSE_WATER_SURFACE_INCLUDED

float swellLength;      // m: the longest wave
float swellSteepness;   // 0 to 1: how sharp the crests are
float waterGravity;     // m/s^2: how fast the waves travel for their length
float detailScale;      // m: the detail map's tile
float detailStrength;
float seaPatchScale;    // m: the size of the rough and calm patches
float seaPatchiness;    // 0 to 1: how much calmer and rougher the patches are than the average
float waveGroups;       // 0 to 1: how much each wave gathers into groups and fades between them
float crestBend;        // 0 to 1: how much the crests bend and break up
float skyReflection;    // 0 to 1
float4 foamColour;
float foamWidth;        // m of water depth the shore foam reaches out to
float surfSpacing;      // m of depth between lines of surf
float surfDepth;        // m: surf rolls in over water shallower than this
float surfSpeed;        // lines of surf reaching the shore a second

static const int WaveCount = 10;
// Each wave's length over the longest: no simple ratios, so their crests never fall back into step
static const float WaveLengths[WaveCount] = { 1, 0.795, 0.531, 0.448, 0.331, 0.231, 0.198, 0.136, 0.103, 0.085 };
// Directions in the body's frame: a Fibonacci spiral over a hemisphere, turned off the spin axis (y). Wherever the
// water is, at least eight run along its surface, at bearings all round the compass
static const float3 WaveDirections[WaveCount] =
{
	float3(-0.2899, 0.8466, 0.4463), float3(-0.8183, 0.2602, 0.5124), float3(-0.3598, 0.8890, -0.2833),
	float3(-0.0163, 0.4147, 0.9098), float3(-0.9833, 0.0665, -0.1694), float3(0.3751, 0.9265, -0.0289),
	float3(-0.4320, -0.2942, 0.8525), float3(-0.4780, 0.3718, -0.7958), float3(0.6616, 0.4045, 0.6315),
	float3(-0.7975, -0.5983, 0.0776)
};
// Odd waves group where even ones fade, so the sea is never calm everywhere at once
static const float GroupFlip[WaveCount] = { 0, 1, 0, 1, 0, 1, 0, 1, 0, 1 };
// Turns the noise's lattice off the body's axes, so its grid never lines up with anything
static const float3x3 WaterTwist =
{
	0.6486, -0.5740, 0.4998,
	0.6821, 0.7297, -0.0472,
	-0.3376, 0.3715, 0.8649
};

float WaterHash(float3 p)
{
	p = frac(p * 0.3183099 + 0.1);
	p *= 17.0;
	return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

// Value noise, after Inigo Quilez (shadertoy.com/user/iq)
float WaterNoise(float3 x)
{
	float3 i = floor(x);
	float3 f = frac(x);
	f = f * f * (3.0 - 2.0 * f);
	return lerp(lerp(lerp(WaterHash(i), WaterHash(i + float3(1, 0, 0)), f.x),
	                 lerp(WaterHash(i + float3(0, 1, 0)), WaterHash(i + float3(1, 1, 0)), f.x), f.y),
	            lerp(lerp(WaterHash(i + float3(0, 0, 1)), WaterHash(i + float3(1, 0, 1)), f.x),
	                 lerp(WaterHash(i + float3(0, 1, 1)), WaterHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

// How big a pixel is on the water at a distance, in metres, stretched along the view at grazing angles
float WaterFootprint(float distance, float3 rayDir, float3 up)
{
	float pixelAngle = 2 / (unity_CameraProjection._m11 * _ScreenParams.y);
	return distance * pixelAngle / max(abs(dot(rayDir, up)), 0.08);
}

// How rough the water is at p (body frame), about 1 on average: patches of rougher and calmer water seaPatchScale
// across, with smaller gusts inside them (cat's paws). It scales the waves, the detail and the glint's spread, so the
// patches still show far off, where the waves themselves are too small to see
float WaterRoughness(float3 p)
{
	float3 q = mul(WaterTwist, p) / max(seaPatchScale, 1);
	float gust = WaterNoise(q) * 0.65 + WaterNoise(q * 2.7 + 19.1) * 0.35;
	return lerp(1, 0.15 + 1.7 * smoothstep(0.38, 0.62, gust), seaPatchiness);
}

// The travelling waves' normal at p (metres, body frame) on a surface facing up there; lostSlope is the slope of the
// waves faded out as smaller than the footprint (the glint widens by it)
float3 WaterSwell(float3 p, float3 up, float time, float footprint, float roughness, out float lostSlope)
{
	float3 tilt = 0;
	float lift = 0;
	float total = 0;
	lostSlope = 0;
	// The local compass, north along the spin axis (y). The wind blows east-west, turned region by region by up to
	// about 75 degrees; waves along it are stronger. At the poles east is undefined, and the wind fades to nothing there
	float3 east = float3(up.z, 0, -up.x);
	east *= rsqrt(max(dot(east, east), 1e-6));
	float3 north = cross(up, east);
	float3 q = mul(WaterTwist, p);
	float turn = (WaterNoise(q / (max(seaPatchScale, 1) * 4) + 7.3) - 0.5) * 2.6;
	float3 wind = east * cos(turn) + north * sin(turn);
	// Wave groups: each wave swells and fades over a few of its own lengths; long waves read the coarse field, short
	// ones the fine
	float3 groupQ = q / swellLength;
	float groupCoarse = WaterNoise(groupQ / 6 + 31.7);
	float groupMid = WaterNoise(groupQ / 2.2 + 53.1);
	float groupFine = WaterNoise(groupQ / 0.8 + 71.9);
	for (int i = 0; i < WaveCount; i++)
	{
		float3 d = WaveDirections[i];
		float waveLength = max(swellLength, 0.01) * WaveLengths[i];
		// Crests bent at the wave's own scale: the wave is read at a point pushed a wavelength and a half, the push's
		// bearing turning over a field two and a half wavelengths across, so its crests wander and break into lengths
		// of a few waves. One field at the swell's scale only shifted the short waves bodily, leaving them running
		// dead straight to the horizon: from about 40 m up the whole sea went corduroy (Majeric, 2026-10-20)
		float bearing = WaterNoise(q / (waveLength * 2.5) + i * 13.7) * 6.2831853;
		float bendSin, bendCos;
		sincos(bearing, bendSin, bendCos);
		float3 bent = p + (east * bendCos + north * bendSin) * (crestBend * waveLength * 3);
		// The wave's direction along the surface; where the surface faces along it, the wave would ring a pole: fade it
		float3 along = d - up * dot(d, up);
		float alongLength = sqrt(dot(along, along));
		float k = 6.2831853 / waveLength;
		float cycles = sqrt(waterGravity * k) / 6.2831853;
		float band = i / (WaveCount - 1.0);
		float groupNoise = band < 0.5 ? lerp(groupCoarse, groupMid, band * 2) : lerp(groupMid, groupFine, band * 2 - 1);
		groupNoise = lerp(groupNoise, 1 - groupNoise, GroupFlip[i]);
		float group = lerp(1, 0.15 + 1.7 * smoothstep(0.35, 0.65, groupNoise), waveGroups);
		// Along the wind, stronger; across it, weaker. Short chop is spread wider than the long swell
		float windward = dot(along, wind) / max(alongLength, 1e-4);
		windward = lerp(0.3 + 1.4 * windward * windward, 1, band * 0.6);
		float slope = swellSteepness / WaveCount * roughness * group * windward;
		float keep = smoothstep(1.5, 4, waveLength / max(footprint, 1e-4)) * saturate(alongLength * 3 - 0.3);
		// Time wrapped per wave, so the phase keeps its precision however long the game runs
		float phase = k * dot(bent, d) - frac(time * cycles) * 6.2831853 + i * 1.7;
		float s, c;
		sincos(phase, s, c);
		tilt += along * (slope * keep * c);
		lift += slope * keep * s;
		total += slope * keep;
		lostSlope += slope * (1 - keep);
	}

	// Where rough patches, groups and the wind all pile up, keep the surface from tipping over
	float limit = min(1, 0.85 / max(total, 1e-4));
	return normalize(up * (1 - lift * limit) - tilt * limit);
}

// The fine detail over the waves: the one normal map at two sizes with no simple ratio between them (1 : 0.382),
// drifting different ways, so neither's repeat shows; faded where it's smaller than a pixel, into lostSlope
float3 WaterDetail(float3 p, float3 swell, float time, float footprint, float roughness, sampler2D detailMap,
	inout float lostSlope)
{
	float scaleA = detailScale;
	float scaleB = detailScale * 0.382;
	float keepA = smoothstep(1.5, 4, scaleA / 16 / max(footprint, 1e-4));
	float keepB = smoothstep(1.5, 4, scaleB / 16 / max(footprint, 1e-4));
	// Each axis wrapped by the tile, so the drift keeps its precision and never jumps
	float3 driftA = float3(frac(time * 0.5 / scaleA) * scaleA, 0, 0);
	float3 driftB = float3(frac(time * 0.18 / scaleB) * scaleB, 0, frac(time * 0.24 / scaleB) * scaleB);
	float3 a = triplanarNormal(p + driftA, swell, 1 / scaleA, 0, detailMap);
	float3 b = triplanarNormal(p + driftB, swell, 1 / scaleB, 0.37, detailMap);
	float strength = detailStrength * sqrt(roughness);
	lostSlope += strength * (2 - keepA - keepB) * 0.05;
	return normalize(swell + ((a - swell) * keepA + (b - swell) * keepB) * (strength * 0.75));
}

// The glint's width (1 - smoothness) widened by the slope of waves too small to see
float WaterGlintWidth(float smoothness, float lostSlope)
{
	float width = 1 - smoothness;
	return sqrt(width * width + lostSlope * lostSlope * 0.5);
}

// Schlick's Fresnel for water: how much of the sky the surface reflects, seen along rayDir
float WaterFresnel(float3 rayDir, float3 normal)
{
	return 0.02 + 0.98 * pow(1 - saturate(dot(-rayDir, normal)), 5);
}

// How much foam covers the water over a sea bed depthBelow metres down at p (body frame): the shore's edge, and lines of
// surf that roll in over the shallows (their depth falls as time goes on, so they move to the shore), broken up by noise.
// path is how far the view ray goes through water to the bed: the bed's depth is known only where the ray meets it, so
// seen low across the water that's far from where the ray went in, and the surf showed through clear water as lines
// following the coast (Majeric, 2026-10-07): the foam fades as the path grows
float WaterFoam(float depthBelow, float path, float3 p, float time)
{
	if (depthBelow < 0 || depthBelow > max(surfDepth, foamWidth) * 1.5 || path > 12)
	{
		return 0;
	}

	// The bed is the planet's mesh, so every line of equal depth is a polyline along its triangles: the foam drew them
	// as straight runs and sharp kinks, tens of metres long where the bed is nearly flat (2026-10-29). The depth is
	// warped by a still noise some metres across first; on a flat bed a little depth moves the line a long way, so the
	// straight runs wander most where they were worst, and steep shores barely move
	float warp = (WaterNoise(mul(WaterTwist, p) * 0.08 + 5.3) - 0.5) * 1.4 + (WaterNoise(p * 0.27 + 11.9) - 0.5) * 0.6;
	depthBelow = max(0, depthBelow + warp * foamWidth * 0.9);
	float broken = WaterNoise(p * 0.12 + time * 0.03) * 0.6 + WaterNoise(p * 0.5 - time * 0.05) * 0.4;
	float shore = 1 - smoothstep(foamWidth * 0.3, foamWidth, depthBelow + (broken - 0.5) * foamWidth);
	float x = frac(depthBelow / max(surfSpacing, 0.01) + time * surfSpeed);
	float crest = smoothstep(0, 0.06, x) * (1 - smoothstep(0.06, 0.32, x));
	float surf = crest * (1 - smoothstep(surfDepth * 0.5, surfDepth, depthBelow)) * smoothstep(0.3, 0.6, broken);
	return saturate(shore + surf * 0.85) * (1 - smoothstep(3, 12, path));
}

#endif
