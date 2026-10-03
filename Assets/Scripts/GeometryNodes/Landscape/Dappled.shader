// Geometry Nodes' vertex-coloured meshes, dappled (Majeric, 2026-10-01: "noise and circles layered"): the default
// material's look (HumbleAbode/Structure: vertex colours, alpha 0 marks glass) with Lague's noise dapple (his Earth
// Noise texture read in world space, lightening and deepening the colour), and over it a scatter of circles: a
// jittered grid of cells, each with a circle of its own size and a small shift in shade and hue. Glass is left
// clean. For plants (more hue jitter: an orange leaf colour mottles into reds and yellows) and earthen walls (stucco).
Shader "GeometryNodes/Dappled"
{
	Properties
	{
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale ("Noise Scale (per m)", Float) = 0.4
		_NoiseScale2 ("Noise Scale 2 (per m)", Float) = 1.6
		_Dapple ("Noise Dapple", Range(0, 0.6)) = 0.18
		_DotSize ("Circle Cell (m)", Float) = 0.35
		_DotShade ("Circle Shade Shift", Range(0, 0.6)) = 0.14
		_DotHue ("Circle Hue Shift", Range(0, 0.3)) = 0.04
		_DotCover ("Circle Cover", Range(0, 1)) = 0.7
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.5

		sampler2D _NoiseTex;
		float _NoiseScale, _NoiseScale2, _Dapple, _DotSize, _DotShade, _DotHue, _DotCover;
		half _Glossiness, _GlassGlossiness;

		struct Input
		{
			float4 color : COLOR;
			float3 worldPos;
			float3 worldNormal;
		};

		float4 Triplanar(float3 p, float3 n, float scale)
		{
			float3 w = n * n;
			w /= max(dot(w, 1), 1e-5);
			return tex2D(_NoiseTex, p.zy * scale) * w.x + tex2D(_NoiseTex, p.xz * scale) * w.y + tex2D(_NoiseTex, p.xy * scale) * w.z;
		}

		float Hash(float2 c, float salt)
		{
			return frac(sin(dot(c, float2(127.1, 311.7)) + salt * 74.7) * 43758.5453);
		}

		// A colour turned about the grey axis by angle (radians): small turns shift a hue without changing its weight
		float3 Hue(float3 c, float angle)
		{
			const float3 k = float3(0.57735, 0.57735, 0.57735);
			float s = sin(angle), co = cos(angle);
			return c * co + cross(k, c) * s + k * dot(k, c) * (1 - co);
		}

		// The circle over p (in cells): its shade and hue shifts and how much of it covers p (0 off any circle)
		float3 Circle(float2 p)
		{
			float2 cell = floor(p);
			float3 best = 0;
			for (int j = -1; j <= 1; j++)
			for (int i = -1; i <= 1; i++)
			{
				float2 c = cell + float2(i, j);
				if (Hash(c, 4) > _DotCover) continue;
				float2 centre = c + float2(Hash(c, 1), Hash(c, 2));
				float radius = lerp(0.35, 0.75, Hash(c, 3));
				float d = length(p - centre);
				float cover = 1 - smoothstep(radius - 0.06, radius + 0.06, d);
				if (cover > best.z) best = float3(Hash(c, 5) * 2 - 1, Hash(c, 6) * 2 - 1, cover);
			}

			return best;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float glass = 1 - IN.color.a;
			float3 n = normalize(IN.worldNormal);
			float3 colour = IN.color.rgb;

			// Lague's noise dapple: lighter and deeper by the coarse noise, eased by the fine
			float4 noise = Triplanar(IN.worldPos, n, _NoiseScale);
			float4 noise2 = Triplanar(IN.worldPos, n, _NoiseScale2);
			float shade = 1 + ((noise.b - 0.5) * 2 + (noise2.r - 0.5)) * _Dapple;
			colour *= shade;

			// The circles, on the plane the surface faces most
			float3 a = abs(n);
			float2 plane = a.y > a.x && a.y > a.z ? IN.worldPos.xz : a.x > a.z ? IN.worldPos.zy : IN.worldPos.xy;
			float3 dot3 = Circle(plane / max(_DotSize, 0.01));
			float3 dotted = Hue(colour * (1 + dot3.x * _DotShade), dot3.y * _DotHue * 6.2832);
			colour = lerp(colour, saturate(dotted), dot3.z);

			o.Albedo = lerp(colour, IN.color.rgb, glass);
			o.Smoothness = lerp(_Glossiness, _GlassGlossiness, glass);
			o.Metallic = 0;
		}
		ENDCG
	}

	FallBack "Diffuse"
}
