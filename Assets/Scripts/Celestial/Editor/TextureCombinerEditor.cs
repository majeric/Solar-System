using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TextureCombiner), true)]
public class TextureCombinerEditor : Editor
{
	public override void OnInspectorGUI()
	{
		DrawDefaultInspector();

		TextureCombiner textureCombiner = (TextureCombiner)target;

		if (GUILayout.Button("Save"))
		{
			string path = Application.dataPath + "/Resources";
			textureCombiner.SaveTexture(path);
		}
	}
}