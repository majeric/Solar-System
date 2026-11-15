using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using GeometryNodes;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Heliopause.MeshAnalysis.Editor
{
	/// A model's verdict, worst first, so a sorted list starts with what needs fixing
	public enum ZFightingVerdict
	{
		/// Faces really overlap and face the same way (duplicates, coplanar overlaps): they fight wherever both are drawn
		Fail,
		/// The model couldn't be built or read
		Error,
		/// Only potential artefacts: nearly coplanar, back to back, shallow crossings, or faces built twice to show from both sides
		Warn,
		/// Left out for its size: a graph that builds more triangles than the caller's limit (a whole landscape)
		Skipped,
		/// Nothing to check: a graph that builds nothing from its defaults, or no readable mesh
		Empty,
		Pass
	}

	/// One model's result from the validator
	public sealed class ZFightingValidation
	{
		public Object Model;
		public string Name, Path;
		public ZFightingVerdict Verdict;
		public int Triangles, Confirmed, Potential;
		/// Overlapping area by evidence, square metres
		public double ConfirmedArea, PotentialArea;
		/// The largest group of the worst evidence: its kind, the two parts and its area
		public string Worst = "";
		public string Note = "";
		public double Seconds;
	}

	/// Pass or fail for many models at once (Majeric, 2026-11-15), on top of the Z-Fighting Detector's analyser: each model
	/// (a Geometry Nodes graph, a prefab, an imported model, a mesh, a scene object) is analysed on its own, and fails when
	/// its faces really overlap. The detector shows where; this says which models to open it on. Nothing is changed
	public static class ZFightingValidator
	{
		private static readonly string[] Kinds = { "t:GeometryGraph", "t:Prefab", "t:Model", "t:Mesh" };

		/// The models among what was picked: graphs, prefabs, models, meshes and scene objects themselves, and every one
		/// of those under a picked folder
		public static List<Object> Models(IEnumerable<Object> picked)
		{
			List<Object> models = new List<Object>();
			HashSet<Object> seen = new HashSet<Object>();
			foreach (Object item in picked)
			{
				if (item == null)
				{
					continue;
				}

				string path = AssetDatabase.GetAssetPath(item);
				if (string.IsNullOrEmpty(path) || !AssetDatabase.IsValidFolder(path))
				{
					if (IsModel(item) && seen.Add(item))
					{
						models.Add(item);
					}

					continue;
				}

				foreach (string kind in Kinds)
				{
					foreach (string guid in AssetDatabase.FindAssets(kind, new[] { path }))
					{
						Object main = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));
						if (IsModel(main) && seen.Add(main))
						{
							models.Add(main);
						}
					}
				}
			}

			return models;
		}

		private static bool IsModel(Object item) => item is GeometryGraph || item is GameObject || item is Mesh;

		/// Analyses one model on its own. Never throws: a model that can't be built or read comes back as an Error. A graph
		/// that builds more than maxTriangles comes back Skipped, built but not analysed
		public static ZFightingValidation Validate(Object model, ZFightingSettings settings, long maxTriangles = long.MaxValue)
		{
			ZFightingValidation result = new ZFightingValidation { Model = model, Name = model.name, Path = AssetDatabase.GetAssetPath(model) };
			Stopwatch watch = Stopwatch.StartNew();
			try
			{
				MeshTriangleExtractor.Extraction extraction;
				switch (model)
				{
					case GeometryGraph graph:
						extraction = MeshTriangleExtractor.FromGraph(graph, maxTriangles);
						break;
					case Mesh mesh:
						extraction = MeshTriangleExtractor.FromMesh(mesh);
						break;
					default:
						extraction = MeshTriangleExtractor.FromGameObjects(new[] { (GameObject)model }, model.name);
						break;
				}

				result.Triangles = extraction.Set.Count;
				if (extraction.Unreadable.Count > 0)
				{
					result.Note = $"Not readable (Read/Write off): {string.Join(", ", extraction.Unreadable)}";
				}

				if (extraction.TooLarge > 0)
				{
					result.Verdict = ZFightingVerdict.Skipped;
					result.Triangles = (int)Math.Min(extraction.TooLarge, int.MaxValue);
					result.Note = $"{extraction.TooLarge:N0} triangles, over the limit of {maxTriangles:N0}: not analysed";
				}
				else if (extraction.Set.Count == 0)
				{
					result.Verdict = ZFightingVerdict.Empty;
					if (result.Note.Length == 0)
					{
						result.Note = model is GeometryGraph ? "Builds nothing from its default inputs" : "No drawn mesh";
					}
				}
				else
				{
					Judge(result, TriangleOverlapAnalyzer.Analyze(extraction.Set, settings), extraction.Set);
				}
			}
			catch (Exception e)
			{
				result.Verdict = ZFightingVerdict.Error;
				result.Note = $"{e.GetType().Name}: {e.Message}";
			}

			result.Seconds = watch.Elapsed.TotalSeconds;
			return result;
		}

		private static void Judge(ZFightingValidation result, ZFightingReport report, TriangleSet set)
		{
			// The groups come sorted, confirmed first and largest area first within each, so the first of each sort is its worst
			ZFightingGroup worstFighting = null, worstPotential = null;
			foreach (ZFightingGroup group in report.Groups)
			{
				if (group.Evidence == ConflictEvidence.Ordinary)
				{
					continue;
				}

				bool fighting = false;
				foreach (int member in group.Members)
				{
					ZFightingConflict conflict = report.Conflicts[member];
					if (conflict.Evidence == ConflictEvidence.ConfirmedOverlap && !TwoSided(conflict))
					{
						fighting = true;
						result.Confirmed++;
						result.ConfirmedArea += conflict.Area;
					}
					else
					{
						result.Potential++;
						result.PotentialArea += conflict.Area;
					}
				}

				if (fighting)
				{
					worstFighting ??= group;
				}
				else
				{
					worstPotential ??= group;
				}
			}

			ZFightingGroup worst = worstFighting ?? worstPotential;
			if (worst != null)
			{
				string a = set.Sources[worst.SourceA].ObjectName, b = set.Sources[worst.SourceB].ObjectName;
				string where = worst.SourceA == worst.SourceB ? $"within {a}" : $"{a} and {b}";
				string kind = worst == worstFighting || worst.Kind != ConflictKind.Duplicate ? worst.Kind.ToString() : "Two-sided faces";
				result.Worst = string.Format(CultureInfo.InvariantCulture, "{0}: {1}, {2} pairs, {3:0.###} m²", kind, where, worst.Members.Count, worst.TotalArea);
			}

			if (report.Dropped > 0)
			{
				result.Note = $"{report.Dropped:N0} more conflicts found than kept. {result.Note}".Trim();
			}

			result.Verdict = result.Confirmed > 0 ? ZFightingVerdict.Fail : result.Potential > 0 ? ZFightingVerdict.Warn : ZFightingVerdict.Pass;
		}

		/// A face built twice, once each way round, to show from both sides: the analyser calls it a duplicate, but back-face
		/// culling only ever draws one of the two, so it counts as potential (it fights only under a material that draws both sides)
		private static bool TwoSided(ZFightingConflict conflict) => conflict.Kind == ConflictKind.Duplicate && conflict.OppositeFacing;

		/// For scripts: validates the assets (or folders of them) at these paths with the default tolerances, writes the
		/// table to reportPath when one is given, and returns the summary line
		public static string ValidatePaths(IEnumerable<string> assetPaths, string reportPath = null)
		{
			List<Object> picked = new List<Object>();
			foreach (string path in assetPaths)
			{
				picked.Add(AssetDatabase.LoadMainAssetAtPath(path));
			}

			List<ZFightingValidation> results = new List<ZFightingValidation>();
			foreach (Object model in Models(picked))
			{
				results.Add(Validate(model, new ZFightingSettings()));
			}

			if (!string.IsNullOrEmpty(reportPath))
			{
				File.WriteAllText(reportPath, ToTsv(results));
			}

			return Summary(results);
		}

		public static int Count(List<ZFightingValidation> results, ZFightingVerdict verdict)
		{
			int count = 0;
			foreach (ZFightingValidation result in results)
			{
				if (result.Verdict == verdict)
				{
					count++;
				}
			}

			return count;
		}

		public static string Summary(List<ZFightingValidation> results) =>
			$"{results.Count} models: {Count(results, ZFightingVerdict.Fail)} fail, {Count(results, ZFightingVerdict.Warn)} warn, " +
			$"{Count(results, ZFightingVerdict.Pass)} pass, {Count(results, ZFightingVerdict.Skipped)} skipped, {Count(results, ZFightingVerdict.Empty)} empty, " +
			$"{Count(results, ZFightingVerdict.Error)} errors";

		public static string ToTsv(List<ZFightingValidation> results)
		{
			StringBuilder text = new StringBuilder("verdict\tname\tpath\ttriangles\tconfirmed\tconfirmed m2\tpotential\tpotential m2\tworst\tnote\tseconds\n");
			foreach (ZFightingValidation r in results)
			{
				text.Append(string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\t{5:0.####}\t{6}\t{7:0.####}\t{8}\t{9}\t{10:0.00}\n",
					r.Verdict, Cell(r.Name), Cell(r.Path), r.Triangles, r.Confirmed, r.ConfirmedArea, r.Potential, r.PotentialArea, Cell(r.Worst), Cell(r.Note), r.Seconds));
			}

			return text.ToString();
		}

		private static string Cell(string text) => (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
	}

	/// Tools &gt; Mesh Analysis &gt; Z-Fighting Validator: select models or folders of them, press Validate, and read
	/// which pass and which fail. A row's Detector button opens the Z-Fighting Detector on that model to show where
	public class ZFightingValidatorWindow : EditorWindow
	{
		private const float VerdictWidth = 44, NameWidth = 220, NumberWidth = 64, ButtonWidth = 64;

		[SerializeField] private ZFightingSettings settings = new ZFightingSettings();

		private readonly List<ZFightingValidation> results = new List<ZFightingValidation>();
		private string message;
		private Vector2 scroll;

		[MenuItem("Tools/Mesh Analysis/Z-Fighting Validator")]
		public static void Open()
		{
			GetWindow<ZFightingValidatorWindow>("Z-Fighting Validator");
		}

		private void OnSelectionChange()
		{
			Repaint();
		}

		private void OnGUI()
		{
			EditorGUILayout.LabelField("Select graphs, prefabs, models, meshes, scene objects, or folders of them. Each is checked on its own.", EditorStyles.wordWrappedMiniLabel);
			settings.DistanceTolerance = EditorGUILayout.DoubleField(new GUIContent("Distance (m)", "Surfaces closer than this over an overlap count as a potential artefact"), settings.DistanceTolerance);
			settings.MinimumArea = EditorGUILayout.DoubleField(new GUIContent("Minimum area (m²)", "Smaller overlaps are left out"), settings.MinimumArea);
			// Allowed in play too: models built at run time (the space elevator's stations) exist nowhere else
			using (new EditorGUI.DisabledScope(Selection.objects.Length == 0))
			{
				if (GUILayout.Button($"Validate selection ({Selection.objects.Length})", GUILayout.Height(24)))
				{
					Run();
					GUIUtility.ExitGUI();
				}
			}

			if (!string.IsNullOrEmpty(message))
			{
				EditorGUILayout.HelpBox(message, MessageType.Info);
			}

			if (results.Count == 0)
			{
				return;
			}

			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUILayout.LabelField(ZFightingValidator.Summary(results), EditorStyles.boldLabel);
				if (GUILayout.Button("Export TSV", GUILayout.Width(90)))
				{
					string path = EditorUtility.SaveFilePanel("Export the validation", "Temp", "z-fighting-validation", "tsv");
					if (!string.IsNullOrEmpty(path))
					{
						File.WriteAllText(path, ZFightingValidator.ToTsv(results));
					}

					GUIUtility.ExitGUI();
				}
			}

			using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
			{
				GUILayout.Label("Verdict", GUILayout.Width(VerdictWidth));
				GUILayout.Label("Model", GUILayout.Width(NameWidth));
				GUILayout.Label("Triangles", GUILayout.Width(NumberWidth));
				GUILayout.Label("Overlaps", GUILayout.Width(NumberWidth));
				GUILayout.Label("Potential", GUILayout.Width(NumberWidth));
				GUILayout.Label("Worst, or why not checked");
			}

			scroll = EditorGUILayout.BeginScrollView(scroll);
			foreach (ZFightingValidation result in results)
			{
				DrawRow(result);
			}

			EditorGUILayout.EndScrollView();
		}

		private static void DrawRow(ZFightingValidation result)
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				Color before = GUI.contentColor;
				GUI.contentColor = Colour(result.Verdict);
				GUILayout.Label(result.Verdict.ToString(), EditorStyles.boldLabel, GUILayout.Width(VerdictWidth));
				GUI.contentColor = before;
				if (GUILayout.Button(new GUIContent(result.Name, result.Path), EditorStyles.label, GUILayout.Width(NameWidth)) && result.Model != null)
				{
					Selection.activeObject = result.Model;
					EditorGUIUtility.PingObject(result.Model);
				}

				GUILayout.Label(result.Triangles.ToString("N0"), GUILayout.Width(NumberWidth));
				GUILayout.Label(result.Confirmed.ToString("N0"), GUILayout.Width(NumberWidth));
				GUILayout.Label(result.Potential.ToString("N0"), GUILayout.Width(NumberWidth));
				string detail = result.Worst.Length > 0 && result.Note.Length > 0 ? result.Worst + ". " + result.Note : result.Worst + result.Note;
				GUILayout.Label(new GUIContent(detail, detail), EditorStyles.miniLabel, GUILayout.MinWidth(80));
				bool found = result.Confirmed + result.Potential > 0 && result.Model != null;
				using (new EditorGUI.DisabledScope(!found))
				{
					if (GUILayout.Button("Detector", EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
					{
						ZFightingDetectorWindow.OpenOn(result.Model);
						GUIUtility.ExitGUI();
					}
				}
			}
		}

		private static Color Colour(ZFightingVerdict verdict)
		{
			switch (verdict)
			{
				case ZFightingVerdict.Fail:
				case ZFightingVerdict.Error:
					return new Color(1f, 0.42f, 0.38f);
				case ZFightingVerdict.Warn:
					return new Color(1f, 0.8f, 0.3f);
				case ZFightingVerdict.Pass:
					return new Color(0.5f, 0.9f, 0.5f);
				default:
					return Color.grey;
			}
		}

		private void Run()
		{
			List<Object> models = ZFightingValidator.Models(Selection.objects);
			results.Clear();
			message = models.Count == 0 ? "Nothing in the selection is a graph, prefab, model, mesh or scene object." : null;
			Stopwatch watch = Stopwatch.StartNew();
			try
			{
				for (int i = 0; i < models.Count; i++)
				{
					if (EditorUtility.DisplayCancelableProgressBar("Z-Fighting Validator", $"{models[i].name} ({i + 1} of {models.Count})", (float)i / models.Count))
					{
						message = $"Cancelled after {i} of {models.Count}.";
						break;
					}

					results.Add(ZFightingValidator.Validate(models[i], settings.Copy()));
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}

			results.Sort((x, y) => x.Verdict != y.Verdict ? x.Verdict.CompareTo(y.Verdict) : y.ConfirmedArea + y.PotentialArea != x.ConfirmedArea + x.PotentialArea
				? (y.ConfirmedArea + y.PotentialArea).CompareTo(x.ConfirmedArea + x.PotentialArea)
				: string.CompareOrdinal(x.Name, y.Name));
			if (results.Count > 0)
			{
				Debug.Log($"Z-Fighting Validator: {ZFightingValidator.Summary(results)}, in {watch.Elapsed.TotalSeconds:0.0} s");
			}
		}
	}
}
