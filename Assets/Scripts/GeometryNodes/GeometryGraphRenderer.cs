using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Shows a graph in a scene: builds its meshes, instances and colliders as children, and rebuilds when the
	/// graph or the parameters change. The parameters mirror the graph's group inputs (the inspector edits them).
	[ExecuteAlways]
	public class GeometryGraphRenderer : MonoBehaviour
	{
		public GeometryGraph graph;
		public List<PortValue> parameters = new();
		public List<Material> materials = new();
		public bool colliders = true;
		public bool realiseInstances = true;
		[Tooltip("Draw the point cloud and curves of the result as gizmos")] public bool drawGizmos = true;

		[NonSerialized] public GeometryOutput Output;
		[NonSerialized] public string Status = "";
		private readonly List<GameObject> _built = new();
		private GeometryGraph _subscribed;

		private void OnEnable()
		{
			Subscribe();
			if (Output == null) Rebuild();
		}

		private void OnDisable()
		{
			if (_subscribed != null) _subscribed.Changed -= Rebuild;
			_subscribed = null;
		}

		private void Subscribe()
		{
			if (_subscribed == graph) return;
			if (_subscribed != null) _subscribed.Changed -= Rebuild;
			_subscribed = graph;
			if (_subscribed != null) _subscribed.Changed += Rebuild;
		}

		private void OnValidate()
		{
			if (!isActiveAndEnabled) return;
			Subscribe();
#if UNITY_EDITOR
			UnityEditor.EditorApplication.delayCall += () => { if (this) Rebuild(); };
#else
			Rebuild();
#endif
		}

		/// The parameters as the evaluator wants them: name to value
		public Dictionary<string, object> ParameterValues()
		{
			var d = new Dictionary<string, object>();
			if (graph == null) return d;
			foreach (var p in graph.inputs)
			{
				var mine = parameters.Find(v => v.port == p.name);
				d[p.name] = mine != null && mine.kind == p.kind ? mine.Value : p.defaultValue.Value;
			}

			return d;
		}

		/// Adds an entry for every graph input that has none, and drops entries for inputs that went away
		public void SyncParameters()
		{
			if (graph == null) return;
			parameters.RemoveAll(v => graph.Input(v.port) == null);
			foreach (var p in graph.inputs)
			{
				var mine = parameters.Find(v => v.port == p.name);
				if (mine == null || mine.kind != p.kind)
				{
					parameters.RemoveAll(v => v.port == p.name);
					var copy = p.defaultValue.Clone();
					copy.port = p.name;
					copy.kind = p.kind;
					parameters.Add(copy);
				}
			}
		}

		public void SetParameter(string name, object value)
		{
			var p = parameters.Find(v => v.port == name);
			if (p == null)
			{
				var input = graph != null ? graph.Input(name) : null;
				if (input == null) return;
				p = new PortValue { port = name, kind = input.kind };
				parameters.Add(p);
			}

			p.Value = value;
		}

		public void Clear()
		{
			foreach (var go in _built)
			{
				if (!go) continue;
				if (Application.isPlaying) Destroy(go);
				else DestroyImmediate(go);
			}

			_built.Clear();
			// Children left by an earlier session (the list isn't serialised)
			for (var i = transform.childCount - 1; i >= 0; i--)
			{
				var child = transform.GetChild(i).gameObject;
				if (!child.name.StartsWith("GN ")) continue;
				if (Application.isPlaying) Destroy(child);
				else DestroyImmediate(child);
			}
		}

		public void Rebuild()
		{
			if (!this) return;
			Clear();
			Output = null;
			if (graph == null)
			{
				Status = "No graph";
				return;
			}

			try
			{
				// Placed where it stands, so graphs that raycast the scene find the ground under it
				Physics.SyncTransforms();
				var result = graph.Evaluate(ParameterValues(), transform.localToWorldMatrix);
				Output = GeometryOutput.From(result, realiseInstances);
				var holder = new GameObject("GN " + graph.name);
				holder.transform.SetParent(transform, false);
				holder.layer = gameObject.layer;
				holder.hideFlags = HideFlags.DontSave;
				_built.Add(holder);
				Output.Build(holder.transform, materials, colliders, gameObject.layer);
				Status = $"{Output.Vertices} vertices, {Output.Triangles} triangles, {Output.Instances.Count} instances, {Output.Milliseconds:0.0} ms"
					+ (Output.Errors.Count > 0 ? "\n" + string.Join("\n", Output.Errors) : "");
			}
			catch (Exception e)
			{
				Status = "Failed: " + e.Message;
				Debug.LogException(e, this);
			}
		}

		private void OnDrawGizmosSelected()
		{
			if (!drawGizmos || Output == null) return;
			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.color = new Color(1, 0.6f, 0.1f);
			foreach (var p in Output.Points) Gizmos.DrawSphere(p, 0.05f);
			Gizmos.color = new Color(0.2f, 0.9f, 1f);
			foreach (var c in Output.Curves) for (var i = 0; i + 1 < c.Length; i++) Gizmos.DrawLine(c[i], c[i + 1]);
			Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.6f);
			foreach (var collider in Output.Colliders) collider.DrawGizmos(transform.localToWorldMatrix);
		}
	}
}
