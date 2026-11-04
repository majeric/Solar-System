using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// A town's and a city's buildings beyond the village house (Majeric, 2026-11-04: "I want to know if you have enough building for
	/// each", then "Build the settlements"), put together from the village kit (VillageKit), the earth house Majeric chose for the
	/// villages, so a province's towns and cities are its villages grown up, in its own earth, drawn in the same batches. The earth
	/// house's shell is a battered wall whose top is set in from its foot and capped with a planted roof, so shells stacked one on
	/// another step in, and every step is a planted terrace: the pebble-stack and terraced forms of Majeric's city pictures (26, 14,
	/// 35's round stacked tower) in white lime where the province builds in lime. Front on +z inside Width by Depth, standing on y = 0,
	/// as VillageComposer's houses do. Returns the height, for the collider
	public static class CityComposer
	{
		/// The forms, in the order a feature numbers them (CellFeature.size.y less two, VillageBuilding)
		public enum Form
		{
			/// A centre tower: four two-storey shells stacked, each a little smaller and bulging over the one below, glass on every storey,
			/// a crown on top
			PebbleTower,

			/// A centre pair: two pebble stacks side by side, one taller
			TwinPebble,

			/// Mid-rise: three shells stepping up from the street, one storey, two, three, each roof a planted terrace
			TerraceSteps,

			/// Mid-rise: three two-storey shells round a planted court open to the street
			CourtHouse,

			/// The high street: a tall glazed shop along the street under shade sails, homes rising behind it
			MarketRow,

			/// A suburban pair: two two-storey shells joined side by side
			TownHouse,

			/// A city's centre tower, 120 to 200 m: three-storey shells stacked, each bulging a little over the planted top of the one below
			/// and the whole tapering, a band of glass on every storey, a wider planted platform every fourth tier, a crown on top
			/// (Majeric's city pictures 01, 06 and 35: round planted towers in parkland)
			SkyTower,

			/// The frayed edge's allotment: rows of raised beds, a water barrel and a pergola
			Allotment,
		}

		/// A storey's height (m), and the share of a shell's top its foot inset leaves: the village kit's shell is 8 by 6 at its foot
		/// and its roof 5 by 3 at its top
		private const float Storey = 3.4f, TopWidth = 5f / 8, TopDepth = 0.5f;

		/// What a form is called in the hierarchy
		public static string Name(Form form) => form switch
		{
			Form.PebbleTower => "Pebble Tower",
			Form.TwinPebble => "Twin Pebble Towers",
			Form.TerraceSteps => "Terrace Steps",
			Form.CourtHouse => "Court House",
			Form.MarketRow => "Market Row",
			Form.SkyTower => "Sky Tower",
			Form.Allotment => "Allotment",
			_ => "Town House",
		};

		/// The least footprint a form needs (m, width and depth), so a plot too small takes a smaller form or the village house
		public static Vector2 Least(Form form) => form switch
		{
			Form.PebbleTower => new Vector2(11, 11),
			Form.TwinPebble => new Vector2(18, 11),
			Form.TerraceSteps => new Vector2(11, 12),
			Form.CourtHouse => new Vector2(15, 14),
			Form.MarketRow => new Vector2(12, 11),
			Form.SkyTower => new Vector2(24, 22),
			Form.Allotment => new Vector2(10, 8),
			_ => new Vector2(12, 9),
		};

		/// Height is a sky tower's (m); the other forms take theirs from their storeys
		public static float Compose(string province, Form form, float width, float depth, int seed, float warmth, float wetness, List<TownPiece> into, float height = 0)
		{
			VillageStyle style = VillageStyle.Of(province);
			string earth = style.Earth;
			Kit kit = new Kit(earth, seed, into);
			float heat = Mathf.Clamp01(warmth) - 0.5f;
			switch (form)
			{
				case Form.PebbleTower:
					return Pebble(kit, 0, 0, Mathf.Min(width - 1.5f, 18), Mathf.Min(depth - 1.5f, 16), new[] { 2, 2, 2, 2 }, heat);
				case Form.TwinPebble:
				{
					float half = (width - 2) / 2;
					float a = Pebble(kit, -half / 2 - 0.2f, 0, Mathf.Min(half, 14), Mathf.Min(depth - 1.5f, 13), new[] { 2, 2, 2, 2 }, heat);
					float b = Pebble(kit, half / 2 + 0.2f, -1, Mathf.Min(half, 12), Mathf.Min(depth - 2.5f, 11), new[] { 2, 2, 2 }, heat);
					return Mathf.Max(a, b);
				}
				case Form.TerraceSteps:
					return Steps(kit, width, depth, heat);
				case Form.CourtHouse:
					return Court(kit, width, depth, heat);
				case Form.MarketRow:
					return Market(kit, width, depth, heat);
				case Form.SkyTower:
					return Sky(kit, width, depth, Mathf.Max(height, 60), heat);
				case Form.Allotment:
					return Plots(kit, width, depth);
				default:
					return Pair(kit, width, depth, heat);
			}
		}

		/// The kit's parts in the province's earth, the seed's numbers, and where the pieces go
		private sealed class Kit
		{
			public readonly int Shell, Roof, Glazing, Entrance, Tower, Wall;
			public readonly int Pergola = VillageKit.Of("Pergola"), Sail = VillageKit.Of("Shade Sail"), Bed = VillageKit.Of("Raised Bed"), Barrel = VillageKit.Of("Water Barrel");
			public readonly int Solar = VillageKit.Of("Solar Panel"), Lavender = VillageKit.Of("Lavender"), Plinth = VillageKit.Of("Stone Plinth");
			public readonly List<TownPiece> Into;
			private readonly int seed;

			public Kit(string earth, int seed, List<TownPiece> into)
			{
				Shell = VillageKit.Of($"Shell {earth}");
				Roof = VillageKit.Of($"Roof {earth}");
				Glazing = VillageKit.Of($"Glazing {earth}");
				Entrance = VillageKit.Of($"Entrance {earth}");
				Tower = VillageKit.Of($"Tower {earth}");
				Wall = VillageKit.Of($"Garden Wall {earth}");
				this.seed = seed;
				Into = into;
			}

			public float R(int salt) => FormKitB.Hash(seed, 1300 + salt);

			public void Add(int part, Vector3 at, float turn, Vector3 scale) => Into.Add(new TownPiece(part, at, turn, scale));
		}

		/// A shell w by d and h high at x, z, standing on y, its planted roof on top; returns its top
		private static float ShellAt(Kit kit, float x, float y, float z, float w, float d, float h)
		{
			Vector3 scale = new Vector3(w / VillageKit.ShellWidth, h / VillageKit.ShellHeight, d / VillageKit.ShellDepth);
			kit.Add(kit.Shell, new Vector3(x, y, z), 0, scale);
			kit.Add(kit.Roof, new Vector3(x, y, z), 0, scale);
			return y + h;
		}

		/// The glass on a shell's front (and back), a pane per storey, set into the wall where it has leant in to by that storey; bays
		/// is how many panes across
		private static void Glass(Kit kit, float x, float y, float z, float w, float d, int storeys, int bays, bool back, float widest = 2.4f, int rows = int.MaxValue)
		{
			float paneW = Mathf.Min(widest, w * 0.8f / Mathf.Max(1, bays));
			float paneH = Storey * 0.72f;
			float h = storeys * Storey;
			for (int s = 0; s < Mathf.Min(storeys, rows); s++)
			{
				float y0 = s * Storey;
				// (the wall's front at this storey's sill and the pane's width there)
				float lean = (1 - TopDepth) * d / 2 * ((y0 + 0.4f) / h);
				float across = w * (1 - (1 - TopWidth) * ((y0 + paneH) / h)) * 0.75f;
				int fit = Mathf.Clamp(Mathf.FloorToInt(across / paneW), 1, bays);
				for (int k = 0; k < fit; k++)
				{
					float gx = x + (k - (fit - 1) / 2f) * paneW * 1.1f;
					foreach (int side in back ? new[] { 1, -1 } : new[] { 1 })
					{
						float gz = z + side * (d / 2 - lean - 0.35f);
						kit.Add(kit.Glazing, new Vector3(gx, y + y0 + 0.1f, gz), side > 0 ? 0 : 180, new Vector3(paneW / VillageKit.GlassWidth, paneH / VillageKit.GlassHeight, paneH / VillageKit.GlassHeight));
					}
				}
			}
		}

		/// A pebble stack: tiers of storeys, each a shell a little smaller than the one below, standing on its planted top;
		/// glass on every storey front and back, the door at the foot, a crown on top. Returns its top
		private static float Pebble(Kit kit, float x, float z, float w, float d, int[] tiers, float heat)
		{
			float y = 0, foot = d;
			for (int t = 0; t < tiers.Length && w > 3.5f && d > 2.5f; t++)
			{
				float h = tiers[t] * Storey;
				ShellAt(kit, x, y, z, w, d, h);
				Glass(kit, x, y, z, w, d, tiers[t], Mathf.Max(1, Mathf.RoundToInt(w / 4)), true);
				y += h;
				// (the next tier a pebble a little smaller, bulging out over the planted top of the one below)
				w *= 0.88f;
				d *= 0.88f;
			}
			kit.Add(kit.Entrance, new Vector3(x - 1.4f, 0, z + foot / 2 - 0.25f), 0, Vector3.one);
			kit.Add(kit.Tower, new Vector3(x, y - 0.6f, z), 0, new Vector3(1.4f, 0.8f + heat * 0.3f, 1.4f));
			if (kit.R(2) < 0.6f)
			{
				kit.Add(kit.Pergola, new Vector3(x + 2.2f, 0, z + 1.5f), 0, Vector3.one);
			}
			return y + VillageKit.TowerHeight * 0.8f;
		}

		/// A sky tower: three-storey shells to the height asked, each standing on the one below 0.6 of the way up it, so the lower one's
		/// leaning top is hidden in the next one's foot and every tier shows as a pebble bulging out over the one beneath (a shell stood
		/// on a shell's top made a pagoda of cones); the whole tapering by a quarter. A band of glass on each tier's two showing storeys,
		/// front and back, one wide pane each, so a tier is a few pieces; every fifth tier a wider planted platform, the top tier's planted
		/// roof and a crown above it, and a garden at its foot
		private static float Sky(Kit kit, float width, float depth, float height, float heat)
		{
			float w = Mathf.Min(width - 2, 24), d = Mathf.Min(depth - 2, 22);
			float h = 3 * Storey, step = 0.6f * h;
			int tiers = Mathf.Max(4, Mathf.RoundToInt((height - h) / step) + 1);
			float y = 0, phase = kit.R(10) * 6;
			for (int t = 0; t < tiers; t++)
			{
				float size = (1 - 0.25f * t / tiers) * (1 + 0.05f * Mathf.Sin(t * 1.3f + phase));
				float tw = w * size, td = d * size;
				Vector3 scale = new Vector3(tw / VillageKit.ShellWidth, h / VillageKit.ShellHeight, td / VillageKit.ShellDepth);
				kit.Add(kit.Shell, new Vector3(0, y, 0), 0, scale);
				Glass(kit, 0, y, 0, tw, td, 3, 1, true, tw * 0.55f, t == tiers - 1 ? 3 : 2);
				if (t == tiers - 1)
				{
					kit.Add(kit.Roof, new Vector3(0, y, 0), 0, scale);
					y += h;
				}
				else
				{
					if (t % 5 == 4)
					{
						// (the roof cap is five by three of the shell's eight by six: grown past the tier's foot, thin, at the step)
						const float thin = 0.35f;
						kit.Add(kit.Roof, new Vector3(0, y + step - VillageKit.ShellHeight * thin, 0), 0, new Vector3(tw * 1.25f / 5, thin, td * 1.25f / 3));
					}
					y += step;
				}
			}
			kit.Add(kit.Tower, new Vector3(0, y - 0.6f, 0), 0, new Vector3(2.6f, 1.4f + heat * 0.4f, 2.6f));
			kit.Add(kit.Entrance, new Vector3(-2, 0, d / 2 - 0.25f), 0, Vector3.one);
			kit.Add(kit.Entrance, new Vector3(2, 0, -d / 2 + 0.25f), 180, Vector3.one);
			foreach (int side in new[] { -1, 1 })
			{
				kit.Add(kit.Pergola, new Vector3(side * (w / 2 + 1.5f), 0, d * 0.2f), 90, Vector3.one);
				kit.Add(kit.Lavender, new Vector3(side * (w / 2 + 1), 0, -d * 0.25f), 0, Vector3.one);
			}
			return y + VillageKit.TowerHeight * 1.4f;
		}

		/// An allotment: rows of raised beds across the plot with paths between, a water barrel at the front and a pergola to sit under
		private static float Plots(Kit kit, float width, float depth)
		{
			int across = Mathf.Clamp(Mathf.FloorToInt((width - 2) / 2.6f), 1, 5), rows = Mathf.Clamp(Mathf.FloorToInt((depth - 3) / 3.2f), 1, 4);
			for (int i = 0; i < across; i++)
			{
				for (int j = 0; j < rows; j++)
				{
					kit.Add(kit.Bed, new Vector3((i - (across - 1) / 2f) * 2.6f, 0, depth / 2 - 3 - j * 3.2f), 0, Vector3.one);
				}
			}
			kit.Add(kit.Barrel, new Vector3(-width / 2 + 1.2f, 0, depth / 2 - 0.8f), 0, Vector3.one);
			kit.Add(kit.Pergola, new Vector3(width / 2 - 1.8f, 0, -depth / 2 + 1.8f), 0, Vector3.one);
			return 2.5f;
		}

		/// Three shells stepping up from the street, one storey, two, three, each one's planted roof the terrace before the next
		private static float Steps(Kit kit, float width, float depth, float heat)
		{
			float w = width - 1.5f, step = (depth - 1.5f) / 3;
			float top = 0;
			for (int s = 0; s < 3; s++)
			{
				int storeys = s + 1;
				float z = depth / 2 - 0.75f - step * (s + 0.5f);
				float d = step * 1.5f;
				top = ShellAt(kit, 0, 0, z, w - s * 0.8f, d, storeys * Storey);
				Glass(kit, 0, 0, z, w - s * 0.8f, d, storeys, Mathf.Max(1, Mathf.RoundToInt(w / 4)), false);
			}
			kit.Add(kit.Entrance, new Vector3(-w * 0.3f, 0, depth / 2 - 0.9f), 0, Vector3.one);
			if (kit.R(3) < 0.5f + heat)
			{
				kit.Add(kit.Solar, new Vector3(w * 0.2f, top - 0.2f, -depth / 2 + step), 0, Vector3.one);
			}
			return top;
		}

		/// Three two-storey shells round a court open to the street: the back one across, the two sides along, beds and lavender in it
		private static float Court(Kit kit, float width, float depth, float heat)
		{
			float wing = Mathf.Min(7, width * 0.32f);
			float h = 2 * Storey;
			float back = ShellAt(kit, 0, 0, -depth / 2 + wing / 2 + 0.6f, width - 1.2f, wing, h);
			Glass(kit, 0, 0, -depth / 2 + wing / 2 + 0.6f, width - 1.2f, wing, 2, Mathf.Max(1, Mathf.RoundToInt(width / 4)), false);
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (width / 2 - wing / 2 - 0.6f);
				float d = depth - wing - 1.8f;
				// (a wing runs along the side: its shell turned a quarter so its long side runs with the plot's depth)
				Vector3 scale = new Vector3(d / VillageKit.ShellWidth, h / VillageKit.ShellHeight, wing / VillageKit.ShellDepth);
				kit.Add(kit.Shell, new Vector3(x, 0, depth / 2 - d / 2 - 0.6f), 90, scale);
				kit.Add(kit.Roof, new Vector3(x, 0, depth / 2 - d / 2 - 0.6f), 90, scale);
			}
			for (int k = 0; k < 3; k++)
			{
				kit.Add(kit.Bed, new Vector3((k - 1) * 2.4f, 0, depth * 0.05f), 0, Vector3.one);
			}
			kit.Add(kit.Entrance, new Vector3(0, 0, -depth / 2 + wing + 0.4f), 0, Vector3.one);
			if (kit.R(4) < 0.5f - heat)
			{
				kit.Add(kit.Barrel, new Vector3(1.6f, 0, -depth / 2 + wing + 0.6f), 0, Vector3.one);
			}
			return back;
		}

		/// The high street's building: a tall glazed shop along the street, shade sails before it, and homes three storeys high behind
		private static float Market(Kit kit, float width, float depth, float heat)
		{
			float w = width - 1;
			float shopD = depth * 0.45f, homeD = depth * 0.5f;
			float shopZ = depth / 2 - shopD / 2 - 0.4f, homeZ = -depth / 2 + homeD / 2 + 0.4f;
			ShellAt(kit, 0, 0, shopZ, w, shopD, 1.3f * Storey);
			int bays = Mathf.Max(2, Mathf.RoundToInt(w / 3));
			float paneW = Mathf.Min(2.6f, w * 0.85f / bays);
			for (int k = 0; k < bays; k++)
			{
				kit.Add(kit.Glazing, new Vector3((k - (bays - 1) / 2f) * paneW * 1.05f, 0.1f, shopZ + shopD / 2 - 0.45f), 0,
					new Vector3(paneW / VillageKit.GlassWidth, 3.6f / VillageKit.GlassHeight, 3.6f / VillageKit.GlassHeight));
			}
			float top = ShellAt(kit, 0, 0, homeZ, w * 0.85f, homeD, 3 * Storey);
			Glass(kit, 0, 0, homeZ, w * 0.85f, homeD, 3, Mathf.Max(1, Mathf.RoundToInt(w / 4)), true);
			// (the sails over the pavement, one a bay or two)
			for (float x = -w / 2 + 2.4f; x <= w / 2 - 2.4f; x += 4.8f)
			{
				kit.Add(kit.Sail, new Vector3(x, 0, depth / 2 - 0.2f), 0, Vector3.one);
			}
			kit.Add(kit.Entrance, new Vector3(w / 2 - 1.6f, 0, shopZ + shopD / 2 - 0.2f), 0, Vector3.one);
			if (kit.R(5) < 0.6f + heat)
			{
				kit.Add(kit.Solar, new Vector3(0, top - 0.2f, homeZ), 0, Vector3.one);
			}
			return top;
		}

		/// Two two-storey shells side by side, joined, each its own door, glass and a raised bed before it
		private static float Pair(Kit kit, float width, float depth, float heat)
		{
			float w = (width - 1.5f) / 2, d = Mathf.Min(depth - 3, 8);
			float z = (d - depth) / 2 + 0.8f;
			float top = 0;
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (w / 2 - 0.3f);
				top = ShellAt(kit, x, 0, z, w + 0.6f, d, 2 * Storey);
				Glass(kit, x + side * w * 0.12f, 0, z, w * 0.6f, d, 2, 1, false);
				kit.Add(kit.Entrance, new Vector3(x - side * w * 0.25f, 0, z + d / 2 - 0.1f), 0, Vector3.one);
				kit.Add(kit.Bed, new Vector3(x, 0, depth / 2 - 1.2f), 0, Vector3.one);
			}
			if (kit.R(6) < 0.5f + heat)
			{
				kit.Add(kit.Solar, new Vector3(0, top - 0.2f, z), 0, Vector3.one);
			}
			return top;
		}
	}
}
