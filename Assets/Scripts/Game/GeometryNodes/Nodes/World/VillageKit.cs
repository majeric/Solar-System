using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The villages' kit of parts (Majeric, 2026-11-03: "Use this style of building in villages, along with variants of it"): the
	/// Landscape scene's earth house (VillageGraphs) taken apart into the pieces it's built from, each one graph at one size under
	/// Assets/GeometryNodes/Village Kit, so a village is drawn a batch a part, as the towns are (TownKit). The shell, roof, glazing,
	/// door, tower and garden wall come in each earth a province builds in; the garden pieces are the same everywhere
	public static class VillageKit
	{
		public const string Folder = "Village Kit";

		/// The sizes the parts are made at, which the composer scales from: the shell's footprint and wall height, the glazing's
		/// width and height, the tower's radius and height, the garden wall's length (m)
		public const float ShellWidth = 8, ShellDepth = 6, ShellHeight = 3.6f, GlassWidth = 3, GlassHeight = 2.88f, TowerRadius = 1.15f, TowerHeight = 5.5f, WallLength = 4;

		/// The garden wall's bow back towards -z at its middle, and its thickness (m): what the composer keeps its beds clear of
		public const float GardenWallBow = 0.5f, GardenWallThickness = 0.35f;

		/// The cob shell's wall profile (VillageGraphs' WallProfile): how far in from the foot the wall stands (m, at the kit's size) at
		/// shares of its height, for laying glass along it
		private static readonly Vector2[] Profile = { new Vector2(0, 0), new Vector2(0.052f, 0.17f), new Vector2(0.39f, 0.62f), new Vector2(0.832f, 0.89f), new Vector2(1.3f, 1) };

		/// How far in from its foot a shell's wall stands at a share of its height, at the kit's size (m)
		public static float Inset(float share)
		{
			share = Mathf.Clamp01(share);
			for (int i = 1; i < Profile.Length; i++)
			{
				if (share <= Profile[i].y)
				{
					return Mathf.Lerp(Profile[i - 1].x, Profile[i].x, (share - Profile[i - 1].y) / (Profile[i].y - Profile[i - 1].y));
				}
			}
			return Profile[Profile.Length - 1].x;
		}

		/// The earths, one a province, far enough apart to read as six regions: the Landscape's light cob, a limewash, a terracotta, an
		/// umber, a rose and a dark peat
		public static readonly string[] Earths = { "Light", "Lime", "Terracotta", "Umber", "Rose", "Peat" };

		/// Each earth's colour
		public static Color EarthColour(string earth) => earth switch
		{
			"Lime" => new Color(0.93f, 0.91f, 0.86f),
			"Terracotta" => new Color(0.78f, 0.47f, 0.33f),
			"Umber" => new Color(0.60f, 0.47f, 0.34f),
			"Rose" => new Color(0.86f, 0.62f, 0.54f),
			"Peat" => new Color(0.47f, 0.40f, 0.32f),
			_ => new Color(0.89f, 0.76f, 0.56f),
		};

		/// The parts made in every earth
		public static readonly string[] Earthen =
		{
			"Shell", "Roof", "Glazing", "Entrance", "Tower", "Garden Wall", "Storey", "Round Storey", "Ledge", "Terrace", "Round Ledge", "Tray", "Platform",
			"Tower Roof", "Round Roof",
		};

		/// The tall buildings' parts among the earthen ones (TowerParts), by the part each is
		public static readonly Dictionary<string, TowerParts.Part> TowerPart = new Dictionary<string, TowerParts.Part>
		{
			{ "Storey", TowerParts.Part.Storey }, { "Round Storey", TowerParts.Part.RoundStorey }, { "Ledge", TowerParts.Part.Ledge }, { "Terrace", TowerParts.Part.Terrace },
			{ "Round Ledge", TowerParts.Part.RoundLedge }, { "Tray", TowerParts.Part.Tray }, { "Platform", TowerParts.Part.Platform }, { "Tower Roof", TowerParts.Part.Roof },
			{ "Round Roof", TowerParts.Part.RoundRoof },
		};

		/// The parts that are the same everywhere
		public static readonly string[] Shared = { "Pergola", "Shade Sail", "Raised Bed", "Water Barrel", "Solar Panel", "Lavender", "Stone Plinth", "Small Tree" };

		/// The city's terraces' parts made in every earth (TerraceParts), and the street's furniture made once, each with its part; after the
		/// rest, so no earlier part's number moves
		public static readonly Dictionary<string, TerraceParts.Part> TerracePart = new Dictionary<string, TerraceParts.Part>
		{
			{ "Bay Storey", TerraceParts.Part.BayStorey }, { "Bay Band", TerraceParts.Part.BayBand }, { "Bay Roof", TerraceParts.Part.BayRoof },
			{ "End Storey", TerraceParts.Part.EndStorey }, { "End Band", TerraceParts.Part.EndBand }, { "End Roof", TerraceParts.Part.EndRoof },
			{ "Shop Front", TerraceParts.Part.ShopFront }, { "Workshop Front", TerraceParts.Part.WorkshopFront }, { "Home Front", TerraceParts.Part.HomeFront },
			{ "Balcony", TerraceParts.Part.Balcony }, { "Dome", TerraceParts.Part.Dome }, { "Column", TerraceParts.Part.Column },
			{ "Awning", TerraceParts.Part.Awning }, { "Awning Sage", TerraceParts.Part.Awning }, { "Shop Sign", TerraceParts.Part.Sign },
			{ "Fountain", TerraceParts.Part.Fountain }, { "Lamp Post", TerraceParts.Part.LampPost },
			{ "Fin Storey", TerraceParts.Part.FinStorey }, { "Fin End Storey", TerraceParts.Part.FinEndStorey }, { "Lintel", TerraceParts.Part.Lintel },
			{ "Vault Roof", TerraceParts.Part.VaultRoof }, { "Fin", TerraceParts.Part.Fin }, { "Trough", TerraceParts.Part.Trough },
			{ "Glazed Storey", TerraceParts.Part.GlazedStorey }, { "Eave Front", TerraceParts.Part.EaveFront }, { "Eave Ring", TerraceParts.Part.EaveRing },
			{ "Pitch Roof", TerraceParts.Part.PitchRoof }, { "Hip Roof", TerraceParts.Part.HipRoof },
		};

		public static readonly string[] TerraceEarthen =
		{
			"Bay Storey", "Bay Band", "Bay Roof", "End Storey", "End Band", "End Roof", "Shop Front", "Workshop Front", "Home Front", "Balcony", "Dome", "Column",
		};

		public static readonly string[] Furniture = { "Awning", "Awning Sage", "Shop Sign", "Fountain", "Lamp Post" };

		/// Carrowmoor's turf vaults' parts (Majeric, 2026-11-06), made in every earth; after the rest, so no earlier part's number moves
		public static readonly string[] VaultEarthen = { "Fin Storey", "Fin End Storey", "Lintel", "Vault Roof", "Fin", "Trough" };

		/// Appleforth's layered eaves' parts (Majeric, 2026-11-06), made in every earth; after the rest
		public static readonly string[] EaveEarthen = { "Glazed Storey", "Eave Front", "Eave Ring", "Pitch Roof", "Hip Roof" };

		/// A building's foundation: field stone under a bay's plan (TerraceParts' half width and depth), sunk through the ground; after the rest
		public static readonly string[] Footings = { "Foundation" };

		/// How far a building's foundation reaches below its floor (m), so that on a slope it meets the ground and nothing shows beneath
		/// it (Majeric, 2026-11-06: "all buildings should have a foundation that can be sunk through the terrain. It ensures continuity")
		public const float FoundationDepth = 3;

		/// The parts that stand on the ground by themselves beside a building (Majeric, 2026-11-19: "bushes, stairs, foundations or
		/// other visual elements just stop at a plain and don't extend to the ground"; his decision: ground parts fitted on placing,
		/// whole pieces first). A composer places them at its building's own level, which is the ground's at one point only; the
		/// world sets each on the ground under itself when it places the building (LayoutEdges.TownBuilding). This list is the one
		/// place that says which parts those are
		public static readonly string[] GroundStanding = { "Pergola", "Shade Sail", "Raised Bed", "Water Barrel", "Lavender", "Small Tree", "Fountain", "Lamp Post" };

		private static HashSet<int> _groundStanding;

		/// Whether a composed piece stands on the ground by itself: one of the ground-standing parts, placed at its building's own
		/// level. The same part put higher, on a roof or a terrace, stays where its building put it
		public static bool StandsOnGround(TownPiece piece)
		{
			if (_groundStanding == null)
			{
				HashSet<int> parts = new HashSet<int>();
				foreach (string name in GroundStanding)
				{
					parts.Add(Of(name));
				}

				_groundStanding = parts;
			}

			return Mathf.Abs(piece.At.y) < 0.01f && _groundStanding.Contains(piece.Part);
		}

		/// An awning's canvas by its part's name
		public static Color Canvas(string name) => name == "Awning Sage" ? new Color(0.52f, 0.64f, 0.46f) : new Color(0.78f, 0.45f, 0.32f);

		private static List<string> _names;

		/// Every part's name, the earthen ones as "Shell Rose"
		public static List<string> Names
		{
			get
			{
				if (_names == null)
				{
					_names = new List<string>();
					foreach (string part in Earthen)
					{
						foreach (string earth in Earths)
						{
							_names.Add($"{part} {earth}");
						}
					}

					_names.AddRange(Shared);
					foreach (string part in TerraceEarthen)
					{
						foreach (string earth in Earths)
						{
							_names.Add($"{part} {earth}");
						}
					}

					_names.AddRange(Furniture);
					foreach (string part in VaultEarthen)
					{
						foreach (string earth in Earths)
						{
							_names.Add($"{part} {earth}");
						}
					}
					foreach (string part in EaveEarthen)
					{
						foreach (string earth in Earths)
						{
							_names.Add($"{part} {earth}");
						}
					}
					_names.AddRange(Footings);
				}

				return _names;
			}
		}

		public static int Of(string name) => Names.IndexOf(name);

		public static string Graph(int part) => $"{Folder}/{Names[part]}";

		public static string Path(int part) => $"Assets/GeometryNodes/{Graph(part)}.asset";

		/// A part with its levels of detail (LodGraphs), for drawing far off
		public static string LevelsGraph(int part) => $"{Folder}/Levels/{Names[part]}";

		public static string LevelsPath(int part) => $"Assets/GeometryNodes/{LevelsGraph(part)}.asset";
	}

	/// A province's way with the earth house: which earth it builds in, how much glass it faces the sun with, whether its wind tower
	/// stands tall or short or not at all, and what shade and garden it keeps
	public readonly struct VillageStyle
	{
		public readonly string Earth;
		public readonly int GlassMin, GlassMax;
		public readonly float TowerShare, TowerTall, PergolaShare, SailShare, BedShare, SolarShare;
		public readonly bool Berm;

		public VillageStyle(string earth, int glassMin, int glassMax, float towerShare, float towerTall, float pergola, float sail, float beds, float solar, bool berm)
		{
			Earth = earth;
			GlassMin = glassMin;
			GlassMax = glassMax;
			TowerShare = towerShare;
			TowerTall = towerTall;
			PergolaShare = pergola;
			SailShare = sail;
			BedShare = beds;
			SolarShare = solar;
			Berm = berm;
		}

		/// Dryfield, light earth, little glass, a tall wind tower always, shade everywhere; Saltmere limewashed, more glass, a short
		/// tower or none, water barrels; Thwaite terracotta under deep planting and pergolas; Carrowmoor umber on a high stone
		/// plinth, small glass, a middling tower, no sail; Appleforth rose earth, gardens and pergolas; Wintermarch dark peat banked
		/// into the ground, all its glass to the sun, no shade, a short chimney of a tower
		public static VillageStyle Of(string province) => province switch
		{
			"Dryfield" => new VillageStyle("Light", 0, 2, 1, 1.6f, 0.9f, 0.7f, 0.5f, 0.6f, false),
			"Saltmere" => new VillageStyle("Lime", 4, 5, 0.4f, 0.8f, 0.4f, 0.2f, 0.4f, 0.5f, false),
			"Thwaite" => new VillageStyle("Terracotta", 2, 4, 0.6f, 1.1f, 1, 0.5f, 0.9f, 0.3f, false),
			"Carrowmoor" => new VillageStyle("Umber", 1, 3, 0.8f, 1.2f, 0.3f, 0, 0.5f, 0.4f, false),
			"Appleforth" => new VillageStyle("Rose", 3, 4, 0.5f, 1, 0.9f, 0.3f, 1, 0.5f, false),
			"Wintermarch" => new VillageStyle("Peat", 5, 5, 0.7f, 0.6f, 0, 0, 0.3f, 0.7f, true),
			_ => new VillageStyle("Light", 3, 4, 0.7f, 1.2f, 0.7f, 0.5f, 0.5f, 0.6f, false),
		};
	}

	/// Puts earth houses together from the kit inside a plot of Width by Depth, front on +z, as VillageGraphs' Earth House lays them out:
	/// the house set back with a front garden, the glass on one side of the front and the door on the other, the wind tower at a back
	/// shoulder, lavender round the sides and back, low curved walls across the front with a gap at the door. Seed picks the plan
	/// (one shell, a shell and a smaller annex beside it, or two in a line), the size, the sides, the glazing's bays and the garden;
	/// the province's VillageStyle sets the rest. Returns the height, for the collider
	public static class VillageComposer
	{
		private const float Exponent = 2.6f;

		/// Warmth and Wetness (0 to 1, the place's climate, as the farm buildings take it) modify the province's way: heat raises the
		/// tower and the shade and takes glass away, cold the reverse; wet ground lifts the house on its plinth and adds a barrel
		public static float Compose(string province, float width, float depth, int seed, float warmth, float wetness, List<TownPiece> into)
		{
			VillageStyle style = VillageStyle.Of(province);
			float heat = Mathf.Clamp01(warmth) - 0.5f, wet = Mathf.Clamp01(wetness);
			float R(int salt) => FormKitB.Hash(seed, 900 + salt);
			int side = R(1) < 0.5f ? -1 : 1;
			float w = Mathf.Min(width - 3.6f, Mathf.Lerp(7, 9.2f, R(3)));
			float d = Mathf.Min(depth - 3.8f, Mathf.Lerp(5.4f, 6.4f, R(4)));
			float h = Mathf.Lerp(3.4f, 4.0f, R(5));
			if (w < 4 || d < 3.5f)
			{
				return 0;
			}

			float houseZ = (d - depth) / 2 + 0.7f;
			string earth = style.Earth;
			int Part(string name) => VillageKit.Of($"{name} {earth}");
			float lift = (province == "Carrowmoor" ? 0.3f : 0) + Mathf.Max(0, wet - 0.5f) * 0.8f;
			into.Add(new TownPiece(VillageKit.Of("Stone Plinth"), new Vector3(0, Mathf.Max(lift, 0.12f), houseZ), 0, new Vector3(w / VillageKit.ShellWidth, 1, d / VillageKit.ShellDepth)));

			// The plan: a shell alone, an annex beside it, or a second in a line behind
			float plan = R(2);
			Shell(into, Part("Shell"), Part("Roof"), 0, houseZ, w, d, h, lift);
			if (plan > 0.66f && width > w + 5)
			{
				float aw = w * 0.6f, ad = d * 0.75f;
				float ax = -side * (w / 2 + aw / 2 - 1.4f);
				Shell(into, Part("Shell"), Part("Roof"), Mathf.Clamp(ax, -width / 2 + aw / 2 + 0.3f, width / 2 - aw / 2 - 0.3f), houseZ - 0.6f, aw, ad, h * 0.85f, lift);
			}
			else if (plan > 0.33f && depth > d + 6)
			{
				Shell(into, Part("Shell"), Part("Roof"), side * w * 0.12f, houseZ - d * 0.7f, w * 0.8f, d * 0.8f, h * 0.9f, lift);
			}

			// The glass on one side of the front, the door on the other, each where the shell's front reaches at that x
			float halfW = w / 2, halfD = d / 2;
			int bays = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(style.GlassMin, style.GlassMax, R(7)) - heat * 3), 0, 5);
			if (bays > 0)
			{
				float glassW = Mathf.Min(bays * 0.95f, w * 0.45f);
				float gx = w * 0.2f * side;
				float glassH = h * 0.8f;
				// (the glass's top edge, with the head's thickness behind it, stands on the wall's face at that height: the wall's batter at the
				// glass top is taken at the shell's own depth scale, and the glazing is a hair off it)
				float gz = Front(gx, halfW) * halfD - VillageKit.Inset(0.8f) * d / VillageKit.ShellDepth + 0.1f * glassH / VillageKit.GlassHeight;
				into.Add(new TownPiece(Part("Glazing"), new Vector3(gx, lift, houseZ + gz), 0, new Vector3(glassW / VillageKit.GlassWidth, glassH / VillageKit.GlassHeight, glassH / VillageKit.GlassHeight)));
			}

			float doorX = -w * 0.22f * side;
			float doorZ = houseZ + Front(doorX, halfW) * halfD + 0.2f;
			into.Add(new TownPiece(Part("Entrance"), new Vector3(doorX, lift, doorZ), 0, Vector3.one));
			bool pergola = R(11) < style.PergolaShare + heat * 0.6f;
			if (pergola)
			{
				into.Add(new TownPiece(VillageKit.Of("Pergola"), new Vector3(doorX, 0, doorZ + 1), 0, Vector3.one));
			}

			// The wind tower at a back shoulder, the house's hero piece; the solar panel on the other
			int towerSide = R(17) < 0.5f ? -1 : 1;
			float top = h + lift;
			if (R(12) < style.TowerShare + heat * 0.8f)
			{
				float radius = Mathf.Lerp(1.05f, 1.3f, R(10));
				float height = h + Mathf.Lerp(1.3f, 2.1f, R(9)) * style.TowerTall * (1 + heat * 0.6f) + lift;
				into.Add(new TownPiece(Part("Tower"), new Vector3(halfW * 0.78f * towerSide, 0, houseZ - halfD * 0.35f), 0,
					new Vector3(radius / VillageKit.TowerRadius, height / VillageKit.TowerHeight, radius / VillageKit.TowerRadius)));
				top = Mathf.Max(top, height + radius * 1.6f);
			}

			if (R(13) < style.SolarShare)
			{
				into.Add(new TownPiece(VillageKit.Of("Solar Panel"), new Vector3(-halfW * 0.3f * towerSide, h - 0.2f + lift, houseZ - halfD * 0.2f), 0, Vector3.one));
			}

			// Lavender round the sides and back, 0.45 m out from the wall's foot, every 0.75 m
			Lavender(into, houseZ, halfW + 0.45f, halfD + 0.45f, halfD * 0.25f);

			// The garden before it: beds, a barrel by the door, a sail over the side yard, low walls with a gap at the door
			float plotFront = depth / 2;
			float wallZ = plotFront - 0.45f;
			(float From, float To)[] walls = { (-width / 2 + 0.5f, doorX - 1), (doorX + 1, width / 2 - 0.5f) };
			float bedX = halfW * 0.55f * side;
			if (R(14) < style.BedShare + 0.4f)
			{
				into.Add(new TownPiece(VillageKit.Of("Raised Bed"), new Vector3(bedX, 0, BedZ(bedX, 0.7f, plotFront - 1.2f, wallZ, walls)), 0, Vector3.one));
			}

			if (R(15) < style.BedShare)
			{
				float x = bedX + side * 1.7f;
				into.Add(new TownPiece(VillageKit.Of("Raised Bed"), new Vector3(x, 0, BedZ(x, 0.7f * 0.78f, plotFront - 1.5f, wallZ, walls)), 0, Vector3.one * 0.78f));
			}

			// The barrels beside the door, beyond the pergola's posts if there is one, and standing off the wall's foot
			float barrelOut = pergola ? PergolaReach + BarrelRadius + 0.1f : 1.3f;
			into.Add(new TownPiece(VillageKit.Of("Water Barrel"), new Vector3(doorX - side * barrelOut, 0, BarrelZ(doorX - side * barrelOut, houseZ, halfW, halfD)), 0, Vector3.one));
			if (wet > 0.6f)
			{
				into.Add(new TownPiece(VillageKit.Of("Water Barrel"), new Vector3(doorX - side * (barrelOut + 0.8f), 0, BarrelZ(doorX - side * (barrelOut + 0.8f), houseZ, halfW, halfD)), 0, Vector3.one));
			}
			if (R(16) < style.SailShare + heat * 0.6f && width / 2 - halfW > 1.2f)
			{
				into.Add(new TownPiece(VillageKit.Of("Shade Sail"), new Vector3((halfW - 0.75f) * -side, 0, houseZ + 0.2f), side > 0 ? 180 : 0,
					new Vector3((width / 2 - halfW + 0.35f) / 2.4f, 1, 1)));
			}

			GardenWall(into, Part("Garden Wall"), walls[0].From, walls[0].To, wallZ);
			GardenWall(into, Part("Garden Wall"), walls[1].From, walls[1].To, wallZ);
			return top;
		}

		/// The pergola's reach from its middle to the outside of a post (half its width and a post's half thickness, m), and a water barrel's radius
		private const float PergolaReach = 1.4f + 0.07f, BarrelRadius = 0.335f;

		/// How far forward a raised bed of a radius may stand at x (m): the nearer of where it was put (limit) and clear of the garden walls'
		/// backs, which bow towards the house at their middles (Majeric, 2026-11-20: "Planter intersects wall")
		private static float BedZ(float x, float radius, float limit, float wallZ, (float From, float To)[] walls)
		{
			float z = limit;
			foreach ((float from, float to) in walls)
			{
				if (to - from <= 0.8f)
				{
					continue;
				}

				for (int i = 0; i <= 8; i++)
				{
					float at = x - radius + 2 * radius * i / 8;
					if (at < from || at > to)
					{
						continue;
					}

					float t = (at - from) / (to - from);
					float back = wallZ - 4 * VillageKit.GardenWallBow * t * (1 - t) - VillageKit.GardenWallThickness * 0.55f;
					z = Mathf.Min(z, back - radius - 0.05f);
				}
			}

			return z;
		}

		/// Where a water barrel stands at x: off the wall's foot and the plinth round it, which the footprint's front at x says (Majeric,
		/// 2026-11-20: "barrell intersects post")
		private static float BarrelZ(float x, float houseZ, float halfW, float halfD) => houseZ + Front(x, halfW) * halfD + 0.75f;

		/// A shell and its planted roof on a footprint w by d, centred at x, z
		private static void Shell(List<TownPiece> into, int shell, int roof, float x, float z, float w, float d, float h, float lift)
		{
			Vector3 scale = new Vector3(w / VillageKit.ShellWidth, h / VillageKit.ShellHeight, d / VillageKit.ShellDepth);
			into.Add(new TownPiece(shell, new Vector3(x, lift, z), 0, scale));
			into.Add(new TownPiece(roof, new Vector3(x, lift, z), 0, scale));
		}

		/// How far forward the footprint's front reaches at x, as a share of its half depth
		private static float Front(float x, float halfW) => Mathf.Pow(Mathf.Max(1 - Mathf.Pow(Mathf.Abs(x / halfW), Exponent), 0.01f), 1 / Exponent);

		/// Lavender clumps on a superellipse round the house, not across the front
		private static void Lavender(List<TownPiece> into, float z, float halfW, float halfD, float frontFrom)
		{
			int lavender = VillageKit.Of("Lavender");
			const int Samples = 64;
			Vector3 last = Vector3.positiveInfinity;
			for (int k = 0; k < Samples; k++)
			{
				float a = k * Mathf.PI * 2 / Samples;
				float c = Mathf.Cos(a), s = Mathf.Sin(a);
				Vector3 p = new Vector3(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / Exponent) * halfW, 0, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / Exponent) * halfD);
				if (p.z > frontFrom || (p - last).magnitude < 0.75f)
				{
					continue;
				}

				into.Add(new TownPiece(lavender, p + Vector3.forward * z, k * 37, Vector3.one));
				last = p;
			}
		}

		private static void GardenWall(List<TownPiece> into, int wall, float from, float to, float z)
		{
			if (to - from > 0.8f)
			{
				into.Add(new TownPiece(wall, new Vector3((from + to) / 2, 0, z), 0, new Vector3((to - from) / VillageKit.WallLength, 1, 1)));
			}
		}
	}
}
