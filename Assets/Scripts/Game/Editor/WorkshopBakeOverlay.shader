// One of the layout bake's whole-planet maps laid over the Planet Workshop's globe (WorkshopBakeOverlay). The map is in
// the sphere grid's projection (SphereGrid.MapPoint: u 0.5 is longitude 0, the planet's +z, longitude 90 east is +x;
// v 0 is the south pole), found per pixel from the direction out of the planet's centre, so the sphere it is drawn on
// can be coarse. Drawn over the terrain whatever its height, as a picture of the plan, not a thing on the ground
Shader "Hidden/Heliopause/Workshop Bake Overlay"
{
	Properties
	{
		_MainTex ("Map", 2D) = "white" {}
		_Opacity ("Opacity", Range(0, 1)) = 0.7
	}
	SubShader
	{
		Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" }
		Pass
		{
			Name "Overlay"
			Tags { "LightMode" = "SRPDefaultUnlit" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off
			ZTest Always
			Cull Back

			HLSLPROGRAM
			#pragma vertex Vert
			#pragma fragment Frag
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

			TEXTURE2D(_MainTex);
			SAMPLER(sampler_MainTex);

			CBUFFER_START(UnityPerMaterial)
				float4 _MainTex_ST;
				float _Opacity;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 direction : TEXCOORD0;
			};

			Varyings Vert(Attributes input)
			{
				Varyings output;
				output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
				output.direction = input.positionOS.xyz;
				return output;
			}

			half4 Frag(Varyings input) : SV_Target
			{
				float3 d = normalize(input.direction);
				float2 uv = float2(0.5 + atan2(d.x, d.z) / (2 * PI), 0.5 + asin(clamp(d.y, -1, 1)) / PI);
				// (the top mip only: the longitude's jump at the back of the planet would pick a blurred one along that line)
				half3 colour = SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb;
				return half4(colour, _Opacity);
			}
			ENDHLSL
		}
	}
}
