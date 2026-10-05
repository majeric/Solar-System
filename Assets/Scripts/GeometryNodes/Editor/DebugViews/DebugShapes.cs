using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// What a node's debug view draws, in the graph's own space (the drawer puts it where the renderer stands): lines,
	/// dots, fills, labels and boxes. Built once per evaluation and drawn every frame, so tests read it as data.
	public sealed class DebugShapes
	{
		public struct Line
		{
			public Vector3[] Points;
			public bool Closed;
			public Color Color;
			/// Arrowheads along it, for a curve's direction
			public bool Arrows;
			/// What it shows ("region", "curve", "edge", "normal", "rotation", "ray", "zone", "level"...), for tests
			public string Kind;
		}

		public struct Dot
		{
			public Vector3 Position;
			public Color Color;
			public string Kind;
		}

		public struct Fill
		{
			public Vector3[] Polygon;
			public Color Color;
		}

		public struct Text
		{
			public Vector3 Position;
			public string Value;
		}

		/// Caps that keep a frame quick on big graphs (a dense scatter, a city's faces)
		public const int MaxLines = 4000, MaxDots = 6000, MaxFills = 3000, MaxLabels = 150;

		public readonly List<Line> Lines = new();
		public readonly List<Dot> Dots = new();
		public readonly List<Fill> Fills = new();
		public readonly List<Text> Labels = new();
		public readonly List<Bounds> Boxes = new();
		/// Whether a cap was reached (something wasn't drawn)
		public bool Capped;
		/// A length for direction lines and arrowheads, from the size of what's shown (metres)
		public float Scale = 0.5f;

		public void AddLine(Vector3[] points, bool closed, Color color, string kind, bool arrows = false)
		{
			if (points == null || points.Length < 2)
			{
				return;
			}
			if (Lines.Count >= MaxLines) { Capped = true; return; }
			Lines.Add(new Line { Points = points, Closed = closed, Color = color, Kind = kind, Arrows = arrows });
		}

		public void AddDot(Vector3 p, Color color, string kind)
		{
			if (Dots.Count >= MaxDots) { Capped = true; return; }
			Dots.Add(new Dot { Position = p, Color = color, Kind = kind });
		}

		public void AddFill(Vector3[] polygon, Color color)
		{
			if (polygon == null || polygon.Length < 3)
			{
				return;
			}
			if (Fills.Count >= MaxFills) { Capped = true; return; }
			Fills.Add(new Fill { Polygon = polygon, Color = color });
		}

		public void AddLabel(Vector3 p, string text)
		{
			if (Labels.Count >= MaxLabels) { Capped = true; return; }
			Labels.Add(new Text { Position = p, Value = text });
		}

		public int Count(string kind)
		{
			var n = 0;
			foreach (var l in Lines)
			{
				if (l.Kind == kind)
				{
					n++;
				}
			}
			foreach (var d in Dots)
			{
				if (d.Kind == kind)
				{
					n++;
				}
			}
			return n;
		}
	}
}
