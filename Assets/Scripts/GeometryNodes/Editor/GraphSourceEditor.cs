using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// GraphSource's inspector: what made this object, and a button to open that graph
	[CustomEditor(typeof(GraphSource))]
	public class GraphSourceEditor : UnityEditor.Editor
	{
		public override void OnInspectorGUI()
		{
			var source = (GraphSource)target;
			EditorGUILayout.LabelField("Made by", source.graph != null ? source.graph.name : "(graph missing)", EditorStyles.boldLabel);
			EditorGUILayout.LabelField("Place", source.place);
			using (new EditorGUI.DisabledScope(source.graph == null))
			{
				if (GUILayout.Button("Open Graph"))
				{
					GeometryGraphWindow.Open(source.graph);
				}
			}

			using (new EditorGUI.DisabledScope(true))
			{
				EditorGUILayout.ObjectField("Graph Asset", source.graph, typeof(GeometryGraph), false);
			}
		}
	}
}
