using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A hero's score that keeps it where people will see it (to-do gn-hero-score: the forest's elders landed in the
	/// map's corner). The art direction's Score (age, height) is scaled down near the Area's edge (the region faces
	/// the points stand in, or with none the points' own extent: the map), far from Paths, and where another point
	/// crowds it (Room). Each term is off at zero distance. Outputs the points with a "hero score" attribute and that
	/// score as a field, for Pick Heroes' Score.
	[GeoNode("Point/Hero Score")]
	public class HeroScoreNode : GeoNode
	{
		/// What's left of the score at the edge, far from every path or with a neighbour on top of it, so a point that
		/// fails one test can still win against points that fail several
		public const float Floor = 0.1f;

		public override void Define()
		{
			InGeometry("Points");
			InFloat("Score", 1);
			InGeometry("Area");
			InFloat("Edge Distance", 60);
			InGeometry("Paths");
			InFloat("Path Distance");
			InFloat("Room");
			OutGeometry("Points");
			Out("Score", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Points");
			var cloud = g.Points;
			var result = g.Clone();
			ctx.Set("Score", MeshOps.AttributeField("hero score", ValueKind.Float));
			if (cloud == null || cloud.Count == 0)
			{
				ctx.Set("Points", result);
				return;
			}

			var n = cloud.Count;
			var score = ctx.Field("Score").Floats(new FieldContext(g, Domain.Point, n));
			var plan = new Vector2[n];
			for (var i = 0; i < n; i++)
			{
				plan[i] = new Vector2(cloud.Positions[i].x, cloud.Positions[i].z);
			}

			var edge = EdgeDistances(plan, ctx.GeometryRead("Area"));
			var edgeDistance = ctx.Float("Edge Distance");
			var paths = PathSegments(ctx.GeometryRead("Paths"));
			var pathDistance = ctx.Float("Path Distance");
			var room = ctx.Float("Room");
			var crowd = room > 0 ? NearestOther(plan, room) : null;
			var hero = new float[n];
			for (var i = 0; i < n; i++)
			{
				var s = score[i];
				if (edgeDistance > 0)
				{
					s *= Mathf.Lerp(Floor, 1, Mathf.SmoothStep(0, 1, edge[i] / edgeDistance));
				}

				if (pathDistance > 0 && paths.Count > 0)
				{
					// Seen from a path within Path Distance; fading to the floor by twice that
					var d = Mathf.Sqrt(NearestSq(plan[i], paths));
					s *= Mathf.Lerp(1, Floor, Mathf.SmoothStep(0, 1, (d - pathDistance) / pathDistance));
				}

				if (crowd != null)
				{
					s *= Mathf.Lerp(Floor, 1, Mathf.SmoothStep(0, 1, crowd[i] / room));
				}

				hero[i] = s;
			}

			result.Points.Attrs.Set("hero score", hero);
			ctx.Set("Points", result);
		}

		/// Each point's distance in plan to the edge of the Area face it stands in (0 outside them all); with no faces,
		/// to the edge of the points' bounding rectangle
		public static float[] EdgeDistances(Vector2[] plan, Geometry area)
		{
			var d = new float[plan.Length];
			var m = area.Mesh;
			if (m == null || m.FaceCount == 0)
			{
				var min = plan[0];
				var max = plan[0];
				foreach (var p in plan)
				{
					min = Vector2.Min(min, p);
					max = Vector2.Max(max, p);
				}

				for (var i = 0; i < plan.Length; i++)
				{
					var p = plan[i];
					d[i] = Mathf.Min(Mathf.Min(p.x - min.x, max.x - p.x), Mathf.Min(p.y - min.y, max.y - p.y));
				}

				return d;
			}

			var faces = new List<List<Vector2>>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				faces.Add(RegionOps.FacePolygon(m, f));
			}

			for (var i = 0; i < plan.Length; i++)
			{
				foreach (var poly in faces)
				{
					if (!RegionOps.Contains(poly, plan[i]))
					{
						continue;
					}

					var best = float.MaxValue;
					for (var k = 0; k < poly.Count; k++)
					{
						best = Mathf.Min(best, RegionOps.SegmentDistanceSq(plan[i], poly[k], poly[(k + 1) % poly.Count]));
					}

					d[i] = Mathf.Sqrt(best);
					break;
				}
			}

			return d;
		}

		private static List<(Vector2 a, Vector2 b)> PathSegments(Geometry paths)
		{
			var list = new List<(Vector2, Vector2)>();
			var c = paths.Curves;
			if (c == null)
			{
				return list;
			}

			for (var s = 0; s < c.SplineCount; s++)
			{
				var count = c.SplineSize[s];
				var segments = c.Cyclic[s] ? count : count - 1;
				for (var k = 0; k < segments; k++)
				{
					var a = c.Point(s, k);
					var b = c.Point(s, (k + 1) % count);
					list.Add((new Vector2(a.x, a.z), new Vector2(b.x, b.z)));
				}
			}

			return list;
		}

		private static float NearestSq(Vector2 p, List<(Vector2 a, Vector2 b)> segments)
		{
			var best = float.MaxValue;
			foreach (var (a, b) in segments)
			{
				best = Mathf.Min(best, RegionOps.SegmentDistanceSq(p, a, b));
			}

			return best;
		}

		/// Each point's distance to its nearest neighbour, up to radius (a grid of radius-sized cells, so thousands of
		/// trees stay quick)
		private static float[] NearestOther(Vector2[] plan, float radius)
		{
			var cells = new Dictionary<Vector2Int, List<int>>();
			Vector2Int Cell(Vector2 p) => new(Mathf.FloorToInt(p.x / radius), Mathf.FloorToInt(p.y / radius));
			for (var i = 0; i < plan.Length; i++)
			{
				var c = Cell(plan[i]);
				if (!cells.TryGetValue(c, out var list))
				{
					cells[c] = list = new List<int>();
				}

				list.Add(i);
			}

			var d = new float[plan.Length];
			for (var i = 0; i < plan.Length; i++)
			{
				var best = radius * radius;
				var c = Cell(plan[i]);
				for (var dz = -1; dz <= 1; dz++)
				{
					for (var dx = -1; dx <= 1; dx++)
				{
					if (!cells.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out var list))
					{
						continue;
					}

					foreach (var j in list)
					{
						if (j != i)
						{
							best = Mathf.Min(best, (plan[j] - plan[i]).sqrMagnitude);
						}
					}
				}
				}

				d[i] = Mathf.Sqrt(best);
			}

			return d;
		}
	}
}
