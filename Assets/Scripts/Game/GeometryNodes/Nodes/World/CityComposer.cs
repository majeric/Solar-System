using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// A town's and a city's buildings beyond the village house (Majeric, 2026-11-04: "I want to know if you have enough building for
	/// each", then "Build the settlements"), put together from the village kit (VillageKit), the earth house Majeric chose for the
	/// villages, so a province's towns and cities are its villages grown up, in its own earth, drawn in the same batches. The earth
	/// house's shell for the low buildings; the tall ones and the mid-rises from the tower parts (TowerParts), storeys and the bands over
	/// them, built one of three ways (Tall) so each reads as one body rising, not houses stacked (Majeric, 2026-11-05). Front on +z inside Width by Depth, standing on y = 0,
	/// as VillageComposer's houses do. Returns the height, for the collider
	public static class CityComposer
	{
		/// The forms, in the order a feature numbers them (CellFeature.size.y less two, VillageBuilding)
		public enum Form
		{
			/// A quarter's tower: nine storeys, built one of the three ways (Tall)
			PebbleTower,

			/// A pair of quarter towers side by side, nine storeys and seven
			TwinPebble,

			/// Mid-rise: four storeys, a curved block with its top set back, a block stepping back behind terraces, or a round one with a
			/// planted platform
			TerraceSteps,

			/// Mid-rise: three two-storey shells round a planted court open to the street
			CourtHouse,

			/// The high street: a tall glazed shop along the street under shade sails, homes rising behind it
			MarketRow,

			/// A suburban pair: two homes in one two-storey shell
			TownHouse,

			/// A city's centre tower, 120 to 200 m, built one of the three ways (Tall) (Majeric's city pictures 01, 06 and 35: planted towers
			/// in parkland)
			SkyTower,

			/// The frayed edge's allotment: rows of raised beds, a water barrel and a pergola
			Allotment,

			/// A bay of a row in the smooth terrace (Majeric, 2026-11-06, concept A): a shop's glazed front under an awning and a sign
			TerraceShop,

			/// The same, a workshop's wide doors in a stone frame
			TerraceWorkshop,

			/// The same, a home's door set back, planters, curved balconies
			TerraceHome,

			/// The civic square's hall: a round body under a planted dome, a portico of columns facing the square
			CivicHall,

			/// A square's furnishing: a fountain at its heart (a large square's), lamp posts round its edge, planters
			Plaza,
		}

		/// A terrace bay's storeys and how it stands, packed into a feature's one spare number (its scale): storeys, and ten times the
		/// flags
		public const int FreeLeft = 1, FreeRight = 2, Balconies = 4, Sage = 8;

		public static float TerraceCode(int storeys, int flags) => storeys + 10 * flags;

		/// A square's furnishing with its fountain (the scale of a Plaza feature; 0 without)
		public const float WithFountain = 1;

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
			Form.TerraceShop => "Shop",
			Form.TerraceWorkshop => "Workshop",
			Form.TerraceHome => "Terrace Home",
			Form.CivicHall => "Civic Hall",
			Form.Plaza => "Square",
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
			Form.TerraceShop => new Vector2(8, 10),
			Form.TerraceWorkshop => new Vector2(9, 10),
			Form.TerraceHome => new Vector2(7, 10),
			Form.CivicHall => new Vector2(22, 22),
			Form.Plaza => new Vector2(10, 10),
			_ => new Vector2(12, 9),
		};

		/// Height is a sky tower's (m); the other forms take theirs from their storeys
		public static float Compose(string province, Form form, float width, float depth, int seed, float warmth, float wetness, List<TownPiece> into, float height = 0)
		{
			VillageStyle style = VillageStyle.Of(province);
			string earth = style.Earth;
			Kit kit = new Kit(earth, seed, into);
			float heat = Mathf.Clamp01(warmth) - 0.5f;
			// (Appleforth's family: its layered eaves, Majeric's concept C of three, 2026-11-06)
			if (province == "Appleforth")
			{
				switch (form)
				{
					case Form.TerraceShop:
						return Layered(kit, kit.ShopFrontWhite, width, depth, height);
					case Form.TerraceWorkshop:
						return Layered(kit, kit.WorkshopFrontWhite, width, depth, height);
					case Form.TerraceHome:
						return Layered(kit, kit.HomeFrontWhite, width, depth, height);
					case Form.CivicHall:
						return EaveHall(kit, width, depth);
					case Form.SkyTower:
						return EaveTower(kit, Mathf.Min(width - 2, 22), Mathf.Min(depth - 2, 20), Mathf.Max(4, Mathf.RoundToInt(Mathf.Max(height, 60) / TowerParts.Pitch)));
				}
			}
			// (Carrowmoor's family: its turf vaults, Majeric's concept C of three, 2026-11-06)
			if (province == "Carrowmoor")
			{
				switch (form)
				{
					case Form.TerraceShop:
						return Vaulted(kit, kit.ShopFrontWhite, width, depth, height);
					case Form.TerraceWorkshop:
						return Vaulted(kit, kit.WorkshopFrontWhite, width, depth, height);
					case Form.TerraceHome:
						return Vaulted(kit, kit.HomeFrontWhite, width, depth, height);
					case Form.CivicHall:
						return VaultHall(kit, width, depth);
					case Form.SkyTower:
						return VaultTower(kit, Mathf.Min(width - 2, 24), Mathf.Min(depth - 2, 22), Mathf.Max(4, Mathf.RoundToInt(Mathf.Max(height, 60) / TowerParts.Pitch)));
				}
			}
			switch (form)
			{
				case Form.PebbleTower:
					return Tower(kit, 0, 0, Mathf.Min(width - 1.5f, 18), Mathf.Min(depth - 1.5f, 16), 9);
				case Form.TwinPebble:
				{
					float half = (width - 2) / 2;
					float a = Tower(kit, -half / 2 - 0.2f, 0, Mathf.Min(half, 14), Mathf.Min(depth - 1.5f, 13), 9);
					float b = Tower(kit, half / 2 + 0.2f, -1, Mathf.Min(half, 12), Mathf.Min(depth - 2.5f, 11), 7);
					return Mathf.Max(a, b);
				}
				case Form.TerraceSteps:
					return MidRise(kit, width, depth);
				case Form.CourtHouse:
					return Court(kit, width, depth, heat);
				case Form.MarketRow:
					return Market(kit, width, depth, heat);
				case Form.SkyTower:
					return Tower(kit, 0, 0, Mathf.Min(width - 2, 24), Mathf.Min(depth - 2, 22), Mathf.Max(4, Mathf.RoundToInt(Mathf.Max(height, 60) / TowerParts.Pitch)));
				case Form.Allotment:
					return Plots(kit, width, depth);
				case Form.TerraceShop:
					return Terrace(kit, kit.ShopFront, width, depth, height);
				case Form.TerraceWorkshop:
					return Terrace(kit, kit.WorkshopFront, width, depth, height);
				case Form.TerraceHome:
					return Terrace(kit, kit.HomeFront, width, depth, height);
				case Form.CivicHall:
					return Hall(kit, width, depth);
				case Form.Plaza:
					return Plaza(kit, width, depth, height >= WithFountain);
				default:
					return Pair(kit, width, depth, heat);
			}
		}

		/// The kit's parts in the province's earth, the seed's numbers, and where the pieces go
		private sealed class Kit
		{
			public readonly int Shell, Roof, Glazing, Entrance, Tower, Wall;
			public readonly int Storey, RoundStorey, Ledge, Terrace, RoundLedge, Tray, Platform, TowerRoof, RoundRoof;
			public readonly int Tree = VillageKit.Of("Small Tree");
			public readonly int Pergola = VillageKit.Of("Pergola"), Sail = VillageKit.Of("Shade Sail"), Bed = VillageKit.Of("Raised Bed"), Barrel = VillageKit.Of("Water Barrel");
			public readonly int Solar = VillageKit.Of("Solar Panel"), Lavender = VillageKit.Of("Lavender"), Plinth = VillageKit.Of("Stone Plinth"),
				Foundation = VillageKit.Of("Foundation");
			public readonly int BayStorey, BayBand, BayRoof, EndStorey, EndBand, EndRoof, ShopFront, WorkshopFront, HomeFront, Balcony, Dome, Column;

			/// Carrowmoor's turf vaults: white walls (in the lime earth) between stone fins and troughs in the province's own earth
			public readonly int FinStoreyWhite = VillageKit.Of("Fin Storey Lime"), FinEndWhite = VillageKit.Of("Fin End Storey Lime"), LintelWhite = VillageKit.Of("Lintel Lime"),
				VaultWhite = VillageKit.Of("Vault Roof Lime"), EndRoofWhite = VillageKit.Of("End Roof Lime"), ShopFrontWhite = VillageKit.Of("Shop Front Lime"),
				WorkshopFrontWhite = VillageKit.Of("Workshop Front Lime"), HomeFrontWhite = VillageKit.Of("Home Front Lime"), RoundStoreyWhite = VillageKit.Of("Round Storey Lime"),
				RoundLedgeWhite = VillageKit.Of("Round Ledge Lime"), DomeWhite = VillageKit.Of("Dome Lime");

			public readonly int Fin, Trough;

			/// Appleforth's layered eaves, white in the lime earth
			public readonly int GlazedWhite = VillageKit.Of("Glazed Storey Lime"), EaveFrontWhite = VillageKit.Of("Eave Front Lime"), EaveRingWhite = VillageKit.Of("Eave Ring Lime"),
				PitchRoofWhite = VillageKit.Of("Pitch Roof Lime"), HipRoofWhite = VillageKit.Of("Hip Roof Lime");
			public readonly int Awning = VillageKit.Of("Awning"), AwningSage = VillageKit.Of("Awning Sage"), Sign = VillageKit.Of("Shop Sign"), Fountain = VillageKit.Of("Fountain"),
				Lamp = VillageKit.Of("Lamp Post");
			public readonly List<TownPiece> Into;
			public readonly int Seed;

			public Kit(string earth, int seed, List<TownPiece> into)
			{
				Shell = VillageKit.Of($"Shell {earth}");
				Roof = VillageKit.Of($"Roof {earth}");
				Glazing = VillageKit.Of($"Glazing {earth}");
				Entrance = VillageKit.Of($"Entrance {earth}");
				Tower = VillageKit.Of($"Tower {earth}");
				Wall = VillageKit.Of($"Garden Wall {earth}");
				Storey = VillageKit.Of($"Storey {earth}");
				RoundStorey = VillageKit.Of($"Round Storey {earth}");
				Ledge = VillageKit.Of($"Ledge {earth}");
				Terrace = VillageKit.Of($"Terrace {earth}");
				RoundLedge = VillageKit.Of($"Round Ledge {earth}");
				Tray = VillageKit.Of($"Tray {earth}");
				Platform = VillageKit.Of($"Platform {earth}");
				TowerRoof = VillageKit.Of($"Tower Roof {earth}");
				RoundRoof = VillageKit.Of($"Round Roof {earth}");
				BayStorey = VillageKit.Of($"Bay Storey {earth}");
				BayBand = VillageKit.Of($"Bay Band {earth}");
				BayRoof = VillageKit.Of($"Bay Roof {earth}");
				EndStorey = VillageKit.Of($"End Storey {earth}");
				EndBand = VillageKit.Of($"End Band {earth}");
				EndRoof = VillageKit.Of($"End Roof {earth}");
				ShopFront = VillageKit.Of($"Shop Front {earth}");
				WorkshopFront = VillageKit.Of($"Workshop Front {earth}");
				HomeFront = VillageKit.Of($"Home Front {earth}");
				Balcony = VillageKit.Of($"Balcony {earth}");
				Dome = VillageKit.Of($"Dome {earth}");
				Column = VillageKit.Of($"Column {earth}");
				Fin = VillageKit.Of($"Fin {earth}");
				Trough = VillageKit.Of($"Trough {earth}");
				Seed = seed;
				Into = into;
			}

			public float R(int salt) => FormKitB.Hash(Seed, 1300 + salt);

			public void Add(int part, Vector3 at, float turn, Vector3 scale) => Into.Add(new TownPiece(part, at, turn, scale));
		}

		/// The glazing part at its size: how far its cob cheeks reach under the glass's foot and its planted header over it (m), how far
		/// out from the wall its glass runs at the foot, and how much wider than the glass its header is
		private const float CheekBelow = 0.91f, HeaderAbove = 3.26f, GlassRun = 1.79f, HeaderPast = 0.7f;

		/// The planted roof's soil, at its lowest, as a share of the shell's height: a glazing band's header stays under it
		private const float RoofFoot = 0.88f;

		private static Vector3 ShellScale(float w, float d, float h) => new Vector3(w / VillageKit.ShellWidth, h / VillageKit.ShellHeight, d / VillageKit.ShellDepth);

		/// A building's foundation under its footprint, w by d at x, z, sunk through the ground: the 3 m part (VillageKit.FoundationDepth)
		/// stretched down as far as the footprint needs on the steepest plot (GroundRule.FoundationDepth)
		private static void Foot(Kit kit, float x, float z, float w, float d) =>
			kit.Add(kit.Foundation, new Vector3(x, 0, z), 0, new Vector3(w / (2 * TerraceParts.HalfWidth), FootDepth(w, d) / VillageKit.FoundationDepth, d / (2 * TerraceParts.HalfDepth)));

		/// How far a building's foundation reaches below its point for a footprint w by d (m)
		public static float FootDepth(float w, float d) => GroundRule.FoundationDepth(w, d);

		/// A spread piece's own footing (an allotment's bed, a square's lamp): the foundation part, square, halfSize across its half at x, z,
		/// reaching down past the fall from the plot's point to it, so each piece meets its own ground and no terrace is cut for it
		private static void PieceFoot(Kit kit, float x, float z, float halfSize) =>
			kit.Add(kit.Foundation, new Vector3(x, 0, z), 0,
				new Vector3(halfSize / TerraceParts.HalfWidth, PieceFooting(new Vector2(x, z).magnitude, halfSize) / VillageKit.FoundationDepth, halfSize / TerraceParts.HalfDepth));

		/// How far the farthest allotment piece and the farthest square furnishing stand from the plot's point (m): an allotment's
		/// plot is at most about 22 m across, a square's lamps stand 1.6 m in from its edge
		public const float AllotmentReach = 11, PlazaReach = 12;

		/// Each spread piece's footing's half size (m), a little inside the piece so on level ground it hides under it: a raised bed is
		/// 0.7 round, a barrel about 0.4, a pergola 2.8 by 2, a lamp's foot 0.2, the fountain's basin 3.2
		private const float BedFoot = 0.6f, BarrelFoot = 0.35f, PergolaFoot = 1.2f, LampFoot = 0.18f, FountainFoot = 3;

		/// How far a spread piece's own footing reaches below its point when it stands reach from the plot's point and is halfSize across (m)
		public static float PieceFooting(float reach, float halfSize) => GroundRule.PieceDepth(reach, halfSize, GroundRule.GardenSlope);

		/// A shell w by d and h high at x, z, standing on y, its planted roof on top, on its stone plinth if on the ground; returns its top
		private static float ShellAt(Kit kit, float x, float y, float z, float w, float d, float h)
		{
			if (y <= 0)
			{
				kit.Add(kit.Plinth, new Vector3(x, 0, z), 0, new Vector3(w / VillageKit.ShellWidth, 1, d / VillageKit.ShellDepth));
			}
			kit.Add(kit.Shell, new Vector3(x, y, z), 0, ShellScale(w, d, h));
			kit.Add(kit.Roof, new Vector3(x, y, z), 0, ShellScale(w, d, h));
			return y + h;
		}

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

		/// The three ways a city's tall building is built (Majeric, 2026-11-05, choosing "A,B,C" from the concepts): floor bands round one
		/// tapering body, terraces turning round a round core, planted platforms on a round core. Each building's seed picks one, in turn
		/// (the towers in a cell have seeds one after another), so a city's towers aren't all one kind
		public enum Tall
		{
			Bands,
			Twist,
			Platforms,
		}

		public static Tall TallOf(int seed) => (Tall)(((seed % 3) + 3) % 3);

		/// A bay of the smooth terrace (concept A): its ground floor (a shop's, a workshop's or a home's), storeys over it each with its
		/// band, a soft rounded parapet round a planted roof; a rounded end at a free side, storey by storey; a shop's awning and sign, a
		/// workshop's sage awning and sign; a home's curved planted balconies. Flat at its sides, so neighbours meet in one terrace
		private static float Terrace(Kit kit, int ground, float width, float depth, float code)
		{
			Foot(kit, 0, 0, width, depth);
			int storeys = Mathf.Clamp(Mathf.RoundToInt(code) % 10, 2, 6), flags = Mathf.RoundToInt(code) / 10;
			Vector3 plan = new Vector3(width / (2 * TerraceParts.HalfWidth), 1, depth / (2 * TerraceParts.HalfDepth));
			Vector3 endPlan = new Vector3(0.8f, 1, plan.z);
			float y = 0, front = depth / 2;
			(int flag, float x, float turn)[] ends = { (FreeLeft, -width / 2, 180f), (FreeRight, width / 2, 0f) };
			for (int s = 0; s < storeys; s++)
			{
				kit.Add(s == 0 ? ground : kit.BayStorey, new Vector3(0, y, 0), 0, plan);
				kit.Add(kit.BayBand, new Vector3(0, y, 0), 0, plan);
				foreach ((int flag, float x, float turn) in ends)
				{
					if ((flags & flag) != 0)
					{
						kit.Add(kit.EndStorey, new Vector3(x, y, 0), turn, endPlan);
						kit.Add(kit.EndBand, new Vector3(x, y, 0), turn, endPlan);
					}
				}
				if (s > 0 && ground == kit.HomeFront && (flags & Balconies) != 0)
				{
					int count = Mathf.Max(1, Mathf.RoundToInt(width / 6));
					for (int k = 0; k < count; k++)
					{
						kit.Add(kit.Balcony, new Vector3(-width / 2 + width * (k + 0.5f) / count, y, front), 0, Vector3.one);
					}
				}
				y += TowerParts.Pitch;
			}
			kit.Add(kit.BayRoof, new Vector3(0, y, 0), 0, plan);
			foreach ((int flag, float x, float turn) in ends)
			{
				if ((flags & flag) != 0)
				{
					kit.Add(kit.EndRoof, new Vector3(x, y, 0), turn, endPlan);
				}
			}
			if (ground == kit.ShopFront || ground == kit.WorkshopFront)
			{
				float sail = ground == kit.ShopFront ? width * 0.8f : Mathf.Min(width * 0.7f, 6);
				kit.Add((flags & Sage) != 0 || ground == kit.WorkshopFront ? kit.AwningSage : kit.Awning, new Vector3(0, TowerParts.Wall - 0.05f, front), 0, new Vector3(sail / 3, 1, 1));
				kit.Add(kit.Sign, new Vector3(0, TowerParts.Wall + 0.6f, front + 0.25f), 0, Vector3.one);
			}
			return y + 0.75f;
		}

		/// A bay of Carrowmoor's turf vaults (concept C): its ground floor (a shop's, a workshop's or a home's) under a lintel, white
		/// storeys a whole pitch each, a turf barrel vault over it with a round window to the street, stone fins at its party walls rising
		/// past the vault, a rounded end at a free side under a planted roof; planted troughs under a home's windows. Storeys and flags as
		/// the smooth terrace's
		private static float Vaulted(Kit kit, int ground, float width, float depth, float code)
		{
			Foot(kit, 0, 0, width, depth);
			int storeys = Mathf.Clamp(Mathf.RoundToInt(code) % 10, 2, 6), flags = Mathf.RoundToInt(code) / 10;
			Vector3 plan = new Vector3(width / (2 * TerraceParts.HalfWidth), 1, depth / (2 * TerraceParts.HalfDepth));
			Vector3 endPlan = new Vector3(0.8f, 1, plan.z);
			(int flag, float x, float turn)[] ends = { (FreeLeft, -width / 2, 180f), (FreeRight, width / 2, 0f) };
			float y = 0, front = depth / 2;
			for (int s = 0; s < storeys; s++)
			{
				if (s == 0)
				{
					kit.Add(ground, Vector3.zero, 0, plan);
					kit.Add(kit.LintelWhite, Vector3.zero, 0, plan);
				}
				else
				{
					kit.Add(kit.FinStoreyWhite, new Vector3(0, y, 0), 0, plan);
					if (ground == kit.HomeFrontWhite)
					{
						kit.Add(kit.Trough, new Vector3(0, y + 0.55f, front - TerraceParts.HalfDepth), 0, new Vector3(width * 0.7f / 4.4f, 1, 1));
					}
				}
				foreach ((int flag, float x, float turn) in ends)
				{
					kit.Add((flags & flag) != 0 ? kit.FinEndWhite : kit.Fin, new Vector3(x, y, 0), turn, (flags & flag) != 0 ? endPlan : new Vector3(1, 1, plan.z));
				}
				y += TowerParts.Pitch;
			}
			kit.Add(kit.VaultWhite, new Vector3(0, y, 0), 0, plan);
			foreach ((int flag, float x, float turn) in ends)
			{
				kit.Add((flags & flag) != 0 ? kit.EndRoofWhite : kit.Fin, new Vector3(x, y, 0), turn, (flags & flag) != 0 ? endPlan : new Vector3(1, 1, plan.z));
			}
			if (ground == kit.ShopFrontWhite || ground == kit.WorkshopFrontWhite)
			{
				kit.Add(kit.Sign, new Vector3(0, TowerParts.Wall + 0.15f, front + 0.05f), 0, Vector3.one);
			}
			return y + 3;
		}

		/// A bay of Appleforth's layered eaves (concept C): its ground floor under a lintel, glazed storeys between timber posts, each a
		/// little set back from the one below under its own deep flared, planted eave, a pitched turf roof with deep eaves; a rounded end
		/// at a free side under a planted roof. Storeys and flags as the smooth terrace's
		private static float Layered(Kit kit, int ground, float width, float depth, float code)
		{
			Foot(kit, 0, 0, width, depth);
			int storeys = Mathf.Clamp(Mathf.RoundToInt(code) % 10, 2, 6), flags = Mathf.RoundToInt(code) / 10;
			(int flag, float x, float turn)[] ends = { (FreeLeft, -width / 2, 180f), (FreeRight, width / 2, 0f) };
			float y = 0, deep = depth;
			Vector3 plan = Vector3.one;
			float z = 0;
			for (int s = 0; s < storeys; s++)
			{
				deep = Mathf.Max(depth * 0.6f, depth - 0.7f * s);
				z = -(depth - deep) / 2;
				plan = new Vector3(width / (2 * TerraceParts.HalfWidth), 1, deep / (2 * TerraceParts.HalfDepth));
				if (s == 0)
				{
					kit.Add(ground, Vector3.zero, 0, plan);
					kit.Add(kit.LintelWhite, Vector3.zero, 0, plan);
				}
				else
				{
					kit.Add(kit.GlazedWhite, new Vector3(0, y, z), 0, plan);
				}
				if (s < storeys - 1)
				{
					kit.Add(kit.EaveFrontWhite, new Vector3(0, y, z), 0, plan);
				}
				foreach ((int flag, float x, float turn) in ends)
				{
					if ((flags & flag) != 0)
					{
						kit.Add(kit.FinEndWhite, new Vector3(x, y, z), turn, new Vector3(0.8f, 1, plan.z));
					}
				}
				y += TowerParts.Pitch;
			}
			kit.Add(kit.PitchRoofWhite, new Vector3(0, y, z), 0, plan);
			foreach ((int flag, float x, float turn) in ends)
			{
				if ((flags & flag) != 0)
				{
					kit.Add(kit.EndRoofWhite, new Vector3(x, y, z), turn, new Vector3(0.8f, 1, plan.z));
				}
			}
			if (ground == kit.ShopFrontWhite || ground == kit.WorkshopFrontWhite)
			{
				kit.Add(kit.Sign, new Vector3(0, TowerParts.Wall + 0.15f, depth / 2 + 0.05f), 0, Vector3.one);
			}
			return y + TerraceParts.RoofRise;
		}

		/// Appleforth's civic hall (concept C): three glazed tiers, each smaller than the one below under a deep flared eave all round, a
		/// hipped turf roof and a timber finial
		private static float EaveHall(Kit kit, float width, float depth)
		{
			Foot(kit, 0, 0, width * 0.85f, depth * 0.85f);
			float y = 0, w = width * 0.85f, d = depth * 0.85f;
			for (int k = 0; k < 3; k++)
			{
				Vector3 plan = new Vector3(w / (2 * TerraceParts.HalfWidth), 1, d / (2 * TerraceParts.HalfDepth));
				int count = k == 0 ? 2 : 1;
				for (int s = 0; s < count; s++)
				{
					kit.Add(kit.GlazedWhite, new Vector3(0, y, 0), 0, plan);
					y += TowerParts.Pitch;
				}
				kit.Add(k == 2 ? kit.HipRoofWhite : kit.EaveRingWhite, new Vector3(0, y - (k == 2 ? 0 : TowerParts.Pitch), 0), 0, plan);
				w *= 0.7f;
				d *= 0.7f;
			}
			kit.Add(kit.Column, new Vector3(0, y + 1.5f, 0), 0, new Vector3(0.4f, 0.6f, 0.4f));
			kit.Add(kit.Entrance, new Vector3(0, 0, depth * 0.85f / 2 - 0.1f), 0, Vector3.one * 1.3f);
			return y + 6;
		}

		/// Appleforth's tall buildings (concept C), three ways by the seed: a glazed shaft ringed by a deep eave every three storeys under a
		/// hipped roof; stepped garden terraces, trees on every step; a pagoda, an eave over every storey, narrowing as it rises
		private static float EaveTower(Kit kit, float w, float d, int storeys)
		{
			Foot(kit, 0, 0, w, d);
			float y = 0;
			switch (TallOf(kit.Seed))
			{
				case Tall.Bands:
				{
					Vector3 plan = new Vector3(w / (2 * TerraceParts.HalfWidth), 1, d / (2 * TerraceParts.HalfDepth));
					for (int s = 0; s < storeys; s++)
					{
						kit.Add(kit.GlazedWhite, new Vector3(0, y, 0), 0, plan);
						if (s % 3 == 2 && s < storeys - 1)
						{
							kit.Add(kit.EaveRingWhite, new Vector3(0, y, 0), 0, plan);
						}
						y += TowerParts.Pitch;
					}
					kit.Add(kit.HipRoofWhite, new Vector3(0, y, 0), 0, plan);
					return y + TerraceParts.RoofRise;
				}
				case Tall.Twist:
				{
					int tiers = 5, each = Mathf.Max(2, storeys / tiers);
					for (int k = 0; k < tiers; k++)
					{
						float shrink = 1 - 0.13f * k;
						Vector3 plan = new Vector3(w * shrink / (2 * TerraceParts.HalfWidth), 1, d * shrink / (2 * TerraceParts.HalfDepth));
						for (int s = 0; s < each; s++)
						{
							kit.Add(kit.GlazedWhite, new Vector3(0, y, 0), 0, plan);
							y += TowerParts.Pitch;
						}
						kit.Add(k == tiers - 1 ? kit.HipRoofWhite : kit.EaveRingWhite, new Vector3(0, k == tiers - 1 ? y : y - TowerParts.Pitch, 0), 0, plan);
						if (k < tiers - 1)
						{
							float hx = w * (1 - 0.13f * (k + 1)) / 2 + 0.8f, hz = d * (1 - 0.13f * (k + 1)) / 2 + 0.8f;
							for (int t = 0; t < 4; t++)
							{
								kit.Add(kit.Tree, new Vector3((t % 2 == 0 ? -1 : 1) * hx, y + 0.2f, (t < 2 ? -1 : 1) * hz), t * 70, Vector3.one * 0.8f);
							}
						}
					}
					return y + TerraceParts.RoofRise;
				}
				default:
				{
					for (int s = 0; s < storeys; s++)
					{
						float shrink = 1 - 0.35f * s / storeys;
						Vector3 plan = new Vector3(w * shrink / (2 * TerraceParts.HalfWidth), 1, d * shrink / (2 * TerraceParts.HalfDepth));
						kit.Add(kit.GlazedWhite, new Vector3(0, y, 0), 0, plan);
						kit.Add(s == storeys - 1 ? kit.HipRoofWhite : kit.EaveRingWhite, new Vector3(0, s == storeys - 1 ? y + TowerParts.Pitch : y, 0), 0, plan);
						y += TowerParts.Pitch;
					}
					kit.Add(kit.Column, new Vector3(0, y + TerraceParts.RoofRise - 0.5f, 0), 0, new Vector3(0.35f, 0.7f, 0.35f));
					return y + TerraceParts.RoofRise + 4;
				}
			}
		}

		/// Carrowmoor's civic hall (concept C): a great turf vault over two white storeys, its round glass end to the square, stone fins
		/// along both sides rising past the vault, the entrance under the glass
		private static float VaultHall(Kit kit, float width, float depth)
		{
			Foot(kit, 0, 0, width * 0.8f, depth * 0.8f);
			float w = width * 0.8f, d = depth * 0.8f;
			Vector3 plan = new Vector3(w / (2 * TerraceParts.HalfWidth), 1, d / (2 * TerraceParts.HalfDepth));
			for (int s = 0; s < 2; s++)
			{
				kit.Add(kit.FinStoreyWhite, new Vector3(0, s * TowerParts.Pitch, 0), 0, plan);
				foreach (float x in new[] { -w / 2, w / 2 })
				{
					kit.Add(kit.Fin, new Vector3(x, s * TowerParts.Pitch, 0), 0, new Vector3(1.6f, 1, plan.z));
				}
			}
			kit.Add(kit.VaultWhite, new Vector3(0, 2 * TowerParts.Pitch, 0), 0, new Vector3(plan.x, 2.2f, plan.z));
			foreach (float x in new[] { -w / 2, w / 2 })
			{
				kit.Add(kit.Fin, new Vector3(x, 2 * TowerParts.Pitch, 0), 0, new Vector3(1.6f, 2.0f, plan.z));
			}
			kit.Add(kit.Entrance, new Vector3(0, 0, d / 2 - 0.1f), 0, Vector3.one * 1.3f);
			return 2 * TowerParts.Pitch + 7;
		}

		/// Carrowmoor's tall buildings (concept C), its three ways by the seed as the other cities' are: a vaulted shaft between stone
		/// fins; stepped tiers, each under its own vault; a round shaft ribbed in stone under a planted dome
		private static float VaultTower(Kit kit, float w, float d, int storeys)
		{
			Foot(kit, 0, 0, w, d);
			switch (TallOf(kit.Seed))
			{
				case Tall.Bands:
				{
					Vector3 plan = new Vector3(w / (2 * TerraceParts.HalfWidth), 1, d / (2 * TerraceParts.HalfDepth));
					float y = 0;
					for (int s = 0; s < storeys; s++)
					{
						kit.Add(kit.FinStoreyWhite, new Vector3(0, y, 0), 0, plan);
						y += TowerParts.Pitch;
					}
					foreach (float x in new[] { -w / 2, w / 2 })
					{
						kit.Add(kit.Fin, new Vector3(x, 0, 0), 0, new Vector3(1.5f, (y + 4) / TowerParts.Pitch, plan.z));
					}
					kit.Add(kit.VaultWhite, new Vector3(0, y, 0), 0, new Vector3(plan.x, 1.6f, plan.z));
					return y + 5;
				}
				case Tall.Twist:
				{
					float y = 0;
					int tiers = 4;
					for (int k = 0; k < tiers; k++)
					{
						float shrink = 1 - 0.16f * k;
						Vector3 plan = new Vector3(w * shrink / (2 * TerraceParts.HalfWidth), 1, d * shrink / (2 * TerraceParts.HalfDepth));
						int count = Mathf.Max(2, storeys / tiers);
						for (int s = 0; s < count; s++)
						{
							kit.Add(kit.FinStoreyWhite, new Vector3(0, y, 0), 0, plan);
							y += TowerParts.Pitch;
						}
						kit.Add(kit.VaultWhite, new Vector3(0, y, 0), 0, plan);
						y += 1.2f;
					}
					return y + 2;
				}
				default:
				{
					float r = Mathf.Min(w, d) / 2, scale = r / TowerParts.Radius;
					Vector3 round = new Vector3(scale, 1, scale);
					float y = 0;
					for (int s = 0; s < storeys; s++)
					{
						kit.Add(kit.RoundStoreyWhite, new Vector3(0, y, 0), 0, round);
						kit.Add(kit.RoundLedgeWhite, new Vector3(0, y, 0), 0, round);
						y += TowerParts.Pitch;
					}
					for (int k = 0; k < 8; k++)
					{
						float a = k * Mathf.PI / 4;
						kit.Add(kit.Fin, new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r), a * Mathf.Rad2Deg, new Vector3(1, y / TowerParts.Pitch, 0.25f));
					}
					kit.Add(kit.DomeWhite, new Vector3(0, y + 0.45f, 0), 0, round);
					return y + 4;
				}
			}
		}

		/// The civic square's hall (concept A): a round body two storeys high under a planted dome, a portico of six columns before it
		/// under a planted roof, the entrance in its middle
		private static float Hall(Kit kit, float width, float depth)
		{
			float r = Mathf.Min(width, depth) * 0.38f, scale = r / TowerParts.Radius;
			Foot(kit, 0, -1, 2 * r, 2 * r);
			Vector3 round = new Vector3(scale, 1, scale);
			for (int s = 0; s < 2; s++)
			{
				kit.Add(kit.RoundStorey, new Vector3(0, s * TowerParts.Pitch, -1), 0, round);
				kit.Add(kit.RoundLedge, new Vector3(0, s * TowerParts.Pitch, -1), 0, round);
			}
			kit.Add(kit.Dome, new Vector3(0, 2 * TowerParts.Pitch + 0.45f, -1), 0, round);
			float porch = r - 1 + 3.2f;
			for (int k = 0; k < 6; k++)
			{
				kit.Add(kit.Column, new Vector3(-r * 0.75f + r * 1.5f * k / 5, 0, porch), 0, Vector3.one);
			}
			kit.Add(kit.BayRoof, new Vector3(0, 7.2f, porch - 1.4f), 0, new Vector3(r * 1.7f / (2 * TerraceParts.HalfWidth), 1, 3.6f / (2 * TerraceParts.HalfDepth)));
			kit.Add(kit.Entrance, new Vector3(0, 0, r - 1.1f), 0, Vector3.one * 1.3f);
			return 2 * TowerParts.Pitch + 4;
		}

		/// A square's furnishing: a fountain at its heart if it has one, lamp posts round its edge a little in, a planter at each corner
		private static float Plaza(Kit kit, float width, float depth, bool fountain)
		{
			if (fountain)
			{
				kit.Add(kit.Fountain, Vector3.zero, 0, Vector3.one);
				PieceFoot(kit, 0, 0, FountainFoot);
			}
			float hx = width / 2 - 1.6f, hz = depth / 2 - 1.6f;
			int along = Mathf.Max(2, Mathf.RoundToInt(width / 8)), across = Mathf.Max(2, Mathf.RoundToInt(depth / 8));
			for (int k = 0; k < along; k++)
			{
				foreach (float z in new[] { -hz, hz })
				{
					kit.Add(kit.Lamp, new Vector3(Mathf.Lerp(-hx, hx, (k + 0.5f) / along), 0, z), 0, Vector3.one);
					PieceFoot(kit, Mathf.Lerp(-hx, hx, (k + 0.5f) / along), z, LampFoot);
				}
			}
			for (int k = 0; k < across; k++)
			{
				foreach (float x in new[] { -hx, hx })
				{
					kit.Add(kit.Lamp, new Vector3(x, 0, Mathf.Lerp(-hz, hz, (k + 0.5f) / across)), 0, Vector3.one);
					PieceFoot(kit, x, Mathf.Lerp(-hz, hz, (k + 0.5f) / across), LampFoot);
				}
			}
			foreach (float x in new[] { -hx + 1.2f, hx - 1.2f })
			{
				foreach (float z in new[] { -hz + 1.2f, hz - 1.2f })
				{
					kit.Add(kit.Bed, new Vector3(x, 0, z), 0, Vector3.one * 1.3f);
					PieceFoot(kit, x, z, BedFoot * 1.3f);
				}
			}
			return 4.3f;
		}

		private static Vector3 Plan(float w, float d) => new Vector3(w / (2 * TowerParts.HalfWidth), 1, d / (2 * TowerParts.HalfDepth));

		private static Vector3 Round(float r) => new Vector3(r / TowerParts.Radius, 1, r / TowerParts.Radius);

		/// A point on a footprint w by d (or a circle when they're equal and round), out from its edge by a distance, at an angle round it
		private static Vector3 OnEdge(float w, float d, float exponent, float angle, float out1, float y)
		{
			float c = Mathf.Cos(angle), s = Mathf.Sin(angle), e = 2 / exponent;
			return new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e) * (w / 2 + out1), y, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e) * (d / 2 + out1));
		}

		/// A tall building of storeys on a plot w by d at x, z, built the seed's way; returns its height
		private static float Tower(Kit kit, float x, float z, float w, float d, int storeys)
		{
			Foot(kit, x, z, w, d);
			switch (TallOf(kit.Seed))
			{
				case Tall.Bands:
					return Bands(kit, x, z, w, d, storeys, 0.2f);
				case Tall.Twist:
					return Twist(kit, x, z, Mathf.Min(w / (2 * TowerParts.TrayLong / TowerParts.Radius), d / (2 * TowerParts.TrayShort / TowerParts.Radius)), storeys);
				default:
					return Platforms(kit, x, z, Mathf.Min(w, d) / (2 * TowerParts.PlatformRadius / TowerParts.Radius), storeys, 4);
			}
		}

		/// Floor bands (concept A): one body easing in and out as it tapers, every storey its wall and windows and a ledge with a planter,
		/// every third a deeper terrace with trees, a planted roof
		private static float Bands(Kit kit, float x, float z, float w, float d, int storeys, float taper)
		{
			float y = 0, phase = kit.R(20) * 6;
			float Size(int s) => (1 - taper * s / storeys) * (1 + 0.03f * Mathf.Sin(9.4f * s / storeys + phase));
			for (int s = 0; s < storeys; s++)
			{
				float tw = w * Size(s), td = d * Size(s);
				Vector3 at = new Vector3(x, y, z);
				kit.Add(kit.Storey, at, 0, Plan(tw, td));
				bool terrace = s % 3 == 2 && s < storeys - 1;
				kit.Add(terrace ? kit.Terrace : kit.Ledge, at, 0, Plan(tw, td));
				if (terrace)
				{
					for (int k = 0; k < 4; k++)
					{
						kit.Add(kit.Tree, new Vector3(x, 0, z) + OnEdge(tw, td, 2.6f, (k + 0.3f + s * 0.37f) * Mathf.PI / 2, TowerParts.Terrace * tw / (2 * TowerParts.HalfWidth) * 0.45f, y + TowerParts.Pitch), k * 70, Vector3.one);
					}
				}
				y += TowerParts.Pitch;
				if (s == storeys - 1)
				{
					kit.Add(kit.TowerRoof, new Vector3(x, y, z), 0, Plan(tw, td));
				}
			}
			kit.Add(kit.Entrance, new Vector3(x - 1.6f, 0, z + d * Size(0) / 2 - 0.1f), 0, Vector3.one);
			return y + 0.6f;
		}

		/// Twisting terraces (concept B): a round core of storeys, each with a tray of terrace round it turned a little more than the one
		/// below, planted at its edge, trees on every fourth; a planted roof
		private static float Twist(Kit kit, float x, float z, float r, int storeys)
		{
			float y = 0, start = kit.R(21) * 180;
			for (int s = 0; s < storeys; s++)
			{
				float k = 1 - 0.15f * s / storeys;
				Vector3 at = new Vector3(x, y, z);
				kit.Add(kit.RoundStorey, at, 0, Round(r * k));
				bool last = s == storeys - 1;
				float turn = start + s * 4;
				kit.Add(last ? kit.RoundLedge : kit.Tray, at, last ? 0 : turn, Round(r * k));
				if (!last && s % 4 == 1)
				{
					foreach (float end in new[] { 0f, 180f })
					{
						float a = (turn + end) * Mathf.Deg2Rad, reach = r * k * TowerParts.TrayLong / TowerParts.Radius * 0.78f;
						kit.Add(kit.Tree, new Vector3(x + Mathf.Cos(a) * reach, y + TowerParts.Pitch, z - Mathf.Sin(a) * reach), s * 40, Vector3.one);
					}
				}
				y += TowerParts.Pitch;
				if (last)
				{
					kit.Add(kit.RoundRoof, new Vector3(x, y, z), 0, Round(r * k));
				}
			}
			kit.Add(kit.Entrance, new Vector3(x, 0, z + r - 0.1f), 0, Vector3.one);
			return y + 0.6f;
		}

		/// Planted platforms (concept C): a round core of storeys with a ledge round each, every so often a whole storey a planted
		/// platform with a bowl under it and trees on it; a planted roof
		private static float Platforms(Kit kit, float x, float z, float r, int storeys, int every)
		{
			float y = 0;
			for (int s = 0; s < storeys; s++)
			{
				float k = 1 - 0.12f * s / storeys;
				Vector3 at = new Vector3(x, y, z);
				bool last = s == storeys - 1;
				if (s % every == every - 1 && !last)
				{
					kit.Add(kit.Platform, at, 0, Round(r * k));
					for (int t = 0; t < 6; t++)
					{
						float a = (t + s * 0.5f) * Mathf.PI / 3, reach = r * k * (1 + TowerParts.PlatformRadius / TowerParts.Radius) * 0.5f;
						kit.Add(kit.Tree, new Vector3(x + Mathf.Cos(a) * reach, y + TowerParts.Pitch, z + Mathf.Sin(a) * reach), t * 60, Vector3.one);
					}
				}
				else
				{
					kit.Add(kit.RoundStorey, at, 0, Round(r * k));
					kit.Add(kit.RoundLedge, at, 0, Round(r * k));
				}
				y += TowerParts.Pitch;
				if (last)
				{
					kit.Add(kit.RoundRoof, new Vector3(x, y, z), 0, Round(r * k));
				}
			}
			kit.Add(kit.Entrance, new Vector3(x, 0, z + r - 0.1f), 0, Vector3.one);
			return y + 0.6f;
		}

		/// A mid-rise of four storeys, built the seed's way: a curved block in floor bands, its top storey set back behind a terrace;
		/// a terraced block, each storey stepping back from the street behind a planted terrace, flush at the back; or a round one with a
		/// planted platform
		private static float MidRise(Kit kit, float width, float depth)
		{
			float w = width - 1.5f, d = depth - 1.5f;
			Foot(kit, 0, 0, w, d);
			const int storeys = 4;
			switch (TallOf(kit.Seed))
			{
				case Tall.Bands:
				{
					float y = 0;
					for (int s = 0; s < storeys; s++)
					{
						bool top = s == storeys - 1;
						float tw = top ? w * 0.82f : w, td = top ? d * 0.62f : d, z = top ? -d * 0.17f : 0;
						kit.Add(kit.Storey, new Vector3(0, y, z), 0, Plan(tw, td));
						kit.Add(s == storeys - 2 ? kit.Terrace : kit.Ledge, new Vector3(0, y, z), 0, Plan(tw, td));
						y += TowerParts.Pitch;
						if (top)
						{
							kit.Add(kit.TowerRoof, new Vector3(0, y, z), 0, Plan(tw, td));
						}
					}
					kit.Add(kit.Entrance, new Vector3(-w * 0.25f, 0, d / 2 - 0.1f), 0, Vector3.one);
					return y + 0.6f;
				}
				case Tall.Twist:
				{
					float y = 0;
					for (int s = 0; s < storeys; s++)
					{
						float td = d * (1 - 0.13f * s), z = -d * 0.065f * s;
						kit.Add(kit.Storey, new Vector3(0, y, z), 0, Plan(w * (1 - 0.04f * s), td));
						kit.Add(kit.Terrace, new Vector3(0, y, z), 0, Plan(w * (1 - 0.04f * s), td));
						if (s < storeys - 1)
						{
							foreach (float across in new[] { -0.3f, 0, 0.3f })
							{
								kit.Add(kit.Tree, new Vector3(across * w, y + TowerParts.Pitch, z + td / 2 + 0.5f), across * 200, Vector3.one);
							}
						}
						y += TowerParts.Pitch;
					}
					kit.Add(kit.TowerRoof, new Vector3(0, y, -d * 0.065f * (storeys - 1)), 0, Plan(w * (1 - 0.04f * (storeys - 1)), d * (1 - 0.13f * (storeys - 1))));
					kit.Add(kit.Entrance, new Vector3(-w * 0.25f, 0, d / 2 - 0.1f), 0, Vector3.one);
					return y + 0.6f;
				}
				default:
					return Platforms(kit, 0, 0, Mathf.Min(w, d) / (2 * TowerParts.PlatformRadius / TowerParts.Radius), storeys, 2);
			}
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
					PieceFoot(kit, (i - (across - 1) / 2f) * 2.6f, depth / 2 - 3 - j * 3.2f, BedFoot);
				}
			}
			kit.Add(kit.Barrel, new Vector3(-width / 2 + 1.2f, 0, depth / 2 - 0.8f), 0, Vector3.one);
			PieceFoot(kit, -width / 2 + 1.2f, depth / 2 - 0.8f, BarrelFoot);
			kit.Add(kit.Pergola, new Vector3(width / 2 - 1.8f, 0, -depth / 2 + 1.8f), 0, Vector3.one);
			PieceFoot(kit, width / 2 - 1.8f, -depth / 2 + 1.8f, PergolaFoot);
			return 2.5f;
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
