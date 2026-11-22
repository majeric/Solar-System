// Water painted on the ground past the fine ground (docs/cell-loading-plan.md, section 3): out there a river has no water of its own,
// only the channel the ground edits carve in the planet's heights, and a lake only its hollow, so the ground paints the water in the
// real water's colours (HumbleAbode/World Water), as CropRows carries the fields. A cell's fine ground and its real water take the
// place of the planet's triangles together (PlanetRenderTiles.HideCells), and the paint is on those triangles, so it leaves and comes
// back with them. Layout.FarWater makes everything read here as the game loads.
//
// Two ways, by what the mesh knows:
//
// Near, the planet's tiles and the fine ground's border ring know each triangle's cell. _RiverCells has a texel a cell: where its
// rivers' points start in _RiverCourse and how many, its lake's surface (as the mesh's own distance from the centre; nought for none)
// and what that lake carries. _RiverCourse has a texel a point (its direction from the centre in the mesh's own frame, so nothing
// slides as the planet turns; in w the water's half width and what it carries, packed, negative where a new stretch starts). A pixel
// measures itself against its own cell's few stretches, sharp at any distance, and is lake where it stands below its cell's lake and
// the mask says there is one (the ground below an outlet is lower than the lake too).
//
// Afar, the coarse tiles and the far mesh know no cells (and the tiles none until they are given them). They read _RiverMask by
// direction: how much of each 9 m of ground is water, lakes and rivers alike, the cube's six faces in a row with its smaller copies,
// so a river thinner than a pixel fades by its width and a lake keeps its shape to the horizon and from orbit. _RiverTint, far
// coarser, says what the water there carries.
//
// Nothing here is lit: the colour goes to the ground's own lighting. The shader declares, in UnityPerMaterial: _RiverPaint,
// _RiverRadius, the four textures' _TexelSize, _RiverDeep, _RiverShallow, _RiverSiltDeep, _RiverSiltShallow, _RiverPeatDeep,
// _RiverPeatShallow, _RiverMilkDeep, _RiverMilkShallow, _RiverBed; and the samplers _RiverCells, _RiverCourse, _RiverMask and
// _RiverTint. With _RiverPaint at nought (every material no one has given water) nothing is read and nothing changes
#ifndef HELIOPAUSE_FAR_WATER_INCLUDED
#define HELIOPAUSE_FAR_WATER_INCLUDED

#include "Assets/Scripts/Celestial/Shaders/Includes/WaterColour.hlsl"

// The most points of river a cell's pixels look at (Layout.FarWater.Most: keep the two the same)
#define FAR_WATER_MOST 48

// The real water's finish, less its ripple's mean (World Water's _Glossiness)
#define FAR_WATER_GLOSS 0.75

// The mask's smallest copy read: 64 texels of the first to one, so 16 across a face of 1024
#define FAR_WATER_COARSEST 6

// For the vertex of a mesh that knows its cells: the cell's water, from its number plus one. x where its rivers' points start in
// _RiverCourse and y how many, z its lake's surface and w what the lake carries. Nought where there is no cell or the material has
// no water
float4 FarWaterList(float cellPlusOne)
{
	if (_RiverPaint < 0.5 || cellPlusOne < 0.5)
	{
		return 0;
	}
	float c = cellPlusOne - 1;
	float width = max(_RiverCells_TexelSize.z, 1);
	float row = floor((c + 0.5) / width);
	float2 uv = (float2(c - row * width, row) + 0.5) * _RiverCells_TexelSize.xy;
	return tex2Dlod(_RiverCells, float4(uv, 0, 0));
}

// For the vertex of a mesh that knows no cells (the coarse tiles, the far mesh): its pixels read the mask, said by a count of
// minus one
float4 FarWaterAfar()
{
	return _RiverPaint > 0.5 ? float4(0, -1, 0, 0) : 0;
}

// Where a direction falls in a texture of the cube's six faces in a row, as Layout.FarWater lays them (the faces and the even
// angles of EarthSurface's CoastMetres), kept this far in from each face's own border (a share of the face) so that no face blends
// into the next
float2 FarWaterFaceUV(float3 d, float inset)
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
	// (the direction's largest part: never less than 0.57 of a direction of length one)
	float across = max(dot(d, n), 0.1);
	float2 st = float2(atan(dot(d, u) / across), atan(dot(d, v) / across)) / 0.785398163;
	st = clamp(st * 0.5 + 0.5, inset, 1 - inset);
	return float2((face + st.x) / 6, st.y);
}

// The painted water's colour over its bed, and how much of it is the water's own, as LayoutRivers colours the real water: deep and
// nearly opaque in the middle (1), shallow and thin at its edges (0)
float3 FarWaterColour(float2 carried, float middle, out float alpha)
{
	float3 shallow = WaterTint(carried, _RiverShallow.rgb, _RiverSiltShallow.rgb, _RiverPeatShallow.rgb, _RiverMilkShallow.rgb);
	float3 deep = WaterTint(carried, _RiverDeep.rgb, _RiverSiltDeep.rgb, _RiverPeatDeep.rgb, _RiverMilkDeep.rgb);
	float3 water = lerp(shallow, deep, lerp(0.3, 0.9, middle)) * 0.985;
	alpha = WaterTintAlpha(carried, lerp(0.6, 0.92, middle));
	return lerp(_RiverBed.rgb, water, alpha);
}

// For the pixel: how much of it is water, 0 .. 1, with the water's colour over its bed (to take the ground's place by that much)
// and how much of that colour is the water's own. vertPos is the pixel's place in the mesh's frame, list its cell's (FarWaterList)
// or FarWaterAfar's
float FarWater(float3 vertPos, float4 list, out float3 colour, out float alpha)
{
	colour = 0;
	alpha = 0;
	// The pixel's direction from the centre and how far out it stands, and how far across the ground and up it reaches. Worked out
	// before any branch: a rate of change may not be asked for inside one
	float lengthSq = max(dot(vertPos, vertPos), 1e-12);
	float3 d = vertPos * rsqrt(lengthSq);
	float stands = sqrt(lengthSq);
	float pixel = max(length(fwidth(d)) * _RiverRadius, 0.05);
	float pixelUp = max(fwidth(stands), 1e-9);
	float cover = 0;
	bool afar = list.y < -0.5;

	// The mask, for the ground with no cells and for a cell with a lake. Its copy by the pixel's size, so far water fades to its
	// share of the ground rather than shimmering; a texel of the first is a quarter turn of the planet over the face's texels
	float mask = 0;
	float2 faceUV = 0;
	if (afar || list.z > 0)
	{
		float texel = _RiverRadius * 1.570796327 * _RiverMask_TexelSize.y;
		float level = clamp(log2(pixel / max(texel, 0.01)), 0, FAR_WATER_COARSEST);
		faceUV = FarWaterFaceUV(d, 0.5 * exp2(ceil(level)) * _RiverMask_TexelSize.y);
		mask = tex2Dlod(_RiverMask, float4(faceUV, 0, level)).r;
	}

	if (afar)
	{
		if (mask > 0.004)
		{
			float inset = 0.5 * _RiverTint_TexelSize.y;
			float2 tintUV = float2((floor(faceUV.x * 6) + clamp(frac(faceUV.x * 6), inset, 1 - inset)) / 6, clamp(faceUV.y, inset, 1 - inset));
			float2 carried = tex2Dlod(_RiverTint, float4(tintUV, 0, 0)).rg;
			cover = mask;
			colour = FarWaterColour(carried, 0.5, alpha);
		}
	}
	else
	{
		// The cell's lake: below its surface, where the mask has a lake near (within a texel or so of its shore)
		if (list.z > 0)
		{
			float under = list.z - stands;
			float lake = saturate(under / pixelUp + 0.5) * saturate(mask * 8);
			if (lake > 0)
			{
				// (what it carries: two whole numbers of 63rds in one, as FarWater.LakePacked makes it)
				float carriedY = floor(list.w / 64);
				float2 carried = float2(list.w - carriedY * 64, carriedY) / 63;
				cover = lake;
				// As LayoutRivers colours a lake: by its depth, full at 2 m
				colour = FarWaterColour(carried, saturate(under * _RiverRadius / 2), alpha);
			}
		}

		// The cell's rivers
		if (list.y > 1.5)
		{
			int count = (int)min(list.y + 0.5, FAR_WATER_MOST);
			float width = max(_RiverCourse_TexelSize.z, 1);
			// The nearest water's edge (m, less than nothing inside it), with that stretch's half width, the distance to its middle
			// and what it carries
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
				// The share of the pixel's width the water covers, so an edge is soft over one pixel and a stream thinner than a
				// pixel fades by its width rather than shimmering or standing a pixel wide
				float river = saturate((min(bestHalf, bestDistance + pixel / 2) - max(-bestHalf, bestDistance - pixel / 2)) / pixel);
				if (river > cover)
				{
					cover = river;
					colour = FarWaterColour(bestCarried, saturate(1 - bestDistance / max(bestHalf, 0.01)), alpha);
				}
			}
		}
	}
	return cover;
}

#endif
