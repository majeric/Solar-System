using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Heliopause.MeshAnalysis.Editor
{
	/// Draws a report in the Scene View: each conflicting pair's two triangles filled red and outlined, lifted a little off
	/// their surfaces towards the camera so the overlay doesn't Z-fight itself, and the selected conflict in yellow with a
	/// label. A dot at each conflict selects it when clicked. Geometry analysed off the scene (a mesh asset or a graph) is drawn
	/// at the world origin
	public static class ZFightingSceneVisualizer
	{
		/// The most conflicts drawn at once, so a report of thousands doesn't stall the Scene View
		private const int MostDrawn = 3000;

		private static readonly Color Fill = new Color(1f, 0.1f, 0.1f, 0.35f);
		private static readonly Color Outline = new Color(1f, 0.15f, 0.15f, 0.9f);
		private static readonly Color Chosen = new Color(1f, 0.9f, 0.1f, 0.9f);
		private static readonly Vector3[] Corners = new Vector3[3];
		private static readonly Vector3[] Loop = new Vector3[4];

		private static ZFightingReport report;
		private static TriangleSet set;
		private static bool hooked;

		public static bool Enabled = true;
		/// How far the overlay is lifted off the surface (metres)
		public static float Offset = 0.002f;
		/// The selected conflict's index in the report, or -1
		public static int Selected = -1;
		/// The conflicts of the selected group, drawn first so they're never cut by the limit
		public static HashSet<int> Highlighted;

		public static event Action<int> Picked;

		public static void Show(ZFightingReport shown, TriangleSet triangles)
		{
			report = shown;
			set = triangles;
			Selected = -1;
			Highlighted = null;
			if (!hooked)
			{
				SceneView.duringSceneGui += Draw;
				hooked = true;
			}

			SceneView.RepaintAll();
		}

		public static void Clear()
		{
			report = null;
			set = null;
			if (hooked)
			{
				SceneView.duringSceneGui -= Draw;
				hooked = false;
			}

			SceneView.RepaintAll();
		}

		/// Moves the last active Scene View to look at a conflict
		public static void Frame(int conflict)
		{
			SceneView view = SceneView.lastActiveSceneView;
			if (view == null || report == null || conflict < 0 || conflict >= report.Conflicts.Count)
			{
				return;
			}

			ZFightingConflict c = report.Conflicts[conflict];
			Bounds bounds = new Bounds(ToVector(c.Position), Vector3.zero);
			for (int k = 0; k < 3; k++)
			{
				bounds.Encapsulate(ToVector(set.Corner(c.TriangleA, k)));
				bounds.Encapsulate(ToVector(set.Corner(c.TriangleB, k)));
			}

			bounds.Expand(0.5f);
			view.Frame(bounds, false);
		}

		/// Moves the last active Scene View to look at a box (a group's spread of conflicts)
		public static void Frame(Double3 min, Double3 max)
		{
			SceneView view = SceneView.lastActiveSceneView;
			if (view == null)
			{
				return;
			}

			Bounds bounds = new Bounds(ToVector((min + max) * 0.5), ToVector(max - min));
			bounds.Expand(1f);
			view.Frame(bounds, false);
		}

		private static void Draw(SceneView view)
		{
			if (!Enabled || report == null || set == null)
			{
				return;
			}

			Vector3 camera = view.camera.transform.position;
			UnityEngine.Rendering.CompareFunction zTest = Handles.zTest;
			Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
			int drawn = 0;
			if (Highlighted != null)
			{
				foreach (int i in Highlighted)
				{
					if (drawn++ >= MostDrawn)
					{
						break;
					}

					DrawConflict(i, camera, i == Selected);
				}
			}

			for (int i = 0; i < report.Conflicts.Count && drawn < MostDrawn; i++)
			{
				if (Highlighted != null && Highlighted.Contains(i))
				{
					continue;
				}

				DrawConflict(i, camera, i == Selected);
				drawn++;
			}

			Handles.zTest = zTest;
			if (Selected >= 0 && Selected < report.Conflicts.Count)
			{
				ZFightingConflict c = report.Conflicts[Selected];
				TriangleSource a = set.Sources[set.Source(c.TriangleA)], b = set.Sources[set.Source(c.TriangleB)];
				Handles.Label(ToVector(c.Position), $"{c.Kind}\n{a.ObjectName} #{set.Index(c.TriangleA)}\n{b.ObjectName} #{set.Index(c.TriangleB)}", EditorStyles.whiteLabel);
			}
		}

		private static void DrawConflict(int i, Vector3 camera, bool chosen)
		{
			ZFightingConflict c = report.Conflicts[i];
			DrawTriangle(c.TriangleA, camera, chosen);
			DrawTriangle(c.TriangleB, camera, chosen);
			Vector3 at = ToVector(c.Position);
			float size = HandleUtility.GetHandleSize(at) * 0.06f;
			Handles.color = chosen ? Chosen : Outline;
			if (Handles.Button(at, Quaternion.identity, size, size * 1.5f, Handles.DotHandleCap))
			{
				Selected = i;
				Picked?.Invoke(i);
			}
		}

		private static void DrawTriangle(int t, Vector3 camera, bool chosen)
		{
			Double3 a = set.Corner(t, 0), b = set.Corner(t, 1), c = set.Corner(t, 2);
			Double3 normal = Double3.Cross(b - a, c - a).Normalized;
			Double3 toCamera = new Double3(camera.x, camera.y, camera.z) - a;
			Double3 lift = normal * (Double3.Dot(normal, toCamera) >= 0 ? Offset : -Offset);
			Corners[0] = ToVector(a + lift);
			Corners[1] = ToVector(b + lift);
			Corners[2] = ToVector(c + lift);
			Loop[0] = Corners[0];
			Loop[1] = Corners[1];
			Loop[2] = Corners[2];
			Loop[3] = Corners[0];
			Handles.color = chosen ? new Color(Chosen.r, Chosen.g, Chosen.b, 0.35f) : Fill;
			Handles.DrawAAConvexPolygon(Corners);
			Handles.color = chosen ? Chosen : Outline;
			Handles.DrawAAPolyLine(chosen ? 4f : 2f, Loop);
		}

		public static Vector3 ToVector(Double3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
	}
}
