using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// What a parcel grows. Each has a graph (FarmPlanner.CropGraph) and a colour in the ground
	public enum FieldCrop : byte
	{
		Grain,
		Roots,
		Ley,
	}

	/// One field of a cell, in the cell's frame: an outline, the way its rows run, and what it grows
	public class FieldParcel
	{
		public Vector2[] corners;
		public Vector2 along;
		public FieldCrop crop;
	}

	/// What a farmed cell holds beyond its features, worked out as the game reads the cell. Not in the file
	public class FarmPlan
	{
		public readonly List<FieldParcel> parcels = new List<FieldParcel>();

		/// The hedges, walls or fences between parcels, each a straight run
		public readonly List<(Vector2 a, Vector2 b, EdgeKind kind)> borders = new List<(Vector2, Vector2, EdgeKind)>();

		/// Each farmstead's yard: clear ground, swept and empty
		public readonly List<(Vector2 centre, float radius)> yards = new List<(Vector2, float)>();

		public bool InYard(Vector2 p)
		{
			foreach ((Vector2 centre, float radius) in yards)
			{
				if ((p - centre).sqrMagnitude < radius * radius)
				{
					return true;
				}
			}
			return false;
		}

		/// What the fine ground carries at a point (LayoutCellGround, CropRows.hlsl): how a parcel's crop changes the ground's
		/// colour, as a share more or less of each channel, and its place across the rows. Zero off the fields. Ground vertices
		/// hold it, so it reads as far as the fine ground does, with no draw of its own
		public Vector4 TintAt(Vector2 p)
		{
			if (InYard(p))
			{
				return Vector4.zero;
			}
			foreach (FieldParcel parcel in parcels)
			{
				if (WorldStreets.Inside(parcel.corners, p))
				{
					Vector3 tint = FarmPlanner.Tint(parcel.crop);
					Vector2 across = new Vector2(-parcel.along.y, parcel.along.x);
					return new Vector4(tint.x, tint.y, tint.z, parcel.crop == FieldCrop.Ley ? 0 : Vector2.Dot(p, across) / FarmPlanner.RowSpacing);
				}
			}
			return Vector4.zero;
		}
	}

	/// Farmed cells (Majeric, 2026-11-02): a cell contains a farm or two and doesn't fill with one, fields grade out from the
	/// settlement, hedges and walls are wanted, and it stays clean with nothing lying about. Planned as the game reads the cell, as
	/// Energy gardens are, so nothing is cut again. Parcels are split in two over and over, the usual way with land
	/// (Vanegas et al. 2012), with no two cells alike and every parcel inside its cell, so stream order means nothing. The buildings are
	/// each province's own, the ring's its short list (FarmForms), plain blocks where a place has neither. Both worlds, through the plans alone
	public static class FarmPlanner
	{
		/// The cells farmed so far, until Majeric has looked: all of Humble Abode's Fields follow, and these two lists go
		private static readonly HashSet<int> PlanetTrial = new HashSet<int> { 3904, 3849 };
		private static readonly HashSet<int> RingTrial = new HashSet<int> { 129, 130 };

		/// The share of cells holding a farmstead (Majeric, 2026-11-02: about 60%), and of those holding a second
		private const float FarmShare = 0.6f, SecondFarm = 0.125f;

		/// A crop's patch side and the rows across it (m): the ground's stripes and the patches' rows are the same rows
		public const float PatchSize = 24, RowSpacing = 2.4f;

		/// How far parcels keep from the cell's edges (m): the verge inside its hedge
		private const float Verge = 7;

		/// The most parcels near a place and out in the country, and the ground each needs at the least (m2)
		private const int NearParcels = 8, FarParcels = 4;
		private const float ParcelArea = 1500;

		/// The most patches of crop a cell draws
		private const int MostPatches = 48;

		/// How far a border's gate is across (m), and the shortest run worth laying
		private const float GateWidth = 5, ShortestBorder = 8;

		private const int Salt = 300;

		private static float Hash(int cell, int salt, int index = 0) => WoodStands.Hash(cell, Salt + salt, index);

		private static bool Trial(ISurface surface, int cell) => surface == SphereSurface.Instance ? PlanetTrial.Contains(cell) : RingTrial.Contains(cell);

		/// A crop's change to the ground's colour, as a share more or less of each channel
		public static Vector3 Tint(FieldCrop crop)
		{
			switch (crop)
			{
				case FieldCrop.Grain:
					return new Vector3(1.0f, 0.45f, 0);
				case FieldCrop.Roots:
					return new Vector3(-0.25f, -0.35f, -0.45f);
				default:
					return new Vector3(-0.15f, 0.25f, -0.2f);
			}
		}

		/// A crop's graph, under Assets/GeometryNodes
		public static string CropGraph(FieldCrop crop) => "World/Crops/" + (crop == FieldCrop.Grain ? "Grain Patch" : crop == FieldCrop.Roots ? "Root Rows" : "Grass Ley");

		/// A building's graph, under Assets/GeometryNodes: its form's, or a plain block
		public static string BuildingGraph(int species) => species > 0 ? $"World/{FarmForms.All[species - 1].Province}/Farm/{FarmForms.All[species - 1].Name}" : "World/Crops/Farm Block";

		/// A farmed cell's plan, or null for any other. reader: for the neighbours; the caller locks it if it's shared
		public static FarmPlan Of(CellPack.Reader reader, ISurface surface, int cell)
		{
			if (!Trial(surface, cell))
			{
				return null;
			}
			CellPlan plan;
			lock (reader)
			{
				plan = reader.Read(cell);
				return Lay(plan, reader, false);
			}
		}

		/// Lays out a cell as the game reads it, however many readers read it: always the same for the same plan
		public static void Gather(CellPlan plan, CellPack.Reader reader)
		{
			if (Trial(plan.surface, plan.cell))
			{
				plan.farm = Lay(plan, reader, true);
			}
		}

		private static FarmPlan Lay(CellPlan plan, CellPack.Reader reader, bool features)
		{
			ClaimRules rules = RulesFor(plan.surface);
			FarmPlan farm = new FarmPlan();
			int gate = Gate(plan);
			Vector2 lane = (plan.corners[(gate + 1) % plan.corners.Length] - plan.corners[gate]).normalized;
			Farmsteads(plan, farm, rules, gate, features);
			Parcels(plan, farm, rules, reader, lane);
			if (features)
			{
				Patches(plan, farm, rules);
			}
			return farm;
		}

		private static readonly object RulesLock = new object();
		private static readonly Dictionary<string, ClaimRules> Rules = new Dictionary<string, ClaimRules>();

		private static ClaimRules RulesFor(ISurface surface)
		{
			string body = surface == SphereSurface.Instance ? "Humble Abode" : "Fair Weather";
			lock (RulesLock)
			{
				if (!Rules.TryGetValue(body, out ClaimRules rules))
				{
					rules = ClaimRules.Load(body);
					rules.Excludes(ClaimKind.Lane, false, Occupant.Tree);
					Rules[body] = rules;
				}
				return rules;
			}
		}

		/// The edge a cell's farm opens on: its longest lane, or its longest edge if it has no lane
		private static int Gate(CellPlan plan)
		{
			int best = 0;
			float longest = -1;
			int count = plan.corners.Length;
			for (int k = 0; k < count; k++)
			{
				float length = (plan.corners[(k + 1) % count] - plan.corners[k]).magnitude * (plan.edges[k] == EdgeKind.Lane ? 10 : 1);
				if (length > longest)
				{
					longest = length;
					best = k;
				}
			}
			return best;
		}

		/// A farmstead or two by the gate: the house at the back of an empty yard facing the lane, a working building on each side
		private static void Farmsteads(CellPlan plan, FarmPlan farm, ClaimRules rules, int gate, bool features)
		{
			// (the first cells always hold one, so that there's a farm to look at; the rest of the world goes by the share)
			int wanted = Hash(plan.cell, 1) < SecondFarm ? 2 : 1;
			int count = plan.corners.Length;
			Vector2 a = plan.corners[gate], b = plan.corners[(gate + 1) % count];
			Vector2 along = (b - a).normalized;
			Vector2 inward = new Vector2(-along.y, along.x);
			if (Vector2.Dot(-((a + b) / 2), inward) < 0)
			{
				inward = -inward;
			}
			float width = (b - a).magnitude;
			Forms(plan, out (int species, Vector3 size) house, out List<(int species, Vector3 size)> working);
			float room = 12 + house.size.z * 0.6f;
			for (int n = 0; n < wanted; n++)
			{
				for (int t = 0; t < 12; t++)
				{
					float share = Mathf.Lerp(0.15f, 0.85f, Hash(plan.cell, 2 + n, t));
					Vector2 centre = a + along * (share * width) + inward * (room + 9 + 12 * Hash(plan.cell, 4 + n, t));
					if (EnergyGardens.Fits(plan, centre, room, rules) && !farm.InYard(centre) && ClearOfOtherYards(farm, centre, room))
					{
						farm.yards.Add((centre, room));
						if (features)
						{
							Steading(plan, centre, room, inward, along, house, working, n);
						}
						break;
					}
				}
			}
		}

		private static bool ClearOfOtherYards(FarmPlan farm, Vector2 centre, float room)
		{
			foreach ((Vector2 other, float radius) in farm.yards)
			{
				if ((other - centre).magnitude < radius + room + 20)
				{
					return false;
				}
			}
			return true;
		}

		/// The buildings of one farmstead round its yard
		private static void Steading(CellPlan plan, Vector2 centre, float room, Vector2 inward, Vector2 along, (int species, Vector3 size) house, List<(int species, Vector3 size)> working, int number)
		{
			float back = room - house.size.z / 2 - 1;
			Building(plan, house, centre + inward * back, -inward, number);
			for (int k = 0; k < working.Count && k < 2; k++)
			{
				float side = k == 0 ? -1 : 1;
				float out1 = room - working[k].size.z / 2 - 2;
				float down = back - house.size.z / 2 - 1 - working[k].size.x / 2;
				Building(plan, working[k], centre + along * (side * out1) + inward * down, along * -side, number + k + 1);
			}
		}

		private static void Building(CellPlan plan, (int species, Vector3 size) form, Vector2 at, Vector2 facing, int number)
		{
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.FarmBuilding, at = at, facing = Mathf.Atan2(facing.y, facing.x), species = (byte)form.species, size = form.size, warmth = Warmth(plan),
				wetness = plan.surface == SphereSurface.Instance ? Bucket(plan.wetness) : FarmForms.RingWetness, seed = (byte)((plan.cell + number) % 3),
			});
		}

		private static float Warmth(CellPlan plan)
		{
			if (plan.surface != SphereSurface.Instance)
			{
				return FarmForms.RingWarmth;
			}
			switch (plan.band)
			{
				case HumbleAbode.ClimateBand.Polar:
				case HumbleAbode.ClimateBand.Boreal:
					return 0.2f;
				case HumbleAbode.ClimateBand.Temperate:
					return 0.5f;
				default:
					return 0.8f;
			}
		}

		/// Warmth and wetness in three steps, so a province's buildings make few kits
		private static float Bucket(float value) => value < 0.34f ? 0.2f : value < 0.67f ? 0.5f : 0.8f;

		/// A cell's farmhouse and working buildings: a province's own, or plain blocks of about their size
		private static void Forms(CellPlan plan, out (int species, Vector3 size) house, out List<(int species, Vector3 size)> working)
		{
			working = new List<(int, Vector3)>();
			bool planet = plan.surface == SphereSurface.Instance;
			string province = planet ? FarmForms.ProvinceOfRegion(plan.region) : null;
			List<FarmForm> houses = planet ? FarmForms.Of(province, FarmRole.Farmhouse) : FarmForms.OnRing(FarmRole.Farmhouse);
			if (houses.Count == 0)
			{
				house = (0, new Vector3(12, 6, 9));
				working.Add((0, new Vector3(9, 4, 6)));
				working.Add((0, new Vector3(6, 4, 5)));
				return;
			}
			house = Form(houses[0]);
			foreach (FarmForm form in planet ? FarmForms.Of(province, FarmRole.Working) : FarmForms.OnRing(FarmRole.Working))
			{
				working.Add(Form(form));
			}
		}

		private static (int species, Vector3 size) Form(FarmForm form) => (System.Array.IndexOf(FarmForms.All, form) + 1, new Vector3(form.Width, form.Storeys, form.Depth));

		/// The cell's parcels: its outline, kept in from the edges, split in two across its longer side until there are enough,
		/// small near a place and large out in the country. Each cut is a border, kept off the claims and the yards, with a gate
		private static void Parcels(CellPlan plan, FarmPlan farm, ClaimRules rules, CellPack.Reader reader, Vector2 lane)
		{
			List<Vector2> outline = new List<Vector2>(plan.corners);
			for (int k = 0; k < plan.corners.Length; k++)
			{
				Vector2 a = plan.corners[k], b = plan.corners[(k + 1) % plan.corners.Length];
				Vector2 inward = new Vector2(-(b - a).y, (b - a).x).normalized;
				if (Vector2.Dot(-a, inward) < 0)
				{
					inward = -inward;
				}
				outline = Clip(outline, a + inward * Verge, inward);
			}
			float area = Area(outline);
			int wanted = Mathf.Clamp(Mathf.Min(NearPlace(plan, reader) ? NearParcels : FarParcels, Mathf.FloorToInt(area / ParcelArea)), 1, NearParcels);
			List<List<Vector2>> pieces = new List<List<Vector2>> { outline };
			EdgeKind kind = BorderKind(plan);
			for (int n = 1; n < wanted; n++)
			{
				int largest = 0;
				for (int i = 1; i < pieces.Count; i++)
				{
					largest = Area(pieces[i]) > Area(pieces[largest]) ? i : largest;
				}
				List<Vector2> piece = pieces[largest];
				Vector2 across = new Vector2(-lane.y, lane.x);
				Vector2 cut = Extent(piece, lane) >= Extent(piece, across) ? lane : across;
				Vector2 middle = Centre(piece) + cut * (Extent(piece, cut) * 0.18f * (Hash(plan.cell, 10, n) - 0.5f) * 2);
				List<Vector2> first = Clip(piece, middle, cut), second = Clip(piece, middle, -cut);
				if (first.Count < 3 || second.Count < 3)
				{
					continue;
				}
				pieces[largest] = first;
				pieces.Add(second);
				Border(plan, farm, rules, first, middle, cut, kind, n);
			}
			for (int i = 0; i < pieces.Count; i++)
			{
				Vector2 across = new Vector2(-lane.y, lane.x);
				Vector2 along = Extent(pieces[i], lane) >= Extent(pieces[i], across) ? lane : across;
				farm.parcels.Add(new FieldParcel { corners = pieces[i].ToArray(), along = along, crop = Crop(plan, i) });
			}
		}

		/// Whether a cell lies right beside a place's edge: gardens or the place itself next door
		private static bool NearPlace(CellPlan plan, CellPack.Reader reader)
		{
			foreach (int neighbour in plan.neighbours)
			{
				LandUse use = reader.Read(neighbour).use;
				if (use == LandUse.Settlement || use == LandUse.Gardens)
				{
					return true;
				}
			}
			return false;
		}

		/// The boundary a cell's own edges use most: a hedge if they say nothing
		private static EdgeKind BorderKind(CellPlan plan)
		{
			int hedges = 0, walls = 0, fences = 0;
			foreach (EdgeKind edge in plan.edges)
			{
				hedges += edge == EdgeKind.Hedge ? 1 : 0;
				walls += edge == EdgeKind.Wall ? 1 : 0;
				fences += edge == EdgeKind.Fence ? 1 : 0;
			}
			return walls > hedges && walls >= fences ? EdgeKind.Wall : fences > hedges ? EdgeKind.Fence : EdgeKind.Hedge;
		}

		/// A cut along a piece's edge: the stretches clear of claims and yards, with a gate left in the longest
		private static void Border(CellPlan plan, FarmPlan farm, ClaimRules rules, List<Vector2> piece, Vector2 middle, Vector2 cut, EdgeKind kind, int number)
		{
			Vector2 start = Vector2.zero, end = Vector2.zero;
			int found = 0;
			foreach (Vector2 corner in piece)
			{
				if (Mathf.Abs(Vector2.Dot(corner - middle, cut)) < 0.01f)
				{
					end = start;
					start = corner;
					found++;
				}
			}
			if (found < 2)
			{
				return;
			}
			float length = (end - start).magnitude;
			int steps = Mathf.CeilToInt(length / 2);
			float runStart = -1, gateAt = Mathf.Lerp(0.3f, 0.7f, Hash(plan.cell, 11, number)) * length;
			for (int s = 0; s <= steps; s++)
			{
				float at = length * s / steps;
				Vector2 p = Vector2.Lerp(start, end, s / (float)steps);
				bool clear = s < steps && !farm.InYard(p) && Mathf.Abs(at - gateAt) > GateWidth / 2 && rules.Allows(plan, p, Occupant.Border);
				if (clear && runStart < 0)
				{
					runStart = at;
				}
				else if (!clear && runStart >= 0)
				{
					if (at - runStart >= ShortestBorder)
					{
						farm.borders.Add((Vector2.Lerp(start, end, runStart / length), Vector2.Lerp(start, end, at / length), kind));
					}
					runStart = -1;
				}
			}
		}

		/// What a parcel grows, by the climate: grain where it ripens, roots in the wet and the cold, ley everywhere
		private static FieldCrop Crop(CellPlan plan, int parcel)
		{
			float chance = Hash(plan.cell, 20, parcel);
			switch (plan.band)
			{
				case HumbleAbode.ClimateBand.Polar:
				case HumbleAbode.ClimateBand.Boreal:
					return chance < 0.35f ? FieldCrop.Roots : FieldCrop.Ley;
				case HumbleAbode.ClimateBand.Tropical:
					return chance < 0.6f ? FieldCrop.Roots : FieldCrop.Ley;
				case HumbleAbode.ClimateBand.Warm:
					return chance < 0.65f ? FieldCrop.Grain : FieldCrop.Ley;
				default:
					return chance < 0.5f ? FieldCrop.Grain : chance < 0.75f ? FieldCrop.Roots : FieldCrop.Ley;
			}
		}

		/// The patches of crop standing on the parcels, on a grid that keeps them on the ground's rows, well inside their parcels
		private static void Patches(CellPlan plan, FarmPlan farm, ClaimRules rules)
		{
			int patches = 0;
			foreach (FieldParcel parcel in farm.parcels)
			{
				Vector2 across = new Vector2(-parcel.along.y, parcel.along.x);
				Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
				foreach (Vector2 corner in parcel.corners)
				{
					Vector2 p = new Vector2(Vector2.Dot(corner, across), Vector2.Dot(corner, parcel.along));
					low = Vector2.Min(low, p);
					high = Vector2.Max(high, p);
				}
				for (int i = Mathf.CeilToInt(low.x / PatchSize); i * PatchSize <= high.x; i++)
				{
					for (int j = Mathf.CeilToInt(low.y / PatchSize); j * PatchSize <= high.y; j++)
					{
						Vector2 at = across * (i * PatchSize) + parcel.along * (j * PatchSize);
						if (patches < MostPatches && WorldStreets.Inside(parcel.corners, at) && WorldStreets.FromEdge(parcel.corners, at) >= PatchSize / 2 && !farm.InYard(at) && rules.Allows(plan, at, Occupant.Plant))
						{
							plan.features.Add(new CellFeature { kind = CellFeatureKind.CropPatch, at = at, facing = Mathf.Atan2(parcel.along.y, parcel.along.x), species = (byte)parcel.crop });
							patches++;
						}
					}
				}
			}
		}

		/// The part of a convex outline on the side of a line that normal points to
		private static List<Vector2> Clip(List<Vector2> polygon, Vector2 point, Vector2 normal)
		{
			List<Vector2> kept = new List<Vector2>();
			for (int k = 0; k < polygon.Count; k++)
			{
				Vector2 a = polygon[k], b = polygon[(k + 1) % polygon.Count];
				float da = Vector2.Dot(a - point, normal), db = Vector2.Dot(b - point, normal);
				if (da >= 0)
				{
					kept.Add(a);
				}
				if (da >= 0 != db >= 0)
				{
					kept.Add(Vector2.Lerp(a, b, da / (da - db)));
				}
			}
			return kept;
		}

		private static float Area(List<Vector2> polygon)
		{
			float sum = 0;
			for (int k = 0; k < polygon.Count; k++)
			{
				Vector2 a = polygon[k], b = polygon[(k + 1) % polygon.Count];
				sum += a.x * b.y - b.x * a.y;
			}
			return Mathf.Abs(sum) / 2;
		}

		private static Vector2 Centre(List<Vector2> polygon)
		{
			Vector2 sum = Vector2.zero;
			foreach (Vector2 point in polygon)
			{
				sum += point;
			}
			return sum / Mathf.Max(1, polygon.Count);
		}

		/// How wide an outline is in a direction
		private static float Extent(List<Vector2> polygon, Vector2 direction)
		{
			float low = float.PositiveInfinity, high = float.NegativeInfinity;
			foreach (Vector2 point in polygon)
			{
				float along = Vector2.Dot(point, direction);
				low = Mathf.Min(low, along);
				high = Mathf.Max(high, along);
			}
			return high - low;
		}
	}
}
