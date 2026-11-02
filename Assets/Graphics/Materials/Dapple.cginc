// The dapple (Majeric, 2026-10-01: "noise and circles layered"; 2026-10-07: leaves, so a wood's colours mix): Lague's
// noise (his Earth Noise texture, read triplanar) lightening and deepening a colour, and over it a scatter of circles, a
// jittered grid of cells each with a circle of its own size and a small shift in shade and hue, so an orange leaf colour
// mottles into reds and yellows and a green into yellower and bluer greens. Shared by GeometryNodes/Dappled and
// FairWeather/Instanced. The circles fade where a pixel spans much of a cell, so far surfaces don't shimmer.
#ifndef HELIOPAUSE_DAPPLE_INCLUDED
#define HELIOPAUSE_DAPPLE_INCLUDED

sampler2D _NoiseTex;
#ifndef DAPPLE_PROPERTIES_DECLARED
float _NoiseScale, _NoiseScale2, _Dapple, _DotSize, _DotShade, _DotHue, _DotCover;
#endif

float4 DappleTriplanar(float3 p, float3 n, float scale)
{
	float3 w = n * n;
	w /= max(dot(w, 1), 1e-5);
	return tex2D(_NoiseTex, p.zy * scale) * w.x + tex2D(_NoiseTex, p.xz * scale) * w.y + tex2D(_NoiseTex, p.xy * scale) * w.z;
}

float DappleHash(float2 c, float salt)
{
	return frac(sin(dot(c, float2(127.1, 311.7)) + salt * 74.7) * 43758.5453);
}

// A colour turned about the grey axis by angle (radians): small turns shift a hue without changing its weight
float3 DappleHue(float3 c, float angle)
{
	const float3 k = float3(0.57735, 0.57735, 0.57735);
	float s = sin(angle), co = cos(angle);
	return c * co + cross(k, c) * s + k * dot(k, c) * (1 - co);
}

// The circle over p (in cells): its shade and hue shifts and how much of it covers p (0 off any circle)
float3 DappleCircle(float2 p)
{
	float2 cell = floor(p);
	float3 best = 0;
	for (int j = -1; j <= 1; j++)
	for (int i = -1; i <= 1; i++)
	{
		float2 c = cell + float2(i, j);
		if (DappleHash(c, 4) > _DotCover) continue;
		float2 centre = c + float2(DappleHash(c, 1), DappleHash(c, 2));
		float radius = lerp(0.35, 0.75, DappleHash(c, 3));
		float d = length(p - centre);
		float cover = 1 - smoothstep(radius - 0.06, radius + 0.06, d);
		if (cover > best.z) best = float3(DappleHash(c, 5) * 2 - 1, DappleHash(c, 6) * 2 - 1, cover);
	}

	return best;
}

// The colour dappled at p (metres, in a frame that doesn't move under the surface) facing n
float3 Dapple(float3 colour, float3 p, float3 n)
{
	float4 noise = DappleTriplanar(p, n, _NoiseScale);
	float4 noise2 = DappleTriplanar(p, n, _NoiseScale2);
	colour *= 1 + ((noise.b - 0.5) * 2 + (noise2.r - 0.5)) * _Dapple;

	// The circles, on the plane the surface faces most
	float3 a = abs(n);
	float2 plane = (a.y > a.x && a.y > a.z ? p.xz : a.x > a.z ? p.zy : p.xy) / max(_DotSize, 0.01);
	float3 dot3 = DappleCircle(plane);
	float span = length(fwidth(plane));
	dot3.z *= 1 - smoothstep(0.35, 0.9, span);
	float3 dotted = DappleHue(colour * (1 + dot3.x * _DotShade), dot3.y * _DotHue * 6.2832);
	return lerp(colour, saturate(dotted), dot3.z);
}

#endif
