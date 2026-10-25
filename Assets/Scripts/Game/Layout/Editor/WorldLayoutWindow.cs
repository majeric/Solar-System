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
			"Cells (Voronoi over the whole planet)", "Shoreline (land, shore, sea, deep sea)", "Climate", "Rivers and lakes",
			"Regions (grown over the cells)", "Settlements", "Routes", "Land use", "Woods and wild", "Special places",
			"Ground edits", "Inside settlements",
		};

		private const string BodyPref = "Layout.Body";
		private const string MapWidthPref = "Layout.MapWidth";
		private static readonly int[] mapWidths = { 1024, 2048, 4096, 8192 };

		private string bodyName;
		private Vector2 scroll;
		private bool groundOpen = true;
		private string lastResult;

		private WorldHeights heights;
		private Texture2D mapImage;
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
			using (new EditorGUI.DisabledScope(true))
			{
				for (int i = 0; i < comingLayers.Length; i++)
				{
					EditorGUILayout.LabelField($"{i + 2}. {comingLayers[i]}: not built yet", EditorStyles.wordWrappedLabel);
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

			DrawMap();
		}

		/// The height map, filling the window's width, with the height under the cursor
		private void DrawMap()
		{
			Texture2D image = MapImage();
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
			}
			EditorGUILayout.LabelField(readout, EditorStyles.wordWrappedLabel);
			EditorGUILayout.LabelField("Dark blue lowest to yellow highest, relief exaggerated 20 times; north at the top, longitude 0 (+z) in the middle", EditorStyles.wordWrappedMiniLabel);
			if (e.type == EventType.MouseMove)
			{
				Repaint();
			}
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
			if (loadedFor != bodyName)
			{
				Forget();
			}
			string png = WorldHeightsBaker.MapPathFor(bodyName) + ".png";
			if (!mapImage && File.Exists(png))
			{
				mapImage = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
				mapImage.LoadImage(File.ReadAllBytes(png));
				loadedFor = bodyName;
			}
			return mapImage;
		}

		private void Forget()
		{
			heights = null;
			if (mapImage)
			{
				DestroyImmediate(mapImage);
			}
			mapImage = null;
			loadedFor = null;
		}
	}
}
