Shader "Hidden/SunInterior"
{
	// Inside the sun: a glowing ocean. Like looking through deep water, the view fades with distance into the
	// medium's own light, but here the medium is hot gas that glows: white-yellow deep down, orange towards the
	// surface. Slow, rolling currents of brighter and dimmer gas (the convection that shows on the surface as
	// granules) drift past, and light shafts fall from the surface overhead like sunbeams under water, in reverse.
	Properties
	{
		_MainTex ("Texture", 2D) = "white" {}
	}
	SubShader
	{
		Cull Off ZWrite Off ZTest Always

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "../Includes/SceneDepth.cginc"

			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 viewVector : TEXCOORD1; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv;
				float3 viewVector = mul(unity_CameraInvProjection, float4(v.uv * 2 - 1, 0, -1));
				o.viewVector = mul(unity_CameraToWorld, float4(viewVector, 0));
				return o;
			}

			sampler2D _MainTex;
			float3 sunCentre;
			float sunRadius;
			float visibility;     // metres of gas through which the view fades to the glow
			float4 deepColour;
			float4 surfaceColour;
			float brightness;
			float churn;

			// Value noise, after Inigo Quilez (shadertoy.com/user/iq)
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
				return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
				            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
			}

			float4 frag(v2f i) : SV_Target
			{
				float4 original = tex2D(_MainTex, i.uv);
				float3 origin = _WorldSpaceCameraPos;
				float viewLength = length(i.viewVector);
				float3 dir = i.viewVector / viewLength;
				float3 rel = origin - sunCentre;
				float camRadius = length(rel);
				// Only from inside (and a little skin just above the surface, so crossing it isn't a hard cut)
				if (camRadius > sunRadius * 1.01) return original;

				// Distance to where the ray leaves the sphere, and to whatever solid is in the way
				float b = dot(rel, dir);
				float c = dot(rel, rel) - sunRadius * sunRadius;
				float exitDst = -b + sqrt(max(0, b * b - c));
				float sceneDst = SceneEyeDepth(i.uv) * viewLength;
				float dst = min(exitDst, sceneDst);

				// March a few samples: the gas's glow along the ray, weighted by how much of it reaches the eye
				const int steps = 8;
				float3 glow = 0;
				float remaining = 1;
				float stepLength = min(dst, visibility * 4) / steps;
				float t = _Time.y * churn;
				for (int s = 0; s < steps; s++)
				{
					float3 p = origin + dir * (stepLength * (s + 0.5)) - sunCentre;
					float depth01 = saturate(length(p) / sunRadius);   // 0 at the centre, 1 at the surface
					float3 colour = lerp(deepColour.rgb, surfaceColour.rgb, depth01 * depth01);
					// Rolling currents: large slow cells and finer eddies drifting through them
					float3 q = p / (visibility * 1.5);
					float current = noise(q + float3(t, t * 0.7, -t * 0.5)) * 0.65 + noise(q * 3.1 - t * 1.3) * 0.35;
					// Shafts: brighter columns reaching down from the surface, like light under water
					float3 radial = normalize(p);
					float shaft = pow(noise(radial * 18 + t * 0.2), 3) * depth01;
					colour *= 0.35 + current * 1.3 + shaft * 1.2;
					float absorb = 1 - exp(-stepLength / visibility);
					glow += colour * absorb * remaining;
					remaining *= 1 - absorb;
				}

				// Whatever lies beyond the gas (only near the surface, where the view reaches out) shows through dimly
				float3 result = glow * brightness + original.rgb * remaining;
				float fadeIn = saturate((sunRadius * 1.01 - camRadius) / (sunRadius * 0.01));
				return float4(lerp(original.rgb, result, fadeIn), original.a);
			}
			ENDCG
		}
	}
}
