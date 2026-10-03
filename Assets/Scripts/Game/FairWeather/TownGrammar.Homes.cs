using System.Collections.Generic;
using UnityEngine;
using Form = FairWeather.Buildings.Form;

namespace FairWeather
{
	/// Homes: curved mid-rise blocks and suburban crescents, villas, terrace rows, farmhouses. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		/// Curved blocks: a crescent of floors, each drifting back from the one below so every level opens onto a
		/// planted terrace; the courtyard in the crescent's arms is planted with trees. Mid-rise in the city (shops
		/// below and flats above when mixed), crescents of houses in the suburbs.
		private void CurvedBlock(Buildings.Building b, float hx, float hy, Color tint, bool city)
		{
			var sag = b.curve == 0 ? Range(3, 6) : b.curve;
			var depth = b.depth;
			var n = Mathf.Max(8, Mathf.CeilToInt(hx / 3));
			var poly = Band(hx, depth, sag, n);
			Plinth(b, RoundedRect(hx, hy + Mathf.Abs(sag) / 2, 0.5f));
			var z = 0f;
			var back = 0f;
			for (var f = 0; f < b.floors; f++)
			{
				var shop = b.purpose == Buildings.Purpose.Mixed && f == 0;
				var lengthScale = 1 - f * 0.05f;
				var level = Offset(Band(hx * lengthScale, depth - f * 0.4f, sag, n), Range(-0.4f, 0.4f), -back);
				Floors(level, z, 1, tint, Glass, 0.5f, shop ? 0.6f : 0.4f, true, shop ? 0.2f : 0.5f, !shop && b.purpose != Buildings.Purpose.Work);
				z += Buildings.FloorHeight;
				var nextBack = back + Range(1.2f, 2.6f);
				if (f < b.floors - 1)
				{
					// The terrace: a green strip along the front of this level's roof, with planters
					var strip = Offset(Band(hx * lengthScale * 0.97f, nextBack - back + 0.6f, sag, n), 0, -back + depth / 2 - (nextBack - back) / 2);
					Prism(strip, z + 0.5f, z + 0.75f, tint, Garden, null, true);
					for (var x = -hx * lengthScale * 0.85f; x <= hx * lengthScale * 0.85f; x += 6)
					{
						var t = x / hx;
						Plant(new Vector2(x, sag * (1 - t * t) - sag / 2 + depth / 2 - back - 0.8f), z + 0.75f, 1 + Mathf.Abs((int)(x / 6)) % 2);
					}
				}

				poly = level;
				back = nextBack;
			}

			RoofGarden(poly, z + 0.5f, tint, true);
			PlantRim(poly, z + 0.75f, 0.9f, 5.5f);

			// Doors along the front: shop doors every 12 m where there are shops, a door to each house otherwise
			var doorSpacing = b.purpose == Buildings.Purpose.Mixed ? 12f : city ? 18f : 8f;
			for (var x = -hx + doorSpacing / 2; x < hx; x += doorSpacing)
			{
				var tx = x / hx;
				var y = sag * (1 - tx * tx) - sag / 2 + depth / 2;
				Door(new Vector2(x, y), new Vector2(2 * sag * tx / hx, 1).normalized, 0, b.purpose == Buildings.Purpose.Mixed ? 3f : 1.4f);
			}

			// The courtyard in front, held by the crescent's arms
			for (var x = -hx * 0.6f; x <= hx * 0.6f; x += 8)
			{
				Plant(new Vector2(x + Range(-2, 2), sag * 0.9f + depth / 2 + Range(3, 6)), 0, 3);
			}
		}

		/// Homes: one or two curved white volumes, the lower glazed under a white fascia, the upper turned and
		/// cantilevered off it; a planted roof, a covered terrace under a disc canopy, a garden tree or two
		private void Villa(Buildings.Building b, float hx, float hy, Color tint)
		{
			var exponent = Range(2.3f, 3.6f);
			var lower = Superellipse(hx, hy, exponent, 24);
			Plinth(b, lower);
			FrontDoor(lower, 0);
			Prism(Inset(lower, 0.1f), 0, 0.9f, tint);
			Prism(Inset(lower, 0.25f), 0.9f, Buildings.FloorHeight - 0.9f, Glass);
			Prism(lower, Buildings.FloorHeight - 0.9f, Buildings.FloorHeight, tint, Garden, tint);
			var top = lower;
			var z = Buildings.FloorHeight;
			for (var f = 1; f < b.floors; f++)
			{
				var turn = Range(-28, 28);
				var shift = new Vector2(Range(-0.3f, 0.3f) * hx, Range(-0.35f, 0.1f) * hy);
				var upper = _rng.NextDouble() < 0.5
					? Capsule(hx * Range(0.7f, 0.95f), hy * Range(0.55f, 0.75f), 6, shift.x, shift.y, turn)
					: Superellipse(hx * Range(0.65f, 0.9f), hy * Range(0.6f, 0.8f), Range(2.2f, 3), 22, shift.x, shift.y, turn);
				Prism(upper, z, z + 0.4f, tint, tint, tint);
				Prism(Inset(upper, 0.3f), z + 0.4f, z + 1.1f, tint);
				Prism(Inset(upper, 0.3f), z + 1.1f, z + Buildings.FloorHeight - 0.4f, Glass);
				Prism(upper, z + Buildings.FloorHeight - 0.4f, z + Buildings.FloorHeight, tint, Garden);
				Terrace(top, upper, z, tint, 5);
				top = upper;
				z += Buildings.FloorHeight;
			}

			Plant(Vector2.zero + new Vector2(Range(-1, 1), Range(-1, 1)), z, 1);
			// A planted rim round the top roof
			PlantRim(top, z, 0.8f, 3.5f, 0.2f);

			// A covered terrace: a thin white disc on two slender posts off one side
			var side = _rng.NextDouble() < 0.5 ? -1 : 1;
			var c = new Vector2(side * (hx + 1.5f), hy * 0.3f);
			Prism(Superellipse(3.2f, 2.6f, 2, 16, c.x, c.y), Buildings.FloorHeight - 0.45f, Buildings.FloorHeight - 0.2f, tint, tint, tint);
			Frustum(0.08f, 0.08f, 0, Buildings.FloorHeight - 0.45f, 6, tint, null, c.x + side * 2.2f, c.y + 1.5f);
			Frustum(0.08f, 0.08f, 0, Buildings.FloorHeight - 0.45f, 6, tint, null, c.x + side * 2.2f, c.y - 1.5f);
			Plant(new Vector2(-side * (hx + 3), -hy * 0.2f), 0, 3);
		}

		/// A curved row of houses, each marked by a white fin and a floor more or less than its neighbours;

		/// planted roofs
		private void TerraceRow(Buildings.Building b, float hx, float hy)
		{
			var sag = Range(1.5f, 4);
			var units = Mathf.Max(1, b.units);
			var width = 2 * hx / units;
			Plinth(b, RoundedRect(hx, hy + sag / 2, 0.2f, 1));
			for (var u = 0; u < units; u++)
			{
				var x0 = -hx + width * u;
				var floors = Mathf.Max(2, b.floors + _rng.Next(-1, 2));
				var tint = Color.Lerp(White, WarmWhite, Range(0, 0.8f));
				// The unit's slice of the curved band
				var n = 4;
				var outer = new List<Vector2>();
				var inner = new List<Vector2>();
				for (var k = 0; k <= n; k++)
				{
					var x = x0 + width * k / n;
					var t = x / hx;
					var y = sag * (1 - t * t) - sag / 2;
					outer.Add(new Vector2(x, y + hy));
					inner.Add(new Vector2(x, y - hy));
				}

				outer.Reverse();
				var slice = new List<Vector2>(outer);
				slice.AddRange(inner);
				Floors(slice, 0, floors, tint, Glass, 0.45f, 0.25f, true, 0.6f);
				var mid = x0 + width / 2;
				var tm = mid / hx;
				Door(new Vector2(mid, sag * (1 - tm * tm) - sag / 2 + hy), new Vector2(2 * sag * tm / hx, 1).normalized, 0.45f, 1.2f, 2.2f);
				RoofGarden(slice, floors * Buildings.FloorHeight + 0.45f, tint, true);
				Plant(new Vector2(x0 + width / 2, sag * (1 - Mathf.Pow((x0 + width / 2) / hx, 2)) - sag / 2), floors * Buildings.FloorHeight + 0.7f, 1);
				var fin = RoundedRect(0.15f, hy + 0.6f, 0.01f, 0, x0, sag * (1 - Mathf.Pow(x0 / hx, 2)) - sag / 2);
				if (u > 0) Prism(fin, 0, floors * Buildings.FloorHeight + 0.8f, tint, tint);
			}
		}

		/// Farmhouses: curved white homes of one or two floors, like the villas but lower and longer
		private void Farmhouse(Buildings.Building b, float hx, float hy, Color tint)
		{
			b.floors = Mathf.Max(b.floors, 2);
			Villa(b, hx, hy, tint);
		}
	}
}
