using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// One cell as a wood across cells sees it, made once and shared by every cell near it: what can grow here and where
	public class WoodField
	{
		public CellPlan plan;

		/// The planted cells beside it, so that a crown past the edge is asked of the cell that holds it
		public readonly List<CellPlan> around = new List<CellPlan>();

		public WoodGround ground;
		public Vector3[] directions;
		public WoodRecipe recipe;

		/// A wood's own cell, rather than one that took a wood in
		public bool wood;

		/// Which of an accepting cell's edges a wood comes in by
		public bool[] open;

		/// The points that can grow: each one's number, spot in the cell's frame, place on the body, ground (m) and share of the
		/// wood's chance of a first tree
		public readonly List<int> ids = new List<int>();
		public readonly List<Vector2> spots = new List<Vector2>();
		public readonly List<Vector3> world = new List<Vector3>();
		public readonly List<float> metres = new List<float>();
		public readonly List<float> firsts = new List<float>();

		/// How long working out the points took (ms)
		public double ms;
	}

	/// One cell's result, with what it cost
	public class WoodCellPlan
	{
		public List<WoodPlant> plants;
		public int points;
		public double ms;
		public ulong hash;
	}

	/// Woods that run across cells (Majeric, 2026-11-02: "Woods shouldn't be limited by cells"): Kerr's seeding alone, with a
	/// fixed reach. Each point's draws come from its own number and the rounds are fixed, with no cover counted, so nothing can
	/// pass from further off than rounds times the seed radius. A cell seeds over itself and that margin and keeps its own
	/// points, so its plants are the same whichever cell streams in first, and no cell needs another's result. Adjacent cells
	/// negotiate from what's baked (Accepts, Open), and every point is asked of the cell that holds it (WoodStands.ClearAcross).
	/// Through the shared hosts, for either world. Worked out on workers
	public class WoodSeeding
	{
		/// The woods planted this way so far, every cell of each: the first wood, until Majeric has looked at it
		private static readonly int[] Trial = { 1712, 1767, 1856 };

		/// A point's number is its cell's times this plus its place in the lattice
		private const int PointsInCell = 16384;

		private const int Seed = 1303;

		/// The share of first trees a wood's own cell keeps even where the wave opens it, so no cell of a wood stands empty
		private const float HeartShare = 0.4f;

		/// How many seedlings within a gap mark a tree deep in the wood, and how few one at its edge
		private const int DeepCrowd = 4, EdgeCrowd = 2;

		private readonly WorldCells cells;
		private readonly WorldLandUse landUse;
		private readonly ClaimRules rules;
		private readonly HashSet<int> woods = new HashSet<int>();
		private readonly HashSet<int> accepting = new HashSet<int>();
		private readonly float widestGap;

		/// Set for a second run: the cells near are taken the other way round, which must change nothing
		public bool Backwards;

		/// Each cell's latest plan, for a report and for comparing two orders
		public readonly ConcurrentDictionary<int, WoodCellPlan> Planned = new ConcurrentDictionary<int, WoodCellPlan>();

		public WoodSeeding(WorldCells cells, WorldCover cover, WorldLandUse landUse, ClaimRules rules)
		{
			this.cells = cells;
			this.landUse = landUse;
			this.rules = rules;
			foreach (int cell in Trial)
			{
				if (cell < cells.Count && WoodRecipes.Holds(landUse.Uses[cell], cover.Covers[cell]))
				{
					woods.Add(cell);
				}
			}
			foreach (int cell in woods)
			{
				widestGap = Mathf.Max(widestGap, WoodRecipes.For(landUse.Uses[cell], cover.Covers[cell], HumbleAbode.ClimateBand.Temperate, landUse.Reach[cell])?.spacing ?? 0);
				for (int k = 0; k < cells.CornerCount(cell); k++)
				{
					int neighbour = cells.Neighbour(cell, k);
					if (!woods.Contains(neighbour) && Accepts(landUse.Uses[neighbour]))
					{
						accepting.Add(neighbour);
					}
				}
			}
		}

		/// Which cells take a wood in (Majeric, 2026-11-02): rough pasture and the wild. Worked land, settlements, Energy gardens,
		/// rock and water don't, and pasture doesn't
		private static bool Accepts(LandUse use) => use == LandUse.RoughPasture || use == LandUse.Wild;

		/// Whether a wood passes an edge. A hedge, a wall or a fence stops one, as a deliberate boundary (Majeric, 2026-11-02), and
		/// so does whatever else an edge comes to be until it says otherwise; a wood stands both sides of a lane
		private static bool Open(EdgeKind kind) => kind == EdgeKind.None || kind == EdgeKind.Lane;

		/// Whether this planner plants a cell
		public bool Plants(int cell) => woods.Contains(cell) || accepting.Contains(cell);

		/// How far past a cell can change it (m): the seed's reach, then thinning's
		private float Margin => LiveTuning.Woods.rounds * LiveTuning.Woods.seedRadius + LiveTuning.Woods.thinningPasses * 2 * widestGap * LiveTuning.Woods.closeness;

		private float Radius(int cell)
		{
			float radius = 0;
			for (int k = 0; k < cells.CornerCount(cell); k++)
			{
				radius = Mathf.Max(radius, (cells.Corner(cell, k) - cells.Seeds[cell]).magnitude);
			}
			return radius;
		}

		/// The planted cells that can reach a cell, itself among them. From baked data alone
		public List<int> Near(int cell)
		{
			float reach = Radius(cell) + Margin;
			List<int> near = new List<int>();
			HashSet<int> seen = new HashSet<int> { cell };
			Queue<int> open = new Queue<int>();
			open.Enqueue(cell);
			while (open.Count > 0)
			{
				int c = open.Dequeue();
				if (Plants(c))
				{
					near.Add(c);
				}
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (seen.Add(n) && Vector3.Distance(cells.Seeds[cell], cells.Seeds[n]) - Radius(n) <= reach)
					{
						open.Enqueue(n);
					}
				}
			}
			near.Sort();
			if (Backwards)
			{
				near.Reverse();
			}
			return near;
		}

		/// A cell's plan, its neighbours' and its lattice, on a worker. reader: locked here, as the streamers share it
		public WoodField Read(int cell, CellPack.Reader reader)
		{
			WoodField field = new WoodField { wood = woods.Contains(cell) };
			lock (reader)
			{
				field.plan = reader.Read(cell);
				foreach (int neighbour in field.plan.neighbours)
				{
					if (Plants(neighbour))
					{
						field.around.Add(reader.Read(neighbour));
					}
				}
			}
			EnergyGardens.Gather(field.plan);
			field.around.ForEach(EnergyGardens.Gather);
			// (a wood spreading into a farmed cell keeps out of its farmyards)
			FarmPlanner.Yards(field.plan);
			field.around.ForEach(FarmPlanner.Yards);
			field.recipe = field.wood ? RecipeOf(field.plan) : Taken(field);
			field.ground = WoodGround.Over(field.plan);
			field.directions = new Vector3[field.ground.Points.Count];
			for (int i = 0; i < field.directions.Length; i++)
			{
				field.directions[i] = field.plan.surface.Foot(field.plan.ToWorld(field.ground.Points[i]));
			}
			return field;
		}

		private WoodRecipe RecipeOf(CellPlan plan) => WoodRecipes.For(plan.use, plan.cover, plan.band, landUse.Reach[plan.cell]);

		/// An accepting cell's way in: which edges a wood comes by, and the recipe of the wood it takes, the lowest cell's if two
		/// meet. Null if every way in is stopped
		private WoodRecipe Taken(WoodField field)
		{
			CellPlan plan = field.plan;
			field.open = new bool[plan.corners.Length];
			CellPlan donor = null;
			for (int k = 0; k < field.open.Length; k++)
			{
				int neighbour = plan.neighbours[k];
				field.open[k] = woods.Contains(neighbour) && Open(plan.edges[k]);
				if (field.open[k] && (donor == null || neighbour < donor.cell))
				{
					donor = field.around.Find(other => other.cell == neighbour);
				}
			}
			return donor != null ? RecipeOf(donor) : null;
		}

		/// Works out which of a cell's points can grow, once its ground is read. Whatever a point's answer rests on is in the
		/// plans and the heights, never in what's already built
		public void Settle(WoodField field, float seaRadius)
		{
			if (field.recipe == null)
			{
				return;
			}
			Stopwatch clock = Stopwatch.StartNew();
			WoodGround ground = field.ground;
			CellPlan plan = field.plan;
			float sea = seaRadius + (field.recipe.shoreline ? WoodStands.ShoreSea : WoodStands.DrySea);
			for (int i = 0; i < ground.Points.Count; i++)
			{
				Vector2 spot = Scattered(field, i);
				float into = field.wood ? 1 : InBand(plan, field.open, spot);
				if (into > 0 && ground.At(spot) > sea && ground.Slope(spot) < WoodStands.SteepestTree && OffEdges(field, spot) && WoodStands.ClearAcross(plan, spot, rules, field.around))
				{
					Vector3 world = plan.ToWorld(spot);
					field.ids.Add(plan.cell * PointsInCell + i);
					field.spots.Add(spot);
					field.world.Add(world);
					field.metres.Add(ground.Between(spot));
					field.firsts.Add(field.wood ? Mathf.Lerp(HeartShare, 1, Thick(world)) : into * Thick(world));
				}
			}
			field.ms = clock.Elapsed.TotalMilliseconds;
		}

		/// A lattice point moved up to two steps by seed so no rows read from above, kept where it is if that would leave the cell
		private static Vector2 Scattered(WoodField field, int i)
		{
			int cell = field.plan.cell;
			Vector2 point = field.ground.Points[i];
			Vector2 spot = point + new Vector2(WoodStands.Hash(cell, 80, i) - 0.5f, WoodStands.Hash(cell, 81, i) - 0.5f) * (WoodGround.Step * 2);
			return WorldStreets.Inside(field.plan.corners, spot) && !float.IsNaN(field.ground.At(spot)) ? spot : point;
		}

		/// Whether a point keeps off the cell's edges: nothing to keep off a plain edge between planted cells, a crown's width
		/// from a lane, a hedge, a wall, or a cell that refuses
		private bool OffEdges(WoodField field, Vector2 p)
		{
			CellPlan plan = field.plan;
			for (int k = 0; k < plan.corners.Length; k++)
			{
				bool plain = plan.edges[k] == EdgeKind.None && Plants(plan.neighbours[k]);
				if (!plain && ClaimRules.Distance(p, plan.corners[k], plan.corners[(k + 1) % plan.corners.Length], out float _) < WoodStands.EdgeMargin)
				{
					return false;
				}
			}
			return true;
		}

		/// How far a point of an accepting cell is from the end of the band in from a way in, a distance that wanders along the
		/// wood's edge: near 1 at the way in, 0 at the band's end and past it
		private static float InBand(CellPlan plan, bool[] open, Vector2 p)
		{
			float nearest = float.PositiveInfinity;
			for (int k = 0; k < open.Length; k++)
			{
				if (open[k])
				{
					nearest = Mathf.Min(nearest, ClaimRules.Distance(p, plan.corners[k], plan.corners[(k + 1) % plan.corners.Length], out float _));
				}
			}
			LiveTuning.SeededWoods tuned = LiveTuning.Woods;
			return 1 - nearest / Mathf.Max(1, Mathf.Lerp(tuned.bandLeast, tuned.bandMost, Wander(plan.ToWorld(p))));
		}

		/// Whether a point of a cell lies in the band a wood spreading in takes, by Settle's own test (InBand), for what plants the
		/// cell's open ground (WildPlanting) to give way to it; never, in a cell no wood spreads into. reader: for the neighbours
		public static System.Func<Vector2, bool> WoodBand(CellPlan plan, CellPack.Reader reader)
		{
			if (!Accepts(plan.use))
			{
				return _ => false;
			}
			bool[] open = new bool[plan.corners.Length];
			bool any = false;
			for (int k = 0; k < open.Length; k++)
			{
				int neighbour = plan.neighbours[k];
				if (neighbour >= 0 && Open(plan.edges[k]))
				{
					CellPlan other = reader.Read(neighbour);
					open[k] = WoodRecipes.Holds(other.use, other.cover);
					any |= open[k];
				}
			}
			return any ? p => InBand(plan, open, p) > 0 : _ => false;
		}

		/// Where a wood thickens and where it opens into glades and bays, over the body and not the cells, so its outline is its own:
		/// a chance of first trees from nothing to all of it, on waves of three sizes
		private static float Thick(Vector3 point)
		{
			float wave = (Mathf.Sin((point.x * 0.8f + point.y * 0.5f) / 29) + Mathf.Sin((point.z * 0.9f - point.x * 0.4f) / 19) + Mathf.Sin((point.y * 0.7f + point.z * 0.6f) / 12)) / 6 + 0.5f;
			float glades = LiveTuning.Woods.glades;
			return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(glades, glades + 0.2f, wave));
		}

		/// A slow wave over the body, 0 to 1, from the place alone, so it runs on unbroken from cell to cell
		private static float Wander(Vector3 point)
		{
			const float Across = 1f / 45;
			return 0.5f + 0.25f * Mathf.Sin((point.x + point.y * 0.6f) * Across) + 0.25f * Mathf.Sin((point.z - point.y * 0.8f) * Across * 0.7f);
		}

		/// A cell's plants: the seeding over the cell and its margin, thinned, and its own kept. The points are taken in order of
		/// number, whatever order the cells came in, so the sums come out the same to the last bit in every cell's run
		public List<WoodPlant> Plan(int cell, Dictionary<int, WoodField> near)
		{
			Stopwatch clock = Stopwatch.StartNew();
			LiveTuning.SeededWoods tuned = LiveTuning.Woods;
			WoodField own = near[cell];
			float margin = Margin + 1;
			List<(int id, WoodField field, int index)> points = new List<(int, WoodField, int)>();
			foreach (WoodField field in near.Values)
			{
				for (int i = 0; i < field.ids.Count; i++)
				{
					if (field == own || Within(own.plan, field.world[i], margin))
					{
						points.Add((field.ids[i], field, i));
					}
				}
			}
			points.Sort((a, b) => a.id.CompareTo(b.id));
			int count = points.Count;
			Vector3[] at = new Vector3[count];
			int[] ids = new int[count];
			float[] first = new float[count], gaps = new float[count];
			float firstChance = tuned.firstPerHectare * WoodGround.Step * WoodGround.Step / 10000;
			for (int i = 0; i < count; i++)
			{
				(int id, WoodField field, int index) = points[i];
				at[i] = field.world[index];
				ids[i] = id;
				first[i] = firstChance * field.firsts[index];
				gaps[i] = field.recipe.spacing * tuned.closeness;
			}
			int[] rounds = KerrSeedingNode.GrowLocal(at, ids, first, tuned.seedRadius, tuned.seedStrength, tuned.seedDecay, tuned.rounds, Seed);
			bool[] stands = Thin(at, ids, rounds, gaps, tuned.thinningPasses, out int[] crowds);
			List<WoodPlant> plants = new List<WoodPlant>();
			for (int i = 0; i < count; i++)
			{
				if (stands[i] && points[i].field == own)
				{
					Plant(plants, own, points[i].index, rounds[i], tuned, crowds[i]);
				}
			}
			Planned[cell] = new WoodCellPlan { plants = plants, points = count, ms = clock.Elapsed.TotalMilliseconds, hash = Sum(plants) };
			return plants;
		}

		/// Whether a point of the body is within a distance of a cell's outline
		private static bool Within(CellPlan plan, Vector3 point, float distance)
		{
			Vector2 p = plan.ToLocal(point);
			for (int k = 0; k < plan.corners.Length; k++)
			{
				if (ClaimRules.Distance(p, plan.corners[k], plan.corners[(k + 1) % plan.corners.Length], out float _) <= distance)
				{
					return true;
				}
			}
			return WorldStreets.Inside(plan.corners, p);
		}

		/// How crowded a seedling stood says where it is: deep in the wood a tree at full height, shorter towards the edge. At the
		/// tended edge the last seedlings are shrubs, where a recipe has any, and one out alone on the open ground is left out
		private static void Plant(List<WoodPlant> plants, WoodField field, int point, int round, LiveTuning.SeededWoods tuned, int crowd)
		{
			int cell = field.plan.cell;
			WoodRecipe recipe = field.recipe;
			int number = field.ids[point] - cell * PointsInCell;
			if (recipe.edge != null && round >= tuned.rounds - 2 && crowd <= EdgeCrowd)
			{
				if (crowd == 0)
				{
					return;
				}
				WoodStands.Add(plants, cell, number, recipe.edge, field.spots[point], recipe.edgeScale, false);
			}
			else
			{
				WoodStands.Add(plants, cell, number, recipe.trees, field.spots[point], Mathf.Lerp(WoodStands.EdgeTree, tuned.deepHeight, Mathf.Clamp01(crowd / (float)DeepCrowd)), true);
			}
			WoodPlant plant = plants[plants.Count - 1];
			plant.metres = field.metres[point];
			plants[plants.Count - 1] = plant;
		}

		/// Thinning to the species' spacing, in passes: a seedling stands if none earlier that's still in the running is within
		/// the gap, and those then too close to one standing are out. Each pass only looks a gap or two away, so a cell can
		/// do this in its margin and agree with its neighbour, as thinning one by one down a list can't. crowds: how many
		/// seedlings stood within the gap of each before thinning
		private static bool[] Thin(Vector3[] at, int[] ids, int[] rounds, float[] gaps, int passes, out int[] crowds)
		{
			int count = at.Length;
			crowds = new int[count];
			float box = 1;
			foreach (float gap in gaps)
			{
				box = Mathf.Max(box, gap);
			}
			Dictionary<Vector3Int, List<int>> boxes = new Dictionary<Vector3Int, List<int>>();
			for (int i = 0; i < count; i++)
			{
				if (rounds[i] >= 0)
				{
					Vector3Int key = Vector3Int.FloorToInt(at[i] / box);
					if (!boxes.TryGetValue(key, out List<int> list))
					{
						boxes[key] = list = new List<int>();
					}
					list.Add(i);
				}
			}
			List<int>[] close = new List<int>[count];
			float[] draws = new float[count];
			bool[] waiting = new bool[count], stands = new bool[count];
			for (int i = 0; i < count; i++)
			{
				if (rounds[i] < 0)
				{
					continue;
				}
				waiting[i] = true;
				draws[i] = GeoRandom.Value(ids[i], Seed, 7);
				close[i] = new List<int>();
				Vector3Int key = Vector3Int.FloorToInt(at[i] / box);
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							if (boxes.TryGetValue(key + new Vector3Int(x, y, z), out List<int> list))
							{
								foreach (int j in list)
								{
									float gap = Mathf.Max(gaps[i], gaps[j]);
									if (j != i && (at[j] - at[i]).sqrMagnitude < gap * gap)
									{
										close[i].Add(j);
									}
								}
							}
						}
					}
				}
				crowds[i] = close[i].Count;
			}
			bool Earlier(int a, int b) => rounds[a] != rounds[b] ? rounds[a] < rounds[b] : draws[a] != draws[b] ? draws[a] < draws[b] : ids[a] < ids[b];
			for (int pass = 0; pass < passes; pass++)
			{
				List<int> standing = new List<int>();
				for (int i = 0; i < count; i++)
				{
					if (waiting[i])
					{
						int seedling = i;
						if (!close[i].Exists(j => waiting[j] && Earlier(j, seedling)))
						{
							standing.Add(i);
						}
					}
				}
				foreach (int i in standing)
				{
					stands[i] = true;
					waiting[i] = false;
				}
				foreach (int i in standing)
				{
					foreach (int j in close[i])
					{
						waiting[j] = false;
					}
				}
			}
			return stands;
		}

		/// FNV-1a over what a cell's plants are, exactly, to compare two orders
		private static ulong Sum(List<WoodPlant> plants)
		{
			ulong sum = 14695981039346656037;
			void Add(int bits) => sum = (sum ^ (uint)bits) * 1099511628211;
			foreach (WoodPlant plant in plants)
			{
				Add(plant.model.Length);
				Add(plant.model[plant.model.Length - 1]);
				Add(System.BitConverter.SingleToInt32Bits(plant.at.x));
				Add(System.BitConverter.SingleToInt32Bits(plant.at.y));
				Add(System.BitConverter.SingleToInt32Bits(plant.height));
				Add(System.BitConverter.SingleToInt32Bits(plant.yaw));
				Add(System.BitConverter.SingleToInt32Bits(plant.metres));
			}
			return sum;
		}
	}
}
