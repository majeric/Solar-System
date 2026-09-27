Shader "FairWeather/Terrain"
{
	// Fair Weather's generated ground: colour comes from the vertices (grass, rock, shore, paths), lit like
	// everything else, receiving and casting shadows
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.05
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.0

		struct Input
		{
			float4 color : COLOR;
		};

		half _Glossiness;

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			o.Albedo = IN.color.rgb;
			o.Smoothness = _Glossiness;
			o.Metallic = 0;
		}
		ENDCG
	}
	Fallback "Diffuse"
}
