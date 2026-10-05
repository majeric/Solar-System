using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(GravityObject), true)]
[CanEditMultipleObjects]
public class GravityBodyEditor : Editor
{
	private GravityObject gravityObject;
	private bool showDebugInfo;

	public override void OnInspectorGUI()
	{
		DrawDefaultInspector();

		EditorGUILayout.Space(10);
		EditorGUILayout.LabelField("Debug", EditorStyles.boldLabel);
		showDebugInfo = EditorGUILayout.Foldout(showDebugInfo, "Debug info");
		if (showDebugInfo)
		{
			string[] gravityInfo = GetGravityInfo(gravityObject.transform.position, gravityObject as CelestialBody);
			for (int i = 0; i < gravityInfo.Length; i++)
			{
				EditorGUILayout.LabelField(gravityInfo[i]);
			}
		}
	}

	private void OnEnable()
	{
		gravityObject = (GravityObject)target;
		showDebugInfo = EditorPrefs.GetBool(gravityObject.gameObject.name + nameof(showDebugInfo), false);
	}

	private void OnDisable()
	{
		if (gravityObject)
		{
			EditorPrefs.SetBool(gravityObject.gameObject.name + nameof(showDebugInfo), showDebugInfo);
		}
	}

	private static string[] GetGravityInfo(Vector3 point, CelestialBody ignore = null)
	{
		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		Vector3 totalAcc = Vector3.zero;

		// gravity
		List<FloatAndString> forceAndName = new List<FloatAndString>();
		foreach (CelestialBody body in bodies)
		{
			if (body != ignore)
			{
				Vector3 offsetToBody = body.Position - point;
				float sqrDst = offsetToBody.sqrMagnitude;
				Vector3 dirToBody = offsetToBody / Mathf.Sqrt(sqrDst);
				float acceleration = Universe.gravitationalConstant * body.Mass / sqrDst;
				totalAcc += dirToBody * acceleration;
				forceAndName.Add(new FloatAndString() { floatVal = acceleration, stringVal = body.gameObject.name });
			}
		}

		forceAndName.Sort((a, b) => b.floatVal.CompareTo(a.floatVal));
		string[] info = new string[forceAndName.Count + 1];
		info[0] = $"acc: {totalAcc} (mag = {totalAcc.magnitude})";
		for (int i = 0; i < forceAndName.Count; i++)
		{
			info[i + 1] = $"acceleration due to {forceAndName[i].stringVal}: {forceAndName[i].floatVal}";
		}

		return info;
	}

	private struct FloatAndString
	{
		public float floatVal;
		public string stringVal;
	}
}