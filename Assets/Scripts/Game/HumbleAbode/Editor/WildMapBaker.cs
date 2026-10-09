using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HumbleAbode
{
	/// Bakes the wild over the whole of Humble Abode once into the WildMap the game reads (Majeric, 2026-10-07: bake the
	/// layout instead of growing it round the player, 16 bits a cell): on a cube-sphere grid of 7 m cells, each cell's
	/// climate band (Climate.Sample, drawn across the bands' blended edges), its understorey's share and whether a rock
	/// or log lies there (the band's densities as its land use shares them out: WildScatter.ShareOf), which of the band's
	/// trees would suit it (wetness, height over the sea, slope), and the trees themselves grown by Kerr's seeding
	/// (KerrSeedingNode.GrowGrid) where a tree can grow: above the sea, gentle, a tree of the band suits it, and in woods
	/// as often as its land-use region has them (WildScatter.WoodOf). Draws a picture of the six faces for review.
	public static class WildMapBaker
	{
		public const string Output = "Assets/Resources/" + WildMap.ResourcePath + ".bytes";

		/// Kerr's settings: first as the Geometry Nodes wild's (WildGraph) were tuned on the forest by the elevator; then
		/// less cover and fewer first trees (2026-10-07: at 45% and 470 a km² the forest drew 4.2 million triangles, the
		/// old wild 1.6 million, and the stands closed in 8 rounds)
		public const float SeedRadius = 18, SeedStrength = 0.15f, Decay = 0.2f, TargetCover = 0.3f, InitialPerKm2 = 150, SteepestSlope = 32,
			LowestAboveSea = 1.5f;
		public const int MaxRounds = 200, Seed = 290926;

		/// The bushes' Kerr seeding: tight thickets (a seed radius of a cell or so), started mostly at the woods' edges
		public const float BushFirstPerKm2 = 400, BushSeedRadius = 15, BushSeedStrength = 0.35f, BushDecay = 0.2f, BushCover = 0.15f;

		/// The size (m) of the patches out in the open where thickets may grow, away from the woods' belt
		public const float OpenThicketSize = 45;

		/// The size (m) of the ground plants' patches: the noise's feature size
		public const float ThicketSize = 25;

		/// The rocks a hectare a band's ordinary share counts as (the catalogue's bands have 4 to 30): the geology's
		/// chances scale with the land's rocks over this
		public const float RockReference = 10;

		/// The settlements' footprints (SettlementPlans): no wild inside a patch's hole and the 10 m round it (the
		/// settlement grows its own plants there, and the game keeps the wild off it), and woods closing in round it, as
		/// thick as this share of the cells out to ReclaimRing metres, thinning outwards to the land's own
		public const float ReclaimWood = 0.85f, ReclaimRing = 60, FootprintMargin = 10;

		[MenuItem("Heliopause/Humble Abode/Bake wild map")]
		private static void BakeMenu()
		{
			if (EditorApplication.isPlaying)
			{
				Debug.LogWarning("Wild map: not while playing");
				return;
			}
			Debug.Log(Bake("Temp/WildMap.png"));
		}

		/// Bakes the map (and, given a path, draws its picture there); returns the log
		public static string Bake(string picture)
		{
			StringBuilder log = new StringBuilder();
			if (!LandUseBaker.FindPlanet(out CelestialBodyShape shape, out CelestialBodyShading shading, out float radius))
			{
				return "Wild map: no " + LandUseBaker.BodyName + " with a shape";
			}
			LandUseMap.Forget();
			LandUseMap landUse = LandUseMap.Load();
			if (landUse == null)
			{
				return "Wild map: bake the land use first";
			}
			SettlementPlans.Reload();
			SettlementPlans plans = SettlementPlans.Load();
			if (plans == null || !plans.Matches(landUse))
			{
				return "Wild map: plan the settlements first (Heliopause > Humble Abode > Plan settlements)";
			}
			List<(PatchFrame frame, Rect rect)> footprints = new List<(PatchFrame frame, Rect rect)>();
			foreach ((PatchFrame frame, Rect hole) in plans.Footprints())
			{
				footprints.Add((frame, new Rect(hole.xMin - FootprintMargin, hole.yMin - FootprintMargin, hole.width + 2 * FootprintMargin, hole.height + 2 * FootprintMargin)));
			}

			// How far a direction is outside the nearest footprint (m; 0 or less inside, MaxValue far from all)
			float OutsideTowns(Vector3 direction)
			{
				float nearest = float.MaxValue;
				foreach ((PatchFrame frame, Rect rect) in footprints)
				{
					if (Vector3.Dot(direction, frame.Centre) < 0.995f)
					{
						continue;
					}
					Vector2 m = frame.ToMap(direction);
					float dx = Mathf.Max(rect.xMin - m.x, m.x - rect.xMax);
					float dy = Mathf.Max(rect.yMin - m.y, m.y - rect.yMax);
					float d = dx <= 0 && dy <= 0 ? Mathf.Max(dx, dy) : new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude;
					nearest = Mathf.Min(nearest, d);
				}
				return nearest;
			}
			// The climate as the wild feels it, the sea at the radius (the land-use baker's)
			ClimateSettings climate = new ClimateSettings { planetRadius = radius, iceLatitude = shading && shading.polarIce ? shading.iceLatitude : 91 };
			WildCatalogue catalogue = WildCatalogue.Default();
			List<WildPlant>[] treesOf = new List<WildPlant>[ClimateSample.Bands];
			WildBand[] bands = new WildBand[ClimateSample.Bands];
			for (int b = 0; b < ClimateSample.Bands; b++)
			{
				bands[b] = catalogue[(ClimateBand)b];
				treesOf[b] = bands[b] == null ? new List<WildPlant>() : bands[b].plants.FindAll(p => p.kind == WildKind.Tree);
			}

			Stopwatch watch = Stopwatch.StartNew();
			int n = CubeSphereGrid.ResolutionFor(radius + 200, WildMap.CellSize);
			int perFace = n * n;
			ushort[] cells = new ushort[CubeSphereGrid.FaceCount * perFace];
			bool[] fertile = new bool[cells.Length];
			bool[] sea = new bool[cells.Length];
			float[] bushShare = new float[cells.Length];
			// Which regional look each cell's wood took (1 on, in the order of the bands' themes; 0 none), for the looks'
			// picture (Majeric, 2026-10-08: "Draw those regions on the map. I want to see them")
			byte[] themeOf = new byte[cells.Length];
			List<WildTheme> allThemes = new List<WildTheme>();
			foreach (WildBand b in bands)
			{
				if (b != null)
				{
					allThemes.AddRange(b.themes);
				}
			}
			landUse.RegionAt(Vector3.up);
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				Vector3[] directions = new Vector3[perFace];
				for (int j = 0; j < n; j++)
				{
					for (int i = 0; i < n; i++)
					{
						directions[j * n + i] = CubeSphereGrid.CellDirection(f, i, j, n);
					}
				}
				float[] ground = LandUseBaker.ReadHeights(shape, directions, radius);
				float[] faceSlope = new float[perFace];
				float[] rockDensity = new float[perFace];
				int face = f;
				System.Threading.Tasks.Parallel.For(0, n, j =>
				{
					for (int i = 0; i < n; i++)
					{
						int k = j * n + i, cell = face * perFace + k;
						float above = ground[k] - radius;
						if (above < LowestAboveSea)
						{
							sea[cell] = above < 0;
							continue;
						}
						int regionIndex = landUse.RegionAt(directions[k]);
						LandUseRegion region = landUse.regions[regionIndex];
						// A settlement's or post's region grows like gardens gone wild, as the scatter has it
						LandUse use = region.Use is LandUse.TownCentre or LandUse.Suburb or LandUse.Village or LandUse.CityCore or LandUse.CityDistrict ? LandUse.Meadow : region.Use;

						// The ground's slope from its neighbours on the face (one-sided at the face's edges)
						Vector3 Point(int a, int b)
						{
							a = Mathf.Clamp(a, 0, n - 1);
							b = Mathf.Clamp(b, 0, n - 1);
							return directions[b * n + a] * ground[b * n + a];
						}
						Vector3 normal = Vector3.Cross(Point(i, j + 1) - Point(i, j - 1), Point(i + 1, j) - Point(i - 1, j)).normalized;
						float slope = Vector3.Angle(normal, directions[k]);
						slope = Mathf.Min(slope, 180 - slope);

						// The band, drawn across a blended edge, and how wet it is
						ClimateSample here = Climate.Sample(directions[k], above, -1, climate);
						float[] weights = { here.tropical, here.warm, here.temperate, here.boreal, here.polar };
						float draw = GeoRandom.Value(cell, Seed, 3);
						int band = weights.Length - 1;
						for (int b = 0; b < weights.Length; b++)
						{
							draw -= weights[b];
							if (draw <= 0)
							{
								band = b;
								break;
							}
						}
						WildBand wild = bands[band];

						// The ground plants' share, in patches (Majeric, 2026-10-07: scattered evenly over open ground they
						// looked random): gathered about 25 m across with open ground between
						float thicket = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-0.05f, 0.2f, ClimateNoise.Fbm(directions[k] * (radius / ThicketSize), Seed + 31, 2)));
						float share = (WildScatter.ShareOf(use, WildKind.Bush) + WildScatter.ShareOf(use, WildKind.Ground)) / 2 * Mathf.Lerp(0.15f, 2.2f, thicket);
						int groundShare = Mathf.Clamp(Mathf.RoundToInt(share / 2 * WildMap.MaxGround), 0, WildMap.MaxGround);
						// Where a bush could stand (Kerr's thickets grow on these): gentle ground, as much as the land has bushes
						// (how many do is decided by the distance from the woods, after the trees)
						bushShare[cell] = wild != null && wild.Density(WildKind.Bush) > 0 && slope < 38 ? WildScatter.ShareOf(use, WildKind.Bush) : 0;
						// The rocks come from the ground's geology, after the face (below): here only its slope, and how
						// stony the band and the land are (a band's ordinary share 1)
						faceSlope[k] = slope;
						rockDensity[k] = wild != null ? wild.Density(WildKind.Rock) * WildScatter.ShareOf(use, WildKind.Rock) / RockReference : 0;

						// The band's tree that would stand here, if any suits, by their shares as the region's theme weights
						// them (Majeric, 2026-10-07: regions you know again from the air)
						WildTheme theme = wild?.ThemeFor(GeoRandom.Value(regionIndex, Seed, 20 + band));
						themeOf[cell] = (byte)(allThemes.IndexOf(theme) + 1);
						int tree = -1;
						float total = 0;
						List<WildPlant> trees = treesOf[band];
						for (int t = 0; t < trees.Count; t++)
						{
							if (Suits(trees[t], here.wetness, above, slope))
							{
								total += trees[t].weight * (theme?.Factor(trees[t]) ?? 1);
							}
						}
						if (total > 0)
						{
							float pick = GeoRandom.Value(cell, Seed, 5) * total;
							for (int t = 0; t < trees.Count && tree < 0; t++)
							{
								if (Suits(trees[t], here.wetness, above, slope) && (pick -= trees[t].weight * (theme?.Factor(trees[t]) ?? 1)) <= 0)
								{
									tree = t;
								}
							}
						}
						// The settlements keep their ground; the woods close in round them, taking their edges back
						float wood = WildScatter.WoodOf(region.Use);
						float town = OutsideTowns(directions[k]);
						if (town <= 0)
						{
							bushShare[cell] = 0;
							wood = 0;
						}
						else if (town < 2 * ReclaimRing)
						{
							// The ring's reach wobbles (no rectangle round the town): from a fifth to twice ReclaimRing
							float wobble = Mathf.Clamp01(0.5f + 1.5f * ClimateNoise.Fbm(directions[k] * (radius / 60), Seed + 71, 2));
							float reach = ReclaimRing * Mathf.Lerp(0.2f, 2f, wobble);
							wood = Mathf.Max(wood, ReclaimWood * Mathf.Clamp01(1 - town / reach));
						}
						fertile[cell] = tree >= 0 && slope < SteepestSlope && GeoRandom.Value(cell, Seed, 7) < wood;
						cells[cell] = WildMap.Pack(0, Mathf.Max(0, tree), groundShare, false, 0, band);
					}
				});

				// Rocks from geology (Majeric, 2026-10-07): tors, outcrops, scree, stream beds and erratics on this face
				byte[] roles = RockGeology.Place(n, ground, faceSlope, rockDensity, Seed + 60, face * perFace, RockGeology.Settings.Default);
				for (int k = 0; k < perFace; k++)
				{
					if (roles[k] != RockGeology.None)
					{
						int cell = face * perFace + k;
						ushort c = cells[cell];
						cells[cell] = WildMap.Pack(0, WildMap.TreePlant(c), WildMap.Ground(c), false, roles[k], WildMap.Band(c));
					}
				}
			}
			log.AppendLine($"Wild map: {CubeSphereGrid.FaceCount} faces of {n} x {n} cells ({WildMap.CellSize} m), ground and climate read in {watch.ElapsedMilliseconds} ms");

			// The trees, by Kerr's seeding: each planted cell gets its age; the rest keep no tree
			watch.Restart();
			byte[] planted = KerrSeedingNode.GrowGrid(CubeSphereGrid.FaceCount, n, WildMap.CellSize, fertile, InitialPerKm2, SeedRadius, SeedStrength, Decay,
				TargetCover, MaxRounds, Seed, out int rounds, out float cover);

			// The bushes, by Kerr's seeding too (Majeric, 2026-10-07: "Bushes would also be subject [to] Kerr's seeding"):
			// thickets on the cells a bush could stand in with no tree, their first bushes mostly where the woods meet the
			// open (no tree, trees within two cells), so they grow out from the edges and round the glades
			// The woodland edge (Majeric, 2026-10-07): a shrub belt round every wood, every cell within three of a tree
			// able to take a thicket, the land's share of them out to eight, fewer further out in the open
			byte[] fromWood = KerrSeedingNode.DistanceToStands(CubeSphereGrid.FaceCount, n, planted, 12);
			bool[] bushFertile = new bool[cells.Length];
			float[] bushFirst = new float[cells.Length];
			System.Threading.Tasks.Parallel.For(0, CubeSphereGrid.FaceCount * n, row =>
			{
				int face = row / n, j = row % n;
				for (int i = 0; i < n; i++)
				{
					int c = (face * n + j) * n + i;
					// Where thickets may grow, in whole zones, not cell by cell (Majeric, 2026-10-07: "Everything looks
					// scattered bush-wise"; a draw per cell gave the stands a salt-and-pepper ground to grow on): the belt
					// round the woods, and out in the open smooth patches, more of them where the land has more bushes
					float share = Mathf.Min(1, bushShare[c]);
					bool belt = fromWood[c] <= 3;
					float patch = ClimateNoise.Fbm(CubeSphereGrid.CellDirection(face, i, j, n) * (radius / OpenThicketSize), Seed + 41, 2);
					bool open = patch > 0.32f - 0.15f * share;
					bushFertile[c] = share > 0 && planted[c] == 255 && (belt || open);
					if (!bushFertile[c])
					{
						continue;
					}
					bool edge = false;
					for (int dj = -2; dj <= 2 && !edge; dj++)
					{
						for (int di = -2; di <= 2 && !edge; di++)
						{
							int a = i + di, b = j + dj;
							edge = a >= 0 && b >= 0 && a < n && b < n && planted[(face * n + b) * n + a] != 255;
						}
					}
					bushFirst[c] = edge ? 1 : 0.03f;
				}
			});
			byte[] bushes = KerrSeedingNode.GrowGrid(CubeSphereGrid.FaceCount, n, WildMap.CellSize, bushFertile, BushFirstPerKm2, BushSeedRadius, BushSeedStrength,
				BushDecay, BushCover, MaxRounds, Seed + 50, out int bushRounds, out float bushCover, bushFirst);

			long treeCount = 0, fertileCount = 0, rocks = 0, bushCount = 0;
			for (int c = 0; c < cells.Length; c++)
			{
				fertileCount += fertile[c] ? 1 : 0;
				rocks += WildMap.Rock(cells[c]) ? 1 : 0;
				int tree = planted[c] == 255 ? -1 : WildMap.TreePlant(cells[c]);
				int age = tree < 0 ? 0 : 1 + Mathf.RoundToInt((rounds > 0 ? 1 - planted[c] / (float)rounds : 1) * (WildMap.MaxAge - 1));
				treeCount += tree < 0 ? 0 : 1;
				bool bush = bushes[c] != 255;
				bushCount += bush ? 1 : 0;
				cells[c] = WildMap.Pack(age, Mathf.Max(0, tree), WildMap.Ground(cells[c]), bush, WildMap.RockRole(cells[c]), WildMap.Band(cells[c]));
			}
			log.AppendLine($"grown in {watch.ElapsedMilliseconds} ms: {rounds} rounds, {treeCount:N0} trees on {fertileCount:N0} cells that can grow ({cover:P0} cover); " +
			               $"{bushCount:N0} thicket cells in {bushRounds} rounds ({bushCover:P0} cover); {rocks:N0} rock cells");

			WildMap map = new WildMap(n, cells);
			Directory.CreateDirectory(Path.GetDirectoryName(Output));
			File.WriteAllBytes(Output, map.ToBytes());
			if (!EditorApplication.isPlaying)
			{
				AssetDatabase.ImportAsset(Output);
			}
			WildMap.Reload();
			log.AppendLine($"saved {Output} ({new FileInfo(Output).Length / 1e6:F1} MB)");

			if (!string.IsNullOrEmpty(picture))
			{
				File.WriteAllBytes(picture, Picture(n, cells, sea));
				log.AppendLine($"picture {picture}");
				string looks = Path.Combine(Path.GetDirectoryName(picture) ?? "", Path.GetFileNameWithoutExtension(picture) + " Looks.png");
				File.WriteAllBytes(looks, LooksPicture(n, cells, sea, themeOf, allThemes));
				log.AppendLine($"looks picture {looks}");
				foreach (WildTheme t in allThemes)
				{
					Color c = LookColour(t.name);
					log.AppendLine($"look {t.name}: {ColorUtility.ToHtmlStringRGB(c)}");
				}
			}
			return log.ToString();
		}

		private static bool Suits(WildPlant plant, float wetness, float aboveSea, float slope) =>
			wetness >= plant.wetness.x && wetness <= plant.wetness.y && aboveSea >= plant.minAboveSea && slope <= plant.maxSlope;

		/// The colour each band's land is drawn in on the picture (tropical, warm, temperate, boreal, polar)
		private static readonly Color[] BandColours =
		{
			new(0.62f, 0.78f, 0.36f), new(0.82f, 0.74f, 0.46f), new(0.56f, 0.72f, 0.42f), new(0.5f, 0.6f, 0.5f), new(0.86f, 0.88f, 0.9f),
		};

		/// Each regional look's colour on the looks picture, chosen to say what it looks like from the air
		private static Color LookColour(string look) => look switch
		{
			"Rainforest" => new Color(0.05f, 0.42f, 0.16f),
			"Palm groves" => new Color(0.18f, 0.78f, 0.72f),
			"Savanna woods" => new Color(0.86f, 0.72f, 0.32f),
			"Baobab grove" => new Color(0.62f, 0.3f, 0.16f),
			"Olive groves" => new Color(0.66f, 0.74f, 0.6f),
			"Cypress and olive" => new Color(0.16f, 0.3f, 0.2f),
			"Stone pine woods" => new Color(0.38f, 0.56f, 0.3f),
			"Autumn oaks" => new Color(0.86f, 0.5f, 0.16f),
			"Oakwood" => new Color(0.22f, 0.55f, 0.2f),
			"Birchwood" => new Color(0.7f, 0.86f, 0.4f),
			"Autumn wood" => new Color(0.92f, 0.26f, 0.1f),
			"Maple wood" => new Color(0.42f, 0.76f, 0.2f),
			"Copper beech wood" => new Color(0.48f, 0.12f, 0.22f),
			"Pinewood" => new Color(0.12f, 0.36f, 0.36f),
			"Blossom wood" => new Color(0.96f, 0.56f, 0.76f),
			"Willow carr" => new Color(0.56f, 0.8f, 0.62f),
			"Spruce forest" => new Color(0.08f, 0.24f, 0.18f),
			"Birch forest" => new Color(0.82f, 0.88f, 0.62f),
			"Golden birch forest" => new Color(0.96f, 0.8f, 0.2f),
			"Golden larch" => new Color(0.84f, 0.62f, 0.1f),
			"Blue spruce" => new Color(0.36f, 0.52f, 0.72f),
			_ => new Color(0.5f, 0.5f, 0.5f),
		};

		/// The six faces as Picture draws them, the land coloured by the regional look its woods took (polar land, with
		/// no looks, white; land where no wood grows paler); the sea blue
		private static byte[] LooksPicture(int n, ushort[] cells, bool[] sea, byte[] themeOf, List<WildTheme> themes)
		{
			const int Block = 4;
			int side = n / Block;
			(int column, int row)[] places = { (2, 1), (0, 1), (1, 0), (1, 2), (1, 1), (3, 1) };
			Texture2D texture = new Texture2D(side * 4, side * 3, TextureFormat.RGB24, false);
			Color32[] pixels = new Color32[texture.width * texture.height];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int by = 0; by < side; by++)
				{
					for (int bx = 0; bx < side; bx++)
					{
						int seaIn = 0;
						for (int dy = 0; dy < Block; dy++)
						{
							for (int dx = 0; dx < Block; dx++)
							{
								seaIn += sea[f * n * n + (by * Block + dy) * n + bx * Block + dx] ? 1 : 0;
							}
						}
						int middle = f * n * n + (by * Block + Block / 2) * n + bx * Block + Block / 2;
						int look = themeOf[middle];
						Color colour = seaIn * 2 > Block * Block ? new Color(0.15f, 0.3f, 0.52f) : look > 0 ? LookColour(themes[look - 1].name) : new Color(0.88f, 0.9f, 0.92f);
						int x = places[f].column * side + bx, y = (2 - places[f].row) * side + by;
						pixels[y * texture.width + x] = colour;
					}
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			byte[] png = texture.EncodeToPNG();
			Object.DestroyImmediate(texture);
			return png;
		}

		/// The six faces unfolded as a cross (the top above, the bottom below, the four sides in a row), a pixel to each
		/// block of cells: the sea blue, the land in its band's colour, darkened by the share of the block with trees
		private static byte[] Picture(int n, ushort[] cells, bool[] sea)
		{
			const int Block = 4;
			int side = n / Block;
			(int column, int row)[] places = { (2, 1), (0, 1), (1, 0), (1, 2), (1, 1), (3, 1) };
			Texture2D texture = new Texture2D(side * 4, side * 3, TextureFormat.RGB24, false);
			Color32[] pixels = new Color32[texture.width * texture.height];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int by = 0; by < side; by++)
				{
					for (int bx = 0; bx < side; bx++)
					{
						int treesIn = 0, seaIn = 0;
						for (int dy = 0; dy < Block; dy++)
						{
							for (int dx = 0; dx < Block; dx++)
							{
								int c = f * n * n + (by * Block + dy) * n + bx * Block + dx;
								treesIn += WildMap.Age(cells[c]) > 0 ? 1 : 0;
								seaIn += sea[c] ? 1 : 0;
							}
						}
						int middle = f * n * n + (by * Block + Block / 2) * n + bx * Block + Block / 2;
						Color land = BandColours[Mathf.Clamp(WildMap.Band(cells[middle]), 0, BandColours.Length - 1)];
						Color colour = seaIn * 2 > Block * Block ? new Color(0.15f, 0.3f, 0.52f) : Color.Lerp(land, new Color(0.08f, 0.26f, 0.12f), treesIn / (float)(Block * Block));
						int x = places[f].column * side + bx, y = (2 - places[f].row) * side + by;
						pixels[y * texture.width + x] = colour;
					}
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			byte[] png = texture.EncodeToPNG();
			Object.DestroyImmediate(texture);
			return png;
		}
	}
}
