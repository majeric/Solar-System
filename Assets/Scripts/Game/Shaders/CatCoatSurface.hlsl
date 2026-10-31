// The cat coat's pattern and dappling (Heliopause/Cat Coat): the maths with nothing of a render pipeline in it. The
// shader declares the properties and calls CatCoatColour. It needs the properties declared before it is included.
#ifndef HELIOPAUSE_CAT_COAT_SURFACE_INCLUDED
#define HELIOPAUSE_CAT_COAT_SURFACE_INCLUDED

// A point of the body (-1..1 across its bounds on each axis) in true proportions: scaled so the longest half-size is 1
float3 CoatUniform(float3 n)
{
	float longest = max(_Extents.x, max(_Extents.y, _Extents.z));
	return n * _Extents.xyz / longest;
}

// The ground's dappling (Humble Abode's terrain, Fair Weather's grass), Lague's noise texture: its channels hold
// crisp flat circles of a few greys at several sizes (a, g) and a cloudy field (b). The grass blends between a
// light and a dark green by the cloudy field, then each circle pulls its spot towards the midway colour: the dots
// you see up close, the bright stylised grass you see at a glance. The coat does exactly the same with its own
// light and dark tones. Sampled on the rest pose from three sides (triplanar), in true proportions
float4 CoatTriplanar(float3 p, float3 normal)
{
	float3 w = pow(abs(normal), 4);
	w /= (w.x + w.y + w.z);
	return tex2D(_NoiseTex, p.yz) * w.x + tex2D(_NoiseTex, p.xz) * w.y + tex2D(_NoiseTex, p.xy) * w.z;
}

// The coat's pattern at a point of the body (-1..1): which colour it takes. Returns weights for (coat, markings,
// third colour, white), summing to 1. Everything comes from the same noise texture as the dapples, so the patches
// and stripes share the grass's shapes: patches are its big cloudy blobs cut at a level; the calico's third
// colour the same blobs from elsewhere in the texture; tabby stripes the cloudy channel stretched along the body,
// which draws its blobs out into ragged bands across it. Only where the white belly and the dark points fall is
// placed by the body's shape, and their edges are ragged with the texture too
float4 CoatPattern(float3 n, float3 normal)
{
	// True proportions (not the -1..1 box, which is three times longer than wide)
	float3 u = CoatUniform(n);
	float4 big = CoatTriplanar(u * _PatchScale * 0.12 + _Seed, normal);
	float4 other = CoatTriplanar(u * _PatchScale * 0.15 + _Seed + 0.37, normal);
	float4 bands = CoatTriplanar(float3(u.x * _StripeFrequency * 0.06, u.y * 0.02, u.z * 0.02) + _Seed + 0.61, normal);

	float patch = big.b;
	float third = other.b;
	// Tabby: ragged bands across the body, and the stripe down the back
	float stripe = smoothstep(0.46, 0.54, bands.r) + saturate((n.z - 0.55) * 4) * 0.8;
	// Points: darker the further out from the body's middle (face, ears, paws, tail)
	float reach = length(n * float3(0.8, 1.6, 1.0)) + (big.r - 0.5) * 0.3;
	float tip = saturate((reach - 0.85) * 3);
	// White: under the belly and low on the legs
	float white = saturate((-n.z - 0.15) * 3 + (big.r - 0.5) * 1.2);

	float markings = max(max(step(1 - _PatchAmount, patch), _Stripes * stripe), _Points * tip);
	float thirdW = step(1 - _ThirdAmount, third) * (1 - markings);
	float whiteW = step(0.5, white) * _Belly;
	float4 w = float4(1, markings, thirdW, 0);
	w.x = saturate(1 - w.y - w.z);
	return lerp(w, float4(0, 0, 0, 1), whiteW);
}

// rest: the rest-pose position, -1..1 across the body's bounds
float3 CoatColour(float3 rest)
{
	float3 u = CoatUniform(rest);
	// The surface's facing on the rest pose, for the triplanar weights
	float3 normal = normalize(cross(ddx(u), ddy(u)));
	float4 noise = CoatTriplanar(u * _NoiseScale + _Seed, normal);
	float4 fine = CoatTriplanar(u * _NoiseScale * 4.3 + _Seed * 1.7, normal);

	// The coat's colour here (patches, stripes, belly, points), its edges broken up by the cloudy field
	float4 w = CoatPattern(rest, normal);
	float3 coat = _ColourA.rgb * w.x + _ColourB.rgb * w.y + _ColourC.rgb * w.z + _White.rgb * w.w;

	// Light and dark tones of it, blended like the grass's two greens, then dotted towards their midpoint
	// (the tone swings well to one side or the other, as the grass's does with height, so the midway dots stand out)
	float3 light = saturate(coat * 1.3 + 0.05);
	float3 dark = coat * 0.6;
	float3 col = lerp(dark, light, smoothstep(0.3, 0.7, noise.r));
	col = lerp(col, (light + dark) * 0.5, noise.a * _Dapple);
	col = lerp(col, light, fine.g * 0.25 * _Dapple);
	return col;
}

#endif
