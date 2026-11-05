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

		/// A storey's height (m)
		private const float Storey = 3.4f;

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
			public readonly int Shell, Roof, Glazing, Entrance, Tower, Wall, Cut, Floor;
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
				Cut = VillageKit.Of($"Shell Cut {earth}");
				Floor = VillageKit.Of($"Floor {earth}");
				this.seed = seed;
				Into = into;
			}

			public float R(int salt) => FormKitB.Hash(seed, 1300 + salt);

			public void Add(int part, Vector3 at, float turn, Vector3 scale) => Into.Add(new TownPiece(part, at, turn, scale));
		}

		/// The glazing part at its size: how far its cob cheeks reach under the glass's foot and its planted header over it (m), how far
		/// out from the wall its glass runs at the foot, and how much wider than the glass its header is
		private const float CheekBelow = 0.91f, HeaderAbove = 3.26f, GlassRun = 1.79f, HeaderPast = 0.7f;

		/// The planted roof's soil, at its lowest, as a share of the shell's height: a glazing band's header stays under it
		private const float RoofFoot = 0.88f;

		private static Vector3 ShellScale(float w, float d, float h) => new Vector3(w / VillageKit.ShellWidth, h / VillageKit.ShellHeight, d / VillageKit.ShellDepth);

		/// A shell w by d and h high at x, z, standing on y, its planted roof on top; returns its top
		private static float ShellAt(Kit kit, float x, float y, float z, float w, float d, float h)
		{
			kit.Add(kit.Shell, new Vector3(x, y, z), 0, ShellScale(w, d, h));
			kit.Add(kit.Roof, new Vector3(x, y, z), 0, ShellScale(w, d, h));
			return y + h;
		}

		/// A tier another stands on at y + rise, partly inside it: the cut shell, its wall stopping where the floor slab under the next
		/// tier begins, so none of it is buried in the tier above. Returns the whole shell's height that the cut is a share of
		private static float CutAt(Kit kit, float x, float y, float z, float w, float d, float rise)
		{
			float h = (rise - VillageKit.FloorDepth) / VillageKit.CutShare;
			kit.Add(kit.Cut, new Vector3(x, y, z), 0, ShellScale(w, d, h));
			return h;
		}

		/// A floor slab w by d, its top at y: under a tier standing on another, its edge that tier's foot, so the joint is closed and
		/// an overhang has an underside
		private static void FloorAt(Kit kit, float x, float y, float z, float w, float d) =>
			kit.Add(kit.Floor, new Vector3(x, y, z), 0, new Vector3(w / VillageKit.ShellWidth, 1, d / VillageKit.ShellDepth));

		/// A shell's width and depth where its wall has leant in to at a share of its height
		private static Vector2 TopOf(float w, float d, float share) =>
			new Vector2(w - 2 * VillageKit.Inset(share) * w / VillageKit.ShellWidth, d - 2 * VillageKit.Inset(share) * d / VillageKit.ShellDepth);

		/// One band of glass on a shell's front (side 1) or back (side -1), between heights from and to over its foot: one pane, its
		/// cheeks and header inside that span so it never reaches a floor, a roof or the tier above, its top set into the wall and its
		/// foot run out along the wall's lean; as wide as the wall allows at its head, within lo and hi across it (to keep clear of a
		/// door). One pane a band, so panes never overlap one another. h is the shell's whole height, for its lean
		private static void Band(Kit kit, float x, float y, float z, float w, float d, float h, float from, float to, int side, float lo = float.NegativeInfinity,
			float hi = float.PositiveInfinity)
		{
			float s = Mathf.Min((to - from - 0.1f) / (CheekBelow + HeaderAbove), 1.25f);
			if (s < 0.45f)
			{
				return;
			}
			float sill = from + CheekBelow * s + 0.05f, head = sill + VillageKit.GlassHeight * s;
			float wallHead = d / 2 - VillageKit.Inset(head / h) * d / VillageKit.ShellDepth;
			float wallSill = d / 2 - VillageKit.Inset(sill / h) * d / VillageKit.ShellDepth;
			float run = Mathf.Max(wallSill - wallHead + 0.15f, 0.4f);
			// (the wall bulges, so a straight pane from its sill to its head would dip into it between them: set out by the bulge)
			float bulge = 0;
			for (int k = 1; k < 8; k++)
			{
				float at = Mathf.Lerp(sill, head, k / 8f);
				float wall = d / 2 - VillageKit.Inset(at / h) * d / VillageKit.ShellDepth;
				bulge = Mathf.Max(bulge, wall + 0.04f - Mathf.Lerp(wallHead - 0.05f + run, wallHead - 0.05f, k / 8f));
			}
			float reach = (w / 2 - VillageKit.Inset(head / h) * w / VillageKit.ShellWidth) * 0.75f;
			float left = Mathf.Max(lo, -reach), right = Mathf.Min(hi, reach);
			// (the header reaches 0.35 m past the glass each side at the part's size: the whole band, header and all, within the span)
			float glass = (right - left) / (1 + HeaderPast / VillageKit.GlassWidth);
			if (glass < 1.2f)
			{
				return;
			}
			kit.Add(kit.Glazing, new Vector3(x + (left + right) / 2, y + sill, z + side * (wallHead - 0.05f + bulge)), side > 0 ? 0 : 180,
				new Vector3(glass / VillageKit.GlassWidth, s, run / GlassRun));
		}

		/// A pebble stack: tiers of storeys, each a shell a little smaller than the one below but bulging out over its top. A tier with
		/// another on it stops a floor slab short of it, and the slab, its outline the upper tier's foot, closes the joint and the
		/// overhang (its planted roof would be buried, so only the top tier has one); a band of glass front and back on each tier, the
		/// door at the foot, a crown on top. Returns its top
		private static float Pebble(Kit kit, float x, float z, float w, float d, int[] tiers, float heat)
		{
			float y = 0, foot = d;
			const float door = -1.4f;
			for (int t = 0; t < tiers.Length && w > 3.5f && d > 2.5f; t++)
			{
				float rise = tiers[t] * Storey;
				bool last = t == tiers.Length - 1 || w * 0.88f <= 3.5f || d * 0.88f <= 2.5f;
				float wall = last ? rise : rise - VillageKit.FloorDepth;
				if (last)
				{
					ShellAt(kit, x, y, z, w, d, wall);
				}
				else
				{
					kit.Add(kit.Shell, new Vector3(x, y, z), 0, ShellScale(w, d, wall));
				}
				float to = last ? wall * RoofFoot - 0.05f : wall - 0.1f;
				Band(kit, x, y, z, w, d, wall, 0, to, 1, t == 0 ? door + 1.2f : float.NegativeInfinity);
				Band(kit, x, y, z, w, d, wall, 0, to, -1);
				y += rise;
				if (!last)
				{
					// (the next tier a pebble a little smaller, bulging out over the top of the one below, on its floor)
					w *= 0.88f;
					d *= 0.88f;
					FloorAt(kit, x, y, z, w, d);
				}
			}
			kit.Add(kit.Entrance, new Vector3(x + door, 0, z + foot / 2 - 0.25f), 0, Vector3.one);
			kit.Add(kit.Tower, new Vector3(x, y - 0.6f, z), 0, new Vector3(1.4f, 0.8f + heat * 0.3f, 1.4f));
			if (kit.R(2) < 0.6f)
			{
				kit.Add(kit.Pergola, new Vector3(x + 2.2f, 0, z + 1.5f), 0, Vector3.one);
			}
			return y + VillageKit.TowerHeight * 0.8f;
		}

		/// A sky tower: three-storey tiers to the height asked, each standing on the one below 0.6 of the way up it and bulging out over
		/// it, the whole tapering by a quarter. A tier with another on it is the cut shell, stopping at the floor slab under the next, so
		/// none of it is buried; the slab, at least the next tier's foot and wider than the cut top, closes the joint and the overhang.
		/// A band of glass on each tier front and back; every fifth tier's slab a wider planted platform; the top tier's planted roof and
		/// a crown above it, and a garden at its foot
		private static float Sky(Kit kit, float width, float depth, float height, float heat)
		{
			float w = Mathf.Min(width - 2, 24), d = Mathf.Min(depth - 2, 22);
			float h = 3 * Storey, step = 0.6f * h;
			int tiers = Mathf.Max(4, Mathf.RoundToInt((height - h) / step) + 1);
			float y = 0, phase = kit.R(10) * 6;
			float Size(int t) => (1 - 0.25f * t / tiers) * (1 + 0.05f * Mathf.Sin(t * 1.3f + phase));
			for (int t = 0; t < tiers; t++)
			{
				float tw = w * Size(t), td = d * Size(t);
				if (t == tiers - 1)
				{
					ShellAt(kit, 0, y, 0, tw, td, h);
					Band(kit, 0, y, 0, tw, td, h, 0, h * RoofFoot - 0.05f, 1, t == 0 ? -0.8f : float.NegativeInfinity);
					Band(kit, 0, y, 0, tw, td, h, 0, h * RoofFoot - 0.05f, -1, float.NegativeInfinity, t == 0 ? 0.8f : float.PositiveInfinity);
					y += h;
					break;
				}
				float whole = CutAt(kit, 0, y, 0, tw, td, step);
				float to = step - VillageKit.FloorDepth - 0.1f;
				Band(kit, 0, y, 0, tw, td, whole, 0, to, 1, t == 0 ? -0.8f : float.NegativeInfinity);
				Band(kit, 0, y, 0, tw, td, whole, 0, to, -1, float.NegativeInfinity, t == 0 ? 0.8f : float.PositiveInfinity);
				// (the floor: the next tier's foot, never short of this one's cut top; a platform wider still, planted round its edge)
				Vector2 top = TopOf(tw, td, VillageKit.CutShare);
				float fw = Mathf.Max(w * Size(t + 1), top.x + 0.2f), fd = Mathf.Max(d * Size(t + 1), top.y + 0.2f);
				if (t % 5 == 4)
				{
					fw *= 1.25f;
					fd *= 1.25f;
					for (int k = 0; k < 10; k++)
					{
						float a = 2 * Mathf.PI * (k + 0.5f) / 10, c = Mathf.Cos(a), s = Mathf.Sin(a);
						Vector3 at = new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / 2.6f) * fw * 0.465f, y + step, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / 2.6f) * fd * 0.465f);
						kit.Add(kit.Lavender, at, 0, Vector3.one);
					}
				}
				FloorAt(kit, 0, y + step, 0, fw, fd);
				y += step;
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

		/// Three storeys stepping back from the street: a storey, a smaller one on its top at the back, a smaller again on that. Each
		/// lower tier's wall stops a floor slab short, the slab its top's outline, so the joint is closed; the strip of each slab before
		/// the next tier is a terrace with beds on it, and the top tier has the planted roof
		private static float Steps(Kit kit, float width, float depth, float heat)
		{
			float w = width - 1.5f, d = depth - 1.5f, z = 0, y = 0;
			kit.Add(kit.Entrance, new Vector3(-w * 0.3f, 0, d / 2 - 0.15f), 0, Vector3.one);
			for (int s = 0; s < 3; s++)
			{
				if (s == 2)
				{
					ShellAt(kit, 0, y, z, w, d, Storey);
					Band(kit, 0, y, z, w, d, Storey, 0, Storey * RoofFoot - 0.05f, 1);
					if (kit.R(3) < 0.5f + heat)
					{
						kit.Add(kit.Solar, new Vector3(0, y + Storey - 0.2f, z - d * 0.1f), 0, Vector3.one);
					}
					return y + Storey;
				}
				float wall = Storey - VillageKit.FloorDepth;
				kit.Add(kit.Shell, new Vector3(0, y, z), 0, ShellScale(w, d, wall));
				Band(kit, 0, y, z, w, d, wall, 0, wall - 0.1f, 1, s == 0 ? -w * 0.3f + 1.6f : float.NegativeInfinity);
				Vector2 top = TopOf(w, d, 1);
				FloorAt(kit, 0, y + Storey, z, top.x, top.y);
				// (the next tier at the back of the floor, a little in from its edge; the strip before it a terrace)
				float nw = top.x * 0.9f, nd = top.y * 0.6f, nz = z - top.y / 2 + nd / 2 + 0.35f;
				float terrace = z + top.y / 2 - (nz + nd / 2);
				if (terrace > 1.4f)
				{
					foreach (float across in new[] { -0.22f, 0.22f })
					{
						kit.Add(kit.Bed, new Vector3(across * top.x, y + Storey, (z + top.y / 2 + nz + nd / 2) / 2), 0, Vector3.one);
					}
				}
				w = nw;
				d = nd;
				z = nz;
				y += Storey;
			}
			return y;
		}

		/// Three two-storey shells round a court open to the street, apart, so no wall runs into another: the back one across, the two
		/// sides along; beds and lavender in it, glass either side of the door
		private static float Court(Kit kit, float width, float depth, float heat)
		{
			float wing = Mathf.Min(7, width * 0.32f);
			float h = 2 * Storey;
			float backZ = -depth / 2 + wing / 2 + 0.6f;
			float back = ShellAt(kit, 0, 0, backZ, width - 1.2f, wing, h);
			Band(kit, 0, 0, backZ, width - 1.2f, wing, h, 0, h * RoofFoot - 0.05f, 1, float.NegativeInfinity, -1.3f);
			Band(kit, 0, 0, backZ, width - 1.2f, wing, h, 0, h * RoofFoot - 0.05f, 1, 1.3f);
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (width / 2 - wing / 2 - 0.6f);
				float d = depth - wing - 1.8f;
				// (a wing runs along the side: its shell turned a quarter so its long side runs with the plot's depth)
				Vector3 scale = ShellScale(d, wing, h);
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

		/// The high street's building: a tall glazed shop along the street, shade sails before it, and homes three storeys high behind,
		/// the two shells meeting at their feet; the shop's glass one band, the homes' a band over the shop's roof and one at the back
		private static float Market(Kit kit, float width, float depth, float heat)
		{
			float w = width - 1;
			float shopD = depth * 0.45f, homeD = depth * 0.5f, shopH = 1.3f * Storey;
			float shopZ = depth / 2 - shopD / 2 - 0.4f, homeZ = -depth / 2 + homeD / 2 + 0.4f;
			ShellAt(kit, 0, 0, shopZ, w, shopD, shopH);
			Band(kit, 0, 0, shopZ, w, shopD, shopH, 0, shopH * RoofFoot - 0.05f, 1, float.NegativeInfinity, w / 2 - 2.8f);
			float top = ShellAt(kit, 0, 0, homeZ, w * 0.85f, homeD, 3 * Storey);
			Band(kit, 0, 0, homeZ, w * 0.85f, homeD, 3 * Storey, shopH + 0.4f, 3 * Storey * RoofFoot - 0.05f, 1);
			Band(kit, 0, 0, homeZ, w * 0.85f, homeD, 3 * Storey, 0, 3 * Storey * RoofFoot - 0.05f, -1);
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

		/// Two homes in one two-storey shell, as one building rather than two shells run into each other: a door each by the middle,
		/// a band of glass each beyond it, a raised bed before each
		private static float Pair(Kit kit, float width, float depth, float heat)
		{
			float w = width - 1.5f, d = Mathf.Min(depth - 3, 8);
			float z = (d - depth) / 2 + 0.8f, h = 2 * Storey;
			float top = ShellAt(kit, 0, 0, z, w, d, h);
			foreach (int side in new[] { -1, 1 })
			{
				kit.Add(kit.Entrance, new Vector3(side * 1.3f, 0, z + d / 2 - 0.1f), 0, Vector3.one);
				Band(kit, 0, 0, z, w, d, h, 0, h * RoofFoot - 0.05f, 1, side > 0 ? 2.4f : float.NegativeInfinity, side > 0 ? float.PositiveInfinity : -2.4f);
				kit.Add(kit.Bed, new Vector3(side * w * 0.3f, 0, depth / 2 - 1.2f), 0, Vector3.one);
			}
			if (kit.R(6) < 0.5f + heat)
			{
				kit.Add(kit.Solar, new Vector3(0, top - 0.2f, z), 0, Vector3.one);
			}
			return top;
		}
	}
}
