Shader "Heliopause/Nav Hologram"
{
	// The navigation station's hologram (NavHologram.cs): a display, like the HUD and the screens, so it glows by itself
	// (additive, unlit) and lights nothing. Two kinds of geometry share it:
	// - lines (UV w = 1): strips with the line's direction in the normal and the side and half width in the UVs; each
	//   vertex is pushed across the line, square to the camera, so lines keep their width however the display turns;
	// - surfaces (UV w = 0): the bodies' spheres, faint in the middle and bright at the rim, as a projected shell.
	// Faint scan lines drift up the display (measured from its centre, _NavHoloCentre and _NavHoloUp, set each frame,
	// never from world positions: far from the origin those would shimmer).
	Properties
	{
		_Tint ("Tint", Color) = (1, 1, 1, 1)
		_Intensity ("Intensity", Float) = 1
		_ScanDensity ("Scan lines per metre", Float) = 260
		_ScanStrength ("Scan line strength", Range(0, 1)) = 0.3
		// The navigation station's display sets Always: it stands over the desk and the desk hid its far half (Majeric,
		// 2026-10-29: "The display is overtop the 3D geometry of the workstation"); the nav ball keeps LessEqual
		[Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth test", Float) = 4
	}
	SubShader
	{
		Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off
		ZTest [_ZTest]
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
				float3 normal : NORMAL;
				float4 uv : TEXCOORD0;
				float4 color : COLOR;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float4 color : COLOR;
				float3 worldNormal : TEXCOORD0;
				float3 worldPos : TEXCOORD1;
				float2 kind : TEXCOORD2;   // x: 1 for a line; y: across the line, -1 to 1
			};

			float4 _Tint;
			float _Intensity;
			float _ScanDensity;
			float _ScanStrength;
			float4 _NavHoloCentre;
			float4 _NavHoloUp;

			v2f vert(appdata v)
			{
				v2f o;
				float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
				o.kind = float2(v.uv.w, v.uv.x);
				o.worldNormal = 0;
				if (v.uv.w > 0.5)
				{
					// Across the line and square to the view; a line pointing straight at the camera has no across,
					// so fall back to any direction rather than normalising zero (a NaN vertex)
					float3 along = mul((float3x3)unity_ObjectToWorld, v.normal);
					float3 across = cross(along, _WorldSpaceCameraPos - worldPos);
					float len = length(across);
					across = len > 1e-12 ? across / len : float3(0, 1, 0);
					worldPos += across * (v.uv.x * v.uv.y);
				}
				else
				{
					o.worldNormal = UnityObjectToWorldNormal(v.normal);
				}

				o.worldPos = worldPos;
				o.pos = mul(UNITY_MATRIX_VP, float4(worldPos, 1));
				o.color = v.color * _Tint;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				float brightness;
				if (i.kind.x > 0.5)
				{
					// A bright core fading to the edges, so thin lines don't look stepped
					brightness = 1 - 0.65 * i.kind.y * i.kind.y;
				}
				else
				{
					float3 n = i.worldNormal;
					float nLen = length(n);
					n = nLen > 1e-6 ? n / nLen : float3(0, 1, 0);
					float3 toCam = _WorldSpaceCameraPos - i.worldPos;
					float vLen = length(toCam);
					float3 view = vLen > 1e-6 ? toCam / vLen : float3(0, 0, 1);
					float rim = 1 - abs(dot(n, view));
					brightness = 0.14 + 0.95 * rim * rim * rim;
				}

				float height = dot(i.worldPos - _NavHoloCentre.xyz, _NavHoloUp.xyz);
				float scan = 1 - _ScanStrength * (0.5 + 0.5 * sin((height * _ScanDensity - _Time.y * 0.6) * 6.2831853));
				float3 colour = i.color.rgb * i.color.a * brightness * scan * _Intensity;
				return float4(colour, 1);
			}
			ENDCG
		}
	}
}
