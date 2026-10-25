using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// The world layout, layer by layer (docs/world-plan.md): one panel per planning layer, macro to detail, each with
	/// its settings, its bake and its result to look at. Changing a layer re-plans from it down. Only the ground is
	/// built so far; the layers to come are listed greyed out
	public class WorldLayoutWindow : EditorWindow
	{
		private static readonly string[] comingLayers =
		{
			"Shoreline (land, shore, sea, deep sea)", "Climate", "Rivers and lakes",
			"Regions (grown over the cells)", "Settlements", "Routes", "Land use", "Woods and wild", "Special places",
			"Ground edits", "Inside settlements",
		};

		private const string BodyPref = "Layout.Body";
		private const string MapWidthPref = "Layout.MapWidth";
		private static readonly int[] mapWidths = { 1024, 2048, 4096, 8192 };

		private string bodyName;
		private Vector2 scroll;
		private bool groundOpen = true;
		private bool cellsOpen = true;

		private WorldCells cells;
		private Vector3 closeUpCentre;
		private float closeUpMetres = 2000;
		private Texture2D closeUp;
		private string closeUpNote;
		private string lastResult;

		private WorldHeights heights;
		private Texture2D mapImage;
		private Texture2D cellsImage;
		private string loadedFor;

		[MenuItem("Heliopause/World Layout")]
		public static void Open()
		{
			WorldLayoutWindow window = GetWindow<WorldLayoutWindow>("World Layout");
			window.minSize = new Vector2(420, 400);
			window.Show();
		}

		private void OnEnable()
		{
			bodyName = EditorPrefs.GetString(BodyPref, "Humble Abode");
			wantsMouseMove = true;
		}

		private void OnDisable()
		{
			if (mapImage)
			{
				DestroyImmediate(mapImage);
			}
			if (closeUp)
			{
				DestroyImmediate(closeUp);
			}
		}

		private void OnGUI()
		{
			scroll = EditorGUILayout.BeginScrollView(scroll);
			DrawBody();
			EditorGUILayout.Space();
			groundOpen = EditorGUILayout.BeginFoldoutHeaderGroup(groundOpen, "1. The ground: heights");
			if (groundOpen)
			{
				DrawGround();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			cellsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(cellsOpen, "2. Cells: Voronoi over the whole planet");
			if (cellsOpen)
			{
				DrawCells();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			using (new EditorGUI.DisabledScope(true))
			{
				for (int i = 0; i < comingLayers.Length; i++)
				{
					EditorGUILayout.LabelField($"{i + 3}. {comingLayers[i]}: not built yet", EditorStyles.wordWrappedLabel);
				}
			}
			EditorGUILayout.EndScrollView();
		}

		private void DrawBody()
		{
			List<string> names = new List<string>();
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			{
				BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
				if (placeholder && placeholder.bodySettings && placeholder.bodySettings.shape)
				{
					names.Add(body.bodyName);
				}
			}
			if (names.Count == 0)
			{
				EditorGUILayout.HelpBox("No planets in the open scene: open LargeSolarSystem.", MessageType.Info);
				return;
			}
			names.Sort();
			int index = Mathf.Max(0, names.IndexOf(bodyName));
			int chosen = EditorGUILayout.Popup("Body", index, names.ToArray());
			if (names[chosen] != bodyName)
			{
				bodyName = names[chosen];
				EditorPrefs.SetString(BodyPref, bodyName);
				lastResult = null;
			}
		}

		private void DrawGround()
		{
			CelestialBody body;
			try
			{
				body = WorldHeightsBaker.Find(bodyName);
			}
			catch (System.ArgumentException)
			{
				return;
			}

			Line($"Grid: an octahedron sphere of {WorldHeightsBaker.Divisions(body)} divisions, the near mesh's own (the spawner sets it); radius {body.radius:F0} m");

			string path = WorldHeightsBaker.PathFor(bodyName);
			bool baked = File.Exists(path);
			if (baked)
			{
				FileInfo file = new FileInfo(path);
				Line($"Heights baked {file.LastWriteTime:yyyy-MM-dd HH:mm} ({file.Length / 1048576f:F1} MB)");
				WorldHeights loaded = Heights();
				if (loaded != null)
				{
					float low = float.PositiveInfinity;
					float high = float.NegativeInfinity;
					foreach (float m in loaded.Metres)
					{
						low = Mathf.Min(low, m);
						high = Mathf.Max(high, m);
					}
					Line($"{loaded.Metres.Length:N0} corners, from {low:F1} to {high:F1} m");
				}
			}
			else
			{
				EditorGUILayout.HelpBox("No heights baked for this body yet.", MessageType.Info);
			}

			int width = EditorPrefs.GetInt(MapWidthPref, 4096);
			int widthIndex = Mathf.Max(0, System.Array.IndexOf(mapWidths, width));
			int newIndex = EditorGUILayout.Popup("Height map width", widthIndex, System.Array.ConvertAll(mapWidths, w => $"{w} x {w / 2}"));
			if (newIndex != widthIndex)
			{
				EditorPrefs.SetInt(MapWidthPref, mapWidths[newIndex]);
			}

			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Bake heights and map"))
				{
					Run(() => WorldHeightsBaker.BakeAndSave(bodyName) + "\n" + WorldHeightsBaker.BakeHeightMap(bodyName, mapWidths[newIndex]));
				}
				using (new EditorGUI.DisabledScope(!baked))
				{
					if (GUILayout.Button("Rebuild the map only"))
					{
						Run(() => WorldHeightsBaker.BakeHeightMap(bodyName, mapWidths[newIndex]));
					}
				}
				EditorGUILayout.EndHorizontal();
			}
			if (EditorApplication.isPlayingOrWillChangePlaymode)
			{
				EditorGUILayout.HelpBox("Baking waits until play mode ends.", MessageType.None);
			}
			if (!string.IsNullOrEmpty(lastResult))
			{
				EditorGUILayout.HelpBox(lastResult, MessageType.None);
			}

			DrawMap(MapImage(), "Dark blue lowest to yellow highest, relief exaggerated 20 times; north at the top, longitude 0 (+z) in the middle");
		}

		/// The height map, filling the window's width, with the height under the cursor
		private void DrawMap(Texture2D image, string legend)
		{
			if (!image)
			{
				return;
			}
			float width = position.width - 24;
			Rect rect = GUILayoutUtility.GetRect(width, width / 2, GUILayout.ExpandWidth(true));
			GUI.DrawTexture(rect, image, ScaleMode.StretchToFill);

			Event e = Event.current;
			string readout = "Point at the map for the height there";
			WorldHeights loaded = Heights();
			if (rect.Contains(e.mousePosition) && loaded != null)
			{
				float u = (e.mousePosition.x - rect.x) / rect.width;
				float v = 1 - (e.mousePosition.y - rect.y) / rect.height;
				Vector3 point = loaded.Grid.MapPoint(u, v);
				float height = loaded.HeightAt(point);
				readout = $"Latitude {(v - 0.5f) * 180:F2}, longitude {(u - 0.5f) * 360:F2}: {height:F1} m";
				WorldCells made = Cells();
				if (made != null && made.Mean != null)
				{
					int cell = made.CellAt(point);
					readout += $"; cell {cell}, {made.Area[cell] / 10000:F2} ha, its ground {made.Low[cell]:F0} to {made.High[cell]:F0} m (mean {made.Mean[cell]:F0})";
				}
			}
			EditorGUILayout.LabelField(readout, EditorStyles.wordWrappedLabel);
			EditorGUILayout.LabelField(legend + ". Click for a close-up", EditorStyles.wordWrappedMiniLabel);
			if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition) && loaded != null)
			{
				float u = (e.mousePosition.x - rect.x) / rect.width;
				float v = 1 - (e.mousePosition.y - rect.y) / rect.height;
				closeUpCentre = loaded.Grid.MapPoint(u, v);
				closeUpNote = $"latitude {(v - 0.5f) * 180:F2}, longitude {(u - 0.5f) * 360:F2}";
				MakeCloseUp();
				e.Use();
			}
			if (e.type == EventType.MouseMove)
			{
				Repaint();
			}
		}

		private const string CellsPref = "Layout.Cells.";

		private CellSettings CellSettingsFromPrefs()
		{
			CellSettings d = CellSettings.Default;
			return new CellSettings
			{
				Size = EditorPrefs.GetFloat(CellsPref + "Size", d.Size),
				Irregularity = EditorPrefs.GetFloat(CellsPref + "Irregularity", d.Irregularity),
				Relaxation = EditorPrefs.GetInt(CellsPref + "Relaxation", d.Relaxation),
				Seed = EditorPrefs.GetInt(CellsPref + "Seed", d.Seed),
			};
		}

		private void DrawCells()
		{
			CellSettings settings = CellSettingsFromPrefs();
			EditorGUI.BeginChangeCheck();
			settings.Size = EditorGUILayout.Slider(new GUIContent("Cell size (m)", "Across: the square root of a cell's mean area (150 m is about 2.25 ha)"), settings.Size, 50, 500);
			settings.Irregularity = EditorGUILayout.Slider(new GUIContent("Irregularity", "0 an even lattice; 1 each seed nudged up to a whole cell's width"), settings.Irregularity, 0, 1);
			settings.Relaxation = EditorGUILayout.IntSlider(new GUIContent("Relaxation", "Passes moving each seed to its cell's centre: evens the sizes out"), settings.Relaxation, 0, 5);
			settings.Seed = EditorGUILayout.IntField("Random seed", settings.Seed);
			if (EditorGUI.EndChangeCheck())
			{
				EditorPrefs.SetFloat(CellsPref + "Size", settings.Size);
				EditorPrefs.SetFloat(CellsPref + "Irregularity", settings.Irregularity);
				EditorPrefs.SetInt(CellsPref + "Relaxation", settings.Relaxation);
				EditorPrefs.SetInt(CellsPref + "Seed", settings.Seed);
			}

			WorldCells made = Cells();
			if (made != null)
			{
				Line($"{made.Count:N0} cells made at {made.Settings.Size:F0} m, irregularity {made.Settings.Irregularity:F2}, relaxation {made.Settings.Relaxation}, seed {made.Settings.Seed}");
			}
			else
			{
				EditorGUILayout.HelpBox("No cells made for this body yet.", MessageType.Info);
			}
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || Heights() == null))
			{
				if (GUILayout.Button("Make cells"))
				{
					Run(() => WorldCellsBaker.MakeAndSave(bodyName, settings));
					MakeCloseUp();
				}
			}

			DrawMap(CellsImage(), $"Each cell one colour for its mean height: blues under the sea (the level the game draws now, {WorldCellsBaker.SeaLevelNow(bodyName):F0} m, until the shoreline layer sets it), greens, olives, browns and grey peaks above; over the ground's shading");

			EditorGUILayout.Space();
			float metres = EditorGUILayout.Slider(new GUIContent("Close-up across (m)"), closeUpMetres, 300, 6000);
			if (!Mathf.Approximately(metres, closeUpMetres))
			{
				closeUpMetres = metres;
			}
			if (closeUp)
			{
				EditorGUILayout.BeginHorizontal();
				Line($"Close-up at {closeUpNote}, {closeUpMetres:F0} m across, north up; coloured over its own range");
				if (GUILayout.Button("Redraw", GUILayout.Width(80)))
				{
					MakeCloseUp();
				}
				EditorGUILayout.EndHorizontal();
				float side = Mathf.Min(position.width - 24, 900);
				Rect rect = GUILayoutUtility.GetRect(side, side, GUILayout.ExpandWidth(false));
				GUI.DrawTexture(rect, closeUp, ScaleMode.ScaleToFit);
			}
			else
			{
				Line("Click either map to look closely at a place, with its cells.");
			}
		}

		private void MakeCloseUp()
		{
			WorldHeights loaded = Heights();
			if (loaded == null || closeUpCentre == Vector3.zero)
			{
				return;
			}
			if (closeUp)
			{
				DestroyImmediate(closeUp);
			}
			closeUp = LayoutPictures.CloseUp(loaded, Cells(), closeUpCentre, closeUpMetres, 900, out float low, out float high);
			closeUp.hideFlags = HideFlags.HideAndDontSave;
			closeUpNote = closeUpNote?.Split('(')[0].Trim() + $" ({low:F0} to {high:F0} m)";
			Repaint();
		}

		private WorldCells Cells()
		{
			// Loading the heights settles which body is loaded (and forgets another's)
			Heights();
			if (cells == null)
			{
				try
				{
					cells = WorldCellsBaker.Load(bodyName);
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the cells: " + e.Message;
				}
			}
			return cells;
		}

		private static void Line(string text)
		{
			EditorGUILayout.LabelField(text, EditorStyles.wordWrappedLabel);
		}

		private void Run(System.Func<string> job)
		{
			try
			{
				EditorUtility.DisplayProgressBar("World Layout", $"Baking {bodyName}'s ground...", 0.5f);
				lastResult = job();
			}
			catch (System.Exception e)
			{
				lastResult = "Failed: " + e.Message;
				Debug.LogException(e);
			}
			finally
			{
				EditorUtility.ClearProgressBar();
				Forget();
			}
		}

		private WorldHeights Heights()
		{
			if (loadedFor != bodyName)
			{
				Forget();
			}
			if (heights == null && File.Exists(WorldHeightsBaker.PathFor(bodyName)))
			{
				try
				{
					heights = WorldHeightsBaker.Load(bodyName);
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the heights: " + e.Message;
				}
				loadedFor = bodyName;
			}
			return heights;
		}

		private Texture2D MapImage()
		{
			return LoadImage(ref mapImage, WorldHeightsBaker.MapPathFor(bodyName) + ".png");
		}

		private Texture2D CellsImage()
		{
			return LoadImage(ref cellsImage, WorldCellsBaker.MapPathFor(bodyName));
		}

		private Texture2D LoadImage(ref Texture2D image, string png)
		{
			// Loading the heights settles which body is loaded (and forgets another's)
			Heights();
			if (!image && File.Exists(png))
			{
				image = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
				image.LoadImage(File.ReadAllBytes(png));
			}
			return image;
		}

		private void Forget()
		{
			heights = null;
			cells = null;
			if (mapImage)
			{
				DestroyImmediate(mapImage);
			}
			mapImage = null;
			if (cellsImage)
			{
				DestroyImmediate(cellsImage);
			}
			cellsImage = null;
			loadedFor = null;
		}
	}
}
