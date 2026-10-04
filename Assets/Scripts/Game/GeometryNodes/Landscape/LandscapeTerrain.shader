// The landscape test scene's ground, in Sebastian Lague's dappled look (his Earth shader, Humble Abode's): each place
// has a low and a high colour (from _LowMap and _HighMap, painted from LandscapeMap's biomes over the whole map), and a
// noise texture read in world space at two scales dapples between them; steep ground turns to banded rock. Fields
// draw their rows: alternate strips of the low (soil) and high (crop) colour, along x or z as the map says.
Shader "GeometryNodes/Landscape Terrain"
{
	Properties
	{
		[NoScaleOffset] _LowMap ("Low Colours (A: row strength)", 2D) = "white" {}
		[NoScaleOffset] _HighMap ("High Colours (A: field: 0 none, 0.5 rows along z, 1 along x)", 2D) = "white" {}
		_MapSize ("Map Size (m)", Float) = 1000
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale ("Noise Scale (per m)", Float) = 0.02
		_NoiseScale2 ("Noise Scale 2 (per m)", Float) = 0.1
		_Dapple ("Dapple Strength", Range(0, 3)) = 1.6
		_RowSpacing ("Row Spacing (m)", Float) = 2.8
		_DotSize ("Circle Cell (m)", Float) = 0.7
		_DotShade ("Circle Shade Shift", Range(0, 0.6)) = 0.12
		_DotHue ("Circle Hue Shift", Range(0, 0.3)) = 0.02
		_DotCover ("Circle Cover", Range(0, 1)) = 0.75
		[Header(Steep Terrain)]
		_SteepLow ("Steep Colour Low", Color) = (0.53, 0.49, 0.19, 1)
		_SteepHigh ("Steep Colour High", Color) = (0.15, 0.07, 0, 1)
		_SteepBands ("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength ("Band Strength", Range(-1, 1)) = 0.5
		_SteepnessThreshold ("Steep Threshold", Range(0, 1)) = 0.5
		_FlatToSteepBlend ("Flat to Steep Blend", Range(0, 0.3)) = 0.1
		_FlatToSteepNoise ("Flat to Steep Noise", Range(0, 0.2)) = 0.1
		_MinHeight ("Lowest Ground (m)", Float) = -40
		_MaxHeight ("Highest Ground (m)", Float) = 260
		_Glossiness ("Smoothness", Range(0, 1)) = 0.05
	}

	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		LOD 200

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows
		#pragma target 3.5

		sampler2D _LowMap;
		sampler2D _HighMap;
		sampler2D _NoiseTex;
		float _MapSize;
		float _NoiseScale;
		float _NoiseScale2;
		float _Dapple;
		float _RowSpacing;
		float _DotSize, _DotShade, _DotHue, _DotCover;
		float4 _SteepLow;
		float4 _SteepHigh;
		float _SteepBands;
		float _SteepBandStrength;
		float _SteepnessThreshold;
		float _FlatToSteepBlend;
		float _FlatToSteepNoise;
		float _MinHeight;
		float _MaxHeight;
		float _Glossiness;

		struct Input
		{
			float3 worldPos;
			float3 worldNormal;
		};

		// Lague's Math.cginc Blend: 0 below start, 1 above, smooth over blendDst
		float Blend(float start, float blendDst, float x)
		{
			return smoothstep(start - blendDst / 2, start + blendDst / 2, x);
		}

		// Lague's Triplanar.cginc, in world space
		float4 Triplanar(float3 p, float3 n, float scale)
		{
			float3 w = n * n;
			w /= max(dot(w, 1), 1e-5);
			return tex2D(_NoiseTex, p.zy * scale) * w.x + tex2D(_NoiseTex, p.xz * scale) * w.y + tex2D(_NoiseTex, p.xy * scale) * w.z;
		}

		float Hash(float2 c, float salt)
		{
			return frac(sin(dot(c, float2(127.1, 311.7)) + salt * 74.7) * 43758.5453);
		}

		// A colour turned about the grey axis by angle (radians)
		float3 Hue(float3 c, float angle)
		{
			const float3 k = float3(0.57735, 0.57735, 0.57735);
			float s = sin(angle), co = cos(angle);
			return c * co + cross(k, c) * s + k * dot(k, c) * (1 - co);
		}

		// The circle over p (in cells): its shade and hue shifts and how much of it covers p (Dappled.shader's)
		float3 Circle(float2 p)
		{
			float2 cell = floor(p);
			float3 best = 0;
			for (int j = -1; j <= 1; j++)
			for (int i = -1; i <= 1; i++)
			{
				float2 c = cell + float2(i, j);
				if (Hash(c, 4) > _DotCover) continue;
				float2 centre = c + float2(Hash(c, 1), Hash(c, 2));
				float radius = lerp(0.35, 0.75, Hash(c, 3));
				float cover = 1 - smoothstep(radius - 0.06, radius + 0.06, length(p - centre));
				if (cover > best.z) best = float3(Hash(c, 5) * 2 - 1, Hash(c, 6) * 2 - 1, cover);
			}

			return best;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float3 n = normalize(IN.worldNormal);
			float2 uv = IN.worldPos.xz / _MapSize;
			float4 low = tex2D(_LowMap, uv);
			float4 high = tex2D(_HighMap, uv);
			float4 noise = Triplanar(IN.worldPos, n, _NoiseScale);
			float4 noise2 = Triplanar(IN.worldPos, n, _NoiseScale2);
			float height01 = saturate((IN.worldPos.y - _MinHeight) / (_MaxHeight - _MinHeight));

			// The dapple: between the low and high colours by the coarse noise, then towards their middle by the fine
			float3 middle = (low.rgb + high.rgb) / 2;
			float weight = saturate(0.5 + (noise.b - 0.5) * _Dapple + (noise2.r - 0.5) * 0.5);
			float3 flat = lerp(low.rgb, high.rgb, weight);
			flat = lerp(flat, middle, noise.a * 0.6);

			// Fields: rows of crop (high) between strips of soil (low), softened at their edges
			float alongX = step(0.75, high.a);
			float across = lerp(IN.worldPos.x, IN.worldPos.z, alongX) / _RowSpacing;
			float phase = frac(across);
			float row = smoothstep(0.0, 0.08, phase) * (1 - smoothstep(0.42, 0.5, phase));
			float3 soil = lerp(low.rgb, middle, noise2.g * 0.4);
			float3 crop = lerp(high.rgb, middle, noise.a * 0.3);
			// Rows only inside a field (the high map's alpha marks fields sharply; the low map's is softened at borders)
			float rowStrength = saturate(low.a * 1.2) * step(0.25, high.a);
			flat = lerp(flat, lerp(soil, crop, row), rowStrength);

			// Circles over the dapple; in fields stretched three to one along the rows, so they follow them
			float2 rowFrame = alongX > 0.5 ? IN.worldPos.xz : IN.worldPos.zx;
			float stretch = lerp(1, 3, rowStrength);
			float3 circle = Circle(float2(rowFrame.x / stretch, rowFrame.y) / max(_DotSize, 0.01));
			float3 dotted = Hue(flat * (1 + circle.x * _DotShade), circle.y * _DotHue * 6.2832);
			flat = lerp(flat, saturate(dotted), circle.z);

			// Steep ground: Lague's banded rock
			float steepness = saturate((1 - n.y) / 0.65);
			float3 across3 = n - float3(0, 1, 0) * n.y;
			float horizontal = length(across3);
			float banding = horizontal > 1e-4 ? dot(float3(1, 0, 0), across3 / horizontal) * 0.5 + 0.5 : 0.5;
			banding = floor(banding * (_SteepBands + 1)) / _SteepBands;
			banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
			float3 steep = lerp(_SteepLow.rgb, _SteepHigh.rgb, saturate(height01 + banding));

			float flatNoise = (noise2.r - 0.5) * _FlatToSteepNoise;
			float flatStrength = 1 - Blend(_SteepnessThreshold + flatNoise, _FlatToSteepBlend, steepness);
			o.Albedo = lerp(steep, flat, flatStrength);
			o.Smoothness = _Glossiness;
			o.Metallic = 0;
		}
		ENDCG
	}

	FallBack "Diffuse"
}
