using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		public static Rect Box(GeometryGraph g, NodeData n) => new(n.position, GeometryGraphLayout.Estimate(g, n));

		/// Links crossing each other, drawn as straight lines from an output's right edge to an input's left edge
		public static int Crossings(GeometryGraph g)
		{
			var segments = g.links.Select(l =>
			{
				var a = Box(g, g.Node(l.fromNode));
				var b = Box(g, g.Node(l.toNode));
				return (new Vector2(a.xMax, a.center.y), new Vector2(b.xMin, b.center.y));
			}).ToList();
			float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
			var count = 0;
			for (var i = 0; i < segments.Count; i++)
			for (var j = i + 1; j < segments.Count; j++)
			{
				var (p1, p2) = segments[i];
				var (q1, q2) = segments[j];
				if (p1 == q1 || p2 == q2 || p1 == q2 || p2 == q1) continue;
				if (Cross(p1, p2, q1) * Cross(p1, p2, q2) < 0 && Cross(q1, q2, p1) * Cross(q1, q2, p2) < 0) count++;
			}

			return count;
		}
	}
}
