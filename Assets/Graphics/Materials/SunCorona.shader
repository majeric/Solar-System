Shader "Celestial/Sun Corona"
{
	// The sun's glow, on a camera-facing quad centred on the sun: a smooth halo that falls off quickly from the limb
	// (the bloom effect does the rest), with a few very faint, broad streamers reaching further out and slowly turning.
	// No fine rays. UVs run -1..1 across the quad; the quad spans _Extent sun radii from the centre. Additive and HDR.
	Properties
	{
		_Color ("Orbit line colour", Color) = (1, 0.8, 0.3, 1)
		_HaloColour ("Halo colour", Color) = (1, 0.72, 0.42, 1)
		_Extent ("Quad half-size in sun radii", Float) = 3.2
		_HaloIntensity ("Halo intensity (HDR)", Float) = 1.8
		_HaloFalloff ("Halo falloff (higher = tighter)", Float) = 5.5
		_StreamerColour ("Streamer colour", Color) = (1, 0.8, 0.6, 1)
		_StreamerIntensity ("Streamer intensity (HDR)", Float) = 0.35
		_StreamerFalloff ("Streamer falloff (higher = shorter)", Float) = 1.6
		_StreamerCount ("Streamers round the sun", Float) = 5
		_Speed ("Turning speed", Float) = 0.01
	}
	SubShader
	{
		// Drawn at the end of the opaque queue rather than with the transparents: the planet effects (oceans, clouds, gas
		// envelopes, atmospheres) run as an opaque image effect, between the two, so only things drawn before them are
		// hidden behind a planet. As a transparent the corona was drawn over them and shone through planets.
		Tags { "Queue" = "AlphaTest+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off
		Cull Off
		Blend One One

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
				float4 vertex : SV_POSITION;
				float2 uv : TEXCOORD0;
				float eyeDepth : TEXCOORD1;
			};

			float4 _HaloColour, _StreamerColour;
			float _Extent, _HaloIntensity, _HaloFalloff, _StreamerIntensity, _StreamerFalloff, _StreamerCount, _Speed;
			float _CameraSplitDistance;   // CameraSplit: where the near camera hands over to the far one (0: no split)

			// Value noise round the circle, after Inigo Quilez (shadertoy.com/user/iq)
			float hash(float n) { return frac(sin(n) * 43758.5453); }
			float circleNoise(float angle, float count, float t)
			{
				float x = (angle / 6.2831853 + 0.5) * count + t;
				float i = floor(x), f = frac(x);
				f = f * f * (3 - 2 * f);
				// wrap the lattice round the circle so there is no seam
				return lerp(hash(fmod(i, count)), hash(fmod(i + 1, count)), f);
			}

			v2f vert(appdata v)
			{
				v2f o;
				o.vertex = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv * 2 - 1;
				o.eyeDepth = -UnityObjectToViewPos(v.vertex).z;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				// With the view split between two cameras (CameraSplit), both draw the strip where they overlap (90-100 km).
				// Close to the sun the quad reaches through that strip, and drawn twice this additive glow showed as a bright
				// band with straight edges. So the two cameras share it out at one seam inside the overlap, 95 km: the near
				// camera (its far plane is the split) draws the glow in front of the seam, the far camera (its near plane is
				// out past half the split) behind it. Both test the same view depth, so the halves meet with no gap. Any
				// other camera (the Scene view) draws all of it.
				if (_CameraSplitDistance > 0)
				{
					float seam = _CameraSplitDistance * 0.95;
					bool nearCamera = abs(_ProjectionParams.z - _CameraSplitDistance) < 1;
					bool farCamera = _ProjectionParams.y > _CameraSplitDistance * 0.5;
					if ((nearCamera && i.eyeDepth >= seam) || (farCamera && i.eyeDepth < seam)) discard;
				}

				float r = length(i.uv) * _Extent;   // distance from the centre in sun radii
				float height = max(0, r - 1);        // above the limb
				float edgeFade = saturate((_Extent - r) * 1.5) * saturate(r - 0.95);

				// Smooth halo, brightest at the limb and gone within a fraction of a radius
				float halo = exp(-height * _HaloFalloff);
				float3 colour = _HaloColour.rgb * halo * _HaloIntensity;

				// Streamers: a few broad, soft lobes that reach further, turning very slowly
				float angle = atan2(i.uv.y, i.uv.x);
				float t = _Time.y * _Speed;
				float lobes = circleNoise(angle, _StreamerCount, t) * 0.7 + circleNoise(angle, _StreamerCount * 2, -t * 1.3 + 3) * 0.3;
				lobes = pow(saturate(lobes), 2.5);
				colour += _StreamerColour.rgb * lobes * exp(-height * _StreamerFalloff) * _StreamerIntensity;

				return float4(colour * edgeFade, 1);
			}
			ENDCG
		}
	}
}
