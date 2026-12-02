// The wormhole's lens (Wormhole.cs, Wormhole.shader): where a ray from the camera goes once it has passed the
// wormhole, and what sky it then sees. Modelled on the look of Interstellar's wormhole (James, von Tunzelmann, Franklin
// and Thorne 2015, "Visualizing Interstellar's Wormhole"): a ray passing outside the throat is bent round it and sees
// this sky, ever more strongly near the throat (Einstein rings, the whole sky folded into a thin band); a ray inside
// the throat goes through and sees the other side's sky, straight on at the centre and the whole of it wrapped into
// the rim. Not a solution of the geodesic equations: a curve with the same features, cheap enough for one sphere.
#ifndef HELIOPAUSE_WORMHOLE_LENS_INCLUDED
#define HELIOPAUSE_WORMHOLE_LENS_INCLUDED

#define WORMHOLE_PI 3.14159265

// The ray d turned by angle towards the unit direction toward (perpendicular to d)
float3 WormholeTurn(float3 d, float3 toward, float angle)
{
	return d * cos(angle) + toward * sin(angle);
}

// How far a ray passing this sky's side of the throat is bent (radians), at impact parameter b from the centre
// (throat a, lens radius lens): without limit near the throat, and eased to nothing at the lens's edge so the sphere
// drawn has no seam with the sky behind it
float WormholeBend(float b, float a, float lens)
{
	float bend = 1.2 * a * a / (b * max(b - 0.8 * a, 1e-3 * a));
	float taper = saturate(1 - pow(saturate(b / lens), 4));
	return bend * taper;
}

// How far a ray through the throat turns on the other side (radians): none at the centre, half a turn at the rim, so
// the whole of the other sky shows in the disc
float WormholeThrough(float b, float a)
{
	return WORMHOLE_PI * saturate(b / a);
}

float3 WormholeHash(float3 p)
{
	p = frac(p * float3(0.1031, 0.1030, 0.0973));
	p += dot(p, p.yxz + 33.33);
	return frac((p.xxy + p.yxx) * p.zyx);
}

// Points of starlight on a grid of cells round the sky: density cells across a radius, about half of them holding a
// star. pixel is the angle one pixel covers, so a star stays a pixel or two across however the lens stretches the sky
float3 WormholeStars(float3 dir, float density, float seed, float pixel)
{
	float3 p = dir * density;
	float3 cell = floor(p);
	float3 h = WormholeHash(cell + seed);
	if (h.y > 0.5)
	{
		return 0;
	}
	float3 star = normalize(cell + 0.2 + 0.6 * h);
	float angle = length(cross(dir, star));
	float size = clamp(pixel, 1e-5, 0.02);
	float brightness = pow(h.x, 6) * 1.6 + 0.08;
	float3 tint = lerp(float3(1.0, 0.82, 0.7), float3(0.75, 0.85, 1.0), h.z);
	return tint * brightness * exp(-angle * angle / (size * size));
}

// A star's disc (the sun, Ember) seen in direction dir: its centre colour darkening to its limb's, its edge eased over
// a pixel. disc: its direction (xyz) and angular radius (w)
float3 WormholeDisc(float3 dir, float4 disc, float3 centre, float3 limb, float pixel)
{
	float angle = acos(clamp(dot(dir, disc.xyz), -1, 1));
	float r = disc.w;
	float inside = saturate((r - angle) / max(pixel, 1e-6));
	float mu = sqrt(saturate(1 - (angle / r) * (angle / r)));
	return lerp(limb, centre, mu) * inside;
}

// A direction in the galaxy texture's equirectangular layout (as Celestial/Galaxy reads it)
float2 WormholeGalaxyUV(float3 galactic)
{
	float lon = atan2(galactic.x, galactic.z);
	float lat = asin(clamp(galactic.y, -1, 1));
	return float2(lon / (2 * WORMHOLE_PI) + 0.5, lat / WORMHOLE_PI + 0.5);
}

#endif
