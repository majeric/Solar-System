using UnityEngine;

namespace Layout
{
	/// Bakes a planet's world heights from its shape in the open scene, the way CelestialBodyGenerator makes its near
	/// mesh (GenerateTerrainMesh): the same grid, the same perturb pass on the directions, then heights at the moved
	/// directions (with the sites' terraces, without the old world's edits). Edit mode only; uses the GPU.
	public static class WorldHeightsBaker
	{
		private static readonly int PointsId = Shader.PropertyToID("points");
		private static readonly int NumPointsId = Shader.PropertyToID("numPoints");
		private static readonly int MaxStrengthId = Shader.PropertyToID("maxStrength");

		public const string Folder = "Assets/Generated/Layout";

		public static string PathFor(string body) => $"{Folder}/{body} Heights.bytes";

		/// The near mesh's resolution the game will give this body (the spawner's rule)
		public static int Divisions(CelestialBody body)
		{
			SolarSystemSpawner spawner = Object.FindFirstObjectByType<SolarSystemSpawner>();
			return spawner ? spawner.GetResolutionSettings(body.radius).lod0 : new CelestialBodyGenerator.ResolutionSettings().lod0;
		}

		public static CelestialBody Find(string bodyName)
		{
			foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			{
				if (body.bodyName == bodyName)
				{
					return body;
				}
			}
			throw new System.ArgumentException($"no body called {bodyName} in the open scene");
		}

		public static CelestialBodyShape ShapeOf(CelestialBody body)
		{
			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
			if (!placeholder || !placeholder.bodySettings || !placeholder.bodySettings.shape)
			{
				throw new System.ArgumentException($"{body.bodyName} has no shape to bake from");
			}
			return placeholder.bodySettings.shape;
		}

		public static WorldHeights Bake(string bodyName)
		{
			CelestialBody body = Find(bodyName);
			if (body.GetComponent<SpinHabitat>())
			{
				return StripHeightsBaker.Bake(bodyName);
			}
			return Bake(body, ShapeOf(body), Divisions(body));
		}

		public static WorldHeights Bake(CelestialBody body, CelestialBodyShape shape, int divisions)
		{
			SphereMesh sphere = new SphereMesh(divisions);
			Vector3[] corners = (Vector3[])sphere.Vertices.Clone();
			ComputeBuffer buffer = null;
			try
			{
				// The generator's warm-up: the first height pass now and then comes back all zeros (its Dummy)
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.zero });
				shape.CalculatePlannedHeights(buffer);

				ComputeHelper.CreateStructuredBuffer(ref buffer, corners);
				if (shape.perturbVertices && shape.perturbCompute)
				{
					float edgeLength = (corners[sphere.Triangles[0]] - corners[sphere.Triangles[1]]).magnitude;
					ComputeShader perturb = shape.perturbCompute;
					perturb.SetBuffer(0, PointsId, buffer);
					perturb.SetInt(NumPointsId, corners.Length);
					perturb.SetFloat(MaxStrengthId, shape.perturbStrength * edgeLength / 2);
					ComputeHelper.Run(perturb, corners.Length);
					buffer.GetData(corners);
				}
				float[] heights = shape.CalculatePlannedHeights(buffer);

				float[] metres = new float[heights.Length];
				for (int i = 0; i < heights.Length; i++)
				{
					metres[i] = (heights[i] - 1) * body.radius;
				}
				return new WorldHeights(body.bodyName, new SphereGrid(divisions, body.radius, corners), metres);
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
			}
		}

		/// Bake and save to Assets/Generated/Layout; returns a line for the log
		public static string BakeAndSave(string bodyName)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldHeights heights = Bake(bodyName);
			string path = PathFor(bodyName);
			System.IO.Directory.CreateDirectory(Folder);
			byte[] bytes = heights.ToBytes();
			System.IO.File.WriteAllBytes(path, bytes);
			UnityEditor.AssetDatabase.ImportAsset(path);
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (float metres in heights.Metres)
			{
				low = Mathf.Min(low, metres);
				high = Mathf.Max(high, metres);
			}
			string grid = heights.Grid is SphereGrid sphere ? $"{sphere.World.Divisions} divisions" : "a strip round the ring";
			return $"{bodyName}: {heights.Grid.CornerCount} corners at {grid}, heights {low:F1} to {high:F1} m, " +
			       $"{bytes.Length / 1048576f:F1} MB to {path} in {timer.ElapsedMilliseconds} ms";
		}

		public static string MapPathFor(string body) => $"{Folder}/{body} Height Map";

		/// The whole-world height map from the baked heights, saved beside them: a float EXR of metres (for Blender,
		/// GIMP and the like: one channel, red) and a shaded PNG to look at. Returns a line for the log
		public static string BakeHeightMap(string bodyName, int width = 4096)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldHeightMap map = WorldHeightMap.Build(Load(bodyName), width);
			long built = timer.ElapsedMilliseconds;

			Texture2D raw = new Texture2D(map.Width, map.Height, TextureFormat.RFloat, false, true);
			raw.SetPixelData(map.Metres, 0);
			raw.Apply();
			string exr = MapPathFor(bodyName) + ".exr";
			System.IO.File.WriteAllBytes(exr, raw.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat | Texture2D.EXRFlags.CompressZIP));
			Object.DestroyImmediate(raw);

			Texture2D preview = LayoutPictures.Preview(map);
			string png = MapPathFor(bodyName) + ".png";
			System.IO.File.WriteAllBytes(png, preview.EncodeToPNG());
			Object.DestroyImmediate(preview);

			UnityEditor.AssetDatabase.ImportAsset(exr);
			UnityEditor.AssetDatabase.ImportAsset(png);
			return $"{bodyName}: {map.Width} x {map.Height} height map, {map.PixelMetres:F1} m a pixel at the equator, {map.Low:F1} to {map.High:F1} m, " +
			       $"built in {built} ms; {new System.IO.FileInfo(exr).Length / 1048576f:F1} MB EXR and {new System.IO.FileInfo(png).Length / 1048576f:F1} MB PNG";
		}

		public static WorldHeights Load(string bodyName)
		{
			return WorldHeights.FromBytes(System.IO.File.ReadAllBytes(PathFor(bodyName)));
		}
	}
}
