using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Lloyd relaxation: moves each point to the centroid (in plan) of its Voronoi cell, Iterations times, so
	/// scattered seeds spread out evenly and Voronoi Regions made from them come out as even, rounded cells
	/// instead of slivers and giants. The cells are clipped to the same rectangle or Boundary hull as Voronoi
	/// Regions; points keep their height and attributes. Feed the result to Region/Voronoi Regions.
	[GeoNode("Region/Lloyd Relax")]
	public class LloydRelaxNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InVector("Boundary Size", new Vector3(20, 0, 20));
			InGeometry("Boundary");
			InInt("Iterations", 3);
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Points");
			var positions = g.Mesh != null && g.Mesh.PointCount > 0 ? g.Mesh.Positions
				: g.Points != null && g.Points.Count > 0 ? g.Points.Positions
				: g.Curves?.Positions;
			if (positions == null || positions.Count < 2)
			{
				ctx.Set("Points", g);
				return;
			}

			var boundary = Boundary(ctx, out var y);
			var iterations = Mathf.Clamp(ctx.Int("Iterations"), 0, 100);
			for (var k = 0; k < iterations; k++)
			{
				ctx.CheckBudget();
				if (!Step(positions, boundary, y))
				{
					break;
				}
			}

			ctx.Set("Points", g);
		}

		/// One relaxation step: every point with a cell moves to its centroid; false when none moved
		public static bool Step(List<Vector3> positions, List<Vector2> boundary, float y)
		{
			var cells = VoronoiRegionsNode.Cells(positions, boundary, 0, y, out var seedOfFace);
			var moved = false;
			for (var f = 0; f < cells.FaceCount; f++)
			{
				var c = Centroid(RegionOps.FacePolygon(cells, f));
				var i = seedOfFace[f];
				var p = positions[i];
				if (Mathf.Abs(p.x - c.x) + Mathf.Abs(p.z - c.y) > 1e-5f)
				{
					moved = true;
				}
				positions[i] = new Vector3(c.x, p.y, c.y);
			}

			return moved;
		}

		/// A polygon's area-weighted centroid in plan (its mean corner when it has no area)
		public static Vector2 Centroid(List<Vector2> poly)
		{
			var area = 0f;
			var c = Vector2.zero;
			for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
			{
				var cross = poly[j].x * poly[i].y - poly[i].x * poly[j].y;
				area += cross;
				c += (poly[j] + poly[i]) * cross;
			}

			if (Mathf.Abs(area) > 1e-8f)
			{
				return c / (3 * area);
			}
			var mean = Vector2.zero;
			foreach (var p in poly)
			{
				mean += p;
			}
			return poly.Count > 0 ? mean / poly.Count : mean;
		}

		/// The rectangle of Boundary Size round the origin, or the hull of the Boundary geometry's points (as Voronoi
		/// Regions clips to), and the height to build at
		private static List<Vector2> Boundary(NodeContext ctx, out float y)
		{
			y = 0;
			var bp = ctx.IsConnected("Boundary") ? ctx.GeometryRead("Boundary").Positions(Domain.Point) : null;
			if (bp != null && bp.Length >= 3)
			{
				var plan = new List<Vector2>(bp.Length);
				foreach (var p in bp)
				{
					plan.Add(new Vector2(p.x, p.z));
					y += p.y;
				}

				y /= bp.Length;
				var hull = RegionOps.Clean(RegionOps.ConvexHull(plan));
				if (hull.Count >= 3)
				{
					return hull;
				}
				y = 0;
			}

			var size = ctx.Vector("Boundary Size");
			var hx = Mathf.Abs(size.x) * 0.5f;
			var hz = Mathf.Abs(size.z) * 0.5f;
			return new List<Vector2> { new(-hx, -hz), new(hx, -hz), new(hx, hz), new(-hx, hz) };
		}
	}
}
