using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Looks inside one cell's plan, read straight from the pack as the streamer will read it: the cell drawn with each
	/// layer that can be switched on and off, what lies under the pointer (with the ground's edited height there), and
	/// everything the plan holds as text. Pick a cell by number, from the World Layout window's maps, or by clicking a
	/// neighbour in the picture
	public class CellInspectorWindow : EditorWindow
	{
		private const string BodyPref = "Layout.Body";
		private const string CellPref = "Layout.InspectedCell";

		private string bodyName;
		private int cell;
		private CellPlan plan;
		private long size;
		private Texture2D picture;
		private float metres;
		private float zoom = 1;
		private Vector2 scroll;
		private CellLayers layers = CellLayers.All;
		private WorldHeights heights;
		private LayoutSettings settings;
		private string error;

		[MenuItem("Heliopause/Cell Inspector")]
		public static void Open()
		{
			CellInspectorWindow window = GetWindow<CellInspectorWindow>("Cell Inspector");
			window.minSize = new Vector2(420, 500);
			window.Show();
		}

		/// Open the inspector on a cell of a body
		public static void Inspect(string bodyName, int cell)
		{
			CellInspectorWindow window = GetWindow<CellInspectorWindow>("Cell Inspector");
			window.minSize = new Vector2(420, 500);
			window.bodyName = bodyName;
			window.Load(cell);
			window.Show();
			window.Focus();
		}

		private void OnEnable()
		{
			bodyName ??= EditorPrefs.GetString(BodyPref, "Humble Abode");
			wantsMouseMove = true;
			if (plan == null)
			{
				Load(EditorPrefs.GetInt(CellPref, 0));
			}
		}

		private void OnDisable()
		{
			if (picture)
			{
				DestroyImmediate(picture);
			}
		}

		private void Load(int wanted)
		{
			error = null;
			string path = CellPackBaker.PathFor(bodyName);
			if (!System.IO.File.Exists(path))
			{
				error = "No cell plans yet: write them from the World Layout window.";
				plan = null;
				return;
			}
			try
			{
				using CellPack.Reader reader = new CellPack.Reader(path);
				cell = Mathf.Clamp(wanted, 0, reader.Count - 1);
				plan = reader.Read(cell);
				size = reader.Size(cell);
			}
			catch (System.Exception e)
			{
				error = $"The cell plans couldn't be read ({e.Message}): write them again from the World Layout window.";
				plan = null;
				return;
			}
			EditorPrefs.SetInt(CellPref, cell);
			settings = LayoutSettingsAssets.For(bodyName);
			heights ??= WorldHeightsBaker.Load(bodyName);
			Redraw();
		}

		private void Redraw()
		{
			if (picture)
			{
				DestroyImmediate(picture);
			}
			picture = null;
			if (plan == null)
			{
				return;
			}
			float reach = 0;
			foreach (Vector2 corner in plan.corners)
			{
				reach = Mathf.Max(reach, corner.magnitude);
			}
			metres = Mathf.Max(60, reach * 2.6f) / zoom;
			picture = LayoutPictures.CellFromPlan(plan, metres, 512, settings != null ? settings.lanes : LaneSettings.Default, layers);
		}

		private void OnGUI()
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUILayout.LabelField(bodyName, EditorStyles.boldLabel, GUILayout.Width(120));
				if (GUILayout.Button("◀", GUILayout.Width(28)))
				{
					Load(cell - 1);
				}
				int chosen = EditorGUILayout.DelayedIntField(cell, GUILayout.Width(70));
				if (chosen != cell)
				{
					Load(chosen);
				}
				if (GUILayout.Button("▶", GUILayout.Width(28)))
				{
					Load(cell + 1);
				}
				GUILayout.FlexibleSpace();
				if (GUILayout.Button("Reload", GUILayout.Width(60)))
				{
					heights = null;
					Load(cell);
				}
			}
			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUILayout.LabelField("Find the next cell with", GUILayout.Width(140));
				foreach ((string label, System.Func<CellPlan, bool> wanted) in new (string, System.Func<CellPlan, bool>)[]
				         {
					         ("a settlement", p => p.settlement >= 0), ("a railway", p => p.pieces.Exists(x => WorldCorridors.IsRailway(x.kind))),
					         ("a river", p => p.pieces.Exists(x => x.kind == ClaimKind.River)), ("a special place", p => p.specials.Count > 0),
				         })
				{
					if (GUILayout.Button(label))
					{
						FindNext(wanted);
					}
				}
			}
			if (error != null)
			{
				EditorGUILayout.HelpBox(error, MessageType.Info);
				return;
			}
			if (plan == null)
			{
				return;
			}

			CellLayers before = layers;
			layers = (CellLayers)EditorGUILayout.EnumFlagsField("Layers", layers);
			float newZoom = EditorGUILayout.Slider("Zoom", zoom, 0.5f, 6);
			if (layers != before || !Mathf.Approximately(newZoom, zoom))
			{
				zoom = newZoom;
				Redraw();
			}

			scroll = EditorGUILayout.BeginScrollView(scroll);
			DrawPicture();
			EditorGUILayout.Space();
			EditorGUILayout.LabelField(Describe(), EditorStyles.wordWrappedLabel);
			EditorGUILayout.Space();
			EditorGUILayout.LabelField("Neighbours (click to go there)", EditorStyles.boldLabel);
			using (new EditorGUILayout.HorizontalScope())
			{
				for (int k = 0; k < plan.neighbours.Length; k++)
				{
					if (GUILayout.Button($"{plan.neighbours[k]} ({plan.edges[k]})"))
					{
						Load(plan.neighbours[k]);
						GUIUtility.ExitGUI();
					}
				}
			}
			EditorGUILayout.EndScrollView();
		}

		private void FindNext(System.Func<CellPlan, bool> wanted)
		{
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(bodyName));
			for (int step = 1; step < reader.Count; step++)
			{
				int c = (cell + step) % reader.Count;
				if (wanted(reader.Read(c)))
				{
					Load(c);
					return;
				}
			}
			ShowNotification(new GUIContent("None found"));
		}

		/// The picture, with what lies under the pointer read out; a click outside the cell goes to the cell there
		private void DrawPicture()
		{
			if (!picture)
			{
				return;
			}
			float side = Mathf.Min(position.width - 24, 640);
			Rect rect = GUILayoutUtility.GetRect(side, side, GUILayout.ExpandWidth(false));
			GUI.DrawTexture(rect, picture, ScaleMode.StretchToFill);
			Event e = Event.current;
			string readout = "Point at the picture for what lies there; click outside the cell to go to the cell there";
			if (rect.Contains(e.mousePosition))
			{
				Vector2 local = new Vector2(((e.mousePosition.x - rect.x) / rect.width - 0.5f) * metres, (0.5f - (e.mousePosition.y - rect.y) / rect.height) * metres);
				readout = Under(local);
				if (e.type == EventType.MouseDown && !WorldStreets.Inside(plan.corners, local))
				{
					WorldCells cells = WorldCellsBaker.Load(bodyName);
					if (cells != null)
					{
						Load(cells.CellAt(plan.ToWorld(local)));
						e.Use();
						GUIUtility.ExitGUI();
					}
				}
			}
			EditorGUILayout.LabelField(readout, EditorStyles.wordWrappedLabel);
			EditorGUILayout.LabelField(
				"Ground by cover or use; edges: lanes tan, hedges green, walls grey, fences brown; rivers blue, railways dark (their earthworks paler); plots by age, red-brown to pale; benches shaded by level; streets white, terrace paths sand; spots and special places as discs",
				EditorStyles.wordWrappedMiniLabel);
			if (e.type == EventType.MouseMove)
			{
				Repaint();
			}
		}

		/// What lies at a point of the cell's frame, as a line
		private string Under(Vector2 local)
		{
			StringBuilder text = new StringBuilder($"{local.x:F1} m east, {local.y:F1} m north");
			if (!WorldStreets.Inside(plan.corners, local))
			{
				return text.Append(": outside this cell").ToString();
			}
			if (heights != null)
			{
				Vector3 world = plan.ToWorld(local);
				float ground = heights.HeightAt(world);
				float edited = plan.EditedHeight(local, ground, settings != null ? settings.groundEdits : GroundEditSettings.Default);
				text.Append($"; ground {ground:F2} m");
				if (Mathf.Abs(edited - ground) > 0.005f)
				{
					text.Append($", edited to {edited:F2} m ({edited - ground:+0.00;-0.00} m)");
				}
			}
			foreach (CellPiece piece in plan.pieces)
			{
				for (int i = 0; i < piece.points.Length - 1; i++)
				{
					Vector2 a = piece.points[i];
					Vector2 ab = piece.points[i + 1] - a;
					float t = Mathf.Clamp01(Vector2.Dot(local - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
					float d = (a + ab * t - local).magnitude;
					float half = Mathf.Lerp(piece.widths[i], piece.widths[i + 1], t) / 2;
					if (d <= half + piece.margin)
					{
						text.Append($"; {piece.kind} {(d <= half ? "" : "margin ")}{d:F1} m from its line");
						if (piece.track != null && !float.IsNaN(piece.track[i]))
						{
							text.Append($", track {Mathf.Lerp(piece.track[i], piece.track[i + 1], t):F1} m");
						}
						break;
					}
				}
			}
			foreach (CellSpot spot in plan.spots)
			{
				if ((spot.centre - local).magnitude <= spot.radius)
				{
					text.Append($"; {spot.kind}{(float.IsNaN(spot.level) ? "" : $" (pad at {spot.level:F1} m)")}");
				}
			}
			foreach (CellPath path in plan.paths)
			{
				Vector2 ab = path.b - path.a;
				float t = Mathf.Clamp01(Vector2.Dot(local - path.a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				if ((path.a + ab * t - local).magnitude <= path.width / 2)
				{
					text.Append($"; {path.kind.ToString().ToLowerInvariant()} path, {path.width:F1} m wide");
				}
			}
			for (int i = 0; i < plan.plots.Count; i++)
			{
				if (WorldStreets.Inside(plan.plots[i].corners, local))
				{
					text.Append($"; plot {i} of {plan.plots.Count}, {WorldStreets.Area(plan.plots[i].corners):F0} m², ring {plan.plots[i].ring}");
				}
			}
			foreach (CellBench bench in plan.benches)
			{
				if (WorldStreets.Inside(bench.corners, local))
				{
					text.Append($"; bench at {bench.level:F2} m");
				}
			}
			return text.ToString();
		}

		/// Everything the plan holds, as text
		private string Describe()
		{
			StringBuilder text = new StringBuilder();
			text.AppendLine($"Cell {plan.cell}: {size} bytes in the pack, {plan.corners.Length} corners, {WorldStreets.Area(plan.corners) / 10000:F2} ha");
			text.AppendLine($"Use {plan.use}, cover {plan.cover}, shore {plan.shore}, climate {plan.band} (wetness {plan.wetness:F2}), usable {plan.usable:P0}");
			text.AppendLine($"Region {plan.region}, settlement {(plan.settlement >= 0 ? $"{plan.settlement}, ring {plan.ring}" : "none")}" +
			                (plan.terraceStep > 0 ? $", terraced (step {plan.terraceStep:F2} m)" : ""));
			Dictionary<string, int> edges = new Dictionary<string, int>();
			foreach (EdgeKind edge in plan.edges)
			{
				edges[edge.ToString()] = edges.TryGetValue(edge.ToString(), out int n) ? n + 1 : 1;
			}
			text.AppendLine("Edges: " + string.Join(", ", Counted(edges)));
			foreach (CellPiece piece in plan.pieces)
			{
				float low = float.PositiveInfinity;
				float high = float.NegativeInfinity;
				foreach (float w in piece.widths)
				{
					low = Mathf.Min(low, w);
					high = Mathf.Max(high, w);
				}
				text.Append($"{piece.kind}: {piece.points.Length} points, {low:F1} to {high:F1} m wide, margin {piece.margin:F1} m");
				if (piece.editHeight != null)
				{
					int structure = 0;
					float sides = 0;
					for (int i = 0; i < piece.editHeight.Length; i++)
					{
						structure += float.IsNaN(piece.editHeight[i]) ? 1 : 0;
						sides = Mathf.Max(sides, piece.editSides[i]);
					}
					text.Append($"; edit sides up to {sides:F1} m" + (structure > 0 ? $", {structure} points on a tunnel or viaduct" : ""));
				}
				text.AppendLine();
			}
			foreach (CellSpot spot in plan.spots)
			{
				text.AppendLine($"{spot.kind} at ({spot.centre.x:F0}, {spot.centre.y:F0}), radius {spot.radius:F0} m" + (float.IsNaN(spot.level) ? "" : $", pad at {spot.level:F1} m"));
			}
			foreach (CellSpecial special in plan.specials)
			{
				text.AppendLine($"Special place: {special.kind}{(WorldSpecialPlaces.IsHero(special.kind) ? " (hero)" : "")}");
			}
			if (plan.paths.Count > 0)
			{
				Dictionary<string, int> paths = new Dictionary<string, int>();
				foreach (CellPath path in plan.paths)
				{
					paths[path.kind.ToString()] = paths.TryGetValue(path.kind.ToString(), out int n) ? n + 1 : 1;
				}
				text.AppendLine("Paths: " + string.Join(", ", Counted(paths)));
			}
			if (plan.plots.Count > 0)
			{
				float smallest = float.PositiveInfinity;
				float largest = 0;
				foreach (CellPlot plot in plan.plots)
				{
					float area = WorldStreets.Area(plot.corners);
					smallest = Mathf.Min(smallest, area);
					largest = Mathf.Max(largest, area);
				}
				text.AppendLine($"Plots: {plan.plots.Count}, {smallest:F0} to {largest:F0} m²");
			}
			if (plan.benches.Count > 0)
			{
				float low = float.PositiveInfinity;
				float high = float.NegativeInfinity;
				foreach (CellBench bench in plan.benches)
				{
					low = Mathf.Min(low, bench.level);
					high = Mathf.Max(high, bench.level);
				}
				text.AppendLine($"Benches: {plan.benches.Count}, levels {low:F1} to {high:F1} m");
			}
			return text.ToString().TrimEnd();
		}

		private static IEnumerable<string> Counted(Dictionary<string, int> counts)
		{
			foreach (KeyValuePair<string, int> entry in counts)
			{
				yield return $"{entry.Value} {entry.Key.ToLowerInvariant()}";
			}
		}
	}
}
