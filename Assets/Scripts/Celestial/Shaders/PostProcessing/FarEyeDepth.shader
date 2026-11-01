Shader "Hidden/FarEyeDepth"
{
	// The far camera's depth, as eye depth in metres, for the near camera's effects (see SceneDepth.cginc)
	SubShader
	{
		Cull Off ZWrite Off ZTest Always

		Pass
		{
			CGPROGRAM
			#pragma vertex vert_img
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _FarRawDepth;   // the far camera's depth (CameraSplit.FarDepthFromBuffer says where from)

			float4 frag(v2f_img i) : SV_Target
			{
				return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_FarRawDepth, i.uv));
			}
			ENDCG
		}
	}
}
