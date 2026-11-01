Shader "FairWeather/Terrain"
{
	// Fair Weather's generated ground, in the same visual language as Humble Abode's (Sebastian Lague's Celestial/Earth
	// shader, recast in the ring's space). Natural ground is coloured by the Earth rules: two flat greens blended by
	// height and noise, pale sand at the water's edge, banded rock on the steep faces, with Humble Abode's own palette
	// (copied onto the material by FairWeatherTerrain). What people made (paths, plazas, yards, crops, the canal) keeps
	// the generator's painted colour: the vertex colour's alpha says how natural each spot is (1 natural, 0 painted).
	// Paths are dappled brown and grey like the grass; crops grow in rows along their strips, dappled leaves over bare
	// soil with glimpses of the crop itself (orange for pumpkins, red for tomatoes)
	//   uv0: ring position s, a and height h, in metres
	//   uv1: path weight, crop weight, crop index
	// Near the player the world layout's fine meshes stand in for the cells it covers (RingCellHiding): this shader clips
	// those cells' triangles away, and RING_FINE_GROUND is the variant the fine meshes draw with, taking the same colour and
	// uv1 from the grids at their vertices, which are the grid's own corners. A variant, not a shader of its own, so
	// the two can't differ where they meet
	Properties
	{
		[Header(Flat Terrain)]
		_ShoreLow("Shore Low", Color) = (0.98, 1, 0.67, 1)
		_ShoreHigh("Shore High", Color) = (0.95, 0.91, 0.38, 1)
		_FlatLowA("Flat Low A", Color) = (0.79, 0.86, 0, 1)
		_FlatHighA("Flat High A", Color) = (0.19, 0.46, 0, 1)
		_FlatLowB("Flat Low B", Color) = (0.58, 0.86, 0, 1)
		_FlatHighB("Flat High B", Color) = (0.19, 0.46, 0, 1)

		_FlatColBlend("Colour Blend", Range(0,3)) = 1.5
		_FlatColBlendNoise("Blend Noise", Range(0,1)) = 0.3
		_ShoreTop("Shore Top (m above the water): the floor is only a metre above it, so the beach is the ground below that", Float) = 0.6
		_ShoreBlend("Shore Blend (m)", Float) = 0.5
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.52

		[Header(Steep Terrain)]
		_SteepLow("Steep Colour Low", Color) = (0.53, 0.49, 0.19, 1)
		_SteepHigh("Steep Colour High", Color) = (0.15, 0.07, 0, 1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5

		[Header(Flat to Steep Transition)]
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,0.3)) = 0.051
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,0.2)) = 0.026

		[Header(The Ring)]
		_WaterLevel("Water Level (m)", Float) = -1
		_HeightRange("Height Range (m): from the water to the top of the colour ramp", Float) = 80
		_GreenLift("Green Lift (m): the ring's floor is inland, not coast, so its greens start partway up the ramp", Float) = 12
		_BiomeRepeats("Biome Patches round the Ring", Float) = 7
		_Circumference("Circumference (m)", Float) = 9424.778

		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseRepeats("Noise Repeats round the Ring", Float) = 60
		_NoiseRepeats2("Noise Repeats round the Ring (fine)", Float) = 300

		[Header(Painted Ground)]
		_Soil("Soil between the rows", Color) = (0.40, 0.30, 0.20, 1)
		_PathGrey("Path Grey", Color) = (0.66, 0.64, 0.60, 1)
		_PathBrown("Path Brown", Color) = (0.56, 0.45, 0.32, 1)
		_NoiseRepeats3("Noise Repeats round the Ring (plants)", Float) = 2000
		_CropLeaf0("Crop 0 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit0("Crop 0 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows0("Crop 0 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf1("Crop 1 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit1("Crop 1 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows1("Crop 1 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf2("Crop 2 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit2("Crop 2 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows2("Crop 2 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf3("Crop 3 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit3("Crop 3 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows3("Crop 3 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf4("Crop 4 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit4("Crop 4 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows4("Crop 4 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf5("Crop 5 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit5("Crop 5 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows5("Crop 5 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf6("Crop 6 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit6("Crop 6 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows6("Crop 6 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf7("Crop 7 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit7("Crop 7 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows7("Crop 7 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)

		[Header(Other)]
		_Glossiness ("Smoothness", Range(0,1)) = 0.05

		[HideInInspector] _RingHiding ("Hiding cells", Float) = 0
		[HideInInspector] _RingCellCount ("Cells", Float) = 1
		[HideInInspector] _RingGrid ("Ring: length, half width, squares along, squares across", Vector) = (1, 1, 1, 1)
		[HideInInspector] _RingCells ("Each triangle's cell", 2D) = "black" {}
		[HideInInspector] _RingHidden ("Hidden cells", 2D) = "black" {}
		[HideInInspector] _RingPaint ("The colour grid", 2D) = "black" {}
		[HideInInspector] _RingKind ("The ground grid", 2D) = "black" {}
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert
		#pragma target 3.5
		#pragma multi_compile_local __ RING_FINE_GROUND

		#include "../../Scripts/Celestial/Shaders/Includes/Math.cginc"
		#include "FairWeatherBounce.cginc"

		struct Input
		{
			float4 color : COLOR;
			float3 ring;        // s, a, h
			float3 kind;        // path weight, crop weight, crop index
			float3 worldPos;
			float3 worldNormal;
		};

		float4 _ShoreLow, _ShoreHigh, _FlatLowA, _FlatHighA, _FlatLowB, _FlatHighB;
		float _FlatColBlend, _FlatColBlendNoise, _ShoreTop, _ShoreBlend, _MaxFlatHeight;
		float4 _SteepLow, _SteepHigh;
		float _SteepBands, _SteepBandStrength;
		float _SteepnessThreshold, _FlatToSteepBlend, _FlatToSteepNoise;
		float _WaterLevel, _HeightRange, _GreenLift, _BiomeRepeats, _Circumference;
		sampler2D _NoiseTex;
		float _NoiseRepeats, _NoiseRepeats2;
		half _Glossiness;
		float4 _Soil, _PathGrey, _PathBrown;
		float _NoiseRepeats3;
		float4 _CropLeaf0, _CropFruit0, _CropRows0;
		float4 _CropLeaf1, _CropFruit1, _CropRows1;
		float4 _CropLeaf2, _CropFruit2, _CropRows2;
		float4 _CropLeaf3, _CropFruit3, _CropRows3;
		float4 _CropLeaf4, _CropFruit4, _CropRows4;
		float4 _CropLeaf5, _CropFruit5, _CropRows5;
		float4 _CropLeaf6, _CropFruit6, _CropRows6;
		float4 _CropLeaf7, _CropFruit7, _CropRows7;
		float _RingHiding, _RingCellCount;
		float4 _RingGrid;
		sampler2D _RingCells, _RingHidden, _RingPaint, _RingKind;
		

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			#ifdef RING_FINE_GROUND
			// A texel to a corner: a vertex on a corner reads exactly what the terrain's vertex there holds
			float2 corner = float2(frac(v.texcoord.x / _RingGrid.x) * _RingGrid.z, (v.texcoord.y + _RingGrid.y) / (2 * _RingGrid.y) * _RingGrid.w);
			float4 cornerUV = float4((corner + 0.5) / float2(_RingGrid.z, _RingGrid.w + 1), 0, 0);
			v.color = tex2Dlod(_RingPaint, cornerUV);
			float4 kind = tex2Dlod(_RingKind, cornerUV);
			v.texcoord1 = float4(kind.r, kind.g, kind.b * 255, 0);
			#endif
			o.ring = v.texcoord.xyz;
			o.kind = v.texcoord1.xyz;
		}

		// The noise texture laid flat on the ring, a whole number of times round it so it meets itself seamlessly
		float4 RingNoise(float2 sa, float repeats)
		{
			float metres = _Circumference / repeats;
			return tex2D(_NoiseTex, sa / metres);
		}

		float3 EarthColour(Input IN)
		{
			float2 sa = IN.ring.xy;
			float h = IN.ring.z;

			// Steepness: 0 where flat, 1 at the steepest (against "up", towards the spin axis)
			float3 up = FairWeatherUp(IN.worldPos);
			float3 normal = normalize(IN.worldNormal);
			float steepness = remap01(1 - dot(up, normal), 0, 0.65);

			// Heights: above the water, as a share of the colour ramp's range
			float aboveShoreHeight01 = remap01(h, _WaterLevel, _WaterLevel + _HeightRange);
			float flatHeight01 = remap01(aboveShoreHeight01, 0, _MaxFlatHeight);

			float4 texNoise = RingNoise(sa, _NoiseRepeats);
			float4 texNoise2 = RingNoise(sa, _NoiseRepeats2);

			// Flat terrain colour A and B (the greens are lifted: the floor is inland, so only the shore sits at the ramp's foot)
			float greenHeight01 = remap01(remap01(h + _GreenLift, _WaterLevel, _WaterLevel + _HeightRange), 0, _MaxFlatHeight);
			float flatColBlendWeight = Blend(0, _FlatColBlend, (greenHeight01 - .5) + (texNoise.b - 0.5) * _FlatColBlendNoise);
			float3 flatTerrainColA = lerp(_FlatLowA, _FlatHighA, flatColBlendWeight);
			flatTerrainColA = lerp(flatTerrainColA, (_FlatLowA + _FlatHighA) / 2, texNoise.a);
			float3 flatTerrainColB = lerp(_FlatLowB, _FlatHighB, flatColBlendWeight);
			flatTerrainColB = lerp(flatTerrainColB, (_FlatLowB + _FlatHighB) / 2, texNoise.a);

			// Biomes: broad patches of A and B round the ring
			float biome = RingNoise(sa, _BiomeRepeats).r;
			float biomeWeight = smoothstep(0.4, 0.6, biome);
			float3 flatTerrainCol = lerp(flatTerrainColA, flatTerrainColB, biomeWeight);

			// Shore
			float aboveWater = h - _WaterLevel;
			float shoreBlendWeight = 1 - Blend(_ShoreTop + (texNoise.g - 0.5) * _ShoreBlend, _ShoreBlend, aboveWater);
			float3 shoreCol = lerp(_ShoreLow, _ShoreHigh, remap01(aboveWater, 0, _ShoreTop));
			shoreCol = lerp(shoreCol, (_ShoreLow + _ShoreHigh) / 2, texNoise.g);
			flatTerrainCol = lerp(flatTerrainCol, shoreCol, shoreBlendWeight);

			// Steep terrain: banded by which way the face turns, relative to the ring's direction of travel
			float3 along = normalize(cross(_FairWeatherAxis, up));
			float3 normalTangent = normalize(normal - up * dot(normal, up) + 1e-5);
			float banding = dot(along, normalTangent) * .5 + .5;
			banding = (int)(banding * (_SteepBands + 1)) / _SteepBands;
			banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
			float3 steepTerrainCol = lerp(_SteepLow, _SteepHigh, aboveShoreHeight01 + banding);

			// Flat to steep
			float flatBlendNoise = (texNoise2.r - 0.5) * _FlatToSteepNoise;
			float flatStrength = 1 - Blend(_SteepnessThreshold + flatBlendNoise, _FlatToSteepBlend, steepness);
			float flatHeightFalloff = 1 - Blend(_MaxFlatHeight + flatBlendNoise, _FlatToSteepBlend, aboveShoreHeight01);
			flatStrength *= flatHeightFalloff;

			return lerp(steepTerrainCol, flatTerrainCol, flatStrength);
		}

		// A crop strip: rows along the ring of dappled leaves over bare soil, the crop glimpsed among them. Far off, where
		// the rows are finer than a pixel, it settles to their average colour rather than shimmering.
		float3 CropColour(Input IN, int k)
		{
			float3 leaf = 0.5, fruit = 0.5, rows = float3(1.4, 0.6, 0.3);
			if (k == 0) { leaf = _CropLeaf0.rgb; fruit = _CropFruit0.rgb; rows = _CropRows0.xyz; }
			if (k == 1) { leaf = _CropLeaf1.rgb; fruit = _CropFruit1.rgb; rows = _CropRows1.xyz; }
			if (k == 2) { leaf = _CropLeaf2.rgb; fruit = _CropFruit2.rgb; rows = _CropRows2.xyz; }
			if (k == 3) { leaf = _CropLeaf3.rgb; fruit = _CropFruit3.rgb; rows = _CropRows3.xyz; }
			if (k == 4) { leaf = _CropLeaf4.rgb; fruit = _CropFruit4.rgb; rows = _CropRows4.xyz; }
			if (k == 5) { leaf = _CropLeaf5.rgb; fruit = _CropFruit5.rgb; rows = _CropRows5.xyz; }
			if (k == 6) { leaf = _CropLeaf6.rgb; fruit = _CropFruit6.rgb; rows = _CropRows6.xyz; }
			if (k == 7) { leaf = _CropLeaf7.rgb; fruit = _CropFruit7.rgb; rows = _CropRows7.xyz; }
			float2 sa = IN.ring.xy;
			float4 nMid = RingNoise(sa, _NoiseRepeats2);
			float4 nFine = RingNoise(sa, _NoiseRepeats3);

			float across = abs(sa.y) / rows.x;
			float aa = fwidth(across) * 1.5;
			float d = abs(frac(across) - 0.5) * 2;   // 0 on a row's line, 1 midway between rows
			float row = 1 - smoothstep(rows.y - aa, rows.y + aa, d);

			float3 leaves = leaf * lerp(0.82, 1.12, nFine.a);
			leaves = lerp(leaves, leaf, nMid.b * 0.5);
			float glimpse = smoothstep(1 - rows.z * 0.6, 1 - rows.z * 0.6 + 0.08, nFine.g);
			float3 plants = lerp(leaves, fruit, glimpse);
			float3 soil = _Soil.rgb * lerp(0.85, 1.1, nMid.r);
			float3 c = lerp(soil, plants, row);

			float3 average = lerp(soil, lerp(leaf, fruit, rows.z * 0.3), rows.y);
			return lerp(c, average, saturate(aa * 2 - 0.5));
		}

		// A path or track: dappled between grey and brown, like the grass between its greens
		float3 PathColour(Input IN, float3 painted)
		{
			float2 sa = IN.ring.xy;
			float4 nMid = RingNoise(sa, _NoiseRepeats2);
			float4 nFine = RingNoise(sa, _NoiseRepeats3);
			float t = smoothstep(0.3, 0.7, nMid.b + (nFine.a - 0.5) * 0.6);
			float3 dappled = lerp(_PathGrey.rgb, _PathBrown.rgb, t);
			dappled = lerp(dappled, (_PathGrey.rgb + _PathBrown.rgb) / 2, nFine.r * 0.5);
			return lerp(painted, dappled, 0.7);
		}

		// Clips a pixel of a cell the fine ground has taken over: its square on the lattice, and which of the square's two
		// triangles, as StripGrid.Locate finds them
		void ClipHiddenCell(float2 sa)
		{
			float x = frac(sa.x / _RingGrid.x) * _RingGrid.z;
			float y = clamp((sa.y + _RingGrid.y) / (2 * _RingGrid.y) * _RingGrid.w, 0, _RingGrid.w - 0.001);
			float along = floor(x), across = floor(y);
			float second = y - across >= x - along ? 0 : 1;
			float2 uv = (float2(along * 2 + second, across) + 0.5) / float2(_RingGrid.z * 2, _RingGrid.w);
			float cell = round(tex2Dlod(_RingCells, float4(uv, 0, 0)).r * 65535);
			if (cell > 0 && tex2Dlod(_RingHidden, float4((cell - 0.5) / _RingCellCount, 0.5, 0, 0)).r > 0.5)
			{
				discard;
			}
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			#ifndef RING_FINE_GROUND
			if (_RingHiding > 0.5)
			{
				ClipHiddenCell(IN.ring.xy);
			}
			#endif
			float natural = IN.color.a;
			float3 painted = IN.color.rgb;
			if (IN.kind.x > 0.001) painted = lerp(painted, PathColour(IN, painted), IN.kind.x);
			if (IN.kind.y > 0.001) painted = lerp(painted, CropColour(IN, (int)round(IN.kind.z)), saturate(IN.kind.y * 4));
			o.Albedo = natural > 0.001 ? lerp(painted, EarthColour(IN), natural) : painted;
			o.Smoothness = _Glossiness;
			o.Metallic = 0;
			// The sky's light and the floor's bounce, as the buildings get, but a third as strong (grass is darker to
			// skylight than white walls, and at full strength it washed out the sunlit fields): ground in shade was near black
			o.Emission = FairWeatherBounceLight(IN.worldPos, IN.worldNormal, o.Albedo) * 0.35;
		}
		ENDCG
	}
	Fallback "Diffuse"
}
