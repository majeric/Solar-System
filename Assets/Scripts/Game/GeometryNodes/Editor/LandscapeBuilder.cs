using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;
using Debug = UnityEngine.Debug;

namespace Heliopause.GeometryNodes.Editor
{
	/// Builds the landscape test scene (Majeric, 2026-10-01): 4 x 4 Unity Terrain tiles over LandscapeMap's kilometre,
	/// painted by biome with dappled colour layers (code-made, Humble Abode's look), the sea and the lake, a sun and a
	/// camera. Graphs then decorate it (the Landscape graph and its biome and city graphs). Built in its own scene
	/// beside whatever is open, saved, and closed again.
	public static class LandscapeBuilder
	{
		private static readonly int DappleId = Shader.PropertyToID("_Dapple");
		private static readonly int DotHueId = Shader.PropertyToID("_DotHue");
		private static readonly int DotShadeId = Shader.PropertyToID("_DotShade");
		private static readonly int DotSizeId = Shader.PropertyToID("_DotSize");
		private static readonly int GlossinessId = Shader.PropertyToID("_Smoothness");
		private static readonly int HighMapId = Shader.PropertyToID("_HighMap");
		private static readonly int LowMapId = Shader.PropertyToID("_LowMap");
		private static readonly int MapSizeId = Shader.PropertyToID("_MapSize");
		private static readonly int MaxHeightId = Shader.PropertyToID("_MaxHeight");
		private static readonly int MinHeightId = Shader.PropertyToID("_MinHeight");
		private static readonly int NoiseTexId = Shader.PropertyToID("_NoiseTex");
		private static readonly int RowSpacingId = Shader.PropertyToID("_RowSpacing");

		public const string Folder = "Assets/GeometryNodes/Landscape";
		public const string ScenePath = Folder + "/Landscape.unity";
		public const int Tiles = 4;
		public const float TileSize = LandscapeMap.Size / Tiles;
		public const float MinHeight = -40;
		public const float HeightRange = 300;
		private const int HeightResolution = 129;
		private const int SplatResolution = 128;

		[MenuItem("Tools/Geometry Nodes/Build Landscape Scene")]
		public static void BuildFromMenu() => Debug.Log(Build());

		public static string Build()
		{
			// Where the time goes (Majeric, 2026-10-02): each phase timed, and what was written against what was kept
			Stopwatch watch = Stopwatch.StartNew();
			List<string> phases = new List<string>();
			void Lap(string phase)
			{
				phases.Add($"{phase} {watch.Elapsed.TotalSeconds:0.0} s");
				watch.Restart();
			}

			GeometryNodesExamples.GraphsWritten = GeometryNodesExamples.GraphsUnchanged = 0;
			GeometryBaking.MeshesWritten = GeometryBaking.MeshesKept = 0;
			GroupResultCache.ResetCounts();
			int tilesWritten = 0;
			Directory.CreateDirectory(Folder + "/Terrain");
			TerrainLayer[] layers = Layers();
			// Built beside whatever is open, then closed. When it is the only scene open (someone walking it), or the
			// editor holds just an empty untitled one, it is built in place instead and left open.
			Scene open = SceneManager.GetSceneByPath(ScenePath);
			Scene active = SceneManager.GetActiveScene();
			bool alone = SceneManager.sceneCount == 1 && (open.isLoaded || string.IsNullOrEmpty(active.path) && !active.isDirty);
			if (!alone && open.isLoaded)
			{
				EditorSceneManager.CloseScene(open, true);
			}
			Scene previous = SceneManager.GetActiveScene();
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, alone ? NewSceneMode.Single : NewSceneMode.Additive);
			SceneManager.SetActiveScene(scene);
			// The whole landscape is one evaluation, more than the editor's usual 20 s allows: building it is a
			// deliberate long job, so it gets a bounded 120 s, and it is baked so opening the scene evaluates nothing
			double budget = GraphEvaluator.DefaultBudgetSeconds;
			GraphEvaluator.DefaultBudgetSeconds = 120;
			string status;
			try
			{
				Light sun = new GameObject("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.1f;
				sun.color = new Color(1f, 0.96f, 0.88f);
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(38, -35, 0);
				Camera cam = new GameObject("Main Camera").AddComponent<Camera>();
				cam.tag = "MainCamera";
				cam.farClipPlane = 4000;
				cam.transform.position = new Vector3(500, 420, -380);
				cam.transform.LookAt(new Vector3(500, 30, 480));
				RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;

				Material groundMaterial = GroundMaterial();
				Lap("ground maps and layers");
				Transform ground = new GameObject("Terrain").transform;
				Terrain[,] terrains = new Terrain[Tiles, Tiles];
				// The world the graphs cast onto: the terrain's heights. Groups whose results are kept between builds
				// (GroupResultCache) are only reused on the same ground.
				using MD5 world = MD5.Create();
				for (int tz = 0; tz < Tiles; tz++)
				{
					for (int tx = 0; tx < Tiles; tx++)
				{
					// Saved before it's filled: the painting's splat maps are the asset's own sub-assets, and filled
					// first they were lost on saving (every tile came out its first layer). Kept, unwritten, when it
					// would come out the same.
					string path = $"{Folder}/Terrain/Tile {tx} {tz}.asset";
					TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
					if (data == null)
					{
						data = new TerrainData { heightmapResolution = HeightResolution, alphamapResolution = SplatResolution };
						AssetDatabase.CreateAsset(data, path);
					}

					if (FillTile(data, tx, tz, layers, world))
					{
						EditorUtility.SetDirty(data);
						tilesWritten++;
					}

					Terrain terrain = Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();
					terrain.name = $"Tile {tx} {tz}";
					terrain.transform.SetParent(ground, false);
					terrain.transform.position = new Vector3(tx * TileSize, MinHeight, tz * TileSize);
					// Lague's dappled ground: the landscape's own terrain shader (a plain surface shader, so not instanced)
					terrain.drawInstanced = false;
					terrain.materialTemplate = groundMaterial;
					terrains[tx, tz] = terrain;
				}
				}

				for (int tz = 0; tz < Tiles; tz++)
				{
					for (int tx = 0; tx < Tiles; tx++)
				{
					terrains[tx, tz].SetNeighbors(tx > 0 ? terrains[tx - 1, tz] : null, tz < Tiles - 1 ? terrains[tx, tz + 1] : null,
						tx < Tiles - 1 ? terrains[tx + 1, tz] : null, tz > 0 ? terrains[tx, tz - 1] : null);
				}
				}

				world.TransformFinalBlock(System.Array.Empty<byte>(), 0, 0);
				Lap($"terrain ({tilesWritten} of {Tiles * Tiles} tiles written)");

				// Water: the sea to the south (past the map's edge too) and the lake at its level
				Material water = WaterMaterial();
				Water("Sea", new Vector3(500, LandscapeMap.SeaLevel, 60), new Vector3(1600, 1, 560), water);
				Water("Lake", new Vector3(LandscapeMap.LakeCentre.x, LandscapeMap.LakeLevel, LandscapeMap.LakeCentre.y), Vector3.one * LandscapeMap.LakeRadius * 3, water);

				// The Landscape graph and the biome graphs it loads, drawn with GPU instancing (thousands of plants
				// share a few meshes)
				// The graphs cast onto the terrain just made: the physics scene only sees new colliders once synced
				// (auto sync is off), and without it whole places came out empty
				Physics.SyncTransforms();
				GeometryGraph top = LandscapeGraphs.CreateAll();
				Lap($"graphs ({GeometryNodesExamples.GraphsWritten} written, {GeometryNodesExamples.GraphsUnchanged} unchanged)");
				GameObject graphs = new GameObject("Graphs");
				graphs.SetActive(false);
				GeometryGraphRenderer renderer = graphs.AddComponent<GeometryGraphRenderer>();
				// Off until baked: switched on with no bake it evaluates the whole landscape at once (68 s), only for
				// the bake to evaluate it again
				renderer.enabled = false;
				renderer.graph = top;
				renderer.colliders = false;
				// Walkable: buildings, landmarks and paths get mesh colliders (the graphs' own boxes stay off)
				renderer.objectColliders = true;
				renderer.realiseInstances = false;
				renderer.gpuInstancing = true;
				// Too big to rebuild live (about 30 s): an out-of-date bake stays on show until it's baked again
				renderer.keepBakeWhenStale = true;
				// Slots: plain, dappled plants, earthen stucco (LandscapeGraphs.PlainMaterial...)
				renderer.materials = new List<Material> { StructureMaterial(), DappledMaterial("Plants", 0.3f, 0.14f, 0.05f, 0.18f), DappledMaterial("Earth", 0.16f, 0.1f, 0.015f, 0.14f) };
				graphs.SetActive(true);
				// The time of day (LandscapeDayNight on the sun): the sun's path, and at night lit windows and the lamps on
				LandscapeDayNight dayNight = sun.gameObject.AddComponent<LandscapeDayNight>();
				dayNight.lamps = graphs.transform;
				AddPlayer();
				EditorSceneManager.SaveScene(scene, ScenePath);
				Lap("scene set up and saved");
				// Places and biomes whose graphs, inputs, context, ground and code are as last time are read back from
				// the group cache instead of evaluated (only rebuild what changed)
				GroupResultCache.WorldKey = System.BitConverter.ToString(world.Hash);
				GeometryBaking.Bake(renderer);
				renderer.enabled = true;
				status = renderer.Status;
				Lap($"bake (groups: {GroupResultCache.Hits} reused, {GroupResultCache.Stores} evaluated and kept, {GroupResultCache.Misses - GroupResultCache.Stores} evaluated; " +
					$"meshes: {GeometryBaking.MeshesWritten} written, {GeometryBaking.MeshesKept} kept)");
				EditorSceneManager.SaveScene(scene, ScenePath);
				Lap("scene saved");
			}
			finally
			{
				GroupResultCache.WorldKey = null;
				GraphEvaluator.DefaultBudgetSeconds = budget;
				if (!alone)
				{
					if (previous.IsValid() && previous.isLoaded)
					{
						SceneManager.SetActiveScene(previous);
					}
					EditorSceneManager.CloseScene(scene, true);
				}
			}

			AssetDatabase.SaveAssets();
			Lap("assets saved");
			return $"built {ScenePath}: {Tiles * Tiles} terrain tiles, {LandscapeMap.BiomeCount} biome layers; graphs: {status}\ntimes: {string.Join("; ", phases)}";
		}

		/// Where the player starts: on the city's south-west spoke, looking up it to the needle
		public static readonly Vector2 PlayerStart = new(420, 250);

		/// Puts a capsule walker in the saved landscape scene (no rebuild), standing at PlayerStart
		[MenuItem("Tools/Geometry Nodes/Put Walker in Landscape Scene")]
		public static string PutPlayer()
		{
			Scene open = SceneManager.GetSceneByPath(ScenePath);
			Scene scene = open.isLoaded ? open : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
			Scene previous = SceneManager.GetActiveScene();
			SceneManager.SetActiveScene(scene);
			try
			{
				AddPlayer();
				EditorSceneManager.SaveScene(scene);
			}
			finally
			{
				if (previous.IsValid() && previous.isLoaded && previous != scene)
				{
					SceneManager.SetActiveScene(previous);
				}
				if (!open.isLoaded)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
			}

			return $"walker at {PlayerStart} in {ScenePath}";
		}

		/// A capsule walker (CapsuleWalker: plain gravity, WASD and the mouse) in the active scene, replacing any there,
		/// its camera taking over from the scene's own
		private static void AddPlayer()
		{
			foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
			{
				if (root.name == "Player" || root.name == "Walker")
				{
					Object.DestroyImmediate(root);
				}
				else if (root.name == "Main Camera")
				{
					root.SetActive(false);
				}
			}

			GameObject walker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
			walker.name = "Walker";
			Object.DestroyImmediate(walker.GetComponent<Collider>());
			CharacterController body = walker.AddComponent<CharacterController>();
			body.height = 1.8f;
			body.radius = 0.35f;
			walker.transform.localScale = new Vector3(0.7f, 0.9f, 0.7f);
			Camera eye = new GameObject("Eye").AddComponent<Camera>();
			eye.tag = "MainCamera";
			eye.nearClipPlane = 0.1f;
			eye.farClipPlane = 4000;
			eye.gameObject.AddComponent<AudioListener>();
			eye.transform.SetParent(walker.transform, false);
			eye.transform.localPosition = new Vector3(0, 0.75f, 0);
			walker.AddComponent<CapsuleWalker>();
			Vector2 city = LandscapeMap.CityCentre;
			walker.transform.position = new Vector3(PlayerStart.x, LandscapeMap.Height(PlayerStart.x, PlayerStart.y) + 1.5f, PlayerStart.y);
			walker.transform.rotation = Quaternion.LookRotation(new Vector3(city.x - PlayerStart.x, 0, city.y - PlayerStart.y));
		}

		/// The ground's material: LandscapeTerrain.shader with the map's dapple colours (LandscapeMap.Palette over the
		/// whole kilometre, a texel a metre, softened over a few metres at the borders) and Humble Abode's noise texture
		private static Material GroundMaterial()
		{
			const int size = 1024;
			Color[] low = new Color[size * size];
			Color[] high = new Color[size * size];
			for (int j = 0; j < size; j++)
			{
				for (int i = 0; i < size; i++)
			{
				float x = (i + 0.5f) / size * LandscapeMap.Size;
				float z = (j + 0.5f) / size * LandscapeMap.Size;
				LandscapeMap.Palette(x, z, out Color l, out Color h, out float rows, out bool alongX);
				low[j * size + i] = new Color(l.r, l.g, l.b, rows);
				// Alpha marks fields sharply (it isn't softened): 0 none, 0.5 rows along z, 1 along x
				high[j * size + i] = new Color(h.r, h.g, h.b, rows > 0 ? alongX ? 1 : 0.5f : 0);
			}
			}

			// Borders blend over about 15 m (the plants mingle over a similar width: LandscapeMap.AtScattered)
			Soften(low, size, 7);
			Soften(high, size, 7, false);
			string lowPath = Folder + "/Terrain/Ground Low.png";
			string highPath = Folder + "/Terrain/Ground High.png";
			SaveMap(low, size, lowPath);
			SaveMap(high, size, highPath);

			string path = Folder + "/Terrain/Landscape Ground.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				material = new Material(Shader.Find("GeometryNodes/Landscape Terrain"));
				AssetDatabase.CreateAsset(material, path);
			}

			material.shader = Shader.Find("GeometryNodes/Landscape Terrain");
			material.SetTexture(LowMapId, AssetDatabase.LoadAssetAtPath<Texture2D>(lowPath));
			material.SetTexture(HighMapId, AssetDatabase.LoadAssetAtPath<Texture2D>(highPath));
			material.SetTexture(NoiseTexId, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Celestial Body/Textures/Earth Noise.psd"));
			material.SetFloat(MapSizeId, LandscapeMap.Size);
			material.SetFloat(RowSpacingId, LandscapeMap.RowSpacing);
			material.SetFloat(MinHeightId, MinHeight);
			material.SetFloat(MaxHeightId, MinHeight + HeightRange);
			EditorUtility.SetDirty(material);
			return material;
		}

		/// The buildings' material (LandscapeStructure.shader: vertex colours, glossy glass, windows lit at night)
		private static Material StructureMaterial()
		{
			string path = $"{Folder}/Terrain/Landscape Structure.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				material = new Material(Shader.Find("GeometryNodes/Landscape Structure"));
				AssetDatabase.CreateAsset(material, path);
			}

			material.shader = Shader.Find("GeometryNodes/Landscape Structure");
			material.enableInstancing = true;
			EditorUtility.SetDirty(material);
			return material;
		}

		/// A Dappled.shader material for the graphs' surfaces: circle cell size (m), the circles' shade and hue shifts,
		/// and the noise dapple's strength
		private static Material DappledMaterial(string name, float dotSize, float shade, float hue, float dapple)
		{
			string path = $"{Folder}/Terrain/Landscape {name}.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				material = new Material(Shader.Find("GeometryNodes/Dappled"));
				AssetDatabase.CreateAsset(material, path);
			}

			material.shader = Shader.Find("GeometryNodes/Dappled");
			material.enableInstancing = true;
			material.SetTexture(NoiseTexId, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Celestial Body/Textures/Earth Noise.psd"));
			material.SetFloat(DotSizeId, dotSize);
			material.SetFloat(DotShadeId, shade);
			material.SetFloat(DotHueId, hue);
			material.SetFloat(DappleId, dapple);
			EditorUtility.SetDirty(material);
			return material;
		}

		/// A box blur of radius r texels, in place (colour only when alpha is false: rows' direction stays sharp)
		private static void Soften(Color[] map, int size, int r, bool alpha = true)
		{
			Color[] copy = (Color[])map.Clone();
			for (int pass = 0; pass < 2; pass++)
			{
				Color[] from = pass == 0 ? copy : map;
				Color[] to = pass == 0 ? map : copy;
				for (int j = 0; j < size; j++)
				{
					for (int i = 0; i < size; i++)
				{
					Color sum = Color.clear;
					int n = 0;
					for (int k = -r; k <= r; k++)
					{
						int ii = pass == 0 ? Mathf.Clamp(i + k, 0, size - 1) : i;
						int jj = pass == 0 ? j : Mathf.Clamp(j + k, 0, size - 1);
						sum += from[jj * size + ii];
						n++;
					}

					Color c = sum / n;
					if (!alpha)
					{
						c.a = from[j * size + i].a;
					}
					to[j * size + i] = c;
				}
				}
			}

			System.Array.Copy(copy, map, map.Length);
		}

		/// Writes bytes to path unless it holds them already (then nothing is re-imported); true when written
		private static bool WriteIfChanged(string path, byte[] bytes)
		{
			if (File.Exists(path) && new FileInfo(path).Length == bytes.Length && System.MemoryExtensions.SequenceEqual(new System.ReadOnlySpan<byte>(File.ReadAllBytes(path)), bytes))
			{
				return false;
			}
			File.WriteAllBytes(path, bytes);
			return true;
		}

		/// A colour map as a PNG asset: uncompressed, clamped, bilinear, colours in sRGB
		private static void SaveMap(Color[] pixels, int size, string path)
		{
			Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
			tex.SetPixels(pixels);
			byte[] png = tex.EncodeToPNG();
			Object.DestroyImmediate(tex);
			if (!WriteIfChanged(path, png))
			{
				return;
			}
			AssetDatabase.ImportAsset(path);
			TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
			importer.textureCompression = TextureImporterCompression.Uncompressed;
			importer.wrapMode = TextureWrapMode.Clamp;
			importer.mipmapEnabled = false;
			importer.alphaIsTransparency = false;
			importer.SaveAndReimport();
		}

		/// One tile's heights and its biome painting, written only where they differ from what data holds (false when
		/// it's unchanged); its heights also go into world, the hash of the ground the graphs cast onto
		private static bool FillTile(TerrainData data, int tx, int tz, TerrainLayer[] layers, HashAlgorithm world)
		{
			float[,] heights = new float[HeightResolution, HeightResolution];
			byte[] bytes = new byte[HeightResolution * HeightResolution * 4];
			for (int z = 0; z < HeightResolution; z++)
			{
				for (int x = 0; x < HeightResolution; x++)
			{
				float wx = tx * TileSize + x / (float)(HeightResolution - 1) * TileSize;
				float wz = tz * TileSize + z / (float)(HeightResolution - 1) * TileSize;
				heights[z, x] = Mathf.Clamp01((LandscapeMap.Height(wx, wz) - MinHeight) / HeightRange);
			}
			}

			System.Buffer.BlockCopy(heights, 0, bytes, 0, bytes.Length);
			world.TransformBlock(bytes, 0, bytes.Length, null, 0);
			// Biomes blend over about 10 m at their borders (LandscapeMap.SplatBlend), as the plants mingle
			float[,,] splat = LandscapeMap.SplatWeights(tx * TileSize, tz * TileSize, TileSize, SplatResolution);

			Vector3 size = new Vector3(TileSize, HeightRange, TileSize);
			if (data.heightmapResolution == HeightResolution && data.alphamapResolution == SplatResolution && data.size == size
				&& Same(data.terrainLayers, layers) && Same(data.GetHeights(0, 0, HeightResolution, HeightResolution), heights, 2e-5f)
				&& Same(data.GetAlphamaps(0, 0, SplatResolution, SplatResolution), splat, 0.01f))
			{
				return false;
			}

			if (data.heightmapResolution != HeightResolution)
			{
				data.heightmapResolution = HeightResolution;
			}
			if (data.alphamapResolution != SplatResolution)
			{
				data.alphamapResolution = SplatResolution;
			}
			data.size = size;
			data.SetHeights(0, 0, heights);
			data.terrainLayers = layers;
			data.SetAlphamaps(0, 0, splat);
			return true;
		}

		/// Whether two arrays of the same shape hold the same values: floats within tolerance (a terrain keeps heights
		/// as 16-bit and splat weights as 8-bit values), anything else equal
		private static bool Same(System.Array a, System.Array b, float tolerance = 0)
		{
			if (a == null || b == null || a.Length != b.Length || a.Rank != b.Rank)
			{
				return false;
			}
			for (int d = 0; d < a.Rank; d++)
			{
				if (a.GetLength(d) != b.GetLength(d))
				{
					return false;
				}
			}
			if (a.GetType().GetElementType() == typeof(float) && b.GetType().GetElementType() == typeof(float))
			{
				float[] fa = new float[a.Length];
				float[] fb = new float[b.Length];
				System.Buffer.BlockCopy(a, 0, fa, 0, fa.Length * 4);
				System.Buffer.BlockCopy(b, 0, fb, 0, fb.Length * 4);
				for (int i = 0; i < fa.Length; i++)
				{
					if (Mathf.Abs(fa[i] - fb[i]) > tolerance)
					{
						return false;
					}
				}
				return true;
			}

			IEnumerator ea = a.GetEnumerator();
			IEnumerator eb = b.GetEnumerator();
			while (ea.MoveNext() && eb.MoveNext())
			{
				if (!Equals(ea.Current, eb.Current))
				{
					return false;
				}
			}
			return true;
		}

		/// A layer per biome: its colour dappled by noise at two scales (Humble Abode's organic look), made in code
		private static TerrainLayer[] Layers()
		{
			TerrainLayer[] layers = new TerrainLayer[LandscapeMap.BiomeCount];
			for (int b = 0; b < layers.Length; b++)
			{
				string name = ((LandscapeMap.Biome)b).ToString();
				string texturePath = $"{Folder}/Terrain/{name}.png";
				Color colour = LandscapeMap.Ground[b];
				const int size = 64;
				Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, true);
				for (int y = 0; y < size; y++)
				{
					for (int x = 0; x < size; x++)
				{
					// Tiling noise: sampled on a torus so the texture repeats seamlessly
					float u = x / (float)size * Mathf.PI * 2;
					float v = y / (float)size * Mathf.PI * 2;
					Vector3 p = new Vector3(Mathf.Cos(u), Mathf.Sin(u), Mathf.Cos(v) + Mathf.Sin(v) * 0.5f) * 2.2f + new Vector3(b * 7, 0, 0);
					float dapple = 0.86f + 0.28f * Noise.Fractal(p, 3, 0.55f) + 0.06f * (GeoRandom.Value(x + y * size, b) - 0.5f);
					texture.SetPixel(x, y, colour * dapple);
				}
				}

				texture.Apply();
				byte[] png = texture.EncodeToPNG();
				Object.DestroyImmediate(texture);
				if (WriteIfChanged(texturePath, png))
				{
					AssetDatabase.ImportAsset(texturePath);
				}
				string layerPath = $"{Folder}/Terrain/{name}.terrainlayer";
				TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
				if (layer == null)
				{
					layer = new TerrainLayer();
					AssetDatabase.CreateAsset(layer, layerPath);
				}

				layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
				layer.tileSize = new Vector2(9, 9);
				layer.smoothness = b is (int)LandscapeMap.Biome.Ice ? 0.4f : 0;
				EditorUtility.SetDirty(layer);
				layers[b] = layer;
			}

			return layers;
		}

		private static Material WaterMaterial()
		{
			string path = $"{Folder}/Water.mat";
			Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (m != null)
			{
				return m;
			}
			m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.16f, 0.34f, 0.46f) };
			m.SetFloat(GlossinessId, 0.85f);
			AssetDatabase.CreateAsset(m, path);
			return m;
		}

		private static void Water(string name, Vector3 centre, Vector3 size, Material material)
		{
			GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
			go.name = name;
			Object.DestroyImmediate(go.GetComponent<Collider>());
			go.transform.position = centre;
			go.transform.rotation = Quaternion.Euler(90, 0, 0);
			go.transform.localScale = new Vector3(size.x, size.z, 1);
			go.GetComponent<MeshRenderer>().sharedMaterial = material;
		}

		/// Renders the landscape scene from eye towards look into a PNG (opens it beside what's open, closes it after)
		public static void Render(string png, Vector3 eye, Vector3 look, int width = 1600, int height = 900)
		{
			Scene already = SceneManager.GetSceneByPath(ScenePath);
			Scene scene = already.isLoaded ? already : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
			// Other open scenes (the examples sit over the same ground) are hidden for the render and put back after
			List<GameObject> hidden = new List<GameObject>();
			for (int i = 0; i < SceneManager.sceneCount; i++)
			{
				Scene other = SceneManager.GetSceneAt(i);
				if (other == scene || !other.isLoaded)
				{
					continue;
				}
				foreach (GameObject root in other.GetRootGameObjects())
				{
					if (!root.activeSelf)
					{
						continue;
					}
					root.SetActive(false);
					hidden.Add(root);
				}
			}

			try
			{
				GameObject go = new GameObject("Render Camera");
				SceneManager.MoveGameObjectToScene(go, scene);
				Camera cam = go.AddComponent<Camera>();
				cam.scene = scene;
				cam.farClipPlane = 4000;
				cam.fieldOfView = 50;
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
				go.transform.position = eye;
				go.transform.LookAt(look);
				RenderTexture rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				cam.Render();
				Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
				RenderTexture.active = rt;
				tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
				tex.Apply();
				RenderTexture.active = null;
				Directory.CreateDirectory(Path.GetDirectoryName(png) ?? ".");
				File.WriteAllBytes(png, tex.EncodeToPNG());
				cam.targetTexture = null;
				Object.DestroyImmediate(tex);
				Object.DestroyImmediate(rt);
				Object.DestroyImmediate(go);
			}
			finally
			{
				foreach (GameObject root in hidden)
				{
					if (root)
					{
						root.SetActive(true);
					}
				}
				if (!already.isLoaded)
				{
					EditorSceneManager.CloseScene(scene, true);
				}
			}
		}
	}
}
