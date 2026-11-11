using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Looks inside one cell's plan, read straight from the pack as the streamer will read it: the cell drawn with each
	/// layer that can be switched on and off, what lies under the pointer (with the ground's edited height there), and
	/// everything the plan holds as text. Pick a cell on the maps (the planet, then the ground round where you clicked),
	/// by number, from the World Layout window's maps, or by clicking a neighbour in the picture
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

		// The maps for picking: the whole planet, and the ground round a point of it with every cell drawn
		private bool mapsOpen = true;
		private Texture2D planetMap;
		private Texture2D areaMap;
		private Vector3 areaCentre;
		private float areaMetres = 1500;
		private WorldCells cells;
		private WorldClaims claims;
		private const int AreaSize = 400;
		private bool areaTried;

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
				Load(EditorPrefs.GetInt(CellPref, 0), false);
			}
		}

		/// A cell was chosen here (its body and plan), for a view that follows the inspector: the Planet Workshop turns to it.
		/// Not raised for the cell the window opens on again
		public static event System.Action<string, CellPlan> Selected;

		private void OnDisable()
		{
			foreach (Texture2D texture in new[] { picture, planetMap, areaMap })
			{
				if (texture)
				{
					DestroyImmediate(texture);
				}
			}
		}

		private void Load(int wanted, bool announce = true)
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
				using CellPack.Reader reader = new CellPack.Reader(path, LayoutSurfaces.For(bodyName));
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
			// The area map follows the cell, drawn again round it once it nears the edge
			if (areaMap && Vector3.Distance(areaCentre, plan.seed) > areaMetres * 0.35f)
			{
				DrawArea(plan.seed);
			}
			else if (areaMap)
			{
				DrawArea(areaCentre);
			}
			if (announce)
			{
				Selected?.Invoke(bodyName, plan);
			}
		}

		/// The ground round a point, with every cell's outline and the claims, and the chosen cell picked out
		private void DrawArea(Vector3 centre)
		{
			if (areaMap)
			{
				DestroyImmediate(areaMap);
			}
			areaMap = null;
			heights ??= WorldHeightsBaker.Load(bodyName);
			cells ??= WorldCellsBaker.Load(bodyName);
			claims ??= WorldClaimsBaker.Load(bodyName);
			if (heights == null || cells == null)
			{
				return;
			}
			areaCentre = centre;
			areaMap = LayoutPictures.CloseUp(heights, cells, centre, areaMetres, AreaSize, out float _, out float _, claims);
			areaMap.hideFlags = HideFlags.HideAndDontSave;
			Color[] pixels = areaMap.GetPixels();
			System.Threading.Tasks.Parallel.For(0, AreaSize, y =>
			{
				for (int x = 0; x < AreaSize; x++)
				{
					if (cells.CellAt(AreaPoint(x + 0.5f, y + 0.5f)) == cell)
					{
						pixels[y * AreaSize + x] = Color.Lerp(pixels[y * AreaSize + x], new Color(1f, 0.25f, 0.85f), 0.45f);
					}
				}
			});
			areaMap.SetPixels(pixels);
			areaMap.Apply();
		}

		/// A pixel of the area map back onto the planet, as LayoutPictures.CloseUp lays it out (north up)
		private Vector3 AreaPoint(float x, float y)
		{
			ISurface surface = LayoutSurfaces.For(bodyName);
			Vector3 up = surface.Up(areaCentre);
			Vector3 east = Vector3.Cross(Vector3.up, up).sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, up).normalized : Vector3.right;
			Vector3 north = Vector3.Cross(up, east);
			return surface.At(surface.Foot(areaCentre + (east * (x / AreaSize - 0.5f) + north * (y / AreaSize - 0.5f)) * areaMetres), surface.Level(areaCentre));
		}

		/// The planet's map to click on, and the ground round the click with every cell to pick from
		private void DrawMaps()
		{
			mapsOpen = EditorGUILayout.Foldout(mapsOpen, "Pick a cell on the map", true);
			if (!mapsOpen)
			{
				return;
			}
			heights ??= WorldHeightsBaker.Load(bodyName);
			if (heights == null)
			{
				EditorGUILayout.HelpBox("Bake the heights first.", MessageType.Info);
				return;
			}
			if (!planetMap)
			{
				string png = WorldLandUseBaker.MapPathFor(bodyName);
				if (!System.IO.File.Exists(png))
				{
					png = WorldCellsBaker.MapPathFor(bodyName);
				}
				if (System.IO.File.Exists(png))
				{
					planetMap = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
					planetMap.LoadImage(System.IO.File.ReadAllBytes(png));
				}
			}
			Event e = Event.current;
			float width = Mathf.Min(position.width - 24, 640);
			if (planetMap)
			{
				Rect rect = GUILayoutUtility.GetRect(width, width / 2, GUILayout.ExpandWidth(false));
				GUI.DrawTexture(rect, planetMap, ScaleMode.StretchToFill);
				if (plan != null)
				{
					Vector2 at = heights.Grid.MapPosition(plan.seed);
					Vector2 mark = new Vector2(rect.x + at.x * rect.width, rect.y + (1 - at.y) * rect.height);
					EditorGUI.DrawRect(new Rect(mark.x - 4, mark.y - 1, 9, 3), Color.magenta);
					EditorGUI.DrawRect(new Rect(mark.x - 1, mark.y - 4, 3, 9), Color.magenta);
				}
				if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
				{
					float u = (e.mousePosition.x - rect.x) / rect.width;
					float v = 1 - (e.mousePosition.y - rect.y) / rect.height;
					DrawArea(heights.Grid.MapPoint(u, v));
					e.Use();
				}
				EditorGUILayout.LabelField("The planet by land use: click it to see the ground there, then click a cell below", EditorStyles.wordWrappedMiniLabel);
			}
			// At first, the ground round the chosen cell
			if (!areaMap && plan != null && !areaTried)
			{
				areaTried = true;
				DrawArea(plan.seed);
			}
			if (!areaMap)
			{
				return;
			}
			float newMetres = EditorGUILayout.Slider("Area across (m)", areaMetres, 300, 6000);
			if (!Mathf.Approximately(newMetres, areaMetres))
			{
				areaMetres = newMetres;
				DrawArea(areaCentre);
			}
			float side = Mathf.Min(position.width - 24, 640);
			Rect area = GUILayoutUtility.GetRect(side, side, GUILayout.ExpandWidth(false));
			GUI.DrawTexture(area, areaMap, ScaleMode.StretchToFill);
			string readout = "Click a cell to inspect it (the chosen one is pink)";
			if (area.Contains(e.mousePosition) && cells != null)
			{
				float x = (e.mousePosition.x - area.x) / area.width * AreaSize;
				float y = (1 - (e.mousePosition.y - area.y) / area.height) * AreaSize;
				Vector3 point = AreaPoint(x, y);
				int under = cells.CellAt(point);
				readout = $"Cell {under}: {heights.HeightAt(point):F1} m; click to inspect it";
				if (e.type == EventType.MouseDown)
				{
					Load(under);
					e.Use();
					GUIUtility.ExitGUI();
				}
			}
			EditorGUILayout.LabelField(readout, EditorStyles.wordWrappedMiniLabel);
			if (e.type == EventType.MouseMove)
			{
				Repaint();
			}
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
					         ("a river", p => p.pieces.Exists(x => x.kind == ClaimKind.River)), ("a station", p => p.station), ("a special place", p => p.specials.Count > 0),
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
			DrawMaps();
			EditorGUILayout.Space();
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
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(bodyName), LayoutSurfaces.For(bodyName));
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
		private string Describe() => Describe(plan, size);

		/// A cell's text without the window, so an agent reads what the window shows, from an eval:
		/// return Layout.CellInspectorWindow.Text("Humble Abode", 10335);
		public static string Text(string body, int number)
		{
			string path = CellPackBaker.PathFor(body);
			if (!System.IO.File.Exists(path))
			{
				return "No cell plans yet: write them from the World Layout window.";
			}
			using CellPack.Reader reader = new CellPack.Reader(path, LayoutSurfaces.For(body));
			if (number < 0 || number >= reader.Count)
			{
				return $"No cell {number}: 0 to {reader.Count - 1}";
			}
			return Describe(reader.Read(number), reader.Size(number));
		}

		private static string Describe(CellPlan of, long bytes)
		{
			StringBuilder text = new StringBuilder();
			text.AppendLine($"Cell {of.cell}: {bytes} bytes in the pack, {of.corners.Length} corners, {WorldStreets.Area(of.corners) / 10000:F2} ha");
			text.AppendLine($"Use {of.use}, cover {of.cover}, shore {of.shore}, climate {of.band} (wetness {of.wetness:F2}), usable {of.usable:P0}");
			text.AppendLine($"Region {of.region}, settlement {(of.settlement >= 0 ? $"{of.settlement}, ring {of.ring}" : "none")}" +
			                (of.station ? ", its railway station" : "") + (of.terraceStep > 0 ? $", terraced (step {of.terraceStep:F2} m)" : ""));
			Dictionary<string, int> edges = new Dictionary<string, int>();
			foreach (EdgeKind edge in of.edges)
			{
				edges[edge.ToString()] = edges.TryGetValue(edge.ToString(), out int n) ? n + 1 : 1;
			}
			text.AppendLine("Edges: " + string.Join(", ", Counted(edges)));
			foreach (CellPiece piece in of.pieces)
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
			foreach (CellSpot spot in of.spots)
			{
				text.AppendLine($"{spot.kind} at ({spot.centre.x:F0}, {spot.centre.y:F0}), radius {spot.radius:F0} m" + (float.IsNaN(spot.level) ? "" : $", pad at {spot.level:F1} m"));
			}
			foreach (CellSpecial special in of.specials)
			{
				text.AppendLine($"Special place: {special.kind}{(WorldSpecialPlaces.IsHero(special.kind) ? " (hero)" : "")}");
			}
			if (of.paths.Count > 0)
			{
				Dictionary<string, int> paths = new Dictionary<string, int>();
				foreach (CellPath path in of.paths)
				{
					paths[path.kind.ToString()] = paths.TryGetValue(path.kind.ToString(), out int n) ? n + 1 : 1;
				}
				text.AppendLine("Paths: " + string.Join(", ", Counted(paths)));
			}
			if (of.plots.Count > 0)
			{
				float smallest = float.PositiveInfinity;
				float largest = 0;
				foreach (CellPlot plot in of.plots)
				{
					float area = WorldStreets.Area(plot.corners);
					smallest = Mathf.Min(smallest, area);
					largest = Mathf.Max(largest, area);
				}
				text.AppendLine($"Plots: {of.plots.Count}, {smallest:F0} to {largest:F0} m²");
			}
			if (of.benches.Count > 0)
			{
				float low = float.PositiveInfinity;
				float high = float.NegativeInfinity;
				foreach (CellBench bench in of.benches)
				{
					low = Mathf.Min(low, bench.level);
					high = Mathf.Max(high, bench.level);
				}
				text.AppendLine($"Benches: {of.benches.Count}, levels {low:F1} to {high:F1} m");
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
