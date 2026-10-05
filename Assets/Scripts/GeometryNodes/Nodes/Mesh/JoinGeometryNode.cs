using System.Collections.Generic;

namespace GeometryNodes
{
	/// Joins geometries into one. It has as many inputs as are linked, plus one spare to link the next into (Majeric,
	/// 2026-10-04: "exactly one inputs larger than the number of geometries already connected to it"), numbered from
	/// Geometry 1 with no gaps: the window closes a gap when a link is taken out (CloseGaps). A graph built in code may
	/// link any number, gaps and all: the inputs reach the highest one linked.
	[GeoNode(Path)]
	public class JoinGeometryNode : GeoNode
	{
		public const string Path = "Geometry/Join Geometry";
		private const string Prefix = "Geometry ";

		public override void Define()
		{
			OutGeometry();
		}

		public override void Configure()
		{
			var linked = HighestLinked(Data);
			for (var i = 1; i <= linked + 1; i++)
			{
				InGeometry(Prefix + i);
			}
		}

		public override void Run(NodeContext ctx)
		{
			var parts = new List<Geometry>();
			foreach (var input in Inputs)
			{
				parts.Add(ctx.GeometryRead(input.Name));
			}
			ctx.Set("Geometry", Geometry.Join(parts));
		}

		/// The highest "Geometry n" with a link into this node (0: none, or a prototype with no graph)
		public static int HighestLinked(NodeData data)
		{
			var graph = data?.owner;
			if (graph == null)
			{
				return 0;
			}
			var highest = 0;
			foreach (var l in graph.links)
			{
				if (l.toNode == data.id && Index(l.toPort) > highest)
				{
					highest = Index(l.toPort);
				}
			}
			return highest;
		}

		/// Renumbers the links into a Join Geometry 1, 2, 3... in their order, closing any gap (true if any moved)
		public static bool CloseGaps(GeometryGraph graph, NodeData data)
		{
			if (graph == null || data == null)
			{
				return false;
			}
			var into = graph.links.FindAll(l => l.toNode == data.id && Index(l.toPort) > 0);
			into.Sort((a, b) => Index(a.toPort).CompareTo(Index(b.toPort)));
			var moved = false;
			for (var i = 0; i < into.Count; i++)
			{
				var name = Prefix + (i + 1);
				if (into[i].toPort == name)
				{
					continue;
				}
				into[i].toPort = name;
				moved = true;
			}

			return moved;
		}

		private static int Index(string port) => port != null && port.StartsWith(Prefix) && int.TryParse(port.Substring(Prefix.Length), out var n) ? n : 0;
	}
}
