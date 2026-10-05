using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Only links inside the copied selection travel with it; graph input and output nodes stay unique.
	public static class GeometryGraphClipboard
	{
		private const string Prefix = "Heliopause.GeometryNodes/1\n";
		[Serializable]
		private class Payload
		{
			public List<NodeData> nodes = new();
			public List<LinkData> links = new();
		}

		public static bool CanCopy(NodeData node) => node.type != GroupInputNode.Path && node.type != GroupOutputNode.Path;

		public static string Copy(GeometryGraph graph, IEnumerable<int> selected)
		{
			if (graph == null)
			{
				return "";
			}

			var ids = new HashSet<int>(selected);
			var payload = new Payload { nodes = graph.nodes.Where(n => ids.Contains(n.id) && CanCopy(n)).ToList() };
			if (payload.nodes.Count == 0)
			{
				return "";
			}

			ids = new HashSet<int>(payload.nodes.Select(n => n.id));
			payload.links = graph.links.Where(l => ids.Contains(l.fromNode) && ids.Contains(l.toNode)).ToList();
			return Prefix + JsonUtility.ToJson(payload);
		}

		private static Payload Read(string text)
		{
			if (string.IsNullOrEmpty(text) || !text.StartsWith(Prefix, StringComparison.Ordinal))
			{
				return null;
			}

			try
			{
				var payload = JsonUtility.FromJson<Payload>(text.Substring(Prefix.Length));
				if (payload?.nodes == null || payload.links == null || payload.nodes.Count == 0)
				{
					return null;
				}

				var ids = new HashSet<int>();
				foreach (var node in payload.nodes)
				{
					if (node == null || node.type == null || !CanCopy(node) || !NodeRegistry.Types.ContainsKey(node.type)
					    || !ids.Add(node.id) || node.settings == null || node.defaults == null
					    || node.settings.Any(s => s == null) || node.defaults.Any(d => d == null))
					{
						return null;
					}
				}

				foreach (var link in payload.links)
				{
					if (link == null || !ids.Contains(link.fromNode) || !ids.Contains(link.toNode)
					    || string.IsNullOrEmpty(link.fromPort) || string.IsNullOrEmpty(link.toPort))
					{
						return null;
					}
				}

				return payload;
			}
			catch (ArgumentException) { return null; }
		}

		public static bool CanPaste(string text) => Read(text) != null;

		public static List<int> Paste(GeometryGraph graph, string text, Vector2 offset, string operation = "Paste nodes")
		{
			var added = new List<int>();
			var payload = Read(text);
			if (graph == null || payload == null)
			{
				return added;
			}

			Undo.RegisterCompleteObjectUndo(graph, operation);
			var ids = new Dictionary<int, int>();
			foreach (var source in payload.nodes)
			{
				var copy = graph.AddNode(source.type, source.position + offset);
				copy.label = source.label;
				copy.settings = source.settings;
				copy.defaults = source.defaults;
				ids[source.id] = copy.id;
				added.Add(copy.id);
			}
			foreach (var link in payload.links)
			{
				graph.Link(ids[link.fromNode], link.fromPort, ids[link.toNode], link.toPort);
			}

			EditorUtility.SetDirty(graph);
			return added;
		}
	}
}
