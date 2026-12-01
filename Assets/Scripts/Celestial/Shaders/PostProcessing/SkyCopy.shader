Shader "Hidden/SkyCopy"
{
	// The finished picture copied for the stars and the galaxy, which fade behind a bright sky by reading it a frame
	// later. Its alpha says which pixels are sky (nothing solid in the depth): read without it, a lit building in last
	// frame's picture dimmed the stars where it had stood, and its outline trailed across the sky as the view turned.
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
			#pragma vertex vert_img
			#pragma fragment frag
			#include "UnityCG.cginc"
			#include "../Includes/SceneDepth.cginc"

			sampler2D _MainTex;
			float _SkyBeyond;   // eye depth (m) past which a pixel is sky

			float4 frag(v2f_img i) : SV_Target
			{
				float3 colour = tex2D(_MainTex, i.uv).rgb;
				return float4(colour, SceneEyeDepth(i.uv) >= _SkyBeyond ? 1 : 0);
			}
			ENDCG
		}
	}
}
