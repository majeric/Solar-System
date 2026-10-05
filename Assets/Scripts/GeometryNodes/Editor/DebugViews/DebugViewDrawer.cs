using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Draws the debug views (nodes with their Debug view ticked in the graph window) in the Scene view, for every
	/// renderer showing their graph, where the renderer stands. Handles only: never in the Game view or a build, no
	/// scene objects, nothing saved.
	[InitializeOnLoad]
	public static class DebugViewDrawer
	{
		/// Shapes are built once per evaluation (per capture), then drawn every frame
		private static readonly ConditionalWeakTable<NodeCapture, DebugShapes> Shapes = new();
		private static readonly List<GeometryGraphRenderer> Renderers = new();
		private static GUIStyle _label;

		static DebugViewDrawer()
		{
			SceneView.duringSceneGui -= Draw;
			SceneView.duringSceneGui += Draw;
		}

		private static void Draw(SceneView view)
		{
			if (Event.current.type != EventType.Repaint || GeometryGraphRenderer.Debugged.Count == 0)
			{
				return;
			}
			Renderers.Clear();
			Renderers.AddRange(GeometryGraphRenderer.Debugged);
			var zTest = Handles.zTest;
			var matrix = Handles.matrix;
			var colour = Handles.color;
			Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
			try
			{
				foreach (var r in Renderers)
				{
					if (!r || !r.isActiveAndEnabled || r.graph == null)
					{
						continue;
					}
					var toWorld = r.transform.localToWorldMatrix;
					if (r.DebugCaptures != null)
					{
						foreach (var kv in r.DebugCaptures)
						{
							Draw(kv.Value, r.graph, r, toWorld, view.camera);
						}
					}
					// Nodes inside groups and bodies: one drawing per use or run, in the outer graph's space
					if (r.NestedDebugCaptures != null)
					{
						foreach (var c in r.NestedDebugCaptures)
						{
							Draw(c, c.Graph, r, toWorld, view.camera);
						}
					}
				}
			}
			finally
			{
				Handles.zTest = zTest;
				Handles.matrix = matrix;
				Handles.color = colour;
			}
		}

		private static void Draw(NodeCapture capture, GeometryGraph graph, GeometryGraphRenderer r, Matrix4x4 toWorld, Camera camera)
		{
			// Ticked off since: hide it now, before the re-evaluation comes back
			if (graph == null || graph.Node(capture.NodeId)?.debugView != true)
			{
				return;
			}
			if (!Shapes.TryGetValue(capture, out var shapes))
			{
				shapes = DebugViews.For(capture, r.DebugGeometry);
				Shapes.Add(capture, shapes);
			}

			DrawShapes(shapes, toWorld, camera);
		}

		private static void DrawShapes(DebugShapes s, Matrix4x4 toWorld, Camera camera)
		{
			Handles.matrix = toWorld;
			foreach (var f in s.Fills)
			{
				Handles.color = f.Color;
				Handles.DrawAAConvexPolygon(f.Polygon);
			}

			Handles.color = DebugViews.BoundsColour;
			foreach (var b in s.Boxes)
			{
				Handles.DrawWireCube(b.center, b.size);
			}
			// Arrowheads lie across the view, in the graph's space
			var across = toWorld.inverse.MultiplyVector(camera.transform.forward);
			foreach (var l in s.Lines)
			{
				Handles.color = l.Color;
				Handles.DrawAAPolyLine(2f, l.Points);
				if (l.Closed)
				{
					Handles.DrawAAPolyLine(2f, l.Points[l.Points.Length - 1], l.Points[0]);
				}
				if (l.Arrows)
				{
					Arrows(l, across, s.Scale);
				}
			}

			// Dots and labels keep their size on screen: placed in world space
			Handles.matrix = Matrix4x4.identity;
			foreach (var d in s.Dots)
			{
				var p = toWorld.MultiplyPoint3x4(d.Position);
				Handles.color = d.Color;
				Handles.DotHandleCap(0, p, Quaternion.identity, HandleUtility.GetHandleSize(p) * 0.03f, EventType.Repaint);
			}

			_label ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Color.white }, richText = false };
			foreach (var t in s.Labels)
			{
				Handles.Label(toWorld.MultiplyPoint3x4(t.Position), t.Value, _label);
			}
		}

		/// Up to eight arrowheads along a line, pointing along it
		private static void Arrows(DebugShapes.Line l, Vector3 across, float scale)
		{
			var segments = l.Closed ? l.Points.Length : l.Points.Length - 1;
			var step = Mathf.Max(1, segments / 8);
			for (var i = 0; i < segments; i += step)
			{
				var a = l.Points[i];
				var b = l.Points[(i + 1) % l.Points.Length];
				var dir = b - a;
				var length = dir.magnitude;
				if (length < 1e-4f)
				{
					continue;
				}
				dir /= length;
				var side = Vector3.Cross(dir, across);
				if (side.sqrMagnitude < 1e-6f)
				{
					side = Vector3.Cross(dir, Vector3.up);
				}
				side = side.normalized;
				var size = Mathf.Min(scale * 0.5f, length * 0.4f);
				var tip = a + dir * length * 0.6f;
				Handles.DrawAAPolyLine(2f, tip - dir * size + side * size * 0.5f, tip, tip - dir * size - side * size * 0.5f);
			}
		}
	}
}
