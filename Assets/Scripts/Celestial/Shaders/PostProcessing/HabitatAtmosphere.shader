Shader "Hidden/HabitatAtmosphere"
{
	// The air held inside a spinning ring habitat, as a post-processing pass (after Lague's Atmosphere shader, but
	// for a ring instead of a sphere). The air fills the U-shaped channel of the ring: between the floor (radius R)
	// and the rim (radius rTop), and between the two walls (|axial| < halfWidth).
	// Along each view ray the air is marched and sunlight scattered towards the camera is added (Rayleigh scattering,
	// with real per-metre coefficients, so it only shows over long paths: the far side of the ring hazes over, the
	// lawn at your feet doesn't). Sunlight only reaches air that can see the sun over the rim: air whose sun ray hits
	// the floor or a wall, or crosses the core and strikes the far side of the ring, is in shade.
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

			float3 centre;          // ring centre (world)
			float3 axis;            // spin axis (unit, world)
			float floorRadius;      // R
			float rimRadius;        // rTop = R - wall height
			float halfWidth;        // half the floor's width
			float wallThickness;
			float fadeHeight;       // the air thins over this many metres below the rim
			float3 dirToSun;
			float3 scattering;      // Rayleigh coefficients per metre (RGB), strength already applied
			float sunIntensity;
			int numSteps;

			static const float INF = 1e20;

			// Distances along the ray where it crosses a cylinder of radius r around the axis (x < y), or (INF, INF)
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

			// Distances along the ray where it is between the walls (|axial| < w)
			float2 raySlab(float3 origin, float3 dir, float w)
			{
				float y = dot(origin - centre, axis);
				float dy = dot(dir, axis);
				if (abs(dy) < 1e-6)
				{
					return abs(y) < w ? float2(-INF, INF) : float2(INF, INF);
				}

				float t0 = (-w - y) / dy;
				float t1 = (w - y) / dy;
				return float2(min(t0, t1), max(t0, t1));
			}

			float density(float3 p)
			{
				float3 q = p - centre;
				float r = length(q - axis * dot(q, axis));
				// Spin gravity holds the air against the floor; over the wall's height it barely thins, then fades
				// out just below the rim
				return saturate((r - rimRadius) / fadeHeight);
			}

			// How much sunlight reaches a point in the air (0 in shade), and the distance it travels through air
			float sunlight(float3 p, out float airPath)
			{
				airPath = 0;
				float3 q = p - centre;
				float y = dot(q, axis);

				float tFloor = rayCylinder(p, dirToSun, floorRadius).y;
				float2 rim = rayCylinder(p, dirToSun, rimRadius);
				float tRim = rim.x > 0 ? rim.x : INF;          // leaving over the rim: heading in, first crossing
				float dy = dot(dirToSun, axis);
				float tWall = dy > 1e-6 ? (halfWidth - y) / dy : (dy < -1e-6 ? (-halfWidth - y) / dy : INF);

				if (!(tRim < tFloor && tRim < tWall))
				{
					return 0;   // the floor or a wall is in the way
				}

				airPath = tRim;
				// Out over the rim; it crosses the core and reaches the far side of the ring at rim.y. If it is
				// between the far walls there, the far side of the ring blocks it
				float yFar = y + dy * rim.y;
				return abs(yFar) < halfWidth + wallThickness ? 0 : 1;
			}

			// Scatter light along [t0, t1] of the view ray, updating the view transmittance
			float3 march(float3 origin, float3 dir, float t0, float t1, int steps, float jitter, inout float3 transmittance)
			{
				float3 light = 0;
				if (t1 <= t0)
				{
					return light;
				}

				float ds = (t1 - t0) / steps;
				float mu = dot(dir, dirToSun);
				float phase = 0.75 * (1 + mu * mu);     // Rayleigh phase function, normalised to average 1
				for (int i = 0; i < steps; i++)
				{
					float3 p = origin + dir * (t0 + (i + jitter) * ds);
					float rho = density(p);
					if (rho <= 0)
					{
						continue;
					}

					float airPath;
					float sun = sunlight(p, airPath);
					float3 sunTransmittance = exp(-scattering * airPath);
					light += transmittance * sun * sunTransmittance * scattering * rho * ds;
					transmittance *= exp(-scattering * rho * ds);
				}

				return light * phase * sunIntensity;
			}

			float4 frag(v2f i) : SV_Target
			{
				float4 col = tex2D(_MainTex, i.uv);
				float sceneDepth = SceneEyeDepth(i.uv) * length(i.viewVector);
				float3 origin = _WorldSpaceCameraPos;
				float3 dir = normalize(i.viewVector);

				// The part of the ray inside the ring's outer radius and between its walls, before the scene
				float2 outer = rayCylinder(origin, dir, floorRadius);
				float2 slab = raySlab(origin, dir, halfWidth);
				float tIn = max(max(outer.x, slab.x), 0);
				float tOut = min(min(outer.y, slab.y), sceneDepth);
				if (tOut <= tIn)
				{
					return col;
				}

				// Skip the empty core inside the rim (it splits the ray in two when the ray passes through it)
				float2 core = rayCylinder(origin, dir, rimRadius);
				float jitter = tex2Dlod(_BlueNoise, float4(i.uv * _ScreenParams.xy / 256, 0, 0)).r;
				float3 transmittance = 1;
				float3 light = 0;
				if (core.x < tOut && core.y > tIn)
				{
					light += march(origin, dir, tIn, min(core.x, tOut), numSteps / 2, jitter, transmittance);
					light += march(origin, dir, max(core.y, tIn), tOut, numSteps / 2, jitter, transmittance);
				}
				else
				{
					light += march(origin, dir, tIn, tOut, numSteps, jitter, transmittance);
				}

				return float4(col.rgb * transmittance + light, col.a);
			}
			ENDCG
		}
	}
}
