Shader "Heliopause/Vertex Glow"
{
	// Light strips: lit like everything else, and giving out their vertex colour (a graph's Trim Glow) as the lamps they
	// are, the thin lines along the shuttle's hull. They glow on themselves only: they light nothing round them.
	Properties
	{
		_Strength ("Glow strength", Range(0, 4)) = 1.5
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

		half _Strength;

		void surf(Input i, inout SurfaceOutputStandard o)
		{
			o.Albedo = i.color.rgb * 0.3;
			o.Emission = i.color.rgb * _Strength;
			o.Metallic = 0;
			o.Smoothness = 0.4;
		}
		ENDCG
	}
	FallBack "Diffuse"
}
