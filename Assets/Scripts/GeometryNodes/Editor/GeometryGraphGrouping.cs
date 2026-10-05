using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Turns a selection of nodes into a node group: the nodes move into a new graph, every link crossing the
	/// selection's edge becomes one of that graph's inputs or outputs, and a Node Group node takes their place.
	/// A new group is kept inside its parent graph's asset (a custom node of that graph); Share moves it out to
	/// Assets/GeometryNodes/Groups, where every graph's menu lists it.
	public static class GeometryGraphGrouping
	{
		public const string Folder = "Assets/GeometryNodes/Groups";

		/// The groups saved inside a graph's asset: its own custom nodes
		public static List<GeometryGraph> Local(GeometryGraph graph)
		{
			var list = new List<GeometryGraph>();
			var path = graph != null ? AssetDatabase.GetAssetPath(graph) : null;
			if (string.IsNullOrEmpty(path))
			{
				return list;
			}
			foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
			{
				if (o is GeometryGraph g && g != graph)
				{
					list.Add(g);
				}
			}

			list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
			return list;
		}

		/// The project's shared groups, for every graph's node menu
		public static List<GeometryGraph> Shared()
		{
			var list = new List<GeometryGraph>();
			if (!AssetDatabase.IsValidFolder(Folder))
			{
				return list;
			}
			foreach (var guid in AssetDatabase.FindAssets("t:GeometryGraph", new[] { Folder }))
			{
				var g = AssetDatabase.LoadAssetAtPath<GeometryGraph>(AssetDatabase.GUIDToAssetPath(guid));
				if (g != null)
				{
					list.Add(g);
				}
			}

			list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
			return list;
		}

		public static bool IsLocal(GeometryGraph graph, GeometryGraph group)
		{
			return graph != null && group != null && group != graph && AssetDatabase.IsSubAsset(group)
				&& AssetDatabase.GetAssetPath(group) == AssetDatabase.GetAssetPath(graph);
		}

		/// Makes the group named by the user inside the parent graph's asset, with undo for the parent. Returns
		/// the group node.
		public static NodeData MakeGroupAsset(GeometryGraph graph, IEnumerable<int> selected, string name)
		{
			var ids = Groupable(graph, selected);
			if (ids.Count == 0)
			{
				return null;
			}
			var target = ScriptableObject.CreateInstance<GeometryGraph>();
			target.name = CleanName(name);
			var path = AssetDatabase.GetAssetPath(graph);
			if (!string.IsNullOrEmpty(path))
			{
				AssetDatabase.AddObjectToAsset(target, graph);
			}
			Undo.RegisterCompleteObjectUndo(graph, "Make group");
			var node = MakeGroup(graph, ids, target);
			EditorUtility.SetDirty(target);
			EditorUtility.SetDirty(graph);
			AssetDatabase.SaveAssets();
			return node;
		}

		/// Moves a graph's own group out to the shared folder as an asset of its own; the nodes using it keep
		/// working since the object is the same. Returns the new path.
		public static string Share(GeometryGraph graph, GeometryGraph group)
		{
			if (!IsLocal(graph, group))
			{
				return null;
			}
			Directory.CreateDirectory(Folder);
			var path = AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{CleanName(group.name)}.asset");
			AssetDatabase.RemoveObjectFromAsset(group);
			AssetDatabase.CreateAsset(group, path);
			EditorUtility.SetDirty(graph);
			AssetDatabase.SaveAssets();
			return path;
		}

		private static string CleanName(string name)
		{
			name = string.IsNullOrWhiteSpace(name) ? "Group" : name.Trim();
			foreach (var c in Path.GetInvalidFileNameChars())
			{
				name = name.Replace(c, '_');
			}
			return name;
		}

		/// The selected nodes that can go into a group (the graph's own input and output nodes never do)
		public static List<int> Groupable(GeometryGraph graph, IEnumerable<int> selected)
		{
			var ids = new HashSet<int>(selected);
			return graph == null ? new List<int>() : graph.nodes.Where(n => ids.Contains(n.id) && GeometryGraphClipboard.CanCopy(n)).Select(n => n.id).ToList();
		}

		/// Moves the nodes into target (an empty graph) and puts a Node Group node in their place. Inputs are named
		/// after the port they feed (or the parent's parameter when that is the source), outputs after the port
		/// they come from; the first geometry output is the group's main Geometry.
		public static NodeData MakeGroup(GeometryGraph graph, IEnumerable<int> selected, GeometryGraph target)
		{
			var ids = new HashSet<int>(Groupable(graph, selected));
			if (ids.Count == 0 || target == null)
			{
				return null;
			}
			var groupInput = target.FindNode(GroupInputNode.Path) ?? target.AddNode(GroupInputNode.Path, Vector2.zero);
			var groupOutput = target.FindNode(GroupOutputNode.Path) ?? target.AddNode(GroupOutputNode.Path, Vector2.zero);
			var parentInput = graph.FindNode(GroupInputNode.Path);

			var map = new Dictionary<int, int>();
			var nodes = new Dictionary<int, GeoNode>();
			var min = new Vector2(float.MaxValue, float.MaxValue);
			var max = new Vector2(float.MinValue, float.MinValue);
			foreach (var source in graph.nodes)
			{
				if (!ids.Contains(source.id))
				{
					continue;
				}
				var copy = target.AddNode(source.type, source.position);
				copy.label = source.label;
				copy.settings = source.settings.Select(s => new Setting { name = s.name, value = s.value }).ToList();
				copy.defaults = source.defaults.Select(d => d.Clone()).ToList();
				map[source.id] = copy.id;
				nodes[source.id] = NodeRegistry.Create(source);
				min = Vector2.Min(min, source.position);
				max = Vector2.Max(max, source.position);
			}

			var centre = (min + max) / 2;
			groupInput.position = new Vector2(min.x - 320, centre.y);
			groupOutput.position = new Vector2(max.x + 320, centre.y);

			// Links crossing into the selection: one input per external source port, however many ports it feeds
			var inputs = new Dictionary<(int, string), string>();
			var outputs = new Dictionary<(int, string), string>();
			var incoming = new List<(int node, string port, string input)>();
			var outgoing = new List<(string output, int node, string port)>();
			foreach (var l in graph.links.ToList())
			{
				var fromInside = ids.Contains(l.fromNode);
				var toInside = ids.Contains(l.toNode);
				if (fromInside && toInside)
				{
					target.Link(map[l.fromNode], l.fromPort, map[l.toNode], l.toPort);
				}
				else if (toInside)
				{
					var port = nodes[l.toNode]?.Input(l.toPort);
					var kind = port?.Kind ?? ValueKind.Float;
					if (!inputs.TryGetValue((l.fromNode, l.fromPort), out var name))
					{
						var wanted = parentInput != null && l.fromNode == parentInput.id ? l.fromPort : l.toPort;
						name = Unique(wanted, target.inputs.Select(p => p.name).Concat(new[] { "Graph" }));
						// The default is the parent's parameter default when that is the source, else the port's own
						var parameter = parentInput != null && l.fromNode == parentInput.id ? graph.Input(l.fromPort) : null;
						var def = parameter != null ? parameter.defaultValue : graph.Node(l.toNode).GetDefault(l.toPort);
						var p = target.AddInput(name, kind, kind == ValueKind.Geometry ? null : def?.Value ?? port?.Default);
						if (def != null && kind == ValueKind.Object)
						{
							p.defaultValue.obj = def.obj;
						}
						if (parameter != null && parameter.kind == kind)
						{
							p.hasRange = parameter.hasRange;
							p.min = parameter.min;
							p.max = parameter.max;
						}

						inputs[(l.fromNode, l.fromPort)] = name;
						incoming.Add((l.fromNode, l.fromPort, name));
					}

					target.Link(groupInput.id, name, map[l.toNode], l.toPort);
				}
				else if (fromInside)
				{
					if (!outputs.TryGetValue((l.fromNode, l.fromPort), out var name))
					{
						var kind = nodes[l.fromNode]?.Output(l.fromPort)?.Kind ?? ValueKind.Float;
						if (kind == ValueKind.Geometry && !outputs.ContainsValue("Geometry"))
						{
							name = "Geometry";
						}
						else
						{
							name = Unique(l.fromPort, target.outputs.Select(p => p.name).Concat(new[] { "Geometry" }));
							target.AddOutput(name, kind);
						}

						outputs[(l.fromNode, l.fromPort)] = name;
						target.Link(map[l.fromNode], l.fromPort, groupOutput.id, name);
					}

					outgoing.Add((name, l.toNode, l.toPort));
				}
			}

			foreach (var id in ids)
			{
				graph.RemoveNode(id);
			}
			var node = graph.AddNode(NodeGroupNode.Path, centre);
			node.EnsureDefault("Graph", ValueKind.Object, target);
			foreach (var (from, port, input) in incoming)
			{
				graph.Link(from, port, node.id, input);
			}
			foreach (var (output, to, port) in outgoing)
			{
				graph.Link(node.id, output, to, port);
			}

			return node;
		}

		private static string Unique(string wanted, IEnumerable<string> taken)
		{
			var set = new HashSet<string>(taken);
			if (!set.Contains(wanted))
			{
				return wanted;
			}
			for (var n = 2; ; n++)
			{
				var candidate = wanted + " " + n;
				if (!set.Contains(candidate))
				{
					return candidate;
				}
			}
		}
	}

	/// A small window asking for one line of text (the group's name): Enter or OK accepts, Escape cancels
	public class NamePromptWindow : EditorWindow
	{
		private string _value;
		private string _label;
		private Action<string> _ok;
		private bool _focused;

		public static void Show(string title, string label, string initial, Vector2 screenPosition, Action<string> ok)
		{
			var w = CreateInstance<NamePromptWindow>();
			w.titleContent = new GUIContent(title);
			w._label = label;
			w._value = initial;
			w._ok = ok;
			w.position = new Rect(screenPosition.x, screenPosition.y, 300, 70);
			w.ShowUtility();
			w.Focus();
		}

		private void OnGUI()
		{
			var e = Event.current;
			if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { Close(); return; }
			var accept = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
			GUILayout.Space(6);
			GUI.SetNextControlName("name");
			_value = EditorGUILayout.TextField(_label, _value);
			if (!_focused)
			{
				EditorGUI.FocusTextInControl("name");
				_focused = true;
			}

			GUILayout.BeginHorizontal();
			GUILayout.FlexibleSpace();
			if (GUILayout.Button("Cancel", GUILayout.Width(70))) { Close(); return; }
			if (GUILayout.Button("OK", GUILayout.Width(70)) || accept)
			{
				var ok = _ok;
				var value = _value;
				Close();
				ok?.Invoke(value);
			}

			GUILayout.EndHorizontal();
		}
	}
}
