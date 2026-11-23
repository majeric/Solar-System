using System.Collections.Generic;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// The water and the beds drawn on the dual contouring world's ground, as meshes in the generator's space (the
	/// planet's radius 1). The water's colours and uv are what the World Water shader reads, as LayoutRivers makes
	/// them; the beds are for the dappled stone (colour a vertex, and uv1.x fading the edge raggedly away). A river's
	/// are worked from the same numbers the recipe cuts its channel by, so they lie in it.
	public static class GroundWaters
	{
		/// A bed lies this far over the ground it covers (m): the ground's cells follow the cut to within a little
		private const float Lift = 0.08f;

		/// A river's bed is drawn up its banks to this far over the water (m), fading away there
		private const float BedOver = 0.5f;

		/// A lake's bed fades out over this much height above its water (m)
		private const float ShoreBed = 0.6f;

		/// The beds' colours: browns and greys (Majeric, 2026-10-26: "Riverbeds should have a different dappled
		/// texture. Browns and greys"), mixed point by point and dappled by the shader. LayoutRivers' own.
		private static readonly Color[] BedColours =
		{
			new Color(0.42f, 0.34f, 0.25f), new Color(0.35f, 0.28f, 0.21f), new Color(0.50f, 0.42f, 0.32f),
			new Color(0.47f, 0.47f, 0.45f), new Color(0.38f, 0.39f, 0.38f), new Color(0.56f, 0.55f, 0.52f),
		};

		/// A stretch of a river's water, stations from to to (not included): a ribbon three points across at the
		/// water's level, as wide as the cut is there
		public static Mesh RiverWater(RiverCourse river, int from, int to, float radius, string label)
		{
			int n = to - from;
			Vector3[] points = new Vector3[n * 3];
			Vector3[] normals = new Vector3[n * 3];
			Vector2[] uvs = new Vector2[n * 3];
			Color[] colours = new Color[n * 3];
			for (int i = 0; i < n; i++)
			{
				int s = from + i;
				Vector3 direction = river.directions[s];
				Vector3 across = Across(river, s);
				float water = river.bed[s] + LayoutRivers.WaterDepth;
				// (a little into the banks, so no gap shows where the ground's cells step along the waterline)
				float half = river.half[s] + LayoutRivers.WaterDepth * GroundRecipe.BankRun + 0.5f;
				Vector2 carried = WaterCharacter.At(direction, water);
				for (int j = 0; j < 3; j++)
				{
					Vector3 up = (direction * radius + across * (j == 0 ? half : j == 2 ? -half : 0)).normalized;
					points[i * 3 + j] = up * (1 + water / radius);
					normals[i * 3 + j] = up;
					uvs[i * 3 + j] = new Vector2(j * 0.5f, river.along[s] / 4);
					colours[i * 3 + j] = j == 1 ? new Color(0.9f, carried.x, carried.y, 0.92f) : new Color(0.3f, carried.x, carried.y, 0.6f);
				}
			}
			Mesh mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, vertices = points, normals = normals, uv = uvs, colors = colours };
			mesh.SetTriangles(Strip(points, n, 3), 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// The same stretch's bed: the cut's own section five points across, the flat bed and both banks up to a little
		/// over the water, where it fades away
		public static Mesh RiverBed(RiverCourse river, int from, int to, float radius, string label)
		{
			int n = to - from;
			Vector3[] points = new Vector3[n * 5];
			Vector3[] normals = new Vector3[n * 5];
			Vector2[] covers = new Vector2[n * 5];
			Color[] colours = new Color[n * 5];
			float rise = LayoutRivers.WaterDepth + BedOver;
			for (int i = 0; i < n; i++)
			{
				int s = from + i;
				Vector3 direction = river.directions[s];
				Vector3 across = Across(river, s);
				for (int j = 0; j < 5; j++)
				{
					bool bank = j == 0 || j == 4;
					float aside = j == 2 ? 0 : river.half[s] + (bank ? rise * GroundRecipe.BankRun : 0);
					Vector3 up = (direction * radius + across * (j < 2 ? aside : -aside)).normalized;
					int v = i * 5 + j;
					points[v] = up * (1 + (river.bed[s] + (bank ? rise : 0) + Lift) / radius);
					normals[v] = up;
					covers[v] = new Vector2(bank ? 0 : 1, 0);
					colours[v] = BedColours[Pick(s * 5 + j)];
				}
			}
			Mesh mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, vertices = points, normals = normals, uv2 = covers, colors = colours };
			mesh.SetTriangles(Strip(points, n, 5), 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A lake's water: its triangles of the height grid flat at its surface, deeper and less clear where the ground
		/// under it lies deeper. The ground rising through it round the edge makes the shore.
		public static Mesh LakeWater(Lake lake, float radius, string label)
		{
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
					Vector3 up = lake.points[i].normalized;
					float middle = Mathf.Clamp01((lake.surface - lake.ground[i]) / 2);
					points[t + k] = up * (1 + lake.surface / radius);
					normals[t + k] = up;
					colours[t + k] = new Color(Mathf.Lerp(0.3f, 0.9f, middle), carried.x, carried.y, Mathf.Lerp(0.6f, 0.92f, middle));
				}
				FaceUp(indices, points, t, t + 1, t + 2);
			}
			Mesh mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, vertices = points, normals = normals, uv = new Vector2[n], colors = colours };
			mesh.SetTriangles(indices, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A lake's bed: the same triangles on the ground under the water, which is the height map's own facets, fading
		/// away a little over the waterline
		public static Mesh LakeBed(Lake lake, float radius, string label)
		{
			int n = lake.triangles.Length;
			Vector3[] points = new Vector3[n];
			Vector2[] covers = new Vector2[n];
			Color[] colours = new Color[n];
			List<int> indices = new List<int>(n);
			for (int t = 0; t < n; t += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					int i = lake.triangles[t + k];
					points[t + k] = lake.points[i].normalized * (1 + (lake.ground[i] + Lift) / radius);
					covers[t + k] = new Vector2(Mathf.Clamp01((lake.surface + ShoreBed - lake.ground[i]) / ShoreBed), 0);
					colours[t + k] = BedColours[Pick(i)];
				}
				FaceUp(indices, points, t, t + 1, t + 2);
			}
			Mesh mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave, vertices = points, uv2 = covers, colors = colours };
			mesh.SetTriangles(indices, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		/// Across a river at a station: level, and square to the way it runs
		private static Vector3 Across(RiverCourse river, int s)
		{
			Vector3 ahead = river.directions[Mathf.Min(s + 1, river.directions.Length - 1)] - river.directions[Mathf.Max(s - 1, 0)];
			return Vector3.Cross(river.directions[s], ahead).normalized;
		}

		/// A strip's triangles, each wound to face away from the planet's middle
		private static List<int> Strip(Vector3[] points, int rows, int across)
		{
			List<int> indices = new List<int>((rows - 1) * (across - 1) * 6);
			for (int i = 0; i < rows - 1; i++)
			{
				for (int j = 0; j < across - 1; j++)
				{
					int v = i * across + j;
					FaceUp(indices, points, v, v + 1, v + across);
					FaceUp(indices, points, v + 1, v + across + 1, v + across);
				}
			}
			return indices;
		}

		private static void FaceUp(List<int> indices, Vector3[] points, int a, int b, int c)
		{
			bool faces = Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), points[a]) >= 0;
			indices.Add(a);
			indices.Add(faces ? b : c);
			indices.Add(faces ? c : b);
		}

		/// One of the bed's colours for a point, the same every time
		private static int Pick(int seed)
		{
			uint hash = (uint)seed * 2654435761u;
			hash ^= hash >> 15;
			return (int)(hash % (uint)BedColours.Length);
		}
	}
}
