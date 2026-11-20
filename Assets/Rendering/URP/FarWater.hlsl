// Rivers painted on the far ground (docs/cell-loading-plan.md, section 3): past the fine ground a river has no water of its own, only
// the channel the ground edits carve in the planet's heights, so the ground paints the water there in the real water's colours
// (HumbleAbode/World Water), as CropRows carries the fields. A cell's fine ground and its real water take the place of the planet's
// triangles together (PlanetRenderTiles.HideCells), and the paint is on those triangles, so it leaves and comes back with them.
//
// The planet's tiles know each triangle's cell (uv3, the cell's number plus one). Layout.FarWater gives each cell the stretches of
// river that reach it: _RiverCells has a texel a cell (where its points start in _RiverCourse and how many), and _RiverCourse a texel a
// point (its direction from the planet's centre in the mesh's own frame, so nothing slides as the planet turns; and in w the water's
// half width and what it carries, packed, negative where a new stretch starts). A pixel of a cell with no river pays one test; one
// with a river measures itself against that cell's few stretches. Nothing here is lit: the colour goes to the ground's own lighting.
//
// The shader declares, in UnityPerMaterial: _RiverPaint, _RiverRadius, _RiverCells_TexelSize, _RiverCourse_TexelSize, _RiverDeep,
// _RiverShallow, _RiverSiltDeep, _RiverSiltShallow, _RiverPeatDeep, _RiverPeatShallow, _RiverMilkDeep, _RiverMilkShallow, _RiverBed;
// and the samplers _RiverCells and _RiverCourse. With _RiverPaint at nought (every material no one has given rivers) nothing is read
// and nothing changes
#ifndef HELIOPAUSE_FAR_WATER_INCLUDED
#define HELIOPAUSE_FAR_WATER_INCLUDED

#include "Assets/Scripts/Celestial/Shaders/Includes/WaterColour.hlsl"

// The most points of river a cell's pixels look at (Layout.FarWater.Most: keep the two the same)
#define FAR_WATER_MOST 48

// The real water's finish, less its ripple's mean (World Water's _Glossiness)
#define FAR_WATER_GLOSS 0.75

// For the vertex: a cell's list in _RiverCourse, x where it starts and y how many points, from the cell's number plus one. Nought
// where the mesh has no cells or the material no rivers
float2 FarWaterList(float cellPlusOne)
{
	if (_RiverPaint < 0.5 || cellPlusOne < 0.5)
	{
		return 0;
	}
	float c = cellPlusOne - 1;
	float width = max(_RiverCells_TexelSize.z, 1);
	float row = floor((c + 0.5) / width);
	float2 uv = (float2(c - row * width, row) + 0.5) * _RiverCells_TexelSize.xy;
	return tex2Dlod(_RiverCells, float4(uv, 0, 0)).rg;
}

// For the pixel: how much of it is water, 0 .. 1, with the water's colour over its bed (to take the ground's place by that much)
// and how much of that colour is the water's own. vertPos is the pixel's place in the mesh's frame, list its cell's (FarWaterList)
float FarWater(float3 vertPos, float2 list, out float3 colour, out float alpha)
{
	colour = 0;
	alpha = 0;
	// The pixel's direction from the centre, and how far across the ground it reaches (m). Worked out before any branch: a rate of
	// change may not be asked for inside one
	float3 d = vertPos * rsqrt(max(dot(vertPos, vertPos), 1e-12));
	float pixel = max(length(fwidth(d)) * _RiverRadius, 0.05);
	float cover = 0;
	if (list.y > 1.5)
	{
		int count = (int)min(list.y + 0.5, FAR_WATER_MOST);
		float width = max(_RiverCourse_TexelSize.z, 1);
		// The nearest water's edge (m, less than nothing inside it), with that stretch's half width, the distance to its middle and
		// what it carries
		float best = 1e9, bestHalf = 1, bestDistance = 1e9;
		float2 bestCarried = 0;
		float3 a = 0;
		float halfA = 0;
		float2 carriedA = 0;
		[loop] for (int k = 0; k < FAR_WATER_MOST; k++)
		{
			if (k >= count)
			{
				break;
			}
			float index = list.x + k;
			float row = floor((index + 0.5) / width);
			float2 uv = (float2(index - row * width, row) + 0.5) * _RiverCourse_TexelSize.xy;
			float4 texel = tex2Dlod(_RiverCourse, float4(uv, 0, 0));
			// w: the half width in 32nds of a metre (12 bits), then what the water carries in 63rds (6 bits each), and one, so
			// that its sign always says whether a stretch starts here. Whole numbers under 2^24, which a float holds exactly
			float packed = abs(texel.w) - 1;
			float high = floor(packed / 4096);
			float halfB = (packed - high * 4096) / 32;
			float carriedY = floor(high / 64);
			float2 carriedB = float2(high - carriedY * 64, carriedY) / 63;
			float3 b = texel.xyz;
			if (k > 0 && texel.w > 0)
			{
				// The pixel against the stretch from the last point to this one. Both are directions, a few metres apart on a
				// sphere of one, so the differences are small numbers taken directly and the chord stands for the arc
				float3 ab = b - a;
				float3 p = d - a;
				float t = saturate(dot(p, ab) / max(dot(ab, ab), 1e-14));
				float away = length(p - ab * t) * _RiverRadius;
				float reach = lerp(halfA, halfB, t);
				if (away - reach < best)
				{
					best = away - reach;
					bestHalf = reach;
					bestDistance = away;
					bestCarried = lerp(carriedA, carriedB, t);
				}
			}
			a = b;
			halfA = halfB;
			carriedA = carriedB;
		}
		if (best < pixel)
		{
			// The share of the pixel's width the water covers, so an edge is soft over one pixel and a stream thinner than a pixel
			// fades by its width rather than shimmering or standing a pixel wide
			cover = saturate((min(bestHalf, bestDistance + pixel / 2) - max(-bestHalf, bestDistance - pixel / 2)) / pixel);
			// As LayoutRivers colours the water's ribbon: deep and nearly opaque in the middle, shallow and thin at its edges,
			// over the bed
			float across = saturate(1 - bestDistance / max(bestHalf, 0.01));
			float3 shallow = WaterTint(bestCarried, _RiverShallow.rgb, _RiverSiltShallow.rgb, _RiverPeatShallow.rgb, _RiverMilkShallow.rgb);
			float3 deep = WaterTint(bestCarried, _RiverDeep.rgb, _RiverSiltDeep.rgb, _RiverPeatDeep.rgb, _RiverMilkDeep.rgb);
			float3 water = lerp(shallow, deep, lerp(0.3, 0.9, across)) * 0.985;
			alpha = WaterTintAlpha(bestCarried, lerp(0.6, 0.92, across));
			colour = lerp(_RiverBed.rgb, water, alpha);
		}
	}
	return cover;
}

#endif
