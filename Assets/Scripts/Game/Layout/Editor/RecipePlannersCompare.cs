using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Whether the recipe planners lay a cell out exactly as the first planners do (RecipePlanners): reads the baked cell plans, plans
	/// each cell both ways in memory as the game does when it reads one, and compares every feature, parcel, border, yard, greenhouse
	/// and spot bit for bit. Nothing is built, baked or saved. Runs in steps off the editor's update, for a set time at most, over
	/// cells spread across the whole world, and writes Temp/planners-compare.txt
	public static class RecipePlannersCompare
	{
		public const string Output = "Temp/planners-compare.txt";
		public const string Progress = "Temp/planners-compare-progress.txt";

		/// The cells are taken this many apart, round and round, so a run cut short has still looked all over the world
		private const int Stride = 7919;

		/// A step holds the editor this long at most (ms)
		private const int StepMs = 150;

		private static CellPack.Reader reader;
		private static string body;
		private static int done, at, planned, farmed, settled, differing;
		private static float seconds;
		private static bool wasOn;
		private static readonly System.Diagnostics.Stopwatch Timer = new System.Diagnostics.Stopwatch();
		private static readonly List<string> Differences = new List<string>();
		private static readonly Dictionary<string, int> ByWhat = new Dictionary<string, int>();

		[MenuItem("Heliopause/World/Compare Recipe Planners")]
		private static void Menu()
		{
			Debug.Log(Start(EditorPrefs.GetString("Layout.Body", "Humble Abode"), 100));
		}

		[MenuItem("Heliopause/World/Compare Recipe Planners", true)]
		private static bool CanStart()
		{
			return !Application.isPlaying && reader == null;
		}

		/// Starts the comparison of a world's cells, for so many seconds of work at most; the result in Temp/planners-compare.txt when
		/// Temp/planners-compare-progress.txt says done
		public static string Start(string world, float most)
		{
			if (Application.isPlaying || reader != null)
			{
				return "not started: the editor is playing, or a comparison is running";
			}
			body = world;
			seconds = most;
			done = at = planned = farmed = settled = differing = 0;
			Differences.Clear();
			ByWhat.Clear();
			Timer.Reset();
			wasOn = RecipePlanners.On;
			reader = new CellPack.Reader(CellPackBaker.PathFor(world), LayoutSurfaces.For(world));
			Directory.CreateDirectory("Temp");
			File.Delete(Output);
			File.WriteAllText(Progress, $"0/{reader.Count}");
			EditorApplication.update += Step;
			return $"comparing the planners over {reader.Count} cells of {world}, for {most:0} s at most";
		}

		private static void Step()
		{
			if (reader == null)
			{
				EditorApplication.update -= Step;
				return;
			}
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
					while (done < reader.Count && Timer.ElapsedMilliseconds < until)
					{
						Compare(at);
						at = (at + Stride) % reader.Count;
						done++;
					}
					Timer.Stop();
					if (done >= reader.Count)
					{
						ended = "every cell compared";
					}
					else if (Timer.Elapsed.TotalSeconds >= seconds)
					{
						ended = $"cut short at {seconds:0} s";
					}
					else
					{
						File.WriteAllText(Progress, $"{done}/{reader.Count}");
					}
				}
			}
			catch (System.Exception e)
			{
				ended = "error: " + e;
			}
			finally
			{
				RecipePlanners.On = wasOn;
			}
			if (ended != null)
			{
				Finish(ended);
			}
		}

		private static void Finish(string ended)
		{
			EditorApplication.update -= Step;
			int count = reader.Count;
			reader.Dispose();
			reader = null;
			StringBuilder text = new StringBuilder();
			text.AppendLine($"{body}: {differing} of {done} cells differ between the first planners and the recipe planners ({ended}; {done} of {count} cells, " +
				$"{Timer.Elapsed.TotalSeconds:0.0} s; nothing saved)");
			text.AppendLine($"  {planned} cells had something planned: {farmed} with a farm's plan, {settled} with plots");
			foreach (KeyValuePair<string, int> what in ByWhat.OrderByDescending(w => w.Value))
			{
				text.AppendLine($"  differing in {what.Key}: {what.Value} cells");
			}
			text.AppendLine();
			foreach (string difference in Differences)
			{
				text.AppendLine(difference);
			}
			File.WriteAllText(Output, text.ToString());
			File.WriteAllText(Progress, "done");
			Debug.Log(text.ToString());
		}

		private static void Compare(int cell)
		{
			List<string> first = Planned(cell, false, out bool farm, out bool plots);
			List<string> recipe = Planned(cell, true, out _, out _);
			if (first.Count > 0)
			{
				planned++;
				farmed += farm ? 1 : 0;
				settled += plots ? 1 : 0;
			}
			int most = Mathf.Max(first.Count, recipe.Count);
			for (int n = 0; n < most; n++)
			{
				string a = n < first.Count ? first[n] : "(nothing)", b = n < recipe.Count ? recipe[n] : "(nothing)";
				if (a == b)
				{
					continue;
				}
				differing++;
				string what = (n < first.Count ? a : b).Split(' ')[0];
				ByWhat[what] = ByWhat.TryGetValue(what, out int had) ? had + 1 : 1;
				if (Differences.Count < 60)
				{
					Differences.Add($"cell {cell}: {first.Count} lines by the first planners, {recipe.Count} by the recipes; the first to differ, line {n}:");
					Differences.Add("  first:  " + a);
					Differences.Add("  recipe: " + b);
				}
				return;
			}
		}

		/// A cell planned as the game plans it on reading (LayoutEdges.Prepare, as far as the settlements), as lines to compare: its
		/// features, farm and spots, then its yards alone as the woods ask for them (FarmPlanner.Yards)
		private static List<string> Planned(int cell, bool recipes, out bool farm, out bool plots)
		{
			RecipePlanners.On = recipes;
			List<string> lines = new List<string>();
			CellPlan plan = reader.Read(cell);
			int spots = plan.spots.Count;
			plots = plan.plots.Count > 0;
			EnergyGardens.Gather(plan);
			int before = plan.features.Count;
			FarmPlanner.Gather(plan, reader);
			Heroes.Gather(plan);
			TownPlanner.Gather(plan);
			for (int n = before; n < plan.features.Count; n++)
			{
				CellFeature f = plan.features[n];
				lines.Add($"feature {f.kind} at {Bits(f.at)} species {f.species} facing {Bits(f.facing)} scale {Bits(f.scale)} size {Bits(f.size.x)} {Bits(f.size.y)} {Bits(f.size.z)} " +
					$"warmth {Bits(f.warmth)} wetness {Bits(f.wetness)} seed {f.seed}");
			}
			farm = plan.farm != null;
			if (plan.farm != null)
			{
				foreach (FieldParcel parcel in plan.farm.parcels)
				{
					lines.Add($"parcel {parcel.crop} along {Bits(parcel.along)} corners {string.Join(" ", parcel.corners.Select(Bits))}");
				}
				foreach ((Vector2 a, Vector2 b, EdgeKind kind) in plan.farm.borders)
				{
					lines.Add($"border {kind} {Bits(a)} {Bits(b)}");
				}
				foreach (FarmYard yard in plan.farm.yards)
				{
					lines.Add($"yard {Bits(yard.centre)} radius {Bits(yard.radius)} along {Bits(yard.along)} inward {Bits(yard.inward)} half {Bits(yard.half)} level {Bits(yard.level)} " +
						$"gate {Bits(yard.gate)} edge {yard.edge} share {Bits(yard.share)}");
				}
				foreach ((Vector2 centre, Vector2 along, float halfLength, float halfWidth) in plan.farm.greenhouses)
				{
					lines.Add($"greenhouse {Bits(centre)} along {Bits(along)} half {Bits(halfLength)} {Bits(halfWidth)}");
				}
			}
			Spots(lines, "spot", plan, spots);
			lines.Add($"plots {plan.plots.Count}");

			CellPlan alone = reader.Read(cell);
			int had = alone.spots.Count;
			FarmPlanner.Yards(alone);
			Spots(lines, "yard-spot", alone, had);
			// (a cell nothing was planned in has only its count of plots, which says nothing)
			if (lines.Count == 1)
			{
				lines.Clear();
			}
			return lines;
		}

		private static void Spots(List<string> lines, string what, CellPlan plan, int from)
		{
			for (int n = from; n < plan.spots.Count; n++)
			{
				CellSpot spot = plan.spots[n];
				lines.Add($"{what} {spot.kind} {Bits(spot.centre)} radius {Bits(spot.radius)} level {Bits(spot.level)}");
			}
		}

		/// A number as it reads and, after it, exactly as it is held, so two that print alike but differ still compare unequal
		private static string Bits(float value)
		{
			return $"{value:0.###}[{System.BitConverter.SingleToInt32Bits(value):x8}]";
		}

		private static string Bits(Vector2 value)
		{
			return $"({Bits(value.x)}, {Bits(value.y)})";
		}
	}
}
