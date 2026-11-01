Shader "Hidden/Ocean"
{
	Properties
	{
		_MainTex ("Texture", 2D) = "white" {}
	}
	SubShader
	{
		// No culling or depth
		Cull Off ZWrite Off ZTest Always

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#include "UnityCG.cginc"
			#include "../Includes/SceneDepth.cginc"
			#include "../Includes/Math.cginc"
			#include "../Includes/Triplanar.cginc"
			#include "../Includes/WaterSurface.cginc"
			#include "../Includes/WaterColour.hlsl"

			struct appdata {
					float4 vertex : POSITION;
					float2 uv : TEXCOORD0;
			};

			struct v2f {
					float4 pos : SV_POSITION;
					float2 uv : TEXCOORD0;
					float3 viewVector : TEXCOORD1;
			};
			
			v2f vert (appdata v) {
					v2f output;
					output.pos = UnityObjectToClipPos(v.vertex);
					output.uv = v.uv;
					// Camera space matches OpenGL convention where cam forward is -z. In unity forward is positive z.
					// (https://docs.unity3d.com/ScriptReference/Camera-cameraToWorldMatrix.html)
					float3 viewVector = mul(unity_CameraInvProjection, float4(v.uv * 2 - 1, 0, -1));
					output.viewVector = mul(unity_CameraToWorld, float4(viewVector,0));
					return output;
			}

			float4 colA;
			float4 colB;
			float4 specularCol;
			float depthMultiplier;
			float alphaMultiplier;
			float smoothness;


			sampler2D waveNormalA;

			sampler2D _MainTex;
			float4 params;

			float planetScale;
			float3 oceanCentre;
			// The planet's turn (rotation only): the waves, foam and ice are drawn in its frame, so they turn with it
			// rather than standing still in space while the sea slides under them (63 m/s at Humble Abode's equator)
			float4x4 worldToPlanet;
			float oceanRadius;
			float3 dirToSun;
			float3 _SecondLightDir;      // the moon or Ember at night (SecondLight.cs)
			float4 _SecondLightColour;   // its colour and strength; a is 0 while it's off
			// The sea's colours by latitude (OceanSettings.climateColours; off, it keeps colA and colB everywhere)
			float waterClimate;
			float4 climateEdges;     // degrees: where the climate's bands meet
			float climateWander;     // degrees the edges wander by
			float climateWanderScale;
			float4 tropicalShallow;
			float4 tropicalDeep;
			float4 coldShallow;
			float4 coldDeep;
			float depthDarkening; // light fading with the camera's depth below the surface (per planet radius)

			// Sea ice (see PolarIce.cginc for the terrain's caps)
			float _PolarIce;
			float _IceLatitude;
			float4 _IceColour;
			float3 spinAxis;

			float iceHash(float3 p)
			{
				p = frac(p * 0.3183099 + 0.1);
				p *= 17.0;
				return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
			}

			// Value noise, after Inigo Quilez (shadertoy.com/user/iq)
			float iceNoise(float3 x)
			{
				float3 i = floor(x);
				float3 f = frac(x);
				f = f * f * (3.0 - 2.0 * f);
				return lerp(lerp(lerp(iceHash(i), iceHash(i + float3(1, 0, 0)), f.x),
				                 lerp(iceHash(i + float3(0, 1, 0)), iceHash(i + float3(1, 1, 0)), f.x), f.y),
				            lerp(lerp(iceHash(i + float3(0, 0, 1)), iceHash(i + float3(1, 0, 1)), f.x),
				                 lerp(iceHash(i + float3(0, 1, 1)), iceHash(i + float3(1, 1, 1)), f.x), f.y), f.z);
			}

			// Gas giants: the envelope above the liquid (top radius in body radii, 0 if none)
			float gasTop01;
			float gasDensity;
			float gasFalloff;
			float gasHaze;
			float gasMultipleScattering;
			float4 gasMurkColour;

			// A light's glint off the waves. With the light straight behind the planet the half vector is the difference of
			// two nearly equal directions (zero, and its normalize NaN, when they meet) and rounding took the dot past 1 (acos
			// NaN): NaN pixels the bloom spread into black blotches. It also needs the light above the sea's horizon
			float WaveGlint(float3 dirToLight, float3 rayDir, float3 waveNormal, float3 sphereNormal, float glintWidth)
			{
				float3 halfVector = dirToLight - rayDir;
				halfVector *= rsqrt(max(dot(halfVector, halfVector), 1e-12));
				float specularAngle = acos(clamp(dot(halfVector, waveNormal), -1, 1));
				float specularExponent = specularAngle / glintWidth;
				return exp(-specularExponent * specularExponent) * saturate(dot(sphereNormal, dirToLight) * 20) * (1 - smoothness) / glintWidth;
			}

			fixed4 frag (v2f i) : SV_Target
			{
	
				fixed4 originalCol = tex2D(_MainTex, i.uv);

				float3 rayPos = _WorldSpaceCameraPos;
				float viewLength = length(i.viewVector);
				float3 rayDir = i.viewVector / viewLength;

				
            float sceneDepth = SceneEyeDepth(i.uv) * viewLength;

				float2 hitInfo = raySphere(oceanCentre, oceanRadius, rayPos, rayDir);
				float dstToOcean = hitInfo.x;
				float dstThroughOcean = hitInfo.y;
				float3 rayOceanIntersectPos = rayPos + rayDir * dstToOcean - oceanCentre;

				// dst that view ray travels through ocean (before hitting terrain / exiting ocean)
				float oceanViewDepth = min(dstThroughOcean, sceneDepth - dstToOcean);


				if (oceanViewDepth > 0) {
					float3 clipPlanePos = rayPos + i.viewVector * _ProjectionParams.y;

					float dstAboveWater = length(clipPlanePos - oceanCentre) - oceanRadius;

					float t = 1 - exp(-oceanViewDepth / planetScale * depthMultiplier);
					float alpha =  1-exp(-oceanViewDepth / planetScale * alphaMultiplier);
					float4 shallowCol = colA;
					float4 deepCol = colB;
					if (waterClimate > 0)
					{
						float3 climateUp = normalize(mul((float3x3)worldToPlanet, rayOceanIntersectPos));
						float latitude = degrees(asin(saturate(abs(climateUp.y)))) + (iceNoise(climateUp * climateWanderScale) - 0.5) * climateWander;
						WaterClimateColours(latitude, climateEdges, tropicalShallow, tropicalDeep, coldShallow, coldDeep, shallowCol, deepCol);
					}
					float4 oceanCol = lerp(shallowCol, deepCol, t);

					float3 oceanSphereNormal = normalize(rayOceanIntersectPos);

					// The waves (WaterSurface.cginc), in the planet's frame: travelling swell and chop, fine detail
					// from one map drifting with the wind, both faded where they're smaller than a pixel
					float3 planetPos = mul((float3x3)worldToPlanet, rayOceanIntersectPos);
					float3 planetUp = normalize(planetPos);
					float footprint = WaterFootprint(max(dstToOcean, 1), rayDir, oceanSphereNormal);
					float roughness = WaterRoughness(planetPos);
					float lostSlope;
					float3 swell = WaterSwell(planetPos, planetUp, _Time.y, footprint, roughness, lostSlope);
					float3 planetWaveNormal = WaterDetail(planetPos, swell, _Time.y, footprint, roughness, waveNormalA, lostSlope);
					float3 waveNormal = normalize(mul(planetWaveNormal, (float3x3)worldToPlanet));
					// The sea's colour lit by its waves too (not only the glint), gently, and only with the sun up
					float sunUp = saturate(dot(oceanSphereNormal, dirToSun));
					float diffuseLighting = saturate(lerp(dot(oceanSphereNormal, dirToSun), dot(waveNormal, dirToSun), 0.6)) * saturate(sunUp * 20);
					// The glint widens by the slope of waves too small to see (far off, from orbit: a broad soft sunglint)
					float glintWidth = WaterGlintWidth(smoothness, lostSlope);
					float specularHighlight = WaveGlint(dirToSun, rayDir, waveNormal, oceanSphereNormal, glintWidth);
				
					if (gasTop01 > 0)
					{
						// Under a gas envelope: the direct beam (and so the sun's glint) is dimmed by the whole column of
						// gas, as in the gas shader; softer scattered light still arrives, and the wet surface reflects the
						// glowing murk overhead as a sheen instead of a sharp highlight
						float shell = gasTop01 - oceanRadius / planetScale;
						float column = shell * (1 - exp(-gasFalloff)) / gasFalloff * (gasDensity * 0.6 + gasHaze);
						float sunCos = dot(oceanSphereNormal, dirToSun);
						float sunReach = exp(-column / max(sunCos + 0.12, 0.03)) * saturate((sunCos + 0.12) * 5);
						float glow = exp(-column * 0.15) * saturate((sunCos + 0.3) * 2) * gasMultipleScattering;
						float fresnel = pow(1 - saturate(dot(-rayDir, waveNormal)), 5);

						oceanCol *= diffuseLighting * sunReach + glow;
						oceanCol.rgb += gasMurkColour.rgb * glow * lerp(0.1, 1, fresnel) * smoothness;
						oceanCol += specularHighlight * (dstAboveWater > 0) * specularCol * sunReach;
					}
					else
					{
						float3 waterCol = oceanCol.rgb;
						oceanCol *= diffuseLighting;
						oceanCol += specularHighlight * (dstAboveWater > 0) * specularCol;
						if (_SecondLightColour.a > 0)
						{
							// The moon's path on the sea, and its faint light on the waves
							float secondUp = saturate(dot(oceanSphereNormal, _SecondLightDir));
							float secondLit = saturate(lerp(secondUp, dot(waveNormal, _SecondLightDir), 0.6)) * saturate(secondUp * 20);
							float secondGlint = WaveGlint(_SecondLightDir, rayDir, waveNormal, oceanSphereNormal, glintWidth);
							oceanCol.rgb += (waterCol * secondLit + specularCol.rgb * secondGlint * (dstAboveWater > 0)) * _SecondLightColour.rgb;
						}
					}
					
					//return float4(oceanSphereNormal,1);
					float4 finalCol =  originalCol * (1-alpha) + oceanCol * alpha;

					if (dstAboveWater > 0 && gasTop01 <= 0)
					{
						// The sky's own colour reflected (SkyLight's ambient: black at night), more at grazing angles
						float reflectance = WaterFresnel(rayDir, waveNormal) * skyReflection * saturate(alpha * 4);
						finalCol.rgb = lerp(finalCol.rgb, unity_AmbientSky.rgb, reflectance);
						// Foam where the view ray meets the sea bed close under the surface: the shore and the surf
						if (sceneDepth - dstToOcean < dstThroughOcean)
						{
							float depthBelow = oceanRadius - length(rayPos + rayDir * sceneDepth - oceanCentre);
							float foam = WaterFoam(depthBelow, oceanViewDepth, planetPos, _Time.y) * (1 - smoothstep(1500, 4000, dstToOcean));
							float3 foamLit = foamColour.rgb * (sunUp + unity_AmbientSky.rgb);
							finalCol.rgb = lerp(finalCol.rgb, foamLit, foam * foamColour.a);
						}
					}

					// Sea ice: poleward of the ice line the sea is frozen, an opaque matte sheet whose edge breaks up
					// into floes
					if (_PolarIce > 0 && dstAboveWater > 0)
					{
						float lat = abs(dot(oceanSphereNormal, normalize(spinAxis)));
						float floes = iceNoise(planetUp * 60) * 0.6 + iceNoise(planetUp * 240) * 0.4;
						float ice = smoothstep(_IceLatitude - 0.03, _IceLatitude + 0.005, lat + (floes - 0.5) * 0.04);
						ice = saturate(ice * 1.6 - (1 - floes) * 0.6 * (1 - ice));
						float3 iceCol = _IceColour.rgb * (0.9 + 0.1 * floes) * sunUp;
						finalCol.rgb = lerp(finalCol.rgb, iceCol, saturate(ice));
					}
					// Below the surface, less light reaches the deeper the camera goes
					finalCol.rgb *= exp(min(0, dstAboveWater) / planetScale * depthDarkening);
					return float4(finalCol.xyz, params.x);
				}

				
				return originalCol;
			}
			ENDCG
		}
	}
}
