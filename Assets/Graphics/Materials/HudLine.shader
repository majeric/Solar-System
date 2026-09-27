Shader "UI/Hud Line"
{
	// Lines and panels for the HUD (see HudCanvas). Each line is a quad; uv.y runs 0..1 across its width and uv.x holds
	// the quad's half-width in canvas pixels. Mode 0 draws the crisp core with a one-pixel antialiased edge (panels are
	// quads marked with a huge half-width, so they fill solidly). Mode 1 draws the glow: a soft falloff across a much
	// wider quad, added as light, the HUD's own bloom.
	Properties
	{
		_MainTex ("Texture", 2D) = "white" {}
		_Mode ("Mode (0 core, 1 glow)", Float) = 0
		_GlowFalloff ("Glow falloff", Float) = 2.2
		[Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src blend", Float) = 5
		[Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst blend", Float) = 10
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
		Cull Off
		Lighting Off
		ZWrite Off
		ZTest [unity_GUIZTestMode]
		Blend [_SrcBlend] [_DstBlend]

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float4 color : COLOR;
				float2 uv : TEXCOORD0;
			};

			struct v2f
			{
				float4 pos : SV_POSITION;
				float4 color : COLOR;
				float2 uv : TEXCOORD0;
			};

			float _Mode;
			float _GlowFalloff;

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.color = v.color;
				o.uv = v.uv;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				float across = abs(i.uv.y * 2 - 1);            // 0 at the centre line, 1 at the quad's edge
				if (_Mode > 0.5)
				{
					float glow = pow(saturate(1 - across), _GlowFalloff);
					return float4(i.color.rgb * glow * i.color.a, 0);
				}

				float halfWidth = i.uv.x;
				float fromCentre = across * halfWidth;           // pixels
				float coverage = saturate(halfWidth - fromCentre); // 1-pixel antialiased edge
				return float4(i.color.rgb, i.color.a * coverage);
			}
			ENDCG
		}
	}
}
