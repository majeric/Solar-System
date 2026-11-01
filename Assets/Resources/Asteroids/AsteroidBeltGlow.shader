Shader "Celestial/Asteroid Belt Glow"
{
	// The asteroid belt as a band across the sky: the sunlight scattered by its dust and by the rocks too small or too
	// far to draw, ray-marched through the belt's volume (AsteroidBelt.SetGlowParameters). The volume is the belt's own:
	// its radial profile (the soft edges and the Kirkwood gaps, as AsteroidBelt.Density has them, widened by the rocks'
	// eccentricities), its thickness (a Gaussian, the rocks' inclinations times their distance from the sun), faint dusty
	// streaks and ringlets turning with it. Lit by the sun alone, falling off with the square of the distance from it,
	// scattered with two Henyey-Greenstein lobes: forwards (the dust: the band glows looking towards the sun) and
	// backwards (the rocks, brightest with the sun behind the viewer).
	//
	// Drawn by each game camera as one quad over the whole screen (the vertex shader puts it there), added to what's
	// drawn. Each camera marches only its own stretch of the ray: up to whatever it drew in front (a planet hides the
	// belt behind it, from the camera's depth texture), and with the view split (CameraSplit), the near camera up to a
	// seam at 95% of the split and the far camera beyond it, as the dots share it (AsteroidImpostor.shader). Nothing
	// nearer than a quarter of _GlowFade.x counts, fading in to all of it at _GlowFade.x, and with the camera in the
	// thick of the belt the whole glow drops to _GlowFade.y, so it never fogs the view where the rocks and gravel are.
	SubShader
	{
		Tags { "Queue" = "AlphaTest+59" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
		ZWrite Off
		ZTest Always
		Cull Off
		Blend One One

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma target 4.5
			#include "UnityCG.cginc"

			UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
			sampler2D _FarEyeDepth;   // the far camera has no depth texture: its depth from the frame before (CameraSplit)
			float4 _AsteroidSunPosition;
			float4 _AsteroidSunColour;
			float _CameraSplitDistance;   // CameraSplit: where the near camera hands over to the far one (0: no split)

			float4 _GlowEx;         // the belt's plane: two axes in it
			float4 _GlowEy;
			float4 _GlowNormal;     // and its normal
			float4 _GlowShape;      // inner and outer radius, edge width, inclination spread
			float4 _GlowBounds;     // the volume marched: smallest and largest radius, half-height; the middle radius
			float4 _GlowGaps;       // up to four gaps: radius,
			float4 _GlowGapWidths;  // half-width (0: no gap)
			float4 _GlowGapDepths;  // and depth
			float4 _GlowLight;      // brightness per metre, forward g, backward g (negative), forward share
			float4 _GlowAlbedo;
			float4 _GlowFade;       // near fade distance (m), what's left inside the belt
			float4 _GlowNoise;      // amount, scale (m), the belt's turn (radians), steps

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv : TEXCOORD0;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float4 screen : TEXCOORD0;
				float3 ray : TEXCOORD1;   // world direction with an eye depth of 1 (so its length turns eye depth to distance)
			};

			v2f vert(appdata v)
			{
				v2f o;
				float2 ndc = v.uv * 2 - 1;
				// Over the whole screen, between the near and far planes (the depth test is off). Flipped as the projection
				// is when drawing into a texture, so the screen position below comes out upright, as the depth texture is
				o.pos = float4(ndc.x, ndc.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE * 0.5, 1);
				o.screen = ComputeScreenPos(o.pos);
				// The view ray as the planet effects make it (Atmosphere.shader): in the camera's own space, z forwards
				float3 view = mul(unity_CameraInvProjection, float4(ndc, 0, -1)).xyz;
				o.ray = mul(unity_CameraToWorld, float4(view, 0)).xyz;
				return o;
			}

			float Smooth01(float x)
			{
				x = saturate(x);
				return x * x * (3 - 2 * x);
			}

			// How crowded the belt is at a distance from the sun, 0..1 (as AsteroidBelt.Density)
			float Radial(float r)
			{
				float e = _GlowShape.z;
				float d = Smooth01((r - (_GlowShape.x - e)) / (2 * e)) * Smooth01((_GlowShape.y + e - r) / (2 * e));
				[unroll]
				for (int k = 0; k < 4; k++)
				{
					float w = _GlowGapWidths[k];
					if (w > 0)
					{
						float x = (r - _GlowGaps[k]) / w;
						d *= 1 - _GlowGapDepths[k] * exp(-x * x);
					}
				}

				return d;
			}

			float Hash3(float3 p)
			{
				p = frac(p * 0.3183099 + 0.1);
				p *= 17;
				return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
			}

			float Noise3(float3 x)
			{
				float3 i = floor(x);
				float3 f = frac(x);
				f = f * f * (3 - 2 * f);
				return lerp(
					lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
					lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y),
					f.z);
			}

			float Noise1(float x)
			{
				float i = floor(x);
				float f = frac(x);
				f = f * f * (3 - 2 * f);
				return lerp(frac(sin(i * 12.9898) * 43758.5453), frac(sin((i + 1) * 12.9898) * 43758.5453), f);
			}

			// Henyey-Greenstein, scaled so scattering the same every way is 1
			float HG(float g, float cosTheta)
			{
				float m = 1 + g * g - 2 * g * cosTheta;
				return (1 - g * g) / (m * sqrt(m));
			}

			// Where a ray is within R of the belt's axis, in the belt's plane: the distance squared is a quadratic in t
			bool Cylinder(float2 o, float2 d, float R, out float2 t)
			{
				float a = dot(d, d);
				float b = dot(o, d);
				float c = dot(o, o) - R * R;
				t = float2(0, 0);
				if (a < 1e-10)
				{
					// Looking straight along the axis
					t = float2(-1e30, 1e30);
					return c <= 0;
				}

				float disc = b * b - a * c;
				if (disc <= 0) return false;
				float q = -(b + (b >= 0 ? 1 : -1) * sqrt(disc));   // the stable form: roots q/a and c/q
				float t0 = q / a;
				float t1 = c / q;
				t = float2(min(t0, t1), max(t0, t1));
				return true;
			}

			float4 frag(v2f i) : SV_Target
			{
				float2 uv = i.screen.xy / i.screen.w;
				float rayLength = length(i.ray);
				float3 dir = i.ray / rayLength;

				// This camera's stretch of the ray, in eye depth
				float eyeNear = 0;
				float eyeFar = min(LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv)), _ProjectionParams.z);
				if (_CameraSplitDistance > 0)
				{
					float seam = _CameraSplitDistance * 0.95;
					bool nearCamera = abs(_ProjectionParams.z - _CameraSplitDistance) < 1;
					bool farCamera = _ProjectionParams.y > _CameraSplitDistance * 0.5;
					if (nearCamera) eyeFar = min(eyeFar, seam);
					if (farCamera)
					{
						eyeNear = seam;
						eyeFar = min(tex2D(_FarEyeDepth, uv).r, _ProjectionParams.z);
					}
				}

				float fade = _GlowFade.x;
				float2 span = float2(max(eyeNear * rayLength, 0.25 * fade), eyeFar * rayLength);
				if (span.y <= span.x) discard;

				// Relative to the sun, in the belt's terms
				float3 o = _WorldSpaceCameraPos - _AsteroidSunPosition.xyz;
				float2 o2 = float2(dot(o, _GlowEx.xyz), dot(o, _GlowEy.xyz));
				float2 d2 = float2(dot(dir, _GlowEx.xyz), dot(dir, _GlowEy.xyz));
				float oh = dot(o, _GlowNormal.xyz);
				float dh = dot(dir, _GlowNormal.xyz);

				// Within the slab the belt's thickness fills
				float hMax = _GlowBounds.z;
				if (abs(dh) > 1e-7)
				{
					float ta = (-hMax - oh) / dh;
					float tb = (hMax - oh) / dh;
					span = float2(max(span.x, min(ta, tb)), min(span.y, max(ta, tb)));
				}
				else if (abs(oh) > hMax) discard;

				// Within its outer edge, less the hole in the middle: up to two pieces
				float2 outer;
				if (!Cylinder(o2, d2, _GlowBounds.y, outer)) discard;
				span = float2(max(span.x, outer.x), min(span.y, outer.y));
				if (span.y <= span.x) discard;
				float2 first = span;
				float2 second = float2(0, 0);
				float2 inner;
				if (Cylinder(o2, d2, _GlowBounds.x, inner))
				{
					first = float2(span.x, min(span.y, inner.x));
					second = float2(max(span.x, inner.y), span.y);
				}

				float length1 = max(0, first.y - first.x);
				float total = length1 + max(0, second.y - second.x);
				if (total <= 0) discard;

				// The samples spread evenly over both pieces, each pixel's offset by a fraction of a step (interleaved
				// gradient noise) so the steps blur into grain instead of banding
				int steps = max(4, (int)_GlowNoise.w);
				float ds = total / steps;
				float jitter = frac(52.9829189 * frac(dot(uv * _ScreenParams.xy, float2(0.06711056, 0.00583715))));
				float turnSin, turnCos;
				sincos(_GlowNoise.z, turnSin, turnCos);
				float rMid = _GlowBounds.w;
				float scale = _GlowNoise.y;
				float sum = 0;
				[loop]
				for (int k = 0; k < steps; k++)
				{
					float s = (k + jitter) * ds;
					float t = s < length1 ? first.x + s : second.x + (s - length1);
					float x = o2.x + d2.x * t;
					float y = o2.y + d2.y * t;
					float h = oh + dh * t;
					float r = sqrt(x * x + y * y);
					float sigma = max(r * _GlowShape.w, 1);
					float density = Radial(r) * exp(-0.5 * h * h / (sigma * sigma));
					if (density < 1e-4) continue;

					// Dusty streaks turning with the belt, and faint ringlets
					float2 turned = float2(x * turnCos + y * turnSin, -x * turnSin + y * turnCos);
					float n = 0.6 * Noise3(float3(turned, h * 2) / scale) + 0.4 * Noise1(r / (0.3 * scale));
					density *= max(0, 1 + _GlowNoise.x * (2 * n - 1));

					// The sunlight reaching here (by the square of the distance from the sun, 1 at the belt's middle),
					// scattered towards the camera: the angle between the light's way and the way back to the camera
					float3 p = o + dir * t;
					float fromSun = max(length(p), 1);
					float cosTheta = dot(p / fromSun, -dir);
					float phase = lerp(HG(_GlowLight.z, cosTheta), HG(_GlowLight.y, cosTheta), _GlowLight.w);
					float falloff = rMid / fromSun;
					sum += density * phase * falloff * falloff * smoothstep(0.25 * fade, fade, t);
				}

				// Fainter with the camera in the thick of the belt (where the gravel and rocks take over)
				float rc = length(o2);
				float sc = max(rc * _GlowShape.w, 1);
				float here = Radial(rc) * exp(-0.5 * oh * oh / (sc * sc));
				float inside = lerp(1, _GlowFade.y, saturate(here));

				float3 colour = sum * ds * _GlowLight.x * inside * _GlowAlbedo.rgb * _AsteroidSunColour.rgb;
				return float4(colour, 0);
			}
			ENDCG
		}
	}
}
