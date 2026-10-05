using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Footprint Exclusion: the zones kept clear (footprint faces, and Margin round their edges and round footprint
	/// curves, as bands with round ends), the points it took out (red) and those it kept
	[DebugView("Region/Footprint Exclusion")]
	public sealed class FootprintExclusionDebugView : INodeDebugView
	{
		public static readonly Color Zone = new(1f, 0.45f, 0.2f);
		public static readonly Color Removed = new(1f, 0.2f, 0.2f);

		public void Build(NodeCapture capture, Geometry result, DebugShapes shapes)
		{
			DebugViews.Generic(capture, result, shapes);
			var footprint = capture.Inputs.TryGetValue("Footprint", out var f) ? f as Geometry : null;
			var margin = capture.Inputs.TryGetValue("Margin", out var m) && m is Field mf ? Mathf.Max(0, mf.Float()) : 0;
			if (footprint != null && !footprint.IsEmpty)
			{
				var segments = new List<(Vector3, Vector3)>();
				var mesh = footprint.Mesh;
				if (mesh != null)
				{
					for (var face = 0; face < mesh.FaceCount; face++)
					{
						var poly = DebugViews.FacePoints(mesh, face);
						shapes.AddLine(poly, true, Zone, "zone");
						shapes.AddFill(poly, new Color(Zone.r, Zone.g, Zone.b, 0.2f));
						for (var i = 0; i < poly.Length; i++)
						{
							segments.Add((poly[i], poly[(i + 1) % poly.Length]));
						}
					}
				}

				var c = footprint.Curves;
				if (c != null)
				{
					for (var s = 0; s < c.SplineCount; s++)
					{
						var n = c.SplineSize[s];
						var last = c.Cyclic[s] ? n : n - 1;
						for (var i = 0; i < last; i++)
						{
							segments.Add((c.Point(s, i), c.Point(s, (i + 1) % n)));
						}
						if (n == 1)
						{
							segments.Add((c.Point(s, 0), c.Point(s, 0)));
						}
					}
				}

				if (margin > 0)
				{
					foreach (var (a, b) in segments)
					{
						Band(a, b, margin, shapes);
					}
				}
			}

			// What it took out: the points that came in and aren't in what went out
			var before = capture.Inputs.TryGetValue("Geometry", out var g0) ? g0 as Geometry : null;
			var after = capture.Outputs.TryGetValue("Geometry", out var g1) ? g1 as Geometry : null;
			if (before == null || before.Count(Domain.Point) == 0 && before.Count(Domain.Instance) == 0)
			{
				return;
			}
			var kept = new HashSet<Vector3>();
			if (after != null)
			{
				foreach (var p in after.Positions(Domain.Point))
				{
					kept.Add(p);
				}
				foreach (var p in after.Positions(Domain.Instance))
				{
					kept.Add(p);
				}
			}

			var removed = 0;
			foreach (var p in before.Positions(Domain.Point))
			{
				if (kept.Contains(p))
				{
					continue;
				}
				shapes.AddDot(p, Removed, "removed");
				removed++;
			}

			foreach (var p in before.Positions(Domain.Instance))
			{
				if (kept.Contains(p))
				{
					continue;
				}
				shapes.AddDot(p, Removed, "removed");
				removed++;
			}

			var bounds = before.Bounds();
			shapes.AddLabel(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z), $"{removed} taken out");
		}

		/// The plan zone within margin of a segment: its two sides and a round end at each end
		private static void Band(Vector3 a, Vector3 b, float margin, DebugShapes shapes)
		{
			var along = new Vector3(b.x - a.x, 0, b.z - a.z);
			if (along.sqrMagnitude > 1e-8f)
			{
				var side = new Vector3(-along.z, 0, along.x).normalized * margin;
				shapes.AddLine(new[] { a + side, b + side }, false, Zone, "margin");
				shapes.AddLine(new[] { a - side, b - side }, false, Zone, "margin");
			}

			Circle(a, margin, shapes);
			if (along.sqrMagnitude > 1e-8f)
			{
				Circle(b, margin, shapes);
			}
		}

		private static void Circle(Vector3 centre, float radius, DebugShapes shapes)
		{
			var points = new Vector3[16];
			for (var i = 0; i < points.Length; i++)
			{
				var t = i * Mathf.PI * 2 / points.Length;
				points[i] = centre + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * radius;
			}

			shapes.AddLine(points, true, new Color(Zone.r, Zone.g, Zone.b, 0.6f), "margin");
		}
	}
}
