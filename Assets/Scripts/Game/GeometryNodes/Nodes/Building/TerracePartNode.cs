using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The parts a city's terraces are put together from (Majeric, 2026-11-06, choosing concept A, "the smooth terrace", with its curves
	/// given back): a bay of a row, flat-sided where it meets its neighbours, its front and back windowed, a band over each storey and a
	/// soft rounded parapet round a planted roof; a rounded end where a row stops; a shop's, a workshop's and a home's ground floor, told
	/// apart at the street; a curved planted balcony; and the street and square's furniture (awnings, a sign, a fountain, a lamp post) and
	/// the civic hall's dome and columns. Made at one plan, as the tower parts are (TowerParts), scaled across by the composer
	/// (CityComposer) but never up, so storeys line up along a row. A bay's plan is 8 wide (x, the street's way) by 6 deep, its front
	/// at +z; an end's is a rounded half 3 out from x = 0
	public static class TerraceParts
	{
		public enum Part
		{
			/// An upper storey of a bay: flat sides, windows front and back
			BayStorey,

			/// The band over a bay's storey: a ledge with a planter along the front and the back
			BayBand,

			/// A bay's roof: a soft rounded parapet round a planted top
			BayRoof,

			/// A storey of a row's rounded end, windows round its curve
			EndStorey,

			/// The band over an end's storey
			EndBand,

			/// An end's roof
			EndRoof,

			/// A shop's ground floor: glazed across its front over a timber riser, a door in the middle
			ShopFront,

			/// A workshop's ground floor: wide timber doors in a stone frame, small windows either side
			WorkshopFront,

			/// A home's ground floor: a door set back in a deep reveal, windows with planters under them
			HomeFront,

			/// A curved balcony standing out from a storey's floor, planted along its rail
			Balcony,

			/// A canvas awning over a shop's front, in the shop's colour and cream
			Awning,

			/// A sign board with its lettering
			Sign,

			/// A fountain: a round stone basin, a pillar and a bowl, water in both
			Fountain,

			/// A lamp post with its lantern (lit by a real light at night)
			LampPost,

			/// A hall's planted dome
			Dome,

			/// A column of a hall's portico
			Column,

			/// Carrowmoor's turf vaults (Majeric, 2026-11-06, choosing its concept C): a bay's storey a whole pitch high, windowed front
			/// and back, no band between storeys
			FinStorey,

			/// The same round a row's rounded end
			FinEndStorey,

			/// The wall over a ground floor, from its top to the storey above
			Lintel,

			/// A turf barrel vault over a bay, its axis from the street back, a white end at the back and a round glass end to the street
			VaultRoof,

			/// A stone fin standing proud at a party wall, a storey high
			Fin,

			/// A window's planted trough
			Trough,

			/// Appleforth's layered eaves (Majeric, 2026-11-06, choosing its concept C): a storey glazed front and back between timber posts
			GlazedStorey,

			/// A deep flared eave at a storey's head along a bay's front and back, planted on top, timber under
			EaveFront,

			/// The same all round a bay (a hall's or a tower's)
			EaveRing,

			/// A pitched turf roof over a bay, its ridge along the row, deep eaves front and back
			PitchRoof,

			/// A hipped turf roof all round a bay, deep eaves
			HipRoof,
		}

		/// A bay's half width and depth at the parts' size, and how far an end stands out (m)
		public const float HalfWidth = 4, HalfDepth = 3, EndReach = 3;

		/// How far a layered eave stands out from its wall, and a pitched or hipped roof's rise (m)
		public const float EaveOut = 1.4f, RoofRise = 2.6f;

		/// A canvas's colours: an awning's own (from the composer) and the cream it is striped with; a sign's board and lettering; stone,
		/// water and iron
		private static readonly Color Cream = new Color(0.95f, 0.90f, 0.78f), Board = new Color(0.20f, 0.30f, 0.28f), Lettering = new Color(0.92f, 0.88f, 0.70f),
			StoneGrey = new Color(0.82f, 0.79f, 0.72f), Water = new Color(0.30f, 0.55f, 0.72f, 0f), Iron = new Color(0.30f, 0.32f, 0.33f), Lantern = new Color(0.98f, 0.93f, 0.78f, 0f);

		private const float Wall = TowerParts.Wall, Pitch = TowerParts.Pitch;

		/// A bay's plan, front and back given more points so its bands bend smoothly
		private static List<Vector2> Bay() => new List<Vector2> { new(-HalfWidth, -HalfDepth), new(HalfWidth, -HalfDepth), new(HalfWidth, HalfDepth), new(-HalfWidth, HalfDepth) };

		/// A rounded end's plan: from the party side at x = 0 round through EndReach and back, a superellipse's half
		private static List<Vector2> End(int resolution)
		{
			List<Vector2> outline = new List<Vector2>();
			for (int i = 0; i <= resolution; i++)
			{
				float a = -Mathf.PI / 2 + Mathf.PI * i / resolution, c = Mathf.Cos(a), s = Mathf.Sin(a);
				outline.Add(new Vector2(EndReach * Mathf.Pow(Mathf.Abs(c), 2 / 2.6f), HalfDepth * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / 2.6f)));
			}
			return outline;
		}

		/// A part, in the earth given (an awning's canvas colour for the furniture)
		public static MeshData Build(Part part, Color earth, int resolution = 12)
		{
			TowerParts.Writer w = new TowerParts.Writer();
			List<Vector2> bay = Bay(), end = End(resolution);
			switch (part)
			{
				case Part.BayStorey:
					w.Prism(bay, 0, Wall, earth, TowerParts.Stucco);
					Windows(w, 3, 3);
					break;
				case Part.BayBand:
					TowerParts.Band(w, bay, Out(bay, 0.25f, false), earth);
					break;
				case Part.BayRoof:
					Roof(w, bay, earth, false);
					break;
				case Part.EndStorey:
					w.Prism(end, 0, Wall, earth, TowerParts.Stucco);
					for (int k = 0; k < 3; k++)
					{
						float a = (k - 1) * 0.9f;
						Vector2 on = new Vector2(EndReach * Mathf.Pow(Mathf.Cos(a), 2 / 2.6f), HalfDepth * Mathf.Sign(a) * Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 2 / 2.6f));
						Vector2 out1 = new Vector2(on.x / (EndReach * EndReach), on.y / (HalfDepth * HalfDepth)).normalized, along = new Vector2(-out1.y, out1.x);
						Window(w, on, along, out1);
					}
					break;
				case Part.EndBand:
					TowerParts.Band(w, end, Out(end, 0.25f, true), earth);
					break;
				case Part.EndRoof:
					Roof(w, end, earth, true);
					break;
				case Part.ShopFront:
					w.Prism(bay, 0, Wall, earth, TowerParts.Stucco);
					Front(w, 0, 3.2f, 0.1f, 0.45f, TowerParts.Timber);
					Front(w, 0, 3.2f, 0.45f, 2.3f, TowerParts.Glass, 0.03f);
					Front(w, 0, 1.1f, 0, 2.3f, TowerParts.Timber, 0.06f);
					Windows(w, 0, 2);
					break;
				case Part.WorkshopFront:
				{
					w.Prism(bay, 0, Wall, earth, TowerParts.Stucco);
					Color frame = new Color(earth.r * 0.8f, earth.g * 0.76f, earth.b * 0.7f);
					Front(w, -2.55f, 0.4f, 0, 2.85f, frame, 0.1f);
					Front(w, 2.55f, 0.4f, 0, 2.85f, frame, 0.1f);
					Front(w, 0, 5.5f, 2.5f, 2.85f, frame, 0.1f);
					Front(w, 0, 4.7f, 0, 2.5f, TowerParts.Timber, 0.05f);
					for (float x = -2.0f; x <= 2.01f; x += 0.5f)
					{
						Front(w, x, 0.05f, 0.1f, 2.4f, new Color(0.25f, 0.17f, 0.11f), 0.07f);
					}
					Front(w, -3.45f, 0.6f, 0.9f, 2.1f, TowerParts.Glass, 0.03f);
					Front(w, 3.45f, 0.6f, 0.9f, 2.1f, TowerParts.Glass, 0.03f);
					Windows(w, 0, 2);
					break;
				}
				case Part.HomeFront:
					w.Prism(bay, 0, Wall, earth, TowerParts.Stucco);
					Front(w, -0.75f, 0.3f, 0, 2.5f, earth, 0.45f);
					Front(w, 0.75f, 0.3f, 0, 2.5f, earth, 0.45f);
					Front(w, 0, 1.8f, 2.25f, 2.5f, earth, 0.45f);
					Front(w, 0, 1.2f, 0, 2.25f, TowerParts.Timber, 0.04f);
					foreach (float x in new[] { -2.6f, 2.6f })
					{
						Front(w, x, 1.5f, 0.9f, 2.2f, TowerParts.Glass, 0.03f);
						Front(w, x, 1.7f, 0, 0.6f, earth, 0.45f);
						Front(w, x, 1.5f, 0.6f, 0.75f, TowerParts.Moss, 0.42f, TowerParts.Planting);
					}
					Windows(w, 0, 2);
					break;
				case Part.Balcony:
				{
					List<Vector2> slab = new List<Vector2>();
					for (int i = 0; i <= resolution; i++)
					{
						float a = Mathf.PI * i / resolution;
						slab.Add(new Vector2(-1.5f * Mathf.Cos(a), 1.0f * Mathf.Sin(a)));
					}
					List<Vector2> under = BuildingOps.Inset(slab, 0.35f);
					w.Between(under, -0.35f, slab, 0, earth, TowerParts.Stucco);
					w.Cap(under, -0.35f, false, earth, TowerParts.Stucco);
					List<Vector2> inner = BuildingOps.Inset(slab, 0.12f);
					w.Walls(slab, 0, 0.75f, earth, TowerParts.Stucco);
					w.Walls(inner, 0.45f, 0.75f, earth, TowerParts.Stucco, false);
					w.Ring(slab, inner, 0.75f, true, TowerParts.Moss, TowerParts.Planting);
					w.Cap(inner, 0.45f, true, earth, TowerParts.Stucco);
					break;
				}
				case Part.Awning:
				{
					// (a curved canvas from the wall out over the pavement, striped across, its valance hanging at the front)
					float[] zs = { 0, 0.7f, 1.3f, 1.8f }, ys = { 0, -0.12f, -0.36f, -0.7f };
					for (int k = 0; k < 6; k++)
					{
						float x0 = -1.5f + k * 0.5f, x1 = x0 + 0.5f;
						Color canvas = k % 2 == 0 ? earth : Cream;
						for (int i = 0; i < zs.Length - 1; i++)
						{
							w.Between(new List<Vector2> { new(x0, zs[i]), new(x1, zs[i]) }, ys[i], new List<Vector2> { new(x0, zs[i + 1]), new(x1, zs[i + 1]) }, ys[i + 1], canvas, TowerParts.Plain);
						}
						w.Box(new Vector2((x0 + x1) / 2, 1.8f), Vector2.right, Vector2.up, 0.02f, 0.5f, -0.95f, -0.7f, 0.01f, canvas, TowerParts.Plain);
					}
					break;
				}
				case Part.Sign:
					w.Box(Vector2.zero, Vector2.right, Vector2.up, 0.08f, 2.4f, 0, 0.55f, 0.08f, Board, TowerParts.Plain);
					for (float x = -0.95f; x <= 0.96f; x += 0.38f)
					{
						w.Box(new Vector2(x, 0), Vector2.right, Vector2.up, 0.03f, 0.24f, 0.16f, 0.4f, 0.11f, Lettering, TowerParts.Plain);
					}
					break;
				case Part.Fountain:
				{
					List<Vector2> basin = BuildingOps.Superellipse(3.2f, 3.2f, 2, 24), rim = BuildingOps.Inset(basin, 0.35f);
					w.Walls(basin, 0, 0.6f, StoneGrey, TowerParts.Plain);
					w.Ring(basin, rim, 0.6f, true, StoneGrey, TowerParts.Plain);
					w.Walls(rim, 0.4f, 0.6f, StoneGrey, TowerParts.Plain, false);
					w.Cap(rim, 0.42f, true, Water, TowerParts.Plain);
					w.Prism(BuildingOps.Superellipse(0.45f, 0.45f, 2, 10), 0, 1.6f, StoneGrey, TowerParts.Plain);
					List<Vector2> bowl = BuildingOps.Superellipse(1.2f, 1.2f, 2, 14), foot = BuildingOps.Superellipse(0.45f, 0.45f, 2, 14);
					w.Between(foot, 1.5f, bowl, 1.85f, StoneGrey, TowerParts.Plain);
					w.Walls(bowl, 1.85f, 1.95f, StoneGrey, TowerParts.Plain);
					w.Cap(bowl, 1.92f, true, Water, TowerParts.Plain);
					w.Prism(BuildingOps.Superellipse(0.1f, 0.1f, 2, 6), 1.9f, 2.7f, new Color(0.78f, 0.90f, 0.96f, 0f), TowerParts.Plain);
					break;
				}
				case Part.LampPost:
					w.Prism(BuildingOps.Superellipse(0.2f, 0.2f, 2, 8), 0, 0.3f, Iron, TowerParts.Plain);
					w.Prism(BuildingOps.Superellipse(0.08f, 0.08f, 2, 8), 0.3f, 3.6f, Iron, TowerParts.Plain);
					w.Prism(BuildingOps.Superellipse(0.24f, 0.24f, 2, 8), 3.6f, 4.05f, Lantern, TowerParts.Plain);
					w.Between(BuildingOps.Superellipse(0.3f, 0.3f, 2, 8), 4.05f, BuildingOps.Superellipse(0.05f, 0.05f, 2, 8), 4.3f, Iron, TowerParts.Plain);
					break;
				case Part.Dome:
				{
					// (a planted dome on a stucco drum's rim, rings drawn in towards its crown)
					List<Vector2> previous = BuildingOps.Superellipse(TowerParts.Radius + 0.3f, TowerParts.Radius + 0.3f, 2, 20);
					w.Walls(previous, 0, 0.4f, earth, TowerParts.Stucco);
					float y = 0.4f;
					for (int k = 1; k <= 5; k++)
					{
						float a = k * Mathf.PI / 2 / 5, r = (TowerParts.Radius + 0.3f) * Mathf.Cos(a);
						List<Vector2> ring = BuildingOps.Superellipse(Mathf.Max(r, 0.2f), Mathf.Max(r, 0.2f), 2, 20);
						float ny = 0.4f + 3.2f * Mathf.Sin(a);
						w.Between(previous, y, ring, ny, TowerParts.Moss, TowerParts.Planting);
						previous = ring;
						y = ny;
					}
					w.Cap(previous, y, true, TowerParts.Moss, TowerParts.Planting);
					break;
				}
				case Part.FinStorey:
					w.Prism(bay, 0, Pitch, earth, TowerParts.Stucco);
					Windows(w, 3, 3);
					break;
				case Part.FinEndStorey:
					w.Prism(end, 0, Pitch, earth, TowerParts.Stucco);
					for (int k = 0; k < 3; k++)
					{
						float a = (k - 1) * 0.9f;
						Vector2 on = new Vector2(EndReach * Mathf.Pow(Mathf.Cos(a), 2 / 2.6f), HalfDepth * Mathf.Sign(a) * Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 2 / 2.6f));
						Vector2 out1 = new Vector2(on.x / (EndReach * EndReach), on.y / (HalfDepth * HalfDepth)).normalized;
						Window(w, on, new Vector2(-out1.y, out1.x), out1);
					}
					break;
				case Part.Lintel:
					w.Prism(bay, Wall, Pitch, earth, TowerParts.Stucco);
					break;
				case Part.VaultRoof:
				{
					// (the turf over a half ellipse across the bay, the street's end a white tympanum holding a round window, the back's plain)
					const float Rise = 2.9f, Front = HalfDepth + 0.3f;
					int n = 10;
					List<Vector3> front = new List<Vector3> { new Vector3(0, 0, Front + 0.01f) }, back = new List<Vector3> { new Vector3(0, 0, -HalfDepth - 0.01f) };
					List<Vector3> glass = new List<Vector3> { new Vector3(0, 0.25f, Front + 0.03f) };
					for (int i = 0; i <= n; i++)
					{
						float a = Mathf.PI * i / n;
						Vector2 p = new Vector2(-HalfWidth * Mathf.Cos(a), Rise * Mathf.Sin(a));
						front.Add(new Vector3(p.x, p.y, Front + 0.01f));
						back.Add(new Vector3(p.x, p.y, -HalfDepth - 0.01f));
						glass.Add(new Vector3(p.x * 0.72f, 0.25f + (p.y) * 0.72f, Front + 0.03f));
						if (i < n)
						{
							float b = Mathf.PI * (i + 1) / n;
							Vector2 q = new Vector2(-HalfWidth * Mathf.Cos(b), Rise * Mathf.Sin(b));
							w.Between(new List<Vector2> { new(p.x, -HalfDepth - 0.05f), new(p.x, Front + 0.05f) }, p.y, new List<Vector2> { new(q.x, -HalfDepth - 0.05f), new(q.x, Front + 0.05f) }, q.y,
								TowerParts.Moss, TowerParts.Planting);
						}
					}
					w.Face(front, Vector3.forward, earth, TowerParts.Stucco);
					w.Face(back, Vector3.back, earth, TowerParts.Stucco);
					w.Face(glass, Vector3.forward, TowerParts.Glass, TowerParts.Plain);
					break;
				}
				case Part.Fin:
					w.Box(new Vector2(0, -HalfDepth - 0.35f), Vector2.right, Vector2.up, 2 * HalfDepth + 0.7f, 0.6f, 0, Pitch, 2 * HalfDepth + 0.7f, earth, TowerParts.Stucco);
					break;
				case Part.Trough:
					w.Box(new Vector2(0, HalfDepth), Vector2.right, Vector2.up, 0.45f, 4.4f, 0, 0.35f, 0.45f, earth, TowerParts.Stucco);
					for (float x = -1.9f; x <= 1.91f; x += 0.48f)
					{
						float s = 0.2f + 0.05f * Mathf.Sin(x * 7);
						w.Box(new Vector2(x, HalfDepth + 0.22f), Vector2.right, Vector2.up, 2 * s, 2 * s, 0.35f, 0.35f + 1.6f * s, s, TowerParts.Moss, TowerParts.Planting);
					}
					break;
				case Part.GlazedStorey:
					w.Prism(bay, 0, Pitch, earth, TowerParts.Stucco);
					foreach ((float z, Vector2 out1) in new[] { (HalfDepth, Vector2.up), (-HalfDepth, Vector2.down) })
					{
						for (int k = 0; k <= 4; k++)
						{
							w.Box(new Vector2(-HalfWidth + 2 * HalfWidth * k / 4, z), Vector2.right, out1, 0.1f, 0.18f, 0, Pitch, 0.1f, TowerParts.Timber, TowerParts.Plain);
						}
						for (int k = 0; k < 4; k++)
						{
							w.Box(new Vector2(-HalfWidth + 2 * HalfWidth * (k + 0.5f) / 4, z), Vector2.right, out1, 0.04f, 1.75f, 0.35f, 3.0f, 0.04f, TowerParts.Glass, TowerParts.Plain);
						}
					}
					break;
				case Part.EaveFront:
					foreach (float side in new[] { 1f, -1f })
					{
						List<Vector2> wall = new List<Vector2> { new(-HalfWidth, side * HalfDepth), new(HalfWidth, side * HalfDepth) };
						List<Vector2> edge = new List<Vector2> { new(-HalfWidth, side * (HalfDepth + EaveOut)), new(HalfWidth, side * (HalfDepth + EaveOut)) };
						w.Between(wall, Pitch + 0.15f, edge, Pitch - 0.45f, TowerParts.Moss, TowerParts.Planting);
						// (its underside timber, a hand's breadth under the planting, so from the street it reads as a deep eave)
						w.Between(wall, Pitch + 0.03f, edge, Pitch - 0.57f, TowerParts.Timber, TowerParts.Plain);
						w.Box(new Vector2(0, side * (HalfDepth + EaveOut)), Vector2.right, side * Vector2.up, 0.14f, 2 * HalfWidth, Pitch - 0.85f, Pitch - 0.4f, 0.07f, TowerParts.Timber, TowerParts.Plain);
					}
					break;
				case Part.EaveRing:
				{
					List<Vector2> edge = BuildingOps.Inset(bay, -EaveOut);
					w.Between(bay, Pitch + 0.15f, edge, Pitch - 0.45f, TowerParts.Moss, TowerParts.Planting);
					List<Vector2> under = new List<Vector2>(bay), underEdge = new List<Vector2>(edge);
					under.Reverse();
					underEdge.Reverse();
					w.Between(under, Pitch + 0.1f, underEdge, Pitch - 0.5f, TowerParts.Timber, TowerParts.Plain);
					break;
				}
				case Part.PitchRoof:
					foreach (float side in new[] { 1f, -1f })
					{
						List<Vector2> eave = new List<Vector2> { new(-HalfWidth, side * (HalfDepth + EaveOut)), new(HalfWidth, side * (HalfDepth + EaveOut)) };
						List<Vector2> ridge = new List<Vector2> { new(-HalfWidth, 0), new(HalfWidth, 0) };
						w.Between(eave, -0.3f, ridge, RoofRise, TowerParts.Moss, TowerParts.Planting);
						w.Face(new[] { new Vector3(side * HalfWidth, 0, -HalfDepth), new Vector3(side * HalfWidth, 0, HalfDepth), new Vector3(side * HalfWidth, RoofRise - 0.3f, 0) },
							Vector3.right * side, earth, TowerParts.Stucco);
					}
					break;
				case Part.HipRoof:
				{
					float x0 = -HalfWidth - EaveOut, x1 = HalfWidth + EaveOut, z0 = -HalfDepth - EaveOut, z1 = HalfDepth + EaveOut, rx = HalfWidth - HalfDepth;
					Vector3 a = new Vector3(x0, -0.3f, z0), b = new Vector3(x1, -0.3f, z0), c = new Vector3(x1, -0.3f, z1), d = new Vector3(x0, -0.3f, z1);
					Vector3 r0 = new Vector3(-rx, RoofRise, 0), r1 = new Vector3(rx, RoofRise, 0);
					w.Face(new[] { a, b, r1, r0 }, new Vector3(0, 1, -1), TowerParts.Moss, TowerParts.Planting);
					w.Face(new[] { c, d, r0, r1 }, new Vector3(0, 1, 1), TowerParts.Moss, TowerParts.Planting);
					w.Face(new[] { d, a, r0 }, new Vector3(-1, 1, 0), TowerParts.Moss, TowerParts.Planting);
					w.Face(new[] { b, c, r1 }, new Vector3(1, 1, 0), TowerParts.Moss, TowerParts.Planting);
					w.Face(new[] { d, c, b, a }, Vector3.down, TowerParts.Timber, TowerParts.Plain);
					break;
				}
				case Part.Column:
					w.Prism(BuildingOps.Superellipse(0.55f, 0.55f, 2.6f, 8), 0, 0.35f, earth, TowerParts.Stucco);
					w.Prism(BuildingOps.Superellipse(0.38f, 0.38f, 2, 10), 0.35f, 6.6f, earth, TowerParts.Stucco);
					w.Between(BuildingOps.Superellipse(0.38f, 0.38f, 2, 10), 6.6f, BuildingOps.Superellipse(0.6f, 0.6f, 2, 10), 7.0f, earth, TowerParts.Stucco);
					w.Prism(BuildingOps.Superellipse(0.6f, 0.6f, 2, 10), 7.0f, 7.2f, earth, TowerParts.Stucco);
					break;
			}
			return w.Finish();
		}

		/// An outline stood out by a ledge's reach: every point for an end's, or only a bay's front and back (its sides meet its neighbours)
		private static List<Vector2> Out(List<Vector2> outline, float by, bool all)
		{
			if (all)
			{
				return BuildingOps.Inset(outline, -by);
			}
			List<Vector2> rim = new List<Vector2>();
			foreach (Vector2 p in outline)
			{
				rim.Add(new Vector2(p.x, p.y + Mathf.Sign(p.y) * by));
			}
			return rim;
		}

		/// A soft rounded parapet round a planted, sunk top, with low shrubs in it: the parapet rising, its top curving in over a quarter
		/// round, down inside to the soil
		private static void Roof(TowerParts.Writer w, List<Vector2> outline, Color earth, bool all)
		{
			List<Vector2> mid = all ? BuildingOps.Inset(outline, 0.12f) : Out(outline, -0.12f, false), inner = all ? BuildingOps.Inset(outline, 0.32f) : Out(outline, -0.32f, false);
			w.Walls(outline, 0, 0.45f, earth, TowerParts.Stucco);
			w.Cap(outline, 0, false, earth, TowerParts.Stucco);
			w.Between(outline, 0.45f, mid, 0.66f, earth, TowerParts.Stucco);
			w.Between(mid, 0.66f, inner, 0.72f, earth, TowerParts.Stucco);
			w.Walls(inner, 0.5f, 0.72f, earth, TowerParts.Stucco, false);
			w.Cap(inner, 0.5f, true, TowerParts.Moss, TowerParts.Planting);
			Vector2 low = inner[0], high = inner[0];
			foreach (Vector2 p in inner)
			{
				low = Vector2.Min(low, p);
				high = Vector2.Max(high, p);
			}
			for (int k = 0; k < 5; k++)
			{
				Vector2 at = new Vector2(Mathf.Lerp(low.x + 0.6f, high.x - 0.6f, (k + 0.5f) / 5), Mathf.Lerp(low.y + 0.5f, high.y - 0.5f, k % 2 == 0 ? 0.3f : 0.7f));
				float s = 0.3f + 0.08f * (k % 3);
				w.Box(at, Vector2.right, Vector2.up, 2 * s, 2 * s, 0.5f, 0.5f + 1.6f * s, s, TowerParts.Moss, TowerParts.Planting);
			}
		}

		/// Windows along a bay's front and back, so many on each
		private static void Windows(TowerParts.Writer w, int front, int back)
		{
			foreach ((int count, float z, Vector2 out1) in new[] { (front, HalfDepth, Vector2.up), (back, -HalfDepth, Vector2.down) })
			{
				for (int k = 0; k < count; k++)
				{
					Window(w, new Vector2(-HalfWidth + 2 * HalfWidth * (k + 0.5f) / count, z), Vector2.right, out1);
				}
			}
		}

		/// One window on a wall at a point: its pane, a timber head and sill, as the tower parts' are
		private static void Window(TowerParts.Writer w, Vector2 middle, Vector2 along, Vector2 out1)
		{
			w.Box(middle, along, out1, 0.04f, 1.1f, 0.75f, 2.35f, 0.03f, TowerParts.Glass, TowerParts.Plain);
			w.Box(middle, along, out1, 0.07f, 1.22f, 2.35f, 2.47f, 0.06f, TowerParts.Timber, TowerParts.Plain);
			w.Box(middle, along, out1, 0.07f, 1.22f, 0.63f, 0.75f, 0.09f, TowerParts.Timber, TowerParts.Plain);
		}

		/// A box on a bay's front, centred at x, so wide and from y0 to y1, standing out from the wall by proud
		private static void Front(TowerParts.Writer w, float x, float across, float y0, float y1, Color colour, float proud = 0.05f, int slot = TowerParts.Plain) =>
			w.Box(new Vector2(x, HalfDepth), Vector2.right, Vector2.up, proud, across, y0, y1, proud, colour, slot);
	}

	/// One of the city's terraces' parts (TerraceParts), for the village kit's graphs (VillageKit)
	[GeoNode("Building/Terrace Part")]
	public class TerracePartNode : GeoNode
	{
		public override void Define()
		{
			Setting("Part", "BayStorey", System.Enum.GetNames(typeof(TerraceParts.Part)));
			InColor("Color", FloorsNode.White);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			TerraceParts.Part part = (TerraceParts.Part)System.Enum.Parse(typeof(TerraceParts.Part), ctx.Setting("Part"));
			ctx.Set("Mesh", new Geometry { Mesh = TerraceParts.Build(part, ctx.Color("Color")) });
		}
	}
}
