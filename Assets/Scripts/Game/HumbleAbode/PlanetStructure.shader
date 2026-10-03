Shader "HumbleAbode/Structure"
{
	// Buildings and street furniture on a planet (the pilot town on Humble Abode): the building grammar's vertex
	// colours (alpha 0 marks glass), lit like everything else, the same as FairWeather/Structure but without the
	// ring's floor bounce and sky, which a planet doesn't have (its own sky light is the scene's ambient). Night is the
	// planet's: a point is in night when the sun is below its horizon, from _PlanetCentre and _ToSun (world, set each
	// frame by PilotTown). Each window's share of light comes from its uv.x, as on the ring.
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
		_WindowLight ("Window light", Color) = (1.0, 0.78, 0.45, 1)
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.4
		// How much of it has appeared (0-1): a place streamed in dissolves in over a second or two (Appear.cs)
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
		[HideInInspector] _PlanetCentre ("Planet centre", Vector) = (0, 0, 0, 0)
		[HideInInspector] _ToSun ("Direction to the sun", Vector) = (0, 0, 0, 0)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert
		#pragma target 3.0

		struct Input
		{
			float4 color : COLOR;
			float lit;
			float tint;
			float3 worldPos;
			float4 screenPos;
		};

		half _Glossiness, _GlassGlossiness, _WindowStrength, _Appear;
		fixed4 _WindowLight;
		float4 _PlanetCentre, _ToSun;

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			o.lit = v.texcoord.x;
			o.tint = v.texcoord.y;
		}

		// 1 once the sun is below this point's horizon
		float Night(float3 worldPos)
		{
			if (dot(_ToSun.xyz, _ToSun.xyz) < 0.5) return 0;
			float3 up = normalize(worldPos - _PlanetCentre.xyz);
			return saturate((0.08 - dot(up, _ToSun.xyz)) * 5);
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			if (_Appear < 0.999)
			{
				// The same interleaved-gradient dither as the wild's fades
				float2 pixel = floor(IN.screenPos.xy / max(IN.screenPos.w, 1e-5) * _ScreenParams.xy);
				clip(_Appear - frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.0001);
			}

			float glass = 1 - IN.color.a;
			o.Albedo = IN.color.rgb;
			o.Smoothness = lerp(_Glossiness, _GlassGlossiness, glass);
			o.Metallic = 0;
			float3 light = IN.tint < 0.25 ? _WindowLight.rgb : IN.tint < 0.5 ? float3(1.0, 0.62, 0.30)
				: IN.tint < 0.75 ? float3(1.0, 0.96, 0.88) : float3(0.62, 0.80, 1.0);
			float on = step(IN.lit, 0.5) * glass * Night(IN.worldPos);
			o.Emission = light * _WindowStrength * on;
		}
		ENDCG
	}
	Fallback "Diffuse"
}
