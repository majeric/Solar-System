// Geometry Nodes' vertex-coloured meshes, dappled (Majeric, 2026-10-01: "noise and circles layered"): the default
// material's look (HumbleAbode/Structure: vertex colours, alpha 0 marks glass) with the dapple (Dapple.cginc: Lague's
// noise and a scatter of circles), read in the object's own frame in metres, so it stays on the object as a planet
// turns and the floating origin moves (in world space it slid over the ruins on Humble Abode, 2026-10-08). Glass is
// left clean. For plants (more hue jitter: an orange leaf colour mottles into reds and yellows) and earthen walls.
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
		// How much of it has appeared (0-1): streamed in, it dissolves in over a second or two (Appear.cs)
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
		// On: the mesh's second uv's x is how much of it covers the ground (1 whole, 0 none), and where it falls the
		// surface breaks up by the noise into what it lies on (a riverbed thinning into the grass of its banks)
		[Toggle] _EdgeFade ("Ragged edge from uv2.x", Float) = 0
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert
		#pragma target 3.5
		#include "Assets/Graphics/Materials/Dapple.cginc"

		half _Glossiness, _GlassGlossiness, _Appear, _EdgeFade;

		struct Input
		{
			float4 color : COLOR;
			float3 dapplePos;
			float3 dappleNormal;
			float4 screenPos;
			float cover;
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			// The object's own frame, scaled to metres (the object's scale, its matrix's first column)
			float scale = length(unity_ObjectToWorld._m00_m10_m20);
			o.dapplePos = v.vertex.xyz * scale;
			o.dappleNormal = v.normal;
			o.cover = v.texcoord1.x;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			if (_Appear < 0.999)
			{
				// The same interleaved-gradient dither as HumbleAbode/Structure's
				float2 pixel = floor(IN.screenPos.xy / max(IN.screenPos.w, 1e-5) * _ScreenParams.xy);
				clip(_Appear - frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.0001);
			}

			if (_EdgeFade > 0.5 && IN.cover < 0.999)
			{
				// Broken by the noise, read where the dapple is (so it stays put on the ground), coarse and fine together
				float n = DappleTriplanar(IN.dapplePos, normalize(IN.dappleNormal), 0.9).g * 0.6 + DappleTriplanar(IN.dapplePos, normalize(IN.dappleNormal), 3.1).b * 0.4;
				clip(IN.cover - n);
			}

			float glass = 1 - IN.color.a;
			float3 colour = Dapple(IN.color.rgb, IN.dapplePos, normalize(IN.dappleNormal));
			o.Albedo = lerp(colour, IN.color.rgb, glass);
			o.Smoothness = lerp(_Glossiness, _GlassGlossiness, glass);
			o.Metallic = 0;
		}
		ENDCG
	}

	FallBack "Diffuse"
}
