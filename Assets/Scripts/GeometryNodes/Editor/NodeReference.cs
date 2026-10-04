using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Writes the node reference (docs/geometry-nodes/reference.md) from NodeRegistry, so it can't go out of date:
	/// every node type's ports, defaults and settings from its Define, and a line on what it does from the /// comment
	/// above its class (or the side table in NodeReference.Descriptions.cs). Plain .NET apart from the menu item, so
	/// tools/geonodes-reference.py runs it outside Unity too.
	public static partial class NodeReference
	{
		public const string OutputPath = "docs/geometry-nodes/reference.md";
		private const string SourceFolder = "Assets/Scripts/GeometryNodes";

		public sealed class Entry
		{
			public string Key;
			public string Group;
			public string Name;
			public string Description;
			public bool FromSource;
			public string SourceFile;
			public GeoNode Node;
			public bool PortsVary;
			public string Error;
		}

		/// Every registered node type, sorted by group then name
		public static List<Entry> Entries(string projectRoot)
		{
			var sources = ScanSources(projectRoot);
			var entries = new List<Entry>();
			foreach (var kv in NodeRegistry.Types)
			{
				var slash = kv.Key.IndexOf('/');
				var e = new Entry
				{
					Key = kv.Key,
					Group = slash > 0 ? kv.Key.Substring(0, slash) : "Other",
					Name = slash > 0 ? kv.Key.Substring(slash + 1) : kv.Key,
					PortsVary = kv.Value.GetMethod("Configure", BindingFlags.Public | BindingFlags.Instance)?.DeclaringType != typeof(GeoNode),
				};
				if (sources.TryGetValue(kv.Value.Name, out var src))
				{
					e.SourceFile = src.file;
					e.Description = src.comment;
					e.FromSource = !string.IsNullOrEmpty(src.comment);
				}
				if (!e.FromSource && Descriptions.TryGetValue(kv.Key, out var side)) e.Description = side;
				try
				{
					e.Node = NodeRegistry.Create(kv.Key);
				}
				catch (Exception ex)
				{
					e.Error = ex.GetType().Name + ": " + ex.Message;
				}
				entries.Add(e);
			}
			return entries.OrderBy(e => e.Group, StringComparer.Ordinal).ThenBy(e => e.Name, StringComparer.Ordinal).ToList();
		}

		/// The node types with no description at all, and those whose description comes from the side table
		public static List<string> Undescribed(List<Entry> entries) => entries.Where(e => string.IsNullOrEmpty(e.Description)).Select(e => e.Key).ToList();
		public static List<string> FromSideTable(List<Entry> entries) => entries.Where(e => !e.FromSource && !string.IsNullOrEmpty(e.Description)).Select(e => e.Key).ToList();

		/// Writes the reference into the project and returns its entries
		public static List<Entry> Write(string projectRoot)
		{
			var entries = Entries(projectRoot);
			var path = Path.Combine(projectRoot, OutputPath);
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllText(path, Markdown(entries), new UTF8Encoding(false));
			return entries;
		}

		/// The node type keys a written reference lists (its "Key:" lines)
		public static HashSet<string> ListedKeys(string markdown)
		{
			var keys = new HashSet<string>();
			foreach (Match m in Regex.Matches(markdown, @"^Key: `([^`]+)`", RegexOptions.Multiline)) keys.Add(m.Groups[1].Value);
			return keys;
		}

		public static string Markdown(List<Entry> entries)
		{
			var groups = entries.GroupBy(e => e.Group).ToList();
			var s = new StringBuilder();
			s.Append("# Geometry Nodes: node reference\n\n");
			s.Append("Every node type in Heliopause's Geometry Nodes: what it does, its input and output ports (with their kinds and defaults) ");
			s.Append("and its settings, the dropdowns and toggles under a node's title. New to the system? Start with the [guide](README.md).\n\n");
			s.Append($"{entries.Count} node types in {groups.Count} groups. **Generated from the code; don't edit by hand.** Regenerate with ");
			s.Append("Tools > Geometry Nodes > Write Node Reference in the editor, or `python tools/geonodes-reference.py` from the shell ");
			s.Append("(no editor needed). The descriptions are the `///` comments above the node classes.\n\n");
			s.Append("The key (the menu path) is what `GraphBuilder.Node(\"Mesh/Cube\")` takes and what a graph asset saves. ");
			s.Append("Every input except geometry is a **field**: a constant, or a value per element when linked to a field node such as Position. ");
			s.Append("Port names are case-sensitive: GraphBuilder refuses one a node doesn't have and lists those it has.\n\n");
			s.Append("## Groups\n\n");
			foreach (var g in groups) s.Append($"- [{g.Key}](#{Anchor(g.Key)}): {string.Join(", ", g.Select(e => e.Name))}\n");
			foreach (var g in groups)
			{
				s.Append($"\n## {g.Key}\n");
				foreach (var e in g) AppendEntry(s, e);
			}
			return s.ToString();
		}

		private static void AppendEntry(StringBuilder s, Entry e)
		{
			s.Append($"\n### {e.Name}\n\n");
			s.Append($"Key: `{e.Key}`");
			if (e.SourceFile != null) s.Append($" · Source: [{Path.GetFileName(e.SourceFile)}](../../{e.SourceFile})");
			s.Append("\n\n");
			s.Append(string.IsNullOrEmpty(e.Description) ? "*No description yet.*" : Escape(e.Description)).Append("\n");
			if (e.Node == null)
			{
				s.Append($"\n*Its ports couldn't be read ({Escape(e.Error ?? "unknown")}).*\n");
				return;
			}
			if (e.PortsVary) s.Append("\n*Some ports or kinds follow its settings or its graph; shown here as a new node has them.*\n");
			if (e.Node.Inputs.Count > 0)
			{
				s.Append("\n| Input | Kind | Default |\n|---|---|---|\n");
				foreach (var p in e.Node.Inputs) s.Append($"| {Cell(p.Name)} | {p.Kind} | {Cell(Format(p))} |\n");
			}
			if (e.Node.Outputs.Count > 0)
			{
				s.Append("\n| Output | Kind |\n|---|---|\n");
				foreach (var p in e.Node.Outputs) s.Append($"| {Cell(p.Name)} | {p.Kind} |\n");
			}
			if (e.Node.Settings.Count > 0)
			{
				s.Append("\n| Setting | Options | Default |\n|---|---|---|\n");
				foreach (var st in e.Node.Settings)
				{
					var options = st.IsToggle ? "on or off" : st.IsText ? "text" : string.Join(", ", st.Options ?? Array.Empty<string>());
					var def = st.IsToggle ? (st.Default == "true" ? "on" : "off") : st.IsText ? Code(st.Default) : st.Default;
					s.Append($"| {Cell(st.Name)} | {Cell(options)} | {Cell(def)} |\n");
				}
			}
		}

		/// An input's default as it shows on a new node
		private static string Format(PortDef p)
		{
			switch (p.Kind)
			{
				case ValueKind.Geometry: return "";
				case ValueKind.Object: return p.Default is UnityEngine.Object o && !ReferenceEquals(o, null) ? o.name : "none";
				case ValueKind.String: return Code(p.Default as string ?? "");
			}
			return p.Default switch
			{
				float f => Number(f),
				int i => i.ToString(CultureInfo.InvariantCulture),
				bool b => b ? "true" : "false",
				Vector3 v => $"({Number(v.x)}, {Number(v.y)}, {Number(v.z)})",
				Color c => c.a == 1 ? $"({Number(c.r)}, {Number(c.g)}, {Number(c.b)})" : $"({Number(c.r)}, {Number(c.g)}, {Number(c.b)}, {Number(c.a)})",
				null => "",
				_ => Convert.ToString(p.Default, CultureInfo.InvariantCulture),
			};
		}

		private static string Number(float f) => f.ToString("0.####", CultureInfo.InvariantCulture);
		private static string Code(string text) => string.IsNullOrEmpty(text) ? "empty" : "`" + text.Replace("`", "'") + "`";
		private static string Cell(string text) => (text ?? "").Replace("|", "\\|").Replace("\n", " ");
		private static string Escape(string text) => text.Replace("<", "&lt;");
		private static string Anchor(string heading) => Regex.Replace(heading.ToLowerInvariant().Replace(' ', '-'), "[^a-z0-9-]", "");

		/// Each class under the GeometryNodes folder: the file it's in (relative to the project) and the /// comment
		/// above it (attribute lines skipped), joined into one paragraph
		private static Dictionary<string, (string file, string comment)> ScanSources(string projectRoot)
		{
			var found = new Dictionary<string, (string, string)>();
			var folder = Path.Combine(projectRoot, SourceFolder);
			if (!Directory.Exists(folder)) return found;
			var classLine = new Regex(@"^\s*(?:public|internal)\s+(?:sealed\s+|abstract\s+|partial\s+)*class\s+(\w+)");
			foreach (var file in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
			{
				var lines = File.ReadAllLines(file);
				for (var i = 0; i < lines.Length; i++)
				{
					var m = classLine.Match(lines[i]);
					if (!m.Success || found.ContainsKey(m.Groups[1].Value)) continue;
					var j = i - 1;
					while (j >= 0 && lines[j].TrimStart().StartsWith("[")) j--;
					var comment = new List<string>();
					for (; j >= 0 && lines[j].TrimStart().StartsWith("///"); j--) comment.Insert(0, lines[j].Trim().Substring(3).Trim());
					var relative = file.Substring(projectRoot.Length).TrimStart('/', '\\').Replace('\\', '/');
					found[m.Groups[1].Value] = (relative, string.Join(" ", comment).Trim());
				}
			}
			return found;
		}

#if UNITY_EDITOR
		[UnityEditor.MenuItem("Tools/Geometry Nodes/Write Node Reference")]
		public static void WriteFromMenu()
		{
			var entries = Write(Path.GetDirectoryName(Application.dataPath));
			var undescribed = Undescribed(entries);
			Debug.Log($"Geometry Nodes: wrote {OutputPath} ({entries.Count} node types)" +
				(undescribed.Count > 0 ? $"; no description yet: {string.Join(", ", undescribed)}" : ""));
		}
#endif
	}
}
