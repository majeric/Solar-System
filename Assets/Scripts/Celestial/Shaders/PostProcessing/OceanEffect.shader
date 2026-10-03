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
			sampler2D waveNormalB;
			float waveStrength;
			float waveNormalScale;
			float waveSpeed;

			sampler2D _MainTex;
			float4 params;

			float planetScale;
			float3 oceanCentre;
			float oceanRadius;
			float3 dirToSun;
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
					float4 oceanCol = lerp(colA, colB, t);

					float3 oceanSphereNormal = normalize(rayOceanIntersectPos);

					float2 waveOffsetA = float2(_Time.x * waveSpeed, _Time.x * waveSpeed * 0.8);
					float2 waveOffsetB = float2(_Time.x * waveSpeed * - 0.8, _Time.x * waveSpeed * -0.3);
					float3 waveNormal = triplanarNormal(rayOceanIntersectPos, oceanSphereNormal, waveNormalScale / planetScale, waveOffsetA, waveNormalA);
					waveNormal = triplanarNormal(rayOceanIntersectPos, waveNormal, waveNormalScale / planetScale, waveOffsetB, waveNormalB);
					waveNormal = normalize(lerp(oceanSphereNormal, waveNormal, waveStrength));
					//return float4(oceanNormal * .5 + .5,1);
					float diffuseLighting = saturate(dot(oceanSphereNormal, dirToSun));
					// With the sun straight behind the planet the half vector is the difference of two nearly equal
					// directions (zero, and its normalize NaN, when they meet) and rounding took the dot past 1 (acos NaN):
					// NaN pixels the bloom spread into black blotches. The glint also needs the sun above the sea's horizon
					float3 halfVector = dirToSun - rayDir;
					halfVector *= rsqrt(max(dot(halfVector, halfVector), 1e-12));
					float specularAngle = acos(clamp(dot(halfVector, waveNormal), -1, 1));
					float specularExponent = specularAngle / (1 - smoothness);
					float specularHighlight = exp(-specularExponent * specularExponent) * saturate(dot(oceanSphereNormal, dirToSun) * 20);
				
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
						oceanCol *= diffuseLighting;
						oceanCol += specularHighlight * (dstAboveWater > 0) * specularCol;
					}
					
					//return float4(oceanSphereNormal,1);
					float4 finalCol =  originalCol * (1-alpha) + oceanCol * alpha;

					// Sea ice: poleward of the ice line the sea is frozen, an opaque matte sheet whose edge breaks up
					// into floes
					if (_PolarIce > 0 && dstAboveWater > 0)
					{
						float lat = abs(dot(oceanSphereNormal, normalize(spinAxis)));
						float floes = iceNoise(oceanSphereNormal * 60) * 0.6 + iceNoise(oceanSphereNormal * 240) * 0.4;
						float ice = smoothstep(_IceLatitude - 0.03, _IceLatitude + 0.005, lat + (floes - 0.5) * 0.04);
						ice = saturate(ice * 1.6 - (1 - floes) * 0.6 * (1 - ice));
						float3 iceCol = _IceColour.rgb * (0.9 + 0.1 * floes) * diffuseLighting;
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
