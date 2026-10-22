using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// The machine beneath and the odds and ends: maintenance hatches, processors, vents, transit entrances, pylons, monitors, playgrounds, frames. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		/// A maintenance hatch: a pale rimmed disc in the grass with a cyan ring, a reminder of what lies below
		private void Hatch(float r)
		{
			Frustum(r, r * 0.95f, -0.2f, 0.25f, 16, Metal, Metal);
			Frustum(r * 0.8f, r * 0.8f, 0.25f, 0.3f, 16, Dark, Dark);
			Frustum(r * 0.86f, r * 0.84f, 0.25f, 0.32f, 16, Accent);
			for (int k = 0; k < 4; k++)
			{
				float angle = k * Mathf.PI / 4;
				_kit.Box(P(0, 0, 0.33f), Dir(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))) * r * 0.78f,
					Dir(new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle))) * 0.08f, _z * 0.03f, Metal);
			}
		}

		/// An atmospheric processor: a great white cylinder among the trees, banded with dark louvres, a fan
		/// housing on top, a cyan band, pipes running into the ground
		private void Processor(Buildings.Building b, float r)
		{
			float h = 26f;
			Plinth(b, Circle(r, 16));
			Frustum(r, r, 0, h, 24, White);
			foreach (float z in new[] { 5f, 10f, 15f, 20f })
			{
				Frustum(r + 0.08f, r + 0.08f, z, z + 1.6f, 24, Dark);
			}

			Frustum(r + 0.1f, r + 0.1f, h - 1.6f, h - 1.1f, 24, Accent);
			Frustum(r, r * 0.8f, h, h + 1.2f, 24, White, Dark);
			Frustum(r * 0.6f, r * 0.6f, h + 1.2f, h + 1.5f, 16, Metal, Dark);
			foreach (int side in new[] { -1, 1 })
			{
				_kit.Box(P(side * (r + 2.5f), 0, 0.8f), _x * 2.5f, _y * 0.6f, _z * 0.6f, Metal);
			}
		}

		/// A ventilation structure against the wall: a long low white shell with dark louvres facing the canal
		private void Vent(Buildings.Building b, float hx, float hy)
		{
			List<Vector2> poly = Capsule(hx, hy, 6);
			Plinth(b, poly);
			Prism(poly, 0, 1.2f, White);
			for (int k = 0; k < 6; k++)
			{
				float z = 1.2f + k * 0.55f;
				Prism(Inset(poly, 0.2f + k * 0.35f), z, z + 0.3f, White);
				Prism(Inset(poly, 0.35f + k * 0.35f), z + 0.3f, z + 0.55f, Dark);
			}

			Prism(Inset(poly, 2.4f), 4.5f, 4.8f, Metal, Dark);
		}

		/// A way underground: a curved glass canopy over a ramp going down into the dark, framed in white
		private void TransitEntrance(float hx, float hy)
		{
			Prism(RoundedRect(hx, hy, 0.5f, 2), -0.1f, 0.3f, White, WarmWhite);
			Prism(RoundedRect(hx - 1.5f, hy - 1.5f, 0.3f, 2), 0.25f, 0.32f, Dark, Dark);
			Vault(hy - 0.8f, hx - 1, 3.2f, 0.3f, LightGlass, null, White, 10);
			Frustum(0.12f, 0.12f, 0.3f, 3.6f, 6, Accent, Accent, hx - 0.6f, hy - 0.6f);
		}

		/// A structural pylon: part of the station's own frame breaking out of the ground by the wall, pale and
		/// ribbed like the axial structures overhead
		private void Pylon(float hx, float hy)
		{
			float h = Range(24, 36);
			Vector3 lean = -_y * 0.35f;
			Vector3 up = (_z + lean).normalized;
			Color pale = new Color(0.74f, 0.75f, 0.77f);
			_kit.Box(P(0, -hy * 0.3f, h / 2 - 2), _x * hx * 0.45f, up * h / 2, Vector3.Cross(up, _x).normalized * hy * 0.3f, pale);
			for (int k = 1; k < 5; k++)
			{
				float z = h * k / 5 - 2;
				_kit.Box(P(0, -hy * 0.3f, z) + lean * z * 0.01f, _x * (hx * 0.47f), up * 0.3f, Vector3.Cross(up, _x).normalized * (hy * 0.32f), Dark);
			}
		}

		/// An environmental monitoring mast: a slim post with a sensor dish, a small panel and a cyan light
		private void Monitor()
		{
			Frustum(0.6f, 0.6f, 0, 0.3f, 8, Stone, Stone);
			Frustum(0.08f, 0.06f, 0.3f, 6.5f, 6, White);
			Frustum(0.02f, 0.9f, 5.2f, 5.6f, 10, White, White, 0.45f);
			_kit.Box(P(-0.5f, 0, 3.2f), _x * 0.45f, _y * 0.02f, _z * 0.35f, DarkGlass);
			Frustum(0.12f, 0.12f, 6.5f, 6.75f, 6, Accent, Accent);
		}

		/// Playground frames: a few low arches and posts in white and cyan
		private void Playground(float hx, float hy)
		{
			Vault(2.2f, 0.15f, 2.2f, 0, White, null, null, 8, -hx * 0.4f);
			Vault(1.6f, 0.15f, 1.6f, 0, Accent, null, null, 8, hx * 0.3f, hy * 0.3f);
			for (int k = 0; k < 4; k++)
			{
				Frustum(0.12f, 0.12f, 0, 1.2f + k * 0.3f, 6, k % 2 == 0 ? White : Accent, Wood, hx * 0.1f + k * 0.8f, -hy * 0.35f);
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// Props

		private void Frame(float s, float a, float h, float yaw, int seed)
		{
			float turn = yaw * Mathf.Deg2Rad;
			Vector3 along = Space.Along(s, a);
			Vector3 across = Space.Across(s, a);
			_origin = Space.ToLocal(s, a, h);
			_x = along * Mathf.Cos(turn) + across * Mathf.Sin(turn);
			_y = along * -Mathf.Sin(turn) + across * Mathf.Cos(turn);
			_z = Space.Up(s, a);
			UseFrame();
			_rng = new System.Random(seed);
			_faceSeed = seed;
		}
	}
}
