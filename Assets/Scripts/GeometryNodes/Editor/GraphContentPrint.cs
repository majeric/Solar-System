using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// A graph's content as text, for telling whether a code-built graph differs from the one saved (CreateGraphAt).
	/// Node positions are left out (the layout is redone on writing); the graphs held inside it (in memory, or saved
	/// inside the asset at ownPath) are compared by their own content, anything else by its asset id.
	public static class GraphContentPrint
	{
		public static string Of(GeometryGraph graph, string ownPath)
		{
			var text = new StringBuilder();
			Write(text, graph, ownPath, new HashSet<GeometryGraph>());
			return text.ToString();
		}

		private static void Write(StringBuilder t, GeometryGraph g, string ownPath, HashSet<GeometryGraph> seen)
		{
			if (!seen.Add(g))
			{
				t.Append("<loop>");
				return;
			}

			t.Append("next ").Append(g.nextId).Append('\n').Append(g.notes).Append('\n');
			foreach (var n in g.nodes)
			{
				t.Append("node ").Append(n.id).Append(' ').Append(n.type).Append(" '").Append(n.label).Append('\'');
				foreach (var s in n.settings)
				{
					t.Append(' ').Append(s.name).Append('=').Append(s.value);
				}
				foreach (var d in n.defaults)
				{
					Value(t.Append(" | "), d, ownPath, seen);
				}
				t.Append('\n');
			}

			foreach (var l in g.links)
			{
				t.Append("link ").Append(l.fromNode).Append('.').Append(l.fromPort).Append('>').Append(l.toNode).Append('.').Append(l.toPort).Append('\n');
			}
			foreach (var list in new[] { g.inputs, g.outputs })
			{
				foreach (var p in list)
				{
					t.Append("param ").Append(p.name).Append(' ').Append(p.kind).Append(' ').Append(F(p.min)).Append(' ').Append(F(p.max)).Append(' ').Append(p.hasRange)
						.Append(' ').Append(p.live).Append(' ').Append(p.tooltip).Append(" interface ");
					Object(t, p.bodyInterface, ownPath, seen);
					Value(t.Append(' '), p.defaultValue, ownPath, seen);
					t.Append('\n');
				}

				t.Append("--\n");
			}
		}

		private static void Value(StringBuilder t, PortValue v, string ownPath, HashSet<GeometryGraph> seen)
		{
			if (v == null)
			{
				t.Append('-');
				return;
			}

			t.Append(v.port).Append(':').Append(v.kind).Append(' ').Append(F(v.x)).Append(',').Append(F(v.y)).Append(',').Append(F(v.z)).Append(',').Append(F(v.w))
				.Append(" \"").Append(v.s).Append("\" ");
			Object(t, v.obj, ownPath, seen);
		}

		private static void Object(StringBuilder t, Object o, string ownPath, HashSet<GeometryGraph> seen)
		{
			if (o == null)
			{
				t.Append("null");
				return;
			}

			// A graph held inside this one: by its content
			if (o is GeometryGraph inner && (!EditorUtility.IsPersistent(inner) || ownPath != null && AssetDatabase.GetAssetPath(inner) == ownPath && !AssetDatabase.IsMainAsset(inner)))
			{
				t.Append('{');
				Write(t, inner, ownPath, seen);
				t.Append('}');
				return;
			}

			if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out var guid, out long local))
			{
				t.Append(guid).Append(':').Append(local);
				return;
			}

			// Made in memory and not a graph: nothing to compare it by, so it always counts as changed
			t.Append("memory ").Append(o.GetInstanceID());
		}

		private static string F(float f) => f.ToString("R", CultureInfo.InvariantCulture);
	}
}
