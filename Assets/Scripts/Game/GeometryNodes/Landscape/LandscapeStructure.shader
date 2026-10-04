// The landscape test scene's buildings: Geometry Nodes' vertex-coloured meshes as HumbleAbode/Structure draws them
// (vertex colours, alpha 0 marks glass, glossier), and at night some windows lit. The graphs give no window data, so
// a window is a cell of the glass about 2.4 m wide and a floor high, in world space; a hash of its cell picks whether
// it's lit and in which light (homes warm, some white, a few cool). _LandscapeNight (0 day, 1 night) is a global set
// by LandscapeDayNight, so it isn't a material property.
Shader "GeometryNodes/Landscape Structure"
{
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.6
		_LitShare ("Share of windows lit at night", Range(0, 1)) = 0.4
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.3
		_WindowWidth ("Window width (m)", Float) = 2.4
		_FloorHeight ("Floor height (m)", Float) = 4.2
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.0
		#pragma multi_compile_instancing

		struct Input
		{
			float4 color : COLOR;
			float3 worldPos;
			float3 worldNormal;
		};

		half _Glossiness, _GlassGlossiness, _LitShare, _WindowStrength;
		float _WindowWidth, _FloorHeight;
		float _LandscapeNight;

		float Hash(float3 c)
		{
			return frac(sin(dot(c, float3(127.1, 311.7, 74.7))) * 43758.5453);
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float glass = 1 - IN.color.a;
			o.Albedo = IN.color.rgb;
			o.Smoothness = lerp(_Glossiness, _GlassGlossiness, glass);
			o.Metallic = 0;

			if (glass > 0.5 && _LandscapeNight > 0.001)
			{
				// The window's cell: across the wall (whichever horizontal axis it runs along) and by floor
				float3 n = normalize(IN.worldNormal);
				float along = abs(n.x) > abs(n.z) ? IN.worldPos.z : IN.worldPos.x;
				float3 cell = float3(floor(along / _WindowWidth), floor(IN.worldPos.y / _FloorHeight), floor(dot(IN.worldPos.xz, float2(0.013, 0.017))));
				float pick = Hash(cell);
				float lit = step(pick, _LitShare);
				float tint = Hash(cell + 17.3);
				float3 light = tint < 0.6 ? float3(1.0, 0.78, 0.45) : tint < 0.88 ? float3(1.0, 0.95, 0.85) : float3(0.65, 0.8, 1.0);
				o.Emission = light * _WindowStrength * lit * _LandscapeNight;
			}
		}
		ENDCG
	}

	Fallback "Diffuse"
}
