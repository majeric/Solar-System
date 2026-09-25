Shader "Hidden/PlanetClouds"
{
	// Volumetric clouds in a spherical shell around a planet, raymarched through 3D Worley noise with a light march
	// towards the sun, Beer's law absorption and a two-lobe Henyey-Greenstein phase function. Renders cloud light
	// (rgb) and transmittance (a) into a low-resolution target that CloudComposite blends over the scene.
	//
	// Adapted from Sebastian Lague's Terraforming project (https://github.com/SebLague/Terraforming,
	// Assets/Clouds/Scripts/Shaders/Clouds.shader), MIT License, Copyright (c) 2021 Sebastian Lague.
	// Changes: works in the planet's local space in "cloud units" (200 per planet radius, his planet's size), so it
	// suits any planet size and survives floating-origin shifts; wind rotates the whole cloud layer instead of
	// scrolling the noise; the planet shadows the clouds on the night side; the ocean (not in the depth buffer)
	// blocks the view; the main march has a fixed maximum step count; a low-frequency weather field varies cloud
	// cover and cloud size across the planet; density fades smoothly towards the top of the shell (including the
	// coverage offset, so dense decks don't end in a hard edge); on gas giants the gas above veils the clouds.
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

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv : TEXCOORD0;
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
				float3 viewVector = mul(unity_CameraInvProjection, float4(v.uv * 2 - 1, 0, -1));
				output.viewVector = mul(unity_CameraToWorld, float4(viewVector, 0));
				return output;
			}

			static const float UNITS = 200; // cloud units per planet radius

			Texture3D<float4> NoiseTex;
			Texture3D<float4> DetailNoiseTex;
			Texture2D<float4> BlueNoise;
			SamplerState samplerNoiseTex;
			SamplerState samplerDetailNoiseTex;
			SamplerState samplerBlueNoise;
			sampler2D _CameraDepthTexture;

			float4x4 worldToPlanet;
			float planetRadius;   // world units
			float oceanRadius01;  // planet radii, 0 if none
			float3 dirToSun;      // planet-local
			float2 shellRadius01; // planet radii

			float densityMultiplier;
			float densityOffset;
			float scale;
			float detailNoiseScale;
			float detailNoiseWeight;
			float3 detailWeights;
			float4 shapeNoiseWeights;
			float4 phaseParams;
			float4 cloudColour;
			float windSpeed;
			float4 varietyParams; // weather scale, coverage variation, small cloud ratio, size variation
			float2 heightFade;    // bottom and top fade, fractions of the shell

			float gasRadius01;    // top of a gas giant's envelope in planet radii, 0 if none
			float gasDensity;
			float gasFalloff;

			int numStepsLight;
			int numStepsMain;
			float rayOffsetStrength;

			float lightAbsorptionTowardSun;
			float lightAbsorptionThroughCloud;
			float darknessThreshold;

			static float innerShellRadius;
			static float outerShellRadius;
			static float2x2 windRotation;

			// Returns (dstToSphere, dstThroughSphere); misses give (maxFloat, 0)
			float2 raySphere(float sphereRadius, float3 rayOrigin, float3 rayDir)
			{
				float b = 2 * dot(rayOrigin, rayDir);
				float c = dot(rayOrigin, rayOrigin) - sphereRadius * sphereRadius;
				float d = b * b - 4 * c;
				if (d > 0)
				{
					float s = sqrt(d);
					float dstToSphereNear = max(0, (-b - s) / 2);
					float dstToSphereFar = (-b + s) / 2;
					if (dstToSphereFar >= 0)
					{
						return float2(dstToSphereNear, dstToSphereFar - dstToSphereNear);
					}
				}
				return float2(3.402823466e+38, 0);
			}

			// Returns (dstToShell, dstThroughShell) for the shell between the inner and outer spheres
			float2 rayShellInfo(float3 rayPos, float3 rayDir)
			{
				float2 innerHit = raySphere(innerShellRadius, rayPos, rayDir);
				float2 outerHit = raySphere(outerShellRadius, rayPos, rayDir);
				float dstFromCentre = length(rayPos);

				float dstToShell = 0;
				float dstThroughShell = 0;
				if (dstFromCentre > outerShellRadius)
				{
					dstToShell = outerHit.x;
					dstThroughShell = innerHit.y > 0 ? innerHit.x - outerHit.x : outerHit.y;
				}
				else if (dstFromCentre > innerShellRadius)
				{
					dstThroughShell = innerHit.y > 0 ? innerHit.x : outerHit.y;
				}
				else
				{
					dstToShell = innerHit.y;
					dstThroughShell = outerHit.y - innerHit.y;
				}

				return float2(dstToShell, dstThroughShell);
			}

			// Henyey-Greenstein
			float hg(float a, float g)
			{
				float g2 = g * g;
				return (1 - g2) / (4 * 3.1415 * pow(1 + g2 - 2 * g * a, 1.5));
			}

			float phase(float a)
			{
				float blend = .5;
				float hgBlend = hg(a, phaseParams.x) * (1 - blend) + hg(a, -phaseParams.y) * blend;
				return phaseParams.z + hgBlend * phaseParams.w;
			}

			float sampleDensity(float3 rayPos)
			{
				const float baseScale = 1 / 1000.0;

				// Wind: the whole layer turns around the planet's axis
				float3 windPos = float3(mul(windRotation, rayPos.xz), rayPos.y).xzy;
				float3 uvw = windPos * baseScale * scale;
				float3 shapeSamplePos = uvw + float3(0.05, 0, 0);

				float heightPercent = (length(rayPos) - innerShellRadius) / (outerShellRadius - innerShellRadius);
				float heightGradient = smoothstep(0, heightFade.x, heightPercent) * (1 - smoothstep(1 - heightFade.y, 1, heightPercent));

				// Weather: a low-frequency field that raises cover in some regions (merging clouds into big banks) and
				// lowers it in others, and chooses between big and small clouds
				float4 weather = NoiseTex.SampleLevel(samplerNoiseTex, uvw * varietyParams.x + float3(0.31, 0.17, 0.73), 0);
				float coverageShift = (weather.r - 0.5) * varietyParams.y;
				float smallMask = smoothstep(0.35, 0.65, weather.g) * varietyParams.w;

				float4 normalizedShapeWeights = shapeNoiseWeights / dot(shapeNoiseWeights, 1);
				float bigShape = dot(NoiseTex.SampleLevel(samplerNoiseTex, shapeSamplePos, 0), normalizedShapeWeights);
				float smallShape = dot(NoiseTex.SampleLevel(samplerNoiseTex, shapeSamplePos * varietyParams.z + float3(0.5, 0.21, 0.37), 0), normalizedShapeWeights);
				float shapeFBM = lerp(bigShape, smallShape, smallMask) * heightGradient;
				float baseShapeDensity = shapeFBM + (densityOffset + coverageShift) * 0.1;
				float finalDensity = 0;

				if (baseShapeDensity > 0)
				{
					// Detail noise erodes the edges more than the centres
					float3 detailSamplePos = uvw * detailNoiseScale + float3(0.05125, 0, 0);
					float4 detailNoise = DetailNoiseTex.SampleLevel(samplerDetailNoiseTex, detailSamplePos, 0);
					float3 normalizedDetailWeights = detailWeights / dot(detailWeights, 1);
					float detailFBM = dot(detailNoise.rgb, normalizedDetailWeights);
					float oneMinusShape = 1 - shapeFBM;
					float detailErodeWeight = oneMinusShape * oneMinusShape * oneMinusShape;
					float cloudDensity = baseShapeDensity - (1 - detailFBM) * detailErodeWeight * detailNoiseWeight;
					// The height gradient also applies to the coverage offset, so even solid decks thin out at the top
					finalDensity = cloudDensity * densityMultiplier * 0.1 * heightGradient;
				}

				return finalDensity;
			}

			// Gas giants: extinction of the gas envelope (per planet radius) at a point, from its base density profile
			float gasExtinction(float3 rayPos)
			{
				float thickness = gasRadius01 - oceanRadius01;
				float h = saturate((length(rayPos) / UNITS - oceanRadius01) / thickness);
				return exp(-h * gasFalloff) * (1 - h) * gasDensity * 0.9;
			}

			// Gas giants: optical depth of the gas between a point and the top of the envelope, looking along -rayDir
			float gasDepthAbove(float3 rayPos, float3 rayDir)
			{
				float thickness = gasRadius01 - oceanRadius01;
				float r = length(rayPos);
				float h = saturate((r / UNITS - oceanRadius01) / thickness);
				float column = thickness * (exp(-h * gasFalloff) - exp(-gasFalloff)) / gasFalloff * gasDensity * 0.9;
				float cosView = dot(rayPos / r, -rayDir);
				return column / max(cosView, 0.08);
			}

			// Proportion of sunlight that reaches a point in the cloud layer
			float lightmarch(float3 rayOrigin)
			{
				// The planet itself shadows the night side
				if (raySphere(UNITS, rayOrigin, dirToSun).y > 0)
				{
					return darknessThreshold * 0.15;
				}

				float dstThroughShellToSun = raySphere(outerShellRadius, rayOrigin, dirToSun).y;
				float stepSize = dstThroughShellToSun / numStepsLight;
				float totalDensity = 0;
				for (int s = 0; s < numStepsLight; s++)
				{
					rayOrigin += dirToSun * stepSize;
					totalDensity += max(0, sampleDensity(rayOrigin));
				}

				float transmittance = exp(-totalDensity * stepSize * lightAbsorptionTowardSun);
				return darknessThreshold + transmittance * (1 - darknessThreshold);
			}

			// Marches from rayOrigin along rayDir for the given distance. Long paths (seen from inside or below the layer,
			// or grazing it) get more steps, spaced closer near the camera and wider far away, so they don't show up as
			// stacked slices; each pixel's samples are shifted by a fraction of a step (jitter) to hide what's left.
			float4 march(float3 rayOrigin, float3 rayDir, float distance, float jitter, float transmittance, float3 lightEnergy, inout float gasDepth)
			{
				bool inGas = gasRadius01 > 0;
				float phaseVal = phase(dot(rayDir, dirToSun));

				float longPath = saturate(distance / (8 * (outerShellRadius - innerShellRadius)) - 0.25);
				float exponent = 1 + longPath;
				int numSteps = (int)(numStepsMain * (1 + longPath));
				float t = distance * pow(jitter / numSteps, exponent);

				[loop]
				for (int s = 0; s < numSteps; s++)
				{
					float nextT = min(distance, distance * pow((s + 1 + jitter) / numSteps, exponent));
					float stepSize = nextT - t;
					if (stepSize <= 0)
					{
						break;
					}

					float3 rayPos = rayOrigin + rayDir * t;
					float density = sampleDensity(rayPos);
					if (inGas)
					{
						// The gas in front veils the cloud: it both lights and hides less of the scene, fading into the gas
						gasDepth += gasExtinction(rayPos) * stepSize / UNITS;
						density *= exp(-gasDepth);
					}
					if (density > 0)
					{
						float lightTransmittance = lightmarch(rayPos);
						lightEnergy += density * stepSize * transmittance * lightTransmittance * phaseVal;
						transmittance *= exp(-density * stepSize * lightAbsorptionThroughCloud);
						if (transmittance < 0.01)
						{
							break;
						}
					}
					t = nextT;
				}

				return float4(lightEnergy, transmittance);
			}

			float2 squareUV(float2 uv)
			{
				return uv * _ScreenParams.xy / 1000;
			}

			float4 frag(v2f i) : SV_Target
			{
				innerShellRadius = shellRadius01.x * UNITS;
				outerShellRadius = shellRadius01.y * UNITS;
				float windAngle = _Time.y * windSpeed;
				float sw, cw;
				sincos(windAngle, sw, cw);
				windRotation = float2x2(cw, -sw, sw, cw);

				// Ray in the planet's local space, in cloud units
				float3 camPos = mul(worldToPlanet, float4(_WorldSpaceCameraPos, 1)).xyz * UNITS;
				float3 rayDir = normalize(mul((float3x3)worldToPlanet, i.viewVector));
				float toCloudUnits = UNITS / planetRadius;

				// Scene depth (terrain etc.) and the ocean sphere, which is not in the depth buffer
				float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv)) * length(i.viewVector) * toCloudUnits;
				float oceanDepth = oceanRadius01 > 0 ? raySphere(oceanRadius01 * UNITS, camPos, rayDir).x : 3.402823466e+38;
				float depth = min(sceneDepth, oceanDepth);

				float2 shellHitInfo = rayShellInfo(camPos, rayDir);
				float dstToShell = shellHitInfo.x;
				float dstThroughShell = min(shellHitInfo.y, depth - dstToShell);

				if (dstThroughShell > 0)
				{
					float jitter = BlueNoise.SampleLevel(samplerBlueNoise, squareUV(i.uv * 3), 0).r * rayOffsetStrength;
					float3 shellEntryPoint = camPos + rayDir * dstToShell;

					// Near section of the shell
					float gasDepth = gasRadius01 > 0 ? gasDepthAbove(shellEntryPoint, rayDir) : 0;
					float4 lightInfo = march(shellEntryPoint, rayDir, dstThroughShell, jitter, 1, 0, gasDepth);
					float3 lightEnergy = lightInfo.xyz;
					float transmittance = lightInfo.w;

					// Far section of the shell (when looking through the gap above the planet's limb)
					float3 rayExitPoint = shellEntryPoint + rayDir * (dstThroughShell + 0.1);
					shellHitInfo = rayShellInfo(rayExitPoint, rayDir);
					dstToShell = shellHitInfo.x;
					dstThroughShell = min(shellHitInfo.y, depth - length(camPos - rayExitPoint) - dstToShell);
					if (dstThroughShell > 0 && transmittance > 0.01)
					{
						shellEntryPoint = rayExitPoint + rayDir * dstToShell;
						lightInfo = march(shellEntryPoint, rayDir, dstThroughShell, jitter, transmittance, lightEnergy, gasDepth);
						lightEnergy = lightInfo.xyz;
						transmittance = lightInfo.w;
					}

					return float4(lightEnergy * cloudColour.rgb, transmittance);
				}

				return float4(0, 0, 0, 1);
			}
			ENDCG
		}
	}
}
