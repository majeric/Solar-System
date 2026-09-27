Shader "Celestial/Sun Corona"
{
	// Stylised corona on a camera-facing quad centred on the sun: fine rays streaming out from the limb
	// (noise around the circle, so there is no seam, drifting outwards over time) over a soft warm halo.
	// UVs run -1..1 across the quad; the quad spans _Extent sun radii from the centre. Additive and HDR,
	// so the bloom effect adds to the glow.
	Properties
	{
		_Color ("Orbit line colour", Color) = (1, 0.8, 0.3, 1)
		_Colour ("Ray colour", Color) = (1, 0.72, 0.38, 1)
		_HaloColour ("Halo colour", Color) = (1, 0.55, 0.25, 1)
		_Extent ("Quad half-size in sun radii", Float) = 3.2
		_RayIntensity ("Ray intensity (HDR)", Float) = 3
		_RayLength ("Ray falloff (higher = shorter)", Float) = 2.2
		_RayDetail ("Ray count", Float) = 60
		_HaloIntensity ("Halo intensity (HDR)", Float) = 1.6
		_HaloFalloff ("Halo falloff (higher = tighter)", Float) = 2.5
		_Speed ("Flow speed", Float) = 0.08
	}
	SubShader
	{
		// Drawn at the end of the opaque queue rather than with the transparents: the planet effects (oceans, clouds, gas
		// envelopes, atmospheres) run as an opaque image effect, between the two, so only things drawn before them are
		// hidden behind a planet. As a transparent the corona was drawn over them and shone through planets.
		Tags { "Queue" = "AlphaTest+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off
		Cull Off
		Blend One One

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float2 uv : TEXCOORD0;
			};

			float4 _Colour, _HaloColour;
			float _Extent, _RayIntensity, _RayLength, _RayDetail, _HaloIntensity, _HaloFalloff, _Speed;

			// Hash and value noise after Inigo Quilez's value-noise shaders on Shadertoy (shadertoy.com/user/iq,
			// see also https://iquilezles.org/articles/morenoise/)
			float hash(float3 p)
			{
				p = frac(p * 0.3183099 + 0.1);
				p *= 17.0;
				return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
			}

			float noise(float3 x)
			{
				float3 i = floor(x);
				float3 f = frac(x);
				f = f * f * (3.0 - 2.0 * f);
				return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x),
				                 lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
				            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x),
				                 lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
			}

			v2f vert(appdata v)
			{
				v2f o;
				o.vertex = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv * 2 - 1;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				float r = length(i.uv) * _Extent; // distance from the centre in sun radii
				float height = max(0, r - 1);     // above the limb
				float2 around = i.uv / max(length(i.uv), 1e-5);
				float t = _Time.y * _Speed;

				// Rays: noise around the circle at several scales. The radial coordinate scrolls outwards, and
				// stretching it makes each ray a long streak rather than a blob
				float flow = height * 0.35 - t;
				// Bend the rays: the angle wanders more the further out they reach, so they curl into wisps
				float angle = atan2(around.y, around.x);
				float bend = (noise(float3(around * 3, height * 1.2 - t)) - 0.5) * 0.45 * saturate(height);
				float2 bentAround = float2(cos(angle + bend), sin(angle + bend));
				float rays = 0;
				float amplitude = 0.5;
				float detail = _RayDetail;
				for (int k = 0; k < 4; k++)
				{
					rays += noise(float3(bentAround * detail, flow * (1 + k) + k * 5.3)) * amplitude;
					detail *= 2.1;
					amplitude *= 0.5;
				}
				rays = pow(saturate(rays * 1.15), 4);
				float rayFade = exp(-height * _RayLength) * saturate(r - 0.9) * saturate((_Extent - r) * 2);
				float3 colour = _Colour.rgb * rays * rayFade * _RayIntensity * 3;

				// Soft halo, brightest right at the limb
				float halo = exp(-height * _HaloFalloff) * saturate((_Extent - r) * 0.8);
				colour += _HaloColour.rgb * halo * _HaloIntensity;

				return float4(colour, 1);
			}
			ENDCG
		}
	}
}
