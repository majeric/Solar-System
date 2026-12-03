using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// What every cell of a world holds, counted from the baked plans with nothing built: each cell planned in memory as the game
	/// plans it on reading (LayoutEdges.Prepare's gathers), then counted by its land use, and every land cell holding nothing named.
	/// Runs in steps off the editor's update and writes Temp/cell-census.txt (Temp/cell-census-progress.txt says done). Made for
	/// populating the ring (Majeric, 2026-12-03: "no missing cells"), and good for either world
	public static class CellCensus
	{
		public const string Output = "Temp/cell-census.txt";
		public const string Progress = "Temp/cell-census-progress.txt";

		/// A step holds the editor this long at most (ms)
		private const int StepMs = 150;

		private static CellPack.Reader reader;
		private static string body;
		private static int at;
		private static bool every;
		private static readonly System.Diagnostics.Stopwatch Timer = new System.Diagnostics.Stopwatch();
		private static readonly SortedDictionary<string, Tally> ByUse = new SortedDictionary<string, Tally>();
		private static readonly List<string> Empty = new List<string>();
		private static readonly List<string> Lines = new List<string>();

		private class Tally
		{
			public int cells, empty, plots, built, paths, parcels;
			public readonly SortedDictionary<string, int> features = new SortedDictionary<string, int>();
		}

		[MenuItem("Heliopause/World/Cell Census")]
		private static void Menu()
		{
			Debug.Log(Start(EditorPrefs.GetString("Layout.Body", "Humble Abode"), false));
		}

		[MenuItem("Heliopause/World/Cell Census", true)]
		private static bool CanStart()
		{
			return !Application.isPlaying && reader == null;
		}

		/// Starts the census of a world's cells (lines: with a line for every cell, not only the empty ones)
		public static string Start(string world, bool lines)
		{
			if (Application.isPlaying || reader != null)
			{
				return "not started: the editor is playing, or a census is running";
			}
			body = world;
			every = lines;
			at = 0;
			ByUse.Clear();
			Empty.Clear();
			Lines.Clear();
			Timer.Reset();
			reader = new CellPack.Reader(CellPackBaker.PathFor(world), LayoutSurfaces.For(world));
			Directory.CreateDirectory("Temp");
			File.Delete(Output);
			File.WriteAllText(Progress, $"0/{reader.Count}");
			EditorApplication.update += Step;
			return $"counting {reader.Count} cells of {world}";
		}

		private static void Step()
		{
			string ended = null;
			try
			{
				if (EditorApplication.isPlayingOrWillChangePlaymode)
				{
					ended = "stopped: the editor began to play";
				}
				else
				{
					Timer.Start();
					long until = Timer.ElapsedMilliseconds + StepMs;
					while (at < reader.Count && Timer.ElapsedMilliseconds < until)
					{
						Count(at++);
					}
					Timer.Stop();
					if (at >= reader.Count)
					{
						ended = "every cell counted";
					}
					else
					{
						File.WriteAllText(Progress, $"{at}/{reader.Count}");
					}
				}
			}
			catch (System.Exception e)
			{
				ended = "error at cell " + at + ": " + e;
			}
			if (ended != null)
			{
				Finish(ended);
			}
		}

		private static void Count(int cell)
		{
			CellPlan plan = reader.Read(cell);
			if (plan.corners == null || plan.corners.Length < 3)
			{
				return;
			}
			int paths = plan.paths.Count, plots = plan.plots.Count;
			EnergyGardens.Gather(plan);
			FarmPlanner.Gather(plan, reader);
			Heroes.Gather(plan);
			TownPlanner.Gather(plan);
			AncientSites.Gather(plan);
			WildPlanting.Gather(plan, reader);
			string use = plan.use + (plan.settlement >= 0 ? " " + (TownPlanner.KindOf(plan.surface, plan.settlement)?.ToString() ?? "?") : "");
			if (!ByUse.TryGetValue(use, out Tally tally))
			{
				ByUse[use] = tally = new Tally();
			}
			Dictionary<string, int> kinds = new Dictionary<string, int>();
			foreach (CellFeature feature in plan.features)
			{
				string kind = feature.kind.ToString();
				kinds[kind] = kinds.TryGetValue(kind, out int had) ? had + 1 : 1;
				tally.features[kind] = tally.features.TryGetValue(kind, out int all) ? all + 1 : 1;
			}
			int buildings = plan.features.Count(f => f.kind is CellFeatureKind.VillageBuilding or CellFeatureKind.TownBuilding or CellFeatureKind.Hero or CellFeatureKind.FarmBuilding);
			int parcels = plan.farm != null ? plan.farm.parcels.Count : 0;
			bool wooded = WoodRecipes.Holds(plan.use, plan.cover);
			tally.cells++;
			tally.plots += plots;
			tally.built += buildings;
			tally.paths += paths;
			tally.parcels += parcels;
			// (water and the caps hold nothing by design; a wood's trees are the streamer's, by its cover)
			bool water = plan.use is LandUse.Sea or LandUse.Lake || plan.shore != CellKind.Land;
			bool empty = !water && !wooded && plan.features.Count == 0 && parcels == 0;
			// (a settled cell with plots and no building on any is as good as empty)
			CellRole role = CityRoles.Of(plan.surface, plan.cell);
			bool bare = plan.settlement >= 0 && buildings == 0 && !(CityRoles.Open(role) && plan.features.Count > 0);
			string line = $"cell {cell}: {use}{(role != CellRole.None ? " (" + role + ")" : "")}, cover {plan.cover}, region {plan.region}, settlement {plan.settlement} ring {plan.ring}, {plots} plots, {paths} paths, {parcels} parcels" +
				$"{(wooded ? ", wooded" : "")}, specials [{string.Join(" ", plan.specials.Select(s => s.kind))}], features [{string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Value} {k.Key}"))}]";
			if (empty || bare)
			{
				tally.empty++;
				Empty.Add((empty ? "EMPTY " : "BARE  ") + line);
			}
			if (every)
			{
				Lines.Add(line);
			}
		}

		private static void Finish(string ended)
		{
			EditorApplication.update -= Step;
			int count = reader.Count;
			reader.Dispose();
			reader = null;
			StringBuilder text = new StringBuilder();
			text.AppendLine($"{body}: {Empty.Count} cells empty or bare of {count} ({ended}, {Timer.Elapsed.TotalSeconds:0.0} s; nothing saved)");
			foreach (KeyValuePair<string, Tally> use in ByUse)
			{
				Tally t = use.Value;
				text.AppendLine($"  {use.Key}: {t.cells} cells, {t.empty} empty or bare; {t.plots} plots, {t.built} buildings, {t.paths} paths, {t.parcels} parcels; " +
					string.Join(", ", t.features.Select(f => $"{f.Value} {f.Key}")));
			}
			text.AppendLine();
			foreach (string line in Empty)
			{
				text.AppendLine(line);
			}
			if (every)
			{
				text.AppendLine();
				foreach (string line in Lines)
				{
					text.AppendLine(line);
				}
			}
			File.WriteAllText(Output, text.ToString());
			File.WriteAllText(Progress, "done");
		}
	}
}
