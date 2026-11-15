using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using GeometryNodes;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Heliopause.MeshAnalysis.Editor
{
	/// Tools &gt; Mesh Analysis &gt; Z-Fighting Detector (Majeric, 2026-11-03): finds triangles that may Z-fight in the
	/// selection, the scene, a mesh asset or a Geometry Nodes graph, lists them grouped by the two things that overlap, and shows
	/// them in the Scene View. The triangles are gathered here, on the main thread; the comparing runs on worker threads, so
	/// the editor stays free and the run can be cancelled. Nothing is ever changed in the meshes
	public class ZFightingDetectorWindow : EditorWindow
	{
		private enum Source
		{
			Selection,
			Scene,
			MeshAsset,
			Graph
		}

		private const float RowHeight = 18;
		private const float Indent = 16;

		[SerializeField] private Source input = Source.Selection;
		[SerializeField] private Mesh mesh;
		[SerializeField] private GeometryGraph graph;
		[SerializeField] private ZFightingSettings settings = new ZFightingSettings();
		[SerializeField] private bool settingsOpen = true;

		private MeshTriangleExtractor.Extraction extraction;
		private ZFightingReport report;
		private Task<ZFightingReport> running;
		private CancellationTokenSource cancel;
		private ZFightingProgress progress;
		private string message;

		private MultiColumnHeader header;
		private readonly List<(ZFightingGroup Group, int Member)> rows = new List<(ZFightingGroup, int)>();
		private readonly HashSet<ZFightingGroup> open = new HashSet<ZFightingGroup>();
		private ZFightingGroup chosenGroup;
		private Vector2 scroll;

		[MenuItem("Tools/Mesh Analysis/Z-Fighting Detector")]
		public static void Open()
		{
			GetWindow<ZFightingDetectorWindow>("Z-Fighting Detector");
		}

		/// Opens the window on one model and analyses it: a mesh, a graph, or an object (a prefab or scene object, which is
		/// selected, as the window reads objects from the selection)
		public static void OpenOn(Object target)
		{
			ZFightingDetectorWindow window = GetWindow<ZFightingDetectorWindow>("Z-Fighting Detector");
			if (window.running != null)
			{
				return;
			}

			switch (target)
			{
				case Mesh meshAsset:
					window.input = Source.MeshAsset;
					window.mesh = meshAsset;
					break;
				case GeometryGraph graphAsset:
					window.input = Source.Graph;
					window.graph = graphAsset;
					break;
				default:
					window.input = Source.Selection;
					Selection.activeObject = target;
					break;
			}

			window.Analyse();
		}

		private void OnEnable()
		{
			ZFightingSceneVisualizer.Picked += OnPicked;
			MultiColumnHeaderState.Column[] columns =
			{
				Column("Kind", 150), Column("Evidence", 120), Column("Objects", 240), Column("Meshes", 180), Column("Pairs", 50),
				Column("Area (m²)", 80), Column("Gap (m)", 70), Column("Angle (°)", 60), Column("Position", 170)
			};
			header = new MultiColumnHeader(new MultiColumnHeaderState(columns)) { height = RowHeight + 4 };
			header.sortingChanged += _ => SortGroups();
		}

		private void OnDisable()
		{
			ZFightingSceneVisualizer.Picked -= OnPicked;
			cancel?.Cancel();
			ZFightingSceneVisualizer.Clear();
		}

		private static MultiColumnHeaderState.Column Column(string title, float width) =>
			new MultiColumnHeaderState.Column { headerContent = new GUIContent(title), width = width, minWidth = 40, canSort = true, autoResize = false };

		private void Update()
		{
			if (running == null)
			{
				return;
			}

			if (!running.IsCompleted)
			{
				Repaint();
				return;
			}

			if (running.IsCanceled)
			{
				message = "Cancelled.";
			}
			else if (running.IsFaulted)
			{
				Exception e = running.Exception?.GetBaseException();
				message = "Failed: " + e?.Message;
				Debug.LogException(e);
			}
			else
			{
				report = running.Result;
				message = null;
				open.Clear();
				chosenGroup = null;
				SortGroups();
				ZFightingSceneVisualizer.Show(report, extraction.Set);
			}

			running = null;
			cancel?.Dispose();
			cancel = null;
			Repaint();
		}

		private void OnGUI()
		{
			DrawInput();
			DrawSettings();
			EditorGUILayout.Space();
			if (running != null)
			{
				Rect bar = EditorGUILayout.GetControlRect(false, RowHeight + 2);
				EditorGUI.ProgressBar(new Rect(bar.x, bar.y, bar.width - 80, bar.height), progress.Fraction, $"{progress.Phase}... {progress.Fraction:P0}");
				if (GUI.Button(new Rect(bar.xMax - 76, bar.y, 76, bar.height), "Cancel"))
				{
					cancel.Cancel();
				}

				return;
			}

			if (!string.IsNullOrEmpty(message))
			{
				EditorGUILayout.HelpBox(message, MessageType.Info);
			}

			if (report == null)
			{
				return;
			}

			DrawSummary();
			DrawResults();
			DrawSelected();
		}

		private void DrawInput()
		{
			input = (Source)GUILayout.Toolbar((int)input, new[] { "Selection", "Active scene", "Mesh asset", "Graph" });
			switch (input)
			{
				case Source.Selection:
					EditorGUILayout.LabelField($"The selected objects and their children ({Selection.gameObjects.Length} selected).", EditorStyles.miniLabel);
					break;
				case Source.Scene:
					EditorGUILayout.LabelField($"Every drawn mesh in {SceneManager.GetActiveScene().name}.", EditorStyles.miniLabel);
					break;
				case Source.MeshAsset:
					mesh = (Mesh)EditorGUILayout.ObjectField("Mesh", mesh, typeof(Mesh), false);
					break;
				case Source.Graph:
					graph = (GeometryGraph)EditorGUILayout.ObjectField("Graph", graph, typeof(GeometryGraph), false);
					break;
			}

			using (new EditorGUI.DisabledScope(running != null || !Ready()))
			{
				if (GUILayout.Button("Analyse", GUILayout.Height(24)))
				{
					Analyse();
				}
			}
		}

		private bool Ready()
		{
			switch (input)
			{
				case Source.Selection:
					return Selection.gameObjects.Length > 0;
				case Source.MeshAsset:
					return mesh != null;
				case Source.Graph:
					return graph != null;
				default:
					return true;
			}
		}

		private void DrawSettings()
		{
			settingsOpen = EditorGUILayout.Foldout(settingsOpen, "Tolerances", true);
			if (!settingsOpen)
			{
				return;
			}

			EditorGUI.indentLevel++;
			settings.DistanceTolerance = Math.Max(0, EditorGUILayout.DoubleField(new GUIContent("Distance (m)", "Surfaces closer than this over an overlap are reported"), settings.DistanceTolerance));
			settings.AngleTolerance = Math.Max(0, EditorGUILayout.DoubleField(new GUIContent("Angle (°)", "Planes within this angle of each other count as parallel"), settings.AngleTolerance));
			settings.MinimumArea = Math.Max(0, EditorGUILayout.DoubleField(new GUIContent("Minimum area (m²)", "Smaller overlaps are left out"), settings.MinimumArea));
			settings.CrossMesh = EditorGUILayout.Toggle(new GUIContent("Across meshes", "Compare different renderers' triangles, not only each mesh's own"), settings.CrossMesh);
			settings.Intersections = EditorGUILayout.Toggle(new GUIContent("Crossings", "Look for triangles crossing at a shallow angle"), settings.Intersections);
			using (new EditorGUI.DisabledScope(!settings.Intersections))
			{
				settings.ShallowAngle = Math.Max(0, EditorGUILayout.DoubleField(new GUIContent("Shallow below (°)", "Crossings shallower than this are a risk"), settings.ShallowAngle));
				settings.OrdinaryIntersections = EditorGUILayout.Toggle(new GUIContent("Steep crossings too", "Also list ordinary, steep crossings"), settings.OrdinaryIntersections);
			}

			settings.DuplicateTolerance = Math.Max(0, EditorGUILayout.DoubleField(new GUIContent("Same point within (m)", "Corners this close are one point"), settings.DuplicateTolerance));
			settings.CoplanarTolerance = Math.Max(0, EditorGUILayout.DoubleField(new GUIContent("Coplanar within (m)", "A gap under this counts as none"), settings.CoplanarTolerance));
			EditorGUI.BeginChangeCheck();
			ZFightingSceneVisualizer.Enabled = EditorGUILayout.Toggle("Show in Scene View", ZFightingSceneVisualizer.Enabled);
			ZFightingSceneVisualizer.Offset = Mathf.Max(0, EditorGUILayout.FloatField(new GUIContent("Overlay lift (m)", "How far the red overlay sits off the surface"), ZFightingSceneVisualizer.Offset));
			if (EditorGUI.EndChangeCheck())
			{
				SceneView.RepaintAll();
			}

			EditorGUI.indentLevel--;
		}

		private void Analyse()
		{
			switch (input)
			{
				case Source.Selection:
					extraction = MeshTriangleExtractor.FromGameObjects(Selection.gameObjects, string.Join(", ", Selection.gameObjects.Select(g => g.name).Take(3)));
					break;
				case Source.Scene:
					extraction = MeshTriangleExtractor.FromScene(SceneManager.GetActiveScene());
					break;
				case Source.MeshAsset:
					extraction = MeshTriangleExtractor.FromMesh(mesh);
					break;
				case Source.Graph:
					extraction = MeshTriangleExtractor.FromGraph(graph);
					break;
			}

			report = null;
			ZFightingSceneVisualizer.Clear();
			progress = new ZFightingProgress();
			cancel = new CancellationTokenSource();
			ZFightingSettings copy = settings.Copy();
			TriangleSet set = extraction.Set;
			CancellationToken token = cancel.Token;
			ZFightingProgress shared = progress;
			running = Task.Run(() => TriangleOverlapAnalyzer.Analyze(set, copy, shared, token), token);
		}

		private void DrawSummary()
		{
			string where = extraction.AtOrigin ? " (drawn at the world origin)" : "";
			EditorGUILayout.LabelField(
				$"{extraction.Title}{where}: {report.Triangles:N0} triangles from {extraction.Set.Sources.Count} meshes, {report.CandidatePairs:N0} neighbouring pairs compared in {report.Seconds:0.0} s.",
				EditorStyles.wordWrappedMiniLabel);
			EditorGUILayout.LabelField(
				$"{report.Count(ConflictEvidence.ConfirmedOverlap):N0} confirmed overlaps, {report.Count(ConflictEvidence.PotentialArtifact):N0} potential artefacts, " +
				$"{report.Count(ConflictEvidence.Ordinary):N0} ordinary crossings, in {report.Groups.Count} groups. {report.Degenerate:N0} degenerate triangles skipped.",
				EditorStyles.wordWrappedLabel);
			if (report.Dropped > 0)
			{
				EditorGUILayout.HelpBox($"{report.Dropped:N0} more conflicts were found than are kept ({report.Settings.MaxConflicts:N0}).", MessageType.Warning);
			}

			if (extraction.Unreadable.Count > 0)
			{
				EditorGUILayout.HelpBox($"Not readable, so not analysed (turn on Read/Write in their import settings): {string.Join(", ", extraction.Unreadable.Distinct().Take(8))}", MessageType.Warning);
			}

			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("Export CSV"))
			{
				Export("csv", ZFightingReportExporter.ToCsv(report, extraction.Set));
			}

			if (GUILayout.Button("Export JSON"))
			{
				Export("json", ZFightingReportExporter.ToJson(report, extraction.Set));
			}

			if (GUILayout.Button("Clear"))
			{
				report = null;
				ZFightingSceneVisualizer.Clear();
			}

			EditorGUILayout.EndHorizontal();
		}

		private void Export(string extension, string text)
		{
			string path = EditorUtility.SaveFilePanel("Export Z-fighting report", "", $"Z-fighting {extraction.Title}.{extension}", extension);
			if (!string.IsNullOrEmpty(path))
			{
				File.WriteAllText(path, text);
			}

			GUIUtility.ExitGUI();
		}

		private void DrawResults()
		{
			if (report == null || report.Groups.Count == 0)
			{
				return;
			}

			Rect headerRect = GUILayoutUtility.GetRect(0, header.height, GUILayout.ExpandWidth(true));
			header.OnGUI(headerRect, scroll.x);
			Rect area = GUILayoutUtility.GetRect(0, 100000, 120, position.height * 0.6f, GUILayout.ExpandWidth(true));
			Rect content = new Rect(0, 0, header.state.widthOfAllVisibleColumns, rows.Count * RowHeight);
			scroll = GUI.BeginScrollView(area, scroll, content);
			int first = Mathf.Max(0, (int)(scroll.y / RowHeight));
			int last = Mathf.Min(rows.Count, first + (int)(area.height / RowHeight) + 2);
			for (int r = first; r < last; r++)
			{
				DrawRow(r, new Rect(0, r * RowHeight, content.width, RowHeight));
			}

			GUI.EndScrollView();
		}

		private void DrawRow(int index, Rect rect)
		{
			(ZFightingGroup group, int member) = rows[index];
			bool isGroup = member < 0;
			int conflict = isGroup ? -1 : group.Members[member];
			bool chosen = isGroup ? group == chosenGroup && ZFightingSceneVisualizer.Selected < 0 : conflict == ZFightingSceneVisualizer.Selected;
			if (chosen)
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
				string text = isGroup ? GroupCell(group, visible[v]) : MemberCell(report.Conflicts[conflict], group, visible[v]);
				if (visible[v] == 0)
				{
					if (isGroup)
					{
						bool wasOpen = open.Contains(group);
						bool nowOpen = EditorGUI.Foldout(new Rect(cell.x, cell.y, Indent, cell.height), wasOpen, GUIContent.none, true);
						if (nowOpen != wasOpen)
						{
							Toggle(group, nowOpen);
						}
					}

					cell.xMin += Indent * (isGroup ? 1 : 2);
				}

				GUI.Label(cell, text, EditorStyles.label);
			}

			Event e = Event.current;
			if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition) && e.mousePosition.x > Indent)
			{
				Choose(group, conflict, e.clickCount == 2);
				e.Use();
			}
		}

		private string GroupCell(ZFightingGroup g, int column)
		{
			TriangleSet set = extraction.Set;
			TriangleSource a = set.Sources[g.SourceA], b = set.Sources[g.SourceB];
			switch (column)
			{
				case 0:
					return g.Kind.ToString();
				case 1:
					return Evidence(g.Evidence);
				case 2:
					return g.SourceA == g.SourceB ? a.ObjectName : $"{a.ObjectName} / {b.ObjectName}";
				case 3:
					return a.MeshName == b.MeshName ? a.MeshName : $"{a.MeshName} / {b.MeshName}";
				case 4:
					return g.Members.Count.ToString("N0");
				case 5:
					return g.TotalArea.ToString("0.####");
				case 6:
					return g.MeanSeparation.ToString("0.#####");
				case 7:
					return g.MaxAngleDegrees.ToString("0.##");
				default:
					return g.Centre.ToString();
			}
		}

		private string MemberCell(ZFightingConflict c, ZFightingGroup g, int column)
		{
			TriangleSet set = extraction.Set;
			switch (column)
			{
				case 0:
					return $"#{set.Index(c.TriangleA)} (sub {set.Submesh(c.TriangleA)}) and #{set.Index(c.TriangleB)} (sub {set.Submesh(c.TriangleB)})";
				case 1:
					return c.OppositeFacing ? "facing apart" : "";
				case 2:
					return set.Source(c.TriangleA) == set.Source(c.TriangleB) ? set.Sources[set.Source(c.TriangleA)].ObjectName : $"{set.Sources[set.Source(c.TriangleA)].ObjectName} / {set.Sources[set.Source(c.TriangleB)].ObjectName}";
				case 3:
					return "";
				case 4:
					return "";
				case 5:
					return c.Kind == ConflictKind.ShallowIntersection || c.Kind == ConflictKind.Intersection ? $"{c.Length:0.###} m long" : c.Area.ToString("0.####");
				case 6:
					return c.Separation.ToString("0.#####");
				case 7:
					return c.AngleDegrees.ToString("0.##");
				default:
					return c.Position.ToString();
			}
		}

		private static string Evidence(ConflictEvidence evidence)
		{
			switch (evidence)
			{
				case ConflictEvidence.ConfirmedOverlap:
					return "Confirmed overlap";
				case ConflictEvidence.PotentialArtifact:
					return "Potential artefact";
				default:
					return "Ordinary";
			}
		}

		private void Toggle(ZFightingGroup group, bool isOpen)
		{
			if (isOpen)
			{
				open.Add(group);
			}
			else
			{
				open.Remove(group);
			}

			Flatten();
		}

		private void Choose(ZFightingGroup group, int conflict, bool frame)
		{
			chosenGroup = group;
			ZFightingSceneVisualizer.Highlighted = new HashSet<int>(group.Members);
			ZFightingSceneVisualizer.Selected = conflict;
			if (frame)
			{
				if (conflict >= 0)
				{
					ZFightingSceneVisualizer.Frame(conflict);
				}
				else
				{
					ZFightingSceneVisualizer.Frame(group.Min, group.Max);
				}
			}

			SceneView.RepaintAll();
			Repaint();
		}

		private void OnPicked(int conflict)
		{
			if (report == null)
			{
				return;
			}

			chosenGroup = report.Groups.FirstOrDefault(g => g.Members.Contains(conflict));
			if (chosenGroup != null && !open.Contains(chosenGroup))
			{
				Toggle(chosenGroup, true);
			}

			Repaint();
		}

		private void DrawSelected()
		{
			int selected = ZFightingSceneVisualizer.Selected;
			if (report == null || selected < 0 || selected >= report.Conflicts.Count)
			{
				EditorGUILayout.LabelField("Click a row to show its pair; double-click to frame it in the Scene View.", EditorStyles.miniLabel);
				return;
			}

			ZFightingConflict c = report.Conflicts[selected];
			TriangleSet set = extraction.Set;
			EditorGUILayout.LabelField($"{c.Kind}: {Evidence(c.Evidence)}{(c.OppositeFacing ? ", facing apart" : "")}", EditorStyles.boldLabel);
			Side("A", c.TriangleA);
			Side("B", c.TriangleB);
			EditorGUILayout.LabelField($"At {c.Position}, area {c.Area:0.#####} m², gap {c.Separation:0.######} m, angle {c.AngleDegrees:0.###}°" +
			                           (c.Length > 0 ? $", crossing {c.Length:0.###} m long" : ""));
			EditorGUILayout.BeginHorizontal();
			if (GUILayout.Button("Frame"))
			{
				ZFightingSceneVisualizer.Frame(selected);
			}

			Object ownerA = extraction.Owners[set.Source(c.TriangleA)], ownerB = extraction.Owners[set.Source(c.TriangleB)];
			if (GUILayout.Button("Select objects"))
			{
				Selection.objects = new[] { ownerA, ownerB }.Distinct().ToArray();
			}

			EditorGUILayout.EndHorizontal();

			void Side(string label, int t)
			{
				TriangleSource s = set.Sources[set.Source(t)];
				EditorGUILayout.LabelField($"{label}: {s.ObjectName}, mesh {s.MeshName}, submesh {set.Submesh(t)}, triangle {set.Index(t)}{(s.Mirrored ? " (mirrored)" : "")}");
			}
		}

		private void SortGroups()
		{
			if (report == null)
			{
				return;
			}

			int column = header.sortedColumnIndex;
			if (column >= 0)
			{
				bool ascending = header.IsSortedAscending(column);
				Comparison<ZFightingGroup> by = Comparer(column);
				report.Groups.Sort((x, y) => ascending ? by(x, y) : by(y, x));
			}

			Flatten();
		}

		private Comparison<ZFightingGroup> Comparer(int column)
		{
			TriangleSet set = extraction.Set;
			switch (column)
			{
				case 0:
					return (x, y) => x.Kind.CompareTo(y.Kind);
				case 1:
					return (x, y) => x.Evidence.CompareTo(y.Evidence);
				case 2:
					return (x, y) => string.CompareOrdinal(set.Sources[x.SourceA].ObjectName, set.Sources[y.SourceA].ObjectName);
				case 3:
					return (x, y) => string.CompareOrdinal(set.Sources[x.SourceA].MeshName, set.Sources[y.SourceA].MeshName);
				case 4:
					return (x, y) => x.Members.Count.CompareTo(y.Members.Count);
				case 5:
					return (x, y) => x.TotalArea.CompareTo(y.TotalArea);
				case 6:
					return (x, y) => x.MeanSeparation.CompareTo(y.MeanSeparation);
				case 7:
					return (x, y) => x.MaxAngleDegrees.CompareTo(y.MaxAngleDegrees);
				default:
					return (x, y) => x.Centre.X.CompareTo(y.Centre.X);
			}
		}

		private void Flatten()
		{
			rows.Clear();
			if (report == null)
			{
				return;
			}

			foreach (ZFightingGroup group in report.Groups)
			{
				rows.Add((group, -1));
				if (!open.Contains(group))
				{
					continue;
				}

				for (int m = 0; m < group.Members.Count; m++)
				{
					rows.Add((group, m));
				}
			}
		}
	}
}
