using UnityEngine;

namespace Layout
{
	/// Pictures of the world layout for review, drawn from the lookup itself: every pixel asks WorldTriangles which
	/// triangle it falls in, so what shows is what the layers will read
	public static class LayoutPictures
	{
		private static readonly Color[] faceColours =
		{
			new Color(0.85f, 0.45f, 0.35f), new Color(0.90f, 0.70f, 0.35f), new Color(0.55f, 0.75f, 0.40f), new Color(0.35f, 0.65f, 0.75f),
			new Color(0.55f, 0.50f, 0.80f), new Color(0.80f, 0.45f, 0.65f), new Color(0.45f, 0.70f, 0.60f), new Color(0.70f, 0.65f, 0.50f),
		};

		/// The whole world on a coarse grid (longitude across, latitude up), beside a close-up of the planet's grid
		/// (600 divisions, about 16 m triangles) where four faces meet; saved as a PNG
		public static string Triangles(string path, int coarse = 7, int planet = 600, float closeUpMetres = 300, float radius = 6000)
		{
			const int height = 1024;
			Texture2D picture = new Texture2D(height * 3, height, TextureFormat.RGB24, false);

			WorldTriangles world = WorldTriangles.Grid(coarse);
			for (int y = 0; y < height; y++)
			{
				float latitude = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
				for (int x = 0; x < height * 2; x++)
				{
					float longitude = ((x + 0.5f) / (height * 2) - 0.5f) * 2 * Mathf.PI;
					Vector3 direction = new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), -Mathf.Cos(latitude) * Mathf.Cos(longitude));
					picture.SetPixel(x, y, Shade(world, coarse, direction, 0.04f));
				}
			}

			// The close-up looks straight down at the octahedron's corner on the equator (+x), where four faces meet
			WorldTriangles near = WorldTriangles.Grid(planet);
			float across = closeUpMetres / radius;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < height; x++)
				{
					float east = ((x + 0.5f) / height - 0.5f) * across;
					float north = ((y + 0.5f) / height - 0.5f) * across;
					Vector3 direction = new Vector3(1, north, east).normalized;
					picture.SetPixel(height * 2 + x, y, Shade(near, planet, direction, 0.025f));
				}
			}
			for (int y = 0; y < height; y++)
			{
				picture.SetPixel(height * 2, y, Color.white);
			}

			picture.Apply();
			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
			System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
			return $"{world.TriangleCount} coarse triangles, {near.TriangleCount} on the planet's grid; saved {path}";
		}

		/// The baked heights: the whole world (longitude across, latitude up) beside a close-up looking down on one place,
		/// coloured low (dark blue) to high (yellow) over the planet's whole range and shaded from the north-west, each
		/// pixel read through the height query. Returns a line for the log
		public static string Heights(string path, WorldHeights heights, Vector3 closeUpCentre, float closeUpMetres = 1500)
		{
			const int height = 1024;
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (float metres in heights.Metres)
			{
				low = Mathf.Min(low, metres);
				high = Mathf.Max(high, metres);
			}

			float[,] world = new float[height * 2, height];
			for (int y = 0; y < height; y++)
			{
				float latitude = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
				for (int x = 0; x < height * 2; x++)
				{
					float longitude = ((x + 0.5f) / (height * 2) - 0.5f) * 2 * Mathf.PI;
					world[x, y] = Sample(heights, new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), -Mathf.Cos(latitude) * Mathf.Cos(longitude)));
				}
			}

			// The close-up: a square on the ground round the centre, north up
			float radius = ((SphereGrid)heights.Grid).Radius;
			Vector3 up = closeUpCentre.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, up).sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, up).normalized : Vector3.right;
			Vector3 north = Vector3.Cross(up, east);
			float[,] near = new float[height, height];
			float nearLow = float.PositiveInfinity;
			float nearHigh = float.NegativeInfinity;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < height; x++)
				{
					float e = ((x + 0.5f) / height - 0.5f) * closeUpMetres / radius;
					float n = ((y + 0.5f) / height - 0.5f) * closeUpMetres / radius;
					near[x, y] = Sample(heights, up + east * e + north * n);
					nearLow = Mathf.Min(nearLow, near[x, y]);
					nearHigh = Mathf.Max(nearHigh, near[x, y]);
				}
			}

			Texture2D picture = new Texture2D(height * 3, height, TextureFormat.RGB24, false);
			float worldPixel = 2 * Mathf.PI * radius / (height * 2);
			Paint(picture, world, 0, low, high, worldPixel * 0.05f);
			Paint(picture, near, height * 2, nearLow, nearHigh, closeUpMetres / height);
			for (int y = 0; y < height; y++)
			{
				picture.SetPixel(height * 2, y, Color.white);
			}
			picture.Apply();
			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
			System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
			return $"world {low:F0} to {high:F0} m, close-up {nearLow:F1} to {nearHigh:F1} m over {closeUpMetres:F0} m; saved {path}";
		}

		/// A height map to look at: low (dark blue) to high (yellow) over its range, lit from the north-west with the
		/// relief exaggerated twenty times so a planet's hills show at a whole-world scale
		public static Texture2D Preview(WorldHeightMap map)
		{
			float[,] heights = new float[map.Width, map.Height];
			for (int y = 0; y < map.Height; y++)
			{
				for (int x = 0; x < map.Width; x++)
				{
					heights[x, y] = map.At(x, y);
				}
			}
			Texture2D picture = new Texture2D(map.Width, map.Height, TextureFormat.RGB24, false);
			Paint(picture, heights, 0, map.Low, map.High, map.PixelMetres * 0.05f);
			picture.Apply();
			return picture;
		}

		/// A direction's height (m), from the query
		private static float Sample(WorldHeights heights, Vector3 direction)
		{
			return heights.HeightAt(direction);
		}

		/// Heights into a panel: a dark-blue to yellow ramp from low to high, lit from the north-west
		private static void Paint(Texture2D picture, float[,] heights, int left, float low, float high, float pixelMetres)
		{
			Color[] ramp = { new Color(0.18f, 0.10f, 0.35f), new Color(0.15f, 0.40f, 0.55f), new Color(0.20f, 0.65f, 0.50f), new Color(0.70f, 0.80f, 0.30f), new Color(0.98f, 0.92f, 0.55f) };
			int width = heights.GetLength(0);
			int rows = heights.GetLength(1);
			Vector3 light = new Vector3(-1, 1, 1.2f).normalized;
			for (int y = 0; y < rows; y++)
			{
				for (int x = 0; x < width; x++)
				{
					float t = Mathf.InverseLerp(low, high, heights[x, y]) * (ramp.Length - 1);
					int k = Mathf.Min((int)t, ramp.Length - 2);
					Color colour = Color.Lerp(ramp[k], ramp[k + 1], t - k);
					float dx = heights[Mathf.Min(x + 1, width - 1), y] - heights[Mathf.Max(x - 1, 0), y];
					float dy = heights[x, Mathf.Min(y + 1, rows - 1)] - heights[x, Mathf.Max(y - 1, 0)];
					Vector3 normal = new Vector3(-dx, -dy, 2 * pixelMetres).normalized;
					float shade = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01(Vector3.Dot(normal, light)));
					picture.SetPixel(left + x, y, colour * shade);
				}
			}
		}

		/// A triangle's colour: its face's, lighter for the row's upright triangles, darker for the upside-down ones,
		/// with its edges drawn where a weight is near zero
		private static Color Shade(WorldTriangles world, int divisions, Vector3 direction, float edge)
		{
			int triangle = world.Locate(direction, out Vector3 weights);
			int steps = divisions + 1;
			int face = triangle / (steps * steps);
			int inFace = triangle % (steps * steps);
			int row = (int)Mathf.Sqrt(inFace);
			bool upright = (inFace - row * row) % 2 == 0;
			Color colour = faceColours[face] * (upright ? 1f : 0.82f);
			colour.a = 1;
			if (Mathf.Min(weights.x, Mathf.Min(weights.y, weights.z)) < edge)
			{
				colour = Color.Lerp(colour, new Color(0.15f, 0.15f, 0.18f), 0.8f);
			}
			return colour;
		}
	}
}
