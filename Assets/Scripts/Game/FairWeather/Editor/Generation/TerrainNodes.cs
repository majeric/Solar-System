using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace FairWeather.Generation
{
	/// The terrain's shape: a sum of fields, each owned by something in the plan. Rolling hills everywhere (scaled per
	/// region, flat along the canal paths), peaks leaning on the walls, lake basins dug below the water level, the
	/// canal's bed, and level ground round the landing pad. Pure function of the plan and the settings.
	public class TerrainShape
	{
		private readonly FairWeatherPlan _plan;
		private readonly GenerationSettings.TerrainSettings _settings;
		private readonly List<(float s, float a, float radius, float height)> _hills = new();
		private readonly float _padS = RingSpace.SFromDegrees(180), _padA = -100;

		public TerrainShape(GenContext context)
		{
			_plan = context.Plan;
			_settings = context.Settings.terrain;
			var rng = new Random(context.Seed("Terrain.Height", "hills"));
			for (var i = 0; i < _settings.hillCount; i++)
			{
				var side = rng.Next(2) == 0 ? 1 : -1;
				_hills.Add(((float)rng.NextDouble() * RingSpace.Circumference, side * Lerp(rng, 70, 205),
					Lerp(rng, _settings.hillRadius.x, _settings.hillRadius.y), Lerp(rng, _settings.hillHeight.x, _settings.hillHeight.y)));
			}
		}

		private static float Lerp(Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

		private static float Smooth(float e0, float e1, float x)
		{
			var t = Mathf.Clamp01((x - e0) / (e1 - e0));
			return t * t * (3 - 2 * t);
		}

		private float HillScale(float s, float a)
		{
			float total = 0;
			for (var k = -1; k <= 1; k++)
			{
				var region = _plan.RegionAt(s + k * 60, a);
				total += region?.hills ?? 1;
			}

			return total / 3;
		}

		public float Height(float s, float a)
		{
			var abs = Mathf.Abs(a);

			// The canal and its paths are the fixed frame
			if (abs < RingSpace.CanalHalfWidth)
			{
				return -Mathf.Lerp(_settings.quayDrop, _settings.canalDepth, Smooth(RingSpace.CanalHalfWidth, 10, abs));
			}

			if (abs <= RingSpace.PathOuter)
			{
				return 0;
			}

			// Rolling hills
			float hills = 0;
			foreach (var (hs, ha, radius, height) in _hills)
			{
				var ds = RingSpace.Delta(s, hs);
				if (Mathf.Abs(ds) > radius * 3) continue;
				var d2 = ds * ds + (a - ha) * (a - ha);
				hills += height * Mathf.Exp(-d2 / (2 * radius * radius));
			}

			var h = Mathf.Min(hills, _settings.hillCap) * HillScale(s, a) * Smooth(_settings.flatTo, _settings.rollFrom, abs);

			// Peaks, leaning on the walls, with ridged crags
			foreach (var peak in _plan.Anchors(FairWeatherPlan.AnchorKind.Peak))
			{
				var d = RingSpace.Distance(s, a, peak.S, peak.axial);
				if (d >= peak.radius) continue;
				var t = d / peak.radius;
				var shape = (1 - t * t) * (1 - t * t);
				var n = Mathf.PerlinNoise((s + 1000) / _settings.cragScale, (a + 1000) / _settings.cragScale);
				var ridge = 1 - Mathf.Abs(2 * n - 1);
				var crag = 1 - _settings.cragStrength + _settings.cragStrength * ridge * 2;
				h += peak.height * shape * crag * Smooth(RingSpace.PathOuter, RingSpace.PathOuter + 25, abs);
			}

			// Lake basins, dug below the water level
			foreach (var lake in _plan.Anchors(FairWeatherPlan.AnchorKind.Lake))
			{
				var d = RingSpace.Distance(s, a, lake.S, lake.axial);
				if (d >= lake.radius * 1.6f) continue;
				var basin = -lake.height * (1 - Smooth(0.35f * lake.radius, lake.radius, d));
				h = Mathf.Lerp(h, basin, 1 - Smooth(lake.radius, lake.radius * 1.6f, d));
			}

			// Level ground round the landing pad
			var padD = RingSpace.Distance(s, a, _padS, _padA);
			h = Mathf.Lerp(h, 0, 1 - Smooth(_settings.padClearing, _settings.padClearing * 1.6f, padD));

			// Never below the floor at the walls (the wall's inner face stops at the floor)
			if (abs > 188) h = Mathf.Max(h, 0);
			return h;
		}
	}

	/// Level 2: the terrain's height, sampled onto the ring grid (about 2 m)
	public class TerrainHeightNode : GenNode
	{
		public override string Id => "Terrain.Height";
		public override int Level => 2;
		public override string Description => "Height of the ground: rolling hills, peaks, lake basins, the canal bed";

		public override string Fingerprint(GenContext context) =>
			JsonUtility.ToJson(context.Settings.terrain) + JsonUtility.ToJson(context.Plan);

		public override void Run(GenContext context, GenScope scope)
		{
			var shape = new TerrainShape(context);
			var grid = context.Store.Grid("height");
			foreach (var chunk in scope.Each())
			{
				for (var i = 0; i < RingGrid.VertsAlong; i++)
				{
					var s = RingGrid.S(chunk, i);
					for (var j = 0; j < RingGrid.VertsAcross; j++)
					{
						grid.Set(chunk, i, j, shape.Height(s, RingGrid.A(j)));
					}
				}
			}

			context.Store.SaveGrid("height");
		}
	}

	/// Level 2: fields derived from the height, for everything below: slope, water depth, the region
	public class TerrainFieldsNode : GenNode
	{
		public override string Id => "Terrain.Fields";
		public override int Level => 2;
		public override string Description => "Derived fields: slope, water depth, region";
		public override string[] Inputs => new[] { "Terrain.Height" };
		public override string Fingerprint(GenContext context) => JsonUtility.ToJson(context.Plan);

		public override void Run(GenContext context, GenScope scope)
		{
			var height = context.Store.Grid("height");
			var slope = context.Store.Grid("slope");
			var water = context.Store.Grid("water");
			var region = context.Store.Grid("region");
			foreach (var chunk in scope.Each())
			{
				for (var i = 0; i < RingGrid.VertsAlong; i++)
				{
					var s = RingGrid.S(chunk, i);
					for (var j = 0; j < RingGrid.VertsAcross; j++)
					{
						var a = RingGrid.A(j);
						var h = height.Get(chunk, i, j);
						var dS = (height.Sample(s + 1, a) - height.Sample(s - 1, a)) / 2;
						var dA = (height.Sample(s, a + 1) - height.Sample(s, a - 1)) / 2;
						slope.Set(chunk, i, j, Mathf.Atan(Mathf.Sqrt(dS * dS + dA * dA)) * Mathf.Rad2Deg);
						water.Set(chunk, i, j, Mathf.Max(0, RingSpace.WaterLevel - h));
						region.Set(chunk, i, j, context.Plan.RegionIndexAt(s, a));
					}
				}
			}

			context.Store.SaveGrid("slope");
			context.Store.SaveGrid("water");
			context.Store.SaveGrid("region");
		}
	}

	/// Level 2: the ground's surface, coloured by the fields (grass, dark grass by the walls, rock on steep slopes,
	/// shore sand, the paths and the canal bed), written as a colour grid. The ground's meshes are built from the
	/// height and colour grids when the scene loads (FairWeatherTerrain); this node rebuilds the chunks it changed.
	public class TerrainSurfaceNode : GenNode
	{
		public const string PrefabPath = "Assets/Prefabs/Fair Weather.prefab";
		private const string MaterialPath = GenStore.ConfigRoot + "/Terrain.mat";
		private const int Layer = 10;   // the ring's layer: walkable, and the ship's ground

		public override string Id => "Terrain.Surface";
		public override int Level => 2;
		public override string Description => "Ground colours from the fields; rebuilds the ground's chunks";
		public override string[] Inputs => new[] { "Terrain.Height", "Terrain.Fields" };
		public override string Fingerprint(GenContext context) => JsonUtility.ToJson(context.Settings.surface);

		public override void Run(GenContext context, GenScope scope)
		{
			var height = context.Store.Grid("height");
			var slope = context.Store.Grid("slope");
			var colour = context.Store.Grid("colour");
			var surface = context.Settings.surface;
			foreach (var chunk in scope.Each())
			{
				for (var i = 0; i < RingGrid.VertsAlong; i++)
				{
					var s = RingGrid.S(chunk, i);
					for (var j = 0; j < RingGrid.VertsAcross; j++)
					{
						var c = Colour(surface, s, RingGrid.A(j), height.Get(chunk, i, j), slope.Get(chunk, i, j));
						colour.Set(chunk, i, j, RingGrid.PackColour(c));
					}
				}
			}

			context.Store.SaveGrid("colour");
			EnsureTerrainObject();
			foreach (var terrain in Object.FindObjectsByType<FairWeatherTerrain>(FindObjectsSortMode.None))
			{
				terrain.Rebuild(scope.Everything ? null : scope.Each());
			}
		}

		private static Color Colour(GenerationSettings.SurfaceSettings surface, float s, float a, float h, float slope)
		{
			var abs = Mathf.Abs(a);
			if (abs < RingSpace.CanalHalfWidth) return surface.canalBed;
			if (abs <= RingSpace.PathOuter) return surface.path;

			var c = Color.Lerp(surface.grass, surface.darkGrass, Mathf.InverseLerp(160, 185, abs));
			c = Color.Lerp(c, surface.shore, 1 - Mathf.InverseLerp(RingSpace.WaterLevel - 0.2f, RingSpace.WaterLevel + 0.9f, h));
			c = Color.Lerp(c, surface.rock, Mathf.InverseLerp(surface.rockFrom, surface.rockFull, slope));
			var n = Mathf.PerlinNoise(s / 9 + 300, a / 9 + 300) * 2 - 1;
			c *= 1 + surface.variation * n;
			c.a = 1;
			return c;
		}

		/// The Terrain object in the Fair Weather prefab, pointing at the grids (set up once)
		private static void EnsureTerrainObject()
		{
			var heightAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(GenStore.Root + "/height.bytes");
			var colourAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(GenStore.Root + "/colour.bytes");
			var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
			if (!material)
			{
				material = new Material(Shader.Find("FairWeather/Terrain"));
				AssetDatabase.CreateAsset(material, MaterialPath);
			}

			var root = PrefabUtility.LoadPrefabContents(PrefabPath);
			try
			{
				var terrainObject = root.transform.Find("Terrain");
				if (!terrainObject)
				{
					terrainObject = new GameObject("Terrain") { layer = Layer }.transform;
					terrainObject.SetParent(root.transform, false);
				}

				var terrain = terrainObject.GetComponent<FairWeatherTerrain>() ?? terrainObject.gameObject.AddComponent<FairWeatherTerrain>();
				if (terrain.heightGrid == heightAsset && terrain.colourGrid == colourAsset && terrain.material == material) return;
				terrain.heightGrid = heightAsset;
				terrain.colourGrid = colourAsset;
				terrain.material = material;
				PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}
		}
	}
}
