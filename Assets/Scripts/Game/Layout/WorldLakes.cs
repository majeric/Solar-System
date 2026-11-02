using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// The lakes layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct LakeSettings
	{
		[Tooltip("How deep a filled hollow must be at its deepest to hold water (m): shallower ones are dips the ground keeps")]
		[Range(0.2f, 10)] public float PondDepth;

		[Tooltip("The fewest of the height grid's corners (about 18 m apart) a pond must cover")]
		[Range(1, 100)] public int SmallestPond;

		public static LakeSettings Default => new LakeSettings { PondDepth = 1, SmallestPond = 1 };

		public void Write(BinaryWriter writer)
		{
			writer.Write(PondDepth);
			writer.Write(SmallestPond);
		}

		public static LakeSettings Read(BinaryReader reader)
		{
			return new LakeSettings { PondDepth = reader.ReadSingle(), SmallestPond = reader.ReadInt32() };
		}
	}

	/// One lake or pond: the water's level (m, as the heights are), how deep it is at its deepest, the height grid's
	/// corners under it, and the triangles that touch them (a ring of dry corners round the edge, where the ground rises
	/// through the water) as points on the base surface with their ground heights, so a builder needs nothing else
	public class Lake
	{
		public float surface;
		public float depth;
		public int[] corners;

		/// Each point's corner of the height grid (the same number as the planet's near mesh vertex there: builders take
		/// the drawn vertex's own direction, which at a few corners sits metres from the grid's)
		public int[] pointCorners;
		public Vector3[] points;
		public float[] ground;
		public int[] triangles;
	}

	/// One river's course traced on the height grid: points on the base surface, from a source, a confluence or a lake's
	/// outlet down to where it joins another, reaches a lake or the sea, with its width at each (m); whether it starts
	/// at a spring (a source, not a confluence or an outlet)
	public class RiverCourse
	{
		public Vector3[] points;
		public float[] widths;
		public bool spring;
	}

	/// Lakes and ponds on the height grid itself, not the cells: a hollow a cell or so across is invisible to the cells'
	/// rivers (WorldRivers sees each cell's lowest point, not the rim between it and the next), so a river ran down
	/// into one and back up the far side (Majeric, 2026-10-26: "See how the river goes down the basin and then back
	/// up?"). Water fills a hollow to its lowest rim and spills on from there, so: every corner filled from the sea
	/// inland (priority-flood, Barnes et al. 2014), and where the filled level stands over the ground by more than
	/// PondDepth at the deepest, over enough corners, there is a lake at the level it spills over. The same flood gives
	/// every corner the corner its water goes to (the one it was reached from), so each corner's rain (its cell's
	/// wetness) is passed down and added up, and where enough has gathered (RiverSettings.RiverFrom) there is a river:
	/// courses traced on the grid run into a lake and out at its lowest rim, never over it
	public class WorldLakes
	{
		private const int Magic = 0x4B575048; // "HPWK"
		private const int Version = 5;

		/// A stream's width at its spring (m), where it has gathered almost nothing yet
		private const float SpringWidth = 1;

		/// Water this shallow over a corner (m) doesn't count it in a lake
		private const float Wet = 0.05f;

		public readonly LakeSettings Settings;
		public readonly Lake[] Lakes;
		public readonly RiverCourse[] Rivers;

		public WorldLakes(LakeSettings settings, Lake[] lakes, RiverCourse[] rivers)
		{
			Settings = settings;
			Lakes = lakes;
			Rivers = rivers;
		}

		/// The surface of the lake whose water lies within reach of a point on the base surface, NaN with none
		public float SurfaceAt(Vector3 point, float reach)
		{
			int lake = LakeNear(point, reach);
			return lake >= 0 ? Lakes[lake].surface : float.NaN;
		}

		/// A railway stands where the ground suits it and a lake where its rim holds it, so a cutting can go below a lake's
		/// surface, and the lake's water stood over the rails (Majeric, 2026-11-01: a station under a flat sheet of water).
		/// A cutting below the rim is a lower rim: each lake within a line's earthworks falls to LowerUnderRails below the
		/// lowest track there, drying out altogether if that's under its deepest ground. Lines in bores leave it alone.
		/// Returns how many lakes fell
		public int LowerToRailways(LineEdit[] lines, Corridor[] corridors)
		{
			Dictionary<int, float> lowest = new Dictionary<int, float>();
			for (int k = 0; k < lines.Length; k++)
			{
				LineEdit line = lines[k];
				float[] track = corridors[k].track;
				if (!line.railway || track == null)
				{
					continue;
				}
				for (int i = 0; i < line.points.Length; i++)
				{
					if (line.bore != null && line.bore[i])
					{
						continue;
					}
					int near = LakeNear(line.points[i], Mathf.Clamp(line.half[i] + line.sides[i], RailsReach, WetCell));
					if (near >= 0 && track[i] - LowerUnderRails < Lakes[near].surface && (!lowest.TryGetValue(near, out float low) || track[i] < low))
					{
						lowest[near] = track[i];
					}
				}
			}
			foreach (KeyValuePair<int, float> entry in lowest)
			{
				Lake lake = Lakes[entry.Key];
				float level = entry.Value - LowerUnderRails;
				lake.depth = Mathf.Max(0, lake.depth - (lake.surface - level));
				lake.surface = level;
			}
			wetPoints = null;
			return lowest.Count;
		}

		/// How far under a railway a lake it cuts through stands (m), and how near its water a line counts as through it,
		/// whatever its earthworks (m): the height grid's corners lie 18 m apart, and a line in the water is this near one
		private const float LowerUnderRails = 1, RailsReach = 14;

		/// The lake whose water lies nearest a point on the base surface, within reach (at most WetCell), or -1
		private int LakeNear(Vector3 point, float reach)
		{
			if (wetPoints == null)
			{
				wetPoints = new Dictionary<Vector3Int, List<(Vector3, int)>>();
				for (int l = 0; l < Lakes.Length; l++)
				{
					Lake lake = Lakes[l];
					for (int i = 0; i < lake.points.Length; i++)
					{
						if (lake.ground[i] < lake.surface)
						{
							Vector3Int key = Vector3Int.FloorToInt(lake.points[i] / WetCell);
							if (!wetPoints.TryGetValue(key, out List<(Vector3, int)> list))
							{
								wetPoints[key] = list = new List<(Vector3, int)>();
							}
							list.Add((lake.points[i], l));
						}
					}
				}
			}
			Vector3Int at = Vector3Int.FloorToInt(point / WetCell);
			float nearest = reach;
			int found = -1;
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (wetPoints.TryGetValue(at + new Vector3Int(x, y, z), out List<(Vector3, int)> list))
						{
							foreach ((Vector3 p, int lake) in list)
							{
								float d = (p - point).magnitude;
								if (d < nearest)
								{
									nearest = d;
									found = lake;
								}
							}
						}
					}
				}
			}
			return found;
		}

		private const float WetCell = 30;
		private Dictionary<Vector3Int, List<(Vector3, int)>> wetPoints;

		/// Each lake's water as discs on the base surface, each one just holding the water in one height grid triangle (the
		/// dry corners cut back to where the ground rises through the surface), so the claim follows the real waterline,
		/// not the cells. A lake can hold whole cells, so its middle counts as well as its shore
		public List<(Vector3 centre, float radius)> WaterDiscs()
		{
			List<(Vector3, float)> discs = new List<(Vector3, float)>();
			List<Vector3> water = new List<Vector3>();
			foreach (Lake lake in Lakes)
			{
				for (int t = 0; t + 2 < lake.triangles.Length; t += 3)
				{
					water.Clear();
					for (int k = 0; k < 3; k++)
					{
						int a = lake.triangles[t + k], b = lake.triangles[t + (k + 1) % 3];
						float ga = lake.ground[a] - lake.surface, gb = lake.ground[b] - lake.surface;
						if (ga < 0)
						{
							water.Add(lake.points[a]);
						}
						if (ga < 0 != gb < 0)
						{
							water.Add(Vector3.Lerp(lake.points[a], lake.points[b], ga / (ga - gb)));
						}
					}
					if (water.Count == 0)
					{
						continue;
					}
					Vector3 centre = Vector3.zero;
					foreach (Vector3 p in water)
					{
						centre += p / water.Count;
					}
					float radius = 0;
					foreach (Vector3 p in water)
					{
						radius = Mathf.Max(radius, (p - centre).magnitude);
					}
					discs.Add((centre, radius));
				}
			}
			return discs;
		}

		/// Fills the grid from the sea (corners at or below sea level), keeps the hollows deep and wide enough, and traces
		/// the rivers (each corner's rain its cell's wetness over its share of the planet's area)
		public static WorldLakes Work(WorldHeights heights, float seaLevel, LakeSettings settings, WorldCells cells, WorldClimate climate, RiverSettings rivers)
		{
			float[] filled = Fill(heights, seaLevel, out int[][] incident, out int[] downstream, out int[] order);
			ISurfaceGrid grid = heights.Grid;
			float[] ground = heights.Metres;
			int count = ground.Length;

			// Each wet stretch's corners, joined over the triangles they share
			int[] seen = new int[count];
			List<Lake> lakes = new List<Lake>();
			List<int> corners = new List<int>();
			Stack<int> open = new Stack<int>();
			for (int start = 0; start < count; start++)
			{
				if (seen[start] != 0 || ground[start] <= seaLevel || filled[start] - ground[start] <= Wet)
				{
					continue;
				}
				corners.Clear();
				float deepest = 0;
				float surface = filled[start];
				seen[start] = 1;
				open.Push(start);
				while (open.Count > 0)
				{
					int c = open.Pop();
					corners.Add(c);
					deepest = Mathf.Max(deepest, filled[c] - ground[c]);
					surface = Mathf.Max(surface, filled[c]);
					foreach (int t in incident[c])
					{
						grid.Corners(t, out int a, out int b, out int d);
						for (int k = 0; k < 3; k++)
						{
							int n = k == 0 ? a : k == 1 ? b : d;
							if (seen[n] == 0 && ground[n] > seaLevel && filled[n] - ground[n] > Wet)
							{
								seen[n] = 1;
								open.Push(n);
							}
						}
					}
				}
				if (deepest >= settings.PondDepth && corners.Count >= settings.SmallestPond)
				{
					Lake lake = new Lake { surface = surface, depth = deepest, corners = corners.ToArray() };
					Shape(lake, grid, ground, incident);
					lakes.Add(lake);
				}
			}
			RiverCourse[] courses = Trace(heights, seaLevel, lakes, cells, climate, rivers, downstream, order);
			return new WorldLakes(settings, lakes.ToArray(), courses);
		}

		/// The rivers on the grid: each corner's rain passed down to the corner its water goes to, highest water first;
		/// river corners where enough has gathered (not under a lake); courses from each source, confluence and lake
		/// outlet down to the next confluence, a lake or the sea
		private static RiverCourse[] Trace(WorldHeights heights, float seaLevel, List<Lake> lakes, WorldCells cells, WorldClimate climate, RiverSettings settings,
			int[] downstream, int[] order)
		{
			ISurfaceGrid grid = heights.Grid;
			float[] ground = heights.Metres;
			int count = ground.Length;
			float radius = grid.Place(0, 0).magnitude;
			float hectares = 4 * Mathf.PI * radius * radius / count / 10000;
			float seedRadius = cells.Seeds[0].magnitude;
			cells.CellAt(Vector3.up * seedRadius);
			float[] flow = new float[count];
			System.Threading.Tasks.Parallel.For(0, count, c =>
			{
				flow[c] = ground[c] > seaLevel ? hectares * climate.Wetness[cells.CellAt(grid.Place(c, 0).normalized * seedRadius)] : 0;
			});
			for (int i = order.Length - 1; i >= 0; i--)
			{
				int c = order[i];
				if (downstream[c] >= 0)
				{
					flow[downstream[c]] += flow[c];
				}
			}
			bool[] lake = new bool[count];
			foreach (Lake l in lakes)
			{
				foreach (int c in l.corners)
				{
					lake[c] = true;
				}
			}
			bool[] river = new bool[count];
			for (int c = 0; c < count; c++)
			{
				river[c] = flow[c] >= settings.RiverFrom && !lake[c] && ground[c] > seaLevel;
			}
			Headwaters(river, lake, flow, downstream);
			LeaveOutShort(river, lake, downstream, grid, settings.ShortestRiver);
			// How many rivers feed each corner, and whether a lake spills into it (its outlet)
			int[] feeders = new int[count];
			bool[] outlet = new bool[count];
			for (int c = 0; c < count; c++)
			{
				int next = downstream[c];
				if (next < 0)
				{
					continue;
				}
				if (river[c])
				{
					feeders[next]++;
				}
				if (lake[c] && !lake[next])
				{
					outlet[next] = true;
				}
			}
			List<RiverCourse> courses = new List<RiverCourse>();
			List<Vector3> points = new List<Vector3>();
			List<float> widths = new List<float>();
			for (int start = 0; start < count; start++)
			{
				if (!river[start] || (feeders[start] == 1 && !outlet[start]))
				{
					continue;
				}
				points.Clear();
				widths.Clear();
				int here = start;
				while (true)
				{
					points.Add(grid.Place(here, 0));
					widths.Add(Mathf.Max(SpringWidth, settings.SourceWidth * Mathf.Sqrt(flow[here] / settings.RiverFrom)));
					int next = downstream[here];
					if (next < 0)
					{
						break;
					}
					// Ends where it joins another, reaches a lake or the sea (that point its last), or a lake's outlet below
					bool ends = !river[next] || feeders[next] != 1 || outlet[next];
					if (ends)
					{
						points.Add(grid.Place(next, 0));
						widths.Add(widths[widths.Count - 1]);
						break;
					}
					here = next;
				}
				if (points.Count >= 2)
				{
					courses.Add(new RiverCourse { points = points.ToArray(), widths = widths.ToArray(), spring = feeders[start] == 0 && !outlet[start] });
				}
			}
			return courses.ToArray();
		}

		/// Each river carried up from where enough water has gathered to the high ground it drains (Majeric, 2026-10-28:
		/// rivers "just start, so they look odd"): from every source, uphill along the corner sending it the most water,
		/// until no corner drains into it (a peak or a ridge) or a lake's water is reached
		private static void Headwaters(bool[] river, bool[] lake, float[] flow, int[] downstream)
		{
			int count = river.Length;
			int[] mainFeeder = new int[count];
			bool[] fed = new bool[count];
			for (int c = 0; c < count; c++)
			{
				mainFeeder[c] = -1;
			}
			for (int c = 0; c < count; c++)
			{
				int next = downstream[c];
				if (next < 0)
				{
					continue;
				}
				if (mainFeeder[next] < 0 || flow[c] > flow[mainFeeder[next]])
				{
					mainFeeder[next] = c;
				}
				fed[next] |= river[c];
			}
			for (int c = 0; c < count; c++)
			{
				if (!river[c] || fed[c])
				{
					continue;
				}
				for (int up = mainFeeder[c]; up >= 0 && !river[up] && !lake[up]; up = mainFeeder[up])
				{
					river[up] = true;
				}
			}
		}

		/// Branches shorter than the shortest river kept, from their spring to where they join another, reach a lake or
		/// the sea, left out; again until none are, as two short branches gone can leave a short stem with no spring
		private static void LeaveOutShort(bool[] river, bool[] lake, int[] downstream, ISurfaceGrid grid, float shortest)
		{
			int count = river.Length;
			int[] feeders = new int[count];
			bool[] outlet = new bool[count];
			for (int c = 0; c < count; c++)
			{
				if (lake[c] && downstream[c] >= 0 && !lake[downstream[c]])
				{
					outlet[downstream[c]] = true;
				}
			}
			List<int> branch = new List<int>();
			for (int pass = 0; pass < 10 && shortest > 0; pass++)
			{
				System.Array.Clear(feeders, 0, count);
				for (int c = 0; c < count; c++)
				{
					if (river[c] && downstream[c] >= 0)
					{
						feeders[downstream[c]]++;
					}
				}
				bool changed = false;
				for (int start = 0; start < count; start++)
				{
					// A spring: a river corner nothing feeds and no lake spills into
					if (!river[start] || feeders[start] != 0 || outlet[start])
					{
						continue;
					}
					branch.Clear();
					float length = 0;
					int here = start;
					while (true)
					{
						branch.Add(here);
						int next = downstream[here];
						if (next < 0)
						{
							break;
						}
						length += Vector3.Distance(grid.Place(here, 0), grid.Place(next, 0));
						if (!river[next] || feeders[next] != 1 || length >= shortest)
						{
							break;
						}
						here = next;
					}
					if (length < shortest)
					{
						foreach (int c in branch)
						{
							river[c] = false;
						}
						changed = true;
					}
				}
				if (!changed)
				{
					break;
				}
			}
		}

		/// A lake's triangles, every one touching a corner under it, its corners numbered afresh
		private static void Shape(Lake lake, ISurfaceGrid grid, float[] ground, int[][] incident)
		{
			HashSet<int> triangles = new HashSet<int>();
			foreach (int c in lake.corners)
			{
				triangles.UnionWith(incident[c]);
			}
			Dictionary<int, int> index = new Dictionary<int, int>();
			List<Vector3> points = new List<Vector3>();
			List<float> heights = new List<float>();
			List<int> pointCorners = new List<int>();
			List<int> corners = new List<int>();
			foreach (int t in triangles)
			{
				grid.Corners(t, out int a, out int b, out int c);
				for (int k = 0; k < 3; k++)
				{
					int corner = k == 0 ? a : k == 1 ? b : c;
					if (!index.TryGetValue(corner, out int i))
					{
						i = index[corner] = points.Count;
						points.Add(grid.Place(corner, 0));
						heights.Add(ground[corner]);
						pointCorners.Add(corner);
					}
					corners.Add(i);
				}
			}
			lake.points = points.ToArray();
			lake.ground = heights.ToArray();
			lake.pointCorners = pointCorners.ToArray();
			lake.triangles = corners.ToArray();
		}

		/// Priority-flood: the sea's corners first, then always the lowest corner reached, each raised to the level of
		/// the corner it was reached from if it is lower. What comes out is the water's level everywhere: the ground,
		/// or a filled hollow's surface over it. Also each corner's triangles, for walking the grid
		public static float[] Fill(WorldHeights heights, float seaLevel, out int[][] incident, out int[] downstream, out int[] order)
		{
			ISurfaceGrid grid = heights.Grid;
			float[] ground = heights.Metres;
			int count = ground.Length;
			incident = Incident(grid);
			float[] filled = new float[count];
			bool[] done = new bool[count];
			downstream = new int[count];
			order = new int[count];
			int popped = 0;
			MinHeap heap = new MinHeap(count);
			int lowest = 0;
			for (int c = 0; c < count; c++)
			{
				downstream[c] = -1;
				lowest = ground[c] < ground[lowest] ? c : lowest;
				if (ground[c] <= seaLevel)
				{
					filled[c] = seaLevel;
					done[c] = true;
					heap.Push(seaLevel, c);
				}
			}
			if (heap.Count == 0)
			{
				// No sea: drain from the lowest corner
				filled[lowest] = ground[lowest];
				done[lowest] = true;
				heap.Push(ground[lowest], lowest);
			}
			while (heap.Count > 0)
			{
				int c = heap.Pop(out float level);
				order[popped++] = c;
				foreach (int t in incident[c])
				{
					grid.Corners(t, out int a, out int b, out int d);
					for (int k = 0; k < 3; k++)
					{
						int n = k == 0 ? a : k == 1 ? b : d;
						if (done[n])
						{
							continue;
						}
						done[n] = true;
						downstream[n] = c;
						filled[n] = Mathf.Max(ground[n], level);
						heap.Push(filled[n], n);
					}
				}
			}
			return filled;
		}

		/// Each corner's triangles
		private static int[][] Incident(ISurfaceGrid grid)
		{
			int[] degree = new int[grid.CornerCount];
			for (int t = 0; t < grid.TriangleCount; t++)
			{
				grid.Corners(t, out int a, out int b, out int c);
				degree[a]++;
				degree[b]++;
				degree[c]++;
			}
			int[][] incident = new int[grid.CornerCount][];
			for (int c = 0; c < incident.Length; c++)
			{
				incident[c] = new int[degree[c]];
				degree[c] = 0;
			}
			for (int t = 0; t < grid.TriangleCount; t++)
			{
				grid.Corners(t, out int a, out int b, out int c);
				incident[a][degree[a]++] = t;
				incident[b][degree[b]++] = t;
				incident[c][degree[c]++] = t;
			}
			return incident;
		}

		/// A binary heap of corners by level, lowest first
		private class MinHeap
		{
			private readonly float[] keys;
			private readonly int[] items;

			public int Count { get; private set; }

			public MinHeap(int capacity)
			{
				keys = new float[capacity];
				items = new int[capacity];
			}

			public void Push(float key, int item)
			{
				int i = Count++;
				while (i > 0)
				{
					int parent = (i - 1) / 2;
					if (keys[parent] <= key)
					{
						break;
					}
					keys[i] = keys[parent];
					items[i] = items[parent];
					i = parent;
				}
				keys[i] = key;
				items[i] = item;
			}

			public int Pop(out float key)
			{
				int top = items[0];
				key = keys[0];
				float lastKey = keys[--Count];
				int lastItem = items[Count];
				int i = 0;
				while (true)
				{
					int child = i * 2 + 1;
					if (child >= Count)
					{
						break;
					}
					if (child + 1 < Count && keys[child + 1] < keys[child])
					{
						child++;
					}
					if (keys[child] >= lastKey)
					{
						break;
					}
					keys[i] = keys[child];
					items[i] = items[child];
					i = child;
				}
				keys[i] = lastKey;
				items[i] = lastItem;
				return top;
			}
		}

		/// Lakes deeper than a depth (m), the rest being ponds
		public int Deeper(float depth)
		{
			int deeper = 0;
			foreach (Lake lake in Lakes)
			{
				deeper += lake.depth >= depth ? 1 : 0;
			}
			return deeper;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			Settings.Write(writer);
			writer.Write(Lakes.Length);
			foreach (Lake lake in Lakes)
			{
				writer.Write(lake.surface);
				writer.Write(lake.depth);
				writer.Write(lake.corners.Length);
				foreach (int c in lake.corners)
				{
					writer.Write(c);
				}
				writer.Write(lake.points.Length);
				for (int i = 0; i < lake.points.Length; i++)
				{
					writer.Write(lake.points[i].x);
					writer.Write(lake.points[i].y);
					writer.Write(lake.points[i].z);
					writer.Write(lake.ground[i]);
					writer.Write(lake.pointCorners[i]);
				}
				writer.Write(lake.triangles.Length);
				foreach (int i in lake.triangles)
				{
					writer.Write(i);
				}
			}
			writer.Write(Rivers.Length);
			foreach (RiverCourse course in Rivers)
			{
				writer.Write(course.points.Length);
				for (int i = 0; i < course.points.Length; i++)
				{
					writer.Write(course.points[i].x);
					writer.Write(course.points[i].y);
					writer.Write(course.points[i].z);
					writer.Write(course.widths[i]);
				}
				writer.Write(course.spring);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldLakes FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world lakes file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world lakes version {version}, expected {Version}: find them again");
			}
			LakeSettings settings = LakeSettings.Read(reader);
			Lake[] lakes = new Lake[reader.ReadInt32()];
			for (int i = 0; i < lakes.Length; i++)
			{
				Lake lake = new Lake { surface = reader.ReadSingle(), depth = reader.ReadSingle() };
				lake.corners = new int[reader.ReadInt32()];
				for (int c = 0; c < lake.corners.Length; c++)
				{
					lake.corners[c] = reader.ReadInt32();
				}
				int points = reader.ReadInt32();
				lake.points = new Vector3[points];
				lake.ground = new float[points];
				lake.pointCorners = new int[points];
				for (int p = 0; p < points; p++)
				{
					lake.points[p] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
					lake.ground[p] = reader.ReadSingle();
					lake.pointCorners[p] = reader.ReadInt32();
				}
				lake.triangles = new int[reader.ReadInt32()];
				for (int t = 0; t < lake.triangles.Length; t++)
				{
					lake.triangles[t] = reader.ReadInt32();
				}
				lakes[i] = lake;
			}
			RiverCourse[] rivers = new RiverCourse[reader.ReadInt32()];
			for (int r = 0; r < rivers.Length; r++)
			{
				int n = reader.ReadInt32();
				RiverCourse course = new RiverCourse { points = new Vector3[n], widths = new float[n] };
				for (int i = 0; i < n; i++)
				{
					course.points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
					course.widths[i] = reader.ReadSingle();
				}
				course.spring = reader.ReadBoolean();
				rivers[r] = course;
			}
			return new WorldLakes(settings, lakes, rivers);
		}
	}
}
