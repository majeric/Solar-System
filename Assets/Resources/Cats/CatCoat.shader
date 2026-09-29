Shader "Heliopause/Cat Coat"
{
	// A cat's coat painted in overlapping dapples, like pointillism: the body is filled with soft round dots of
	// random size in 3D, each dot one colour, the later dots overlapping the earlier ones. Which colour a dot takes
	// comes from a coarse field over the body, the coat's pattern: patches (tortoiseshell, calico), tabby stripes
	// round the body, a white belly and socks, darker points at the face, ears, paws and tail. Built from the dots, the
	// pattern reads as fur up close and as the coat from afar, in the same dappled language as the ring's grass.
	// The pattern lives on the cat's rest pose (stored in the mesh's third UV channel by CatCoat.cs), so the markings
	// stay put on the body while it breathes and moves. Rest-pose axes (Quaternius cat): x along the body (head at
	// +x), z up, y across.
	Properties
	{
		_ColourA ("Coat", Color) = (0.86, 0.52, 0.22, 1)
		_ColourB ("Markings", Color) = (0.55, 0.28, 0.10, 1)
		_ColourC ("Third colour (calico)", Color) = (0.12, 0.11, 0.11, 1)
		_White ("White fur", Color) = (0.95, 0.94, 0.91, 1)
		_Centre ("Rest-pose centre", Vector) = (0, 0, 0, 0)
		_Extents ("Rest-pose half size", Vector) = (1, 1, 1, 0)
		_PatchScale ("Patch size (lower: bigger patches)", Float) = 2.2
		_PatchAmount ("Markings share (patches)", Range(0, 1)) = 0
		_ThirdAmount ("Third colour share", Range(0, 1)) = 0
		_Stripes ("Tabby stripes", Range(0, 1)) = 0
		_StripeFrequency ("Stripes along the body", Float) = 7
		_Belly ("White belly and socks", Range(0, 1)) = 0
		_Points ("Dark points", Range(0, 1)) = 0
		_Seed ("Seed", Float) = 0
		_Glossiness ("Smoothness", Range(0, 1)) = 0.15
		[NoScaleOffset] _NoiseTex ("Dappling noise (the terrain's)", 2D) = "grey" {}
		_NoiseScale ("Dapple size (lower: bigger dots)", Float) = 0.35
		_Dapple ("Dappling strength", Range(0, 1.5)) = 1
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		LOD 200

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert addshadow
		#pragma target 3.5

		float4 _ColourA, _ColourB, _ColourC, _White;
		float4 _Centre, _Extents;
		float _PatchScale, _PatchAmount, _ThirdAmount, _Stripes, _StripeFrequency, _Belly, _Points, _Seed;
		half _Glossiness;
		sampler2D _NoiseTex;
		float _NoiseScale, _Dapple;

		struct Input
		{
			float3 rest;   // rest-pose position, -1..1 across the body's bounds
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			o.rest = (v.texcoord2.xyz - _Centre.xyz) / max(_Extents.xyz, 1e-6);
		}

		/// A point of the body (-1..1 across its bounds on each axis) in true proportions: scaled so the longest
		/// half-size is 1
		float3 Uniform(float3 n)
		{
			float longest = max(_Extents.x, max(_Extents.y, _Extents.z));
			return n * _Extents.xyz / longest;
		}

		// The ground's dappling (Humble Abode's terrain, Fair Weather's grass), Lague's noise texture: its channels hold
		// crisp flat circles of a few greys at several sizes (a, g) and a cloudy field (b). The grass blends between a
		// light and a dark green by the cloudy field, then each circle pulls its spot towards the midway colour: the dots
		// you see up close, the bright stylised grass you see at a glance. The coat does exactly the same with its own
		// light and dark tones. Sampled on the rest pose from three sides (triplanar), in true proportions
		float4 Triplanar(float3 p, float3 normal)
		{
			float3 w = pow(abs(normal), 4);
			w /= (w.x + w.y + w.z);
			return tex2D(_NoiseTex, p.yz) * w.x + tex2D(_NoiseTex, p.xz) * w.y + tex2D(_NoiseTex, p.xy) * w.z;
		}

		/// The coat's pattern at a point of the body (-1..1): which colour it takes. Returns weights for (coat, markings,
		/// third colour, white), summing to 1. Everything comes from the same noise texture as the dapples, so the patches
		/// and stripes share the grass's shapes: patches are its big cloudy blobs cut at a level; the calico's third
		/// colour the same blobs from elsewhere in the texture; tabby stripes the cloudy channel stretched along the body,
		/// which draws its blobs out into ragged bands across it. Only where the white belly and the dark points fall is
		/// placed by the body's shape, and their edges are ragged with the texture too
		float4 Pattern(float3 n, float3 normal)
		{
			// True proportions (not the -1..1 box, which is three times longer than wide)
			float3 u = Uniform(n);
			float4 big = Triplanar(u * _PatchScale * 0.12 + _Seed, normal);
			float4 other = Triplanar(u * _PatchScale * 0.15 + _Seed + 0.37, normal);
			float4 bands = Triplanar(float3(u.x * _StripeFrequency * 0.06, u.y * 0.02, u.z * 0.02) + _Seed + 0.61, normal);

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

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float3 u = Uniform(IN.rest);
			// The surface's facing on the rest pose, for the triplanar weights
			float3 normal = normalize(cross(ddx(u), ddy(u)));
			float4 noise = Triplanar(u * _NoiseScale + _Seed, normal);
			float4 fine = Triplanar(u * _NoiseScale * 4.3 + _Seed * 1.7, normal);

			// The coat's colour here (patches, stripes, belly, points), its edges broken up by the cloudy field
			float4 w = Pattern(IN.rest, normal);
			float3 coat = _ColourA.rgb * w.x + _ColourB.rgb * w.y + _ColourC.rgb * w.z + _White.rgb * w.w;

			// Light and dark tones of it, blended like the grass's two greens, then dotted towards their midpoint
			// (the tone swings well to one side or the other, as the grass's does with height, so the midway dots stand out)
			float3 light = saturate(coat * 1.3 + 0.05);
			float3 dark = coat * 0.6;
			float3 col = lerp(dark, light, smoothstep(0.3, 0.7, noise.r));
			col = lerp(col, (light + dark) * 0.5, noise.a * _Dapple);
			col = lerp(col, light, fine.g * 0.25 * _Dapple);
			o.Albedo = col;
			o.Smoothness = _Glossiness;
			o.Metallic = 0;
		}
		ENDCG
	}
	FallBack "Diffuse"
}
