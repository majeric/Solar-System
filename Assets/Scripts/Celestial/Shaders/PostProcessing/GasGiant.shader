Shader "Hidden/GasGiant"
{
	// Swirling gas envelope over a liquid surface, drawn as a post-processing effect.
	//
	// All work happens in the planet's local space, where the body is a unit sphere: the pattern moves with the
	// planet, survives floating-origin shifts, and looks the same at any body scale.
	//
	// Performance notes:
	//  • Noise is baked once into a tileable 3D texture (GasGiantNoise.compute); each step costs 4 texture fetches
	//    instead of evaluating many octaves of procedural fbm.
	//  • The step count is small and jittered with blue noise; rays exit early once the gas is opaque, so the full
	//    step count is only paid for rays grazing the limb.
	//  • Sunlight reaching each sample uses an analytic estimate from the base density profile rather than a
	//    second raymarch towards the sun.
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
			#include "../Includes/Math.cginc"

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
				v2f output;
				output.pos = UnityObjectToClipPos(v.vertex);
				output.uv = v.uv;
				float3 viewVector = mul(unity_CameraInvProjection, float4(v.uv.xy * 2 - 1, 0, -1));
				output.viewVector = mul(unity_CameraToWorld, float4(viewVector, 0));
				return output;
			}

			sampler2D _MainTex;
			sampler2D _CameraDepthTexture;
			sampler2D _BlueNoise;
			float4 _BlueNoise_TexelSize;
			sampler2D _ColourRamp;
			sampler3D _GasNoise;

			float4x4 worldToPlanet;
			float planetRadius;
			float3 dirToSun; // planet-local
			float liquidRadius01;
			float gasRadius01;

			int numSteps;
			float density;
			float densityFalloff;
			float bandCount;
			float bandContrast;
			float bandTurbulence;
			float noiseScale;
			float swirlStrength;
			float detailStrength;
			float rotationSpeed;
			float jetSpeed;
			float flowCycle;
			float4 hazeColour;
			float hazeStrength;
			float sunIntensity;
			float ambient;
			float forwardScattering;

			float3 rotateY(float3 p, float angle)
			{
				float s, c;
				sincos(angle, s, c);
				return float3(c * p.x + s * p.z, p.y, -s * p.x + c * p.z);
			}

			// Swirl noise at a point on the unit sphere: a domain-warped lookup into the baked noise volume
			float2 swirlNoise(float3 p)
			{
				float2 warp = tex3Dlod(_GasNoise, float4(p * noiseScale * 0.5, 0)).rg - 0.5;
				float3 q = p * noiseScale + float3(warp.x, warp.y, warp.x - warp.y) * swirlStrength;
				float4 n = tex3Dlod(_GasNoise, float4(q, 0));
				// Baked fbm clusters around 0.5, so stretch its contrast
				float value = saturate((n.b - 0.5) * 3 + 0.5 + (n.a - 0.5) * detailStrength * 2);
				return float2(value, warp.x);
			}

			// Returns x = density multiplier, y = colour ramp coordinate
			float2 cloud(float3 dir, float h01)
			{
				// Alternating jet streams: rotation speed flips sign from band to band. Two flow phases are
				// cross-faded so the shear never accumulates into smeared streaks.
				float lat = dir.y;
				float speed = rotationSpeed + jetSpeed * sin(lat * bandCount * PI);
				float t = _Time.y / flowCycle;
				float phaseA = frac(t);
				float phaseB = frac(t + 0.5);
				float weightA = 1 - abs(1 - 2 * phaseA);

				float3 p = dir * (1 + h01 * 0.25);
				float2 nA = swirlNoise(rotateY(p, speed * phaseA * flowCycle));
				float2 nB = swirlNoise(rotateY(p, speed * phaseB * flowCycle) + 0.37);
				float2 n = lerp(nB, nA, weightA);

				float band = sin((lat + n.y * bandTurbulence * 0.25) * bandCount * PI) * 0.5 + 0.5;
				float densityMultiplier = lerp(1, 0.4 + band * 1.2, bandContrast) * (0.3 + 0.9 * n.x);
				float colourCoord = saturate(lerp(n.x, band, bandContrast * 0.7));
				return float2(densityMultiplier, colourCoord);
			}

			float4 frag(v2f i) : SV_Target
			{
				float4 originalCol = tex2D(_MainTex, i.uv);

				// Ray in planet-local space (unit sphere = body radius)
				float3 rayOrigin = mul(worldToPlanet, float4(_WorldSpaceCameraPos, 1)).xyz;
				float3 rayDir = normalize(mul((float3x3)worldToPlanet, i.viewVector));

				// The underwater effect owns the view from inside the liquid
				if (dot(rayOrigin, rayOrigin) < liquidRadius01 * liquidRadius01)
				{
					return originalCol;
				}

				float2 gasHit = raySphere(0, gasRadius01, rayOrigin, rayDir);
				if (gasHit.y <= 0)
				{
					return originalCol;
				}

				float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv)) * length(i.viewVector) / planetRadius;
				float dstToLiquid = raySphere(0, liquidRadius01, rayOrigin, rayDir).x;
				float rayStart = gasHit.x;
				float rayEnd = min(min(gasHit.x + gasHit.y, dstToLiquid), sceneDepth);
				float rayLength = rayEnd - rayStart;
				if (rayLength <= 0)
				{
					return originalCol;
				}

				float stepSize = rayLength / numSteps;
				float jitter = tex2Dlod(_BlueNoise, float4(i.uv * _ScreenParams.xy * _BlueNoise_TexelSize.xy, 0, 0)).r;
				float3 samplePoint = rayOrigin + rayDir * (rayStart + stepSize * jitter);

				float shellThickness = gasRadius01 - liquidRadius01;
				float cosViewSun = dot(rayDir, dirToSun);
				float phase = 1 + forwardScattering * 6 * pow(saturate(cosViewSun), 8);

				float transmittance = 1;
				float3 light = 0;

				for (int s = 0; s < numSteps; s++)
				{
					float r = length(samplePoint);
					float3 dir = samplePoint / r;
					float h01 = saturate((r - liquidRadius01) / shellThickness);
					float profile = exp(-h01 * densityFalloff) * (1 - h01);

					float2 c = cloud(dir, h01);
					float gasExtinction = profile * c.x * density;
					float hazeExtinction = profile * hazeStrength;
					float extinction = gasExtinction + hazeExtinction;

					// Sunlight at the sample: optical depth of the base profile above it, divided by the sun's
					// elevation (airmass); the liquid sphere shadows the night side
					float sunCos = dot(dir, dirToSun);
					float columnAbove = shellThickness * (exp(-h01 * densityFalloff) - exp(-densityFalloff)) / densityFalloff;
					float sunOpticalDepth = columnAbove * (density * 0.6 + hazeStrength) / max(sunCos + 0.12, 0.03);
					float sunLight = exp(-sunOpticalDepth) * saturate((sunCos + 0.12) * 5) * sunIntensity;

					float3 albedo = tex2Dlod(_ColourRamp, float4(c.y, 0.5, 0, 0)).rgb;
					float3 scattered = (albedo * gasExtinction + hazeColour.rgb * hazeExtinction) / max(extinction, 1e-5);
					float3 sampleLight = scattered * (sunLight * phase + ambient);

					float stepTransmittance = exp(-extinction * stepSize);
					light += transmittance * sampleLight * (1 - stepTransmittance);
					transmittance *= stepTransmittance;

					if (transmittance < 0.01)
					{
						transmittance = 0;
						break;
					}

					samplePoint += rayDir * stepSize;
				}

				return float4(light + originalCol.rgb * transmittance, 1);
			}
			ENDCG
		}
	}
}
