using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Marks a class as the debug view of one or more node types (their registry keys, "Region/Footprint Exclusion")
	[AttributeUsage(AttributeTargets.Class)]
	public sealed class DebugViewAttribute : System.Attribute
	{
		public readonly string[] Types;
		public DebugViewAttribute(params string[] types) => Types = types;
	}

	/// A node type's own debug view, where the generic one by output kind doesn't say what matters (a height, a zone,
	/// rays). Call DebugViews.Generic first to keep the generic drawing as well.
	public interface INodeDebugView
	{
		/// result: the graph's final geometry, for fields that nothing used on a geometry
		void Build(NodeCapture capture, Geometry result, DebugShapes shapes);
	}

	/// Turns a node's captured values into shapes for the scene view: a node type's own view if it has one, else the
	/// generic one (regions, points, curves, instances, bounds, and field values on the geometry they were used on)
	public static class DebugViews
	{
		private static Dictionary<string, INodeDebugView> _views;

		public static IReadOnlyDictionary<string, INodeDebugView> Views
		{
			get
			{
				if (_views != null) return _views;
				_views = new Dictionary<string, INodeDebugView>();
				foreach (var t in TypeCache.GetTypesWithAttribute<DebugViewAttribute>())
				{
					if (t.IsAbstract || !typeof(INodeDebugView).IsAssignableFrom(t)) continue;
					var view = (INodeDebugView)Activator.CreateInstance(t);
					foreach (var type in ((DebugViewAttribute)t.GetCustomAttributes(typeof(DebugViewAttribute), false)[0]).Types) _views[type] = view;
				}

				return _views;
			}
		}

		public static DebugShapes For(NodeCapture capture, Geometry result = null)
		{
			var shapes = new DebugShapes();
			if (capture == null) return shapes;
			try
			{
				if (capture.Type != null && Views.TryGetValue(capture.Type, out var view)) view.Build(capture, result, shapes);
				else Generic(capture, result, shapes);
			}
			catch (Exception e)
			{
				shapes.AddLabel(Vector3.zero, $"{capture.Name}: debug view failed ({e.Message})");
			}

			return shapes;
		}

		// ---- the generic view

		public static readonly Color RegionColour = new(1f, 0.75f, 0.2f);
		public static readonly Color PointColour = new(1f, 0.55f, 0.1f);
		public static readonly Color CurveColour = new(0.2f, 0.9f, 1f);
		public static readonly Color EdgeColour = new(0.85f, 0.85f, 0.85f, 0.6f);
		public static readonly Color BoundsColour = new(1f, 1f, 1f, 0.35f);
		public static readonly Color SelectedColour = new(1f, 0.3f, 0.8f);

		/// Every geometry output drawn by kind, every field output as values on the geometry it means something on,
		/// constants as one label, the node's name over it all
		public static void Generic(NodeCapture capture, Geometry result, DebugShapes shapes)
		{
			var context = FieldGeometry(capture, result);
			var anchorBounds = context != null && !context.IsEmpty ? context.Bounds() : new Bounds();
			shapes.Scale = Mathf.Clamp(anchorBounds.size.magnitude * 0.02f, 0.1f, 3f);
			var constants = new List<string>();
			var fields = new List<(string Port, Field Field)>();
			foreach (var kv in capture.Outputs)
			{
				switch (kv.Value)
				{
					case Geometry g when !g.IsEmpty:
						GeometryView(g, shapes);
						break;
					case Field f when f.IsConstant || context == null || context.IsEmpty:
						constants.Add($"{kv.Key} = {Format(SafeSingle(f))}");
						break;
					case Field f:
						fields.Add((kv.Key, f));
						break;
					case Geometry:
						break;
					case null:
						break;
					default:
						constants.Add($"{kv.Key} = {Format(kv.Value)}");
						break;
				}
			}

			if (fields.Count > 0) FieldsView(fields, context, shapes);
			var top = new Vector3(anchorBounds.center.x, anchorBounds.max.y, anchorBounds.center.z);
			shapes.AddLabel(top, capture.Name + (constants.Count > 0 ? "\n" + string.Join("\n", constants) : ""));
		}

		/// Where a node's fields are read: its own geometry output, else the geometry of the node that used them, else
		/// its geometry input, else the graph's result
		public static Geometry FieldGeometry(NodeCapture capture, Geometry result)
		{
			foreach (var v in capture.Outputs.Values)
				if (v is Geometry g && !g.IsEmpty) return g;
			if (capture.UsedOn != null && !capture.UsedOn.IsEmpty) return capture.UsedOn;
			foreach (var v in capture.Inputs.Values)
				if (v is Geometry g && !g.IsEmpty) return g;
			return result;
		}

		/// A geometry by what's in it: region faces outlined and tinted, other faces as wire, points as dots with their
		/// normal and facing, curves with their direction, instances where they stand, and its bounds
		public static void GeometryView(Geometry g, DebugShapes shapes)
		{
			var b = g.Bounds();
			shapes.Boxes.Add(b);
			shapes.Scale = Mathf.Max(shapes.Scale, Mathf.Clamp(b.size.magnitude * 0.02f, 0.1f, 3f));
			var m = g.Mesh;
			if (m != null && m.FaceCount > 0)
			{
				if (m.FaceAttrs.Has(RegionOps.RegionAttribute)) Regions(m, shapes);
				else if (m.FaceCount <= 1500) Wire(m, shapes);
			}
			else if (m != null && m.PointCount > 0)
			{
				PointsView(m.Positions, m.PointAttrs, shapes);
			}

			if (g.Points != null && g.Points.Count > 0) PointsView(g.Points.Positions, g.Points.Attrs, shapes);
			if (g.Curves != null && g.Curves.SplineCount > 0) CurvesView(g.Curves, shapes);
			if (g.Instances != null && g.Instances.Count > 0) InstancesView(g.Instances, shapes);
		}

		/// One outline per region (more where a region is in pieces or has holes), each face tinted by its region and the
		/// region's number at its middle
		public static void Regions(MeshData m, DebugShapes shapes)
		{
			var region = m.FaceAttrs.Get(RegionOps.RegionAttribute).Ints();
			var faces = new SortedDictionary<int, List<int>>();
			for (var f = 0; f < m.FaceCount && f < region.Length; f++)
			{
				if (!faces.TryGetValue(region[f], out var list)) faces[region[f]] = list = new List<int>();
				list.Add(f);
			}

			foreach (var kv in faces)
			{
				var colour = RegionTint(kv.Key);
				foreach (var loop in Outlines(m, kv.Value)) shapes.AddLine(loop, true, colour, "region");
				var centre = Vector3.zero;
				var area = 0f;
				foreach (var f in kv.Value)
				{
					shapes.AddFill(FacePoints(m, f), new Color(colour.r, colour.g, colour.b, 0.22f));
					var a = m.FaceArea(f);
					centre += m.FaceCentre(f) * a;
					area += a;
				}

				centre = area > 0 ? centre / area : m.FaceCentre(kv.Value[0]);
				shapes.AddLabel(centre, kv.Key.ToString(CultureInfo.InvariantCulture));
			}
		}

		/// A steady colour per region number
		public static Color RegionTint(int region)
		{
			var hue = Mathf.Repeat(region * 0.618034f, 1f);
			return Color.HSVToRGB(hue, 0.65f, 1f);
		}

		public static Vector3[] FacePoints(MeshData m, int f)
		{
			var p = new Vector3[m.FaceSize[f]];
			for (var i = 0; i < p.Length; i++) p[i] = m.Positions[m.Corner(f, i)];
			return p;
		}

		/// The boundary loops of a set of faces: edges only one of them uses, chained by the faces' winding. Points are
		/// joined by position (to the millimetre), so faces with their own corners still make one outline.
		public static List<Vector3[]> Outlines(MeshData m, IList<int> faceList)
		{
			var weld = new Dictionary<Vector3Int, int>();
			var welded = new List<Vector3>();
			int Weld(Vector3 p)
			{
				var k = new Vector3Int(Mathf.RoundToInt(p.x * 1000), Mathf.RoundToInt(p.y * 1000), Mathf.RoundToInt(p.z * 1000));
				if (weld.TryGetValue(k, out var i)) return i;
				weld[k] = welded.Count;
				welded.Add(p);
				return welded.Count - 1;
			}

			var uses = new Dictionary<(int, int), int>();
			var directed = new List<(int A, int B)>();
			foreach (var f in faceList)
			{
				var n = m.FaceSize[f];
				for (var i = 0; i < n; i++)
				{
					var a = Weld(m.Positions[m.Corner(f, i)]);
					var b = Weld(m.Positions[m.Corner(f, (i + 1) % n)]);
					if (a == b) continue;
					directed.Add((a, b));
					var key = a < b ? (a, b) : (b, a);
					uses[key] = uses.TryGetValue(key, out var u) ? u + 1 : 1;
				}
			}

			var next = new Dictionary<int, Queue<int>>();
			var left = 0;
			foreach (var (a, b) in directed)
			{
				if (uses[a < b ? (a, b) : (b, a)] != 1) continue;
				if (!next.TryGetValue(a, out var q)) next[a] = q = new Queue<int>();
				q.Enqueue(b);
				left++;
			}

			var loops = new List<Vector3[]>();
			while (left > 0)
			{
				var start = -1;
				foreach (var kv in next)
				{
					if (kv.Value.Count == 0) continue;
					start = kv.Key;
					break;
				}

				if (start < 0) break;
				var loop = new List<Vector3> { welded[start] };
				var at = start;
				while (next.TryGetValue(at, out var q) && q.Count > 0)
				{
					at = q.Dequeue();
					left--;
					if (at == start) break;
					loop.Add(welded[at]);
				}

				if (loop.Count >= 2) loops.Add(loop.ToArray());
			}

			return loops;
		}

		/// Every face's edges, for a mesh that isn't regions (it may not reach the output, or hide inside another)
		public static void Wire(MeshData m, DebugShapes shapes)
		{
			for (var f = 0; f < m.FaceCount; f++) shapes.AddLine(FacePoints(m, f), true, EdgeColour, "edge");
		}

		/// Points as dots, with their normal and their facing (rotation's forward) as short lines, numbered when few
		public static void PointsView(List<Vector3> positions, AttributeSet attrs, DebugShapes shapes)
		{
			var normals = attrs.Get("normal")?.Vectors();
			var rotations = attrs.Get("rotation")?.Vectors();
			var number = positions.Count <= 64;
			for (var i = 0; i < positions.Count; i++)
			{
				var p = positions[i];
				shapes.AddDot(p, PointColour, "point");
				if (normals != null && i < normals.Length && normals[i] != Vector3.zero)
					shapes.AddLine(new[] { p, p + normals[i].normalized * shapes.Scale }, false, new Color(0.4f, 0.6f, 1f), "normal");
				if (rotations != null && i < rotations.Length)
					shapes.AddLine(new[] { p, p + Quaternion.Euler(rotations[i]) * Vector3.forward * shapes.Scale * 1.5f }, false, new Color(1f, 0.35f, 0.35f), "rotation", true);
				if (number) shapes.AddLabel(p, i.ToString(CultureInfo.InvariantCulture));
			}
		}

		/// Each spline as a line with arrows along its direction; points numbered when there are few, else each spline
		public static void CurvesView(CurveData c, DebugShapes shapes)
		{
			var numberPoints = c.PointCount <= 100;
			for (var s = 0; s < c.SplineCount; s++)
			{
				var n = c.SplineSize[s];
				var points = new Vector3[n];
				for (var i = 0; i < n; i++) points[i] = c.Point(s, i);
				if (n == 1) shapes.AddDot(points[0], CurveColour, "curve point");
				shapes.AddLine(points, c.Cyclic[s], CurveColour, "curve", true);
				if (numberPoints)
				{
					for (var i = 0; i < n; i++) shapes.AddLabel(points[i], c.SplineCount > 1 ? $"{s}.{i}" : i.ToString(CultureInfo.InvariantCulture));
				}
				else if (c.SplineCount <= 50 && n > 0)
				{
					shapes.AddLabel(points[0], "curve " + s);
				}
			}
		}

		/// Instances where they stand, with their forward as a short line, numbered when few
		public static void InstancesView(InstanceData d, DebugShapes shapes)
		{
			var number = d.Count <= 64;
			for (var i = 0; i < d.Count; i++)
			{
				var m = d.Transforms[i];
				Vector3 p = m.GetColumn(3);
				shapes.AddDot(p, new Color(0.6f, 1f, 0.4f), "instance");
				var forward = (Vector3)m.GetColumn(2);
				if (forward != Vector3.zero) shapes.AddLine(new[] { p, p + forward.normalized * shapes.Scale * 1.5f }, false, new Color(0.6f, 1f, 0.4f), "rotation", true);
				if (number) shapes.AddLabel(p, i.ToString(CultureInfo.InvariantCulture));
			}
		}

		/// Fields as values on a geometry: the first one coloured onto its faces (or points), and every one's value
		/// labelled at a few elements spread through it
		public static void FieldsView(List<(string Port, Field Field)> fields, Geometry g, DebugShapes shapes)
		{
			var domain = g.Count(Domain.Face) > 0 ? Domain.Face : g.Count(Domain.Point) > 0 ? Domain.Point : Domain.Instance;
			var count = g.Count(domain);
			if (count == 0) return;
			var positions = g.Positions(domain);
			var context = new FieldContext(g, domain);
			var samples = Math.Min(12, count);
			var text = new string[samples];
			var coloured = false;
			foreach (var (port, field) in fields)
			{
				Array values;
				try
				{
					values = field.Eval(context);
				}
				catch (Exception e)
				{
					shapes.AddLabel(positions.Length > 0 ? positions[0] : Vector3.zero, $"{port}: can't be read here ({e.Message})");
					continue;
				}

				if (values == null || values.Length < count) continue;
				if (!coloured)
				{
					coloured = true;
					Colour(field.Kind, values, g, domain, positions, shapes);
				}

				for (var k = 0; k < samples; k++)
				{
					var i = (int)((long)k * count / samples);
					text[k] = (text[k] == null ? "" : text[k] + "\n") + port + ": " + Format(values.GetValue(i));
				}
			}

			for (var k = 0; k < samples; k++)
			{
				if (text[k] == null) continue;
				var i = (int)((long)k * count / samples);
				shapes.AddLabel(positions[i], text[k]);
			}
		}

		/// A field's values as colour: selections pick faces (or points) out, numbers run blue to red over their range,
		/// colours are themselves, vectors are dots where they point (positions)
		private static void Colour(ValueKind kind, Array values, Geometry g, Domain domain, Vector3[] positions, DebugShapes shapes)
		{
			var count = positions.Length;
			Color[] colours = null;
			switch (kind)
			{
				case ValueKind.Bool:
				{
					var b = Conv.Bools(values);
					if (domain == Domain.Face)
					{
						for (var f = 0; f < count; f++)
						{
							if (!b[f]) continue;
							var poly = FacePoints(g.Mesh, f);
							shapes.AddFill(poly, new Color(SelectedColour.r, SelectedColour.g, SelectedColour.b, 0.35f));
							shapes.AddLine(poly, true, SelectedColour, "selected");
						}

						return;
					}

					colours = new Color[count];
					for (var i = 0; i < count; i++) colours[i] = b[i] ? SelectedColour : new Color(0.3f, 0.3f, 0.3f);
					break;
				}
				case ValueKind.Float:
				case ValueKind.Int:
				{
					var v = Conv.Floats(values);
					var lo = float.MaxValue;
					var hi = float.MinValue;
					foreach (var x in v)
					{
						if (float.IsNaN(x) || float.IsInfinity(x)) continue;
						lo = Mathf.Min(lo, x);
						hi = Mathf.Max(hi, x);
					}

					colours = new Color[count];
					for (var i = 0; i < count; i++) colours[i] = Ramp(hi > lo ? (v[i] - lo) / (hi - lo) : 0.5f);
					break;
				}
				case ValueKind.Color:
					colours = Conv.Colors(values);
					break;
				case ValueKind.Vector:
				{
					var v = Conv.Vectors(values);
					for (var i = 0; i < count; i++) shapes.AddDot(v[i], new Color(0.5f, 0.8f, 1f), "vector");
					return;
				}
				default:
					return;
			}

			for (var i = 0; i < count; i++)
			{
				if (domain == Domain.Face) shapes.AddFill(FacePoints(g.Mesh, i), new Color(colours[i].r, colours[i].g, colours[i].b, 0.45f));
				else shapes.AddDot(positions[i], colours[i], "value");
			}
		}

		/// Blue (low) through green to red (high)
		public static Color Ramp(float t)
		{
			t = Mathf.Clamp01(t);
			return t < 0.5f ? Color.Lerp(new Color(0.2f, 0.4f, 1f), new Color(0.3f, 1f, 0.4f), t * 2) : Color.Lerp(new Color(0.3f, 1f, 0.4f), new Color(1f, 0.3f, 0.2f), t * 2 - 1);
		}

		private static object SafeSingle(Field f)
		{
			try
			{
				return f.Single();
			}
			catch (Exception)
			{
				return "(a field)";
			}
		}

		public static string Format(object v)
		{
			switch (v)
			{
				case null: return "none";
				case float f: return f.ToString("0.###", CultureInfo.InvariantCulture);
				case double d: return d.ToString("0.###", CultureInfo.InvariantCulture);
				case Vector3 p: return string.Format(CultureInfo.InvariantCulture, "({0:0.##}, {1:0.##}, {2:0.##})", p.x, p.y, p.z);
				case Color c: return "#" + ColorUtility.ToHtmlStringRGBA(c);
				case UnityEngine.Object o: return o ? o.name : "none";
				case bool b: return b ? "true" : "false";
				default: return Convert.ToString(v, CultureInfo.InvariantCulture);
			}
		}
	}
}
