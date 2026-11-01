Shader "HumbleAbode/World Water"
{
	// The planet's rivers and lakes as meshes: lit like everything else, glossy, a little see-through with soft
	// edges (vertex alpha), and slow stripes running down the flow (uv.y is metres along the river over 4). The
	// stripes are read from the mesh's own uv, so they stay on the water as the planet turns.
	Properties
	{
		_Deep ("Deep colour", Color) = (0.10, 0.33, 0.45, 1)
		_Shallow ("Shallow colour", Color) = (0.32, 0.62, 0.64, 1)
		// What a river or lake can carry (vertex colour green and blue, WaterCharacter; WaterTint in WaterColour.hlsl)
		_SiltDeep ("Silt, deep", Color) = (0.40, 0.31, 0.20, 1)
		_SiltShallow ("Silt, shallow", Color) = (0.62, 0.52, 0.36, 1)
		_PeatDeep ("Peat, deep", Color) = (0.16, 0.09, 0.05, 1)
		_PeatShallow ("Peat, shallow", Color) = (0.50, 0.33, 0.16, 1)
		_MilkDeep ("Glacial milk, deep", Color) = (0.36, 0.70, 0.72, 1)
		_MilkShallow ("Glacial milk, shallow", Color) = (0.62, 0.86, 0.82, 1)
		_Glossiness ("Smoothness", Range(0, 1)) = 0.78
		_Flow ("Flow speed", Float) = 0.5
		// How much of it has appeared (0-1): water streamed in fades in over a second or two (Appear.cs)
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }

		CGPROGRAM
		#pragma surface surf Standard alpha:fade vertex:vert nolightmap
		#pragma target 3.0
		#include "Assets/Scripts/Celestial/Shaders/Includes/WaterColour.hlsl"

		struct Input
		{
			float4 color : COLOR;
			float2 flowUV;
		};

		fixed4 _Deep, _Shallow, _SiltDeep, _SiltShallow, _PeatDeep, _PeatShallow, _MilkDeep, _MilkShallow;
		half _Glossiness;
		float _Flow, _Appear;

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			o.flowUV = v.texcoord.xy;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float ripple = 0.5 + 0.5 * sin(IN.flowUV.y * 6.2831 * 0.5 - _Time.y * _Flow * 6.2831 + sin(IN.flowUV.x * 5.0) * 1.2);
			float depth = saturate(IN.color.r);
			float2 carried = IN.color.gb;
			float3 shallow = WaterTint(carried, _Shallow.rgb, _SiltShallow.rgb, _PeatShallow.rgb, _MilkShallow.rgb);
			float3 deep = WaterTint(carried, _Deep.rgb, _SiltDeep.rgb, _PeatDeep.rgb, _MilkDeep.rgb);
			o.Albedo = lerp(shallow, deep, depth) * (0.97 + 0.03 * ripple);
			o.Metallic = 0;
			o.Smoothness = _Glossiness - 0.05 * ripple;
			o.Alpha = WaterTintAlpha(carried, saturate(IN.color.a)) * _Appear;
		}
		ENDCG
	}
	Fallback "Diffuse"
}
