using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// The renderer's inspector: the graph, its exposed parameters as fields (sliders when ranged), materials by
	/// index, and the last build's size and timing
	[CustomEditor(typeof(GeometryGraphRenderer))]
	public class GeometryGraphRendererEditor : UnityEditor.Editor
	{
		public override void OnInspectorGUI()
		{
			var r = (GeometryGraphRenderer)target;
			serializedObject.Update();
			EditorGUI.BeginChangeCheck();
			EditorGUILayout.PropertyField(serializedObject.FindProperty("graph"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("materials"), true);
			EditorGUILayout.PropertyField(serializedObject.FindProperty("colliders"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("realiseInstances"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("drawGizmos"));
			var changed = EditorGUI.EndChangeCheck();
			serializedObject.ApplyModifiedProperties();

			if (r.graph != null)
			{
				r.SyncParameters();
				EditorGUILayout.Space();
				EditorGUILayout.LabelField("Parameters", EditorStyles.boldLabel);
				foreach (var p in r.graph.inputs)
				{
					var v = r.parameters.Find(x => x.port == p.name);
					if (v == null || p.kind == ValueKind.Geometry) continue;
					EditorGUI.BeginChangeCheck();
					object value;
					if (p.hasRange && p.kind == ValueKind.Float) value = EditorGUILayout.Slider(p.name, (float)v.Value, p.min, p.max);
					else if (p.hasRange && p.kind == ValueKind.Int) value = EditorGUILayout.IntSlider(p.name, (int)v.Value, (int)p.min, (int)p.max);
					else value = GeometryGraphWindow.ValueField(p.name, v);
					if (EditorGUI.EndChangeCheck())
					{
						Undo.RecordObject(r, "Edit parameter");
						v.Value = value;
						changed = true;
					}
				}

				EditorGUILayout.Space();
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Rebuild")) changed = true;
				if (GUILayout.Button("Open graph")) GeometryGraphWindow.Open(r.graph);
				EditorGUILayout.EndHorizontal();
			}

			if (changed)
			{
				EditorUtility.SetDirty(r);
				r.Rebuild();
			}

			if (!string.IsNullOrEmpty(r.Status)) EditorGUILayout.HelpBox(r.Status, r.Status.StartsWith("Failed") || r.Status.Contains("node ") ? MessageType.Error : MessageType.Info);
		}
	}
}
