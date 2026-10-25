using System;
using System.Collections.Generic;

namespace World
{
	/// What a cell's ground is by nature, from the climate (band x wetness x height); stored as its number
	public enum Biome
	{
		Sea,
		Lake,
		Rainforest,
		Mangrove,
		Paddy,
		Savanna,
		Scrub,
		Olive,
		Broadleaf,
		Meadow,
		Heath,
		Conifer,
		Bog,
		Tundra,
		Ice,
		Mountain,
	}

	/// Which layer has taken a cell in the claims map
	public enum ClaimKind
	{
		None,
		Water,
		Settlement,
		Farm,
		Industry,
		Forest,
		Wild,
		Ancient,
	}

	/// What a claimed cell is for: the designation a later builder makes geometry from. Appended to, never reordered
	/// (the plan stores numbers)
	public enum Use
	{
		None,
		Sea,
		Lake,
		City,
		Town,
		Village,
		ResearchStation,
		Gardens,
		Arable,
		Paddies,
		TeaTerraces,
		Orchard,
		Vineyard,
		OliveGrove,
		DatePalms,
		Coppice,
		Bamboo,
		Sheepfold,
		Dairy,
		FishPonds,
		Kelp,
		Glasshouses,
		SolarFlowers,
		WindFarm,
		SmallHydro,
		Quarry,
		SaltPans,
		TimberYard,
		BrickWorks,
		RailDepot,
		ResearchCampus,
		Observatory,
		Monastery,
		SeedBank,
		FestivalGround,
		RoughPasture,
		Rainforest,
		Mangrove,
		BambooGrove,
		BeechHanger,
		OakWood,
		PineWood,
		EvergreenWood,
		BirchWood,
		WildHeath,
		WildMeadow,
		WildScrub,
		WildSavanna,
		WildTundra,
		WildBog,
		Ice,
		Fell,
		AncientSite,
	}

	/// What a path inside a settlement is (layer 7); stored as its number, appended to, never reordered
	public enum PathKind
	{
		Walkway,
		Cycle,
		Road,
		Track,
		SkyTram,
		Canal,
		/// The lane round a settlement's edge, between the last houses and the fields
		EdgeLane,
		/// A railway's corridor through the settlement
		Rail,
		/// A river's bed and its two quays
		River,
	}

	/// What a block between paths is for (layer 8); stored as its number, appended to, never reordered
	public enum BlockClass
	{
		Dwelling,
		Workshop,
		Civic,
		Hero,
		Plaza,
		Green,
		Garden,
		Station,
		Pad,
		Water,
		/// Too small or thin to build on: a planted verge
		Verge,
	}

	public enum SettlementKind
	{
		City,
		Town,
		Village,
		ResearchStation,
	}

	/// One Voronoi cell of the plan, about 150 m across
	[Serializable]
	public class PlanCell
	{
		public int id;
		/// The cell's site, a unit direction in the planet's frame (y the spin axis)
		public float x, y, z;
		public int province = -1;
		public int biome;
		/// Mean and highest land height above the sea (m), mean slope (degrees), share of dry land, wetness 0..1
		public float height, peak, slope, land, wetness;
		/// River samples inside the cell (0: no river), and the largest catchment among them (km²)
		public int river;
		public float flow;
		public bool sea, lake, coast;
		public int band;
		public int claim;
		/// The settlement that owns the cell (its own cells and its farms), else -1
		public int owner = -1;
		public int use;
		/// Rings out from the owning settlement (0 for its own cells)
		public int ring;
		/// A forest or wild cell bordering farms or a settlement: grown with a tended edge
		public bool edge;
		public int[] neighbours;

		public Vec3 Direction => new Vec3(x, y, z);
		public bool Dry => !sea && !lake;
	}

	[Serializable]
	public class PlanProvince
	{
		public int id;
		public string name, lineage, naming;
		public float area;
		public int cells, cities, towns, villages, stations;
	}

	[Serializable]
	public class PlanRiver
	{
		public int id;
		/// Points as unit directions, flattened x, y, z; with the filled ground's height (m) at each
		public float[] points;
		public float[] heights;
		/// Where it ends: "sea", "lake" or "river"
		public string end;
		/// Catchment at its last point (km² of wet ground)
		public float flow;
	}

	[Serializable]
	public class PlanLake
	{
		public int id;
		public float x, y, z;
		public float area;
	}

	[Serializable]
	public class PlanSettlement
	{
		public int id;
		public string name;
		public int kind;
		public int province;
		public int[] cells;
		public float x, y, z;
		/// The landing pad's direction
		public float padX, padY, padZ;
		public string hero;
		/// The station's cell (-1: not on the railway)
		public int station = -1;
		public string stationName;
		public bool elevator;
		/// The cells it gained from the railway: halves of its own cells split by a line, and cells the split brought
		/// between its own (RailCorridorBuilder)
		public int[] railCells = new int[0];

		public SettlementKind Kind => (SettlementKind)kind;
	}

	/// An ancient site: a ruin from the kit library (its kit name, KitCategory.Ruin) on the cell that suits it
	[Serializable]
	public class PlanAncient
	{
		public int id;
		public string name, kit;
		public int province, cell;
		public float x, y, z;
	}

	[Serializable]
	public class PlanRail
	{
		public int id;
		/// "main" (city to city), "line" (a town) or "branch" (a village)
		public string grade;
		public int from, to;
		/// The cells it runs through, and one letter per step between them: S surface, B bridge, T mountain
		/// tunnel, U undersea glass tunnel
		public int[] cells;
		public string kinds;
		public float length;
		/// The line the railway is built along (RailCorridorBuilder): a point every ~10 m as a unit direction in the
		/// planet's frame, flattened x, y, z; the rail's grade at each (m above the sea; a point in the body's frame is
		/// the direction times the radius plus the grade); one letter per step between points, as kinds
		public float[] points;
		public float[] grades;
		public string segs;
		/// The cells this line split, in pairs: the cell that kept its id, then the half made from it (a new id)
		public int[] splits;
	}

	/// A path inside a settlement, in its layout's local metres (x east, y north): a polyline, flattened x, y
	[Serializable]
	public class PlanPath
	{
		public int kind;
		public float width;
		/// 1 a bridge (over water), 2 steps (too steep for wheels), 4 raised (a sky tram)
		public int flags;
		public float[] pts;
	}

	/// A block left between the paths, a convex polygon in the layout's local metres, anticlockwise
	[Serializable]
	public class PlanBlock
	{
		public int cls;
		public float area;
		public float[] pts;
	}

	/// A plot cut from a block, and the kit piece fitted to it: the building's centre (x, y), its front's heading
	/// (degrees anticlockwise from east; the graphs' front is +z), Width along the front, Depth, Storeys and Seed.
	/// piece -1: an open plot (a garden or a court)
	[Serializable]
	public class PlanPlot
	{
		public int block;
		public int piece = -1;
		public float x, y, yaw, w, d;
		public int storeys;
		public int seed;
		public float[] pts;
	}

	/// One settlement's paths, blocks and plots (layers 7 and 8), in its own frame: a local point (x, y) metres is
	/// the direction normalise(O + E x / R + N y / R), O the settlement's centre, E east, N north (LocalFrame)
	[Serializable]
	public class PlanLayout
	{
		public int settlement;
		public string style;
		/// The plaza's or green's centre, local metres
		public float cx, cy;
		public PlanPath[] paths;
		public PlanBlock[] blocks;
		public PlanPlot[] plots;
	}

	/// The whole plan: small data, made once for the whole planet and saved
	[Serializable]
	public class WorldPlan
	{
		public string world;
		public int seed;
		public float radius;
		public float cellSpacing;
		public float elevatorX, elevatorY, elevatorZ;
		public string[] biomeNames, useNames, kindNames;
		public PlanProvince[] provinces;
		public PlanCell[] cells;
		public PlanRiver[] rivers;
		public PlanLake[] lakes;
		public PlanSettlement[] settlements;
		public PlanAncient[] ancients;
		public PlanRail[] rails;
		/// The open line's half width and the margin kept clear past it (m): its corridor is their sum each side
		public float railHalfWidth, railMargin;
		public string[] pathKindNames, blockClassNames, pieceNames;
		public PlanLayout[] layouts;
		public string[] timings;

		public static string[] Names<T>() where T : Enum => Enum.GetNames(typeof(T));
	}

	/// The shared claims map: every builder writes what it takes and reads everyone else's, so a forest knows where
	/// a city starts. A cell is taken once; later builders must look before they claim
	public class ClaimsMap
	{
		private readonly PlanCell[] _cells;

		public ClaimsMap(PlanCell[] cells)
		{
			_cells = cells;
		}

		public bool Free(int cell) => _cells[cell].claim == (int)ClaimKind.None;

		public ClaimKind KindOf(int cell) => (ClaimKind)_cells[cell].claim;

		/// Takes a cell if it's free; false if someone already has it
		public bool Claim(int cell, ClaimKind kind, Use use, int owner = -1, int ring = 0)
		{
			PlanCell c = _cells[cell];
			if (c.claim != (int)ClaimKind.None)
			{
				return false;
			}

			c.claim = (int)kind;
			c.use = (int)use;
			c.owner = owner;
			c.ring = ring;
			return true;
		}

		/// Changes what an already claimed cell is for, keeping its owner (a field ring turned into a quarry)
		public void Redesignate(int cell, ClaimKind kind, Use use)
		{
			_cells[cell].claim = (int)kind;
			_cells[cell].use = (int)use;
		}

		public int Count(ClaimKind kind)
		{
			int n = 0;
			foreach (PlanCell c in _cells)
			{
				if (c.claim == (int)kind)
				{
					n++;
				}
			}

			return n;
		}
	}

	/// What every builder gets: the ground, the cells and the claims map, the seed, and the plan they all fill in
	public class PlanContext
	{
		public GroundField Ground;
		public int Seed;
		public WorldPlan Plan;
		public ClaimsMap Claims;

		/// Per ground sample: the cell it lies in, and its water (0 dry, 1 sea, 2 lake, 3 river)
		public int[] CellOf;
		public byte[] Water;
		/// Per ground sample: the filled height (m), the catchment (m² of wet ground) and the province (-1 sea)
		public float[] Filled;
		public float[] Flow;
		public int[] ProvinceOf;
		/// Per ground sample: the slope (degrees)
		public float[] Slope;
		/// The cells' sites at full precision (the plan stores them as floats, which would move their borders)
		public Vec3[] Sites;
		/// The cells split by a railway, as pairs (the smaller id times 65536 plus the larger): the line, and how far
		/// its curve strays from their shared border (m)
		public Dictionary<long, (int Rail, double Dev)> RailPairs = new Dictionary<long, (int, double)>();
		/// The route cells' sites as the railway planned them, before any was moved by a split
		public Dictionary<int, Vec3> RouteSites;

		public List<string> Log = new List<string>();
		/// Each settlement's cut pieces, from the paths builder to the block builder
		public List<LayoutWork> Layouts = new List<LayoutWork>();

		public PlanCell[] Cells => Plan.cells;

		/// Metres over the ground between two cells' sites
		public double Metres(int a, int b) => Cells[a].Direction.Angle(Cells[b].Direction) * Ground.Radius;

		public double Metres(Vec3 a, Vec3 b) => a.Angle(b) * Ground.Radius;
	}

	/// Small deterministic randomness: hashes rather than a shared generator, so one builder's draws never move another's
	public static class PlanRandom
	{
		public static uint Hash(int a, int b, int c = 0)
		{
			unchecked
			{
				uint h = (uint)a * 0x9E3779B1u;
				h ^= (uint)b * 0x85EBCA77u;
				h = (h << 13) | (h >> 19);
				h ^= (uint)c * 0xC2B2AE3Du;
				h ^= h >> 15;
				h *= 0x2C1B3C6Du;
				h ^= h >> 12;
				h *= 0x297A2D39u;
				h ^= h >> 15;
				return h;
			}
		}

		public static double Unit(int a, int b, int c = 0) => (Hash(a, b, c) & 0xFFFFFF) / 16777216.0;

		/// A smooth value noise over directions, 0..1, at a feature size in metres over a planet of a radius
		public static double Smooth(Vec3 d, double radius, double size, int seed)
		{
			double s = radius / size;
			double px = d.X * s, py = d.Y * s, pz = d.Z * s;
			int ix = (int)Math.Floor(px), iy = (int)Math.Floor(py), iz = (int)Math.Floor(pz);
			double fx = Fade(px - ix), fy = Fade(py - iy), fz = Fade(pz - iz);
			double L(int x, int y, int z) => Unit(x * 73856093 ^ seed, y * 19349663, z * 83492791);
			double x00 = Lerp(L(ix, iy, iz), L(ix + 1, iy, iz), fx);
			double x10 = Lerp(L(ix, iy + 1, iz), L(ix + 1, iy + 1, iz), fx);
			double x01 = Lerp(L(ix, iy, iz + 1), L(ix + 1, iy, iz + 1), fx);
			double x11 = Lerp(L(ix, iy + 1, iz + 1), L(ix + 1, iy + 1, iz + 1), fx);
			return Lerp(Lerp(x00, x10, fy), Lerp(x01, x11, fy), fz);
		}

		private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

		private static double Lerp(double a, double b, double t) => a + (b - a) * t;
	}

	/// A binary heap of indices keyed by cost, smallest first (Unity's .NET has no PriorityQueue)
	public class MinHeap
	{
		private double[] _keys = new double[1024];
		private int[] _items = new int[1024];
		public int Count { get; private set; }

		public void Push(double key, int item)
		{
			if (Count == _keys.Length)
			{
				Array.Resize(ref _keys, Count * 2);
				Array.Resize(ref _items, Count * 2);
			}

			int i = Count++;
			while (i > 0)
			{
				int parent = (i - 1) / 2;
				if (_keys[parent] <= key)
				{
					break;
				}

				_keys[i] = _keys[parent];
				_items[i] = _items[parent];
				i = parent;
			}

			_keys[i] = key;
			_items[i] = item;
		}

		public int Pop(out double key)
		{
			key = _keys[0];
			int top = _items[0];
			Count--;
			double lastKey = _keys[Count];
			int lastItem = _items[Count];
			int i = 0;
			while (true)
			{
				int child = i * 2 + 1;
				if (child >= Count)
				{
					break;
				}

				if (child + 1 < Count && _keys[child + 1] < _keys[child])
				{
					child++;
				}

				if (_keys[child] >= lastKey)
				{
					break;
				}

				_keys[i] = _keys[child];
				_items[i] = _items[child];
				i = child;
			}

			_keys[i] = lastKey;
			_items[i] = lastItem;
			return top;
		}
	}
}
