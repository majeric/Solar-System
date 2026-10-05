using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// The country's buildings: barns, sheds and huts (with planted beds at their feet), boathouses, silos, greenhouses, hangars, depots and terminals. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		/// Barns, sheds and huts: clean barrel-vaulted shells on a low wall
		private void VaultedShed(Buildings.Building b, float hx, float hy, float wall, float rise, Color walls, Color shell, Color ends)
		{
			List<Vector2> poly = RoundedRect(hx, hy, 0.01f, 0);
			Plinth(b, poly);
			Prism(poly, 0, wall, walls);
			Vault(hx, hy, rise, wall, shell, ends);
			Prism(RoundedRect(hx * 0.35f, 0.1f, 0.01f, 0, 0, hy), 0, wall + rise * 0.55f, Dark);
			FootBed(poly, hx * 0.4f);
		}

		/// A planted bed along a building's foot: shrubs a pace out from its walls, leaving the doorway at the front
		/// (+y) clear for doorClear either side of the middle
		private void FootBed(List<Vector2> poly, float doorClear)
		{
			List<Vector2> edge = Inset(poly, -1.2f);
			float travelled = 2f;
			for (int k = 0; k < edge.Count; k++)
			{
				Vector2 p0 = edge[k];
				Vector2 p1 = edge[(k + 1) % edge.Count];
				float length = (p1 - p0).magnitude;
				while (travelled < length)
				{
					Vector2 p = Vector2.Lerp(p0, p1, travelled / length);
					travelled += 4;
					if (p.y > 0 && Mathf.Abs(p.x) < doorClear + 1.5f)
					{
						continue;
					}
					Plant(p, 0, 1);
				}

				travelled -= length;
			}
		}

		private void Boathouse(Buildings.Building b, float hx, float hy)
		{
			List<Vector2> poly = RoundedRect(hx, hy, 0.01f, 0);
			Plinth(b, poly);
			Prism(poly, 0, 2.8f, Wood);
			Vault(hx + 0.4f, hy + 0.4f, 2.4f, 2.8f, White, Wood, null, 10);

			// The jetty: a deck just above the water, out from the front on posts
			float deck = RingSpace.WaterLevel + 0.8f - b.ground;
			float length = b.jetty;
			List<Vector2> jetty = RoundedRect(1.4f, length / 2, 0.01f, 0, 0, hy + length / 2);
			Prism(jetty, deck - 0.25f, deck, Wood, Wood);
			for (float y = hy + 2; y <= hy + length; y += 3)
			{
				foreach (float x in new[] { -1.2f, 1.2f })
				{
					Prism(RoundedRect(0.12f, 0.12f, 0.01f, 0, x, y), deck - 3, deck - 0.25f, Wood);
				}
			}
		}

		private void Silo(Buildings.Building b, float r)
		{
			Plinth(b, Circle(r, 12));
			Frustum(r, r, 0, b.height, 14, White);
			Frustum(r + 0.05f, r + 0.05f, b.height * 0.5f, b.height * 0.5f + 0.4f, 14, Accent);
			FacetDome(r, r * 0.6f, b.height, 14, 3, White, WarmWhite);
			PlantRim(Circle(r, 12), 0, -1.3f, 3.5f, 0);
		}

		/// Greenhouses: glass barrel vaults ribbed in white, on a low white wall
		private void Greenhouse(Buildings.Building b, float hx, float hy)
		{
			List<Vector2> poly = RoundedRect(hx, hy, 0.01f, 0);
			Plinth(b, poly);
			Prism(poly, 0, 0.8f, White);
			// Run the vault along the building's length
			Vector3 yaw = _x;
			_x = _y;
			_y = -yaw;
			Vault(hy, hx, 3.2f, 0.8f, LightGlass, LightGlass, White);
			_y = _x;
			_x = yaw;
			FootBed(poly, hx * 0.3f);
		}

		/// A hangar: a barrel vault over the floor, its doors facing the pad
		private void Hangar(Buildings.Building b, float hx, float hy)
		{
			Plinth(b, RoundedRect(hx, hy, 0.01f, 0));
			Vault(hx, hy, b.height, 0, White, null, Metal, 14);
			int n = Far ? 7 : 14;
			for (int k = 0; k < n; k++)
			{
				float t0 = Mathf.PI * k / n;
				float t1 = Mathf.PI * (k + 1) / n;
				float x0 = -hx * Mathf.Cos(t0);
				float x1 = -hx * Mathf.Cos(t1);
				float z0 = b.height * Mathf.Sin(t0);
				float z1 = b.height * Mathf.Sin(t1);
				_kit.Triangle(P(x0, -hy, z0), P(x1, -hy, z1), P(0, -hy, 0), -_y, White);
				_kit.Quad(P(x0, hy, z0), P(x1, hy, z1), P(x1 * 0.85f, hy, z1 * 0.85f), P(x0 * 0.85f, hy, z0 * 0.85f), _y, White);
				_kit.Triangle(P(x0 * 0.85f, hy - 1, z0 * 0.85f), P(x1 * 0.85f, hy - 1, z1 * 0.85f), P(0, hy - 1, 0), _y, Dark);
			}

			Frustum(0.3f, 0.3f, b.height * 0.85f, b.height * 0.85f + 0.3f, 8, Accent, Accent, 0, hy);
		}

		/// Utility buildings: a white capsule with a dark window band and a planted roof. Terminals: two glass
		/// floors under a sweeping disc roof.
		private void Depot(Buildings.Building b, float hx, float hy, bool terminal)
		{
			if (terminal)
			{
				List<Vector2> glass = Superellipse(hx, hy, 2.6f, 28);
				Plinth(b, glass);
				FrontDoor(Inset(glass, -0.4f), 0, 3f);
				Floors(glass, 0, b.floors, White, Glass, 0.5f, 0.4f, false, 0);
				float z = b.floors * Buildings.FloorHeight + 0.5f;
				Prism(Superellipse(hx + 5, hy + 6, 2.2f, 32, 0, 2), z, z + 0.5f, White, White, White);
				Terrace(Superellipse(hx * 0.8f, hy * 0.8f, 2.4f, 24), null, z + 0.5f, White, 6);
				return;
			}

			List<Vector2> poly = Capsule(hx, hy, 8);
			Plinth(b, poly);
			Prism(poly, 0, 3.0f, WarmWhite);
			Prism(Inset(poly, -0.05f), 3.0f, 4.0f, DarkGlass);
			Prism(poly, 4.0f, 4.6f, WarmWhite, Garden);
			Prism(RoundedRect(hx * 0.3f, 0.1f, 0.01f, 0, 0, hy), 0, 3.0f, Dark);

			// Shrubs along the green roof's edges
			for (float x = -hx + 3; x <= hx - 3; x += 6)
			{
				foreach (float y in new[] { -hy + 1.5f, hy - 1.5f })
				{
					Plant(new Vector2(x, y), 4.6f, 1);
				}
			}
		}
	}
}
