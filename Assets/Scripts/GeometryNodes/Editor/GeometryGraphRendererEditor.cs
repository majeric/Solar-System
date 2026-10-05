using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// The renderer's inspector: the graph, its exposed parameters as fields (sliders when ranged), materials by
	/// index, and the last build's size and timing. Changes evaluate on a worker, with a progress bar beside the
	/// parameters while they do.
	[CustomEditor(typeof(GeometryGraphRenderer))]
	public class GeometryGraphRendererEditor : UnityEditor.Editor
	{
		/// Redrawn while an evaluation runs, so the bar moves
		public override bool RequiresConstantRepaint() => target is GeometryGraphRenderer r && r.Job != null;

		/// A progress bar for a job, with Cancel; false once there's none
		public static bool ProgressBar(GraphJob job, System.Action cancel)
		{
			if (job == null)
			{
				return false;
			}
			EditorGUILayout.BeginHorizontal();
			var rect = EditorGUILayout.GetControlRect(GUILayout.Height(18));
			EditorGUI.ProgressBar(rect, job.Progress.Fraction, job.Progress.ToString());
			if (GUILayout.Button("Cancel", GUILayout.Width(60)))
			{
				cancel();
			}
			EditorGUILayout.EndHorizontal();
			return true;
		}

		public override void OnInspectorGUI()
		{
			var r = (GeometryGraphRenderer)target;
			serializedObject.Update();
			EditorGUI.BeginChangeCheck();
			EditorGUILayout.PropertyField(serializedObject.FindProperty("graph"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("materials"), true);
			EditorGUILayout.PropertyField(serializedObject.FindProperty("colliders"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("realiseInstances"));
			using (new EditorGUI.DisabledScope(r.realiseInstances))
			{
				EditorGUILayout.PropertyField(serializedObject.FindProperty("gpuInstancing"), new GUIContent("GPU Instancing", "With Realise Instances off: draw copies of a mesh by GPU instancing instead of a GameObject each"));
			}
			using (new EditorGUI.DisabledScope(r.realiseInstances || !r.gpuInstancing))
			{
				EditorGUILayout.PropertyField(serializedObject.FindProperty("copiesAsObjects"));
			}
			EditorGUILayout.PropertyField(serializedObject.FindProperty("objectColliders"));
			EditorGUILayout.PropertyField(serializedObject.FindProperty("drawGizmos"));
			// Graphs with a Scene Time node: run the clock in the Scene view
			if (r.UsesSceneTime)
			{
				EditorGUILayout.PropertyField(serializedObject.FindProperty("animateInEditor"));
			}
			var changed = EditorGUI.EndChangeCheck();
			serializedObject.ApplyModifiedProperties();

			if (r.graph != null)
			{
				r.SyncParameters();
				EditorGUILayout.Space();
				EditorGUILayout.LabelField("Parameters", EditorStyles.boldLabel);
				ProgressBar(r.Job, r.CancelJob);
				foreach (var p in r.graph.inputs)
				{
					var v = r.parameters.Find(x => x.port == p.name);
					if (v == null || p.kind == ValueKind.Geometry)
					{
						continue;
					}
					EditorGUI.BeginChangeCheck();
					object value;
					// Live inputs only move the baked pieces, so they're cheap to drag; the tick box bakes one in as a
					// constant on this renderer, merging what it would move with the rest
					var isLive = p.live && !r.constants.Contains(p.name);
					var label = new GUIContent(isLive ? p.name + " (live)" : p.name, p.tooltip);
					EditorGUILayout.BeginHorizontal();
					if (p.hasRange && p.kind == ValueKind.Float)
					{
						value = EditorGUILayout.Slider(label, (float)v.Value, p.min, p.max);
					}
					else if (p.hasRange && p.kind == ValueKind.Int)
					{
						value = EditorGUILayout.IntSlider(label, (int)v.Value, (int)p.min, (int)p.max);
					}
					else
					{
						value = GeometryGraphWindow.ValueField(label, v);
					}
					using (new EditorGUI.DisabledScope(!p.live))
					{
						var bake = EditorGUILayout.ToggleLeft(new GUIContent("Bake", p.live ? "Bake this Live input in as a constant on this renderer: what it moves merges with the rest, and it can't change in play" : "Baked: the graph doesn't mark it Live, so it's fixed when the graph is baked"), !isLive, GUILayout.Width(48));
						if (p.live && bake == isLive)
						{
							Undo.RecordObject(r, "Bake input");
							if (bake)
							{
								r.constants.Add(p.name);
							}
							else
							{
								r.constants.Remove(p.name);
							}
							changed = true;
						}
					}

					EditorGUILayout.EndHorizontal();
					if (EditorGUI.EndChangeCheck())
					{
						Undo.RecordObject(r, "Edit parameter");
						v.Value = value;
						changed = true;
					}
				}

				EditorGUILayout.Space();
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Open graph"))
				{
					GeometryGraphWindow.Open(r.graph);
				}
				EditorGUILayout.EndHorizontal();
			}

			var rebuild = false;
			if (r.graph != null)
			{
				EditorGUILayout.BeginHorizontal();
				if (GUILayout.Button("Rebuild"))
				{
					rebuild = true;
				}
				// Saves the bake with the object (its prefab, or its scene); the build bakes anything left stale
				if (GUILayout.Button(new GUIContent("Bake", "Save the bake into this object's prefab (or scene), meshes in a .Baked folder beside it")))
				{
					GeometryBaking.Bake(r);
				}
				EditorGUILayout.EndHorizontal();
				var state = !r.HasSavedBake ? "Not baked: the build will bake it" : GeometryBaking.NeedsBake(r) ? "Saved bake out of date: Bake, or the build will" : "Saved bake up to date";
				EditorGUILayout.LabelField(state, EditorStyles.miniLabel);
			}
			if (changed || rebuild)
			{
				EditorUtility.SetDirty(r);
				if (rebuild)
				{
					// Rebuild means all of it: nothing kept from the last evaluation
					r.Cache.Clear();
					r.RebuildInBackground();
				}
				else
				{
					r.Refresh(true);
				}
			}

			if (!string.IsNullOrEmpty(r.Status))
			{
				EditorGUILayout.HelpBox(r.Status, r.Status.StartsWith("Failed") || r.Status.Contains("node ") ? MessageType.Error : MessageType.Info);
			}
		}
	}
}
