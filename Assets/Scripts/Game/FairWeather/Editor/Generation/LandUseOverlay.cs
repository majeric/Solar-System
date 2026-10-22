using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Tools &gt; Fair Weather &gt; Land-use overlay: in the Scene view, each cell's name at its centre in its use's
	/// colour (with its story on hover distance), the stations, spaceports, peaks and lakes, and the networks drawn
	/// over the ground. Reads the generator's outputs; draws on whichever Fair Weather ring is in the scene.
	[InitializeOnLoad]
	public static class LandUseOverlay
	{
		private const string MenuPath = "Tools/Fair Weather/Land-use overlay";
		private const string PrefKey = "FairWeather.LandUseOverlay";
		private static bool _on;

		static LandUseOverlay()
		{
			_on = EditorPrefs.GetBool(PrefKey, false);
			SceneView.duringSceneGui += Draw;
		}

		[MenuItem(MenuPath)]
		private static void Toggle()
		{
			_on = !_on;
			EditorPrefs.SetBool(PrefKey, _on);
			SceneView.RepaintAll();
		}

		[MenuItem(MenuPath, true)]
		private static bool ToggleValidate()
		{
			Menu.SetChecked(MenuPath, _on);
			return true;
		}

		private static void Draw(SceneView view)
		{
			if (!_on || Event.current.type != EventType.Repaint)
			{
				return;
			}
			var land = LandUseNode.Load();
			var habitat = Object.FindFirstObjectByType<SpinHabitat>();
			if (land == null || !habitat)
			{
				return;
			}
			var t = habitat.transform;
			var camera = view.camera.transform.position;
			Vector3 World(float s, float a, float h) => t.TransformPoint(GroundSpace.Ring.ToLocal(s, a, h));

			var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
			foreach (var cell in land.cells)
			{
				var at = World(cell.s, cell.a, 25);
				var distance = Vector3.Distance(camera, at);
				if (distance > 4000)
				{
					continue;
				}
				var colour = LandUseNode.UseColour(cell.use);
				Handles.color = colour;
				Handles.DrawSolidDisc(World(cell.s, cell.a, 1), t.TransformDirection(GroundSpace.Ring.Up(cell.s)), 6);
				style.normal.textColor = colour;
				var label = distance < 600 ? $"{cell.name}\n<size=10>{cell.use}</size>" : cell.name;
				style.richText = true;
				Handles.Label(at, label, style);
			}

			var networks = NetworkNode.Load();
			if (networks == null)
			{
				return;
			}
			foreach (var route in networks.routes)
			{
				if (route.points.Count < 2)
				{
					continue;
				}
				var mid = route.points[route.points.Count / 2];
				if (Vector3.Distance(camera, World(mid.x, mid.y, mid.z)) > 2500)
				{
					continue;
				}
				Handles.color = route.elevated ? new Color(1, 0.6f, 0.2f) : route.kind == Networks.Kind.Path ? new Color(0.95f, 0.9f, 0.6f) : Color.white;
				var points = new Vector3[route.points.Count + (route.loop ? 1 : 0)];
				for (var k = 0; k < points.Length; k++)
				{
					var p = route.points[k % route.points.Count];
					points[k] = World(p.x, p.y, p.z + 0.5f);
				}

				Handles.DrawAAPolyLine(route.elevated ? 3 : 2, points);
			}
		}
	}
}
