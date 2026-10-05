using System.Collections.Generic;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GeometryNodes.Editor
{
	/// One node on the canvas: ports from the node type, inline fields for unconnected inputs, settings below
	public class GeometryNodeView : Node
	{
		public readonly NodeData Data;
		private readonly GeometryGraphView _view;
		private readonly Dictionary<string, Port> _inputs = new();
		private readonly Dictionary<string, Port> _outputs = new();
		private readonly Dictionary<string, VisualElement> _fields = new();
		private readonly GeoNode _node;
		private readonly Label _error;
		private Toggle _debug;

		private static readonly Dictionary<ValueKind, Color> PortColours = new()
		{
			{ ValueKind.Geometry, new Color(0.35f, 0.85f, 0.45f) },
			{ ValueKind.Float, new Color(0.63f, 0.63f, 0.63f) },
			{ ValueKind.Int, new Color(0.30f, 0.60f, 0.35f) },
			{ ValueKind.Bool, new Color(0.80f, 0.55f, 0.75f) },
			{ ValueKind.Vector, new Color(0.40f, 0.40f, 0.85f) },
			{ ValueKind.Color, new Color(0.85f, 0.75f, 0.30f) },
			{ ValueKind.String, new Color(0.35f, 0.75f, 0.85f) },
			{ ValueKind.Object, new Color(0.90f, 0.50f, 0.25f) },
		};

		public GeometryNodeView(GeometryGraphView view, NodeData data)
		{
			_view = view;
			Data = data;
			if (!GeometryGraphClipboard.CanCopy(data))
			{
				capabilities &= ~(Capabilities.Copiable | Capabilities.Deletable);
			}
			_node = NodeRegistry.Create(data);
			if (_node is GroupInputNode gi) { gi.Graph = view.Graph; gi.Configure(); }
			if (_node is GroupOutputNode go) { go.Graph = view.Graph; go.Configure(); }
			var shortName = data.type.Contains("/") ? data.type.Substring(data.type.IndexOf('/') + 1) : data.type;
			// A group node is named after its graph, the custom node it stands for
			if (_node is NodeGroupNode && data.GetDefault("Graph")?.obj is GeometryGraph group)
			{
				shortName = group.name;
			}
			title = string.IsNullOrEmpty(data.label) ? shortName : data.label;
			tooltip = data.type;
			SetPosition(new Rect(data.position, Vector2.zero));
			if (_node == null)
			{
				titleContainer.style.backgroundColor = new Color(0.6f, 0.15f, 0.15f);
				title = "Unknown: " + data.type;
				return;
			}

			titleContainer.style.backgroundColor = TitleColour(data.type);
			// The debug view's tick, small in the title's corner
			_debug = new Toggle { value = data.debugView, tooltip = "Debug view: draw what this node makes in the Scene view (regions, points, curves, values), for renderers showing this graph" };
			_debug.style.marginLeft = _debug.style.marginRight = 2;
			_debug.style.alignSelf = Align.Center;
			_debug.style.scale = new Scale(new Vector3(0.8f, 0.8f, 1));
			_debug.RegisterValueChangedCallback(e => SetDebugView(e.newValue));
			titleButtonContainer.Insert(0, _debug);
			if (_node is RerouteNode)
			{
				// A Reroute is just a dot on the wire: no title, settings or port names
				titleContainer.style.display = DisplayStyle.None;
				foreach (var p in _node.Inputs)
				{
					AddInput(p);
				}
				foreach (var p in _node.Outputs)
				{
					AddOutput(p);
				}
				foreach (var port in new[] { _inputs["Input"], _outputs["Output"] })
				{
					var name = port.Q<Label>();
					if (name != null)
					{
						name.style.display = DisplayStyle.None;
					}
				}

				RefreshPorts();
				return;
			}

			foreach (var s in _node.Settings)
			{
				extensionContainer.Add(SettingField(s));
			}
			foreach (var p in _node.Inputs)
			{
				AddInput(p);
			}
			foreach (var p in _node.Outputs)
			{
				AddOutput(p);
			}
			_error = new Label { style = { color = new Color(1f, 0.4f, 0.4f), whiteSpace = WhiteSpace.Normal, maxWidth = 240, display = DisplayStyle.None } };
			extensionContainer.Add(_error);
			RefreshExpandedState();
			RefreshPorts();
		}

		private static Color TitleColour(string type)
		{
			var group = type.Contains("/") ? type.Substring(0, type.IndexOf('/')) : "";
			switch (group)
			{
				case "Mesh": return new Color(0.0f, 0.35f, 0.55f);
				case "Curve": return new Color(0.0f, 0.45f, 0.45f);
				case "Point": return new Color(0.2f, 0.4f, 0.2f);
				case "Geometry": return new Color(0.1f, 0.45f, 0.3f);
				case "Input": return new Color(0.5f, 0.2f, 0.2f);
				case "Utility": return new Color(0.25f, 0.25f, 0.45f);
				case "Attribute": return new Color(0.45f, 0.3f, 0.1f);
				case "Group": return new Color(0.35f, 0.35f, 0.35f);
				default: return new Color(0.3f, 0.3f, 0.3f);
			}
		}

		public Port InputPort(string name) => _inputs.TryGetValue(name, out var p) ? p : null;
		public Port OutputPort(string name) => _outputs.TryGetValue(name, out var p) ? p : null;

		public void OnConnected(string port, bool connected)
		{
			if (_fields.TryGetValue(port, out var f))
			{
				f.style.display = connected ? DisplayStyle.None : DisplayStyle.Flex;
			}
		}

		public void SetError(string message)
		{
			if (_error == null)
			{
				return;
			}
			_error.text = message ?? "";
			_error.style.display = message == null ? DisplayStyle.None : DisplayStyle.Flex;
			mainContainer.style.borderTopColor = mainContainer.style.borderBottomColor = mainContainer.style.borderLeftColor = mainContainer.style.borderRightColor =
				message == null ? Color.clear : new Color(1f, 0.3f, 0.3f);
			mainContainer.style.borderTopWidth = mainContainer.style.borderBottomWidth = mainContainer.style.borderLeftWidth = mainContainer.style.borderRightWidth = message == null ? 0 : 2;
		}

		private void AddInput(PortDef def)
		{
			var port = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Single, typeof(float));
			port.portName = def.Name;
			port.userData = def;
			port.portColor = PortColours[def.Kind];
			_inputs[def.Name] = port;
			if (def.Editable)
			{
				var field = InlineField(def);
				if (field != null)
				{
					field.style.marginLeft = 4;
					port.contentContainer.Add(field);
					_fields[def.Name] = field;
				}
			}

			inputContainer.Add(port);
		}

		private void AddOutput(PortDef def)
		{
			var port = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Multi, typeof(float));
			port.portName = def.Name;
			port.userData = def;
			port.portColor = PortColours[def.Kind];
			_outputs[def.Name] = port;
			outputContainer.Add(port);
		}

		/// The editor for an unconnected input's default, written straight into the node's data
		private VisualElement InlineField(PortDef def)
		{
			var value = Data.EnsureDefault(def.Name, def.Kind, def.Default);
			switch (def.Kind)
			{
				case ValueKind.Float:
				{
					var f = new FloatField { value = (float)value.Value, style = { width = 60 } };
					f.RegisterValueChangedCallback(e => Store(value, e.newValue));
					return f;
				}
				case ValueKind.Int:
				{
					var f = new IntegerField { value = (int)value.Value, style = { width = 50 } };
					f.RegisterValueChangedCallback(e => Store(value, e.newValue));
					return f;
				}
				case ValueKind.Bool:
				{
					var f = new Toggle { value = (bool)value.Value };
					f.RegisterValueChangedCallback(e => Store(value, e.newValue));
					return f;
				}
				case ValueKind.Vector:
				{
					var f = new Vector3Field { value = (Vector3)value.Value, style = { width = 170 } };
					f.RegisterValueChangedCallback(e => Store(value, e.newValue));
					return f;
				}
				case ValueKind.Color:
				{
					var f = new ColorField { value = (Color)value.Value, style = { width = 60 } };
					f.RegisterValueChangedCallback(e => Store(value, e.newValue));
					return f;
				}
				case ValueKind.String:
				{
					var f = new TextField { value = (string)value.Value, style = { width = 100 } };
					f.RegisterValueChangedCallback(e => Store(value, e.newValue));
					return f;
				}
				case ValueKind.Object:
				{
					var f = new ObjectField { objectType = typeof(Object), value = value.obj, allowSceneObjects = true, style = { width = 150 } };
					f.RegisterValueChangedCallback(e =>
					{
						_view.RecordUndo("Edit node");
						value.obj = e.newValue;
						// A group node's ports follow its graph
						_view.NodeChanged(def.Name == "Graph");
					});
					return f;
				}
			}

			return null;
		}

		private void Store(PortValue value, object v)
		{
			_view.RecordUndo("Edit node");
			value.Value = v;
			_view.NodeChanged(false);
		}

		private VisualElement SettingField(SettingDef s)
		{
			var current = Data.GetSetting(s.Name, s.Default);
			if (s.IsToggle)
			{
				var t = new Toggle(s.Name) { value = current == "true" };
				t.RegisterValueChangedCallback(e =>
				{
					_view.RecordUndo("Edit setting");
					Data.SetSetting(s.Name, e.newValue ? "true" : "false");
					_view.NodeChanged(false);
				});
				return t;
			}

			if (s.IsText)
			{
				var t = new TextField(s.Name) { value = current };
				t.RegisterValueChangedCallback(e =>
				{
					_view.RecordUndo("Edit setting");
					Data.SetSetting(s.Name, e.newValue);
					_view.NodeChanged(false);
				});
				return t;
			}

			var options = new List<string>(s.Options);
			if (!options.Contains(current))
			{
				current = s.Default;
			}
			var popup = new PopupField<string>(s.Name, options, current);
			popup.RegisterValueChangedCallback(e =>
			{
				_view.RecordUndo("Edit setting");
				Data.SetSetting(s.Name, e.newValue);
				// Type and domain settings can change the ports
				_view.NodeChanged(s.Name == "Type");
			});
			return popup;
		}

		/// Turns the node's debug view on or off: re-evaluated, so the renderers keep (or drop) what it makes
		private void SetDebugView(bool on)
		{
			if (Data.debugView == on)
			{
				return;
			}
			_view.RecordUndo(on ? "Debug view on" : "Debug view off");
			Data.debugView = on;
			_debug?.SetValueWithoutNotify(on);
			_view.NodeChanged(false);
		}

		public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
		{
			if (_node != null && !(_node is RerouteNode))
			{
				evt.menu.AppendAction("Debug view", _ => SetDebugView(!Data.debugView), _ => Data.debugView ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
			}
			evt.menu.AppendAction("Rename", _ =>
			{
				var field = new TextField { value = title };
				field.style.position = Position.Absolute;
				field.style.width = 160;
				field.RegisterCallback<FocusOutEvent>(_ =>
				{
					_view.RecordUndo("Rename node");
					Data.label = field.value;
					title = string.IsNullOrEmpty(Data.label) ? Data.type : Data.label;
					field.RemoveFromHierarchy();
					_view.NodeChanged(false);
				});
				titleContainer.Add(field);
				field.Focus();
			});
			base.BuildContextualMenu(evt);
		}
	}
}
