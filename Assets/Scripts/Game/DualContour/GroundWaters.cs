using System.Collections.Generic;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// The water drawn on the dual contouring world's ground, as meshes in the generator's space (the planet's radius
	/// 1), or on the ring in the body's own metres. Its colours and uv are what the World Water shader reads, as LayoutRivers makes them. A river's is worked
	/// from the same numbers the recipe cuts its channel by, so it lies in it. The beds are the ground itself, drawn as
	/// bed where the recipe says (GroundRecipe.Density, the Earth Contoured shader).
	public static class GroundWaters
	{
		/// A stretch of a river's water, stations from to to (not included): a ribbon three points across at the
		/// water's level, as wide as the cut is there
		public static Mesh RiverWater(RiverCourse river, int from, int to, GroundFrame frame, string label)
		{
			float radius = frame.BaseRadius;
			int n = to - from;
			Vector3[] points = new Vector3[n * 3];
			Vector3[] normals = new Vector3[n * 3];
			Vector2[] uvs = new Vector2[n * 3];
			Color[] colours = new Color[n * 3];
			for (int i = 0; i < n; i++)
			{
				int s = from + i;
				Vector3 direction = river.directions[s];
				Vector3 across = Across(river, s, frame);
				float water = river.bed[s] + LayoutRivers.WaterDepth;
				// (a little into the banks, so no gap shows where the ground's cells step along the waterline)
				float half = river.half[s] + LayoutRivers.WaterDepth * GroundRecipe.BankRun + 0.5f;
				Vector2 carried = WaterCharacter.At(frame.Flat ? frame.ToSurface(direction) : direction, water);
				for (int j = 0; j < 3; j++)
				{
					if (frame.Flat)
					{
						// (the strip's chart point at the water's level, in the body's metres)
						Vector3 surface = frame.ToSurface(frame.Lift(direction + across * (j == 0 ? half : j == 2 ? -half : 0), water));
						points[i * 3 + j] = surface;
						normals[i * 3 + j] = frame.SurfaceUp(surface);
					}
					else
					{
						Vector3 up = (direction * radius + across * (j == 0 ? half : j == 2 ? -half : 0)).normalized;
						points[i * 3 + j] = up * (1 + water / radius);
						normals[i * 3 + j] = up;
					}
					uvs[i * 3 + j] = new Vector2(j * 0.5f, river.along[s] / 4);
					colours[i * 3 + j] = j == 1 ? new Color(0.9f, carried.x, carried.y, 0.92f) : new Color(0.3f, carried.x, carried.y, 0.6f);
				}
			}
			Mesh mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, vertices = points, normals = normals, uv = uvs, colors = colours };
			mesh.SetTriangles(Strip(points, normals, frame.Flat, n, 3), 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A lake's water: its triangles of the height grid flat at its surface, deeper and less clear where the ground
		/// under it lies deeper. The ground rising through it round the edge makes the shore.
		public static Mesh LakeWater(Lake lake, GroundFrame frame, string label)
		{
			float radius = frame.BaseRadius;
			Vector2 carried = WaterCharacter.At(lake.points[0], lake.surface);
			int n = lake.triangles.Length;
			Vector3[] points = new Vector3[n];
			Vector3[] normals = new Vector3[n];
			Color[] colours = new Color[n];
			List<int> indices = new List<int>(n);
			for (int t = 0; t < n; t += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					int i = lake.triangles[t + k];
					float middle = Mathf.Clamp01((lake.surface - lake.ground[i]) / 2);
					if (frame.Flat)
					{
						points[t + k] = frame.ToSurface(frame.At(frame.FromSurface(lake.points[i]), lake.surface));
						normals[t + k] = frame.SurfaceUp(points[t + k]);
					}
					else
					{
						Vector3 up = lake.points[i].normalized;
						points[t + k] = up * (1 + lake.surface / radius);
						normals[t + k] = up;
					}
					colours[t + k] = new Color(Mathf.Lerp(0.3f, 0.9f, middle), carried.x, carried.y, Mathf.Lerp(0.6f, 0.92f, middle));
				}
				FaceUp(indices, points, frame.Flat ? normals[t] : points[t], t, t + 1, t + 2);
			}
			Mesh mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, vertices = points, normals = normals, uv = new Vector2[n], colors = colours };
			mesh.SetTriangles(indices, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// Across a river at a station: level, and square to the way it runs
		private static Vector3 Across(RiverCourse river, int s, GroundFrame frame)
		{
			Vector3 ahead = river.directions[Mathf.Min(s + 1, river.directions.Length - 1)] - river.directions[Mathf.Max(s - 1, 0)];
			return Vector3.Cross(frame.FootUp(river.directions[s]), ahead).normalized;
		}

		/// A strip's triangles, each wound to face away from the planet's middle (or, flat, along its normals)
		private static List<int> Strip(Vector3[] points, Vector3[] normals, bool flat, int rows, int across)
		{
			List<int> indices = new List<int>((rows - 1) * (across - 1) * 6);
			for (int i = 0; i < rows - 1; i++)
			{
				for (int j = 0; j < across - 1; j++)
				{
					int v = i * across + j;
					FaceUp(indices, points, flat ? normals[v] : points[v], v, v + 1, v + across);
					FaceUp(indices, points, flat ? normals[v + 1] : points[v + 1], v + 1, v + across + 1, v + across);
				}
			}
			return indices;
		}

		/// A triangle wound to face along up (on the sphere its first point, which points out from the middle)
		private static void FaceUp(List<int> indices, Vector3[] points, Vector3 up, int a, int b, int c)
		{
			bool faces = Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), up) >= 0;
			indices.Add(a);
			indices.Add(faces ? b : c);
			indices.Add(faces ? c : b);
		}
	}
}
