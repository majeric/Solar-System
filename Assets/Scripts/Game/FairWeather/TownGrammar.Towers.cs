using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// The towers: terraced towers, disc towers and curved glass towers in tiers with planted terraces and crowns, the needle, the geodesic domes. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		// ---------------------------------------------------------------------------------------------------------
		// Forms

		/// Tiers of floors, each smaller than the one below, drifting back from the front (the canal) and turning a
		/// few degrees: controlled asymmetry, never a concentric stack. Each tier's exposed top is a planted terrace.
		/// Returns the top tier's footprint and the height of its roof.
		private (List<Vector2> top, float z) Tiers(Buildings.Building b, float hx, float hy, Color tint, int tierMin, int tierMax,
			float shrink, float drift, float turn, float exponent, bool capsule, float slab, float proud, float spandrel, bool balconies)
		{
			float cx = 0, cy = 0, rot = Range(-turn, turn) * 0.5f;
			float z = 0f;
			int done = 0;
			int k = 0;
			List<Vector2> Shape(float sx, float sy, float ox, float oy, float r) =>
				capsule ? Capsule(sx, sy, 6, ox, oy, r) : Superellipse(sx, sy, exponent, 28, ox, oy, r);

			List<Vector2> poly = Shape(hx, hy, cx, cy, rot);
			Plinth(b, poly);
			FrontDoor(Inset(poly, -0.35f), 0);
			while (done < b.floors)
			{
				int floors = Mathf.Min(_rng.Next(tierMin, tierMax + 1), b.floors - done);
				float f = Mathf.Max(0.45f, 1 - k * shrink);
				poly = Shape(hx * f, hy * f, cx, cy, rot);
				Floors(poly, z, floors, tint, Glass, slab, proud, false, spandrel, balconies);
				z += floors * Buildings.FloorHeight;
				done += floors;
				k++;

				// The next tier: smaller, drifted back and sideways, turned; its terrace is what this tier leaves
				float fNext = Mathf.Max(0.45f, 1 - k * shrink);
				Vector2 room = new Vector2(hx * (f - fNext), hy * (f - fNext));
				cx = Mathf.Clamp(cx + Range(-1, 1) * drift * 0.7f, -hx * (1 - fNext) * 0.8f, hx * (1 - fNext) * 0.8f);
				cy = Mathf.Clamp(cy - Range(0.4f, 1.2f) * drift, -hy * (1 - fNext) * 0.9f, hy * (1 - fNext) * 0.9f);
				rot += Range(-turn, turn);
				List<Vector2> above = done < b.floors ? Shape(hx * fNext, hy * fNext, cx, cy, rot) : null;
				if (above != null && room.magnitude > 0.5f)
				{
					Terrace(poly, above, z + slab, tint);
				}
			}

			return (poly, z + slab);
		}

		/// A crown: a sweeping cantilevered disc over a glass drum, a planted crown with a pergola ring, or a few
		/// turning rings tapering up
		private void Crown(List<Vector2> top, float z, Color tint, int kind)
		{
			Vector2 centre = Vector2.zero;
			foreach (Vector2 p in top)
			{
				centre += p;
			}
			centre /= top.Count;
			float reach = 0f;
			foreach (Vector2 p in top)
			{
				reach = Mathf.Max(reach, (p - centre).magnitude);
			}
			switch (kind)
			{
				case 0:
					Prism(Offset(Superellipse(reach * 0.55f, reach * 0.45f, 2.2f, 20), centre.x, centre.y), z, z + 3.2f, Glass);
					Prism(Offset(Superellipse(reach * 1.08f, reach * 0.9f, 2.4f, 28, 0, 0, Range(-20, 20)), centre.x, centre.y - 0.8f), z + 3.2f, z + 3.7f, tint, tint, tint);
					Terrace(Offset(Superellipse(reach * 0.9f, reach * 0.72f, 2.4f, 24), centre.x, centre.y), null, z + 3.7f, tint, 7);
					break;
				case 1:
					Terrace(top, null, z, tint, 3.2f);
					Plant(centre, z + 0.3f, 3);
					for (int i = 0; i < 4; i++)
					{
						float turn = i * Mathf.PI / 2 + Range(0, 1);
						Plant(centre + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * reach * 0.4f, z + 0.3f, 3);
					}

					List<Vector2> ring = Superellipse(reach * 0.55f, reach * 0.55f, 2, 16, centre.x, centre.y);
					for (int i = 0; i < ring.Count; i += 4)
					{
						Frustum(0.18f, 0.18f, z + 0.3f, z + 3.4f, 6, tint, null, ring[i].x, ring[i].y);
					}
					Prism(Inset(ring, -0.4f), z + 3.4f, z + 3.75f, tint, tint, tint);
					break;
				default:
					float r = reach * 0.7f;
					float h = z;
					for (int i = 0; i < 3; i++)
					{
						List<Vector2> ring2 = Superellipse(r, r * 0.8f, 2.3f, 20, centre.x, centre.y - i * 0.6f, i * 12);
						Prism(ring2, h, h + 1.4f, i % 2 == 0 ? tint : DarkGlass, tint);
						// The ring the next one steps back from is a planted ledge
						if (i < 2)
						{
							PlantRim(ring2, h + 1.4f, 0.8f, 4.5f);
						}
						h += 1.4f;
						r *= 0.72f;
					}

					Frustum(0.25f, 0.04f, h, h + Range(5, 10), 6, Accent);
					break;
			}
		}

		/// Terraced towers: a rounded slab or ellipse in tiers of 3-5 floors, drifting back and turning, every
		/// terrace planted; flats have deep balconies with cyan glass railings; a crown on top
		private void TerracedTower(Buildings.Building b, float hx, float hy, Color tint)
		{
			(List<Vector2> top, float z) = Tiers(b, hx, hy, tint, 3, 5, Range(0.12f, 0.18f), Range(1.5f, 2.5f), Range(3, 8),
				Range(2.4f, 3.8f), _rng.NextDouble() < 0.25, 0.6f, 0.4f, 1.0f, b.purpose == Buildings.Purpose.Homes);
			Crown(top, z, tint, _rng.Next(3));
		}

		/// Disc towers (after the reference): a stack of broad white discs with thick rounded rims, blue glass set
		/// deep between them; the discs swell and narrow up the tower rather than only shrinking; every few discs a
		/// planted rim with plants spilling over; a dense garden crown
		private void DiscTower(Buildings.Building b, float hx, float hy, Color tint)
		{
			float exponent = Range(2, 2.4f);
			float waves = Range(0.8f, 1.8f);
			float phase = Range(0, Mathf.PI * 2);
			float bulge = Range(0.08f, 0.16f);
			float taper = Range(0.15f, 0.3f);
			List<Vector2> core = Superellipse(hx * 0.8f, hy * 0.8f, exponent, 32);
			Plinth(b, core);
			float firstScale = Mathf.Clamp(0.82f + bulge * Mathf.Sin(phase) , 0.5f, 0.98f);
			// At ground level, just in front of the first rim (which stands up to 1.8 m proud): a vestibule
			FrontDoor(Inset(Superellipse(hx * firstScale, hy * firstScale, exponent, 32), -1.9f), 0);
			float z = 0f;
			int done = 0;
			int k = 0;
			List<Vector2> disc = core;
			while (done < b.floors)
			{
				int floors = Mathf.Min(_rng.Next(1, 3), b.floors - done);
				float t = (float)done / Mathf.Max(1, b.floors);
				float scale = Mathf.Clamp(0.82f + bulge * Mathf.Sin(t * Mathf.PI * waves + phase) - taper * t, 0.5f, 0.98f);
				disc = Superellipse(hx * scale, hy * scale, exponent, 32);
				// Thick white rims, as in the reference: nearly half the facade white, the blue glass set deep between
				float rim = Range(1.3f, 1.7f);
				float proud = Range(1.0f, 1.8f);
				Rim(disc, z, rim, proud, tint, k == 0);
				float band = floors * Buildings.FloorHeight - rim;
				Prism(Inset(disc, 0.6f), z + rim, z + rim + band, Glass);
				// Every few discs a planted rim: shrubs and small trees along its edge, spilling over
				if (k % 3 == 2)
				{
					List<Vector2> edge = Inset(disc, -proud + 0.7f);
					for (int i = 0; i < edge.Count; i += 3)
					{
						Plant(edge[i], z + rim, i % 2 == 0 ? 1 : 2);
					}
				}

				z += floors * Buildings.FloorHeight;
				done += floors;
				k++;
			}

			Rim(disc, z, 1.0f, 1.4f, tint, false);
			Crown(disc, z + 1.0f, tint, 1);
		}

		/// Curved towers: an ellipse or capsule of dark glass banded in white, twisting a little as it rises, with
		/// two or three planted setbacks and a sculptural crown
		private void GlassTower(Buildings.Building b, float hx, float hy)
		{
			(List<Vector2> top, float z) = Tiers(b, hx, hy, White, 5, 7, Range(0.09f, 0.13f), Range(0.8f, 1.5f), Range(5, 10),
				2, _rng.NextDouble() < 0.4, 0.4f, 0.3f, 0.7f, b.purpose == Buildings.Purpose.Homes);
			Crown(top, z, White, _rng.NextDouble() < 0.5 ? 0 : 2);
		}

		/// The needle: a white shaft, a glass saucer near the top, a spire
		private void Needle(Buildings.Building b)
		{
			float h = b.height;
			float disc = h * 0.78f;
			Plinth(b, Circle(6, 12));
			Frustum(7, 7, 0, 5, 16, Glass, White);                      // a glass lobby round the foot
			Door(new Vector2(0, 7), Vector2.up, 0, 2.4f, 3f);
			Frustum(3.4f, 2.6f, 0, disc - 5, 12, White);                // the shaft
			Frustum(4.5f, 4.5f, h * 0.42f, h * 0.42f + 1.2f, 16, White, White);   // a ring half way up
			Frustum(2.6f, 12.5f, disc - 5, disc, 20, White);            // the saucer's underside
			Frustum(12.5f, 12.5f, disc, disc + 3.6f, 24, Glass);        // its glass band
			Frustum(13.2f, 13.2f, disc + 3.6f, disc + 4.2f, 24, White);
			Frustum(13.2f, 4, disc + 4.2f, disc + 7, 20, White, White); // its roof
			Frustum(2.2f, 1.6f, disc + 7, h * 0.93f, 8, White, White);
			Frustum(0.45f, 0.05f, h * 0.93f, h * 1.08f, 6, Accent);
			for (int k = 0; k < 6; k++)
			{
				float angle = k * Mathf.PI / 3;
				Plant(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 11, 0, 2);
			}
		}

		/// A geodesic glass dome on a white drum with a glass band
		private void Dome(Buildings.Building b, float r, Color tint)
		{
			List<Vector2> drum = Circle(r, 28);
			Plinth(b, drum);
			float drumHeight = Mathf.Max(1, b.floors) * Buildings.FloorHeight;
			Door(new Vector2(0, r), Vector2.up, 0.6f, 2.4f, 2.8f);
			Frustum(r + 0.3f, r + 0.3f, 0, 0.6f, 28, tint);
			Frustum(r - 0.2f, r - 0.2f, 0.6f, drumHeight, 28, Glass);
			Frustum(r + 0.5f, r + 0.5f, drumHeight, drumHeight + 0.8f, 28, tint, tint);
			FacetDome(r * 0.97f, r * Range(0.62f, 0.8f), drumHeight + 0.8f, 20, 6, LightGlass, tint);

			// A planted rim: shrubs round the white band at the dome's foot, like the terraces' edges
			int shrubs = Mathf.Max(8, Mathf.RoundToInt(2 * Mathf.PI * r / 5));
			for (int k = 0; k < shrubs; k++)
			{
				float angle = 2 * Mathf.PI * (k + 0.5f) / shrubs;
				Plant(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (r + 0.2f), drumHeight + 0.8f, 1);
			}
		}
	}
}
