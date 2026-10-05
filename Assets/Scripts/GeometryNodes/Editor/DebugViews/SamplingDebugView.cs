using System;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Raycasts and proximity: a line from each element's source to what it found (green), and for a ray that missed,
	/// the ray itself (red), on the geometry the node's fields were used on
	[DebugView("Sample/Raycast", "Sample/Physics Raycast", "Sample/Geometry Proximity")]
	public sealed class SamplingDebugView : INodeDebugView
	{
		public static readonly Color Hit = new(0.3f, 1f, 0.4f);
		public static readonly Color Miss = new(1f, 0.3f, 0.25f);
		private const int MaxRays = 2000;

		public void Build(NodeCapture capture, Geometry result, DebugShapes shapes)
		{
			var g = DebugViews.FieldGeometry(capture, result);
			var proximity = capture.Type == "Sample/Geometry Proximity";
			if (g == null || g.IsEmpty || !(Out(capture, proximity ? "Position" : "Hit Position") is Field found) || !(Out(capture, proximity ? "Is Valid" : "Is Hit") is Field ok))
			{
				DebugViews.Generic(capture, result, shapes);
				return;
			}

			var domain = g.Count(Domain.Point) > 0 ? Domain.Point : g.Count(Domain.Face) > 0 ? Domain.Face : Domain.Instance;
			var c = new FieldContext(g, domain);
			var sources = capture.Linked.Contains("Source Position") && capture.Inputs.TryGetValue("Source Position", out var s) && s is Field sf ? sf.Vectors(c) : g.Positions(domain);
			var targets = found.Vectors(c);
			var hits = ok.Bools(c);
			var dirs = !proximity && capture.Inputs.TryGetValue("Ray Direction", out var d) && d is Field df ? df.Vectors(c) : null;
			var lengths = !proximity && capture.Inputs.TryGetValue("Ray Length", out var l) && l is Field lf ? lf.Floats(c) : null;
			var count = Math.Min(c.Count, Math.Min(sources.Length, Math.Min(targets.Length, hits.Length)));
			var step = Math.Max(1, count / MaxRays);
			var hitCount = 0;
			for (var i = 0; i < count; i++)
			{
				if (hits[i])
				{
					hitCount++;
				}
			}
			for (var i = 0; i < count; i += step)
			{
				if (hits[i])
				{
					shapes.AddLine(new[] { sources[i], targets[i] }, false, Hit, "ray");
					shapes.AddDot(targets[i], Hit, "hit");
				}
				else if (dirs != null && lengths != null && i < dirs.Length && i < lengths.Length)
				{
					shapes.AddLine(new[] { sources[i], sources[i] + dirs[i].normalized * lengths[i] }, false, Miss, "miss");
				}
				else
				{
					shapes.AddDot(sources[i], Miss, "miss");
				}
			}

			var b = g.Bounds();
			shapes.Scale = Mathf.Clamp(b.size.magnitude * 0.02f, 0.1f, 3f);
			shapes.AddLabel(new Vector3(b.center.x, b.max.y, b.center.z), $"{capture.Name}\n{hitCount} of {count} {(proximity ? "found" : "hit")}");
		}

		private static object Out(NodeCapture capture, string port) => capture.Outputs.TryGetValue(port, out var v) ? v : null;
	}
}
