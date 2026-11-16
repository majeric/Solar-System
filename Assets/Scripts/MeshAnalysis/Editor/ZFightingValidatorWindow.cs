using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using GeometryNodes;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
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
		/// Overlaps facing the same way that can't show, left out of Confirmed: the two faces are drawn alike (one material,
		/// one colour), or both are undersides at the foot of a model that stands on something
		public int Hidden;
		public double HiddenArea;
		/// The largest group of the worst evidence: its kind, the two parts and its area
		public string Worst = "";
		public string Note = "";
		public double Seconds;
		/// The game uses it (ZFightingAssetCheck.MarkInGame), where the rest are demos, examples and parts not yet placed
		public bool InGame;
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
					// An asset stands on the ground or on the part below it; a scene object is wherever it was put
					Judge(result, TriangleOverlapAnalyzer.Analyze(extraction.Set, settings), extraction.Set, !string.IsNullOrEmpty(result.Path));
					// The levels drawn from a distance are other meshes, simplified, and that is where a window laid flat in its
					// wall was found (Majeric, 2026-11-15: "particularly at a distance"): they count towards the model's verdict
					for (int level = 1; level <= 2 && model is GeometryGraph levelled && extraction.HasLevels; level++)
					{
						MeshTriangleExtractor.Extraction far = MeshTriangleExtractor.FromGraph(levelled, maxTriangles, level);
						if (far.Set.Count == 0)
						{
							continue;
						}

						ZFightingValidation at = new ZFightingValidation();
						Judge(at, TriangleOverlapAnalyzer.Analyze(far.Set, settings), far.Set, true);
						if (at.Confirmed > 0 && result.Confirmed == 0 || at.Potential > 0 && result.Confirmed + result.Potential == 0)
						{
							result.Worst = $"At the {(level == 1 ? "middle" : "far")} level: {at.Worst}";
						}

						result.Confirmed += at.Confirmed;
						result.ConfirmedArea += at.ConfirmedArea;
						result.Potential += at.Potential;
						result.PotentialArea += at.PotentialArea;
						result.Hidden += at.Hidden;
						result.HiddenArea += at.HiddenArea;
						result.Verdict = result.Confirmed > 0 ? ZFightingVerdict.Fail : result.Potential > 0 ? ZFightingVerdict.Warn : ZFightingVerdict.Pass;
					}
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

		private static void Judge(ZFightingValidation result, ZFightingReport report, TriangleSet set, bool standing)
		{
			// The groups come sorted, confirmed first and largest area first within each, so the first of each sort is its worst
			ZFightingGroup worstFighting = null, worstPotential = null;
			foreach (ZFightingGroup group in report.Groups)
			{
				if (group.Evidence == ConflictEvidence.Ordinary)
				{
					continue;
				}

				bool fighting = false, potential = false;
				foreach (int member in group.Members)
				{
					ZFightingConflict conflict = report.Conflicts[member];
					if (conflict.Evidence != ConflictEvidence.ConfirmedOverlap || TwoSided(conflict))
					{
						potential = true;
						result.Potential++;
						result.PotentialArea += conflict.Area;
					}
					else if (CantShow(conflict, set, standing))
					{
						result.Hidden++;
						result.HiddenArea += conflict.Area;
					}
					else
					{
						fighting = true;
						result.Confirmed++;
						result.ConfirmedArea += conflict.Area;
					}
				}

				if (fighting)
				{
					worstFighting ??= group;
				}
				else if (potential)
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

			if (result.Hidden > 0)
			{
				result.Note = $"{result.Hidden:N0} overlaps that can't show (one material and colour, or undersides at the ground). {result.Note}".Trim();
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

		/// An overlap nobody can see (Majeric, 2026-11-15: "Find the visible ones first"). Two faces drawn alike, one
		/// material and one colour, lying in one another: whichever wins a pixel, it looks the same. Or, in a model that
		/// stands on something, two undersides at its foot (within 2 cm of its own ground): the ground or the part below
		/// covers them. Or a hairline
		private static bool CantShow(ZFightingConflict conflict, TriangleSet set, bool standing)
		{
			int material = set.Material(conflict.TriangleA);
			if (material != 0 && material == set.Material(conflict.TriangleB) && SameColour(ColourAt(set, conflict.TriangleA, conflict.Position), ColourAt(set, conflict.TriangleB, conflict.Position)))
			{
				return true;
			}

			if (standing && conflict.Position.Y <= 0.02 && FacesDown(set, conflict.TriangleA) && FacesDown(set, conflict.TriangleB))
			{
				return true;
			}

			// A hairline: an overlap under 5 mm across, however long. Kits slide their solids a fraction of a millimetre
			// apart, or grow them by one, to keep them closed, which leaves such lines where one band of wall meets the
			// next; the rules that fix overlaps leave them too (BoxSeparation.LeastOverlap)
			return conflict.Area / Math.Min(LongestEdge(set, conflict.TriangleA), LongestEdge(set, conflict.TriangleB)) < 0.005;
		}

		private static double LongestEdge(TriangleSet set, int triangle)
		{
			Double3 a = set.Corner(triangle, 0), b = set.Corner(triangle, 1), c = set.Corner(triangle, 2);
			return Math.Sqrt(Math.Max((a - b).SqrLength, Math.Max((b - c).SqrLength, (c - a).SqrLength)));
		}

		/// A triangle's colour at a point in it, between its corners' colours: red, green, blue, alpha, 0 to 255. A face
		/// shaded from top to bottom has corners unlike those of a smaller face lying in it, yet the two are one colour
		/// wherever they overlap, which is what is compared
		private static double[] ColourAt(TriangleSet set, int triangle, Double3 point)
		{
			Double3 a = set.Corner(triangle, 0), b = set.Corner(triangle, 1), c = set.Corner(triangle, 2);
			double wa = Area(point, b, c), wb = Area(a, point, c), wc = Area(a, b, point), sum = wa + wb + wc;
			double[] colour = new double[4];
			for (int corner = 0; corner < 3; corner++)
			{
				double weight = sum > 0 ? (corner == 0 ? wa : corner == 1 ? wb : wc) / sum : 1.0 / 3;
				uint packed = set.Colour(triangle, corner);
				for (int channel = 0; channel < 4; channel++)
				{
					colour[channel] += weight * ((packed >> (8 * channel)) & 255);
				}
			}

			return colour;
		}

		private static double Area(Double3 a, Double3 b, Double3 c)
		{
			double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
			double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
			return Math.Sqrt(nx * nx + ny * ny + nz * nz);
		}

		/// Within 4 in 255 a channel: nearer than anyone could tell two flickering faces apart
		private static bool SameColour(double[] a, double[] b)
		{
			for (int channel = 0; channel < 4; channel++)
			{
				if (Math.Abs(a[channel] - b[channel]) > 4)
				{
					return false;
				}
			}

			return true;
		}

		private static bool FacesDown(TriangleSet set, int triangle)
		{
			Double3 a = set.Corner(triangle, 0), b = set.Corner(triangle, 1), c = set.Corner(triangle, 2);
			double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
			double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
			if (set.Sources[set.Source(triangle)].Mirrored)
			{
				ny = -ny;
			}

			return ny < -0.99 * Math.Sqrt(nx * nx + ny * ny + nz * nz);
		}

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
			StringBuilder text = new StringBuilder("verdict\tname\tpath\ttriangles\tconfirmed\tconfirmed m2\tpotential\tpotential m2\tworst\tnote\tseconds\tin game\thidden\thidden m2\n");
			foreach (ZFightingValidation r in results)
			{
				text.Append(string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\t{5:0.####}\t{6}\t{7:0.####}\t{8}\t{9}\t{10:0.00}\t{11}\t{12}\t{13:0.####}\n",
					r.Verdict, Cell(r.Name), Cell(r.Path), r.Triangles, r.Confirmed, r.ConfirmedArea, r.Potential, r.PotentialArea, Cell(r.Worst), Cell(r.Note), r.Seconds,
					r.InGame ? "yes" : "", r.Hidden, r.HiddenArea));
			}

			return text.ToString();
		}

		/// Reads a table ToTsv wrote. The models aren't loaded: each row keeps its path, for whoever shows it to load
		public static List<ZFightingValidation> FromTsv(string text)
		{
			List<ZFightingValidation> results = new List<ZFightingValidation>();
			string[] lines = text.Split('\n');
			for (int i = 1; i < lines.Length; i++)
			{
				string[] cells = lines[i].TrimEnd('\r').Split('\t');
				if (cells.Length < 11 || !Enum.TryParse(cells[0], out ZFightingVerdict verdict))
				{
					continue;
				}

				int.TryParse(cells[3], out int triangles);
				int.TryParse(cells[4], out int confirmed);
				int.TryParse(cells[6], out int potential);
				results.Add(new ZFightingValidation
				{
					Verdict = verdict, Name = cells[1], Path = cells[2], Triangles = triangles, Confirmed = confirmed, ConfirmedArea = Number(cells[5]),
					Potential = potential, PotentialArea = Number(cells[7]), Worst = cells[8], Note = cells[9], Seconds = Number(cells[10]),
					InGame = cells.Length > 11 && cells[11] == "yes", Hidden = cells.Length > 13 && int.TryParse(cells[12], out int hidden) ? hidden : 0,
					HiddenArea = cells.Length > 13 ? Number(cells[13]) : 0
				});
			}

			return results;
		}

		private static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;

		private static string Cell(string text) => (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
	}

	/// Tools &gt; Mesh Analysis &gt; Z-Fighting Validator: a table of models and whether each passes. It fills from the
	/// selection (models, or folders of them), from a run over every graph and prefab, or from the last such run's report,
	/// a build's included, which it shows when opened. Filter by verdict or name, click a column to sort, click a row to
	/// select the asset, double-click to open the Z-Fighting Detector on it
	public class ZFightingValidatorWindow : EditorWindow
	{
		private const float RowHeight = 18;
		private static readonly string[] FilterNames = { "Fail", "Warn", "Pass", "Other" };

		[SerializeField] private ZFightingSettings settings = new ZFightingSettings();
		[SerializeField] private bool[] show = { true, true, true, true };
		[SerializeField] private string search = "";
		[SerializeField] private bool inGameOnly;

		private readonly List<ZFightingValidation> results = new List<ZFightingValidation>();
		private readonly List<ZFightingValidation> shown = new List<ZFightingValidation>();
		private readonly int[] counts = new int[4];
		private MultiColumnHeader header;
		private ZFightingValidation chosen;
		/// What the table holds, for its summary line
		private string what = "";
		private string message;
		/// The table is the asset check's report, read when the file had this time: a newer file (a build's) is read on focus
		private bool fromReport;
		private DateTime reportTime;
		private Vector2 scroll;

		[MenuItem("Tools/Mesh Analysis/Z-Fighting Validator")]
		public static void Open()
		{
			GetWindow<ZFightingValidatorWindow>("Z-Fighting Validator");
		}

		/// Opens the window on the asset check's results, just run
		public static void ShowAssetCheck(List<ZFightingValidation> checkedNow)
		{
			ZFightingValidatorWindow window = GetWindow<ZFightingValidatorWindow>("Z-Fighting Validator");
			window.Set(checkedNow, "Every graph and prefab, checked just now", true);
		}

		private void OnEnable()
		{
			MultiColumnHeaderState.Column[] columns =
			{
				Column("Verdict", 60), Column("In game", 60), Column("Model", 220), Column("Folder", 230), Column("Triangles", 70), Column("Overlaps", 65),
				Column("Overlap m²", 80), Column("Potential", 65), Column("Can't show", 70), Column("Worst, or why not checked", 420), Column("Seconds", 60)
			};
			header = new MultiColumnHeader(new MultiColumnHeaderState(columns)) { height = RowHeight + 4 };
			header.sortingChanged += _ => Refilter();
			if (show == null || show.Length != FilterNames.Length)
			{
				show = new[] { true, true, true, true };
			}

			if (results.Count == 0)
			{
				LoadReport();
			}
		}

		private static MultiColumnHeaderState.Column Column(string title, float width) =>
			new MultiColumnHeaderState.Column { headerContent = new GUIContent(title), width = width, minWidth = 40, canSort = true, autoResize = false };

		private void OnFocus()
		{
			if (fromReport && File.Exists(ZFightingAssetCheck.ReportPath) && File.GetLastWriteTimeUtc(ZFightingAssetCheck.ReportPath) > reportTime)
			{
				LoadReport();
			}
		}

		private void OnSelectionChange()
		{
			Repaint();
		}

		private void Set(List<ZFightingValidation> rows, string title, bool report)
		{
			results.Clear();
			results.AddRange(rows);
			// From the list as it is now, not as it was when a report was written: it grows with every play
			ZFightingAssetCheck.MarkInGame(results);
			what = title;
			fromReport = report;
			reportTime = File.Exists(ZFightingAssetCheck.ReportPath) ? File.GetLastWriteTimeUtc(ZFightingAssetCheck.ReportPath) : default;
			chosen = null;
			scroll = Vector2.zero;
			Refilter();
			Repaint();
		}

		private void LoadReport()
		{
			string path = ZFightingAssetCheck.ReportPath;
			if (File.Exists(path))
			{
				Set(ZFightingValidator.FromTsv(File.ReadAllText(path)), $"Every graph and prefab, checked {File.GetLastWriteTime(path):yyyy-MM-dd HH:mm}", true);
			}
		}

		/// Which filter a verdict is under: Fail (errors too), Warn, Pass, or Other (skipped, empty)
		private static int Bucket(ZFightingVerdict verdict)
		{
			switch (verdict)
			{
				case ZFightingVerdict.Fail:
				case ZFightingVerdict.Error:
					return 0;
				case ZFightingVerdict.Warn:
					return 1;
				case ZFightingVerdict.Pass:
					return 2;
				default:
					return 3;
			}
		}

		private void Refilter()
		{
			Array.Clear(counts, 0, counts.Length);
			shown.Clear();
			foreach (ZFightingValidation result in results)
			{
				if (inGameOnly && !result.InGame)
				{
					continue;
				}

				int bucket = Bucket(result.Verdict);
				counts[bucket]++;
				bool named = string.IsNullOrEmpty(search) || result.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
					|| result.Path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
				if (show[bucket] && named)
				{
					shown.Add(result);
				}
			}

			int column = header.sortedColumnIndex;
			int sign = column >= 0 && !header.IsSortedAscending(column) ? -1 : 1;
			shown.Sort((x, y) => sign * Compare(x, y, column));
		}

		private static int Compare(ZFightingValidation x, ZFightingValidation y, int column)
		{
			switch (column)
			{
				case 1:
					return x.InGame.CompareTo(y.InGame);
				case 2:
					return string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
				case 3:
					return string.Compare(Folder(x), Folder(y), StringComparison.OrdinalIgnoreCase);
				case 4:
					return x.Triangles.CompareTo(y.Triangles);
				case 5:
					return x.Confirmed.CompareTo(y.Confirmed);
				case 6:
					return x.ConfirmedArea.CompareTo(y.ConfirmedArea);
				case 7:
					return x.Potential.CompareTo(y.Potential);
				case 8:
					return x.Hidden.CompareTo(y.Hidden);
				case 9:
					return string.Compare(x.Worst + x.Note, y.Worst + y.Note, StringComparison.OrdinalIgnoreCase);
				case 10:
					return x.Seconds.CompareTo(y.Seconds);
				default:
					// Worst first; within a verdict what the game uses before the rest, then the largest overlap
					return x.Verdict != y.Verdict ? x.Verdict.CompareTo(y.Verdict)
						: x.InGame != y.InGame ? y.InGame.CompareTo(x.InGame) : y.ConfirmedArea.CompareTo(x.ConfirmedArea);
			}
		}

		private static string Folder(ZFightingValidation result)
		{
			if (string.IsNullOrEmpty(result.Path))
			{
				return "(in the scene)";
			}

			string folder = (Path.GetDirectoryName(result.Path) ?? "").Replace('\\', '/');
			return folder.StartsWith("Assets/", StringComparison.Ordinal) ? folder.Substring(7) : folder;
		}

		private static string Detail(ZFightingValidation result) =>
			result.Worst.Length > 0 && result.Note.Length > 0 ? result.Worst + ". " + result.Note : result.Worst + result.Note;

		private static string Cell(ZFightingValidation result, int column)
		{
			switch (column)
			{
				case 0:
					return result.Verdict.ToString();
				case 1:
					return result.InGame ? "yes" : "";
				case 2:
					return result.Name;
				case 3:
					return Folder(result);
				case 4:
					return result.Triangles.ToString("N0");
				case 5:
					return result.Confirmed.ToString("N0");
				case 6:
					return result.ConfirmedArea.ToString("0.###", CultureInfo.InvariantCulture);
				case 7:
					return result.Potential.ToString("N0");
				case 8:
					return result.Hidden.ToString("N0");
				case 9:
					return Detail(result);
				default:
					return result.Seconds.ToString("0.00", CultureInfo.InvariantCulture);
			}
		}

		/// The row's asset or scene object; a row read from the report loads its asset the first time it's wanted
		private static Object Model(ZFightingValidation result)
		{
			if (result.Model == null && !string.IsNullOrEmpty(result.Path))
			{
				result.Model = AssetDatabase.LoadMainAssetAtPath(result.Path);
			}

			return result.Model;
		}

		private void OnGUI()
		{
			DrawInput();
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
				List<ZFightingValidation> inGame = results.FindAll(r => r.InGame);
				string game = inGame.Count > 0 ? $" In game: {ZFightingValidator.Summary(inGame)}"
					: File.Exists(ZFightingAssetCheck.UsedListPath) ? "" : " No list of the game's graphs yet: play the game in the editor.";
				EditorGUILayout.LabelField($"{what}. {ZFightingValidator.Summary(results)}.{game}", EditorStyles.wordWrappedLabel);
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

			DrawFilters();
			DrawTable();
			DrawChosen();
		}

		private void DrawInput()
		{
			EditorGUILayout.LabelField("Select graphs, prefabs, models, meshes, scene objects, or folders of them, or check every graph and prefab. Each is checked on its own.",
				EditorStyles.wordWrappedMiniLabel);
			settings.DistanceTolerance = EditorGUILayout.DoubleField(new GUIContent("Distance (m)", "Surfaces closer than this over an overlap count as a potential artefact. For the selection; the check of everything uses the defaults"),
				settings.DistanceTolerance);
			settings.MinimumArea = EditorGUILayout.DoubleField(new GUIContent("Minimum area (m²)", "Smaller overlaps are left out. For the selection; the check of everything uses the defaults"), settings.MinimumArea);
			using (new EditorGUILayout.HorizontalScope())
			{
				// Allowed in play too: models built at run time (the space elevator's stations) exist nowhere else
				using (new EditorGUI.DisabledScope(Selection.objects.Length == 0))
				{
					if (GUILayout.Button($"Validate selection ({Selection.objects.Length})", GUILayout.Height(24)))
					{
						RunSelection();
						GUIUtility.ExitGUI();
					}
				}

				if (GUILayout.Button(new GUIContent("Validate every graph and prefab", "The check a build runs, about half a minute, with a Cancel"), GUILayout.Height(24)))
				{
					Set(ZFightingAssetCheck.Run(true), "Every graph and prefab, checked just now", true);
					GUIUtility.ExitGUI();
				}

				using (new EditorGUI.DisabledScope(!File.Exists(ZFightingAssetCheck.ReportPath)))
				{
					if (GUILayout.Button(new GUIContent("Show last check", "The table the last check of everything wrote, a build's included"), GUILayout.Height(24), GUILayout.Width(120)))
					{
						message = null;
						LoadReport();
					}
				}
			}
		}

		private void DrawFilters()
		{
			using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
			{
				EditorGUI.BeginChangeCheck();
				inGameOnly = GUILayout.Toggle(inGameOnly, new GUIContent("In game only", "Only the models the game has loaded while played in the editor, the graphs they are built from, and the prefabs"),
					EditorStyles.toolbarButton, GUILayout.Width(90));
				for (int bucket = 0; bucket < FilterNames.Length; bucket++)
				{
					show[bucket] = GUILayout.Toggle(show[bucket], $"{FilterNames[bucket]} {counts[bucket]}", EditorStyles.toolbarButton, GUILayout.Width(80));
				}

				GUILayout.FlexibleSpace();
				search = GUILayout.TextField(search ?? "", EditorStyles.toolbarSearchField, GUILayout.Width(240));
				if (EditorGUI.EndChangeCheck())
				{
					Refilter();
				}

				GUILayout.Label($"{shown.Count} shown", EditorStyles.miniLabel, GUILayout.Width(70));
			}
		}

		private void DrawTable()
		{
			Rect headerRect = GUILayoutUtility.GetRect(0, header.height, GUILayout.ExpandWidth(true));
			header.OnGUI(headerRect, scroll.x);
			Rect area = GUILayoutUtility.GetRect(0, 100000, 120, 100000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
			Rect content = new Rect(0, 0, header.state.widthOfAllVisibleColumns, shown.Count * RowHeight);
			scroll = GUI.BeginScrollView(area, scroll, content);
			int first = Mathf.Max(0, (int)(scroll.y / RowHeight));
			int last = Mathf.Min(shown.Count, first + (int)(area.height / RowHeight) + 2);
			for (int r = first; r < last; r++)
			{
				DrawRow(shown[r], r, new Rect(0, r * RowHeight, Mathf.Max(content.width, area.width), RowHeight));
			}

			GUI.EndScrollView();
		}

		private void DrawRow(ZFightingValidation result, int index, Rect rect)
		{
			if (result == chosen)
			{
				EditorGUI.DrawRect(rect, new Color(0.24f, 0.37f, 0.59f, 0.6f));
			}
			else if (index % 2 == 1)
			{
				EditorGUI.DrawRect(rect, new Color(0, 0, 0, 0.06f));
			}

			int[] visible = header.state.visibleColumns;
			for (int v = 0; v < visible.Length; v++)
			{
				Rect cell = header.GetColumnRect(v);
				cell.y = rect.y;
				cell.height = rect.height;
				cell.xMin += 4;
				if (visible[v] == 0)
				{
					Color before = GUI.contentColor;
					GUI.contentColor = Colour(result.Verdict);
					GUI.Label(cell, Cell(result, 0), EditorStyles.boldLabel);
					GUI.contentColor = before;
				}
				else
				{
					GUI.Label(cell, Cell(result, visible[v]), EditorStyles.label);
				}
			}

			Event e = Event.current;
			if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
			{
				chosen = result;
				Object model = Model(result);
				if (model != null)
				{
					Selection.activeObject = model;
					EditorGUIUtility.PingObject(model);
					if (e.clickCount == 2 && result.Confirmed + result.Potential > 0)
					{
						ZFightingDetectorWindow.OpenOn(model);
					}
				}

				e.Use();
				Repaint();
			}
		}

		private void DrawChosen()
		{
			if (chosen == null)
			{
				return;
			}

			EditorGUILayout.Space();
			EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(chosen.Path) ? chosen.Name : chosen.Path, EditorStyles.boldLabel, GUILayout.Height(RowHeight));
			string numbers = $"{chosen.Verdict}: {chosen.Triangles:N0} triangles, {chosen.Confirmed:N0} overlapping pairs ({chosen.ConfirmedArea:0.###} m²), " +
				$"{chosen.Potential:N0} potential ({chosen.PotentialArea:0.###} m²), {chosen.Hidden:N0} that can't show ({chosen.HiddenArea:0.###} m²).";
			EditorGUILayout.LabelField($"{numbers} {Detail(chosen)}", EditorStyles.wordWrappedLabel);
			using (new EditorGUILayout.HorizontalScope())
			{
				Object model = Model(chosen);
				using (new EditorGUI.DisabledScope(model == null))
				{
					if (GUILayout.Button("Select", GUILayout.Width(110)))
					{
						Selection.activeObject = model;
						EditorGUIUtility.PingObject(model);
					}
				}

				using (new EditorGUI.DisabledScope(model == null || chosen.Confirmed + chosen.Potential == 0))
				{
					if (GUILayout.Button(new GUIContent("Open in Detector", "Analyses it in the Z-Fighting Detector, which shows where"), GUILayout.Width(130)))
					{
						ZFightingDetectorWindow.OpenOn(model);
						GUIUtility.ExitGUI();
					}
				}
			}

			EditorGUILayout.Space();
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

		private void RunSelection()
		{
			List<Object> models = ZFightingValidator.Models(Selection.objects);
			List<ZFightingValidation> done = new List<ZFightingValidation>();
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

					done.Add(ZFightingValidator.Validate(models[i], settings.Copy()));
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
			}

			if (models.Count == 0)
			{
				return;
			}

			Set(done, "The selection", false);
			Debug.Log($"Z-Fighting Validator: {ZFightingValidator.Summary(done)}, in {watch.Elapsed.TotalSeconds:0.0} s");
		}
	}
}
