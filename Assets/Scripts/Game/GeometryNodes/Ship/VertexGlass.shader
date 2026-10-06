Shader "Heliopause/Vertex Glass"
{
	// Glass tinted by its vertex colour: the colour is the tint and its alpha how much light the glass holds back (a
	// graph's Canopy Tint, the shuttle's canopy). Lit and glossy like everything else, so the sun glints on it, and
	// seen through, so the cabin shows from outside and the sky from inside. Both faces of a pane use it (the graph
	// builds the inside as its own, turned faces).
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.9
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off

		CGPROGRAM
		#pragma surface surf Standard alpha:premul
		#pragma target 3.0

		struct Input
		{
			float4 color : COLOR;
		};

		half _Glossiness;

		void surf(Input i, inout SurfaceOutputStandard o)
		{
			o.Albedo = i.color.rgb;
			o.Alpha = i.color.a;
			o.Metallic = 0;
			o.Smoothness = _Glossiness;
		}
		ENDCG
	}
	FallBack Off
}
