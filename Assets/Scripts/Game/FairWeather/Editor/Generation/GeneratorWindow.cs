using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Tools &gt; Fair Weather &gt; Generator: the generation tree, what's stale, and running any node (alone, or with
	/// everything downstream of it) over any part of the ring
	public class GeneratorWindow : EditorWindow
	{
		private enum ScopeMode
		{
			WholeRing,
			Degrees,
			AroundSceneCamera,
		}

		private ScopeMode _mode;
		private float _from = 170, _to = 200;
		private float _radius = 300;
		private Vector2 _scroll;
		private Editor _planEditor, _settingsEditor;
		private bool _showPlan, _showSettings;
		private GenContext _context;

		[MenuItem("Tools/Fair Weather/Generator")]
		public static void Open() => GetWindow<GeneratorWindow>("Fair Weather");

		private void OnEnable() => _context = GenContext.Load();

		private GenScope Scope()
		{
			switch (_mode)
			{
				case ScopeMode.Degrees:
					return GenScope.Degrees(_context.Space, _from, _to);
				case ScopeMode.AroundSceneCamera:
					Camera camera = SceneView.lastActiveSceneView ? SceneView.lastActiveSceneView.camera : null;
					SpinHabitat habitat = FindFirstObjectByType<SpinHabitat>();
					if (!camera || !habitat)
					{
						return new GenScope(_context.Space);
					}
					Vector3 local = habitat.transform.InverseTransformPoint(camera.transform.position);
					return GenScope.Around(_context.Space, _context.Space.FromLocal(local).x, _radius);
				default:
					return GenScope.All(_context.Space);
			}
		}

		private void OnGUI()
		{
			_context ??= GenContext.Load();
			_scroll = EditorGUILayout.BeginScrollView(_scroll);

			EditorGUILayout.LabelField("Scope", EditorStyles.boldLabel);
			_mode = (ScopeMode)EditorGUILayout.EnumPopup("Run over", _mode);
			if (_mode == ScopeMode.Degrees)
			{
				_from = EditorGUILayout.Slider("From (degrees)", _from, 0, 360);
				_to = EditorGUILayout.Slider("To (degrees)", _to, 0, 360);
			}
			else if (_mode == ScopeMode.AroundSceneCamera)
			{
				_radius = EditorGUILayout.Slider("Radius (m)", _radius, 50, 2000);
			}

			GenScope scope = Scope();
			EditorGUILayout.LabelField("Covers", scope.ToString());

			EditorGUILayout.Space();
			EditorGUILayout.LabelField("Generation tree", EditorStyles.boldLabel);
			foreach (GenNode node in GenGraph.Nodes)
			{
				bool[] stale = _context.Store.Stale(node, _context);
				int staleInScope = scope.Each().Count(c => stale[c]);
				int staleTotal = stale.Count(x => x);
				using (new EditorGUILayout.HorizontalScope())
				{
					GUIContent label = new GUIContent($"{new string(' ', node.Level * 2)}{node.Id}", node.Description);
					EditorGUILayout.LabelField(label, GUILayout.MinWidth(160));
					string status = staleTotal == 0 ? "up to date" : $"stale: {staleInScope} here, {staleTotal} in all";
					GUIStyle style = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = staleTotal == 0 ? new Color(0.4f, 0.8f, 0.4f) : new Color(0.95f, 0.7f, 0.3f) } };
					EditorGUILayout.LabelField(status, style, GUILayout.Width(170));
					if (GUILayout.Button(new GUIContent("Run", "Run this node over the scope"), GUILayout.Width(44)))
					{
						GenGraph.Run(node, scope, false, _context);
					}

					if (GUILayout.Button(new GUIContent("Run ↓", "Run this node and everything downstream of it over the scope"), GUILayout.Width(52)))
					{
						GenGraph.Run(node, scope, true, _context);
					}
				}
			}

			EditorGUILayout.Space();
			_showPlan = EditorGUILayout.Foldout(_showPlan, "Land-use plan (level 1)", true);
			if (_showPlan)
			{
				Editor.CreateCachedEditor(_context.Plan, null, ref _planEditor);
				_planEditor.OnInspectorGUI();
			}

			_showSettings = EditorGUILayout.Foldout(_showSettings, "Generator settings", true);
			if (_showSettings)
			{
				Editor.CreateCachedEditor(_context.Settings, null, ref _settingsEditor);
				_settingsEditor.OnInspectorGUI();
			}

			if (_context.Log.Count > 0)
			{
				EditorGUILayout.Space();
				EditorGUILayout.LabelField("Last run", EditorStyles.boldLabel);
				foreach (string line in _context.Log.Skip(Mathf.Max(0, _context.Log.Count - 12)))
				{
					EditorGUILayout.LabelField(line, EditorStyles.miniLabel);
				}
			}

			EditorGUILayout.EndScrollView();
		}
	}
}
