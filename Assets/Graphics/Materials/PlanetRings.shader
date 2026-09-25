Shader "Celestial/Planet Rings"
{
	// Flat ring system around a planet. Radial bands come from layered 1D noise over the ring's radius (with a
	// Cassini-style gap), lit from either side by the sun, and darkened where the planet blocks the sunlight.
	// Mesh UV x = radius from the inner (0) to the outer (1) edge. The ring writes depth (alpha tested) so the gas
	// giant's envelope, drawn afterwards from the depth texture, stops at the ring instead of painting over it.
	Properties
	{
		_Color ("Orbit line colour", Color) = (0.9, 0.8, 0.6, 1)
		_InnerColour ("Inner colour", Color) = (0.55, 0.5, 0.45, 1)
		_OuterColour ("Outer colour", Color) = (0.95, 0.85, 0.65, 1)
		_Opacity ("Opacity", Range(0, 1)) = 0.85
		_GapPosition ("Gap position (0-1 across the ring)", Range(0, 1)) = 0.62
		_GapWidth ("Gap width", Range(0, 0.2)) = 0.035
		_BandSeed ("Band seed", Float) = 3
		_Brightness ("Brightness", Float) = 1.1
	}
	SubShader
	{
		Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }

		CGINCLUDE
		#include "UnityCG.cginc"

		float4 _InnerColour, _OuterColour;
		float _Opacity, _GapPosition, _GapWidth, _BandSeed, _Brightness;

		float hash1(float n)
		{
			return frac(sin(n * 127.1 + _BandSeed * 311.7) * 43758.5453);
		}

		float noise1(float x)
		{
			float i = floor(x);
			float f = frac(x);
			return lerp(hash1(i), hash1(i + 1), f * f * (3 - 2 * f));
		}

		// Ring density at a radius (0 = inner edge, 1 = outer edge)
		float ringDensity(float r)
		{
			float bands = noise1(r * 12) * 0.5 + noise1(r * 45) * 0.3 + noise1(r * 160) * 0.2;
			float density = saturate(bands * 1.4 - 0.1);
			// Fade in and out at the edges, thinner towards the inner edge
			density *= smoothstep(0, 0.06, r) * smoothstep(1, 0.9, r) * lerp(0.45, 1, saturate(r * 1.6));
			// The gap
			density *= 1 - (1 - smoothstep(0, _GapWidth, abs(r - _GapPosition))) * 0.95;
			return density * _Opacity;
		}
		ENDCG

		Pass
		{
			Tags { "LightMode" = "ForwardBase" }
			Cull Off
			ZWrite On
			Blend SrcAlpha OneMinusSrcAlpha

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float3 planetCentre;
			float planetRadius;
			float3 dirToSun;

			struct v2f
			{
				float4 pos : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 worldPos : TEXCOORD1;
				float3 worldNormal : TEXCOORD2;
			};

			v2f vert(appdata_base v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.texcoord.xy;
				o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
				o.worldNormal = UnityObjectToWorldNormal(v.normal);
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				float density = ringDensity(i.uv.x);
				clip(density - 0.02);

				float3 colour = lerp(_InnerColour.rgb, _OuterColour.rgb, i.uv.x);
				colour *= 0.75 + noise1(i.uv.x * 90 + 7) * 0.5;

				// Sunlight: the ring is thin, so light passes through; lit side bright, far side dimmer
				float facing = abs(dot(normalize(i.worldNormal), dirToSun));
				float light = 0.25 + 0.75 * sqrt(facing);

				// Planet shadow: does the ray from this point towards the sun hit the planet?
				float3 toCentre = planetCentre - i.worldPos;
				float along = dot(toCentre, dirToSun);
				float3 closest = toCentre - dirToSun * along;
				float shadow = along > 0 ? smoothstep(planetRadius * 0.97, planetRadius * 1.03, length(closest)) : 1;
				light *= lerp(0.06, 1, shadow);

				return float4(colour * light * _Brightness, saturate(density));
			}
			ENDCG
		}

		// Depth (and shadows) for the alpha-tested ring, so post effects see it in the depth texture
		Pass
		{
			Tags { "LightMode" = "ShadowCaster" }
			Cull Off
			ZWrite On

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_shadowcaster

			struct v2f
			{
				V2F_SHADOW_CASTER;
				float2 uv : TEXCOORD1;
			};

			v2f vert(appdata_base v)
			{
				v2f o;
				TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
				o.uv = v.texcoord.xy;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				clip(ringDensity(i.uv.x) - 0.3);
				SHADOW_CASTER_FRAGMENT(i)
			}
			ENDCG
		}
	}
}
