using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Parks and landmarks: pavilions, shelters, fountains, civic halls, schools, sports stands, sculptures, lookouts, observatories, labs. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		private void Pavilion(Buildings.Building b, float r)
		{
			Plinth(b, Circle(r, 12));
			Frustum(r, r, 0, 0.4f, 16, Stone, Stone);
			for (int k = 0; k < 8; k++)
			{
				float angle = k * Mathf.PI / 4;
				Vector2 c = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (r - 0.8f);
				Frustum(0.25f, 0.25f, 0.4f, 3.6f, 6, White, null, c.x, c.y);
			}

			Frustum(r, r, 3.6f, 4.1f, 16, White, White);
			FacetDome(r * 0.95f, r * 0.55f, 4.1f, 16, 3, White, WarmWhite);
		}

		/// A shelter: a thin curved white canopy on four slender posts over a table
		private void Shelter(float hx, float hy)
		{
			foreach (float x in new[] { -hx + 0.4f, hx - 0.4f })
			{
				foreach (float y in new[] { -hy + 0.4f, hy - 0.4f })
				{
					Frustum(0.08f, 0.08f, 0, 2.4f, 6, White, null, x, y);
				}
			}

			Prism(RoundedRect(hx - 0.6f, 0.5f, 0.3f, 2), 0, 0.75f, Wood, Wood);
			Vault(hx + 0.6f, hy + 0.6f, 0.9f, 2.4f, White, null, null, 8);
		}

		private void Fountain(float r)
		{
			Frustum(r, r, 0, 0.6f, 20, Stone);
			Frustum(r - 0.4f, r - 0.4f, 0, 0.6f, 20, Stone);
			Cap(Circle(r - 0.4f, 20), 0.45f, _z, Water, false);
			Frustum(0.5f, 0.4f, 0.45f, 1.8f, 8, Stone, Stone);
			Frustum(0.4f, 1.6f, 1.8f, 2.1f, 10, Stone, Water);
			Frustum(0.25f, 0.1f, 2.1f, 2.9f, 6, Stone, Stone);
		}

		// ---------------------------------------------------------------------------------------------------------
		// Landmarks and the machine beneath

		/// A civic hall: a great glass crescent under a sweeping white roof that overhangs its public terrace;

		/// planters along the terrace, a planted roof
		private void CivicHall(Buildings.Building b, float hx, float hy, Color tint)
		{
			float sag = hy * 0.55f;
			float depth = hy * 0.9f;
			int n = 20;
			List<Vector2> hall = Band(hx, depth, sag, n);
			Plinth(b, RoundedRect(hx, hy, 1, 2));
			// The terrace: a broad white plinth in front, a step up from the plaza, planted along its edge
			List<Vector2> terrace = Offset(Band(hx * 1.02f, depth * 0.8f, sag, n), 0, depth * 0.75f);
			Prism(terrace, 0, 0.9f, tint, WarmWhite, null, true);
			for (float x = -hx * 0.85f; x <= hx * 0.85f; x += 7)
			{
				float t = x / hx;
				Plant(new Vector2(x, sag * (1 - t * t) - sag / 2 + depth * 1.05f), 0.9f, 2);
			}

			Floors(hall, 0.9f, b.floors, tint, Glass, 0.6f, 0.2f, true, 0);
			foreach (float x in new[] { -hx * 0.3f, 0, hx * 0.3f })
			{
				float tx = x / hx;
				Door(new Vector2(x, sag * (1 - tx * tx) - sag / 2 + depth / 2), new Vector2(2 * sag * tx / hx, 1).normalized, 0.9f, 2.6f, 3.2f);
			}
			float top = 0.9f + b.floors * Buildings.FloorHeight + 0.6f;
			// The sweeping roof: wider and deeper than the hall, overhanging the terrace, on slender columns
			List<Vector2> roof = Offset(Band(hx * 1.12f, depth * 1.7f, sag, n), 0, depth * 0.35f);
			Prism(roof, top + 1.2f, top + 2.0f, tint, Garden, tint, true);
			PlantRim(roof, top + 2.0f, 1.2f, 6, 0.4f);
			for (float x = -hx; x <= hx; x += 8)
			{
				float t = x / hx;
				float y = sag * (1 - t * t) - sag / 2 + depth * 1.1f;
				Frustum(0.25f, 0.25f, 0.9f, top + 1.2f, 8, tint, null, x, y);
			}

			Prism(Offset(Band(hx * 0.9f, depth * 0.6f, sag, n), 0, 0), top, top + 1.2f, DarkGlass, null, null, true);
		}

		/// A school: a low crescent of two floors round a planted courtyard, with a small glass dome over its hall
		private void School(Buildings.Building b, float hx, float hy, Color tint)
		{
			float sag = hy * 0.6f;
			List<Vector2> wing = Band(hx, 9, sag, 14);
			Plinth(b, RoundedRect(hx, hy, 1, 2));
			Floors(wing, 0, 2, tint, Glass, 0.5f, 0.5f, true, 0.9f);
			Door(new Vector2(0, sag / 2 + 4.5f), Vector2.up, 0, 2.4f, 2.6f);
			RoofGarden(wing, 2 * Buildings.FloorHeight + 0.5f, tint, true);
			Frustum(6, 6, 0, 4, 20, Glass, null, 0, -sag / 2 - 6);
			FacetDome(6.3f, 3.5f, 4, 16, 3, LightGlass, tint, 0, -sag / 2 - 6);
			for (float x = -hx * 0.5f; x <= hx * 0.5f; x += 7)
			{
				Plant(new Vector2(x, sag * 0.8f + 6), 0, 3);
			}
		}

		/// A sports field's stand: a few white steps under a curved canopy, and goals at the field's ends
		private void Stand(float hx, float hy, Color tint)
		{
			// The field itself is the plot (painted by the surface); the stand runs along its back
			for (int k = 0; k < 4; k++)
			{
				Prism(RoundedRect(hx * 0.4f, 0.6f, 0.01f, 0, 0, -hy + 1.2f + k * 1.2f), 0, 0.45f * (k + 1), tint, tint);
			}
			Vault(hx * 0.42f, 3, 1.4f, 3.2f, tint, null, null, 8, 0, -hy + 3);
			foreach (int end in new[] { -1, 1 })
			{
				float x = end * (hx - 1);
				Frustum(0.06f, 0.06f, 0, 2.4f, 5, White, null, x, -3.6f);
				Frustum(0.06f, 0.06f, 0, 2.4f, 5, White, null, x, 3.6f);
				Prism(RoundedRect(0.06f, 3.6f, 0.01f, 0, x), 2.3f, 2.45f, White, White);
			}
		}

		/// A sculpture: a white arc sweeping up out of the lawn, on a low stone plinth
		private void Sculpture(float r)
		{
			Frustum(r * 0.5f, r * 0.5f, 0, 0.35f, 16, Stone, Stone);
			float height = Range(5, 8);
			float twist = Range(-30, 30) * Mathf.Deg2Rad;
			for (int k = 0; k < 16; k++)
			{
				float t0 = Mathf.PI * k / 16;
				float t1 = Mathf.PI * (k + 1) / 16;
				Vector3 p0 = new Vector3(-r * 0.4f * Mathf.Cos(t0), Mathf.Sin(t0 * 2) * 0.6f, height * Mathf.Sin(t0));
				Vector3 p1 = new Vector3(-r * 0.4f * Mathf.Cos(t1), Mathf.Sin(t1 * 2) * 0.6f, height * Mathf.Sin(t1));
				float w = 0.35f + 0.25f * Mathf.Sin(t0);
				Vector3 c = P(new Vector2((p0.x + p1.x) / 2, (p0.y + p1.y) / 2), (p0.z + p1.z) / 2 + 0.35f);
				Vector3 along = (_x * (p1.x - p0.x) + _y * (p1.y - p0.y) + _z * (p1.z - p0.z));
				Vector3 side = (_y * Mathf.Cos(twist) + _x * Mathf.Sin(twist) * 0.2f).normalized;
				Vector3 thick = Vector3.Cross(along.normalized, side).normalized;
				_kit.Box(c, along * 0.55f, side * w, thick * 0.18f, White);
			}
		}

		/// A lookout tower: four slender white legs leaning in to a round platform with a cyan railing
		private void Lookout(Buildings.Building b, float r)
		{
			float h = b.height > 0 ? b.height : 16;
			Plinth(b, Circle(r, 8));
			for (int k = 0; k < 4; k++)
			{
				float angle = k * Mathf.PI / 2 + Mathf.PI / 4;
				Vector2 foot = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r * 0.9f;
				Vector2 headPoint = foot * 0.35f;
				int steps = 6;
				for (int i = 0; i < steps; i++)
				{
					Vector2 a0 = Vector2.Lerp(foot, headPoint, (float)i / steps);
					float z0 = h * i / steps;
					Frustum(0.18f, 0.16f, z0, z0 + h / steps + 0.05f, 6, White, null, a0.x, a0.y);
				}
			}

			Frustum(1.0f, 1.0f, 0, h, 10, White);
			Frustum(3.2f, 3.2f, h, h + 0.4f, 16, White, White);
			_dark = true;
			Frustum(3.2f, 3.2f, h + 0.4f, h + 1.4f, 16, Railing);
			_dark = false;
			Frustum(3.25f, 3.25f, h + 1.4f, h + 1.5f, 16, Accent, Accent);
		}

		/// An observatory: a white drum and dome with a dark slit, on the summit
		private void Observatory(Buildings.Building b, float r)
		{
			Plinth(b, Circle(r, 16));
			Frustum(r, r, 0, 4.5f, 20, White);
			Frustum(r * 0.98f, r * 0.98f, 3.2f, 4.2f, 20, DarkGlass);
			FacetDome(r, r * 0.95f, 4.5f, 20, 6, White, WarmWhite);
			_kit.Quad(P(-0.8f, r * 0.2f, 5.5f), P(0.8f, r * 0.2f, 5.5f), P(0.8f, r * 0.75f, 4.5f + r * 0.7f), P(-0.8f, r * 0.75f, 4.5f + r * 0.7f), _y + _z, Dark);
		}

		/// A research station's lab: a white capsule of two floors with a glass band and a small dome
		private void Lab(Buildings.Building b, float hx, float hy, Color tint)
		{
			List<Vector2> poly = Capsule(hx, hy, 8);
			Plinth(b, poly);
			FrontDoor(Inset(poly, -0.4f), 0);
			Floors(poly, 0, 2, tint, Glass, 0.5f, 0.4f, false, 1.0f);
			float z = 2 * Buildings.FloorHeight + 0.5f;
			Terrace(Capsule(hx * 0.9f, hy * 0.85f, 8), null, z, tint, 5);
			FacetDome(hy * 0.5f, hy * 0.35f, z + 0.3f, 12, 3, LightGlass, tint, hx * 0.4f);
		}
	}
}
