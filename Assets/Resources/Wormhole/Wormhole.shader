Shader "Heliopause/Wormhole"
{
	// The wormhole orbiting Ember (Wormhole.cs): a sphere drawn round it as far as its lens reaches, showing the sky
	// bent round the throat and, through the throat, the other side's sky (WormholeLens.hlsl). No light of its own: what
	// it shows is the stars', the galaxy's, the sun's and Ember's light, bent. Transparent where it bends nothing, so
	// its edge is the sky behind it. No shadow or depth passes: a lens casts no shadow and hides nothing behind its edge.
	Properties
	{
		_Throat ("Throat radius (m)", Float) = 1000
		_Lens ("Lens radius (m)", Float) = 4000
		_GalaxyTex ("Galaxy (set by Wormhole.cs)", 2D) = "black" {}
	}
	SubShader
	{
		Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

		Pass
		{
			Name "Lens"
			Tags { "LightMode" = "UniversalForward" }
			// The far side of the sphere: one fragment a pixel, and still drawn with the camera inside the lens
			Cull Front
			ZWrite Off
			ZTest LEqual
			Blend SrcAlpha OneMinusSrcAlpha

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "WormholeLens.hlsl"

			TEXTURE2D(_GalaxyTex);
			SAMPLER(sampler_GalaxyTex);

			CBUFFER_START(UnityPerMaterial)
				float _Throat;
				float _Lens;
				float4 _GalaxyTex_ST;
				float4x4 _WorldToGalactic;     // this sky's galaxy
				float4x4 _OtherToGalactic;     // the other side's: the galaxy from somewhere else
				float _GalaxyIntensity;
				float4 _EmberDisc;             // direction from the wormhole (xyz), angular radius (w)
				float4 _EmberCentre;
				float4 _EmberLimb;
				float4 _SunDisc;
				float4 _SunColour;
				float4 _FarSunDisc;            // the other side's sun, in the other side's sky
				float4 _FarSunColour;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				return o;
			}

			float3 Galaxy(float3 dir, float4x4 toGalactic)
			{
				float3 g = normalize(mul((float3x3)toGalactic, dir));
				return SAMPLE_TEXTURE2D_LOD(_GalaxyTex, sampler_GalaxyTex, WormholeGalaxyUV(g), 0).rgb * _GalaxyIntensity;
			}

			float3 ThisSky(float3 dir, float pixel)
			{
				float3 sky = Galaxy(dir, _WorldToGalactic) + WormholeStars(dir, 24, 0, pixel);
				sky += WormholeDisc(dir, _SunDisc, _SunColour.rgb, _SunColour.rgb * 0.8, pixel);
				float3 ember = WormholeDisc(dir, _EmberDisc, _EmberCentre.rgb, _EmberLimb.rgb, pixel);
				float onEmber = saturate(dot(ember, 1) * 4);
				return lerp(sky, ember, onEmber);
			}

			float3 OtherSky(float3 dir, float pixel)
			{
				// Nearer the galaxy's heart: its band brighter and bluer, more stars
				float3 sky = Galaxy(dir, _OtherToGalactic) * float3(0.8, 0.95, 1.3) * 1.6 + WormholeStars(dir, 36, 17, pixel) * 1.3;
				return sky + WormholeDisc(dir, _FarSunDisc, _FarSunColour.rgb, _FarSunColour.rgb * 0.7, pixel);
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 eye = _WorldSpaceCameraPos;
				float3 centre = UNITY_MATRIX_M._m03_m13_m23;
				float3 d = normalize(i.positionWS - eye);
				float3 toCentre = centre - eye;
				float along = dot(toCentre, d);
				float3 offset = toCentre - along * d;           // from the ray's nearest point to the centre
				float b = length(offset);
				float3 toward = offset / max(b, 1e-3);

				bool through = b < _Throat && along > 0;
				float turn = through ? WormholeThrough(b, _Throat) : WormholeBend(b, _Throat, _Lens);
				// A ray leading away from the wormhole (the camera inside the lens, looking out) passes nothing
				turn *= along > 0 ? 1 : 0;
				float3 dir = WormholeTurn(d, toward, turn);
				float pixel = length(fwidth(dir));

				if (through)
				{
					return half4(OtherSky(dir, pixel), 1);
				}
				float opacity = saturate(turn / 0.03);
				return half4(ThisSky(dir, pixel), opacity);
			}
			ENDHLSL
		}
	}
}
