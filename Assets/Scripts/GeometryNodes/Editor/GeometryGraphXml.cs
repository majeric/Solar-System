using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// The geometry graph interchange file, shared with Ada3D: XML that both read and write, so neither reads the
	/// other's own format. Ada3D documents it in Ada3D/GEOMETRY_NODES_UNITY_COMPAT.md, "The shared file"; Ada3D's
	/// GeometryGraphXml.cs is its other half.
	///
	/// The root names the frame its numbers are in, frame="unity", and states its axes - handedness="left" up="+Y"
	/// forward="+Z" - which are what is enforced: the two must agree. Other platforms can write their own; this
	/// reads only Unity's (and a file from before, with frame="unity" alone). Ada3D
	/// keeps an imported graph in Unity's numbers and mirrors only what it makes. The rest is in this project's
	/// terms: settings as their
	/// strings, Join Geometry's numbered inputs. One element per graph, its embedded sub-graphs nested inside it;
	/// object references are Unity's own {fileID, guid, type}, and the root's guid says which references point at
	/// the file's own sub-graphs.
	///
	/// Assets > Geometry Nodes > Export as XML… writes the selected graph; Import XML… makes a new graph asset from a
	/// file, in the selected folder.
	public static class GeometryGraphXml
	{
		public const int Format = 1;
		private const string Root = "GeometryGraph";
		private const string NoObject = "{fileID: 0}";

		[MenuItem("Assets/Geometry Nodes/Export as XML…", true)]
		private static bool CanExport() => Selection.activeObject is GeometryGraph;

		[MenuItem("Assets/Geometry Nodes/Export as XML…")]
		private static void ExportSelected()
		{
			if (Selection.activeObject is not GeometryGraph graph)
			{
				return;
			}

			var path = EditorUtility.SaveFilePanel("Export geometry graph as XML", "", graph.name + ".xml", "xml");
			if (!string.IsNullOrEmpty(path))
			{
				File.WriteAllText(path, Write(graph));
			}
		}

		[MenuItem("Assets/Geometry Nodes/Import XML…")]
		private static void ImportFile()
		{
			var path = EditorUtility.OpenFilePanel("Import geometry graph XML", "", "xml");
			if (string.IsNullOrEmpty(path))
			{
				return;
			}

			var folder = AssetDatabase.GetAssetPath(Selection.activeObject);
			if (string.IsNullOrEmpty(folder))
			{
				folder = "Assets";
			}
			else if (!AssetDatabase.IsValidFolder(folder))
			{
				folder = Path.GetDirectoryName(folder)?.Replace('\\', '/') ?? "Assets";
			}

			var target = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Path.GetFileNameWithoutExtension(path) + ".asset");
			var graph = Import(File.ReadAllText(path), target);
			Selection.activeObject = graph;
			EditorGUIUtility.PingObject(graph);
		}

		// ---- Writing -------------------------------------------------------------------------------------

		/// The graph, and every other graph embedded in its asset, as interchange XML
		public static string Write(GeometryGraph graph)
		{
			AssetDatabase.TryGetGUIDAndLocalFileIdentifier(graph, out string guid, out long _);
			var root = Element(graph);
			root.SetAttributeValue("format", Format);
			root.SetAttributeValue("frame", "unity");
			root.SetAttributeValue("handedness", "left");
			root.SetAttributeValue("up", "+Y");
			root.SetAttributeValue("forward", "+Z");
			if (!string.IsNullOrEmpty(guid))
			{
				root.SetAttributeValue("guid", guid);
			}

			var path = AssetDatabase.GetAssetPath(graph);
			if (!string.IsNullOrEmpty(path))
			{
				foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path).OfType<GeometryGraph>().Where(g => g != graph))
				{
					root.Add(Element(sub));
				}
			}

			return new XDocument(new XDeclaration("1.0", "utf-8", null), root).ToString();
		}

		private static XElement Element(GeometryGraph graph)
		{
			AssetDatabase.TryGetGUIDAndLocalFileIdentifier(graph, out string _, out long fileId);
			var element = new XElement(Root, new XAttribute("name", graph.name), new XAttribute("fileId", fileId == 0 ? 11400000 : fileId),
				new XAttribute("nextId", graph.nextId));
			if (!string.IsNullOrEmpty(graph.notes))
			{
				element.Add(new XElement("Notes", graph.notes));
			}

			element.Add(new XElement("Field", new XAttribute("name", "formatVersion"), graph.formatVersion.ToString(CultureInfo.InvariantCulture)));
			foreach (var p in graph.inputs)
			{
				element.Add(Parameter("Input", p));
			}

			foreach (var p in graph.outputs)
			{
				element.Add(Parameter("Output", p));
			}

			foreach (var node in graph.nodes)
			{
				var n = new XElement("Node", new XAttribute("id", node.id), new XAttribute("type", node.type ?? ""), new XAttribute("x", Number(node.position.x)),
					new XAttribute("y", Number(node.position.y)));
				if (!string.IsNullOrEmpty(node.label))
				{
					n.SetAttributeValue("label", node.label);
				}

				if (node.debugView)
				{
					n.SetAttributeValue("debugView", "true");
				}

				foreach (var setting in node.settings)
				{
					n.Add(new XElement("Setting", new XAttribute("name", setting.name ?? ""), setting.value ?? ""));
				}

				foreach (var value in node.defaults)
				{
					n.Add(Value(value));
				}

				element.Add(n);
			}

			foreach (var link in graph.links)
			{
				element.Add(new XElement("Link", new XAttribute("fromNode", link.fromNode), new XAttribute("fromPort", link.fromPort ?? ""), new XAttribute("toNode", link.toNode),
					new XAttribute("toPort", link.toPort ?? "")));
			}

			return element;
		}

		private static XElement Parameter(string name, GraphParameter p)
		{
			var element = new XElement(name, new XAttribute("name", p.name ?? ""), new XAttribute("kind", p.kind), new XAttribute("min", Number(p.min)), new XAttribute("max", Number(p.max)));
			if (p.hasRange)
			{
				element.SetAttributeValue("hasRange", "true");
			}

			if (p.live)
			{
				element.SetAttributeValue("live", "true");
			}

			if (!string.IsNullOrEmpty(p.tooltip))
			{
				element.SetAttributeValue("tooltip", p.tooltip);
			}

			if (p.bodyInterface != null)
			{
				element.SetAttributeValue("bodyInterface", Reference(p.bodyInterface));
			}

			element.Add(Value(p.defaultValue ?? new PortValue()));
			return element;
		}

		/// Only the fields the kind uses, and any other that isn't its default, so nothing stored is lost
		private static XElement Value(PortValue v)
		{
			var element = new XElement("Value", new XAttribute("port", v.port ?? ""), new XAttribute("kind", v.kind));
			bool numeric = v.kind is ValueKind.Float or ValueKind.Int or ValueKind.Bool or ValueKind.Vector or ValueKind.Color;
			if (v.x != 0 || numeric)
			{
				element.SetAttributeValue("x", Number(v.x));
			}

			if (v.y != 0 || v.kind is ValueKind.Vector or ValueKind.Color)
			{
				element.SetAttributeValue("y", Number(v.y));
			}

			if (v.z != 0 || v.kind is ValueKind.Vector or ValueKind.Color)
			{
				element.SetAttributeValue("z", Number(v.z));
			}

			if (v.w != 1 || v.kind == ValueKind.Color)
			{
				element.SetAttributeValue("w", Number(v.w));
			}

			if (v.obj != null)
			{
				element.SetAttributeValue("ref", Reference(v.obj));
			}

			if (!string.IsNullOrEmpty(v.s))
			{
				element.Value = v.s;
			}

			return element;
		}

		/// Unity's own way of naming an object in a file: its local file id, its asset's guid, and whether that asset is
		/// one of Unity's own files (2) or an imported one (3)
		private static string Reference(UnityEngine.Object obj)
		{
			if (obj == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out string guid, out long fileId))
			{
				return NoObject;
			}

			return $"{{fileID: {fileId}, guid: {guid}, type: {(AssetDatabase.IsNativeAsset(obj) ? 2 : 3)}}}";
		}

		private static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

		// ---- Reading -------------------------------------------------------------------------------------

		/// Makes a graph asset at assetPath from interchange XML, with its embedded sub-graphs, and returns it
		public static GeometryGraph Import(string xml, string assetPath)
		{
			var root = XDocument.Parse(xml, LoadOptions.PreserveWhitespace).Root;
			if (root == null || root.Name.LocalName != Root)
			{
				throw new FormatException($"The file is not a geometry graph: its root is <{root?.Name.LocalName}>, not <{Root}>.");
			}

			int format = (int?)root.Attribute("format") ?? 0;
			if (format > Format)
			{
				throw new FormatException($"The graph was written in a newer format ({format}); this version reads up to {Format}.");
			}

			// The frame's name is for reading; the axes are enforced, and the two must agree.
			string frame = ((string)root.Attribute("frame"))?.Trim().ToLowerInvariant();
			bool hasAxes = root.Attribute("handedness") != null || root.Attribute("up") != null || root.Attribute("forward") != null;
			if (frame != null && frame != "unity" && (!hasAxes || frame == "ada3d"))
			{
				throw new FormatException($"The graph is in the '{frame}' frame; this version reads Unity's. Export it from Ada3D for Unity.");
			}

			// The axes the numbers are in: only Unity's own can be used as they are.
			string handedness = ((string)root.Attribute("handedness") ?? "left").Trim().ToLowerInvariant();
			string up = ((string)root.Attribute("up") ?? "+Y").Trim().ToUpperInvariant();
			string forward = ((string)root.Attribute("forward") ?? "+Z").Trim().ToUpperInvariant();
			if (handedness != "left" || up != "+Y" || forward != "+Z")
			{
				throw new FormatException($"The graph's axes are {handedness}-handed, {up} up, {forward} forward; this version reads Unity's (left-handed, +Y up, +Z forward). Export it from Ada3D for Unity.");
			}

			var main = ScriptableObject.CreateInstance<GeometryGraph>();
			main.name = Path.GetFileNameWithoutExtension(assetPath);
			AssetDatabase.CreateAsset(main, assetPath);

			// The source file's own objects, by their file id there: references to its sub-graphs land on the new ones.
			var made = new Dictionary<string, UnityEngine.Object> { [(string)root.Attribute("fileId") ?? "11400000"] = main };
			var subs = new List<(GeometryGraph Graph, XElement Element)>();
			foreach (var element in root.Elements(Root))
			{
				var sub = ScriptableObject.CreateInstance<GeometryGraph>();
				sub.name = (string)element.Attribute("name") ?? "Graph";
				AssetDatabase.AddObjectToAsset(sub, main);
				made[(string)element.Attribute("fileId") ?? ""] = sub;
				subs.Add((sub, element));
			}

			var source = (string)root.Attribute("guid") ?? "";
			Fill(main, root, made, source);
			foreach (var (sub, element) in subs)
			{
				Fill(sub, element, made, source);
			}

			EditorUtility.SetDirty(main);
			foreach (var (sub, _) in subs)
			{
				EditorUtility.SetDirty(sub);
			}

			AssetDatabase.SaveAssets();
			return main;
		}

		private static void Fill(GeometryGraph graph, XElement element, Dictionary<string, UnityEngine.Object> made, string source)
		{
			graph.nextId = (int?)element.Attribute("nextId") ?? 1;
			graph.notes = (string)element.Element("Notes") ?? "";
			graph.formatVersion = GeometryGraph.FormatVersion;
			graph.nodes = new List<NodeData>();
			graph.links = new List<LinkData>();
			graph.inputs = new List<GraphParameter>();
			graph.outputs = new List<GraphParameter>();
			foreach (var e in element.Elements())
			{
				switch (e.Name.LocalName)
				{
					case "Field" when (string)e.Attribute("name") == "formatVersion":
						if (int.TryParse(e.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int version))
						{
							graph.formatVersion = version;
						}

						break;
					case "Input":
						graph.inputs.Add(ReadParameter(e, made, source));
						break;
					case "Output":
						graph.outputs.Add(ReadParameter(e, made, source));
						break;
					case "Node":
						graph.nodes.Add(new NodeData
						{
							id = (int?)e.Attribute("id") ?? 0,
							type = (string)e.Attribute("type") ?? "",
							position = new Vector2(Float(e.Attribute("x")), Float(e.Attribute("y"))),
							label = (string)e.Attribute("label") ?? "",
							debugView = (bool?)e.Attribute("debugView") ?? false,
							settings = e.Elements("Setting").Select(s => new Setting { name = (string)s.Attribute("name") ?? "", value = s.Value }).ToList(),
							defaults = e.Elements("Value").Select(v => ReadValue(v, made, source)).ToList(),
						});
						break;
					case "Link":
						graph.links.Add(new LinkData
						{
							fromNode = (int?)e.Attribute("fromNode") ?? 0,
							fromPort = (string)e.Attribute("fromPort") ?? "",
							toNode = (int?)e.Attribute("toNode") ?? 0,
							toPort = (string)e.Attribute("toPort") ?? "",
						});
						break;
				}
			}
		}

		private static GraphParameter ReadParameter(XElement e, Dictionary<string, UnityEngine.Object> made, string source)
		{
			return new GraphParameter
			{
				name = (string)e.Attribute("name") ?? "",
				kind = Kind(e.Attribute("kind")),
				min = Float(e.Attribute("min")),
				max = e.Attribute("max") is { } max ? Float(max) : 1,
				hasRange = (bool?)e.Attribute("hasRange") ?? false,
				live = (bool?)e.Attribute("live") ?? false,
				tooltip = (string)e.Attribute("tooltip") ?? "",
				bodyInterface = Resolve((string)e.Attribute("bodyInterface"), made, source) as GeometryGraph,
				defaultValue = e.Element("Value") is { } value ? ReadValue(value, made, source) : new PortValue(),
			};
		}

		private static PortValue ReadValue(XElement e, Dictionary<string, UnityEngine.Object> made, string source)
		{
			return new PortValue
			{
				port = (string)e.Attribute("port") ?? "",
				kind = Kind(e.Attribute("kind")),
				x = Float(e.Attribute("x")),
				y = Float(e.Attribute("y")),
				z = Float(e.Attribute("z")),
				w = e.Attribute("w") is { } w ? Float(w) : 1,
				s = e.Value,
				obj = Resolve((string)e.Attribute("ref"), made, source),
			};
		}

		private static readonly Regex ReferenceText = new(@"fileID:\s*(-?\d+)(?:,\s*guid:\s*([0-9a-fA-F]+))?");

		/// A reference back to an object: one of the file's own sub-graphs, else the asset of that guid in this
		/// project, else nothing (a warning names it)
		private static UnityEngine.Object Resolve(string reference, Dictionary<string, UnityEngine.Object> made, string source)
		{
			if (string.IsNullOrEmpty(reference) || ReferenceText.Match(reference) is not { Success: true } match || match.Groups[1].Value == "0")
			{
				return null;
			}

			string fileId = match.Groups[1].Value, guid = match.Groups[2].Value;
			if ((string.IsNullOrEmpty(guid) || guid == source) && made.TryGetValue(fileId, out var own))
			{
				return own;
			}

			var path = AssetDatabase.GUIDToAssetPath(guid);
			if (string.IsNullOrEmpty(path))
			{
				Debug.LogWarning($"Geometry graph XML: no asset in this project has the guid {guid}; the reference was left empty.");
				return null;
			}

			foreach (var candidate in AssetDatabase.LoadAllAssetsAtPath(path))
			{
				if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out string _, out long local) && local.ToString(CultureInfo.InvariantCulture) == fileId)
				{
					return candidate;
				}
			}

			return AssetDatabase.LoadMainAssetAtPath(path);
		}

		private static ValueKind Kind(XAttribute attribute)
		{
			var text = (string)attribute ?? "Float";
			return Enum.TryParse(text, true, out ValueKind kind) ? kind : int.TryParse(text, out int n) ? (ValueKind)n : ValueKind.Float;
		}

		private static float Float(XAttribute attribute) =>
			attribute != null && float.TryParse(attribute.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : 0;
	}
}
