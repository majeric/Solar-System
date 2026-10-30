Shader "Custom/Lamp Glow"
{
	// Stand-in light for street lamps too far away to carry a real Light, so the whole string of lamps up the curve
	// of a habitat can be seen at night. Additive, with a soft radial falloff over a quad (UVs 0..1).
	// Billboard mode: the quad turns to face the camera and never shrinks below Min Pixels, a glow on the lamp head,
	// and fades out between Fade Start and Fade End from the camera: held at Min Pixels, every lamp of a habitat seen
	// from hundreds of kilometres landed on the same few pixels, and their glows added up to a blob brighter than the
	// sun (Majeric, 2026-10-03).
	// Otherwise it stays where it is: a pool of light lying on the ground.
	// Drawn after the planet effects (queue 2510, past the image effects' opaque cut-off at 2500), so neither air nor
	// cloud covers a glow. Drawn before them, the effects would have hidden it wherever the glow stands in front of
	// what they read from depth: a glow writes none, so the sea, the clouds and the whole sky's haze were laid over a
	// near lamp as if it were not there (2026-10-29).
	Properties
	{
		[HDR] _Color ("Colour", Color) = (1, 0.78, 0.5, 1)
		_Intensity ("Intensity", Float) = 1
		_Falloff ("Falloff (higher = tighter)", Float) = 2
		[Toggle] _Billboard ("Billboard", Float) = 0
		_MinPixels ("Billboard minimum size, pixels", Float) = 4
		_FadeStart ("Billboard fades from (m)", Float) = 10000
		_FadeEnd ("Billboard gone at (m)", Float) = 50000
	}
	SubShader
	{
		Tags { "Queue" = "AlphaTest+60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off
		Cull Off
		Blend One One
		Offset -1, -1

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float2 uv : TEXCOORD0;
				float fade : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			UNITY_INSTANCING_BUFFER_START(Props)
				UNITY_DEFINE_INSTANCED_PROP(float, _Intensity)
			UNITY_INSTANCING_BUFFER_END(Props)

			float4 _Color;
			float _Falloff;
			float _Billboard;
			float _MinPixels;
			float _FadeStart;
			float _FadeEnd;

			v2f vert(appdata v)
			{
				v2f o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.uv = v.uv;
				o.fade = 1;
				if (_Billboard > 0.5)
				{
					// Grow the quad in view space around its centre, at least _MinPixels tall on screen
					float3 centre = mul(UNITY_MATRIX_V, float4(mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz, 1)).xyz;
					float worldSize = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
					float depth = max(-centre.z, 0.01);
					float metresPerPixel = 2 * depth / (unity_CameraProjection._m11 * _ScreenParams.y);
					float size = max(worldSize, _MinPixels * metresPerPixel);
					o.pos = mul(UNITY_MATRIX_P, float4(centre + float3(v.vertex.xy * size, 0), 1));
					o.fade = saturate((_FadeEnd - depth) / max(1, _FadeEnd - _FadeStart));
				}
				else
				{
					o.pos = UnityObjectToClipPos(v.vertex);
				}

				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float r = length(i.uv - 0.5) * 2;
				float glow = pow(saturate(1 - r), _Falloff);
				return float4(_Color.rgb * glow * i.fade * UNITY_ACCESS_INSTANCED_PROP(Props, _Intensity), 1);
			}
			ENDCG
		}
	}
}
