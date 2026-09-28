using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace FairWeather.Generation
{
	/// The terrain's shape: a sum of fields, each owned by the land use. Rolling hills everywhere, scaled by each
	/// cell's use and blended softly across cell borders (flat farmland and city, rolling woods); mountains of a few
	/// summits leaning on the walls, ridged and cragged, with a gully for their falls; lake basins with wandering
	/// shores and sometimes an island, dug below the water level; the canal's bed; level clearings for the landing
	/// pads. Pure function of the land use and the settings.
	public class TerrainShape
	{
		private readonly LandUse _land;
		private readonly CellLookup _cells;
		private readonly GenerationSettings.TerrainSettings _settings;
		private readonly float[] _roll;
		private readonly List<(float s, float a, float radius, float height)> _hills = new();
		private readonly List<(float s, float a, float radius, float height, float stretch)> _summits = new();
		private readonly List<(float s, float a, float radius)> _islands = new();
		private readonly List<int> _ids = new();
		private readonly List<float> _weights = new();

		public TerrainShape(GenContext context, LandUse land)
		{
			_land = land;
			_cells = new CellLookup(land);
			_settings = context.Settings.terrain;
			_roll = new float[Enum.GetValues(typeof(LandUse.Use)).Length];
			for (var u = 0; u < _roll.Length; u++) _roll[u] = _settings.Roll((LandUse.Use)u);

			var rng = new Random(context.Seed("Terrain.Height", "hills"));
			for (var i = 0; i < _settings.hillCount; i++)
			{
				var side = rng.Next(2) == 0 ? 1 : -1;
				_hills.Add(((float)rng.NextDouble() * RingSpace.Circumference, side * Lerp(rng, 70, 205),
					Lerp(rng, _settings.hillRadius.x, _settings.hillRadius.y), Lerp(rng, _settings.hillHeight.x, _settings.hillHeight.y)));
			}

			// Each massif: its main summit and two lower ones along the wall, so it reads as a range, not a cone
			for (var k = 0; k < land.peaks.Count; k++)
			{
				var peak = land.peaks[k];
				var side = Mathf.Sign(peak.a);
				var prng = new Random(context.Seed("Terrain.Height", "peak" + k));
				_summits.Add((peak.s, peak.a, peak.radius, peak.height, peak.stretch));
				foreach (var along in new[] { -1, 1 })
				{
					var offset = along * peak.radius * peak.stretch * Lerp(prng, 0.45f, 0.7f);
					var inward = Lerp(prng, 0, 0.2f) * peak.radius;
					_summits.Add((RingSpace.Wrap(peak.s + offset), peak.a - side * inward, peak.radius * Lerp(prng, 0.55f, 0.75f),
						peak.height * Lerp(prng, 0.45f, 0.7f), peak.stretch * 0.8f));
				}
			}

			// An island in some of the larger lakes
			for (var k = 0; k < land.lakes.Count; k++)
			{
				var lake = land.lakes[k];
				var lrng = new Random(context.Seed("Terrain.Height", "lake" + k));
				if (lake.radius < 42 || lrng.NextDouble() > _settings.islandChance) continue;
				var angle = (float)lrng.NextDouble() * Mathf.PI * 2;
				var r = lake.radius * Lerp(lrng, 0.1f, 0.35f);
				_islands.Add((RingSpace.Wrap(lake.s + Mathf.Cos(angle) * r * lake.stretch), lake.a + Mathf.Sin(angle) * r, lake.radius * Lerp(lrng, 0.16f, 0.26f)));
			}
		}

		private static float Lerp(Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

		private static float Smooth(float e0, float e1, float x)
		{
			var t = Mathf.Clamp01((x - e0) / (e1 - e0));
			return t * t * (3 - 2 * t);
		}

		/// How much the ground rolls here: each cell's use, blended across the borders
		public float Roll(float s, float a)
		{
			_cells.Weights(s, a, _settings.blendWidth, _ids, _weights);
			float total = 0, sum = 0;
			for (var k = 0; k < _ids.Count; k++)
			{
				total += _weights[k] * _roll[(int)_land.cells[_ids[k]].use];
				sum += _weights[k];
			}

			return sum > 0 ? total / sum : 1;
		}

		/// A lake's shore wanders: its radius varies with the angle round it
		public static float Shore(LandUse.Place lake, float ds, float da, int k)
		{
			var angle = Mathf.Atan2(da, ds);
			var n = Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + k * 7.1f + 20, Mathf.Sin(angle) * 1.3f + k * 3.7f + 20);
			return lake.radius * (0.8f + 0.4f * n);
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

			// Rolling hills, by use
			float hills = 0;
			foreach (var (hs, ha, radius, height) in _hills)
			{
				var ds = RingSpace.Delta(s, hs);
				if (Mathf.Abs(ds) > radius * 3) continue;
				var d2 = ds * ds + (a - ha) * (a - ha);
				hills += height * Mathf.Exp(-d2 / (2 * radius * radius));
			}

			var h = Mathf.Min(hills, _settings.hillCap) * Roll(s, a) * Smooth(_settings.flatTo, _settings.rollFrom, abs);

			// Foothills: a broad low skirt round each massif, so it rises out of the land rather than sitting on it
			foreach (var peak in _land.peaks)
			{
				var ds = RingSpace.Delta(s, peak.s);
				var reach = peak.radius * peak.stretch * 2.2f;
				if (Mathf.Abs(ds) > reach) continue;
				ds /= peak.stretch;
				var d2 = ds * ds + (a - peak.a) * (a - peak.a);
				h += peak.height * _settings.foothills * Mathf.Exp(-d2 / (2 * peak.radius * peak.radius * 0.8f)) * Smooth(RingSpace.PathOuter, RingSpace.PathOuter + 30, abs);
			}

			// Mountains: the highest of the massif's summits, with ridged crags on the upper faces
			float mountain = 0;
			foreach (var (ps, pa, radius, height, stretch) in _summits)
			{
				var ds = RingSpace.Delta(s, ps);
				if (Mathf.Abs(ds) >= radius * stretch) continue;
				ds /= stretch;
				var d = Mathf.Sqrt(ds * ds + (a - pa) * (a - pa));
				if (d >= radius) continue;
				var t = d / radius;
				var shape = (1 - t * t) * (1 - t * t);
				mountain = Mathf.Max(mountain, height * shape);
			}

			if (mountain > 0)
			{
				var n = Mathf.PerlinNoise((s + 1000) / _settings.cragScale, (a + 1000) / _settings.cragScale);
				var ridge = 1 - Mathf.Abs(2 * n - 1);
				var upper = Mathf.InverseLerp(8, 30, mountain);
				var crag = 1 + _settings.cragStrength * upper * (ridge * 2 - 1);
				h = Mathf.Max(h, h * 0.5f + mountain * crag * Smooth(RingSpace.PathOuter, RingSpace.PathOuter + 25, abs));
			}

			// The falls cut a gully down the flank to the lake
			foreach (var fall in _land.falls)
			{
				var fs = RingSpace.Delta(fall.topS, s);
				var fa = a - fall.topA;
				var ls = RingSpace.Delta(fall.topS, fall.bottomS);
				var la = fall.bottomA - fall.topA;
				var along = Mathf.Clamp01((fs * ls + fa * la) / (ls * ls + la * la));
				var off = new Vector2(fs - ls * along, fa - la * along).magnitude;
				if (off < _settings.gullyWidth)
				{
					h -= _settings.gullyDepth * (1 - Smooth(0, _settings.gullyWidth, off)) * Smooth(0, 0.1f, along) * Mathf.Clamp01(h / 6);
				}
			}

			// Lake basins, dug below the water level, with wandering shores and islands
			for (var k = 0; k < _land.lakes.Count; k++)
			{
				var lake = _land.lakes[k];
				var ds = RingSpace.Delta(lake.s, s);
				var da = a - lake.a;
				if (Mathf.Abs(ds) > lake.radius * lake.stretch * 2 || Mathf.Abs(da) > lake.radius * 2) continue;
				ds /= lake.stretch;
				var d = Mathf.Sqrt(ds * ds + da * da);
				var shore = Shore(lake, ds, da, k);
				if (d >= shore * 1.5f) continue;
				var basin = RingSpace.WaterLevel - lake.height * (1 - Smooth(0.35f * shore, shore, d));
				basin += 2f * Smooth(shore * 0.9f, shore * 1.2f, d);
				h = Mathf.Lerp(h, Mathf.Min(h, basin), 1 - Smooth(shore * 1.1f, shore * 1.5f, d));
			}

			foreach (var (ls, la, radius) in _islands)
			{
				var d = RingSpace.Distance(s, a, ls, la);
				if (d < radius) h = Mathf.Max(h, RingSpace.WaterLevel - 0.4f + 2.2f * (1 - Smooth(radius * 0.4f, radius, d)));
			}

			// Level ground round the landing pads
			for (var k = 0; k < _land.spaceports.Count; k++)
			{
				var port = _land.spaceports[k];
				if (port.height > 6) continue;   // on a station's roof, over the canal
				var clearing = k == 0 ? _settings.padClearing : _settings.depotClearing;
				var padD = RingSpace.Distance(s, a, port.s, port.a);
				if (padD < clearing * 1.6f) h = Mathf.Lerp(h, 0, 1 - Smooth(clearing, clearing * 1.6f, padD));
			}

			// Never below the floor at the walls (the wall's inner face stops at the floor), and never over the wall's
			// top where the ground meets it: a mountain may rise above the walls, but only inside them
			if (abs > 188) h = Mathf.Max(h, 0);
			if (abs > 170) h = Mathf.Min(h, Mathf.Lerp(h, _settings.wallTop, Mathf.InverseLerp(170, 197, abs)));
			return h;
		}
	}

	/// Where farmland is orchard rather than open fields: blocks along each bank, shared by the surface (grass under
	/// the trees) and the ecology (the trees in rows)
	public static class Farm
	{
		public static bool Orchard(float s, float a) => Mathf.PerlinNoise(s / 180 + (a > 0 ? 7 : 3), 11) >= 0.55f;

		/// Field strips run along the ring, about 16 m wide, in blocks divided by hedges every 80 m or so; each strip
		/// grows one crop (an index below crops). edge: the distance to the block's end, for the hedgerows.
		public static int Crop(float s, float a, int crops, out float edge) => Crop(s, a, crops, out edge, out _);

		/// stripEdge: the distance to the strip's side, where a grass verge divides it from its neighbour
		public static int Crop(float s, float a, int crops, out float edge, out float stripEdge)
		{
			const float blockLength = 80;
			const float width = 16;
			var shifted = s + Mathf.PerlinNoise(a / 60, 5) * 30;
			var block = Mathf.FloorToInt(shifted / blockLength);
			var across = (Mathf.Abs(a) + Mathf.PerlinNoise(s / 90, 9) * 6) / width;
			var strip = Mathf.FloorToInt(across);
			stripEdge = Mathf.Min(across - strip, strip + 1 - across) * width;
			var along = Mathf.Repeat(shifted, blockLength);
			edge = Mathf.Min(along, blockLength - along);
			unchecked
			{
				var hash = (uint)(block * 73856093) ^ (uint)(strip * 19349663) ^ (a > 0 ? 83492791u : 0u);
				hash ^= hash >> 13;
				hash *= 0x5bd1e995;
				hash ^= hash >> 15;
				return (int)(hash % (uint)Mathf.Max(1, crops));
			}
		}
	}

	/// Level 2: the terrain's height, sampled onto the ring grid (about 2 m)
	public class TerrainHeightNode : GenNode
	{
		public override string Id => "Terrain.Height";
		public override int Level => 2;
		public override string Description => "Height of the ground by land use: hills, mountains, lake basins, the canal bed";
		public override string[] Inputs => new[] { "Macro.LandUse" };

		public override string Fingerprint(GenContext context) => context.Plan.seed + JsonUtility.ToJson(context.Settings.terrain);

		public override void Run(GenContext context, GenScope scope)
		{
			var land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			var shape = new TerrainShape(context, land);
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

	/// Level 2: fields derived from the height and the land use, for everything below: slope, water depth, use
	public class TerrainFieldsNode : GenNode
	{
		public override string Id => "Terrain.Fields";
		public override int Level => 2;
		public override string Description => "Derived fields: slope, water depth, land use";
		public override string[] Inputs => new[] { "Terrain.Height", "Macro.LandUse" };
		public override string Fingerprint(GenContext context) => "2";

		public override void Run(GenContext context, GenScope scope)
		{
			var height = context.Store.Grid("height");
			var slope = context.Store.Grid("slope");
			var water = context.Store.Grid("water");
			var land = LandUseNode.Load();
			var cells = context.Store.Grid(LandUseNode.CellGrid);
			var use = context.Store.Grid("use");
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
						use.Set(chunk, i, j, (float)land.cells[(int)cells.Get(chunk, i, j)].use);
					}
				}
			}

			context.Store.SaveGrid("slope");
			context.Store.SaveGrid("water");
			context.Store.SaveGrid("use");
		}
	}

	/// Level 2: the ground's surface, coloured by the fields (grass, dark grass by the walls, rock on steep slopes,
	/// shore sand, the paths and the canal bed), written as a colour grid. The ground's meshes are built from the
	/// height and colour grids when the scene loads (FairWeatherTerrain); this node rebuilds the chunks it changed.
	public class TerrainSurfaceNode : GenNode
	{
		public const string PrefabPath = "Assets/Prefabs/Fair Weather.prefab";
		private const string MaterialPath = GenStore.ConfigRoot + "/Terrain.mat";
		private const int Layer = 10;
		// Humble Abode's terrain colours, shared so the ring and the planet speak one visual language
		private const string PalettePath = "Assets/Celestial Body/Solar System/Humble Abode/Shading.asset";   // the ring's layer: walkable, and the ship's ground

		public override string Id => "Terrain.Surface";
		public override int Level => 2;
		public override string Description => "Ground colours from the fields and uses; rebuilds the ground's chunks";
		public override string[] Inputs => new[] { "Terrain.Height", "Terrain.Fields", "Networks.Routes", "Parcels.Plots" };
		public override string Fingerprint(GenContext context) => JsonUtility.ToJson(context.Settings.surface);

		public override void Run(GenContext context, GenScope scope)
		{
			var height = context.Store.Grid("height");
			var slope = context.Store.Grid("slope");
			var colour = context.Store.Grid("colour");
			// What the painted ground is, for the shader's texturing: path weight, crop weight, crop index (bytes)
			var ground = context.Store.Grid("ground");
			var use = context.Store.Grid("use");
			var paving = context.Store.Grid(NetworkNode.PavingGrid);
			var plots = context.Store.Grid(ParcelNode.PlotGrid);
			var plazas = ParcelNode.Load()?.parcels.Where(p => p.kind is Parcels.Kind.StationSquare or Parcels.Kind.NeedleTower).ToList()
			             ?? new List<Parcels.Parcel>();
			var surface = context.Settings.surface;
			foreach (var chunk in scope.Each())
			{
				for (var i = 0; i < RingGrid.VertsAlong; i++)
				{
					var s = RingGrid.S(chunk, i);
					for (var j = 0; j < RingGrid.VertsAcross; j++)
					{
						var c = Colour(surface, s, RingGrid.A(j), height.Get(chunk, i, j), slope.Get(chunk, i, j), (LandUse.Use)use.Get(chunk, i, j),
							out var planted, out var crop);
						var way = (int)paving.Get(chunk, i, j) - 1;
						var plot = (int)plots.Get(chunk, i, j) - 1;
						if (plot >= 0) c = Plot(surface, (Parcels.Kind)plot, c);
						if (plot is (int)Parcels.Kind.StationSquare or (int)Parcels.Kind.NeedleTower) c = Plaza(surface, plazas, s, RingGrid.A(j), c);
						if (way >= 0) c = Paving(surface, (Networks.Kind)way, c);
						colour.Set(chunk, i, j, RingGrid.PackColour(c));

						// Paths and tracks dappled fully; the stone walkways and streets lightly, so they stay pale
						var path = way < 0 ? 0f
							: (Networks.Kind)way is Networks.Kind.Walkway or Networks.Kind.MainStreet or Networks.Kind.Street or Networks.Kind.Close ? 0.8f : 1f;
						if (way >= 0 || plot >= 0 && c.a < 0.5f) planted = 0;
						ground.Set(chunk, i, j, RingGrid.PackColour(new Color32((byte)(path * 255), (byte)(planted * 255), (byte)crop, 0)));
					}
				}
			}

			context.Store.SaveGrid("colour");
			context.Store.SaveGrid("ground");
			EnsureTerrainObject(surface);
			foreach (var terrain in UnityEngine.Object.FindObjectsByType<FairWeatherTerrain>(FindObjectsSortMode.None))
			{
				terrain.Rebuild(scope.Everything ? null : scope.Each());
			}
		}

		/// How natural a colour is, in its alpha: 1 for ground the shader colours in Humble Abode's language, 0 for what
		/// people made, which keeps its painted colour
		private static Color Natural(Color c, float natural)
		{
			c.a = natural;
			return c;
		}

		/// A plaza's pattern: round its middle a ring of lawn, cut by four paths to the centre
		private static Color Plaza(GenerationSettings.SurfaceSettings surface, List<Parcels.Parcel> plazas, float s, float a, Color paved)
		{
			foreach (var p in plazas)
			{
				if (!p.Contains(s, a)) continue;
				var d = new Vector2(RingSpace.Delta(p.s, s), a - p.a);
				var x = Vector2.Dot(d, p.Along);
				var y = Vector2.Dot(d, p.Front);
				var r = Mathf.Sqrt(x * x + y * y);
				var inner = Mathf.Min(p.halfLength, p.halfDepth) * 0.35f;
				var outer = Mathf.Min(p.halfLength, p.halfDepth) * 0.8f;
				var path = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)) < 2.2f;
				return r > inner && r < outer && !path ? Natural(surface.lawn, 1) : paved;
			}

			return paved;
		}

		/// Plazas are paved, yards gravelled, aprons concrete; gardens stay green
		private static Color Plot(GenerationSettings.SurfaceSettings surface, Parcels.Kind kind, Color ground) => kind switch
		{
			Parcels.Kind.StationSquare or Parcels.Kind.NeedleTower => Natural(surface.stone, 0),
			Parcels.Kind.Farmyard => Natural(surface.gravel, 0),
			Parcels.Kind.Hangar or Parcels.Kind.Depot or Parcels.Kind.Terminal => Natural(surface.apron, 0),
			Parcels.Kind.Playground => Natural(surface.sand, 0),
			Parcels.Kind.SportsField => Natural(surface.pitch, 0),
			Parcels.Kind.Civic or Parcels.Kind.TransitEntrance => Natural(surface.stone, 0),
			_ => ground,
		};

		private static Color Paving(GenerationSettings.SurfaceSettings surface, Networks.Kind kind, Color ground) => kind switch
		{
			Networks.Kind.Walkway or Networks.Kind.MainStreet or Networks.Kind.Street or Networks.Kind.Close => Natural(surface.stone, 0),
			Networks.Kind.Lane or Networks.Kind.PadRoad => Natural(surface.gravel, 0),
			Networks.Kind.Track => Natural(Color.Lerp(surface.earth, ground, 0.25f), 0),
			_ => Natural(surface.footpath, 0),
		};

		private static Color Colour(GenerationSettings.SurfaceSettings surface, float s, float a, float h, float slope, LandUse.Use use,
			out float planted, out int cropIndex)
		{
			planted = 0;
			cropIndex = 0;
			var abs = Mathf.Abs(a);
			if (abs < RingSpace.CanalHalfWidth) return Natural(surface.canalBed, 0);
			if (abs <= RingSpace.PathOuter) return Natural(surface.path, 0);
			var natural = 1f;

			var c = use switch
			{
				LandUse.Use.Parkland or LandUse.Use.Rural => surface.meadow,
				LandUse.Use.City or LandUse.Use.Suburb => surface.lawn,
				_ => surface.grass,
			};

			// Farmland: strips of crops in hedged blocks (orchards stand on grass)
			var crops = Mathf.Min(surface.cropKinds.Count, 8);
			if (use == LandUse.Use.Farmland && !Farm.Orchard(s, a) && crops > 0 && abs > RingSpace.PathOuter + 6)
			{
				cropIndex = Farm.Crop(s, a, crops, out var edge, out var stripEdge);
				var crop = surface.cropKinds[cropIndex].leaf;
				// Grass at the blocks' ends (the hedgerows) and a verge between the strips
				planted = Mathf.InverseLerp(1.5f, 3.5f, edge) * Mathf.InverseLerp(1.2f, 3.0f, stripEdge);
				c = Color.Lerp(surface.grass, crop, planted);
				natural = 1 - planted;
			}

			c = Color.Lerp(c, surface.darkGrass, Mathf.InverseLerp(160, 185, abs));
			if (h < RingSpace.WaterLevel + 2.5f) c = Color.Lerp(c, surface.wetland, Mathf.InverseLerp(RingSpace.WaterLevel + 2.5f, RingSpace.WaterLevel + 1.0f, h) * 0.8f);
			c = Color.Lerp(c, surface.shore, 1 - Mathf.InverseLerp(RingSpace.WaterLevel - 0.2f, RingSpace.WaterLevel + 0.9f, h));
			c = Color.Lerp(c, surface.rock, Mathf.InverseLerp(surface.rockFrom, surface.rockFull, slope));
			var n = Mathf.PerlinNoise(s / 9 + 300, a / 9 + 300) * 2 - 1;
			c *= 1 + surface.variation * n;
			return Natural(c, natural);
		}

		/// The Terrain object in the Fair Weather prefab, pointing at the grids (set up once)
		private static void EnsureTerrainObject(GenerationSettings.SurfaceSettings surface)
		{
			var groundAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(GenStore.Root + "/ground.bytes");
			var heightAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(GenStore.Root + "/height.bytes");
			var colourAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(GenStore.Root + "/colour.bytes");
			var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
			if (!material)
			{
				material = new Material(Shader.Find("FairWeather/Terrain"));
				AssetDatabase.CreateAsset(material, MaterialPath);
			}

			// The crops and the paths' dappling, for the shader
			for (var k = 0; k < 8; k++)
			{
				var crop = surface.cropKinds.Count > 0 ? surface.cropKinds[Mathf.Min(k, surface.cropKinds.Count - 1)] : new GenerationSettings.CropKind();
				material.SetColor("_CropLeaf" + k, crop.leaf);
				material.SetColor("_CropFruit" + k, crop.fruit);
				material.SetVector("_CropRows" + k, new Vector4(crop.rowSpacing, crop.cover, crop.fruitAmount, 0));
			}

			material.SetColor("_Soil", surface.soil);
			material.SetColor("_PathGrey", surface.pathGrey);
			material.SetColor("_PathBrown", surface.pathBrown);
			EditorUtility.SetDirty(material);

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
				var palette = AssetDatabase.LoadAssetAtPath<EarthShading>(PalettePath);
				if (terrain.heightGrid == heightAsset && terrain.colourGrid == colourAsset && terrain.groundGrid == groundAsset &&
				    terrain.material == material && terrain.palette == palette) return;
				terrain.groundGrid = groundAsset;
				terrain.palette = palette;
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
