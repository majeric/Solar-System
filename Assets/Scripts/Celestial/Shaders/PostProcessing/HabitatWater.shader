Shader "Hidden/HabitatWater"
{
	// Water inside a spinning ring habitat, drawn like the planets' oceans (OceanEffect.shader) but against a
	// cylinder instead of a sphere: the water's surface is a cylinder just below the floor, so wherever the ground
	// dips below it (the canal's bed, a lake's basin) the view ray reaches water before the ground and the pixel
	// is shaded as water, tinted by how much of it the ray looks through. Seen from inside the ring the surface
	// is the far root of the ray-cylinder intersection.
	// The waves are anchored in the habitat's own frame, so they turn with the ring rather than sliding over it.
	// Sunlight reaches the water only if the sun is above its horizon and clears the rim (the walls' shadows).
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
			#include "../Includes/Triplanar.cginc"
			#include "../Includes/WaterSurface.cginc"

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

			sampler2D _MainTex;

			float3 centre;
			float3 axis;
			float waterRadius;      // the water's surface
			float floorRadius;
			float rimRadius;
			float halfWidth;
			float wallThickness;
			float3 dirToSun;
			float4x4 worldToHabitat;
			float4x4 habitatToWorld;

			// The planets' ocean settings (OceanSettings)
			float4 colA;
			float4 colB;
			float4 specularCol;
			float depthMultiplier;
			float alphaMultiplier;
			float smoothness;
			sampler2D waveNormalA;
			float depthDarkening;
			float depthScale;       // metres: stands in for a planet's radius in the ocean's depth and wave scales

			static const float INF = 1e20;

			float2 rayCylinder(float3 origin, float3 dir, float r)
			{
				float3 q = origin - centre;
				float3 qp = q - axis * dot(q, axis);
				float3 dp = dir - axis * dot(dir, axis);
				float a = dot(dp, dp);
				if (a < 1e-8)
				{
					return float2(INF, INF);
				}

				// From the ray's closest approach to the axis, measured directly. The quadratic's b * b - 4 * a * c
				// took the difference of two numbers growing with the square of the distance: from a few hundred km
				// away its rounding was bigger than the ring, rays that missed it hit, and the air along them lit
				// up as a bright dot and streak far brighter than the ring
				float tMid = -dot(qp, dp) / a;
				float3 closest = qp + dp * tMid;
				float h = r * r - dot(closest, closest);
				if (h < 0)
				{
					return float2(INF, INF);
				}

				float s = sqrt(h / a);
				return float2(tMid - s, tMid + s);
			}

			// 1 if the sun is above the local horizon and clears the rim (as in HabitatAtmosphere.shader), else 0
			float sunlight(float3 p)
			{
				float3 q = p - centre;
				float y = dot(q, axis);
				float tFloor = rayCylinder(p, dirToSun, floorRadius).y;
				float2 rim = rayCylinder(p, dirToSun, rimRadius);
				float tRim = rim.x > 0 ? rim.x : INF;
				float dy = dot(dirToSun, axis);
				float tWall = dy > 1e-6 ? (halfWidth - y) / dy : (dy < -1e-6 ? (-halfWidth - y) / dy : INF);
				if (!(tRim < tFloor && tRim < tWall))
				{
					return 0;
				}

				float yFar = y + dy * rim.y;
				return abs(yFar) < halfWidth + wallThickness ? 0 : 1;
			}

			fixed4 frag(v2f i) : SV_Target
			{
				fixed4 originalCol = tex2D(_MainTex, i.uv);
				float3 rayPos = _WorldSpaceCameraPos;
				float viewLength = length(i.viewVector);
				float3 rayDir = i.viewVector / viewLength;
				float sceneDepth = SceneEyeDepth(i.uv) * viewLength;

				// Where the view ray is in the water: beyond the surface cylinder (r > waterRadius)
				float3 q = rayPos - centre;
				float3 qp = q - axis * dot(q, axis);
				float2 hit = rayCylinder(rayPos, rayDir, waterRadius);
				float dstToWater, dstThroughWater;
				float camR = length(qp);
				float camAxial = dot(q, axis);
				bool outside = camR > waterRadius;
				// Beyond the water's surface counts as underwater only inside the ring (in the canal or a lake); further
				// out is the hull and space, where the water can't be seen
				bool underwater = outside && camR < waterRadius + 45 && abs(camAxial) < halfWidth;
				if (outside && !underwater)
				{
					return originalCol;
				}

				if (!underwater)
				{
					dstToWater = hit.y;                 // leaving the dry core through the far root
					dstThroughWater = INF;
				}
				else
				{
					dstToWater = 0;                     // already in the water: until the ray comes up into the air
					dstThroughWater = hit.x > 0 ? hit.x : INF;
				}

				if (dstToWater >= INF * 0.5)
				{
					return originalCol;
				}

				float waterViewDepth = min(dstThroughWater, sceneDepth - dstToWater);
				if (waterViewDepth <= 0)
				{
					return originalCol;
				}

				float3 surfacePos = rayPos + rayDir * dstToWater;
				// Only between the walls
				if (abs(dot(surfacePos - centre, axis)) > halfWidth)
				{
					return originalCol;
				}

				float3 sq = surfacePos - centre;
				float3 up = -normalize(sq - axis * dot(sq, axis));    // the surface faces the axis

				float t = 1 - exp(-waterViewDepth / depthScale * depthMultiplier);
				float alpha = 1 - exp(-waterViewDepth / depthScale * alphaMultiplier);
				float4 waterCol = lerp(colA, colB, t);

				// Waves in the habitat's own frame, so they turn with it
				float3 localPos = mul(worldToHabitat, float4(surfacePos, 1)).xyz;
				float3 localUp = normalize(mul((float3x3)worldToHabitat, up));
				// The water's surface (WaterSurface.cginc), as the planets' oceans
				float footprint = WaterFootprint(max(dstToWater, 1), rayDir, up);
				float roughness = WaterRoughness(localPos);
				float lostSlope;
				float3 swell = WaterSwell(localPos, localUp, _Time.y, footprint, roughness, lostSlope);
				float3 waveNormal = WaterDetail(localPos, swell, _Time.y, footprint, roughness, waveNormalA, lostSlope);
				waveNormal = normalize(mul((float3x3)habitatToWorld, waveNormal));

				float lit = sunlight(surfacePos + up * 1.5);
				float diffuse = saturate(lerp(dot(up, dirToSun), dot(waveNormal, dirToSun), 0.6)) * saturate(dot(up, dirToSun) * 20) * lit;
				// With the sun straight ahead, the half vector is the difference of two nearly equal directions and its
				// normalize is a NaN the bloom spreads into black blotches (OceanEffect.shader guards the same way)
				float3 halfVector = dirToSun - rayDir;
				halfVector *= rsqrt(max(dot(halfVector, halfVector), 1e-12));
				float specularAngle = acos(saturate(dot(halfVector, waveNormal)));
				float glintWidth = WaterGlintWidth(smoothness, lostSlope);
				float specularExponent = specularAngle / glintWidth;
				float specularHighlight = exp(-specularExponent * specularExponent) * lit * (1 - smoothness) / glintWidth;

				// A little sky-lit brightness even in shade, so shaded water isn't black
				waterCol.rgb *= max(diffuse, 0.08);
				waterCol += specularHighlight * (underwater ? 0 : 1) * specularCol;

				float4 finalCol = originalCol * (1 - alpha) + waterCol * alpha;
				if (!underwater)
				{
					float reflectance = WaterFresnel(rayDir, waveNormal) * skyReflection * saturate(alpha * 4);
					finalCol.rgb = lerp(finalCol.rgb, unity_AmbientSky.rgb, reflectance);
					// Foam where the bed is close under the surface (outward from the axis is down)
					float3 bed = rayPos + rayDir * sceneDepth - centre;
					float depthBelow = length(bed - axis * dot(bed, axis)) - waterRadius;
					float foam = WaterFoam(depthBelow, waterViewDepth, localPos, _Time.y) * (1 - smoothstep(1500, 4000, dstToWater));
					float3 foamLit = foamColour.rgb * (saturate(dot(up, dirToSun)) * lit + unity_AmbientSky.rgb);
					finalCol.rgb = lerp(finalCol.rgb, foamLit, foam * foamColour.a);
				}
				if (underwater)
				{
					float depthBelow = camR - waterRadius;
					finalCol.rgb *= exp(-depthBelow / depthScale * depthDarkening);
				}

				return float4(finalCol.rgb, 1);
			}
			ENDCG
		}
	}
}
