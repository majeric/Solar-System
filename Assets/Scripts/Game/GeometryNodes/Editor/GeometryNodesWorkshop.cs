using GeometryNodes;
using GeometryNodes.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Heliopause.GeometryNodes.Editor
{
	/// The Geometry Nodes Workshop (Majeric, 2026-10-04: "a little editor workshop in Unity ... where I can create and
	/// display graphs"; for Heliopause, like the Building and Planet Workshops): a scene with a floor, a real sun and a
	/// camera, and a workbench that shows one graph with the game's materials; and this window, which picks the graph,
	/// makes new ones (with their group nodes, opened in the graph window), frames the result and turns the sun. The
	/// scene is Assets/Scenes/GeometryNodesWorkshop.unity, made the first time; new graphs go in Assets/GeometryNodes/Workshop.
	public class GeometryNodesWorkshop : EditorWindow
	{
		private const string ScenePath = "Assets/Scenes/GeometryNodesWorkshop.unity";
		private const string GraphFolder = "Assets/GeometryNodes/Workshop";
		private const string FloorMaterial = "Assets/Scenes/BuildingWorkshopFloor.mat";
		private const string BenchName = "Workbench";

		private GeometryGraph _graph;
		private float _sunHeight = 48, _sunTurn = -35;

		[MenuItem("Tools/Geometry Nodes/Workshop")]
		public static void Open()
		{
			if (Application.isPlaying)
			{
				Debug.LogWarning("Geometry Nodes Workshop: stop playing first");
				return;
			}

			if (!IsWorkshopOpen())
			{
				if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
				{
					return;
				}
				if (System.IO.File.Exists(ScenePath))
				{
					EditorSceneManager.OpenScene(ScenePath);
				}
				else
				{
					CreateScene();
				}
			}

			GetWindow<GeometryNodesWorkshop>("Geometry Nodes Workshop");
		}

		private static bool IsWorkshopOpen() => SceneManager.GetActiveScene().path == ScenePath;

		/// The scene: a sun, a floor, a camera and the workbench (a renderer at the origin)
		public static Scene CreateScene()
		{
			var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
			var sun = new GameObject("Sun").AddComponent<Light>();
			sun.type = LightType.Directional;
			sun.shadows = LightShadows.Soft;
			sun.intensity = 1.1f;
			sun.transform.rotation = Quaternion.Euler(48, -35, 0);

			var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
			floor.name = "Floor";
			floor.transform.localScale = Vector3.one * 20;
			floor.transform.position = Vector3.down * 0.02f;
			var grass = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterial);
			if (grass)
			{
				floor.GetComponent<MeshRenderer>().sharedMaterial = grass;
			}

			var cam = new GameObject("Camera").AddComponent<Camera>();
			cam.tag = "MainCamera";
			cam.transform.position = new Vector3(14, 10, -16);
			cam.transform.LookAt(new Vector3(0, 2, 0));
			cam.farClipPlane = 2000;
			cam.clearFlags = CameraClearFlags.SolidColor;
			cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);

			new GameObject(BenchName).AddComponent<GeometryGraphRenderer>();
			EditorSceneManager.SaveScene(scene, ScenePath);
			return scene;
		}

		private static GeometryGraphRenderer Bench()
		{
			var go = GameObject.Find(BenchName);
			return go ? go.GetComponent<GeometryGraphRenderer>() : null;
		}

		private static Light Sun()
		{
			var go = GameObject.Find("Sun");
			return go ? go.GetComponent<Light>() : null;
		}

		private void OnEnable()
		{
			var bench = Bench();
			if (bench)
			{
				_graph = bench.graph;
			}
			var sun = Sun();
			if (sun)
			{
				var e = sun.transform.eulerAngles;
				_sunHeight = e.x > 180 ? e.x - 360 : e.x;
				_sunTurn = e.y > 180 ? e.y - 360 : e.y;
			}
		}

		private void OnGUI()
		{
			if (!IsWorkshopOpen())
			{
				EditorGUILayout.HelpBox("The workshop scene isn't open.", MessageType.Info);
				if (GUILayout.Button("Open the workshop"))
				{
					Open();
				}
				return;
			}

			var bench = Bench();
			if (!bench)
			{
				EditorGUILayout.HelpBox($"No {BenchName} in this scene.", MessageType.Warning);
				return;
			}

			EditorGUILayout.LabelField("On the bench", EditorStyles.boldLabel);
			var picked = (GeometryGraph)EditorGUILayout.ObjectField("Graph", _graph, typeof(GeometryGraph), false);
			if (picked != _graph)
			{
				Show(bench, picked);
			}

			using (new EditorGUILayout.HorizontalScope())
			{
				if (GUILayout.Button("New graph..."))
				{
					var made = NewGraph();
					if (made)
					{
						Show(bench, made);
						GeometryGraphWindow.Open(made);
					}
				}

				using (new EditorGUI.DisabledScope(!_graph))
				{
					if (GUILayout.Button("Edit"))
					{
						GeometryGraphWindow.Open(_graph);
					}
					if (GUILayout.Button("Rebuild"))
					{
						bench.Rebuild();
					}
					if (GUILayout.Button("Frame"))
					{
						Frame(bench);
					}
				}
			}

			if (_graph)
			{
				EditorGUILayout.HelpBox("Change the graph in the Geometry Nodes window and the bench rebuilds; its inputs are on the Workbench's inspector.", MessageType.None);
			}

			EditorGUILayout.Space();
			EditorGUILayout.LabelField("The sun", EditorStyles.boldLabel);
			EditorGUI.BeginChangeCheck();
			_sunHeight = EditorGUILayout.Slider("Height", _sunHeight, -10, 90);
			_sunTurn = EditorGUILayout.Slider("Turn", _sunTurn, -180, 180);
			if (EditorGUI.EndChangeCheck() && Sun())
			{
				Undo.RecordObject(Sun().transform, "Turn the sun");
				Sun().transform.rotation = Quaternion.Euler(_sunHeight, _sunTurn, 0);
			}
		}

		/// Puts a graph on the bench (its inputs at their defaults) and builds it
		private void Show(GeometryGraphRenderer bench, GeometryGraph graph)
		{
			_graph = graph;
			Undo.RecordObject(bench, "Show a graph on the workbench");
			bench.graph = graph;
			bench.gameObject.name = BenchName;
			if (graph)
			{
				bench.SyncParameters();
				bench.Rebuild();
				Frame(bench);
			}

			EditorUtility.SetDirty(bench);
			EditorSceneManager.MarkSceneDirty(bench.gameObject.scene);
			Selection.activeGameObject = bench.gameObject;
		}

		/// A new, empty graph asset with its Group Input and Output, in the workshop's folder
		private static GeometryGraph NewGraph()
		{
			if (!AssetDatabase.IsValidFolder(GraphFolder))
			{
				AssetDatabase.CreateFolder("Assets/GeometryNodes", "Workshop");
			}
			var path = EditorUtility.SaveFilePanelInProject("New Geometry Graph", "New Graph", "asset", "Where to keep the new graph", GraphFolder);
			if (string.IsNullOrEmpty(path))
			{
				return null;
			}
			var graph = CreateInstance<GeometryGraph>();
			GeometryGraphView.EnsureGroupNodes(graph);
			AssetDatabase.CreateAsset(graph, path);
			AssetDatabase.SaveAssets();
			return graph;
		}

		/// The Scene view framed on what the bench built (or on the bench, if nothing yet)
		private static void Frame(GeometryGraphRenderer bench)
		{
			var view = SceneView.lastActiveSceneView;
			if (!view)
			{
				return;
			}
			var bounds = new Bounds(bench.transform.position, Vector3.one * 4);
			foreach (var r in bench.GetComponentsInChildren<Renderer>())
			{
				bounds.Encapsulate(r.bounds);
			}
			view.Frame(bounds, false);
		}
	}
}
