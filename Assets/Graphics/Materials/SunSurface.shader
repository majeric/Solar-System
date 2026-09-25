Shader "Celestial/Sun Surface"
{
	// Stylised, animated sun surface. Churning noise (domain-warped fbm in object space, so it turns with the
	// sun and doesn't depend on where it is in the world) is mapped through a hot palette - magenta in the
	// cooler lanes, orange and yellow in the cells - and the limb blazes white. Output is HDR so the bloom
	// effect turns it into a glow.
	Properties
	{
		_Color ("Orbit line colour", Color) = (1, 0.8, 0.3, 1)
		_CoolColour ("Cool (lanes)", Color) = (1, 0.15, 0.55, 1)
		_MidColour ("Mid", Color) = (1, 0.45, 0.08, 1)
		_HotColour ("Hot (cells)", Color) = (1, 0.88, 0.25, 1)
		_RimColour ("Limb", Color) = (1, 0.97, 0.9, 1)
		_Intensity ("Intensity (HDR)", Float) = 3
		_RimIntensity ("Limb intensity (HDR)", Float) = 6
		_RimPower ("Limb sharpness", Float) = 2.5
		_NoiseScale ("Cell size (higher = smaller)", Float) = 3.5
		_GranuleScale ("Granule size (higher = smaller)", Float) = 16
		_Speed ("Churn speed", Float) = 0.05
		_Contrast ("Contrast", Float) = 1.6
		_Balance ("Hot/cool balance (lower = more magenta)", Range(0, 1)) = 0.42
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float3 normal : NORMAL;
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float3 objectPos : TEXCOORD0;
				float3 worldNormal : TEXCOORD1;
				float3 worldPos : TEXCOORD2;
			};

			float4 _CoolColour, _MidColour, _HotColour, _RimColour;
			float _Intensity, _RimIntensity, _RimPower, _NoiseScale, _GranuleScale, _Speed, _Contrast, _Balance;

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

			float fbm(float3 p, int octaves)
			{
				float sum = 0, amplitude = 0.5;
				for (int i = 0; i < octaves; i++)
				{
					sum += noise(p) * amplitude;
					p = p * 2.07 + 13.3;
					amplitude *= 0.5;
				}
				return sum;
			}

			v2f vert(appdata v)
			{
				v2f o;
				o.vertex = UnityObjectToClipPos(v.vertex);
				o.objectPos = normalize(v.vertex.xyz);
				o.worldNormal = UnityObjectToWorldNormal(v.normal);
				o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				float t = _Time.y * _Speed;
				float3 p = normalize(i.objectPos);

				// Slowly churning cells: domain warp that drifts over time
				float3 warp = float3(fbm(p * _NoiseScale * 0.6 + t, 3), fbm(p * _NoiseScale * 0.6 - t + 7.1, 3), fbm(p * _NoiseScale * 0.6 + 3.7, 3)) - 0.5;
				float cells = fbm(p * _NoiseScale + warp * 2.5 + float3(0, t * 0.7, 0), 5);
				// Fine granulation boiling on top
				float granules = fbm(p * _GranuleScale + warp + t * 3, 3);
				float v = saturate((cells * 0.75 + granules * 0.25 - 0.5) * _Contrast + _Balance);

				float3 colour = lerp(_CoolColour.rgb, _MidColour.rgb, saturate(v * 2));
				colour = lerp(colour, _HotColour.rgb, saturate(v * 2 - 1));
				colour *= _Intensity * (0.55 + v * 0.9);

				// Blazing limb
				float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
				float rim = pow(1 - saturate(dot(normalize(i.worldNormal), viewDir)), _RimPower);
				colour = lerp(colour, _RimColour.rgb * _RimIntensity, rim);

				return float4(colour, 1);
			}
			ENDCG
		}
	}
}
