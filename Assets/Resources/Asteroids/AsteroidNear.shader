Shader "Celestial/Asteroid Near"
{
	// A rock near the ship made real (AsteroidProxy): an ordinary renderer, the same look as the belt's instanced rocks
	// ("Celestial/Asteroid") so the handover doesn't show, but taking every real light (the sun with its shadows, the
	// flashlight, the ship's lights, the companion star's faint red) and casting shadows.
	Properties
	{
		_Tint ("Tint", Color) = (0.46, 0.44, 0.42, 1)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

		Pass
		{
			Tags { "LightMode" = "ForwardBase" }

			CGPROGRAM
			#pragma vertex vertLit
			#pragma fragment frag
			#pragma target 3.5
			#pragma multi_compile_fwdbase
			#include "AsteroidNearLit.cginc"

			fixed4 frag(v2f i) : SV_Target
			{
				UNITY_LIGHT_ATTENUATION(attenuation, i, i.worldPos);
				return fixed4(i.albedo * AsteroidSunLight(i.worldPos, normalize(i.normal)) * attenuation, 1);
			}
			ENDCG
		}

		Pass
		{
			Tags { "LightMode" = "ForwardAdd" }
			Blend One One
			ZWrite Off

			CGPROGRAM
			#pragma vertex vertLit
			#pragma fragment frag
			#pragma target 3.5
			#pragma multi_compile_fwdadd_fullshadows
			#include "AsteroidNearLit.cginc"

			fixed4 frag(v2f i) : SV_Target
			{
				UNITY_LIGHT_ATTENUATION(attenuation, i, i.worldPos);
				float3 toLight = normalize(UnityWorldSpaceLightDir(i.worldPos));
				float diffuse = saturate(dot(normalize(i.normal), toLight));
				return fixed4(i.albedo * _LightColor0.rgb * diffuse * attenuation, 1);
			}
			ENDCG
		}

		Pass
		{
			Tags { "LightMode" = "ShadowCaster" }

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 3.5
			#pragma multi_compile_shadowcaster
			#include "UnityCG.cginc"

			struct v2fShadow
			{
				V2F_SHADOW_CASTER;
			};

			v2fShadow vert(appdata_base v)
			{
				v2fShadow o;
				TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
				return o;
			}

			float4 frag(v2fShadow i) : SV_Target
			{
				SHADOW_CASTER_FRAGMENT(i)
			}
			ENDCG
		}
	}
}
