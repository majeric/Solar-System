Shader "Celestial/Asteroid Impostor"
{
	// A far rock, too small for a mesh: a lit dot on a camera-facing quad. Its brightness is the sunlight a rough sphere
	// sends towards the camera at its phase angle (the angle sun-rock-camera: a full rock with the sun behind the viewer,
	// a thin crescent looking towards the sun), so a band of dots dims and brightens across the sky as the belt's real
	// lighting does. Never drawn smaller than _MinPixels: a smaller rock fades instead, its light spread over that dot, so
	// dots don't flicker as they cross pixels.
	//
	// So that a near rock reads as a rock and not a star: the closer a dot is to becoming a mesh (_ResolvePixels), the more
	// it's shaded as a lit ball (its sunward side bright, its night side dark, a crescent looking towards the sun), and
	// the more light it sends, the bigger it's drawn (_DotGrowth) with a soft halo round it (_DotHalo) for the bloom to
	// pick up. A far, faint dot stays a small soft point. Blended premultiplied: the dot itself covers what's behind it,
	// the halo only adds light. At the end of the opaque queue like the sun's corona, so a planet in front hides them and
	// the planet effects draw over them.
	Properties
	{
		_MinPixels ("Smallest dot (radius, pixels)", Float) = 1.4
		_Brightness ("Brightness", Float) = 1.2
		_DotGrowth ("Growth of bright dots", Float) = 0.8
		_DotHalo ("Halo", Float) = 0.3
		_DotSoftness ("Softness", Range(0, 1)) = 0.6
		_ResolvePixels ("Size a dot becomes a mesh (radius, pixels)", Float) = 2.5
	}
	SubShader
	{
		Tags { "Queue" = "AlphaTest+60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off
		Cull Off
		Blend One OneMinusSrcAlpha

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 4.5
			#include "UnityCG.cginc"
			#include "AsteroidCommon.cginc"

			float _MinPixels;
			float _Brightness;
			float _DotGrowth;
			float _DotHalo;
			float _DotSoftness;
			float _ResolvePixels;
			float _CameraSplitDistance;   // CameraSplit: where the near camera hands over to the far one (0: no split)

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float2 uv : TEXCOORD0;         // across the quad, in the dot's own radii (the quad reaches out to its growth)
				float3 colour : TEXCOORD1;     // the rock's colour in full sunlight
				float4 light : TEXCOORD2;      // the sun's direction in view space (xyz), the phase law's light (w)
				float4 shape : TEXCOORD3;      // coverage, how resolved (0: a point, 1: about to be a mesh), growth, halo
				float eyeDepth : TEXCOORD4;
			};

			v2f vert(appdata v, uint instanceID : SV_InstanceID)
			{
				AsteroidRock rock = AsteroidInstance(instanceID);
				float3 centre = rock.positionRadius.xyz;
				float radius = rock.positionRadius.w * dot(rock.stretch.xyz, float3(1, 1, 1)) / 3;

				// Drawn at least _MinPixels across, the light kept the same by fading it in proportion
				float dist = length(centre - _WorldSpaceCameraPos);
				float pixelsPerRadian = unity_CameraProjection._m11 * _ScreenParams.y * 0.5;
				float pixels = radius / max(dist, 1) * pixelsPerRadian;
				float drawn = max(radius, _MinPixels * dist / pixelsPerRadian);
				float share = radius / drawn;

				// Lambert sphere's phase law: (sin a + (pi - a) cos a) / pi
				float3 toSun = normalize(_AsteroidSunPosition.xyz - centre);
				float3 toCamera = normalize(_WorldSpaceCameraPos - centre);
				float phaseAngle = acos(clamp(dot(toSun, toCamera), -1, 1));
				float phase = (sin(phaseAngle) + (UNITY_PI - phaseAngle) * cos(phaseAngle)) / UNITY_PI;
				float3 colour = rock.colour.rgb * _AsteroidSunColour.rgb * _Brightness;

				// How much light the dot sends, against a fully lit one about to become a mesh: bright, near dots grow and
				// get a halo, far faint ones don't
				float lum = dot(colour * phase, float3(0.2126, 0.7152, 0.0722));
				float strength = saturate(sqrt(max(lum, 0)) * pixels / max(_ResolvePixels, 0.1));
				float growth = 1 + max(_DotGrowth, 0) * strength;
				float resolved = saturate((pixels - _MinPixels) / max(_ResolvePixels - _MinPixels, 0.1));

				float2 corner = v.uv * 2 - 1;
				float3 right = UNITY_MATRIX_V[0].xyz;
				float3 up = UNITY_MATRIX_V[1].xyz;
				float3 world = centre + (right * corner.x + up * corner.y) * (drawn * growth);

				v2f o;
				o.pos = UnityWorldToClipPos(world);
				o.uv = corner * growth;
				o.colour = colour;
				o.light = float4(mul((float3x3)UNITY_MATRIX_V, toSun), phase);
				o.shape = float4(share * share, resolved, growth, max(_DotHalo, 0) * strength);
				o.eyeDepth = -mul(UNITY_MATRIX_V, float4(world, 1)).z;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				// Both halves of the split view draw the strip where they overlap (90-100 km), and a blended dot drawn twice
				// would be twice as bright there: the near camera draws the dots in front of a seam at 95 km, the far camera
				// those behind it (as in SunCorona.shader)
				if (_CameraSplitDistance > 0)
				{
					float seam = _CameraSplitDistance * 0.95;
					bool nearCamera = abs(_ProjectionParams.z - _CameraSplitDistance) < 1;
					bool farCamera = _ProjectionParams.y > _CameraSplitDistance * 0.5;
					if ((nearCamera && i.eyeDepth >= seam) || (farCamera && i.eyeDepth < seam)) discard;
				}

				float r = length(i.uv);
				float coverage = i.shape.x;
				float resolved = i.shape.y;
				float growth = i.shape.z;

				// The dot: a disc with a soft edge (nearly hard at softness 0, a cone at 1)
				float core = saturate((1.1 - r) / (0.2 + 0.8 * _DotSoftness));

				// Shaded as a lit ball the more it's resolved: the disc's normal (view space, facing the camera) against the
				// sun, times 1.5 so that at full phase its average over the disc is the phase law's 1 (a Lambert ball
				// averages 2/3 of its brightest)
				float3 normal = float3(i.uv, sqrt(saturate(1 - r * r)));
				float ball = saturate(dot(normal, i.light.xyz)) * 1.5;
				float lit = lerp(i.light.w, ball, resolved * step(r, 1));

				// The halo, out to the grown quad's edge: faint, and only adding light
				float x = r / growth;
				float halo = i.shape.w * exp(-4 * x * x) * saturate(1 - x);

				float3 rgb = i.colour * (core * lit + halo * i.light.w) * coverage;
				float alpha = core * coverage;
				if (alpha <= 0 && halo <= 1e-4) discard;
				return float4(rgb, alpha);
			}
			ENDCG
		}
	}
}
