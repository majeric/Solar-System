Shader "Hidden/CabinFlood"
{
	// The ship's cabin, flooded through its open hatch: the view fades within a few metres into the liquid's own
	// colour, as it does under water. The world's ocean and star effects already count the cabin as inside their
	// medium, but they fade over hundreds of metres or kilometres (the scale of a sea or a star), so across a cabin
	// they show nothing. This is the same fade at the scale of a room. Glowing media (a star's plasma, lava) give their
	// own light; the rest are dim, lit only by the cabin's lamps. Only drawn while the camera is in a flooded cabin
	// (CabinFlood.cs).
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

			struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
			struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 viewVector : TEXCOORD1; };

			v2f vert(appdata v)
			{
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				o.uv = v.uv;
				float3 viewVector = mul(unity_CameraInvProjection, float4(v.uv * 2 - 1, 0, -1));
				o.viewVector = mul(unity_CameraToWorld, float4(viewVector, 0));
				return o;
			}

			sampler2D _MainTex;
			float4 floodColour;   // the liquid's colour (HDR for a glowing one)
			float visibility;     // metres through which the view fades into it
			float amount;         // how full the cabin is, 0..1
			float tint;           // how much the liquid colours even what's right in front of the eyes

			float4 frag(v2f i) : SV_Target
			{
				float4 original = tex2D(_MainTex, i.uv);
				float dst = SceneEyeDepth(i.uv) * length(i.viewVector);
				float fog = 1 - exp(-dst / visibility);
				// Light through the liquid takes on its colour before it's hidden by it
				float3 tinted = original.rgb * lerp(float3(1, 1, 1), saturate(floodColour.rgb / max(max(floodColour.r, floodColour.g), max(floodColour.b, 1e-3))), tint);
				float3 result = lerp(tinted, floodColour.rgb, fog);
				return float4(lerp(original.rgb, result, amount), original.a);
			}
			ENDCG
		}
	}
}
