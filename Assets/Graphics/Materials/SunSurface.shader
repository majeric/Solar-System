Shader "Celestial/Sun Surface"
{
	// The sun's surface, after how the real one looks rather than a stylised fire. Granulation: a fine, even pattern of
	// small bright cells split by slightly darker lanes, at low contrast, so from a distance the disc reads as nearly
	// uniform and the texture only shows up close; the cells slowly appear and fade rather than the pattern drifting.
	// Colour by temperature, and limb darkening: yellow-white at the centre of the disc, dimmer and redder towards its
	// edge. Faculae: a faint network of brighter patches, mostly visible near the edge. A few small sunspots, each a
	// dark core in a lighter surround. All in object space, so it turns with the sun. Output is HDR for the bloom.
	Properties
	{
		_Color ("Orbit line colour", Color) = (1, 0.8, 0.3, 1)
		_CentreColour ("Centre of the disc", Color) = (1, 0.88, 0.6, 1)
		_LimbColour ("Edge of the disc", Color) = (0.95, 0.36, 0.07, 1)
		_Intensity ("Intensity (HDR)", Float) = 1.35
		_LimbDarkening ("Limb darkening (0 none, 1 full)", Range(0, 1)) = 0.75
		_GranuleScale ("Granule size (higher = smaller)", Float) = 38
		_GranuleContrast ("Granule contrast", Range(0, 0.5)) = 0.07
		_Churn ("Churn speed (granules appearing and fading)", Float) = 0.06
		_FaculaeScale ("Faculae size (higher = smaller)", Float) = 5
		_Faculae ("Faculae brightness", Range(0, 1)) = 0.35
		_SpotScale ("Sunspot spacing (higher = more)", Float) = 3.2
		_Spots ("Sunspots (0 none)", Range(0, 1)) = 1
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
				float3 normal : NORMAL;
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float3 objectPos : TEXCOORD0;
				float3 worldNormal : TEXCOORD1;
				float3 worldPos : TEXCOORD2;
			};

			float4 _CentreColour, _LimbColour;
			float _Intensity, _LimbDarkening, _GranuleScale, _GranuleContrast, _Churn, _FaculaeScale, _Faculae, _SpotScale, _Spots;

			// Hash and value noise after Inigo Quilez's value-noise shaders on Shadertoy (shadertoy.com/user/iq,
			// see also https://iquilezles.org/articles/morenoise/)
			float hash(float3 p)
			{
				p = frac(p * 0.3183099 + 0.1);
				p *= 17.0;
				return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
			}

			float3 hash3(float3 p)
			{
				return float3(hash(p), hash(p + 17.3), hash(p + 41.7));
			}

			float noise(float3 x)
			{
				float3 i = floor(x);
				float3 f = frac(x);
				f = f * f * (3.0 - 2.0 * f);
				return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x),
				                 lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
				            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x),
				                 lerp(hash(i + float3(0, 1, 1)), hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
			}

			float fbm(float3 p)
			{
				float sum = 0, amplitude = 0.5;
				for (int i = 0; i < 4; i++)
				{
					sum += noise(p) * amplitude;
					p = p * 2.03 + 11.7;
					amplitude *= 0.5;
				}
				return sum;
			}

			// Granulation: cellular (Worley) noise. Each cell is a rising bubble of hot gas, bright in the middle; the
			// lanes where cells meet are cooler. seed moves every cell's centre, so a new seed is a new generation.
			float granules(float3 p, float seed)
			{
				float3 cell = floor(p);
				float f1 = 8, f2 = 8;
				for (int x = -1; x <= 1; x++)
				for (int y = -1; y <= 1; y++)
				for (int z = -1; z <= 1; z++)
				{
					float3 c = cell + float3(x, y, z);
					float3 centre = c + 0.15 + 0.7 * hash3(c + seed * 13.1);
					float d = length(p - centre);
					if (d < f1) { f2 = f1; f1 = d; }
					else if (d < f2) { f2 = d; }
				}
				// 0 in the lanes, rising to 1 in a cell's heart
				return saturate((f2 - f1) * 2.2);
			}

			v2f vert(appdata v)
			{
				v2f o;
				o.vertex = UnityObjectToClipPos(v.vertex);
				o.objectPos = normalize(v.vertex.xyz);
				o.worldNormal = UnityObjectToWorldNormal(v.normal);
				o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				float3 p = normalize(i.objectPos);
				float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
				// mu: 1 at the centre of the disc as seen, 0 at its edge
				float mu = saturate(dot(normalize(i.worldNormal), viewDir));

				// Granules come and go: two generations, cross-faded, so cells fade in and out rather than slide
				float t = _Time.y * _Churn;
				float generation = floor(t);
				float blend = smoothstep(0, 1, frac(t));
				float3 gp = p * _GranuleScale;
				float g = lerp(granules(gp, generation), granules(gp, generation + 1), blend);
				// Fade the granules out as they shrink towards a pixel, so from a distance the disc is smooth, not a crackle
				float cellsPerPixel = length(fwidth(gp));
				float fine = 1 - smoothstep(0.08, 0.3, cellsPerPixel);
				float surface = 1 + (g - 0.5) * 2 * _GranuleContrast * fine;

				// Faculae: a faint bright network, strongest towards the limb where it stands out against the darkening
				float network = saturate((fbm(p * _FaculaeScale + 3.1) - 0.52) * 5);
				surface += network * _Faculae * pow(1 - mu, 1.5);

				// Sunspots: a few small dark spots where a low-frequency noise peaks; a dark umbra in a lighter penumbra
				float spot = fbm(p * _SpotScale + 71.3);
				float penumbra = smoothstep(0.715, 0.735, spot);
				float umbra = smoothstep(0.75, 0.76, spot);
				surface *= lerp(1, lerp(0.6, 0.18, umbra), penumbra * _Spots);

				// Limb darkening and colour by temperature: the edge is seen through cooler, higher gas
				float darkening = 1 - _LimbDarkening * (1 - pow(mu, 0.55));
				float3 colour = lerp(_LimbColour.rgb, _CentreColour.rgb, pow(mu, 0.45));
				return float4(colour * surface * darkening * _Intensity, 1);
			}
			ENDCG
		}
	}
}
