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
			"Buildings on the plots",
		};

		private const string BodyPref = "Layout.Body";
		private static readonly int[] mapWidths = { 1024, 2048, 4096, 8192 };

		private string bodyName;
		private Vector2 scroll;
		private bool groundOpen = true;
		private List<string> bodyNames;
		private CelestialBody body;
		private CelestialBodyShading shading;
		private int divisions;
		private float lowest;
		private float highest;
		private string bakedNote;
		private bool cellsOpen = true;
		private bool shoreOpen = true;
		private bool climateOpen = true;
		private bool riversOpen = true;
		private bool regionsOpen = true;
		private bool settlementsOpen = true;
		private bool routesOpen = true;
		private bool landUseOpen = true;
		private bool coverOpen = true;
		private bool specialOpen = true;
		private bool claimsOpen = true;
		private bool corridorsOpen = true;
		private bool lanesOpen = true;
		private bool packOpen = true;
		private bool streetsOpen = true;
		private string streetsNote;
		private Texture2D townImage;
		private int town;
		private bool editsOpen = true;
		private string editsNote;
		private string packNote;
		private string lakesNote;
		private string lanesNote;
		private Texture2D lanesImage;
		private string corridorsNote;
		private WorldClaims claims;
		private string claimsNote;
		private Texture2D claimsImage;
		private WorldSpecialPlaces special;
		private string specialNote;
		private Texture2D specialImage;
		private WorldCover cover;
		private string coverNote;
		private Texture2D coverImage;
		private WorldLandUse landUse;
		private string landUseNote;
		private Texture2D landUseImage;
		private WorldRoutes routes;
		private string routesNote;
		private Texture2D routesImage;
		private WorldSettlements settlements;
		private string settlementsNote;
		private Texture2D settlementsImage;
		private WorldRegions regions;
		private string regionsNote;
		private Texture2D regionsImage;
		private Texture2D ringExhibitsImage;
		private WorldRivers rivers;
		private Texture2D riversImage;
		private WorldClimate climate;
		private Texture2D climateImage;
		private SerializedObject layout;
		private bool climateSettingsOpen;
		private WorldShore shore;
		private Texture2D shoreImage;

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
		private int clickedCell = -1;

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
			EditorApplication.hierarchyChanged += HierarchyChanged;
		}

		private void OnDisable()
		{
			EditorApplication.hierarchyChanged -= HierarchyChanged;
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
			SerializedObject settings = Layout();
			settings?.Update();
			EditorGUILayout.Space();
			groundOpen = EditorGUILayout.BeginFoldoutHeaderGroup(groundOpen, "1. The ground: heights");
			if (groundOpen)
			{
				DrawGround();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			cellsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(cellsOpen, Ring() ? "2. Cells: Voronoi round the whole ring" : "2. Cells: Voronoi over the whole planet");
			if (cellsOpen)
			{
				DrawCells();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			shoreOpen = EditorGUILayout.BeginFoldoutHeaderGroup(shoreOpen, "3. Shoreline: land, shore, sea and deep sea");
			if (shoreOpen)
			{
				if (Ring())
				{
					DrawRingShore();
				}
				else
				{
					DrawShore();
				}
			}
			EditorGUILayout.EndFoldoutHeaderGroup();
			if (Ring())
			{
				DrawRingPlaces();
				settings?.ApplyModifiedProperties();
				EditorGUILayout.EndScrollView();
				return;
			}

			EditorGUILayout.Space();
			climateOpen = EditorGUILayout.BeginFoldoutHeaderGroup(climateOpen, "4. Climate: bands, wetness and ice");
			if (climateOpen)
			{
				DrawClimate();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			riversOpen = EditorGUILayout.BeginFoldoutHeaderGroup(riversOpen, "5. Rivers and lakes");
			if (riversOpen)
			{
				DrawRivers();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			regionsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(regionsOpen, "6. Regions: provinces grown over the cells");
			if (regionsOpen)
			{
				DrawRegions();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			settlementsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(settlementsOpen, "7. Settlements: cities, towns, villages and research stations");
			if (settlementsOpen)
			{
				DrawSettlements();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			routesOpen = EditorGUILayout.BeginFoldoutHeaderGroup(routesOpen, "8. Routes: railways, routed by cost");
			if (routesOpen)
			{
				DrawRoutes();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			landUseOpen = EditorGUILayout.BeginFoldoutHeaderGroup(landUseOpen, "9. Land use: gardens, fields, pasture, woods and wild");
			if (landUseOpen)
			{
				DrawLandUse();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			coverOpen = EditorGUILayout.BeginFoldoutHeaderGroup(coverOpen, "10. Woods and wild: what grows there");
			if (coverOpen)
			{
				DrawCover();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			specialOpen = EditorGUILayout.BeginFoldoutHeaderGroup(specialOpen, "11. Special places: heroes, landmarks and ancient sites");
			if (specialOpen)
			{
				DrawSpecialPlaces();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			corridorsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(corridorsOpen, "12. Curves and crossings: the long lines' final shapes");
			if (corridorsOpen)
			{
				DrawCorridors();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			editsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(editsOpen, "13. Ground edits: beds, terraces, channels and pads");
			if (editsOpen)
			{
				DrawEdits();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			lanesOpen = EditorGUILayout.BeginFoldoutHeaderGroup(lanesOpen, "14. Lanes, hedges and walls: the cell edges");
			if (lanesOpen)
			{
				DrawLanes();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			claimsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(claimsOpen, "15. Claims: the ground the layers have taken");
			if (claimsOpen)
			{
				DrawClaims();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			streetsOpen = EditorGUILayout.BeginFoldoutHeaderGroup(streetsOpen, "16. Inside settlements: streets, terrace paths and plots");
			if (streetsOpen)
			{
				DrawStreets();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			packOpen = EditorGUILayout.BeginFoldoutHeaderGroup(packOpen, "17. Cell plans: every cell predefined, in one pack");
			if (packOpen)
			{
				DrawPack();
			}
			EditorGUILayout.EndFoldoutHeaderGroup();

			EditorGUILayout.Space();
			using (new EditorGUI.DisabledScope(true))
			{
				for (int i = 0; i < comingLayers.Length; i++)
				{
					EditorGUILayout.LabelField($"{i + 18}. {comingLayers[i]}: not built yet", EditorStyles.wordWrappedLabel);
				}
			}
			settings?.ApplyModifiedProperties();
			EditorGUILayout.EndScrollView();
		}

		/// The scene's planets, found once and again only when the hierarchy changes (not on every redraw)
		private List<string> BodyNames()
		{
			if (bodyNames != null)
			{
				return bodyNames;
			}
			bodyNames = new List<string>();
			foreach (CelestialBody candidate in FindObjectsByType<CelestialBody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			{
				BodyPlaceholder placeholder = candidate.GetComponentInChildren<BodyPlaceholder>(true);
				if (candidate.GetComponent<SpinHabitat>() || placeholder && placeholder.bodySettings && placeholder.bodySettings.shape)
				{
					bodyNames.Add(candidate.bodyName);
				}
			}
			bodyNames.Sort();
			return bodyNames;
		}

		/// A ring, not a planet: its ground panel only, for now
		private bool Ring() => Body() && body.GetComponent<SpinHabitat>();

		private void HierarchyChanged()
		{
			bodyNames = null;
			body = null;
		}

		private void DrawBody()
		{
			List<string> names = BodyNames();
			if (names.Count == 0)
			{
				EditorGUILayout.HelpBox("No planets in the open scene: open LargeSolarSystem.", MessageType.Info);
				return;
			}
			int index = Mathf.Max(0, names.IndexOf(bodyName));
			int chosen = EditorGUILayout.Popup("Body", index, names.ToArray());
			if (names[chosen] != bodyName)
			{
				bodyName = names[chosen];
				EditorPrefs.SetString(BodyPref, bodyName);
				lastResult = null;
				layout = null;
			}
			if (Layout() != null)
			{
				EditorGUILayout.BeginHorizontal();
				Line($"Settings: {AssetDatabase.GetAssetPath(layout.targetObject)} (in git; every layer's)");
				if (GUILayout.Button("Select", GUILayout.Width(70)))
				{
					Selection.activeObject = layout.targetObject;
					EditorGUIUtility.PingObject(layout.targetObject);
				}
				EditorGUILayout.EndHorizontal();
			}
		}

		/// The chosen planet's layout settings asset, made the first time (null without the body)
		private SerializedObject Layout()
		{
			if (layout != null && layout.targetObject && ((LayoutSettings)layout.targetObject).body == bodyName)
			{
				return layout;
			}
			if (!Body())
			{
				return null;
			}
			layout = new SerializedObject(LayoutSettingsAssets.For(bodyName));
			return layout;
		}

		private LayoutSettings Settings() => (LayoutSettings)Layout()?.targetObject;

		/// Saves the settings' changes before a bake reads them
		private void Apply()
		{
			if (layout != null)
			{
				layout.ApplyModifiedProperties();
				AssetDatabase.SaveAssetIfDirty(layout.targetObject);
			}
		}

		/// A settings group's fields, each with its own slider and tooltip
		private static void DrawChildren(SerializedProperty group)
		{
			SerializedProperty end = group.GetEndProperty();
			SerializedProperty field = group.Copy();
			bool more = field.NextVisible(true);
			while (more && !SerializedProperty.EqualContents(field, end))
			{
				EditorGUILayout.PropertyField(field, true);
				more = field.NextVisible(false);
			}
		}

		private void DrawGround()
		{
			if (!Body())
			{
				return;
			}

			Line(Ring() ? "Grid: a strip round the ring, the ground's own 2 m lattice; heights read from the ring's height grid" : $"Grid: an octahedron sphere of {divisions} divisions, the near mesh's own (the spawner sets it); radius {body.radius:F0} m");

			WorldHeights loaded = Heights();
			bool baked = loaded != null;
			if (baked)
			{
				Line(bakedNote);
				Line($"{loaded.Metres.Length:N0} corners, from {lowest:F1} to {highest:F1} m");
			}
			else
			{
				EditorGUILayout.HelpBox("No heights baked for this body yet.", MessageType.Info);
			}

			float aspect = baked ? loaded.Grid.MapAspect : 2;
			SerializedProperty width = Layout().FindProperty("mapWidth");
			int widthIndex = Mathf.Max(0, System.Array.IndexOf(mapWidths, width.intValue));
			int newIndex = EditorGUILayout.Popup("Height map width", widthIndex, System.Array.ConvertAll(mapWidths, w => $"{w} x {Mathf.RoundToInt(w / aspect)}"));
			width.intValue = mapWidths[newIndex];

			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Bake heights and map"))
				{
					Apply();
					Run("heights", () => WorldHeightsBaker.BakeAndSave(bodyName) + "\n" + WorldHeightsBaker.BakeHeightMap(bodyName, mapWidths[newIndex]));
				}
				using (new EditorGUI.DisabledScope(!baked))
				{
					if (GUILayout.Button("Rebuild the map only"))
					{
						Apply();
						Run("height map", () => WorldHeightsBaker.BakeHeightMap(bodyName, mapWidths[newIndex]));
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

			DrawMap(MapImage(), Ring() ? "Dark blue lowest to yellow highest, relief exaggerated; the ring unrolled, the canal along the middle" : "Dark blue lowest to yellow highest, relief exaggerated 20 times; north at the top, longitude 0 (+z) in the middle");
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
				readout = loaded.Grid is StripGrid strip
					? $"{u * 360:F1} degrees round, {(v * 2 - 1) * strip.Space.HalfWidth:F0} m across: {height:F1} m"
					: $"Latitude {(v - 0.5f) * 180:F2}, longitude {(u - 0.5f) * 360:F2}: {height:F1} m";
				WorldCells made = Cells();
				if (made != null && made.Mean != null)
				{
					int cell = made.CellAt(point);
					readout += $"; cell {cell}, {made.Area[cell] / 10000:F2} ha, its ground {made.Low[cell]:F0} to {made.High[cell]:F0} m (mean {made.Mean[cell]:F0})";
				}
			}
			EditorGUILayout.LabelField(readout, EditorStyles.wordWrappedLabel);
			EditorGUILayout.LabelField(Ring() ? legend : legend + ". Click for a close-up", EditorStyles.wordWrappedMiniLabel);
			if (clickedCell >= 0 && !Ring() && GUILayout.Button($"Inspect cell {clickedCell} (the last clicked)"))
			{
				CellInspectorWindow.Inspect(bodyName, clickedCell);
			}
			if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition) && loaded != null && !Ring())
			{
				float u = (e.mousePosition.x - rect.x) / rect.width;
				float v = 1 - (e.mousePosition.y - rect.y) / rect.height;
				closeUpCentre = loaded.Grid.MapPoint(u, v);
				clickedCell = Cells() != null ? Cells().CellAt(closeUpCentre) : -1;
				closeUpNote = $"latitude {(v - 0.5f) * 180:F2}, longitude {(u - 0.5f) * 360:F2}";
				MakeCloseUp();
				e.Use();
			}
			if (e.type == EventType.MouseMove)
			{
				Repaint();
			}
		}

		private void DrawCells()
		{
			if (Layout() == null)
			{
				return;
			}
			DrawChildren(Layout().FindProperty("cells"));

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
					Apply();
					Run("cells", () => WorldCellsBaker.MakeAndSave(bodyName, Settings().cells), MakeCloseUp);
				}
			}

			DrawMap(CellsImage(), $"Each cell one colour for its mean height: blues under the sea (the level the game draws now, {PlanetSea():F0} m, until the shoreline layer sets it), greens, olives, browns and grey peaks above; over the ground's shading");
			if (Ring())
			{
				return;
			}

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
			if (Ring())
			{
				return;
			}
			WorldHeights loaded = Heights();
			if (loaded == null || closeUpCentre == Vector3.zero)
			{
				return;
			}
			if (closeUp)
			{
				DestroyImmediate(closeUp);
			}
			closeUp = LayoutPictures.CloseUp(loaded, Cells(), closeUpCentre, closeUpMetres, 900, out float low, out float high, Claims());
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

		/// The bake runs from the next editor tick, not inside OnGUI, so the Bake Progress window can redraw during it.
		/// Whatever needs its results goes in after, which runs when it ends, whether it worked or failed
		private void Run(string step, System.Func<string> job, System.Action after = null)
		{
			BakeWindow.Open();
			EditorApplication.CallbackFunction tick = null;
			tick = () =>
			{
				EditorApplication.update -= tick;
				if (!this)
				{
					return;
				}
				if (EditorApplication.isPlayingOrWillChangePlaymode)
				{
					lastResult = "Not baked: play mode started first";
					Repaint();
					return;
				}
				try
				{
					BakeProgress.Begin(bodyName, new[] { step });
					BakeProgress.Started(step);
					lastResult = job();
					BakeProgress.Finished(step);
					BakeProgress.End(lastResult);
				}
				catch (System.Exception e)
				{
					lastResult = "Failed: " + e.Message;
					BakeProgress.Fail(lastResult);
					Debug.LogException(e);
				}
				finally
				{
					Forget();
				}
				after?.Invoke();
				Repaint();
			};
			EditorApplication.update += tick;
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
					lowest = float.PositiveInfinity;
					highest = float.NegativeInfinity;
					foreach (float m in heights.Metres)
					{
						lowest = Mathf.Min(lowest, m);
						highest = Mathf.Max(highest, m);
					}
					FileInfo file = new FileInfo(WorldHeightsBaker.PathFor(bodyName));
					bakedNote = $"Heights baked {file.LastWriteTime:yyyy-MM-dd HH:mm} ({file.Length / 1048576f:F1} MB)";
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

		private void DrawShore()
		{
			WorldHeights loaded = Heights();
			WorldCells made = Cells();
			if (loaded == null || made == null || made.Mean == null)
			{
				EditorGUILayout.HelpBox("Bake the heights and make the cells first.", MessageType.Info);
				return;
			}
			float planetSea = PlanetSea();
			SerializedProperty sea = Layout().FindProperty("shore.SeaLevel");
			SerializedProperty deep = Layout().FindProperty("shore.DeepBelow");
			sea.floatValue = EditorGUILayout.Slider(new GUIContent("Sea level (m)", "From the lowest ground up to the planet's radius: the range the planet's ocean can take"), sea.floatValue, lowest, 0);
			EditorGUILayout.PropertyField(deep, new GUIContent("Deep sea below (m)"));
			ShoreSettings settings = new ShoreSettings { SeaLevel = sea.floatValue, DeepBelow = deep.floatValue };

			bool differs = Mathf.Abs(planetSea - settings.SeaLevel) > 0.05f;
			Line($"The planet's ocean, as the game draws it: {planetSea:F1} m" + (differs ? $". This sea level differs: set the planet's ocean to it so the plan and the game agree." : ", the same as this sea level."));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Label cells"))
				{
					Apply();
					Run("shore", () => WorldShoreBaker.LabelAndSave(bodyName, settings));
				}
				using (new EditorGUI.DisabledScope(!differs))
				{
					if (GUILayout.Button($"Set the planet's ocean to {settings.SeaLevel:F1} m"))
					{
						Run("sea level", () => WorldShoreBaker.SetPlanetSea(bodyName, settings.SeaLevel));
					}
				}
				EditorGUILayout.EndHorizontal();
			}

			WorldShore labelled = Shore();
			if (labelled != null)
			{
				int[] counts = labelled.Counts();
				Line($"Labelled with the sea at {labelled.Settings.SeaLevel:F1} m and deep sea below {labelled.Settings.DeepBelow:F0} m: " +
				     $"{counts[0]:N0} land, {counts[1]:N0} shore, {counts[2]:N0} sea and {counts[3]:N0} deep sea cells");
				DrawMap(ShoreImage(), "Land coloured for its height, shore cells sand with the coast drawn through them, sea pale blue, deep sea dark");
			}
			else
			{
				EditorGUILayout.HelpBox("No shoreline labelled yet.", MessageType.Info);
			}
		}

		/// A ring's water level is its own, so only the labels are worked
		private void DrawRingShore()
		{
			WorldCells made = Cells();
			if (Heights() == null || made == null || made.Mean == null)
			{
				EditorGUILayout.HelpBox("Bake the heights and make the cells first.", MessageType.Info);
				return;
			}
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Label cells"))
				{
					Apply();
					Run("ring shore", () => StripPlanBaker.ShoreAndSave(bodyName, Settings().shore));
				}
			}
			WorldShore labelled = Shore();
			if (labelled != null)
			{
				int[] counts = labelled.Counts();
				Line($"Water at {labelled.Settings.SeaLevel:F1} m: {counts[0]:N0} land, {counts[1]:N0} shore, {counts[2]:N0} water and {counts[3]:N0} wall cells");
				DrawMap(ShoreImage(), "Land coloured for its height, lake shores sand, the river's row and the lakes pale blue");
				using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
				{
					if (GUILayout.Button("Claim the spine"))
					{
						Apply();
						Run("ring claims", () => StripPlanBaker.SpineClaimsAndSave(bodyName, Settings().claims));
					}
				}
				DrawMap(LoadImage(ref claimsImage, WorldClaimsBaker.MapPathFor(bodyName)), "Each land cell by how much of it is still usable (white all, deep red none): the river, its walkways and the tram's ways keep the rest");
			}
			else
			{
				EditorGUILayout.HelpBox("No shoreline labelled yet.", MessageType.Info);
			}
		}

		/// A ring's regions, places, paths and woods: planned from the tram and the exhibits, and written for its own builders
		private void DrawRingPlaces()
		{
			if (Shore() == null)
			{
				return;
			}
			EditorGUILayout.Space();
			EditorGUILayout.LabelField("Regions, places, paths and woods", EditorStyles.boldLabel);
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Plan regions and places"))
				{
					Apply();
					Run("ring places", () => StripPlacesBaker.PlanAndSave(bodyName, Settings()));
				}
				if (GUILayout.Button("Lay the paths"))
				{
					Apply();
					Run("ring paths", () => StripWorldBaker.PathsAndSave(bodyName, Settings()));
				}
				if (GUILayout.Button("Plant the woods"))
				{
					Apply();
					Run("ring woods", () => StripWorldBaker.WoodsAndSave(bodyName, Settings()));
				}
				EditorGUILayout.EndHorizontal();
			}
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Cut the cell plans"))
				{
					Apply();
					Run("ring cell plans", () => StripInputsBaker.CutPlans(bodyName, Settings()));
				}
				if (GUILayout.Button("Open the Cell Inspector"))
				{
					CellInspectorWindow.Inspect(bodyName, Mathf.Max(0, clickedCell));
				}
				EditorGUILayout.EndHorizontal();
			}
			if (!string.IsNullOrEmpty(lastResult))
			{
				EditorGUILayout.HelpBox(lastResult, MessageType.None);
			}
			DrawMap(LoadImage(ref ringExhibitsImage, StripPlacesBaker.ExhibitsMapPathFor(bodyName)), "The 35 exhibits along the banks, each its own colour");
			DrawMap(LoadImage(ref regionsImage, WorldRegionsBaker.MapPathFor(bodyName)), "The 8 regions, one to a tram stop, each seat marked");
			DrawMap(LoadImage(ref settlementsImage, WorldSettlementsBaker.MapPathFor(bodyName)), "Cities at the Centrals, towns at the Halts, villages out in the country");
			DrawMap(LoadImage(ref landUseImage, WorldLandUseBaker.MapPathFor(bodyName)), "What each cell holds");
		}

		private void DrawClimate()
		{
			if (Shore() == null)
			{
				EditorGUILayout.HelpBox("Label the shoreline first.", MessageType.Info);
				return;
			}
			climateSettingsOpen = EditorGUILayout.Foldout(climateSettingsOpen, "Climate settings: bands, height, rain, the coast's damp, ice", true);
			if (climateSettingsOpen)
			{
				EditorGUI.indentLevel++;
				DrawChildren(Layout().FindProperty("climate"));
				EditorGUI.indentLevel--;
			}
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Work out the climate"))
				{
					Apply();
					Run("climate", () => WorldClimateBaker.WorkAndSave(bodyName));
				}
			}

			WorldClimate worked = Climate();
			if (worked != null)
			{
				int[] counts = worked.Counts(Shore());
				Line($"Land and shore cells: {counts[0]:N0} tropical, {counts[1]:N0} warm, {counts[2]:N0} temperate, {counts[3]:N0} boreal, {counts[4]:N0} polar");
				DrawMap(LoadImage(ref climateImage, WorldClimateBaker.MapPathFor(bodyName)), "Tropical deep green, warm olive, temperate green, boreal dark blue-green, polar grey; drier cells faded toward sand, the ice white");
			}
			else
			{
				EditorGUILayout.HelpBox("No climate worked out yet.", MessageType.Info);
			}
		}

		private void DrawRivers()
		{
			if (Climate() == null)
			{
				EditorGUILayout.HelpBox("Work out the climate first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("rivers"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Work out the rivers and lakes"))
				{
					Apply();
					Run("rivers", () => WorldRiversBaker.WorkAndSave(bodyName, Settings().rivers));
				}
			}

			WorldRivers worked = Rivers();
			if (worked != null)
			{
				Line($"{worked.Sources():N0} rivers rising, {worked.Mouths():N0} reaching the sea, {WorldRiversBaker.RiverCells(worked):N0} river cells; " +
				     $"{worked.LakeSurface.Length:N0} lakes over {WorldRiversBaker.LakeCells(worked):N0} cells");
				DrawMap(LoadImage(ref riversImage, WorldRiversBaker.MapPathFor(bodyName)), "Rivers dark blue, wider as they gather water (drawn three times their width, to show at this scale); lakes clear blue; land faded");
			}
			else
			{
				EditorGUILayout.HelpBox("No rivers worked out yet.", MessageType.Info);
			}

			// The lakes and ponds on the height grid: hollows a cell or so across that the cells' rivers can't see
			DrawChildren(Layout().FindProperty("lakes"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Find the lakes and ponds"))
				{
					Apply();
					Run("lakes", () => WorldLakesBaker.WorkAndSave(bodyName, Settings().lakes, Settings().rivers), () => lakesNote = null);
				}
			}
			if (lakesNote == null)
			{
				WorldLakes found = WorldLakesBaker.Load(bodyName);
				lakesNote = found != null ? WorldLakesBaker.Summary(found, Heights()) : "No lakes found yet.";
			}
			Line(lakesNote);
		}

		private void DrawRegions()
		{
			if (Rivers() == null)
			{
				EditorGUILayout.HelpBox("Work out the rivers first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("regions"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Grow the regions"))
				{
					Apply();
					Run("regions", () => WorldRegionsBaker.GrowAndSave(bodyName, Settings().regions));
				}
			}

			if (regions == null)
			{
				try
				{
					regions = WorldRegionsBaker.Load(bodyName);
					regionsNote = regions != null ? $"{regions.Seats.Length} regions; land {WorldRegionsBaker.Areas(regions, Cells(), Shore())}; international ice {WorldRegionsBaker.International(regions, Cells(), Shore()) / 100:F1} km²" : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the regions: " + e.Message;
				}
			}
			if (regions != null)
			{
				Line(regionsNote);
				DrawMap(LoadImage(ref regionsImage, WorldRegionsBaker.MapPathFor(bodyName)), "Each region its own colour, the international ice white, coastal waters tinted with their owner's colour, borders dark, each seat a ringed dot");
			}
			else
			{
				EditorGUILayout.HelpBox("No regions grown yet.", MessageType.Info);
			}
		}

		private void DrawSettlements()
		{
			if (regions == null)
			{
				regions = WorldRegionsBaker.Load(bodyName);
			}
			if (regions == null)
			{
				EditorGUILayout.HelpBox("Grow the regions first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("settlements"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Place the settlements"))
				{
					Apply();
					Run("settlements", () => WorldSettlementsBaker.PlaceAndSave(bodyName, Settings().settlements));
				}
			}

			if (settlements == null)
			{
				try
				{
					settlements = WorldSettlementsBaker.Load(bodyName);
					settlementsNote = settlements != null ? WorldSettlementsBaker.Summary(settlements) : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the settlements: " + e.Message;
				}
			}
			if (settlements != null)
			{
				Line(settlementsNote);
				DrawMap(LoadImage(ref settlementsImage, WorldSettlementsBaker.MapPathFor(bodyName)), "Capital deep red (large ringed dot), cities red, towns orange, villages gold, research stations pink, each outlined; provinces faded behind");
			}
			else
			{
				EditorGUILayout.HelpBox("No settlements placed yet.", MessageType.Info);
			}
		}

		private void DrawRoutes()
		{
			if (settlements == null)
			{
				settlements = WorldSettlementsBaker.Load(bodyName);
			}
			if (settlements == null)
			{
				EditorGUILayout.HelpBox("Place the settlements first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("routes"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Route the railways"))
				{
					Apply();
					Run("railways", () => WorldRoutesBaker.RouteAndSave(bodyName, Settings().routes));
				}
			}

			if (routes == null)
			{
				try
				{
					routes = WorldRoutesBaker.Load(bodyName);
					routesNote = routes != null ? WorldRoutesBaker.Summary(routes, Cells()) : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the routes: " + e.Message;
				}
			}
			if (routes != null)
			{
				Line(routesNote);
				DrawMap(LoadImage(ref routesImage, WorldRoutesBaker.MapPathFor(bodyName)), "Main lines thick, branches thin; plain track, cuttings and embankments dark, viaducts and bridges brown, tunnels dashed, undersea crossings cyan and dashed; stations ringed");
			}
			else
			{
				EditorGUILayout.HelpBox("No railways routed yet.", MessageType.Info);
			}
		}

		private void DrawLandUse()
		{
			if (settlements == null)
			{
				settlements = WorldSettlementsBaker.Load(bodyName);
			}
			if (settlements == null)
			{
				EditorGUILayout.HelpBox("Place the settlements first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("landUse"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Work out the land use"))
				{
					Apply();
					Run("land use", () => WorldLandUseBaker.WorkAndSave(bodyName, Settings().landUse));
				}
			}

			if (landUse == null)
			{
				try
				{
					landUse = WorldLandUseBaker.Load(bodyName);
					landUseNote = landUse != null ? WorldLandUseBaker.Summary(landUse) : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the land use: " + e.Message;
				}
			}
			if (landUse != null)
			{
				Line(landUseNote);
				DrawMap(LoadImage(ref landUseImage, WorldLandUseBaker.MapPathFor(bodyName)), "Settlements red, gardens light green, fields straw, orchards green, terraces mid green, pasture pale green, rough pasture khaki, woodland dark green, wild heath olive, rock grey, ice white; railways dark");
			}
			else
			{
				EditorGUILayout.HelpBox("No land use worked out yet.", MessageType.Info);
			}
		}

		private void DrawCover()
		{
			if (landUse == null)
			{
				landUse = WorldLandUseBaker.Load(bodyName);
			}
			if (landUse == null)
			{
				EditorGUILayout.HelpBox("Work out the land use first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("cover"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Work out the woods and wild"))
				{
					Apply();
					Run("woods and wild", () => WorldCoverBaker.WorkAndSave(bodyName, Settings().cover));
				}
			}

			if (cover == null)
			{
				try
				{
					cover = WorldCoverBaker.Load(bodyName);
					coverNote = cover != null ? WorldCoverBaker.Summary(cover) : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the woods and wild: " + e.Message;
				}
			}
			if (cover != null)
			{
				Line(coverNote);
				DrawMap(LoadImage(ref coverImage, WorldCoverBaker.MapPathFor(bodyName)), "Woods in greens (rainforest darkest, coppice brightest), wild in straws, heath mauve, bog olive, tundra pale, fell and crag greys; worked land and settlements faded");
			}
			else
			{
				EditorGUILayout.HelpBox("No woods and wild worked out yet.", MessageType.Info);
			}
		}

		private void DrawSpecialPlaces()
		{
			if (cover == null)
			{
				cover = WorldCoverBaker.Load(bodyName);
			}
			if (cover == null)
			{
				EditorGUILayout.HelpBox("Work out the woods and wild first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("specialPlaces"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Find the special places"))
				{
					Apply();
					Run("special places", () => WorldSpecialPlacesBaker.FindAndSave(bodyName, Settings().specialPlaces));
				}
			}

			if (special == null)
			{
				try
				{
					special = WorldSpecialPlacesBaker.Load(bodyName);
					specialNote = special != null ? WorldSpecialPlacesBaker.Summary(special) : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the special places: " + e.Message;
				}
			}
			if (special != null)
			{
				Line(specialNote);
				DrawMap(LoadImage(ref specialImage, WorldSpecialPlacesBaker.MapPathFor(bodyName)), "Settlement heroes small white dots, landmarks gold, ancient sites violet, over the woods and wild");
			}
			else
			{
				EditorGUILayout.HelpBox("No special places found yet.", MessageType.Info);
			}
		}

		private void DrawCorridors()
		{
			if (special == null)
			{
				special = WorldSpecialPlacesBaker.Load(bodyName);
			}
			if (special == null)
			{
				EditorGUILayout.HelpBox("Find the special places first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("corridors"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Shape the curves and find the crossings"))
				{
					Apply();
					Run("curves and crossings", () => WorldCorridorsBaker.ShapeAndSave(bodyName, Settings().corridors) + "\n" + WorldClaimsBaker.GatherAndSave(bodyName, Settings().claims), MakeCloseUp);
				}
			}
			if (corridorsNote == null)
			{
				WorldCorridors shaped = WorldCorridorsBaker.Load(bodyName);
				corridorsNote = shaped != null ? WorldCorridorsBaker.Summary(shaped) : "Not shaped yet.";
			}
			Line(corridorsNote);
			Line("The curves and crossings show in the close-up (click a map): rivers blue, railways dark, bridges brown, grade crossings orange, confluences pale blue, junctions yellow. Shaping them gathers the claims again.");
		}

		private void DrawLanes()
		{
			if (landUse == null)
			{
				landUse = WorldLandUseBaker.Load(bodyName);
			}
			if (landUse == null)
			{
				EditorGUILayout.HelpBox("Work out the land use first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("lanes"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Lay the lanes, hedges and walls"))
				{
					Apply();
					Run("lanes", () => WorldLanesBaker.LayAndSave(bodyName, Settings().lanes) + "\n" + WorldClaimsBaker.GatherAndSave(bodyName, Settings().claims), MakeCloseUp);
				}
			}
			if (lanesNote == null)
			{
				WorldLanes laid = WorldLanesBaker.Load(bodyName);
				lanesNote = laid != null ? WorldLanesBaker.Summary(laid) : "Not laid yet.";
			}
			Line(lanesNote);
			DrawMap(LoadImage(ref lanesImage, WorldLanesBaker.MapPathFor(bodyName)), "Lanes as pale tracks over the land use; in the close-up (click a map) lanes tan, hedges dark green, walls grey, fences brown, their crossings white. Laying them gathers the claims again");
		}

		private void DrawEdits()
		{
			DrawChildren(Layout().FindProperty("groundEdits"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Work out the ground edits"))
				{
					Apply();
					Run("ground edits to cell plans", () => WorldGroundEditsBaker.WorkAndSave(bodyName, Settings().groundEdits) + "\n" + WorldClaimsBaker.GatherAndSave(bodyName, Settings().claims) + "\n" +
					          WorldStreetsBaker.LayAndSave(bodyName, Settings().streets) + "\n" + CellPackBaker.CutAndSave(bodyName));
				}
			}
			if (editsNote == null)
			{
				WorldGroundEdits worked = WorldGroundEditsBaker.Load(bodyName);
				editsNote = worked != null && Heights() != null ? WorldGroundEditsBaker.Summary(worked, Heights()) : "Not worked out yet.";
			}
			Line(editsNote);
			Line("Working them out gathers the claims, lays out the settlements' streets and benches and writes the cell plans again (the railways' claims widen for their earthworks; a terraced settlement's benches are the strips between its terrace paths).");
		}

		private void DrawStreets()
		{
			DrawChildren(Layout().FindProperty("streets"));
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Lay out the streets and plots"))
				{
					Apply();
					Run("streets and cell plans", () => WorldStreetsBaker.LayAndSave(bodyName, Settings().streets) + "\n" + CellPackBaker.CutAndSave(bodyName), () =>
					{
						if (townImage)
						{
							DestroyImmediate(townImage);
						}
						townImage = null;
					});
				}
			}
			if (streetsNote == null)
			{
				WorldStreets laid = WorldStreetsBaker.Load(bodyName);
				streetsNote = laid != null ? WorldStreetsBaker.Summary(laid) : "Not laid out yet.";
			}
			Line(streetsNote);
			int chosen = EditorGUILayout.IntField("Town to draw (settlement number)", town);
			if (chosen != town || GUILayout.Button("Draw the town"))
			{
				town = Mathf.Max(0, chosen);
				if (townImage)
				{
					DestroyImmediate(townImage);
				}
				townImage = LayoutPictures.TownMap(bodyName, town, 768);
			}
			if (townImage)
			{
				DrawMap(townImage, "Plots by age (the old core red-brown, the later rings paler), streets white, terrace paths sand, railways dark and rivers blue over the ground");
			}
		}

		private void DrawPack()
		{
			Line("Each cell's plan stands alone: its outline and edges, what it is, and its pieces of every strip, spot and special place that reaches it, in its own frame. One file holds them all, with an index to read any cell directly.");
			if (GUILayout.Button("Open the Cell Inspector"))
			{
				CellInspectorWindow.Inspect(bodyName, Mathf.Max(0, clickedCell));
			}
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Write the cell plans"))
				{
					Run("cell plans", () => CellPackBaker.CutAndSave(bodyName));
				}
			}
			packNote ??= CellPackBaker.Summary(CellPackBaker.PathFor(bodyName));
			Line(packNote);
		}

		private void DrawClaims()
		{
			if (special == null)
			{
				special = WorldSpecialPlacesBaker.Load(bodyName);
			}
			if (special == null)
			{
				EditorGUILayout.HelpBox("Find the special places first.", MessageType.Info);
				return;
			}
			DrawChildren(Layout().FindProperty("claims"));
			DrawClaimRules();
			using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
			{
				if (GUILayout.Button("Gather the claims"))
				{
					Apply();
					Run("claims", () => WorldClaimsBaker.GatherAndSave(bodyName, Settings().claims), MakeCloseUp);
				}
			}
			if (Claims() != null)
			{
				Line(claimsNote);
				DrawMap(LoadImage(ref claimsImage, WorldClaimsBaker.MapPathFor(bodyName)), "Each cell by how much of it is still usable (white all, deep red none), settlements red, lakes blue; the close-up shows the strips and spots themselves: rivers blue, railways dark, landmarks gold, ancient sites violet");
			}
			else
			{
				EditorGUILayout.HelpBox("No claims gathered yet.", MessageType.Info);
			}
		}

		/// The rule table (ClaimRules), like the physics layer matrix: a row for each kind of claim, its core and its margin,
		/// a column for each kind of thing placed; ticked, the claim keeps that thing off its ground. Saved to the settings
		/// and written for the game at once (the borders and lane-corner trees take it when the cell plans are cut again)
		private void DrawClaimRules()
		{
			LayoutSettings settings = Settings();
			if (!settings)
			{
				return;
			}
			settings.claimRules ??= ClaimRules.Default;
			ClaimRule[] rows = settings.claimRules.Complete();
			Occupant[] columns = { Occupant.Plant, Occupant.BankPlant, Occupant.Tree, Occupant.Rock, Occupant.Building, Occupant.Prop, Occupant.Border, Occupant.Way };
			string[] headings = { "Plant", "Bank", "Tree", "Rock", "Build", "Prop", "Border", "Way" };
			EditorGUILayout.Space();
			EditorGUILayout.LabelField("What each claim keeps off its ground (ticked: kept off)", EditorStyles.boldLabel);
			const float Name = 150, Cell = 46;
			using (new EditorGUILayout.HorizontalScope())
			{
				GUILayout.Space(Name);
				foreach (string heading in headings)
				{
					GUILayout.Label(heading, EditorStyles.miniLabel, GUILayout.Width(Cell));
				}
			}
			bool changed = false;
			for (int r = 0; r < rows.Length; r++)
			{
				for (int zone = 0; zone < 2; zone++)
				{
					// A margin row only for the kinds that have one
					bool margin = zone == 1;
					if (margin && !HasMargin(rows[r].kind))
					{
						continue;
					}
					Occupant value = margin ? rows[r].margin : rows[r].core;
					using (new EditorGUILayout.HorizontalScope())
					{
						GUILayout.Label(margin ? $"   {MarginName(rows[r].kind)}" : ObjectNames.NicifyVariableName(rows[r].kind.ToString()), GUILayout.Width(Name));
						foreach (Occupant column in columns)
						{
							bool was = (value & column) != 0;
							bool now = GUILayout.Toggle(was, GUIContent.none, GUILayout.Width(Cell));
							if (now != was)
							{
								value = now ? value | column : value & ~column;
								changed = true;
							}
						}
					}
					if (margin)
					{
						rows[r].margin = value;
					}
					else
					{
						rows[r].core = value;
					}
				}
			}
			bool reset = GUILayout.Button("Rules back to their defaults", GUILayout.Width(220));
			if (!changed && !reset)
			{
				return;
			}
			Apply();
			Undo.RecordObject(settings, "Claim rules");
			settings.claimRules = reset ? ClaimRules.Default : new ClaimRules { rows = rows };
			EditorUtility.SetDirty(settings);
			AssetDatabase.SaveAssetIfDirty(settings);
			layout.Update();
			settings.claimRules.Save(bodyName);
			lastResult = "Claim rules saved (the game's river and shore plants read them when next built; cut the cell plans again for the borders and lane-corner trees)";
		}

		/// The kinds whose claims have a margin beyond their core, and what it is called
		private static bool HasMargin(ClaimKind kind) => kind is ClaimKind.River or ClaimKind.MainLine or ClaimKind.BranchLine or ClaimKind.LaneCrossing or ClaimKind.TownPath;

		private static string MarginName(ClaimKind kind) => kind switch
		{
			ClaimKind.River => "its banks",
			ClaimKind.LaneCrossing => "its parapets",
			ClaimKind.TownPath => "its verges",
			_ => "its margin",
		};

		private WorldClaims Claims()
		{
			Heights();
			if (claims == null)
			{
				try
				{
					claims = WorldClaimsBaker.Load(bodyName);
					claimsNote = claims != null ? WorldClaimsBaker.Summary(claims, Cells()) : null;
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the claims: " + e.Message;
				}
			}
			return claims;
		}

		private WorldRivers Rivers()
		{
			Heights();
			if (rivers == null)
			{
				try
				{
					rivers = WorldRiversBaker.Load(bodyName);
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the rivers: " + e.Message;
				}
			}
			return rivers;
		}

		private WorldClimate Climate()
		{
			Heights();
			if (climate == null)
			{
				try
				{
					climate = WorldClimateBaker.Load(bodyName);
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the climate: " + e.Message;
				}
			}
			return climate;
		}

		private WorldShore Shore()
		{
			Heights();
			if (shore == null)
			{
				try
				{
					shore = WorldShoreBaker.Load(bodyName);
				}
				catch (System.Exception e)
				{
					lastResult = "Could not read the shoreline: " + e.Message;
				}
			}
			return shore;
		}

		private Texture2D ShoreImage()
		{
			return LoadImage(ref shoreImage, WorldShoreBaker.MapPathFor(bodyName));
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

		/// The chosen body, found once (not on every redraw)
		private bool Body()
		{
			if (body && body.bodyName == bodyName)
			{
				return true;
			}
			try
			{
				body = WorldHeightsBaker.Find(bodyName);
				divisions = WorldHeightsBaker.Divisions(body);
				BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
				shading = placeholder && placeholder.bodySettings ? placeholder.bodySettings.shading : null;
				return true;
			}
			catch (System.ArgumentException)
			{
				body = null;
				return false;
			}
		}

		/// The sea the game draws now (m): from the shading's ocean level and the lowest ground, both at hand
		private float PlanetSea()
		{
			if (heights?.Grid is StripGrid strip)
			{
				return strip.Space.WaterLevel;
			}
			return Body() && shading && heights != null ? WorldShoreBaker.SeaLevelFor(lowest, shading.oceanLevel) : 0;
		}

		private void Forget()
		{
			heights = null;
			cells = null;
			shore = null;
			climate = null;
			rivers = null;
			regions = null;
			settlements = null;
			routes = null;
			landUse = null;
			cover = null;
			special = null;
			claims = null;
			corridorsNote = null;
			lanesNote = null;
			packNote = null;
			editsNote = null;
			streetsNote = null;
			if (lanesImage)
			{
				DestroyImmediate(lanesImage);
			}
			lanesImage = null;
			if (claimsImage)
			{
				DestroyImmediate(claimsImage);
			}
			claimsImage = null;
			if (ringExhibitsImage)
			{
				DestroyImmediate(ringExhibitsImage);
			}
			ringExhibitsImage = null;
			if (specialImage)
			{
				DestroyImmediate(specialImage);
			}
			specialImage = null;
			if (coverImage)
			{
				DestroyImmediate(coverImage);
			}
			coverImage = null;
			if (landUseImage)
			{
				DestroyImmediate(landUseImage);
			}
			landUseImage = null;
			if (routesImage)
			{
				DestroyImmediate(routesImage);
			}
			routesImage = null;
			if (settlementsImage)
			{
				DestroyImmediate(settlementsImage);
			}
			settlementsImage = null;
			if (regionsImage)
			{
				DestroyImmediate(regionsImage);
			}
			regionsImage = null;
			if (riversImage)
			{
				DestroyImmediate(riversImage);
			}
			riversImage = null;
			if (climateImage)
			{
				DestroyImmediate(climateImage);
			}
			climateImage = null;
			if (shoreImage)
			{
				DestroyImmediate(shoreImage);
			}
			shoreImage = null;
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
