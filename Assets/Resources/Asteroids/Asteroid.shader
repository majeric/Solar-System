Shader "Celestial/Asteroid"
{
	// The belt's rocks, thousands at a time: flat-shaded low-poly stone, each face its own shade (the mesh's vertex
	// colours), each rock its own tint, lit only by the sun from its real direction. Drawn with indirect instanced draws
	// from the buffer the compute shader fills (AsteroidBelt.compute, AsteroidCommon.cginc). The rocks near the ship,
	// made real, use "Celestial/Asteroid Near" instead, which takes every light and casts shadows.
	Properties
	{
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

		Pass
		{
			Tags { "LightMode" = "ForwardBase" }

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 4.5
			#pragma multi_compile_fwdbase
			#include "UnityCG.cginc"
			#include "AutoLight.cginc"
			#include "AsteroidCommon.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float3 normal : NORMAL;
				float4 colour : COLOR;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float3 worldPos : TEXCOORD0;
				float3 normal : TEXCOORD1;
				float3 albedo : TEXCOORD2;
				SHADOW_COORDS(3)
			};

			v2f vert(appdata v, uint instanceID : SV_InstanceID)
			{
				float3 worldPos, worldNormal, tint;
				AsteroidTransform(v.vertex.xyz, v.normal, instanceID, worldPos, worldNormal, tint);
				v2f o;
				o.pos = UnityWorldToClipPos(worldPos);
				o.worldPos = worldPos;
				o.normal = worldNormal;
				o.albedo = tint * v.colour.rgb;
				// Shadows from the real rocks and the ship fall on the drawn ones (near camera only; the far camera draws
				// with none). Written out by hand: Unity's TRANSFER_SHADOW reads the object's own matrix on some platforms,
				// and the instanced rocks have none
				#if defined(SHADOWS_SCREEN)
					#if defined(UNITY_NO_SCREENSPACE_SHADOWS)
						o._ShadowCoord = mul(unity_WorldToShadow[0], float4(worldPos, 1));
					#else
						o._ShadowCoord = ComputeScreenPos(o.pos);
					#endif
				#endif
				return o;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				float3 normal = normalize(i.normal);
				float shadow = SHADOW_ATTENUATION(i);
				return fixed4(i.albedo * AsteroidSunLight(i.worldPos, normal) * shadow, 1);
			}
			ENDCG
		}

		// Depth only, for the cameras' depth textures: the planet effects read them, so an atmosphere or an ocean stops
		// at a rock in front of it, and the far camera's depth reaches the near camera's effects (CameraSplit). The draws
		// cast no shadows (the belt sets ShadowCastingMode.Off), so this is never drawn into a shadow map.
		Pass
		{
			Tags { "LightMode" = "ShadowCaster" }

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 4.5
			#pragma multi_compile_shadowcaster
			#include "UnityCG.cginc"
			#include "AsteroidCommon.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float3 normal : NORMAL;
			};

			float4 vert(appdata v, uint instanceID : SV_InstanceID) : SV_POSITION
			{
				float3 worldPos, worldNormal, tint;
				AsteroidTransform(v.vertex.xyz, v.normal, instanceID, worldPos, worldNormal, tint);
				return UnityApplyLinearShadowBias(UnityWorldToClipPos(worldPos));
			}

			float4 frag() : SV_Target
			{
				return 0;
			}
			ENDCG
		}
	}
}
