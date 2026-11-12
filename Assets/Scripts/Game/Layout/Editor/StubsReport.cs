using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// The stub rule's count before anything is baked (Majeric, 2026-11-11: "Short stubs are removed (under 30 m for a lane, 15 m in
	/// a town: back to their junction)", with the count of ways lost shown to him first). Cuts the cell plans in memory from the baked
	/// layers, as the cell plans' bake step does, and runs the tile picker on them with the stub rule and the ends' variants as the
	/// code now has them; nothing is saved. Writes how many stretches would go, their length, by way type, the cells of the twenty
	/// longest, and which end every remaining way's end gets (Temp/stubs-dry-run.txt)
	public static class StubsReport
	{
		public const string Output = "Temp/stubs-dry-run.txt";

		[MenuItem("Heliopause/World/Count Stubs (Dry Run)")]
		private static void Menu()
		{
			Debug.Log(DryRun(EditorPrefs.GetString("Layout.Body", "Humble Abode")));
			EditorUtility.RevealInFinder(Output);
		}

		/// The report's summary; the whole of it in Temp/stubs-dry-run.txt
		public static string DryRun(string body)
		{
			TileSettings settings = LayoutSettingsAssets.For(body).tiles;
			if (!settings.Use)
			{
				return $"{body}'s join tiles are off (World Layout, tiles), so no ends are chosen and the stub rule doesn't run";
			}
			TilePicks picks = null;
			int province = TilePicker.SurveyProvince;
			bool rule = TilePicker.StubRule;
			TilePicker.SurveyProvince = settings.Province;
			TilePicker.StubRule = true;
			CellPackBaker.TileSurvey = got => picks = got;
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			try
			{
				if (CellPackBaker.Cut(body) == null)
				{
					return "the layers the cell plans are cut from aren't all baked";
				}
			}
			finally
			{
				CellPackBaker.TileSurvey = null;
				TilePicker.SurveyProvince = province;
				TilePicker.StubRule = rule;
			}
			if (picks == null)
			{
				return "the tile picker didn't run";
			}
			string text = Write(body, picks, timer.ElapsedMilliseconds);
			Directory.CreateDirectory(Path.GetDirectoryName(Output) ?? "Temp");
			File.WriteAllText(Output, text);
			// (the summary: the lines before the first blank one)
			int cut = text.IndexOf(System.Environment.NewLine + System.Environment.NewLine, System.StringComparison.Ordinal);
			return cut > 0 ? text.Substring(0, cut) : text;
		}

		private static string Write(string body, TilePicks picks, long ms)
		{
			StringBuilder text = new StringBuilder();
			List<(int cell, string kind, float length)> stubs = picks.Stubs;
			text.AppendLine($"{body}: the stub rule would take out {stubs.Count} stretches, {stubs.Sum(s => s.length):0} m of way in all (dry run, {ms / 1000f:0.0} s; nothing saved)");
			foreach (IGrouping<string, (int cell, string kind, float length)> kind in stubs.GroupBy(s => s.kind).OrderBy(g => g.Key))
			{
				text.AppendLine($"  {kind.Key}: {kind.Count()} stretches, {kind.Sum(s => s.length):0} m");
			}
			text.AppendLine();
			text.AppendLine("The twenty longest taken out (cell, way, length):");
			foreach ((int cell, string kind, float length) in stubs.OrderByDescending(s => s.length).Take(20))
			{
				text.AppendLine($"  {cell}  {kind}  {length:0.0} m");
			}
			text.AppendLine();
			text.AppendLine("Every count, all provinces together (the ends' pieces by name; patches with why):");
			SortedDictionary<string, int> all = new SortedDictionary<string, int>();
			foreach (SortedDictionary<string, int> row in picks.Counts.Values)
			{
				foreach (KeyValuePair<string, int> entry in row)
				{
					all[entry.Key] = all.TryGetValue(entry.Key, out int had) ? had + entry.Value : entry.Value;
				}
			}
			foreach (KeyValuePair<string, int> entry in all)
			{
				text.AppendLine($"  {entry.Key}: {entry.Value}");
			}
			return text.ToString();
		}
	}
}
