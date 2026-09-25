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
	//
	// Descending into the gas (in the spirit of Sebastian Lague's underwater effect): below the visible deck the band
	// pattern blends into one murk colour in proportion to the gas above, direct sunlight dies away while a softer
	// multiply-scattered glow reaches deeper, and the view ray stops where the gas has become opaque, so the view
	// thickens into a dull uniform fog rather than switching abruptly.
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
			#include "../Includes/GasFlowCommon.cginc"
			#include "../Includes/SimplexNoise.cginc"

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
			// Baked flow simulation (GasFlowBake.compute): rgb = colour, a = cloud tracer
			UNITY_DECLARE_TEX2DARRAY(_FlowA);
			float useFlowBake;
			// The baked pattern is a 2D map, so every sample along a view ray reads it at one point: where the ray meets
			// the visible cloud deck. Reading it at each sample's own direction would smear it through the thick shell.
			static float3 deckDir;
			static bool hitsDeck;
			static float3 flowColour;
			static float4 deckFlow;

			// Close-up detail: the baked flow can't hold detail finer than its texels, so each pixel on the deck is traced
			// a few steps further back through finer eddies (the same divergence-free turbulence as the bake, at higher
			// frequencies) before reading the bake. Folding the smooth baked colours through small eddies makes new
			// filaments and curls below the texel size, in the same style as the large-scale flow. Each finer octave only
			// switches on once it is several pixels across, so distant views are unchanged and detail keeps appearing as
			// the camera closes in.
			float fineFlowScale;     // frequency of the largest fine eddies (about a few bake texels)
			float fineFlowStrength;  // how far the gas is carried through them (in eddy sizes)
			int fineFlowOctaves;
			float fineFlowSpeed;     // how fast the fine eddies change

			float3 FineFlowTrace(float3 p, float pixelAngle)
			{
				const int STEPS = 6;
				float stepLength = fineFlowStrength / (fineFlowScale * STEPS * 2.5);
				for (int s = 0; s < STEPS; s++)
				{
					float3 gradPsi = 0;
					float frequency = fineFlowScale;
					float amplitude = 1;
					for (int o = 0; o < fineFlowOctaves; o++)
					{
						// Only eddies bigger than a few pixels (finer ones would just shimmer)
						float fade = saturate(1 / (frequency * pixelAngle * 4) - 1);
						if (fade <= 0)
						{
							break;
						}

						float3 drift = float3(0.31, 0.17, 0.23) * _Time.y * fineFlowSpeed;
						// Each finer octave moves the gas less, so the small eddies add wiggles and fine structure to the
						// large swirls instead of shredding them
						gradPsi += snoise_grad(p * frequency + drift + o * 13.7).xyz * fade * amplitude;
						frequency *= 2.3;
						amplitude *= 0.45;
					}

					p = normalize(p - cross(p, gradPsi) * stepLength);
				}

				return p;
			}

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
			float multipleScattering;
			float murkDepth;
			float4 murkColour;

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
				if (useFlowBake > 0)
				{
					// Colours from the baked flow (filaments and storms), turning with the deck, plus a little fine
					// noise so close-ups aren't soft
					// Rays that meet the deck use its colour (read once per pixel, with the close-up detail); rays passing above
					// it (the limb haze) and views from below it read at their own direction
					float4 flow = deckFlow;
					if (!hitsDeck)
					{
						float3 q = FlowRotate(dir, _Time.y * rotationSpeed);
						flow = UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowA, DirectionToFaceUV(q), 0);
					}
					float detail = 0;
					flowColour = flow.rgb;
					// Brighter (zone) gas is thicker, as in the noise version's bands
					float brightness = saturate(dot(flow.rgb, float3(0.3, 0.5, 0.2)) * 1.25);
					float densityMultiplier = lerp(1, 0.4 + brightness * 1.2, bandContrast) * (0.5 + 0.7 * saturate(brightness + detail * 0.3));
					return float2(densityMultiplier, -1);
				}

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

				// Visible deck: the height where the gas above becomes optically thick (optical depth 1)
				float deckShell = gasRadius01 - liquidRadius01;
				float deckH = saturate(-log(densityFalloff / max(deckShell * density, 1e-4) + exp(-densityFalloff)) / densityFalloff);
				float deckRadius = liquidRadius01 + deckShell * min(deckH, 0.9);
				float2 deckHit = raySphere(0, deckRadius, rayOrigin, rayDir);
				deckDir = normalize(rayOrigin + rayDir * deckHit.x);
				// Above the deck the pattern is read where each ray meets it; below it (inside the deck sphere every ray
				// would "meet" it at the camera) each sample reads its own spot
				hitsDeck = length(rayOrigin) > deckRadius && deckHit.y > 0;
				if (useFlowBake > 0 && hitsDeck)
				{
					// Angle one pixel covers on the deck, which decides how many fine octaves are worth adding
					float pixelAngle = deckHit.x * 2 / (unity_CameraProjection._m11 * _ScreenParams.y);
					float3 q = FineFlowTrace(FlowRotate(deckDir, _Time.y * rotationSpeed), pixelAngle);
					deckFlow = UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowA, DirectionToFaceUV(q), 0);
				}

				// Inside the gas, only march as far as can be seen: beyond an optical depth of about 12 nothing shows,
				// and a short ray keeps the few steps close together. What's past the cut-off is treated as opaque murk.
				bool truncated = false;
				float camR = length(rayOrigin);
				if (camR < gasRadius01)
				{
					float hCam = saturate((camR - liquidRadius01) / deckShell);
					float localExtinction = exp(-hCam * densityFalloff) * (1 - hCam) * (density * 0.9 + hazeStrength);
					float visibility = 12 / max(localExtinction, 1e-3);
					if (rayLength > visibility)
					{
						rayLength = visibility;
						truncated = true;
					}
				}

				float stepSize = rayLength / numSteps;
				float jitter = tex2Dlod(_BlueNoise, float4(i.uv * _ScreenParams.xy * _BlueNoise_TexelSize.xy, 0, 0)).r;
				float3 samplePoint = rayOrigin + rayDir * (rayStart + stepSize * jitter);

				float shellThickness = gasRadius01 - liquidRadius01;
				float cosViewSun = dot(rayDir, dirToSun);
				float phase = 1 + forwardScattering * 6 * pow(saturate(cosViewSun), 8);

				float transmittance = 1;
				float3 light = 0;
				float3 lastSampleLight = 0;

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

					float3 albedo = c.y < 0 ? flowColour : tex2Dlod(_ColourRamp, float4(c.y, 0.5, 0, 0)).rgb;
					// Deeper gas is well mixed: the pattern fades into one murk colour with the gas piled above it
					float verticalOpticalDepth = columnAbove * (density * 0.6 + hazeStrength);
					albedo = lerp(albedo, murkColour.rgb, saturate((verticalOpticalDepth - 0.7) / max(murkDepth, 0.01)));
					// Light scattered many times filters down much further than the direct beam (and a little past
					// the terminator)
					float diffuseLight = exp(-verticalOpticalDepth * 0.15) * saturate((sunCos + 0.3) * 2) * sunIntensity * multipleScattering;
					float3 scattered = (albedo * gasExtinction + hazeColour.rgb * hazeExtinction) / max(extinction, 1e-5);
					float3 sampleLight = scattered * (sunLight * phase + diffuseLight + ambient);
					lastSampleLight = sampleLight;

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

				if (truncated)
				{
					// The rest of the ray is opaque murk
					light += transmittance * lastSampleLight;
					transmittance = 0;
				}

				return float4(light + originalCol.rgb * transmittance, 1);
			}
			ENDCG
		}
	}
}
