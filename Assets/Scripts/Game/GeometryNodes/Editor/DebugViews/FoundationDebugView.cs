using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// Foundation: the footprint drawn at Base Height (the high point, where the floors start) and at Low (the low
	/// point the plinth goes down past), besides the plinth itself
	[DebugView("Building/Foundation")]
	public sealed class FoundationDebugView : INodeDebugView
	{
		public static readonly Color High = new(1f, 0.85f, 0.2f);
		public static readonly Color Low = new(0.4f, 0.7f, 1f);

		public void Build(NodeCapture capture, Geometry result, DebugShapes shapes)
		{
			DebugViews.Generic(capture, result, shapes);
			if (!(capture.Inputs.TryGetValue("Footprint", out var f) && f is Geometry footprint) || footprint.IsEmpty)
			{
				return;
			}
			var outlines = BuildingOps.Outlines(footprint);
			Level(capture, "Base Height", outlines, High, shapes);
			Level(capture, "Low", outlines, Low, shapes);
		}

		private static void Level(NodeCapture capture, string port, List<List<Vector2>> outlines, Color colour, DebugShapes shapes)
		{
			if (!(capture.Outputs.TryGetValue(port, out var v) && v is Field field))
			{
				return;
			}
			var y = field.Float();
			foreach (var outline in outlines)
			{
				if (outline.Count < 2)
				{
					continue;
				}
				var points = new Vector3[outline.Count];
				for (var i = 0; i < points.Length; i++)
				{
					points[i] = new Vector3(outline[i].x, y, outline[i].y);
				}
				shapes.AddLine(points, true, colour, "level");
			}

			if (outlines.Count > 0 && outlines[0].Count > 0)
			{
				shapes.AddLabel(new Vector3(outlines[0][0].x, y, outlines[0][0].y), $"{port} {DebugViews.Format(y)} m");
			}
		}
	}
}
