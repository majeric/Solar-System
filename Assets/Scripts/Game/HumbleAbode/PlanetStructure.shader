Shader "HumbleAbode/Structure"
{
	// Buildings and street furniture on a planet: the building grammar's vertex colours (alpha 0 marks glass), the
	// URP spike's vertex/fragment port of the surface shader. See the main branch for the notes.
	// Two ways to light windows at night. A material given its own _ToSun and _PlanetCentre (LandmarkBuilder, the
	// railway, the elevator's pad) reads the grammar's coding: uv.x under a half lit, uv.y the light. One without
	// (GeometryOutput.DefaultMaterial, which draws the world kit's buildings on Humble Abode and Fair Weather) takes
	// night from StructureNight.cs's globals and picks lit windows by cell, as the Landscape scene does
	// (StructureWindows.hlsl): Geometry Nodes meshes carry no window data.
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
		_WindowLight ("Window light", Color) = (1.0, 0.78, 0.45, 1)
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.4
		_KitLitShare ("Kit buildings: share of windows lit at night", Range(0, 1)) = 0.4
		_KitWindowWidth ("Kit buildings: window width (m)", Float) = 2.4
		_KitStorey ("Kit buildings: storey height (m)", Float) = 3.1
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
		[HideInInspector] _LevelFade ("Level fade", Vector) = (0, 0, 0, 0)
		[HideInInspector] _NearTo ("Drawn to (m, 0 everywhere)", Float) = 0
		[HideInInspector] _PlanetCentre ("Planet centre", Vector) = (0, 0, 0, 0)
		[HideInInspector] _ToSun ("Direction to the sun", Vector) = (0, 0, 0, 0)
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
		#include "Assets/Rendering/URP/StructureWindows.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float _Glossiness, _GlassGlossiness, _WindowStrength, _Appear, _NearTo, _KitLitShare, _KitWindowWidth, _KitStorey;
			float4 _WindowLight, _PlanetCentre, _ToSun, _LevelFade;
		CBUFFER_END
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
				float2 uv : TEXCOORD2;
				float2 level : TEXCOORD3;
				float3 positionOS : TEXCOORD4;
				float4 normalSeed : TEXCOORD5;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.level = LevelKeep(_LevelFade);
				o.positionCS = LevelVertex(o.level, o.positionCS);
				o.color = v.color;
				o.uv = v.uv0;
				// The kit's parts stand upright in their own space: their windows are cut by storey and across the wall there
				o.positionOS = v.positionOS.xyz;
				o.normalSeed = float4(v.normalOS, StructureSeed());
				return o;
			}

			float Night(float3 positionWS)
			{
				if (dot(_ToSun.xyz, _ToSun.xyz) < 0.5)
				{
					return 0;
				}
				float3 up = normalize(positionWS - _PlanetCentre.xyz);
				return saturate((0.08 - dot(up, _ToSun.xyz)) * 5);
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AppearClip(InstanceAppear(_Appear), i.positionCS);
				LevelClip(i.level, i.positionCS);
				NearClip(_NearTo, i.positionWS, i.positionCS);
				float glass = 1 - i.color.a;
				float3 n = normalize(i.normalWS);
				float3 emission;
				if (dot(_ToSun.xyz, _ToSun.xyz) > 0.5)
				{
					float3 light = i.uv.y < 0.25 ? _WindowLight.rgb : i.uv.y < 0.5 ? float3(1.0, 0.62, 0.30)
						: i.uv.y < 0.75 ? float3(1.0, 0.96, 0.88) : float3(0.62, 0.80, 1.0);
					emission = light * _WindowStrength * step(i.uv.x, 0.5) * glass * Night(i.positionWS);
				}
				else
				{
					// Only window glass (alpha under 0.02: a railing's or a pool's glass is a touch above) on a wall, not a
					// roof light or a glasshouse roof; each building lights its own share, some few windows, some most
					emission = 0;
					float night = StructureNight(i.positionWS);
					if (night > 0.001 && i.color.a < 0.02 && abs(dot(n, StructureUp(i.positionWS))) < 0.5)
					{
						// Rounded: the seed arrives interpolated, a hair off a whole number and differently at each pixel, and
						// the hash turns that hair into speckle
						float seed = round(i.normalSeed.w);
						float share = _KitLitShare * (0.35 + 1.3 * StructureHash(float3(seed, 3.1, 7.7)));
						emission = WindowCellLight(i.positionOS, i.normalSeed.xyz, _KitWindowWidth, _KitStorey, seed, share) * _WindowStrength * night;
					}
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
				return LevelCast(LevelKeep(_LevelFade), ShadowClipPosition(v.positionOS.xyz, v.normalOS));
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

			struct DepthVaryings
			{
				float4 positionCS : SV_POSITION;
				float2 level : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			DepthVaryings vert(Attributes v)
			{
				DepthVaryings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.level = LevelKeep(_LevelFade);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = LevelVertex(o.level, TransformWorldToHClip(o.positionWS));
				return o;
			}

			half frag(DepthVaryings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AppearClip(InstanceAppear(_Appear), i.positionCS);
				LevelClip(i.level, i.positionCS);
				NearClip(_NearTo, i.positionWS, i.positionCS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
