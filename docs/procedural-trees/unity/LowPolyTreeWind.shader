Shader "Tutorial/Low-poly tree (wind)"
{
	// Vertex-coloured, flat-shaded, and swaying. The bending is the cheap kind from Crysis (GPU Gems 3, chapter
	// 16, simplified): the whole tree leans with the wind by a curve of its height, so the root is stiff and the
	// top loose, and the leaves add a shiver of their own. TreeMesh writes uv.x = 1 on leaves (0 on wood) and
	// uv.y = height up the tree, so the shader needs no other data.
	Properties
	{
		_Color ("Colour", Color) = (1, 1, 1, 1)
		_Wind ("Wind (direction xz, strength w)", Vector) = (1, 0, 0.3, 0.5)
		_Sway ("Sway (m at the top, in a strength-1 wind)", Float) = 0.6
		_Flutter ("Leaf flutter (m)", Float) = 0.06
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert addshadow
		#pragma multi_compile_instancing
		#pragma target 3.5

		fixed4 _Color;
		float4 _Wind;
		float _Sway, _Flutter;

		struct Input
		{
			float4 color : COLOR;
		};

		void vert(inout appdata_full v)
		{
			// Every tree gets its own phase from where it stands, so a forest doesn't sway in step
			float3 origin = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
			float phase = dot(origin.xz, float2(0.37, 0.61));
			float height = saturate(v.texcoord.y);
			float leaf = v.texcoord.x;

			// Main bending: a slow gust, squared height so the trunk hardly moves and the crown does
			float gust = 0.5 + 0.5 * sin(_Time.y * 1.3 + phase);
			float bend = _Wind.w * gust * height * height * _Sway;
			v.vertex.xz += normalize(_Wind.xz + 1e-4) * bend;

			// Detail bending: the leaves shiver, each blob a little out of step with its neighbours
			float shiver = sin(_Time.y * 6 + v.vertex.x * 3 + v.vertex.z * 2 + phase);
			v.vertex.xyz += v.normal * (leaf * _Flutter * _Wind.w * shiver);
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			o.Albedo = IN.color.rgb * _Color.rgb;
			o.Smoothness = 0.1;
			o.Metallic = 0;
		}
		ENDCG
	}
	Fallback "Diffuse"
}
