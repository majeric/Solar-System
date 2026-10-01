using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GeometryNodes.Editor
{
	/// The graph editor: double-click a Geometry Graph asset. Nodes come from the registry (right-click > Create Node
	/// for the search), links are made by dragging ports, unconnected inputs are edited on the node, and every
	/// change re-evaluates the graph (the status bar) and tells the scene's renderers to rebuild.
	public class GeometryGraphWindow : EditorWindow
	{
		private GeometryGraph _graph;
		private GeometryGraphView _view;
		private Label _status;
		private ObjectField _field;
		private IMGUIContainer _side;
		private bool _sideOpen = true;

		[OnOpenAsset]
		public static bool OnOpen(int instanceId, int line)
		{
			var graph = EditorUtility.InstanceIDToObject(instanceId) as GeometryGraph;
			if (graph == null) return false;
			Open(graph);
			return true;
		}

		[MenuItem("Window/Geometry Nodes")]
		public static void OpenWindow() => GetWindow<GeometryGraphWindow>("Geometry Nodes");

		public static void Open(GeometryGraph graph)
		{
			var w = GetWindow<GeometryGraphWindow>("Geometry Nodes");
			w.Load(graph);
		}

		public GeometryGraph Graph => _graph;

		private void OnEnable()
		{
			Undo.undoRedoPerformed += OnUndo;
			if (_graph != null) Load(_graph);
		}

		private void OnDisable() => Undo.undoRedoPerformed -= OnUndo;

		private void OnUndo()
		{
			if (_graph == null) return;
			_view?.Reload();
			_graph.NotifyChanged();
			Evaluate();
		}

		private void CreateGUI()
		{
			rootVisualElement.Clear();
			var toolbar = new Toolbar();
			_field = new ObjectField { objectType = typeof(GeometryGraph), value = _graph, allowSceneObjects = false };
			_field.style.minWidth = 220;
			_field.RegisterValueChangedCallback(e => Load(e.newValue as GeometryGraph));
			toolbar.Add(_field);
			toolbar.Add(new ToolbarButton(() => { if (_graph) { _graph.NotifyChanged(); Evaluate(); } }) { text = "Re-evaluate" });
			toolbar.Add(new ToolbarButton(() => { _sideOpen = !_sideOpen; _side.style.display = _sideOpen ? DisplayStyle.Flex : DisplayStyle.None; }) { text = "Parameters" });
			toolbar.Add(new ToolbarButton(() => _view?.FrameAll()) { text = "Frame all" });
			toolbar.Add(new ToolbarSpacer { flex = true });
			_status = new Label("") { style = { unityTextAlign = TextAnchor.MiddleRight, paddingRight = 6 } };
			toolbar.Add(_status);
			rootVisualElement.Add(toolbar);

			var body = new VisualElement { style = { flexGrow = 1, flexDirection = FlexDirection.Row } };
			_view = new GeometryGraphView(this) { style = { flexGrow = 1 } };
			body.Add(_view);
			_side = new IMGUIContainer(SideGUI) { style = { width = 300, borderLeftWidth = 1, borderLeftColor = new Color(0, 0, 0, 0.5f), paddingLeft = 6, paddingRight = 6 } };
			body.Add(_side);
			rootVisualElement.Add(body);
			if (_graph != null) _view.Load(_graph);
		}

		public void Load(GeometryGraph graph)
		{
			_graph = graph;
			titleContent = new GUIContent(graph ? graph.name : "Geometry Nodes");
			_field?.SetValueWithoutNotify(graph);
			if (_view == null) return;
			_view.Load(graph);
			Evaluate();
		}

		/// Records an undo step, saves, reloads what needs it and re-evaluates: every edit goes through here
		public void Changed(string what, bool structural)
		{
			if (_graph == null) return;
			EditorUtility.SetDirty(_graph);
			if (structural) _view.schedule.Execute(() => _view.Reload());
			_graph.NotifyChanged();
			Evaluate();
		}

		public void RecordUndo(string what)
		{
			if (_graph != null) Undo.RecordObject(_graph, what);
		}

		private void Evaluate()
		{
			if (_graph == null)
			{
				_status.text = "";
				return;
			}

			try
			{
				var result = _graph.Evaluate();
				var g = result.Geometry;
				_status.text = $"{g.Count(Domain.Point)} points, {g.Count(Domain.Face)} faces, {g.Count(Domain.Instance)} instances, {result.Milliseconds:0.0} ms"
					+ (result.Errors.Count > 0 ? $"  |  {result.Errors.Count} error(s)" : "");
				_view.ShowErrors(result.Errors);
			}
			catch (Exception e)
			{
				_status.text = "Failed: " + e.Message;
			}
		}

		// ---- the side panel: the graph's inputs (exposed parameters) and outputs

		private Vector2 _scroll;

		private void SideGUI()
		{
			if (_graph == null)
			{
				GUILayout.Label("No graph. Create one: Assets > Create > Geometry Nodes > Graph, then double-click it.", EditorStyles.wordWrappedLabel);
				return;
			}

			_scroll = GUILayout.BeginScrollView(_scroll);
			GUILayout.Label("Inputs (exposed parameters)", EditorStyles.boldLabel);
			ParameterList(_graph.inputs, true);
			GUILayout.Space(8);
			GUILayout.Label("Outputs", EditorStyles.boldLabel);
			ParameterList(_graph.outputs, false);
			GUILayout.Space(8);
			GUILayout.Label("Notes", EditorStyles.boldLabel);
			EditorGUI.BeginChangeCheck();
			var notes = EditorGUILayout.TextArea(_graph.notes ?? "", GUILayout.MinHeight(60));
			if (EditorGUI.EndChangeCheck())
			{
				RecordUndo("Edit notes");
				_graph.notes = notes;
				EditorUtility.SetDirty(_graph);
			}

			GUILayout.EndScrollView();
		}

		private void ParameterList(List<GraphParameter> list, bool inputs)
		{
			for (var i = 0; i < list.Count; i++)
			{
				var p = list[i];
				EditorGUILayout.BeginVertical("box");
				EditorGUILayout.BeginHorizontal();
				EditorGUI.BeginChangeCheck();
				var name = EditorGUILayout.TextField(p.name);
				var kind = (ValueKind)EditorGUILayout.EnumPopup(p.kind, GUILayout.Width(80));
				if (EditorGUI.EndChangeCheck())
				{
					RecordUndo("Edit parameter");
					RenameLinks(p.name, name, inputs);
					p.name = name;
					if (kind != p.kind)
					{
						p.kind = kind;
						p.defaultValue = new PortValue { port = name, kind = kind };
					}

					Changed("Edit parameter", true);
				}

				if (GUILayout.Button("x", GUILayout.Width(22)))
				{
					RecordUndo("Remove parameter");
					list.RemoveAt(i);
					var inputNode = _graph.FindNode(inputs ? GroupInputNode.Path : GroupOutputNode.Path);
					if (inputNode != null) _graph.links.RemoveAll(l => inputs ? l.fromNode == inputNode.id && l.fromPort == p.name : l.toNode == inputNode.id && l.toPort == p.name);
					Changed("Remove parameter", true);
					EditorGUILayout.EndHorizontal();
					EditorGUILayout.EndVertical();
					break;
				}

				EditorGUILayout.EndHorizontal();
				if (inputs && p.kind != ValueKind.Geometry)
				{
					EditorGUI.BeginChangeCheck();
					var value = ValueField("Default", p.defaultValue);
					var hasRange = p.hasRange;
					var min = p.min;
					var max = p.max;
					if (p.kind == ValueKind.Float || p.kind == ValueKind.Int)
					{
						EditorGUILayout.BeginHorizontal();
						hasRange = EditorGUILayout.ToggleLeft("Range", p.hasRange, GUILayout.Width(60));
						if (hasRange)
						{
							min = EditorGUILayout.FloatField(p.min);
							max = EditorGUILayout.FloatField(p.max);
						}

						EditorGUILayout.EndHorizontal();
					}

					if (EditorGUI.EndChangeCheck())
					{
						RecordUndo("Edit parameter default");
						p.defaultValue.Value = value;
						p.hasRange = hasRange;
						p.min = min;
						p.max = max;
						Changed("Edit parameter default", false);
					}
				}

				EditorGUILayout.EndVertical();
			}

			if (GUILayout.Button(inputs ? "Add input" : "Add output"))
			{
				RecordUndo("Add parameter");
				var n = 1;
				while (list.Exists(q => q.name == "Parameter " + n)) n++;
				if (inputs) _graph.AddInput("Parameter " + n, ValueKind.Float, 1f);
				else _graph.AddOutput("Parameter " + n, ValueKind.Float);
				Changed("Add parameter", true);
			}
		}

		private void RenameLinks(string oldName, string newName, bool inputs)
		{
			if (oldName == newName) return;
			var node = _graph.FindNode(inputs ? GroupInputNode.Path : GroupOutputNode.Path);
			if (node == null) return;
			foreach (var l in _graph.links)
			{
				if (inputs && l.fromNode == node.id && l.fromPort == oldName) l.fromPort = newName;
				if (!inputs && l.toNode == node.id && l.toPort == oldName) l.toPort = newName;
			}
		}

		/// An IMGUI field for a port value of its kind
		public static object ValueField(string label, PortValue v)
		{
			switch (v.kind)
			{
				case ValueKind.Int: return EditorGUILayout.IntField(label, (int)v.Value);
				case ValueKind.Bool: return EditorGUILayout.Toggle(label, (bool)v.Value);
				case ValueKind.Vector: return EditorGUILayout.Vector3Field(label, (Vector3)v.Value);
				case ValueKind.Color: return EditorGUILayout.ColorField(label, (Color)v.Value);
				case ValueKind.String: return EditorGUILayout.TextField(label, (string)v.Value);
				case ValueKind.Object: return EditorGUILayout.ObjectField(label, v.obj, typeof(UnityEngine.Object), true);
				case ValueKind.Geometry: return null;
				default: return EditorGUILayout.FloatField(label, (float)v.Value);
			}
		}
	}

	/// The canvas: draws the asset's nodes and links, and writes moves, new links, deletions and new nodes back
	public class GeometryGraphView : GraphView
	{
		private readonly GeometryGraphWindow _window;
		private GeometryGraph _graph;
		private readonly Dictionary<int, GeometryNodeView> _nodes = new();
		private NodeSearchProvider _search;
		private bool _loading;
		private string _lastPaste;
		private int _pasteCount;

		public GeometryGraph Graph => _graph;

		public GeometryGraphView(GeometryGraphWindow window)
		{
			_window = window;
			SetupZoom(ContentZoomer.DefaultMinScale, 2f);
			this.AddManipulator(new ContentDragger());
			this.AddManipulator(new SelectionDragger());
			this.AddManipulator(new RectangleSelector());
			var grid = new GridBackground();
			Insert(0, grid);
			grid.StretchToParentSize();
			style.backgroundColor = new Color(0.16f, 0.16f, 0.16f);
			graphViewChanged = OnChanged;
			_search = ScriptableObject.CreateInstance<NodeSearchProvider>();
			_search.View = this;
			nodeCreationRequest = ctx =>
			{
				_search.InsertEdge = null;
				SearchWindow.Open(new SearchWindowContext(ctx.screenMousePosition), _search);
			};
			serializeGraphElements = elements => GeometryGraphClipboard.Copy(_graph, elements.OfType<GeometryNodeView>().Select(n => n.Data.id));
			canPasteSerializedData = data => _graph != null && GeometryGraphClipboard.CanPaste(data);
			unserializeAndPaste = PasteNodes;
			RegisterCallback<KeyDownEvent>(e =>
			{
				if (e.keyCode != KeyCode.G || !e.ctrlKey) return;
				MakeGroupFromSelection(GUIUtility.GUIToScreenPoint(e.originalMousePosition), null);
				e.StopPropagation();
			});
		}

		public void Load(GeometryGraph graph)
		{
			_graph = graph;
			_lastPaste = null;
			_pasteCount = 0;
			Reload();
		}

		public void Reload()
		{
			_loading = true;
			graphViewChanged = null;
			DeleteElements(graphElements.ToList());
			_nodes.Clear();
			if (_graph != null)
			{
				foreach (var data in _graph.nodes)
				{
					var view = new GeometryNodeView(this, data);
					_nodes[data.id] = view;
					AddElement(view);
				}

				foreach (var link in _graph.links)
				{
					if (!_nodes.TryGetValue(link.fromNode, out var from) || !_nodes.TryGetValue(link.toNode, out var to)) continue;
					var a = from.OutputPort(link.fromPort);
					var b = to.InputPort(link.toPort);
					if (a == null || b == null) continue;
					var edge = a.ConnectTo(b);
					AddElement(edge);
					to.OnConnected(link.toPort, true);
				}
			}

			graphViewChanged = OnChanged;
			_loading = false;
		}

		private void PasteNodes(string operation, string data)
		{
			if (_graph == null || !GeometryGraphClipboard.CanPaste(data)) return;
			_pasteCount = data == _lastPaste ? _pasteCount + 1 : 1;
			_lastPaste = data;
			var added = GeometryGraphClipboard.Paste(_graph, data, new Vector2(30, 30) * _pasteCount, operation);
			Reload();
			ClearSelection();
			foreach (var id in added) if (_nodes.TryGetValue(id, out var node)) AddToSelection(node);
			_window.Changed(operation, false);
		}

		public void ShowErrors(List<NodeError> errors)
		{
			foreach (var v in _nodes.Values) v.SetError(null);
			foreach (var e in errors)
			{
				if (_nodes.TryGetValue(e.NodeId, out var v)) v.SetError(e.Message);
			}
		}

		public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
		{
			base.BuildContextualMenu(evt);
			var element = evt.target as VisualElement;
			var screenPosition = evt.mousePosition + _window.position.position;
			var clicked = element as GeometryNodeView ?? element?.GetFirstAncestorOfType<GeometryNodeView>();
			if (GroupableSelection(clicked).Count > 0)
				evt.menu.AppendAction("Make Group...", _ => MakeGroupFromSelection(screenPosition, clicked));
			if (clicked?.Data.type == NodeGroupNode.Path && clicked.Data.GetDefault("Graph")?.obj is GeometryGraph group)
			{
				if (GeometryGraphGrouping.IsLocal(_graph, group))
					evt.menu.AppendAction("Share with Project", _ =>
					{
						var path = GeometryGraphGrouping.Share(_graph, group);
						if (path != null) Debug.Log($"Shared group '{group.name}' as {path}");
					});
				evt.menu.AppendAction("Open Group", _ => GeometryGraphWindow.Open(group));
			}
			var edge = element as Edge ?? element?.GetFirstAncestorOfType<Edge>();
			if (edge?.output?.node is not GeometryNodeView from || edge.input?.node is not GeometryNodeView to) return;
			var link = _graph?.links.Find(l => l.fromNode == from.Data.id && l.fromPort == edge.output.portName
				&& l.toNode == to.Data.id && l.toPort == edge.input.portName);
			if (link == null) return;
			var graphPosition = contentViewContainer.WorldToLocal(evt.mousePosition);
			evt.menu.AppendAction("Insert Node...", _ =>
			{
				_search.InsertEdge = link;
				_search.InsertPosition = graphPosition;
				SearchWindow.Open(new SearchWindowContext(screenPosition), _search);
			});
		}

		/// The selected nodes (plus the right-clicked one) that can go into a group
		private List<int> GroupableSelection(GeometryNodeView clicked)
		{
			var ids = selection.OfType<GeometryNodeView>().Select(n => n.Data.id).ToList();
			if (clicked != null && !ids.Contains(clicked.Data.id)) ids.Add(clicked.Data.id);
			return GeometryGraphGrouping.Groupable(_graph, ids);
		}

		/// Asks for a name, then moves the selection into a new group asset and puts its node in their place
		public void MakeGroupFromSelection(Vector2 screenPosition, GeometryNodeView clicked)
		{
			var ids = GroupableSelection(clicked);
			if (ids.Count == 0) return;
			NamePromptWindow.Show("Make Group", "Name", "Group", screenPosition, name =>
			{
				var node = GeometryGraphGrouping.MakeGroupAsset(_graph, ids, name);
				if (node == null) return;
				Reload();
				ClearSelection();
				if (_nodes.TryGetValue(node.id, out var view)) AddToSelection(view);
				_window.Changed("Make group", false);
			});
		}

		/// A Node Group node for a saved group, from the menu's Custom section
		public void AddGroupNodeAt(GeometryGraph group, Vector2 screenPosition)
		{
			if (_graph == null || group == null || group == _graph) return;
			_window.RecordUndo("Add node");
			var node = _graph.AddNode(NodeGroupNode.Path, GraphPosition(screenPosition));
			node.EnsureDefault("Graph", ValueKind.Object, group);
			_window.Changed("Add node", true);
		}

		private Vector2 GraphPosition(Vector2 screenPosition)
		{
			return contentViewContainer.WorldToLocal(_window.rootVisualElement.ChangeCoordinatesTo(_window.rootVisualElement.parent, screenPosition - _window.position.position));
		}

		public void InsertNode(string type, LinkData edge, Vector2 position)
		{
			var node = GeometryGraphInsertion.Insert(_graph, edge, type, position);
			if (node == null) return;
			Reload();
			ClearSelection();
			AddToSelection(_nodes[node.id]);
			_window.Changed("Insert node", false);
		}

		public override List<Port> GetCompatiblePorts(Port start, NodeAdapter adapter)
		{
			var result = new List<Port>();
			var startKind = ((PortDef)start.userData).Kind;
			ports.ForEach(p =>
			{
				if (p == start || p.node == start.node || p.direction == start.direction) return;
				var kind = ((PortDef)p.userData).Kind;
				if (!GeometryGraphInsertion.Compatible(startKind, kind)) return;
				result.Add(p);
			});
			return result;
		}

		private GraphViewChange OnChanged(GraphViewChange change)
		{
			if (_graph == null || _loading) return change;
			var structural = false;
			if (change.elementsToRemove != null)
			{
				_window.RecordUndo("Delete");
				foreach (var e in change.elementsToRemove)
				{
					if (e is Edge edge)
					{
						var to = edge.input.node as GeometryNodeView;
						if (to != null)
						{
							_graph.links.RemoveAll(l => l.toNode == to.Data.id && l.toPort == edge.input.portName);
							to.OnConnected(edge.input.portName, false);
						}
					}
					else if (e is GeometryNodeView node)
					{
						if (node.Data.type == GroupInputNode.Path || node.Data.type == GroupOutputNode.Path) continue;
						_graph.RemoveNode(node.Data.id);
						structural = true;
					}
				}

				change.elementsToRemove.RemoveAll(e => e is GeometryNodeView n && (n.Data.type == GroupInputNode.Path || n.Data.type == GroupOutputNode.Path));
			}

			if (change.edgesToCreate != null)
			{
				_window.RecordUndo("Connect");
				foreach (var edge in change.edgesToCreate)
				{
					var from = edge.output.node as GeometryNodeView;
					var to = edge.input.node as GeometryNodeView;
					if (from == null || to == null) continue;
					_graph.Link(from.Data.id, edge.output.portName, to.Data.id, edge.input.portName);
					to.OnConnected(edge.input.portName, true);
				}
			}

			if (change.movedElements != null)
			{
				_window.RecordUndo("Move");
				foreach (var e in change.movedElements)
				{
					if (e is GeometryNodeView node) node.Data.position = node.GetPosition().position;
				}

				EditorUtility.SetDirty(_graph);
				return change;
			}

			_window.Changed("Edit graph", structural);
			return change;
		}

		public void AddNodeAt(string type, Vector2 screenPosition)
		{
			if (_graph == null) return;
			_window.RecordUndo("Add node");
			_graph.AddNode(type, GraphPosition(screenPosition));
			_window.Changed("Add node", true);
		}

		public void NodeChanged(bool structural) => _window.Changed("Edit node", structural);
		public void RecordUndo(string what) => _window.RecordUndo(what);
	}

	/// The node menu: every registered type by its path
	public class NodeSearchProvider : ScriptableObject, ISearchWindowProvider
	{
		public GeometryGraphView View;
		public LinkData InsertEdge;
		public Vector2 InsertPosition;

		public List<SearchTreeEntry> CreateSearchTree(SearchWindowContext context)
		{
			var entries = new List<SearchTreeEntry> { new SearchTreeGroupEntry(new GUIContent(InsertEdge == null ? "Add node" : "Insert compatible node")) };
			var groups = new SortedDictionary<string, List<string>>();
			foreach (var path in NodeRegistry.Types.Keys)
			{
				if (InsertEdge != null && !GeometryGraphInsertion.Ports(View.Graph, InsertEdge, path, out _, out _)) continue;
				var slash = path.IndexOf('/');
				var group = slash > 0 ? path.Substring(0, slash) : "Other";
				if (!groups.TryGetValue(group, out var list)) groups[group] = list = new List<string>();
				list.Add(path);
			}

			foreach (var kv in groups)
			{
				entries.Add(new SearchTreeGroupEntry(new GUIContent(kv.Key), 1));
				kv.Value.Sort();
				foreach (var path in kv.Value)
				{
					if (path == GroupInputNode.Path || path == GroupOutputNode.Path) continue;
					var name = path.Substring(path.IndexOf('/') + 1);
					entries.Add(new SearchTreeEntry(new GUIContent(name)) { level = 2, userData = path });
				}
			}

			// Groups (Make Group... on a selection) are the custom nodes: this graph's own, then the project's shared ones
			if (InsertEdge == null)
			{
				AddGroups(entries, "Custom", GeometryGraphGrouping.Local(View.Graph));
				AddGroups(entries, "Shared", GeometryGraphGrouping.Shared().Where(g => g != View.Graph));
			}

			return entries;
		}

		private static void AddGroups(List<SearchTreeEntry> entries, string title, IEnumerable<GeometryGraph> groups)
		{
			var list = groups.ToList();
			if (list.Count == 0) return;
			entries.Add(new SearchTreeGroupEntry(new GUIContent(title), 1));
			foreach (var g in list) entries.Add(new SearchTreeEntry(new GUIContent(g.name)) { level = 2, userData = g });
		}

		public bool OnSelectEntry(SearchTreeEntry entry, SearchWindowContext context)
		{
			if (entry.userData is GeometryGraph group)
			{
				View.AddGroupNodeAt(group, context.screenMousePosition);
				return true;
			}

			if (entry.userData is not string type) return false;
			if (InsertEdge != null) View.InsertNode(type, InsertEdge, InsertPosition);
			else View.AddNodeAt(type, context.screenMousePosition);
			InsertEdge = null;
			return true;
		}
	}
}
