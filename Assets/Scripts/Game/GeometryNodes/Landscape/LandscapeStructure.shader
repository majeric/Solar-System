// The landscape test scene's buildings: Geometry Nodes' vertex-coloured meshes as HumbleAbode/Structure draws them
// (vertex colours, alpha 0 marks glass, glossier), and at night some windows lit. The graphs give no window data, so
// a window is a cell of the glass about 2.4 m wide and a floor high, in world space; a hash of its cell picks whether
// it's lit and in which light (homes warm, some white, a few cool). _LandscapeNight (0 day, 1 night) is a global set
// by LandscapeDayNight, so it isn't a material property. The URP spike's vertex/fragment port.
Shader "GeometryNodes/Landscape Structure"
{
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.6
		_LitShare ("Share of windows lit at night", Range(0, 1)) = 0.4
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.3
		_WindowWidth ("Window width (m)", Float) = 2.4
		_FloorHeight ("Floor height (m)", Float) = 4.2
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Assets/Rendering/URP/UrpVertexColour.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float _Glossiness, _GlassGlossiness, _LitShare, _WindowStrength, _WindowWidth, _FloorHeight;
		CBUFFER_END

		float _LandscapeNight;
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			float Hash(float3 c)
			{
				return frac(sin(dot(c, float3(127.1, 311.7, 74.7))) * 43758.5453);
			}

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.color = v.color;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float glass = 1 - i.color.a;
				float3 n = normalize(i.normalWS);
				float3 emission = 0;
				if (glass > 0.5 && _LandscapeNight > 0.001)
				{
					// The window's cell: across the wall (whichever horizontal axis it runs along) and by floor
					float along = abs(n.x) > abs(n.z) ? i.positionWS.z : i.positionWS.x;
					float3 cell = float3(floor(along / _WindowWidth), floor(i.positionWS.y / _FloorHeight), floor(dot(i.positionWS.xz, float2(0.013, 0.017))));
					float lit = step(Hash(cell), _LitShare);
					float tint = Hash(cell + 17.3);
					float3 light = tint < 0.6 ? float3(1.0, 0.78, 0.45) : tint < 0.88 ? float3(1.0, 0.95, 0.85) : float3(0.65, 0.8, 1.0);
					emission = light * _WindowStrength * lit * _LandscapeNight;
				}
				return UrpLit(i.positionCS, i.positionWS, n, i.color.rgb, 0, lerp(_Glossiness, _GlassGlossiness, glass), emission, 1, true);
			}
			ENDHLSL
		}

		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }
			ZWrite On
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#include "Assets/Rendering/URP/UrpShadow.hlsl"

			float4 vert(Attributes v) : SV_POSITION
			{
				UNITY_SETUP_INSTANCE_ID(v);
				return ShadowClipPosition(v.positionOS.xyz, v.normalOS);
			}

			half4 frag() : SV_Target
			{
				return 0;
			}
			ENDHLSL
		}

		Pass
		{
			Name "DepthOnly"
			Tags { "LightMode" = "DepthOnly" }
			ZWrite On
			ColorMask R

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4 vert(Attributes v) : SV_POSITION
			{
				UNITY_SETUP_INSTANCE_ID(v);
				return TransformObjectToHClip(v.positionOS.xyz);
			}

			half frag(float4 p : SV_POSITION) : SV_Target
			{
				return p.z;
			}
			ENDHLSL
		}
	}

	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
