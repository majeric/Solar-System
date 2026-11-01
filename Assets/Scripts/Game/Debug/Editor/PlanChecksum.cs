using System;
using System.Collections.Generic;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Layout;
using UnityEditor;
using UnityEngine;

/// A checksum of what Humble Abode's streamers plan, cell by cell, in edit mode (docs/shared-builder-plan.md): the streamers
/// have no baked file to compare, so this is what shows their planning didn't change. For every cell it runs the planners
/// the streamers run at load and hashes the result, exactly, bit for bit: the ways, walls and rails (LayoutEdges.Prepare),
/// the strips laid from a neighbour, one shared list of laid ways as in play (NeighbourStrips), the rivers' runs, beds and
/// things (LayoutRivers), the wood's plants (WoodStands.Plan), and the ground's edits at a grid of points, from the cell's plan
/// (CellPlan.EditedHeight) and from the whole world's (LayoutGround.Edit). What they're given stays fixed: the baked files,
/// and the baked heights in place of the GPU's. It changes nothing in the world, and the private planners are reached by
/// reflection so that their files needn't change for it. Run it with `python tools/plan-checksum.py`, which compares runs.
///
/// Not covered: LayoutCellGround's lattice and the rivers' lake beds and meeting of lakes, which need the planet's near mesh;
/// the ground's GPU heights; and building, as against planning.
public static class PlanChecksum
{
	private const string Body = "Humble Abode";
	private const string LayoutFolder = "Assets/Generated/Layout/" + Body;
	private const string Folder = "Snapshots/plan-checksum";
	private const string ResultFile = "Temp/plan-checksum.txt";

	/// A run stops itself after this long (s), files shut, whatever it has done: it must never outlive tools/plan-checksum.py's
	/// wait, which gives up the editor's lock, and hold a file open that a bake then can't write (2026-11-01)
	private const float LongestRun = 110;

	/// The ground's edits are asked at this many points a side, across each cell
	private const int GridSide = 3;

	private static readonly ConcurrentDictionary<Type, FieldInfo[]> Fields = new ConcurrentDictionary<Type, FieldInfo[]>();

	[StructLayout(LayoutKind.Explicit)]
	private struct FloatBits
	{
		[FieldOffset(0)] public float value;
		[FieldOffset(0)] public uint bits;
	}

	/// FNV-1a over exact bits, so a change in the last place of a float shows
	private struct Hash
	{
		private const ulong Offset = 14695981039346656037, Prime = 1099511628211;
		private ulong value;
		private bool started;

		public ulong Value => started ? value : Offset;

		public void Add(ulong bits)
		{
			if (!started)
			{
				value = Offset;
				started = true;
			}
			for (int i = 0; i < 8; i++)
			{
				value = (value ^ (byte)(bits >> (i * 8))) * Prime;
			}
		}

		public void Add(int number) => Add((ulong)(uint)number);

		public void Add(float number) => Add((ulong)new FloatBits { value = number }.bits);

		public void Add(bool flag) => Add(flag ? 1UL : 0UL);

		public void Add(Vector3 v)
		{
			Add(v.x);
			Add(v.y);
			Add(v.z);
		}

		public void Add(Vector2 v)
		{
			Add(v.x);
			Add(v.y);
		}

		public void Add(string text)
		{
			foreach (char c in text ?? "")
			{
				Add((int)c);
			}
			Add(-1);
		}
	}

	/// Starts a run on a worker, as nothing it calls needs the main thread; the result ends up in ResultFile. Says why not,
	/// if it can't start. pack: another cell pack to read, for tools/plan-checksum.py's control run
	public static string Start(string label, string pack = null)
	{
		File.Delete(ResultFile);
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			return "not started: in play";
		}
		// (asked for here: the rules' path needs the main thread the first time)
		ClaimRules rules = ClaimRules.Load(Body);
		LayoutSettings settings = LayoutSettingsAssets.For(Body);
		GroundEditSettings groundEdits = settings != null ? settings.groundEdits : GroundEditSettings.Default;
		Task.Run(() =>
		{
			string result;
			try
			{
				result = Run(label, rules, groundEdits, pack ?? $"{LayoutFolder} Cells Plan.pack");
			}
			catch (Exception e)
			{
				result = "failed: " + e;
			}
			File.WriteAllText(ResultFile, result);
		});
		return "started";
	}

	private static string Run(string label, ClaimRules rules, GroundEditSettings groundEdits, string pack)
	{
		Stopwatch clock = Stopwatch.StartNew();
		WorldCells cells = WorldCells.FromBytes(File.ReadAllBytes($"{LayoutFolder} Cells.bytes"));
		WorldCover cover = WorldCover.FromBytes(File.ReadAllBytes($"{LayoutFolder} Cover.bytes"));
		WorldLandUse landUse = WorldLandUse.FromBytes(File.ReadAllBytes($"{LayoutFolder} Land Use.bytes"));
		WorldHeights heights = WorldHeights.FromBytes(File.ReadAllBytes($"{LayoutFolder} Heights.bytes"));
		WorldLakes lakes = WorldLakes.FromBytes(File.ReadAllBytes($"{LayoutFolder} Lakes.bytes"));
		float seaRadius = cells.Seeds[0].magnitude;
		// (made now: they're made on first use, and the cells are worked on in parallel)
		cells.CellAt(Vector3.up * seaRadius);
		heights.HeightAt(Vector3.up * seaRadius);
		long groundMs = clock.ElapsedMilliseconds;
		ulong[] ground = Ground(cells, heights, seaRadius, pack);
		groundMs = clock.ElapsedMilliseconds - groundMs;
		MethodInfo strips = Private(typeof(LayoutEdges), "NeighbourStrips");
		MethodInfo riverPlan = Private(typeof(LayoutRivers), "PrepareWithNeighbours");
		Dictionary<long, int> noLakeTriangles = new Dictionary<long, int>();

		const int Columns = 6;
		const int EdgesColumn = 0, StripsColumn = 1, RiversColumn = 2, WoodsColumn = 3, EditedColumn = 4, GroundColumn = 5;
		ulong[,] hashes = new ulong[cells.Count, Columns];
		LayoutEdges.Prepared[] prepared = new LayoutEdges.Prepared[cells.Count];
		long edgesTicks = 0, riversTicks = 0, woodsTicks = 0, editedTicks = 0;
		int rivers = 0, woods = 0;
		Parallel.For(0, cells.Count, () => new CellPack.Reader(pack), (cell, loop, reader) =>
		{
			if (clock.Elapsed.TotalSeconds > LongestRun)
			{
				loop.Stop();
				return reader;
			}
			long started = Stopwatch.GetTimestamp();
			CellPlan plan = reader.Read(cell);
			prepared[cell] = LayoutEdges.Prepare(reader, cell);
			hashes[cell, EdgesColumn] = Edges(prepared[cell]);
			// (only their count and pieces are wanted from here on)
			prepared[cell].directions = new List<Vector3>();
			Interlocked.Add(ref edgesTicks, Stopwatch.GetTimestamp() - started);

			started = Stopwatch.GetTimestamp();
			hashes[cell, EditedColumn] = Edited(plan, heights, groundEdits);
			Interlocked.Add(ref editedTicks, Stopwatch.GetTimestamp() - started);

			started = Stopwatch.GetTimestamp();
			if (HasRiver(plan))
			{
				Interlocked.Increment(ref rivers);
				hashes[cell, RiversColumn] = River(riverPlan, reader, cells, cell, lakes, noLakeTriangles, rules);
			}
			Interlocked.Add(ref riversTicks, Stopwatch.GetTimestamp() - started);

			started = Stopwatch.GetTimestamp();
			if (WoodRecipes.Holds(landUse.Uses[cell], cover.Covers[cell]))
			{
				Interlocked.Increment(ref woods);
				hashes[cell, WoodsColumn] = Wood(plan, cells, cover, landUse, heights, rules, seaRadius);
			}
			Interlocked.Add(ref woodsTicks, Stopwatch.GetTimestamp() - started);
			return reader;
		}, reader => reader.Dispose());
		if (clock.Elapsed.TotalSeconds > LongestRun)
		{
			return $"cut short: {label} passed {LongestRun} s and stopped itself, nothing saved";
		}

		// (in order of cell, one by one, sharing the list of ways laid)
		long stripsMs = clock.ElapsedMilliseconds;
		HashSet<string> laidWays = new HashSet<string>();
		StringBuilder lines = new StringBuilder("cell\tedges\tstrips\trivers\twoods\tedited\tground\n");
		Hash all = new Hash();
		for (int cell = 0; cell < cells.Count; cell++)
		{
			hashes[cell, StripsColumn] = Strips(strips, prepared[cell], cell, laidWays);
			hashes[cell, GroundColumn] = ground[cell];
			lines.Append(cell);
			for (int column = 0; column < Columns; column++)
			{
				lines.Append('\t').Append(hashes[cell, column].ToString("x16"));
				all.Add(hashes[cell, column]);
			}
			lines.Append('\n');
		}
		stripsMs = clock.ElapsedMilliseconds - stripsMs;
		double Seconds(long ticks) => ticks / (double)Stopwatch.Frequency;
		Directory.CreateDirectory(Folder);
		File.WriteAllText($"{Folder}/{label}.tsv", lines.ToString());
		return $"done {label}: {cells.Count} cells, {rivers} with rivers, {woods} wooded, sum {all.Value:x16}, {clock.Elapsed.TotalSeconds:F0} s (thread seconds: edges {Seconds(edgesTicks):F0}, edited {Seconds(editedTicks):F0}, rivers {Seconds(riversTicks):F0}, woods {Seconds(woodsTicks):F0}; ground {groundMs / 1000} s, strips {stripsMs / 1000} s)";
	}

	private static MethodInfo Private(Type type, string name)
	{
		return type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingMethodException(type.Name, name);
	}

	/// A grid of points across a cell, in its frame
	private static IEnumerable<Vector2> Grid(CellPlan plan)
	{
		Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
		foreach (Vector2 corner in plan.corners)
		{
			low = Vector2.Min(low, corner);
			high = Vector2.Max(high, corner);
		}
		for (int y = 1; y <= GridSide; y++)
		{
			for (int x = 1; x <= GridSide; x++)
			{
				yield return low + Vector2.Scale(high - low, new Vector2(x, y) / (GridSide + 1));
			}
		}
	}

	private static ulong Edited(CellPlan plan, WorldHeights heights, GroundEditSettings groundEdits)
	{
		Hash hash = new Hash();
		foreach (Vector2 local in Grid(plan))
		{
			hash.Add(plan.EditedHeight(local, heights.HeightAt(plan.ToWorld(local)), groundEdits));
		}
		return hash.Value;
	}

	/// The whole world's edits on each cell's grid of points. LayoutGround holds them for play: they're loaded for this run,
	/// with the sea's radius as its fixed input, and let go after. Its height pass is left alone
	private static ulong[] Ground(WorldCells cells, WorldHeights heights, float radius, string pack)
	{
		using CellPack.Reader reader = new CellPack.Reader(pack);
		int perCell = GridSide * GridSide;
		Vector3[] directions = new Vector3[cells.Count * perCell];
		float[] ground = new float[directions.Length];
		for (int cell = 0; cell < cells.Count; cell++)
		{
			CellPlan plan = reader.Read(cell);
			int i = cell * perCell;
			foreach (Vector2 local in Grid(plan))
			{
				Vector3 point = plan.ToWorld(local);
				directions[i] = point.normalized;
				ground[i] = 1 + heights.HeightAt(point) / radius;
				i++;
			}
		}

		FieldInfo layoutRadius = typeof(LayoutGround).GetField("radius", BindingFlags.Static | BindingFlags.NonPublic);
		FieldInfo layoutCells = typeof(LayoutGround).GetField("cells", BindingFlags.Static | BindingFlags.NonPublic);
		if (layoutRadius == null || layoutCells == null || !(bool)Private(typeof(LayoutGround), "Load").Invoke(null, new object[] { Body }))
		{
			throw new InvalidOperationException("LayoutGround's edits couldn't be loaded");
		}
		layoutRadius.SetValue(null, radius);
		LayoutGround.Edit(directions, ground);
		layoutCells.SetValue(null, null);

		ulong[] hashes = new ulong[cells.Count];
		for (int cell = 0; cell < cells.Count; cell++)
		{
			Hash hash = new Hash();
			for (int i = 0; i < perCell; i++)
			{
				hash.Add(ground[cell * perCell + i]);
			}
			hashes[cell] = hash.Value;
		}
		return hashes;
	}

	/// What a neighbour would lay of this cell's ways, in order of cell, so that a way in two plans is laid once as in play
	private static ulong Strips(MethodInfo strips, LayoutEdges.Prepared prepared, int cell, HashSet<string> laidWays)
	{
		List<(string label, Color colour, int[] lines, int n, Vector3[] directions)> laid = new List<(string, Color, int[], int, Vector3[])>();
		strips.Invoke(null, new object[] { prepared, cell, laidWays, laid });
		Hash hash = new Hash();
		foreach ((string label, Color colour, int[] lines, int n, Vector3[] _) in laid)
		{
			hash.Add(label);
			Deep(ref hash, colour);
			Deep(ref hash, lines);
			hash.Add(n);
		}
		return hash.Value;
	}

	/// Everything a value holds, by its fields, public or not. Plans are the pack's, and Unity's objects aren't planning
	private static void Deep(ref Hash hash, object value)
	{
		switch (value)
		{
			case null:
				hash.Add(-2);
				return;
			case float number:
				hash.Add(number);
				return;
			case double number:
				hash.Add((ulong)BitConverter.DoubleToInt64Bits(number));
				return;
			case int number:
				hash.Add(number);
				return;
			case byte number:
				hash.Add((int)number);
				return;
			case bool flag:
				hash.Add(flag);
				return;
			case string text:
				hash.Add(text);
				return;
			case Vector3 v:
				hash.Add(v);
				return;
			case Vector2 v:
				hash.Add(v);
				return;
			case Enum kind:
				hash.Add((ulong)Convert.ToInt64(kind));
				return;
			case CellPlan _:
			case UnityEngine.Object _:
				return;
			case IDictionary map:
			{
				// (in any order: a dictionary's isn't part of the plan)
				ulong sum = 0;
				foreach (DictionaryEntry entry in map)
				{
					Hash one = new Hash();
					Deep(ref one, entry.Key);
					Deep(ref one, entry.Value);
					sum += one.Value;
				}
				hash.Add(sum);
				return;
			}
			case IList list:
				hash.Add(list.Count);
				foreach (object item in list)
				{
					Deep(ref hash, item);
				}
				return;
		}

		Type type = value.GetType();
		foreach (FieldInfo field in Fields.GetOrAdd(type, t => t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)))
		{
			Deep(ref hash, field.GetValue(value));
		}
	}

	private static bool HasRiver(CellPlan plan)
	{
		foreach (CellPiece piece in plan.pieces)
		{
			if (piece.kind == ClaimKind.River)
			{
				return true;
			}
		}
		return false;
	}

	private static ulong Edges(LayoutEdges.Prepared prepared)
	{
		Hash hash = new Hash();
		foreach ((string what, EdgeKind kind, int from, int count, float length) in prepared.pieces)
		{
			hash.Add(what);
			hash.Add((int)kind);
			hash.Add(from);
			hash.Add(count);
			hash.Add(length);
		}
		foreach (Vector3 direction in prepared.directions)
		{
			hash.Add(direction);
		}
		hash.Add(prepared.featureStart);
		foreach ((string what, int from, int count, float[] heights, bool structure, bool bore, List<(int at, int point)> piers) in prepared.rails)
		{
			hash.Add(what);
			hash.Add(from);
			hash.Add(count);
			foreach (float height in heights)
			{
				hash.Add(height);
			}
			hash.Add(structure);
			hash.Add(bore);
			foreach ((int at, int point) in piers)
			{
				hash.Add(at);
				hash.Add(point);
			}
		}
		foreach ((string what, LaneCrossing kind, int from, int count, float width, float track) in prepared.crossings)
		{
			hash.Add(what);
			hash.Add((int)kind);
			hash.Add(from);
			hash.Add(count);
			hash.Add(width);
			hash.Add(track);
		}
		foreach ((Vector3 start, Vector3 end, float verge) in prepared.crossingWays)
		{
			hash.Add(start);
			hash.Add(end);
			hash.Add(verge);
		}
		foreach (Vector3 deadEnd in prepared.deadEnds)
		{
			hash.Add(deadEnd);
		}
		return hash.Value;
	}

	/// A cell's rivers with its neighbours', as the streamer plans them but without the fine ground or the lakes' parts
	private static ulong River(MethodInfo riverPlan, CellPack.Reader reader, WorldCells cells, int cell, WorldLakes lakes, Dictionary<long, int> lakeTriangles, ClaimRules rules)
	{
		int[] around = new int[cells.CornerCount(cell)];
		for (int k = 0; k < around.Length; k++)
		{
			around[k] = cells.Neighbour(cell, k);
		}
		Hash hash = new Hash();
		Deep(ref hash, riverPlan.Invoke(null, new object[] { reader, cell, around, around, lakes, null, null, lakeTriangles, rules }));
		return hash.Value;
	}

	private static ulong Wood(CellPlan plan, WorldCells cells, WorldCover cover, WorldLandUse landUse, WorldHeights heights, ClaimRules rules, float seaRadius)
	{
		int cell = plan.cell;
		int neighbours = cells.CornerCount(cell);
		int wooded = 0;
		for (int k = 0; k < neighbours; k++)
		{
			wooded += WoodRecipes.Wooded(cover.Covers[cells.Neighbour(cell, k)]) ? 1 : 0;
		}
		WoodRecipe recipe = WoodRecipes.For(cover.Covers[cell], plan.band, landUse.Reach[cell]);
		if (recipe == null)
		{
			return 0;
		}
		WoodGround ground = WoodGround.Over(plan);
		ground.Metres = new float[ground.Points.Count];
		for (int i = 0; i < ground.Metres.Length; i++)
		{
			ground.Metres[i] = seaRadius + heights.HeightAt(plan.ToWorld(ground.Points[i]));
		}
		Hash hash = new Hash();
		foreach (WoodPlant plant in WoodStands.Plan(plan, ground, recipe, rules, seaRadius, wooded, neighbours, plan.use == LandUse.Wild ? 0.5f : 1))
		{
			hash.Add(plant.model);
			hash.Add(plant.at);
			hash.Add(plant.height);
			hash.Add(plant.yaw);
			hash.Add(plant.solid);
		}
		return hash.Value;
	}
}
