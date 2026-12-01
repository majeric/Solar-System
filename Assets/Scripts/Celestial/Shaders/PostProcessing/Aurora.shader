Shader "Hidden/Aurora"
{
	// Aurora as a post-processing pass, marched through the planet's atmosphere like the Atmosphere shader, but
	// adding light the air emits rather than sunlight it scatters.
	// Where: an oval around each magnetic pole (the magnetic axis is tilted from the spin axis), sitting a little
	// lower on the midnight side, where it is also brightest.
	// Shape: thin curtains that wander either side of the oval, streaked into vertical rays along the field lines.
	// Colour, by height in the glowing layer: violet (nitrogen) at the sharp lower edge, green (oxygen) above it
	// fading upwards, faint red (oxygen) highest up.
	// Light on its way to the camera is dimmed by the air in between, with the atmosphere's baked optical depth.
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
			#include "../Includes/Math.cginc"
			#include "../Includes/AtmosphereCommon.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float4 uv : TEXCOORD0;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 viewVector : TEXCOORD1;
			};

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv;
				float3 viewVector = mul(unity_CameraInvProjection, float4(v.uv.xy * 2 - 1, 0, -1));
				o.viewVector = mul(unity_CameraToWorld, float4(viewVector, 0));
				return o;
			}

			sampler2D _MainTex;
			sampler2D _BlueNoise;

			float3 planetCentre;
			float3 magneticAxis;
			float3 dirToSun;
			float planetRadius;
			float atmosphereRadius;
			float oceanRadius;
			float auroraBottom;
			float auroraTop;
			float ovalLatitude;
			float ovalWidth;
			float curtainThickness;
			float4 greenColour;
			float4 redColour;
			float4 violetColour;
			float intensity;
			float daySideDimming;
			float speed;
			int numSteps;

			// ---- noise (value noise on a 3D lattice) ----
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
				f = f * f * (3 - 2 * f);
				return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x),
				                 lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
				            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x),
				                 lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
			}

			// Noise around the oval, seamless: the angle is fed in as a point on a circle
			float ovalNoise(float angle, float frequency, float offset)
			{
				float2 c = float2(cos(angle), sin(angle)) * frequency;
				return noise(float3(c, offset));
			}

			// ---- optical depth through the atmosphere, as in Atmosphere.shader ----
			float opticalDepthBaked(float3 rayOrigin, float3 rayDir)
			{
				float height = length(rayOrigin - planetCentre) - planetRadius;
				float height01 = saturate(height / (atmosphereRadius - planetRadius));
				return BakedOpticalDepth(height01, dot(normalize(rayOrigin - planetCentre), rayDir));
			}

			float opticalDepthAlong(float3 rayOrigin, float3 rayDir, float rayLength)
			{
				float3 endPoint = rayOrigin + rayDir * rayLength;
				float d = dot(rayDir, normalize(rayOrigin - planetCentre));
				float w = saturate(d * 1.5 + .5);
				float d1 = opticalDepthBaked(rayOrigin, rayDir) - opticalDepthBaked(endPoint, rayDir);
				float d2 = opticalDepthBaked(endPoint, -rayDir) - opticalDepthBaked(rayOrigin, -rayDir);
				return max(0, lerp(d2, d1, w));
			}

			// ---- the aurora's glow at a point ----
			float3 emission(float3 p, float time)
			{
				float3 q = p - planetCentre;
				float r = length(q);
				float h01 = (r - auroraBottom) / (auroraTop - auroraBottom);
				if (h01 < 0 || h01 > 1)
				{
					return 0;
				}

				float3 n = q / r;
				float along = dot(n, magneticAxis);
				float latitude = abs(asin(clamp(along, -1, 1)));    // both hemispheres

				// Magnetic longitude, and local time: midnight is directly away from the sun
				float3 u = normalize(dirToSun - magneticAxis * dot(dirToSun, magneticAxis));
				float3 v = cross(magneticAxis, u);
				float3 flat = n - magneticAxis * along;
				float angle = atan2(dot(flat, v), dot(flat, u));
				float noon = cos(angle);                                  // 1 at noon, -1 at midnight

				// The oval sits lower and is brighter towards midnight
				float oval = ovalLatitude + 0.04 * noon;
				float activity = lerp(1, 1 - daySideDimming, noon * 0.5 + 0.5);

				// Curtains: two folded sheets wandering about the oval, slowly changing shape
				float t = time * speed;
				float fold1 = ovalNoise(angle, 3, t * 0.05) * 0.7 + ovalNoise(angle, 9, t * 0.11) * 0.3;
				float fold2 = ovalNoise(angle + 1.7, 4, 11 + t * 0.07) * 0.7 + ovalNoise(angle, 12, 5 + t * 0.13) * 0.3;
				float c1 = oval + (fold1 - 0.5) * 2 * ovalWidth;
				float c2 = oval + (fold2 - 0.5) * 2 * ovalWidth - ovalWidth * 0.3;
				// The field lines lean a little, so a curtain's top sits slightly poleward of its base
				float lean = h01 * curtainThickness * 1.5;
				float sheet1 = exp(-pow((latitude - c1 - lean) / curtainThickness, 2));
				float sheet2 = exp(-pow((latitude - c2 - lean) / (curtainThickness * 1.6), 2)) * 0.55;
				float diffuse = exp(-pow((latitude - oval) / (ovalWidth * 1.5), 2)) * 0.08;
				float sheet = sheet1 + sheet2 + diffuse;
				if (sheet < 1e-3)
				{
					return 0;
				}

				// Rays: bright vertical streaks along the curtain, flickering along it
				float rays = ovalNoise(angle, 180, t * 0.6);
				rays = 0.3 + 0.7 * rays * rays + 0.4 * pow(ovalNoise(angle, 600, t * 1.3), 4);
				// Curtains fade in and out along the oval
				float patch = saturate(ovalNoise(angle, 5, 20 + t * 0.03) * 1.6 - 0.25);

				// Colour by height: a sharp violet lower edge, green fading upwards, faint red high up
				float bottomEdge = smoothstep(0, 0.04, h01);
				float greenProfile = bottomEdge * exp(-h01 * 3.5);
				float violetProfile = exp(-pow((h01 - 0.015) / 0.03, 2)) * 0.6;
				float redProfile = exp(-pow((h01 - 0.7) / 0.25, 2)) * 0.35;
				float3 colour = greenColour.rgb * greenProfile + violetColour.rgb * violetProfile + redColour.rgb * redProfile;

				return colour * sheet * rays * patch * activity;
			}

			float4 frag(v2f i) : SV_Target
			{
				float4 col = tex2D(_MainTex, i.uv);
				float3 origin = _WorldSpaceCameraPos;
				float3 dir = normalize(i.viewVector);
				float sceneDepth = SceneEyeDepth(i.uv) * length(i.viewVector);

				// The part of the ray inside the glowing layer (between auroraBottom and auroraTop), before anything solid
				float2 outer = raySphere(planetCentre, auroraTop, origin, dir);
				if (outer.y <= 0)
				{
					return col;
				}

				float2 inner = raySphere(planetCentre, auroraBottom, origin, dir);
				float camRadius = length(origin - planetCentre);
				float tStart, tEnd;
				if (camRadius < auroraBottom)
				{
					// Looking up from below the layer
					tStart = inner.x + inner.y;
					tEnd = outer.x + outer.y;
				}
				else
				{
					tStart = outer.x;
					tEnd = inner.y > 0 ? inner.x : outer.x + outer.y;
				}

				float dstToOcean = raySphere(planetCentre, oceanRadius, origin, dir).x;
				// (from under the sea the view leaves the water and never meets it again)
				if (length(origin - planetCentre) < oceanRadius)
				{
					dstToOcean = maxFloat;
				}
				tEnd = min(tEnd, min(sceneDepth, dstToOcean));
				if (tEnd <= tStart)
				{
					return col;
				}

				float time = _Time.y;
				float jitter = tex2Dlod(_BlueNoise, float4(i.uv * _ScreenParams.xy / 256, 0, 0)).r;
				float stepSize = (tEnd - tStart) / numSteps;
				float3 light = 0;
				for (int s = 0; s < numSteps; s++)
				{
					float t = tStart + (s + jitter) * stepSize;
					float3 glow = emission(origin + dir * t, time);
					if (glow.r + glow.g + glow.b > 0)
					{
						float3 transmittance = AtmosphereTransmittance(opticalDepthAlong(origin, dir, t));
						light += glow * transmittance;
					}
				}

				// Normalised so brightness doesn't depend on the layer's size in metres
				light *= intensity * stepSize / (auroraTop - auroraBottom);
				return float4(col.rgb + light, col.a);
			}
			ENDCG
		}
	}
}
