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
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert
		#pragma target 3.5
		#include "Assets/Graphics/Materials/Dapple.cginc"

		half _Glossiness, _GlassGlossiness;

		struct Input
		{
			float4 color : COLOR;
			float3 dapplePos;
			float3 dappleNormal;
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			// The object's own frame, scaled to metres (the object's scale, its matrix's first column)
			float scale = length(unity_ObjectToWorld._m00_m10_m20);
			o.dapplePos = v.vertex.xyz * scale;
			o.dappleNormal = v.normal;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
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
