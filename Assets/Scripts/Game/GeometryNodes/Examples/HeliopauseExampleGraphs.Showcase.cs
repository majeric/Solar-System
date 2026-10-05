using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// One building on a showcase plot: a For Each Region body (inputs Region, Seed, Paths), the plot it wants
		/// (width along its path x depth) and the seed it's shown with
		public readonly struct ShowcasePlot
		{
			public readonly string Name;
			public readonly GeometryGraph Graph;
			public readonly Vector2 Size;
			public readonly int Seed;

			public ShowcasePlot(string name, GeometryGraph graph, Vector2 size, int seed = 1)
			{
				Name = name;
				Graph = graph;
				Size = size;
				Seed = seed;
			}
		}

		/// The depth of the strip in front of each row of plots: a path down its middle (m)
		public const float ShowcasePathStrip = 3;

		/// Saved building graphs shown on their own plots, row by row across an example's 50 m plot: each row a
		/// path (a Way 2 m wide) with the plots behind it, every building run by its own For Each Region with the
		/// path as its Paths, so it faces it as it would in a town. The graphs are the saved assets, not copies: the
		/// examples show what the landscape builds. Throws if the rows don't fit 50 m square. Output Plots for tests.
		public static void BuildingShowcase(GraphBuilder b, params ShowcasePlot[][] rows)
		{
			const float half = 25;
			float depth = 0f;
			foreach (ShowcasePlot[] row in rows)
			{
				float rowDepth = 0f;
				float width = -1f;
				foreach (ShowcasePlot p in row)
				{
					rowDepth = Mathf.Max(rowDepth, p.Size.y);
					width += p.Size.x + 1;
				}

				if (width > 2 * half)
				{
					throw new System.ArgumentException($"A showcase row {width} m wide doesn't fit the plot");
				}
				depth += ShowcasePathStrip + rowDepth;
			}

			if (depth > 2 * half)
			{
				throw new System.ArgumentException($"Showcase rows {depth} m deep don't fit the plot");
			}

			List<(GraphBuilder.NodeRef node, string port)> parts = new List<(GraphBuilder.NodeRef node, string port)>();
			List<(GraphBuilder.NodeRef node, string port)> plots = new List<(GraphBuilder.NodeRef node, string port)>();
			float z = -depth / 2;
			for (int r = 0; r < rows.Length; r++)
			{
				ShowcasePlot[] row = rows[r];
				float rowDepth = 0f;
				float width = -1f;
				foreach (ShowcasePlot p in row)
				{
					rowDepth = Mathf.Max(rowDepth, p.Size.y);
					width += p.Size.x + 1;
				}

				// The row's path, along its front, a little longer than the row
				float pathZ = z + ShowcasePathStrip / 2;
				GraphBuilder.NodeRef path = b.Node("Curve/Curve From Points").Set("Points", Invariant($"{-width / 2 - 2},0,{pathZ}; {width / 2 + 2},0,{pathZ}")).Label($"Row {r + 1}'s path");
				parts.Add((b.Node("Town/Way").Set("Width", 2f).From(path, "Curve", "Curve"), "Mesh"));

				// Its plots side by side, centred, their fronts on the strip's back edge
				float x = -width / 2;
				foreach (ShowcasePlot p in row)
				{
					Vector3 centre = new Vector3(x + p.Size.x / 2, 0, z + ShowcasePathStrip + p.Size.y / 2);
					x += p.Size.x + 1;
					GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", p.Size.x).Set("Size Y", p.Size.y).Set("Vertices X", 2).Set("Vertices Y", 2);
					GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").Set("Translation", centre).From(grid, "Mesh", "Geometry");
					GraphBuilder.NodeRef plot = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Face").Set("Name", "region").Set("Value", p.Seed)
						.From(placed, "Geometry", "Geometry").Label($"{p.Name}'s plot (its seed)");
					plots.Add((plot, "Geometry"));
					if (p.Graph == null)
					{
						continue;
					}
					parts.Add((b.Node("Group/For Each Region").Set("Graph", p.Graph).From(plot, "Geometry", "Regions").From(path, "Curve", "Paths").Label(p.Name), "Geometry"));
				}

				z += ShowcasePathStrip + rowDepth;
			}

			b.Output(JoinAll(b, parts));
			b.Graph.AddOutput("Plots", ValueKind.Geometry);
			b.Link(JoinAll(b, plots), "Geometry", b.OutputNode, "Plots");
		}

		/// Joins any number of outputs, eight to a Join Geometry (a ninth input would connect nothing)
		public static GraphBuilder.NodeRef JoinAll(GraphBuilder b, IList<(GraphBuilder.NodeRef node, string port)> parts)
		{
			List<(GraphBuilder.NodeRef node, string port)> level = new List<(GraphBuilder.NodeRef node, string port)>(parts);
			do
			{
				List<(GraphBuilder.NodeRef node, string port)> next = new List<(GraphBuilder.NodeRef node, string port)>();
				for (int i = 0; i < level.Count; i += 8)
				{
					GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
					for (int k = 0; k < 8 && i + k < level.Count; k++)
					{
						join.From(level[i + k].node, level[i + k].port, "Geometry " + (k + 1));
					}
					next.Add((join, "Geometry"));
				}

				level = next;
			}
			while (level.Count > 1);

			return level[0].node;
		}

		private static string Invariant(System.FormattableString s) => s.ToString(System.Globalization.CultureInfo.InvariantCulture);
	}
}
