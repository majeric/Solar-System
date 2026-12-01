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
	//
	// Layers: up to four cloud layers (each its own CloudSettings asset: height, colour, coverage, shape, speed, what
	// guides it) are marched together in one pass, so upper layers hide and shadow lower ones and gaps show the colour of
	// the layer beneath, like the white, rust and blue-grey decks at different depths on Jupiter.
	//
	// Haze scattering: each layer's haze is a scattering medium, like a sky. Its colour is the colour it scatters
	// (per channel), so thin haze glows in that colour, thick haze tends to the colour of the light falling on it, light
	// passing through it loses that colour (so sunlight reaching deeper layers is reddened, as at sunset, and whatever is
	// seen through the haze is tinted the opposite way), and it scatters with the Rayleigh phase function, like
	// Sebastian Lague's atmosphere. Light and transmittance are tracked per colour channel.
	//
	// Haze absorption: a haze that only scatters tends to white wherever it is thick (the limb, or looking through a layer
	// from inside it), whatever its colour, because thick haze sends back all the light that falls on it. A haze that also
	// absorbs (like the chromophores in Jupiter's clouds) keeps its colour there: thick haze takes the colour of its
	// albedo, scattering / (scattering + absorption) per channel.
	//
	// Band colour: on a gas giant with a flow bake, a layer's clouds can take their colour from the gas's band pattern
	// (the bake's colours, swirled by the same winds) instead of one flat colour.
	//
	// Lighting through the atmosphere: sunlight reaching each cloud sample is coloured by the planet's atmosphere
	// (the same baked optical depth and scattering coefficients the atmosphere effect uses, via AtmosphereCommon), so
	// clouds turn orange and red at sunset and dim past the terminator; shadowed parts get sky light rather than a
	// flat grey. A second target receives each pixel's cloud distance, which the atmosphere pass (drawn after the
	// clouds) uses to stop its view ray at the cloud, so clouds get the haze of the air in front of them.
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
			#include "../Includes/AtmosphereCommon.cginc"
			#include "../Includes/GasFlowCommon.cginc"

			struct v2f
			{
				float4 pos : SV_POSITION;
				float2 uv : TEXCOORD0;
				float3 viewVector : TEXCOORD1;
			};

			// One triangle covering the target (CloudEffect.Draw), from no mesh and no matrices, so the view's matrices are
			// left alone. uv matches the scene's: its v = 0 is the bottom of the picture, as depth and the composite read it
			v2f vert(uint id : SV_VertexID)
			{
				v2f output;
				float2 uv = float2((id << 1) & 2, id & 2);
				output.pos = float4(uv * 2 - 1, 0, 1);
				#if UNITY_UV_STARTS_AT_TOP
				output.pos.y = -output.pos.y;
				#endif
				output.uv = uv;
				float3 viewVector = mul(unity_CameraInvProjection, float4(uv * 2 - 1, 0, -1));
				output.viewVector = mul(unity_CameraToWorld, float4(viewVector, 0));
				return output;
			}

			static const float UNITS = 200; // cloud units per planet radius
			// March towards the sun once in this many samples along the view ray: sunlight changes far more slowly along a
			// ray than density does, and this march was most of the cost (measured 2026-10-30: 40 to 50% less on gas giants)
			static const int LIGHT_EVERY = 3;

			Texture3D<float4> NoiseTex;
			Texture3D<float4> DetailNoiseTex;
			Texture2D<float4> BlueNoise;
			SamplerState samplerNoiseTex;
			SamplerState samplerDetailNoiseTex;
			SamplerState samplerBlueNoise;

			float4x4 worldToPlanet;
			float planetRadius;   // world units
			float oceanRadius01;  // planet radii, 0 if none
			float shadowRadius01; // the solid (or liquid) body that shadows the clouds, in planet radii
			float3 dirToSun;      // planet-local
			float2 shellRadius01; // planet radii

			// Shared by all layers (from the first layer's settings)
			float detailNoiseScale;
			float3 detailWeights;
			float4 shapeNoiseWeights;
			float4 phaseParams;

			// Per layer
			#define MAX_LAYERS 4
			int numLayers;
			float4 layerShell[MAX_LAYERS];   // inner and outer radius (cloud units), bottom and top fade (fractions)
			float4 layerShape[MAX_LAYERS];   // cloud scale, coverage offset, density multiplier, detail erosion
			float4 layerColour[MAX_LAYERS];  // colour * brightness, flow warp
			float4 layerVariety[MAX_LAYERS]; // weather scale, coverage variation, small cloud ratio, size variation
			float4 layerMotion[MAX_LAYERS];  // wind speed (rad/s), speed relative to the gas deck, storm clouds, flow guide
			float4 layerHaze[MAX_LAYERS];    // haze colour, haze density at the bottom of the layer
			float4 layerHazeFalloff[MAX_LAYERS]; // x = how quickly the haze thins with height, y = flow offset (radians), z = band colour
			float4 layerHazeAbsorption[MAX_LAYERS]; // haze absorption per colour channel, relative to its scattering

			float atmosphereRadius01;  // top of the atmosphere in planet radii, 0 if none
			float atmosphereBase01;    // where the atmosphere starts, in planet radii
			float atmosphereInfluence; // 0 = white sunlight, 1 = sunlight fully coloured by the atmosphere
			float ambientStrength;     // sky light filling in the shadowed parts of the clouds

			// Gas giant flow bake: clouds form where the simulated flow carried cloud (tracer) and around storms, and
			// their noise is sampled where the gas came from, so their shapes are sheared and wound by the same winds
			UNITY_DECLARE_TEX2DARRAY(_FlowA);
			UNITY_DECLARE_TEX2DARRAY(_FlowB);
			float useFlow;
			float flowRotationSpeed;

			float gasRadius01;    // top of a gas giant's envelope in planet radii, 0 if none
			float gasDensity;
			float gasFalloff;

			int numStepsLight;
			int numStepsMain;
			float rayOffsetStrength;

			float lightAbsorptionTowardSun;
			float lightAbsorptionThroughCloud;
			float darknessThreshold;

			// Lamps shining into the clouds and rooms the clouds stay out of (CloudLocals), in the planet's space and cloud units
			#define MAX_LAMPS 8
			int numLamps;
			float4 lampPos[MAX_LAMPS];    // position, reach
			float4 lampDir[MAX_LAMPS];    // the way it shines, cosine of its cone's half angle (-1 for all round)
			float4 lampColour[MAX_LAMPS]; // colour times strength (sunlight is 1)
			#define MAX_ROOMS 16
			int numRooms;
			float4 roomCentre[MAX_ROOMS];
			float4 roomX[MAX_ROOMS];      // the room's axes, each with its half size
			float4 roomY[MAX_ROOMS];
			float4 roomZ[MAX_ROOMS];

			static float innerShellRadius;
			static float outerShellRadius;
			// Contribution-weighted distance of the cloud from the camera (cloud units), for the atmosphere pass
			static float cloudDepthSum;
			static float cloudDepthWeight;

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

			// Density of cloud layer k at a point (r = distance from the planet's centre, in cloud units)
			// Cloud density and haze density of layer k at a point
			void layerMedium(int k, float3 rayPos, float r, out float cloud, out float haze, out float3 colour)
			{
				colour = layerColour[k].rgb;
				const float baseScale = 1 / 1000.0;
				float4 shell = layerShell[k];
				float4 shape = layerShape[k];
				float4 variety = layerVariety[k];
				float4 motion = layerMotion[k];

				float heightPercent = (r - shell.x) / (shell.y - shell.x);

				float3 windPos;
				float guide = 0.5;
				float storm = 0;
				bool guided = false;
				if (useFlow > 0)
				{
					// Turn with the gas deck (at this layer's own speed, so layers slide past each other), and bend the
					// noise along the flow: sample it where the gas came from
					// A slight twist with height (like wind shear), so the 2D guide doesn't make straight vertical walls
					// (plus this layer's own offset round the planet, so stacked layers don't line up)
					float3 q = FlowRotate(rayPos / r, _Time.y * flowRotationSpeed * motion.y + (heightPercent - 0.5) * 0.06 + layerHazeFalloff[k].y);
					float3 faceUV = DirectionToFaceUV(q);
					float4 flowA = UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowA, faceUV, 0);
					float4 flowB = UNITY_SAMPLE_TEX2DARRAY_LOD(_FlowB, faceUV, 0);
					// The warp grows with height, so each height reads the noise from a different place: one warp at every
					// height carried the 2D flow's fine streaks straight up through the layer as curtains, seen from inside
					// it (2026-10-29). The top, which is what shows from orbit, keeps the full warp
					float warp = layerColour[k].w * lerp(0.4, 1, saturate(heightPercent));
					windPos = normalize(lerp(q, flowB.xyz, warp)) * r;
					storm = flowB.w;
					// The clouds take on the colour of the gas's bands where they are
					colour = lerp(colour, flowA.rgb, layerHazeFalloff[k].z);

					// What decides where this layer is thick: the carried cloud tracer, the bright zones or the dark belts
					int guideType = (int)motion.w;
					float luminance = dot(flowA.rgb, float3(0.3, 0.5, 0.2));
					guided = guideType < 3;
					guide = guideType == 0 ? flowA.a : guideType == 1 ? saturate((luminance - 0.62) * 2.5 + 0.5) : saturate((0.62 - luminance) * 2.5 + 0.5);
				}
				else
				{
					// Wind: the whole layer turns around the planet's axis
					float sw, cw;
					sincos(_Time.y * motion.x, sw, cw);
					windPos = float3(cw * rayPos.x - sw * rayPos.z, rayPos.y, sw * rayPos.x + cw * rayPos.z);
				}

				// Each layer reads a different part of the noise, so layers don't repeat each other's shapes
				float3 uvw = windPos * baseScale * shape.x + k * float3(0.37, 0.61, 0.23);
				float3 shapeSamplePos = uvw + float3(0.05, 0, 0);

				// Weather: a low-frequency field that raises cover in some regions (merging clouds into big banks) and
				// lowers it in others, and chooses between big and small clouds
				float4 weather = NoiseTex.SampleLevel(samplerNoiseTex, uvw * variety.x + float3(0.31, 0.17, 0.73), 0);
				// Lumpy tops and bases: the height profile is shifted up and down by the noise, so a layer's underside is
				// an uneven ceiling rather than a flat wall
				float lumpyHeight = heightPercent + (NoiseTex.SampleLevel(samplerNoiseTex, uvw * 1.7 + float3(0.7, 0.3, 0.1), 0).r - 0.5) * 0.6;
				float coverageShift = ((guided ? guide : weather.r) - 0.5) * variety.y + storm * motion.z;
				if (guided)
				{
					// The guide is a 2D map, the same at every height, so its edges stood as vertical walls the whole
					// depth of the layer, seen from inside it (2026-10-29). Clouds rise from the layer's base as high as
					// the guide is strong, as convection builds cumulus where it is strongest: towers in the thick of a
					// zone, low decks at its edges, and the walls become slopes and domes
					float reach = saturate(0.3 + guide * 0.85 + storm * 0.5);
					lumpyHeight /= reach;
				}
				float heightGradient = smoothstep(0, shell.z, lumpyHeight) * (1 - smoothstep(1 - shell.w, 1, lumpyHeight));
				float smallMask = smoothstep(0.35, 0.65, weather.g) * variety.w;

				float4 normalizedShapeWeights = shapeNoiseWeights / dot(shapeNoiseWeights, 1);
				float bigShape = dot(NoiseTex.SampleLevel(samplerNoiseTex, shapeSamplePos, 0), normalizedShapeWeights);
				float smallShape = dot(NoiseTex.SampleLevel(samplerNoiseTex, shapeSamplePos * variety.z + float3(0.5, 0.21, 0.37), 0), normalizedShapeWeights);
				float shapeFBM = lerp(bigShape, smallShape, smallMask) * heightGradient;
				float baseShapeDensity = shapeFBM + (shape.y + coverageShift) * 0.1;
				// Haze: a thin scattering medium filling the layer between the clouds, thinning with height (and fading in
				// and out at the layer's bottom and top)
				haze = layerHaze[k].w * exp(-saturate(heightPercent) * layerHazeFalloff[k].x) * smoothstep(0, 0.1, heightPercent) * (1 - smoothstep(0.9, 1, heightPercent));
				cloud = 0;
				if (baseShapeDensity <= 0)
				{
					return;
				}

				// Detail noise erodes the edges more than the centres
				float3 detailSamplePos = uvw * detailNoiseScale + float3(0.05125, 0, 0);
				float4 detailNoise = DetailNoiseTex.SampleLevel(samplerDetailNoiseTex, detailSamplePos, 0);
				float3 normalizedDetailWeights = detailWeights / dot(detailWeights, 1);
				float detailFBM = dot(detailNoise.rgb, normalizedDetailWeights);
				float oneMinusShape = 1 - shapeFBM;
				float detailErodeWeight = oneMinusShape * oneMinusShape * oneMinusShape;
				float cloudDensity = baseShapeDensity - (1 - detailFBM) * detailErodeWeight * shape.w;
				// The height gradient also applies to the coverage offset, so even solid decks thin out at the top
				cloud = max(0, cloudDensity) * shape.z * 0.1 * heightGradient;
			}

			// The medium at a point, summed over the layers containing it: cloud density and colour (blended by density),
			// and the haze's scattering and extinction per colour channel (each layer's scatter colour times its haze density,
			// plus its absorption)
			void sampleMedium(float3 rayPos, out float cloud, out float3 cloudColour, out float3 hazeScattering, out float3 hazeExtinction)
			{
				float r = length(rayPos);
				cloud = 0;
				hazeScattering = 0;
				hazeExtinction = 0;
				float3 weighted = 0;
				[loop]
				for (int k = 0; k < numLayers; k++)
				{
					if (r < layerShell[k].x || r > layerShell[k].y)
					{
						continue;
					}

					float layerCloud, layerHazeDensity;
					float3 colour;
					layerMedium(k, rayPos, r, layerCloud, layerHazeDensity, colour);
					cloud += layerCloud;
					weighted += layerCloud * colour;
					hazeScattering += layerHazeDensity * layerHaze[k].rgb;
					hazeExtinction += layerHazeDensity * (layerHaze[k].rgb + layerHazeAbsorption[k].rgb);
				}

				cloudColour = cloud > 0 ? weighted / cloud : 1;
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

			// Sunlight (per colour channel) reaching a point: through the clouds towards the sun (grey, with a floor for light
			// scattered in from around the cloud) and through the haze (which takes out its own colour)
			float3 lightmarch(float3 rayOrigin)
			{
				// The planet itself shadows the night side (sky light still reaches it; see atmosphereLight)
				if (raySphere(shadowRadius01 * UNITS, rayOrigin, dirToSun).y > 0)
				{
					return 0;
				}

				float dstThroughShellToSun = raySphere(outerShellRadius, rayOrigin, dirToSun).y;
				float stepSize = dstThroughShellToSun / numStepsLight;
				float cloudDepth = 0;
				float3 hazeDepth = 0;
				for (int s = 0; s < numStepsLight; s++)
				{
					rayOrigin += dirToSun * stepSize;
					float cloud;
					float3 cloudColour, hazeScattering, hazeExtinction;
					sampleMedium(rayOrigin, cloud, cloudColour, hazeScattering, hazeExtinction);
					cloudDepth += cloud;
					hazeDepth += hazeExtinction;
				}

				float cloudTransmittance = exp(-cloudDepth * stepSize * lightAbsorptionTowardSun);
				float cloudLight = darknessThreshold + cloudTransmittance * (1 - darknessThreshold);
				return cloudLight * exp(-hazeDepth * stepSize);
			}

			// Light arriving at a point in the cloud layer from outside the clouds: sunlight coloured by the atmosphere it
			// has crossed, and sky light from the air above
			void atmosphereLight(float3 rayPos, out float3 sunColour, out float3 skyColour)
			{
				float r = length(rayPos);
				float cosSun = dot(rayPos / r, dirToSun);
				// Twilight: the sky stays faintly lit a little past the terminator
				float daylight = saturate(cosSun * 3 + 0.3);

				sunColour = 1;
				float3 sky = 1;
				if (atmosphereRadius01 > atmosphereBase01)
				{
					float height01 = (r / UNITS - atmosphereBase01) / (atmosphereRadius01 - atmosphereBase01);
					float3 zenith = SunTransmittance(height01, 1);
					// Relative to the sun overhead: sunlit terrain isn't dimmed by the atmosphere either, so clouds stay
					// white at noon and only the extra air towards a low sun reddens and dims them
					float3 relative = saturate(SunTransmittance(height01, cosSun) / max(zenith, 1e-4));
					sunColour = lerp(1, relative, atmosphereInfluence);

					// The column above scatters light out of the sunbeam: that light, normalised, is the sky's colour
					float3 scattered = 1 - zenith;
					scattered /= max(max(scattered.r, scattered.g), max(scattered.b, 1e-4));
					// Half sky colour, half white: clouds are also lit by light bounced off other clouds
					sky = lerp(1, lerp(1, scattered, 0.5) * (0.5 + 0.5 * sunColour), atmosphereInfluence);
				}

				else if (gasRadius01 > 0)
				{
					// Gas giants: sunlight dimmed by the gas above, with the same estimate the gas envelope shader uses,
					// so the clouds darken towards the terminator along with the gas around them
					float thickness = gasRadius01 - oceanRadius01;
					float h = saturate((r / UNITS - oceanRadius01) / thickness);
					float columnAbove = thickness * (exp(-h * gasFalloff) - exp(-gasFalloff)) / gasFalloff;
					float sunOpticalDepth = columnAbove * gasDensity * 0.6 / max(cosSun + 0.12, 0.03);
					sunColour = exp(-sunOpticalDepth) * saturate((cosSun + 0.12) * 5);
				}

				skyColour = sky * ambientStrength * (daylight + 0.06);
			}

			// Lamplight reaching a point in the cloud: each lamp's colour inside its cone, fading to nothing at its reach, and
			// dimmed by the cloud on the way as the cloud at the point would dim it
			float3 lampLight(float3 p, float cloud)
			{
				float3 light = 0;
				[loop]
				for (int k = 0; k < numLamps; k++)
				{
					float3 d = p - lampPos[k].xyz;
					float dist = length(d);
					float reach = lampPos[k].w;
					if (dist >= reach)
					{
						continue;
					}
					float cosAngle = dot(d / max(dist, 1e-4), lampDir[k].xyz);
					float outer = lampDir[k].w;
					float cone = outer <= -1 ? 1 : smoothstep(outer, lerp(outer, 1, 0.35), cosAngle);
					float fade = saturate(1 - (dist / reach) * (dist / reach));
					light += lampColour[k].rgb * cone * fade * fade * exp(-cloud * dist * lightAbsorptionThroughCloud * 0.5);
				}

				return light;
			}

			// The longest step that still samples a lamp's light finely enough near it (lamps light a few hundred metres;
			// the march's own steps there are about two hundred)
			float lampStep(float3 p)
			{
				float step = 3.402823466e+38;
				[loop]
				for (int k = 0; k < numLamps; k++)
				{
					float reach = lampPos[k].w;
					if (length(p - lampPos[k].xyz) < reach * 1.2)
					{
						step = min(step, reach / 12);
					}
				}

				return step;
			}

			// How far along the ray it is to leave the rooms the point stands in (following on through rooms that open into
			// each other), 0 outside them
			float roomExit(float3 o, float3 d)
			{
				float t = 0;
				[loop]
				for (int hop = 0; hop < 3; hop++)
				{
					float3 p = o + d * t;
					float exitT = 0;
					[loop]
					for (int k = 0; k < numRooms; k++)
					{
						float3 q = p - roomCentre[k].xyz;
						float3 lq = float3(dot(q, roomX[k].xyz), dot(q, roomY[k].xyz), dot(q, roomZ[k].xyz));
						float3 h = float3(roomX[k].w, roomY[k].w, roomZ[k].w);
						if (all(abs(lq) < h))
						{
							float3 ld = float3(dot(d, roomX[k].xyz), dot(d, roomY[k].xyz), dot(d, roomZ[k].xyz));
							ld += (ld >= 0 ? 1e-7 : -1e-7);
							float3 far = max((-h - lq) / ld, (h - lq) / ld);
							exitT = max(exitT, min(far.x, min(far.y, far.z)));
						}
					}
					if (exitT <= 0)
					{
						break;
					}
					t += exitT + 1e-4;
				}

				return t;
			}

			// Distance along the ray to the next boundary of any cloud layer (or a large value if there is none ahead)
			float distanceToNextBoundary(float3 pos, float3 dir)
			{
				float nearest = 3.402823466e+38;
				float b = dot(pos, dir);
				float r2 = dot(pos, pos);
				[loop]
				for (int k = 0; k < numLayers; k++)
				{
					for (int side = 0; side < 2; side++)
					{
						float radius = side == 0 ? layerShell[k].x : layerShell[k].y;
						float disc = b * b - (r2 - radius * radius);
						if (disc > 0)
						{
							float root = sqrt(disc);
							float near = -b - root;
							float far = -b + root;
							if (near > 1e-3) nearest = min(nearest, near);
							else if (far > 1e-3) nearest = min(nearest, far);
						}
					}
				}

				return nearest;
			}

			// Thickness of the thinnest layer containing a radius, or 0 if it is in clear air between layers. Points a hair
			// outside a boundary count as inside: rays start exactly on a layer's outer sphere, and rounding would otherwise
			// class some of them as clear air and jump them straight across the layer (holes speckled through the clouds).
			float layerThicknessAt(float r)
			{
				const float tolerance = 0.05;
				float thickness = 0;
				[loop]
				for (int k = 0; k < numLayers; k++)
				{
					if (r >= layerShell[k].x - tolerance && r <= layerShell[k].y + tolerance)
					{
						float t = layerShell[k].y - layerShell[k].x;
						thickness = thickness > 0 ? min(thickness, t) : t;
					}
				}

				return thickness;
			}

			// Marches from rayOrigin along rayDir for the given distance. The march knows where the layers are: through
			// clear air it jumps straight to the next layer boundary, and inside a layer it takes steps of a fraction of
			// that layer's thickness (growing gently with distance from the camera). Every layer, however thin or far,
			// gets enough samples not to show slices, and no steps are wasted on empty air. The start is shifted by a
			// fraction of a step per pixel (jitter), which the composite pass smooths out.
			void march(float3 rayOrigin, float3 rayDir, float distance, float dstFromCamera, float jitter, inout float3 transmittance, inout float3 lightEnergy, inout float gasDepth)
			{
				bool inGas = gasRadius01 > 0;
				float cosViewSun = dot(rayDir, dirToSun);
				float phaseVal = phase(cosViewSun);
				// Rayleigh phase function (normalised to average 1), as in a sky
				float hazePhase = 0.75 * (1 + cosViewSun * cosViewSun);
				// numStepsMain sets the steps across a layer's thickness (at the camera): half the main step count, about the
				// density a single layer got when the march spread its steps evenly along the whole view ray
				float stepsPerLayer = max(4, numStepsMain / 2.0);
				float t = 0;
				bool first = true;
				int lightAge = LIGHT_EVERY;
				float3 sunLight = 0;

				[loop]
				for (int s = 0; s < 256 && t < distance; s++)
				{
					float3 rayPos = rayOrigin + rayDir * t;
					float thickness = layerThicknessAt(length(rayPos));
					if (thickness <= 0)
					{
						// Clear air: jump to where the next layer starts
						float jump = distanceToNextBoundary(rayPos, rayDir);
						if (jump > distance - t)
						{
							break;
						}

						if (inGas)
						{
							gasDepth += gasExtinction(rayPos) * jump / UNITS;
						}

						t += jump + 0.01;
						first = true;
						lightAge = LIGHT_EVERY; // a new layer: what the last one worked out says nothing here
						continue;
					}

					float stepSize = max(0.05, thickness / stepsPerLayer * (1 + (dstFromCamera + t) / (UNITS * 1.5)));
					stepSize = min(stepSize, distanceToNextBoundary(rayPos, rayDir) + 0.01);
					if (numLamps > 0)
					{
						stepSize = min(stepSize, max(0.02, lampStep(rayPos)));
					}
					if (first)
					{
						// Offset the first sample in each layer by the pixel's jitter
						t += stepSize * jitter;
						rayPos = rayOrigin + rayDir * t;
						first = false;
					}
					// No step reaches past the end of the ray (a wall a few metres off counted a whole step of cloud in front
					// of it: fog inside a cabin or a room in a cloud layer)
					if (t >= distance)
					{
						break;
					}
					stepSize = min(stepSize, distance - t);

					float cloud;
					float3 cloudColour, hazeScattering, hazeExtinction;
					sampleMedium(rayPos, cloud, cloudColour, hazeScattering, hazeExtinction);
					if (inGas)
					{
						// The gas in front veils the cloud: it both lights and hides less of the scene, fading into the gas
						gasDepth += gasExtinction(rayPos) * stepSize / UNITS;
						float veil = exp(-gasDepth);
						cloud *= veil;
						hazeScattering *= veil;
						hazeExtinction *= veil;
					}

					if (cloud > 0 || any(hazeExtinction > 0))
					{
						float3 sunColour, skyColour;
						atmosphereLight(rayPos, sunColour, skyColour);
						float3 lamp = numLamps > 0 ? lampLight(rayPos, cloud) : 0;
						if (gasRadius01 > 0)
						{
							// Gas giants: the clouds are composited over the finished gas, so an unlit cloud would also hide
							// the sunlit gas in front of it (black holes along the terminator). Unlit clouds fade instead;
							// on the night side the gas behind them is dark anyway. Lamplight lights them as the sun does
							float lit = saturate(max(max(sunColour.r, max(sunColour.g, sunColour.b)), max(lamp.r, max(lamp.g, lamp.b))) * 4);
							cloud *= lit;
							hazeScattering *= lit;
							hazeExtinction *= lit;
						}

						if (lightAge >= LIGHT_EVERY)
						{
							sunLight = lightmarch(rayPos);
							lightAge = 0;
						}
						lightAge++;
						float3 sun = sunColour * sunLight;
						// Light scattered towards the camera per unit length: clouds (grey scattering, tinted by their
						// colour) and haze (scattering its own colour, with the sky's phase function)
						float3 source = cloud * cloudColour * (sun * phaseVal + skyColour + lamp) + hazeScattering * (sun * hazePhase + skyColour + lamp);
						float3 extinction = cloud * lightAbsorptionThroughCloud + hazeExtinction;
						float3 stepTransmittance = exp(-extinction * stepSize);
						// Exact over the step for a constant medium; tends to source * stepSize for a thin one
						lightEnergy += transmittance * source * (1 - stepTransmittance) / max(extinction, 1e-5);

						float weight = dot(transmittance * (1 - stepTransmittance), 1.0 / 3);
						cloudDepthSum += (dstFromCamera + t) * weight;
						cloudDepthWeight += weight;

						transmittance *= stepTransmittance;
						if (max(transmittance.r, max(transmittance.g, transmittance.b)) < 0.01)
						{
							break;
						}
					}
					t += stepSize;
				}
			}

			float2 squareUV(float2 uv)
			{
				return uv * _ScreenParams.xy / 1000;
			}

			struct FragOutput
			{
				float4 colour : SV_Target0; // cloud light, transmittance
				float4 depth : SV_Target1;  // rgb = transmittance per channel, a = distance from the camera to the cloud (planet radii)
			};

			FragOutput frag(v2f i)
			{
				FragOutput output;
				output.colour = float4(0, 0, 0, 1);
				output.depth = float4(1, 1, 1, 1e4);
				cloudDepthSum = 0;
				cloudDepthWeight = 0;

				innerShellRadius = shellRadius01.x * UNITS;
				outerShellRadius = shellRadius01.y * UNITS;

				// Ray in the planet's local space, in cloud units
				float3 camPos = mul(worldToPlanet, float4(_WorldSpaceCameraPos, 1)).xyz * UNITS;
				float3 rayDir = normalize(mul((float3x3)worldToPlanet, i.viewVector));
				float toCloudUnits = UNITS / planetRadius;

				// Scene depth (terrain etc.) and the ocean sphere, which is not in the depth buffer
				float sceneDepth = SceneEyeDepth(i.uv) * length(i.viewVector) * toCloudUnits;
				// (from under the sea the view leaves the water and never meets it again: the sea stops nothing there)
				float oceanDepth = oceanRadius01 > 0 && length(camPos) >= oceanRadius01 * UNITS ? raySphere(oceanRadius01 * UNITS, camPos, rayDir).x : 3.402823466e+38;
				float depth = min(sceneDepth, oceanDepth);

				float2 shellHitInfo = rayShellInfo(camPos, rayDir);
				float dstToShell = shellHitInfo.x;
				float dstThroughShell = min(shellHitInfo.y, depth - dstToShell);

				// From inside a station's room, the cloud starts where the view leaves the room
				if (numRooms > 0)
				{
					float clear = roomExit(camPos, rayDir);
					if (clear > dstToShell && dstThroughShell > 0)
					{
						float cut = min(clear - dstToShell, dstThroughShell);
						dstToShell += cut;
						dstThroughShell -= cut;
					}
				}

				if (dstThroughShell > 0)
				{
					float jitter = BlueNoise.SampleLevel(samplerBlueNoise, squareUV(i.uv * 3), 0).r * rayOffsetStrength;
					float3 shellEntryPoint = camPos + rayDir * dstToShell;

					// Near section of the shell
					float gasDepth = gasRadius01 > 0 ? gasDepthAbove(shellEntryPoint, rayDir) : 0;
					float3 lightEnergy = 0;
					float3 transmittance = 1;
					march(shellEntryPoint, rayDir, dstThroughShell, dstToShell, jitter, transmittance, lightEnergy, gasDepth);

					// Far section of the shell (when looking through the gap above the planet's limb)
					float3 rayExitPoint = shellEntryPoint + rayDir * (dstThroughShell + 0.1);
					shellHitInfo = rayShellInfo(rayExitPoint, rayDir);
					dstToShell = shellHitInfo.x;
					dstThroughShell = min(shellHitInfo.y, depth - length(camPos - rayExitPoint) - dstToShell);
					if (dstThroughShell > 0 && max(transmittance.r, max(transmittance.g, transmittance.b)) > 0.01)
					{
						shellEntryPoint = rayExitPoint + rayDir * dstToShell;
						march(shellEntryPoint, rayDir, dstThroughShell, length(shellEntryPoint - camPos), jitter, transmittance, lightEnergy, gasDepth);
					}

					// Alpha keeps the average transmittance (for the atmosphere pass); the second target has it per channel
					output.colour = float4(lightEnergy, dot(transmittance, 1.0 / 3));
					output.depth.rgb = transmittance;
					if (cloudDepthWeight > 1e-4)
					{
						output.depth.a = cloudDepthSum / cloudDepthWeight / UNITS;
					}
				}

				return output;
			}
			ENDCG
		}
	}
}
