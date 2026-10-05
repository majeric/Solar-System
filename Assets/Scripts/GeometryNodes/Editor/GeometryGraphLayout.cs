using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Lays a graph's nodes out cleanly (Majeric, 2026-10-01), the layered way: each node goes in a column by its
	/// longest path to the output, so every link runs left to right; sweeps back and forth reorder each column to cut
	/// crossings (a node moves towards the middle of the nodes it links to); then each node sits as near its
	/// neighbours' height as it can without overlapping the one above. Sizes come from the window when it's open,
	/// else are worked out from the node's ports. A selection is laid out on its own, where it stood.
	public static class GeometryGraphLayout
	{
		public const float ColumnGap = 80;
		public const float RowGap = 24;

		/// Lays out nodes (all of them when ids is null); sizes by node id where known
		public static void Layout(GeometryGraph graph, ICollection<int> ids = null, IDictionary<int, Vector2> sizes = null)
		{
			var nodes = graph.nodes.Where(n => ids == null || ids.Contains(n.id)).ToList();
			if (nodes.Count == 0)
			{
				return;
			}
			var inSet = new HashSet<int>(nodes.Select(n => n.id));
			var anchor = ids == null ? Vector2.zero : new Vector2(nodes.Min(n => n.position.x), nodes.Min(n => n.position.y));
			var links = graph.links.Where(l => inSet.Contains(l.fromNode) && inSet.Contains(l.toNode) && l.fromNode != l.toNode).ToList();
			var consumers = nodes.ToDictionary(n => n.id, _ => new List<int>());
			var sources = nodes.ToDictionary(n => n.id, _ => new List<int>());
			foreach (var l in links)
			{
				consumers[l.fromNode].Add(l.toNode);
				sources[l.toNode].Add(l.fromNode);
			}

			Vector2 Size(NodeData n) => sizes != null && sizes.TryGetValue(n.id, out var s) && s.x > 1 ? s : Estimate(graph, n);

			// Columns: the longest path to a node nothing in the set reads from (the output, or a loose end)
			var layer = new Dictionary<int, int>();
			int Layer(int id, int guard)
			{
				if (layer.TryGetValue(id, out var known))
				{
					return known;
				}
				layer[id] = 0;
				var best = 0;
				if (guard < 1000)
				{
					foreach (var c in consumers[id])
					{
						best = Mathf.Max(best, Layer(c, guard + 1) + 1);
					}
				}
				return layer[id] = best;
			}

			foreach (var n in nodes)
			{
				Layer(n.id, 0);
			}
			// The Group Input on the far left, the Group Output on the far right
			var deepest = layer.Values.Max();
			foreach (var n in nodes)
			{
				if (n.type == GroupInputNode.Path)
				{
					layer[n.id] = Mathf.Max(deepest, layer[n.id]);
				}
				if (n.type == GroupOutputNode.Path)
				{
					layer[n.id] = 0;
				}
			}

			var columns = new List<List<int>>();
			foreach (var n in nodes.OrderBy(n => n.position.y))
			{
				while (columns.Count <= layer[n.id])
				{
					columns.Add(new List<int>());
				}
				columns[layer[n.id]].Add(n.id);
			}

			// Order within columns: sweeps towards the middle of each node's neighbours in the column just done
			var order = new Dictionary<int, float>();
			void Number(List<int> column)
			{
				for (var i = 0; i < column.Count; i++)
				{
					order[column[i]] = i;
				}
			}

			foreach (var column in columns)
			{
				Number(column);
			}
			for (var sweep = 0; sweep < 6; sweep++)
			{
				var leftwards = sweep % 2 == 0;
				for (var k = 1; k < columns.Count; k++)
				{
					var c = leftwards ? k : columns.Count - 1 - k;
					var column = columns[c];
					float Centre(int id)
					{
						var near = leftwards ? consumers[id] : sources[id];
						var placed = near.Where(order.ContainsKey).Select(x => order[x]).ToList();
						return placed.Count > 0 ? placed.Average() : order[id];
					}

					var keys = column.ToDictionary(id => id, Centre);
					column.Sort((a, b) => keys[a] != keys[b] ? keys[a].CompareTo(keys[b]) : order[a].CompareTo(order[b]));
					Number(column);
				}
			}

			// Positions: columns right to left from the output; each node as near its neighbours as the one above
			// allows, then the whole graph moved to sit where it was
			var widths = columns.Select(col => col.Max(id => Size(graph.Node(id)).x)).ToList();
			var x = new float[columns.Count];
			for (var c = 1; c < columns.Count; c++)
			{
				x[c] = x[c - 1] - widths[c] - ColumnGap;
			}
			var y = new Dictionary<int, float>();
			for (var c = 0; c < columns.Count; c++)
			{
				var bottom = float.MinValue;
				foreach (var id in columns[c])
				{
					var size = Size(graph.Node(id));
					var neighbours = consumers[id].Concat(sources[id]).Where(y.ContainsKey).ToList();
					var wanted = neighbours.Count > 0 ? neighbours.Average(n => y[n] + Size(graph.Node(n)).y / 2) - size.y / 2 : 0;
					var top = bottom == float.MinValue ? wanted : Mathf.Max(wanted, bottom + RowGap);
					y[id] = top;
					bottom = top + size.y;
				}
			}

			var minX = float.MaxValue;
			var minY = float.MaxValue;
			for (var c = 0; c < columns.Count; c++)
			{
				foreach (var id in columns[c])
				{
					minX = Mathf.Min(minX, x[c]);
					minY = Mathf.Min(minY, y[id]);
				}
			}

			for (var c = 0; c < columns.Count; c++)
			{
				foreach (var id in columns[c])
				{
					graph.Node(id).position = new Vector2(x[c] - minX, y[id] - minY) + anchor;
				}
			}
		}

		/// A node's size worked out from its ports and settings (the window's are used when it's open)
		public static Vector2 Estimate(GeometryGraph graph, NodeData data)
		{
			var node = NodeRegistry.Create(data);
			// The group's own ports are its graph's inputs and outputs
			if (node is GroupInputNode gi) { gi.Graph = graph; gi.Configure(); }
			if (node is GroupOutputNode go) { go.Graph = graph; go.Configure(); }
			if (node == null)
			{
				return new Vector2(200, 60);
			}
			var rows = Mathf.Max(node.Inputs.Count, node.Outputs.Count);
			var wide = node.Inputs.Any(p => p.Kind == ValueKind.Vector || p.Kind == ValueKind.Color);
			return new Vector2(wide ? 300 : 210, 34 + 22 * rows + 24 * node.Settings.Count + 8);
		}
	}
}
