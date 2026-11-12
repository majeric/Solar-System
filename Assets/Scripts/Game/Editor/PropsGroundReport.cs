using UnityEditor;
using UnityEngine;

/// Heliopause > Props and the Ground: every kind's strategy, depth and steepest connected slope, in seconds and without play
/// (Layout.PropGround.Report, which agents call by eval)
public static class PropsGroundReport
{
	[MenuItem("Heliopause/Props and the Ground")]
	private static void Menu()
	{
		string summary = Layout.PropGround.Report();
		Debug.Log($"Props and the ground: {summary}. Written to {Layout.PropGround.ReportPath}");
		EditorUtility.RevealInFinder(Layout.PropGround.ReportPath);
	}
}
