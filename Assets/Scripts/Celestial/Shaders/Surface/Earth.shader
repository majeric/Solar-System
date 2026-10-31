
Shader "Celestial/Earth"
{
	Properties
	{
		// Set from code (the body's Shading). Declared so a shader reload keeps them: a material drops any value its
		// shader doesn't declare, which left every planet's heights at 0 (all steep rock, banded like a contour map)
		[HideInInspector] heightMinMax ("Height min and max", Vector) = (0, 1, 0, 0)
		[HideInInspector] bodyScale ("Body scale", Float) = 1
		[HideInInspector] oceanLevel ("Ocean level", Float) = 0
		[HideInInspector] _PolarIce ("Polar ice", Float) = 0
		[HideInInspector] _IceLatitude ("Ice latitude (sine)", Float) = 1
		[HideInInspector] _SnowLine ("Snow line", Float) = 2
		[HideInInspector] _IceColour ("Ice colour", Color) = (0.92, 0.95, 1, 1)
		// The world layout's cells whose triangles are folded away (PlanetRenderTiles.HideCells): the fine ground's
		[HideInInspector] _CellHiding ("Cell hiding", Float) = 0
		[HideInInspector] _HiddenCells ("Hidden cells", 2D) = "black" {}

		[Header(Flat Terrain)]
		_ShoreLow("Shore Low", Color) = (0,0,0,1)
		_ShoreHigh("Shore High", Color) = (0,0,0,1)
		_FlatLowA("Flat Low A", Color) = (0,0,0,1)
		_FlatHighA("Flat High A", Color) = (0,0,0,1)

		_FlatLowB("Flat Low B", Color) = (0,0,0,1)
		_FlatHighB("Flat High B", Color) = (0,0,0,1)

		_FlatLowC("Flat Low C (dry)", Color) = (0,0,0,1)
		_FlatHighC("Flat High C (dry)", Color) = (0,0,0,1)

		[HideInInspector] _BiomeLatitude ("Biome latitude (sine)", Float) = 0.55
		[HideInInspector] _BiomeBlend ("Biome blend", Float) = 0.25
		[HideInInspector] _BiomeNoise ("Biome noise", Float) = 0.12
		[HideInInspector] _RainBase ("Rain floor", Float) = 0.1
		[HideInInspector] _RainEquatorWidth ("Equator rain width (deg)", Float) = 18
		[HideInInspector] _RainFrontLatitude ("Polar front latitude (deg)", Float) = 58
		[HideInInspector] _RainFrontWidth ("Polar front width (deg)", Float) = 16
		[HideInInspector] _DryStrength ("Dry strength", Float) = 1
		[HideInInspector] _DryNoise ("Dry noise", Float) = 0.1
		[HideInInspector] _CoastMap ("Coast distance field", 2D) = "black" {}
		[HideInInspector] _HasCoastMap ("Has a coast field", Float) = 0
		[HideInInspector] _CoastReach ("Coast reach (m)", Float) = 1500
		[HideInInspector] _CoastDamp ("Coast damp", Float) = 0.6

		_FlatColBlend("Colour Blend", Range(0,3)) = 1.5
		_FlatColBlendNoise("Blend Noise", Range(0,1)) = 0.3
		_DappleFill("Dapple Fill", Range(0,1)) = 0.35
		_ShoreHeight("Shore Height", Range(0,0.2)) = 0.05
		_ShoreBlend("Shore Blend", Range(0,0.2)) = 0.03
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.5

		[Header(Steep Terrain)]
		_SteepLow("Steep Colour Low", Color) = (0,0,0,1)
		_SteepHigh("Steep Colour High", Color) = (0,0,0,1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5

		[Header(Flat to Steep Transition)]
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,0.3)) = 0.1
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,0.2)) = 0.1

		[Header(Snowy Poles)]
		[Toggle()]
      _UseSnowyPoles("Use Poles", float) = 0
		_SnowCol("Snow Colour", Color) = (1,1,1,1)
		_SnowLongitude("Snow Longitude", Range(0,1)) = 0.8
		_SnowBlend("Snow Blend", Range(0, 0.2)) = 0.1
		_SnowSpecular("Snow Specular", Range(0,1)) = 1
		_SnowHighlight("Snow Highlight", Range(1,2)) = 1.2
		_SnowNoiseA("Snow Noise A", Range(0,10)) = 5
		_SnowNoiseB("Snow Noise B", Range(0,10)) = 4

		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale("Noise Scale", Float) = 1
		_NoiseScale2("Noise Scale2", Float) = 1

		[Header(Other)]
		_FresnelCol("Fresnel Colour", Color) = (1,1,1,1)
		_FresnelStrengthNear("Fresnel Strength Min", float) = 2
		_FresnelStrengthFar("Fresnel Strength Max", float) = 5
		_FresnelPow("Fresnel Power", float) = 2
		_Glossiness ("Smoothness", Range(0,1)) = 0.5
		_Metallic ("Metallic", Range(0,1)) = 0.0

	

		_TestParams ("Test Params", Vector) = (0,0,0,0)
	
	}
	SubShader
	{
		Tags { "RenderType"="Opaque" }
		LOD 200

		CGPROGRAM

		// Physically based Standard lighting model, and enable shadows on all light types
		// (addshadow: the shadow and depth passes run vert too, so a hidden cell casts nothing)
		#pragma surface surf Standard fullforwardshadows vertex:vert noambient addshadow
		#pragma target 3.5

		#include "../Includes/Triplanar.cginc"
		#include "../Includes/Math.cginc"
		#include "../Includes/PolarIce.cginc"
		#include "../Includes/FarSunShadow.cginc"

		float4 _TestParams;
		float4 _FresnelCol;
		float _FresnelStrengthNear;
		float _FresnelStrengthFar;
		float _FresnelPow;
		float bodyScale;
		float _CellHiding;
		sampler2D _HiddenCells;
		float4 _HiddenCells_TexelSize;

		struct Input
		{
			float2 uv_MainTex;
			float3 worldPos;
			float4 terrainData;
			float3 vertPos;
			float3 normal;
			float4 tangent;
			float fresnel;
		};

		void vert (inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			FoldFarSunShadow(v.vertex);
			// A hidden cell's vertex (uv3.x is its cell plus one; 0 for none) moves to the centre: its triangles,
			// whose corners are all that cell's, fold to nothing and are not drawn
			if (_CellHiding > 0.5 && v.texcoord3.x > 0.5)
			{
				float c = v.texcoord3.x - 1;
				float width = _HiddenCells_TexelSize.z;
				float row = floor((c + 0.5) / width);
				float2 uv = (float2(c - row * width, row) + 0.5) * _HiddenCells_TexelSize.xy;
				if (tex2Dlod(_HiddenCells, float4(uv, 0, 0)).r > 0.5)
				{
					v.vertex = float4(0, 0, 0, 1);
				}
			}
			o.vertPos = v.vertex;
			o.normal = v.normal;
			o.terrainData = v.texcoord;
			o.tangent = v.tangent;

			// Fresnel (fade out when close to body)
			float3 worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
			float3 bodyWorldCentre = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
			float camRadiiFromSurface = (length(bodyWorldCentre - _WorldSpaceCameraPos.xyz) - bodyScale) / bodyScale;
			float fresnelT = smoothstep(0,1,camRadiiFromSurface);
			float3 viewDir = normalize(worldPos - _WorldSpaceCameraPos.xyz);
			float3 normWorld = normalize(mul(unity_ObjectToWorld, float4(v.normal,0)));
			float fresStrength = lerp(_FresnelStrengthNear, _FresnelStrengthFar, fresnelT);
			o.fresnel = saturate(fresStrength * pow(1 + dot(viewDir, normWorld), _FresnelPow));
		}

		// Flat terrain:
		float4 _ShoreLow;
		float4 _ShoreHigh;

		float4 _FlatLowA;
		float4 _FlatHighA;
		float4 _FlatLowB;
		float4 _FlatHighB;

		float _BiomeLatitude;
		float _BiomeBlend;
		float _BiomeNoise;

		float4 _FlatLowC;
		float4 _FlatHighC;
		float _RainBase;
		float _RainEquatorWidth;
		float _RainFrontLatitude;
		float _RainFrontWidth;
		float _DryStrength;
		float _DryNoise;

		// How much rain a latitude gets, 0 dry .. 1 wet. Air rises and rains at the equator and again at the polar
		// front, and sinks dry between them and over the poles: that belt of sinking air near 30 degrees is where
		// Earth keeps the Sahara, the Arabian, the Kalahari and the Australian deserts. Kept in step with
		// Climate.Rainfall on the CPU, which the plants read
		float Rainfall(float latitude)
		{
			float equator = exp(-pow(latitude / max(1, _RainEquatorWidth), 2));
			float front = exp(-pow((latitude - _RainFrontLatitude) / max(1, _RainFrontWidth), 2));
			return saturate(_RainBase + (1 - _RainBase) * max(equator, front));
		}

		// How far a place lies from the sea, in metres: the baked field (HumbleAbode's CoastMapBaker), its six
		// cube-sphere faces laid out in a row, a texel a cell. The face and the place on it are found exactly as
		// CubeSphereGrid.Locate finds them on the CPU, so the ground agrees with the plants standing on it
		sampler2D _CoastMap;
		float4 _CoastMap_TexelSize;
		float _HasCoastMap;
		float _CoastReach;
		float _CoastDamp;

		float CoastMetres(float3 d)
		{
			float3 a = abs(d);
			float3 n, u, v;
			float face;
			if (a.x >= a.y && a.x >= a.z)
			{
				face = d.x >= 0 ? 0 : 1;
				n = float3(d.x >= 0 ? 1 : -1, 0, 0);
				u = float3(0, 0, d.x >= 0 ? -1 : 1);
				v = float3(0, 1, 0);
			}
			else if (a.y >= a.z)
			{
				face = d.y >= 0 ? 2 : 3;
				n = float3(0, d.y >= 0 ? 1 : -1, 0);
				u = float3(1, 0, 0);
				v = float3(0, 0, d.y >= 0 ? -1 : 1);
			}
			else
			{
				face = d.z >= 0 ? 4 : 5;
				n = float3(0, 0, d.z >= 0 ? 1 : -1);
				u = float3(d.z >= 0 ? 1 : -1, 0, 0);
				v = float3(0, 1, 0);
			}
			float across = dot(d, n);
			float s = atan(dot(d, u) / across) / (PI / 4);
			float t = atan(dot(d, v) / across) / (PI / 4);
			// Half a cell in from the face's own border, so the filter never blends one face into the next: a texel of
			// the whole row is a sixth of a cell of one face
			float inset = _CoastMap_TexelSize.x * 3;
			float2 st = clamp(float2(s, t) * 0.5 + 0.5, inset, 1 - inset);
			return tex2D(_CoastMap, float2((face + st.x) / 6, st.y)).r;
		}

		// How wet a place is, 0 dry .. 1 wet: what the circulation brings its latitude, with the sea's damp on top, so
		// a coast stays green inside the dry belt while the interior goes to sand. Climate.Sample on the CPU does the
		// same sum for the plants
		float Wetness(float latitude, float3 d)
		{
			float coast = _HasCoastMap > 0.5 ? exp(-CoastMetres(d) / max(1, _CoastReach)) : 0;
			return saturate(lerp(Rainfall(latitude), 1, coast * _CoastDamp));
		}

		float _FlatColBlend;
		float _FlatColBlendNoise;
		float _DappleFill;
		float _ShoreHeight;
		float _ShoreBlend;
		float _MaxFlatHeight;

		// Steep terrain
		float4 _SteepLow;
		float4 _SteepHigh;
		float _SteepBands;
		float _SteepBandStrength;

		// Flat to steep transition
		float _SteepnessThreshold;
		float _FlatToSteepBlend;
		float _FlatToSteepNoise;

		// Snowy poles
		float _UseSnowyPoles;
		float3 _SnowCol;
		float _SnowLongitude;
		float _SnowBlend;
		float _SnowSpecular;
		float _SnowHighlight;
		float _SnowNoiseA;
		float _SnowNoiseB;

		// Other:
		float _Glossiness;
		float _Metallic;

		sampler2D _NoiseTex;
		sampler2D _SnowNormal;
		float _NoiseScale;
		float _NoiseScale2;
	

		// Height data:
		float2 heightMinMax;
		float oceanLevel;



		fixed4 LightingNoLighting(SurfaceOutput s, fixed3 lightDir, fixed atten)
		{
			fixed4 c;
			c.rgb = s.Albedo * 0.8; 
			c.a = s.Alpha;
			return c;
		}

		void surf (Input IN, inout SurfaceOutputStandard o)
		{
		
			// Calculate steepness: 0 where totally flat, 1 at max steepness
			float3 sphereNormal = normalize(IN.vertPos);
			float steepness = 1 - dot (sphereNormal, IN.normal);
			steepness = remap01(steepness, 0, 0.65);

			// Calculate heights
			float terrainHeight = length(IN.vertPos);
			float shoreHeight = lerp(heightMinMax.x, 1, oceanLevel);
			float aboveShoreHeight01 = remap01(terrainHeight, shoreHeight, heightMinMax.y);
			float flatHeight01 = remap01(aboveShoreHeight01, 0, _MaxFlatHeight);

			// Sample noise texture at two different scales
			float4 texNoise = triplanar(IN.vertPos, IN.normal, _NoiseScale, _NoiseTex);
			float4 texNoise2 = triplanar(IN.vertPos, IN.normal, _NoiseScale2, _NoiseTex);

			// Flat terrain colour A and B
			float flatColBlendWeight = Blend(0, _FlatColBlend, (flatHeight01-.5) + (texNoise.b - 0.5) * _FlatColBlendNoise);
			float3 flatTerrainColA = lerp(_FlatLowA, _FlatHighA, flatColBlendWeight);
			flatTerrainColA = lerp(flatTerrainColA, (_FlatLowA + _FlatHighA) / 2, texNoise.a);
			float3 flatTerrainColB = lerp(_FlatLowB, _FlatHighB, flatColBlendWeight);
			flatTerrainColB = lerp(flatTerrainColB, (_FlatLowB + _FlatHighB) / 2, texNoise.a);
			float3 flatTerrainColC = lerp(_FlatLowC, _FlatHighC, flatColBlendWeight);
			flatTerrainColC = lerp(flatTerrainColC, (_FlatLowC + _FlatHighC) / 2, texNoise.a);

			// Biome: the warm palette (A) gives way to the cold one (B) towards the poles. The sine of the latitude
			// about the spin axis, as PolarIce.cginc takes it, with the noise wobbling the edge so the change is not a
			// clean ring (Climate.cs wobbles its own bands the same way). It used to blend on _TestParams, which
			// nothing ever set, so every latitude took the same colour
			float sinLatitude = abs(normalize(IN.vertPos).y);
			float biomeWeight = Blend(_BiomeLatitude, _BiomeBlend, sinLatitude + (texNoise.r - 0.5) * _BiomeNoise);

			// The dry belt: warm ground parches where there is no rain to keep it, so the lush palette gives way to the
			// dry one (C) before the cold one (B) takes over towards the poles. The sea's damp holds a green strip along
			// the shore inside the belt, which is why Earth's Mediterranean coast is not the Sahara behind it
			float latitude = degrees(asin(saturate(sinLatitude)));
			float dryness = saturate((1 - Wetness(latitude, normalize(IN.vertPos))) * _DryStrength + (texNoise.g - 0.5) * _DryNoise);
			float3 warmTerrainCol = lerp(flatTerrainColA, flatTerrainColC, dryness);
			float3 flatTerrainCol = lerp(warmTerrainCol, flatTerrainColB, biomeWeight);

			// The dapple above draws a circle towards the palette's middle, so where the height already sits on that
			// middle (about 210 m up on Humble Abode, the pad's meadows among it) it had nothing to draw and the ground
			// went flat. There the circles shade the colour instead, fading out as the dapple above takes over
			float dappleGap = 1 - abs(flatColBlendWeight * 2 - 1);
			flatTerrainCol *= 1 + (0.54 - texNoise.a) * _DappleFill * dappleGap;

			// Shore
			float shoreBlendWeight = 1-Blend(_ShoreHeight, _ShoreBlend, flatHeight01);
			float4 shoreCol = lerp(_ShoreLow, _ShoreHigh, remap01(aboveShoreHeight01, 0, _ShoreHeight));
			shoreCol = lerp(shoreCol, (_ShoreLow + _ShoreHigh) / 2, texNoise.g);
			flatTerrainCol = lerp(flatTerrainCol, shoreCol, shoreBlendWeight);

			// Steep terrain colour
			float3 sphereTangent = normalize(float3(-sphereNormal.z, 0, sphereNormal.x));
			float3 normalTangent = normalize(IN.normal - sphereNormal * dot(IN.normal, sphereNormal));
			float banding = dot(sphereTangent, normalTangent) * .5 + .5;
			banding = (int)(banding * (_SteepBands + 1)) / _SteepBands;
			banding = (abs(banding - 0.5) * 2 - 0.5) * _SteepBandStrength;
			float3 steepTerrainCol = lerp(_SteepLow, _SteepHigh, aboveShoreHeight01 + banding);
			
			// Flat to steep colour transition
			float flatBlendNoise = (texNoise2.r - 0.5) * _FlatToSteepNoise;
			float flatStrength = 1 - Blend(_SteepnessThreshold + flatBlendNoise, _FlatToSteepBlend, steepness);
			float flatHeightFalloff = 1 - Blend(_MaxFlatHeight + flatBlendNoise, _FlatToSteepBlend, aboveShoreHeight01);
			flatStrength *= flatHeightFalloff;
			
			// Snowy poles
			float3 snowCol = 0;
			float snowWeight = 0;
			float snowLineNoise = IN.terrainData.y * _SnowNoiseA * 0.01 + (texNoise.b-0.5) * _SnowNoiseB * 0.01;
			snowWeight = Blend(_SnowLongitude, _SnowBlend, abs(IN.vertPos.y + snowLineNoise)) * _UseSnowyPoles;
			float snowSpeckle = 1 - texNoise2.g * 0.5 * 0.1;
			snowCol = _SnowCol * lerp (1, _SnowHighlight, aboveShoreHeight01 + banding) * snowSpeckle;

			// Polar ice caps and snow on the peaks, about the spin axis
			float ice = PolarIceWeight(IN.vertPos, aboveShoreHeight01, steepness, texNoise.b - 0.5);
			snowCol = lerp(snowCol, _IceColour.rgb * lerp(1, _SnowHighlight, aboveShoreHeight01 + banding) * snowSpeckle, ice);
			snowWeight = max(snowWeight, ice);

			// Set surface colour
			float3 compositeCol = lerp(steepTerrainCol, flatTerrainCol, flatStrength);
			compositeCol = lerp(compositeCol, snowCol, snowWeight);
			compositeCol = lerp(compositeCol, _FresnelCol, IN.fresnel);
			o.Albedo = compositeCol;

			// Glossiness
			float glossiness = dot(o.Albedo, 1) / 3 * _Glossiness;
			glossiness = max(glossiness, snowWeight * lerp(_SnowSpecular, 0.35, ice));
			o.Smoothness = glossiness;
			o.Metallic = _Metallic;
		}
		ENDCG
	}
	FallBack "Diffuse"
}
