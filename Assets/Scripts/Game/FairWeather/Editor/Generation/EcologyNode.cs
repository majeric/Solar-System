using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Level 6: the living landscape, all of it intentional. Left to itself, woodland comes up in patches: groves
	/// round seeds, each dominated by one species (the fields push it: willows by water, pines up high and under the
	/// walls), dense in the core, ragged at the edge, a few seedlings beyond; bushes round the groves' edges, rocks in
	/// clusters on the slopes, reeds in patches by the water, and the meadows left open. Planted by people, it
	/// follows geometry: street trees along the paths, trees lining the park circuits, rings round the clearings,
	/// willows along the shore paths, hedgerow trees along the fields, orchards in grids, garden trees in the lots'
	/// corners. Positions are keyed by ring position, so any chunk regenerates alone without reshuffling its
	/// neighbours.
	public class EcologyNode : GenNode
	{
		public override string Id => "Ecology.Plants";
		public override int Level => 6;
		public override string Description => "Trees and undergrowth by land-use community, slope, water and walls";
		public override string[] Inputs => new[] { "Macro.LandUse", "Terrain.Height", "Terrain.Fields", "Networks.Routes", "Parcels.Plots", "Buildings.Shapes" };
		public override string Fingerprint(GenContext context) => context.Plan.seed + JsonUtility.ToJson(context.Settings.ecology);

		public const string TreesPath = GenStore.Root + "/trees.bytes";
		public const string UndergrowthPath = GenStore.Root + "/undergrowth.bytes";

		public override void Run(GenContext context, GenScope scope)
		{
			var library = PrototypeBaker.Bake(context);
			var settings = context.Settings.ecology;
			var height = context.Store.Grid("height");
			var slope = context.Store.Grid("slope");
			var water = context.Store.Grid("water");
			var trees = InstanceData.Load(TreesPath);
			var undergrowth = InstanceData.Load(UndergrowthPath);
			var planSeed = context.Seed(Id);
			var land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			var cells = new CellLookup(land);
			var blendIds = new List<int>();
			var blendWeights = new List<float>();

			// Transitions: a spot's community is a blend of the cells round it (over the blend width), so the
			// forest thins through woodland to meadow at its edges instead of stopping at a line. Returns the
			// blended density and picks the community the tree comes from, weighted the same way.
			(float density, GenerationSettings.Community community) Blend(float s, float a, float pick)
			{
				cells.Weights(s, a, settings.transitionWidth, blendIds, blendWeights);
				float total = 0, density = 0;
				for (var k = 0; k < blendIds.Count; k++)
				{
					var c = land.cells[blendIds[k]];
					var d = settings.Community(c.use).density * (c.weekendWoods ? settings.weekendThinning : 1);
					density += blendWeights[k] * d;
					total += blendWeights[k];
				}

				var chosen = land.cells[blendIds.Count > 0 ? blendIds[0] : cells.Nearest(s, a)];
				var x = pick * total;
				for (var k = 0; k < blendIds.Count; k++)
				{
					x -= blendWeights[k];
					if (x > 0) continue;
					chosen = land.cells[blendIds[k]];
					break;
				}

				return (total > 0 ? density / total : 0, settings.Community(chosen.use));
			}

			// How close a spot is to a lake's water (1 at the shore, 0 beyond its margin), and to a mountain's
			// foot (1 at the foot, 0 beyond its footprint)
			float LakeMargin(float s, float a)
			{
				var best = 0f;
				for (var k = 0; k < land.lakes.Count; k++)
				{
					var lake = land.lakes[k];
					var ds = RingSpace.Delta(lake.s, s);
					var da = a - lake.a;
					if (Mathf.Abs(ds) > lake.radius * lake.stretch * 2.2f || Mathf.Abs(da) > lake.radius * 2.2f) continue;
					ds /= lake.stretch;
					var d = Mathf.Sqrt(ds * ds + da * da) / TerrainShape.Shore(lake, ds, da, k);
					best = Mathf.Max(best, 1 - Mathf.InverseLerp(1.0f, 1.0f + settings.lakeMargin, d));
				}

				return best;
			}

			float MountainFoot(float s, float a)
			{
				var best = 0f;
				foreach (var peak in land.peaks)
				{
					var d = peak.Normalised(s, a);
					best = Mathf.Max(best, 1 - Mathf.InverseLerp(0.6f, 1.9f, d));
				}

				return best;
			}
			var clear = context.Store.Grid(NetworkNode.ClearGrid);
			var networks = NetworkNode.Load();
			var plots = context.Store.Grid(ParcelNode.PlotGrid);
			var built = context.Store.Grid(BuildingNode.BuiltGrid);
			// Plots that are built over or paved: nothing grows there (gardens and lots keep their trees)
			bool Built(float s, float a)
			{
				if (built.Sample(s, a) > 0.2f) return true;
				var kind = (int)plots.Sample(s, a) - 1;
				return kind >= 0 && (Parcels.Kind)kind is not (Parcels.Kind.CityGarden or Parcels.Kind.Villa or Parcels.Kind.Terrace
					or Parcels.Kind.Crescent or Parcels.Kind.Homestead);
			}
			var lampStep = RingSpace.Circumference / 192;

			bool Clear(float s, float a, float margin)
			{
				var abs = Mathf.Abs(a);
				if (abs < RingSpace.PathOuter + 3 + margin || abs > RingSpace.HalfWidth - 3 - margin) return false;
				for (var k = 0; k < land.spaceports.Count; k++)
				{
					var port = land.spaceports[k];
					if (port.height > 6) continue;   // on a station's roof
					if (RingSpace.Distance(s, a, port.s, port.a) < (k == 0 ? settings.padClearing : settings.depotClearing) + margin) return false;
				}
				var lamp = Mathf.Round(s / lampStep);
				for (var k = -1; k <= 1; k++)
				{
					var i = (int)lamp + k;
					var lampA = (((i % 2) + 2) % 2 == 0 ? 1 : -1) * 46f;
					if (RingSpace.Distance(s, a, i * lampStep, lampA) < 4 + margin) return false;
				}

				return true;
			}

			bool NearWater(float s, float a, float radius)
			{
				for (var k = 0; k < 8; k++)
				{
					var ang = k * Mathf.PI / 4;
					if (water.Sample(s + Mathf.Cos(ang) * radius, a + Mathf.Sin(ang) * radius) > 0) return true;
				}

				return water.Sample(s, a) > 0;
			}

			// Groves: natural woodland comes up in patches, each round a seed: a centre, a radius, a species that
			// dominates it, a dense core thinning to a ragged edge, a few seedlings just outside. Grove seeds sit on a
			// loose grid keyed by ring position, so any chunk regenerates alone.
			var groveSpacing = settings.groveSpacing;
			var groveCache = new Dictionary<(int, int), Grove?>();
			Grove? GroveAt(int gi, int gj)
			{
				if (groveCache.TryGetValue((gi, gj), out var cached)) return cached;
				Grove? result = null;
				var rng = new CellRandom(planSeed, gi, gj, 7);
				var s = (gi + 0.2f + 0.6f * rng.Next()) * groveSpacing;
				var a = (gj + 0.2f + 0.6f * rng.Next()) * groveSpacing;
				var abs = Mathf.Abs(a);
				if (abs > RingSpace.PathOuter + 4 && abs < RingSpace.HalfWidth - 4 && water.Sample(s, a) <= 0)
				{
					var centreCell = land.cells[cells.Nearest(s, a)];
					var recipe = settings.Recipe(centreCell.use);
					var open = Mathf.PerlinNoise(s / settings.meadowScale + 300, a / settings.meadowScale * 1.6f + 300);
					var chance = recipe?.chance ?? 0;
					if (centreCell.weekendWoods) chance *= settings.weekendThinning;
					if (open > settings.meadowThreshold) chance *= settings.meadowGroves;   // the meadows stay open
					var glade = Mathf.PerlinNoise(s / settings.clearingScale + 900, a / settings.clearingScale + 900);
					if (centreCell.use == LandUse.Use.Forest && glade > settings.clearingThreshold) chance = 0;
					var h = height.Sample(s, a);
					if (centreCell.use == LandUse.Use.Mountain && h > settings.treeline) chance = 0;
					if (recipe != null && rng.Next() < chance)
					{
						var community = settings.Community(centreCell.use);
						var byWater = NearWater(s, a, 20);
						var species = PickSpecies(community, rng, byWater, h, abs, settings);
						result = new Grove
						{
							s = s, a = a,
							radius = Mathf.Lerp(recipe.radius.x, recipe.radius.y, rng.Next()),
							density = recipe.density,
							species = species,
							community = community,
						};
					}
				}

				groveCache[(gi, gj)] = result;
				return result;
			}

			/// The grove whose core a spot is most in, and how strongly (1 in a core, falling to a ragged edge, a
			/// little beyond it for the seedlings), and where in the grove it is (0 centre, 1 edge)
			(Grove? grove, float weight, float along) GroveOver(float s, float a)
			{
				var gi = Mathf.FloorToInt(s / groveSpacing);
				var gj = Mathf.FloorToInt(a / groveSpacing);
				Grove? best = null;
				float bestWeight = 0, bestAlong = 2;
				for (var di = -2; di <= 2; di++)
				{
					for (var dj = -2; dj <= 2; dj++)
					{
						var g = GroveAt(gi + di, gj + dj);
						if (g == null) continue;
						var d = RingSpace.Distance(s, a, g.Value.s, g.Value.a) / g.Value.radius;
						var w = d < 1 ? 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.55f, 1, d)) : d < 1.35f ? settings.seedlings : 0;
						if (w > bestWeight)
						{
							bestWeight = w;
							best = g;
							bestAlong = d;
						}
					}
				}

				return (best, bestWeight, bestAlong);
			}

			foreach (var chunk in scope.Each())
			{
				var treeList = trees.Chunk(chunk);
				var shrubList = undergrowth.Chunk(chunk);
				treeList.Clear();
				shrubList.Clear();
				var s0 = RingSpace.ChunkStart(chunk);
				var s1 = s0 + RingSpace.ChunkLength;

				// ---- trees: the groves, and orchards in rows on the farms
				var cell = settings.treeCell;
				for (var ci = Mathf.FloorToInt(s0 / cell); ci * cell < s1; ci++)
				{
					for (var cj = Mathf.FloorToInt(-RingSpace.HalfWidth / cell); cj * cell < RingSpace.HalfWidth; cj++)
					{
						var rng = new CellRandom(planSeed, ci, cj, 1);
						var s = (ci + 0.15f + 0.7f * rng.Next()) * cell;
						var a = (cj + 0.15f + 0.7f * rng.Next()) * cell;
						if (s < s0 || s >= s1 || !Clear(s, a, 0)) continue;
						if (water.Sample(s, a) > 0 || slope.Sample(s, a) > settings.maxTreeSlope) continue;
						if (clear.Sample(s, a) < settings.treeClearance || Built(s, a)) continue;
						var h = height.Sample(s, a);
						var landCell = land.cells[cells.Nearest(s, a)];

						if (landCell.use == LandUse.Use.Farmland)
						{
							Orchard(settings, s, a, rng, library, treeList, h);
							continue;
						}

						var (grove, weight, _) = GroveOver(s, a);
						if (grove == null) continue;
						var density = weight * grove.Value.density;

						// Trees draw back from the lakes' water, leaving a meadow margin (the shore paths' willows
						// are planted), and thin out towards a mountain's treeline
						density *= 1 - LakeMargin(s, a) * 0.9f;
						if (landCell.use == LandUse.Use.Mountain && h > settings.treeline) density *= Mathf.Clamp01(1 - (h - settings.treeline) / 15);
						if (rng.Next() > density) continue;

						var species = rng.Next() < settings.groveDominance ? grove.Value.species : PickSpecies(grove.Value.community, rng, false, h, Mathf.Abs(a), settings);
						var def = settings.species.Find(x => x.name == species);
						if (def != null) Add(treeList, library, def, s, a, h, rng);
					}
				}

				// ---- undergrowth: bushes round the groves' edges and under them, rocks in clusters on the slopes
				// and at the mountains' feet, reeds in patches along the lakes' margins; the meadows stay open
				cell = settings.shrubCell;
				for (var ci = Mathf.FloorToInt(s0 / cell); ci * cell < s1; ci++)
				{
					for (var cj = Mathf.FloorToInt(-RingSpace.HalfWidth / cell); cj * cell < RingSpace.HalfWidth; cj++)
					{
						var rng = new CellRandom(planSeed, ci, cj, 2);
						var s = (ci + 0.1f + 0.8f * rng.Next()) * cell;
						var a = (cj + 0.1f + 0.8f * rng.Next()) * cell;
						if (s < s0 || s >= s1 || !Clear(s, a, -2)) continue;
						if (water.Sample(s, a) > 0 || clear.Sample(s, a) < settings.shrubClearance || Built(s, a)) continue;
						var steep = slope.Sample(s, a);
						var foot = MountainFoot(s, a);
						var shore = LakeMargin(s, a);
						var (grove, weight, along) = GroveOver(s, a);

						string name = null;
						// Rock clusters: a patch pattern, strongest on steep ground and at the mountains' feet
						var rockPatch = Mathf.PerlinNoise(s / 22 + 40, a / 22 + 40);
						if ((steep > 28 || foot > 0.2f) && rockPatch > 0.55f && rng.Next() < (foot + (steep > 28 ? 0.6f : 0)) * 0.5f)
						{
							name = Pick(rng, "Rock", "MossRock");
						}
						// Reeds and plants in patches along the lakes' margins
						else if (shore > 0.2f && Mathf.PerlinNoise(s / 14 + 70, a / 14 + 70) > 0.5f && rng.Next() < shore * settings.marginPlants * 2)
						{
							name = "Plant";
						}
						// Round a grove's edge, and sparsely under it
						else if (grove != null)
						{
							var edgeBand = along > 0.75f && along < 1.15f;
							var chance = edgeBand ? settings.groveEdgeShrubs : weight * grove.Value.community.undergrowth;
							if (rng.Next() < chance) name = Pick(rng, grove.Value.community.undergrowthMix);
						}

						if (name == null) continue;
						var def = settings.species.Find(x => x.name == name);
						if (def != null) Add(shrubList, library, def, s, a, height.Sample(s, a), rng);
					}
				}
			}

			if (networks != null)
			{
				StreetTrees(context, scope, networks, land, cells, height, clear, library, trees, planSeed);
				PlantedByPeople(context, scope, networks, land, cells, height, water, clear, library, trees, planSeed, Built);
			}
			BuildingPlants(context, scope, library, trees, undergrowth, planSeed);
			trees.Save(TreesPath);
			undergrowth.Save(UndergrowthPath);
			AssetDatabase.ImportAsset(TreesPath, ImportAssetOptions.ForceUpdate);
			AssetDatabase.ImportAsset(UndergrowthPath, ImportAssetOptions.ForceUpdate);
			context.Log.Add($"{trees.Count} trees, {undergrowth.Count} undergrowth");
			InstancesSetup.Ensure(library, new[] { TreesPath, UndergrowthPath });
		}

		/// Plants on the buildings, where the grammar says they belong: shrubs along the terraces' edges, small
		/// trees on the terraces and roofs, trees in the courtyards. The forest moves upward into the city.
		private static void BuildingPlants(GenContext context, GenScope scope, InstancePrototypes library, InstanceData trees,
			InstanceData undergrowth, int seed)
		{
			if (!File.Exists(BuildingNode.JsonPath)) return;
			var settings = context.Settings.ecology;
			var buildings = JsonUtility.FromJson<Buildings>(File.ReadAllText(BuildingNode.JsonPath));
			for (var k = 0; k < buildings.plantings.Count; k++)
			{
				var spot = buildings.plantings[k];
				var chunk = RingSpace.ChunkOf(spot.x);
				if (!scope.Has(chunk)) continue;
				var rng = new CellRandom(seed, k, 0, 4);
				var mix = spot.w < 1.5f ? settings.terraceShrubs : settings.terraceTrees;
				var name = Pick(rng, mix);
				var def = settings.species.Find(x => x.name == name);
				if (def == null) continue;
				var target = spot.w < 1.5f ? 0 : spot.w < 2.5f ? Mathf.Lerp(3.5f, 5.5f, rng.Next()) : Mathf.Lerp(6.5f, 9f, rng.Next());
				var list = spot.w < 1.5f ? undergrowth.Chunk(chunk) : trees.Chunk(chunk);
				Add(list, library, def, spot.x, spot.y, spot.z, rng, target);
			}
		}

		private struct Grove
		{
			public float s, a, radius, density;
			public string species;
			public GenerationSettings.Community community;
		}

		/// Planted by people, so it follows geometry: trees lining the park circuits, rings round the clearings
		/// (pavilions, sculptures, picnic shelters), willows along the lake shore paths, evenly spaced trees along
		/// the farms' hedgerows, a tree or two in each garden's back corners, a row behind each homestead, rings in
		/// the city gardens. (Street trees and orchards are planted elsewhere, the same way.)
		private static void PlantedByPeople(GenContext context, GenScope scope, Networks networks, LandUse land, CellLookup cells,
			RingGrid height, RingGrid water, RingGrid clear, InstancePrototypes library, InstanceData trees, int seed,
			Func<float, float, bool> built)
		{
			var settings = context.Settings.ecology;
			var index = 0;
			LandUse.Use UseAt(float s, float a) => land.cells[cells.Nearest(s, a)].use;

			void Plant(string name, float s, float a, float size = 0)
			{
				s = RingSpace.Wrap(s);
				var chunk = RingSpace.ChunkOf(s);
				index++;
				if (!scope.Has(chunk) || Mathf.Abs(a) < RingSpace.PathOuter + 3 || Mathf.Abs(a) > RingSpace.HalfWidth - 3) return;
				if (water.Sample(s, a) > 0 || clear.Sample(s, a) < 1.5f || built(s, a)) return;
				var def = settings.species.Find(x => x.name == name);
				if (def == null) return;
				var rng = new CellRandom(seed, index, 11, 5);
				Add(trees.Chunk(chunk), library, def, s, a, height.Sample(s, a), rng, size);
			}

			// Evenly along a route, both sides, set out from its edge
			void Line(Networks.Route route, float spacing, float offset, Func<int, string> species, int sides = 2, int only = 0)
			{
				var travelled = spacing / 2;
				var count = 0;
				var n = route.loop ? route.points.Count + 1 : route.points.Count;
				for (var k = 1; k < n; k++)
				{
					var p0 = route.points[k - 1];
					var p1 = route.points[k % route.points.Count];
					var step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
					var length = step.magnitude;
					if (length < 0.01f) continue;
					var across = new Vector2(-step.y, step.x) / length;
					while (travelled < length)
					{
						var t = travelled / length;
						foreach (var side in new[] { 1, -1 })
						{
							if (sides == 1 && side != only) continue;
							var p = new Vector2(p0.x + step.x * t, p0.y + step.y * t) + across * side * (route.width / 2 + offset);
							Plant(species(count), p.x, p.y);
						}

						count++;
						travelled += spacing;
					}

					travelled -= length;
				}
			}

			// Park circuits: lined with trees on both sides
			foreach (var route in networks.routes.Where(r => r.kind == Networks.Kind.Path && r.name.EndsWith(" Circuit")))
			{
				var mix = settings.Community(LandUse.Use.Parkland).treeMix;
				Line(route, settings.circuitTreeSpacing, 3.5f, k => mix[(k / 4) % mix.Count].name);
			}

			// Lake shore paths: willows along the water's side
			foreach (var route in networks.routes.Where(r => r.kind == Networks.Kind.Path && r.name.EndsWith("Shore Path")))
			{
				// The water's side is the side nearer the lake's centre
				var lake = land.lakes.Find(l => route.name.StartsWith(l.name));
				if (lake == null) continue;
				var p0 = route.points[0];
				var p1 = route.points[Mathf.Min(1, route.points.Count - 1)];
				var across = new Vector2(-(p1.y - p0.y), RingSpace.Delta(p0.x, p1.x)).normalized;
				var toLake = new Vector2(RingSpace.Delta(p0.x, lake.s), lake.a - p0.y);
				Line(route, settings.shoreWillowSpacing, 2.5f, _ => "Willow", 1, Vector2.Dot(across, toLake) > 0 ? 1 : -1);
			}

			// Farms: trees evenly spaced along the hedgerows at the field blocks' ends (the tracks take the others)
			for (var m = 1; m * 80 < RingSpace.Circumference; m += 2)
			{
				foreach (var side in new[] { 1, -1 })
				{
					for (var abs = RingSpace.PathOuter + 6; abs <= RingSpace.HalfWidth - 6; abs += settings.hedgeTreeSpacing)
					{
						var a = side * abs;
						var s = RingSpace.Wrap(m * 80 - Mathf.PerlinNoise(a / 60, 5) * 30);
						if (UseAt(s, a) != LandUse.Use.Farmland || Farm.Orchard(s, a)) { index++; continue; }
						Plant(((int)(abs / settings.hedgeTreeSpacing)) % 3 == 0 ? "Willow" : "Common", s, a);
					}
				}
			}

			var parcels = ParcelNode.Load();
			if (parcels == null) return;
			foreach (var p in parcels.parcels)
			{
				switch (p.kind)
				{
					// Rings round the clearings: pavilions, sculptures, picnic shelters
					case Parcels.Kind.Pavilion or Parcels.Kind.Sculpture or Parcels.Kind.PicnicShelter:
					{
						var radius = Mathf.Max(p.halfLength, p.halfDepth) + settings.clearingRing;
						var count = Mathf.Max(6, Mathf.RoundToInt(2 * Mathf.PI * radius / settings.circuitTreeSpacing));
						var name = p.kind == Parcels.Kind.Sculpture ? "Blossom" : "Common";
						for (var k = 0; k < count; k++)
						{
							var angle = 2 * Mathf.PI * k / count;
							var q = new Vector2(RingSpace.Wrap(p.s + Mathf.Cos(angle) * radius), p.a + Mathf.Sin(angle) * radius);
							Plant(name, q.x, q.y);
						}

						break;
					}
					// A tree in each back corner of a garden
					case Parcels.Kind.Villa or Parcels.Kind.Terrace or Parcels.Kind.Crescent:
					{
						var mix = settings.Community(LandUse.Use.Suburb).treeMix;
						foreach (var x in new[] { -1, 1 })
						{
							var q = p.Point(x * (p.halfLength - 2.5f), -p.halfDepth + 2.5f);
							Plant(mix[(p.id + (x > 0 ? 1 : 0)) % mix.Count].name, q.x, q.y);
						}

						break;
					}
					// A row of trees behind each homestead
					case Parcels.Kind.Homestead:
					{
						for (var k = 0; k < 4; k++)
						{
							var q = p.Point(-p.halfLength + 3 + k * (2 * p.halfLength - 6) / 3, -p.halfDepth + 2);
							Plant(k % 2 == 0 ? "Common" : "Apple", q.x, q.y);
						}

						break;
					}
					// City gardens: a ring of blossom round the garden's middle
					case Parcels.Kind.CityGarden:
					{
						var radius = Mathf.Min(p.halfLength, p.halfDepth) - 3;
						if (radius < 3) break;
						for (var k = 0; k < 6; k++)
						{
							var angle = 2 * Mathf.PI * k / 6;
							var q = p.Point(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
							Plant("Blossom", q.x, q.y);
						}

						break;
					}
				}
			}
		}

		/// Street trees: in rows along both sides of the city and suburb streets and walkways
		private static void StreetTrees(GenContext context, GenScope scope, Networks networks, LandUse land, CellLookup cells, RingGrid height,
			RingGrid clear, InstancePrototypes library, InstanceData trees, int seed)
		{
			var built = context.Store.Grid(BuildingNode.BuiltGrid);
			var settings = context.Settings.ecology;
			for (var r = 0; r < networks.routes.Count; r++)
			{
				var route = networks.routes[r];
				if (route.elevated || route.kind is not (Networks.Kind.MainStreet or Networks.Kind.Street or Networks.Kind.Walkway)) continue;
				var spacing = route.kind == Networks.Kind.Walkway ? settings.streetTreeSpacing * 1.4f : settings.streetTreeSpacing;
				var travelled = spacing / 2;
				var index = 0;
				for (var k = 1; k < route.points.Count; k++)
				{
					var p0 = route.points[k - 1];
					var p1 = route.points[k];
					var step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
					var length = step.magnitude;
					if (length < 0.01f) continue;
					var across = new Vector2(-step.y, step.x) / length;
					while (travelled < length)
					{
						var t = travelled / length;
						foreach (var side in new[] { -1, 1 })
						{
							index++;
							var offset = route.width / 2 + settings.streetTreeOffset;
							var s = RingSpace.Wrap(p0.x + step.x * t + across.x * offset * side);
							var a = p0.y + step.y * t + across.y * offset * side;
							var chunk = RingSpace.ChunkOf(s);
							if (!scope.Has(chunk) || clear.Sample(s, a) < settings.streetTreeOffset - 1 || built.Sample(s, a) > 0.2f) continue;
							var cell = land.cells[cells.Nearest(s, a)];
							if (cell.use is not (LandUse.Use.City or LandUse.Use.Suburb)) continue;
							var rng = new CellRandom(seed, r, index, 3);
							var name = Pick(rng, settings.Community(cell.use).treeMix);
							var def = settings.species.Find(x => x.name == name);
							if (def != null) Add(trees.Chunk(chunk), library, def, s, a, height.Sample(s, a), rng);
						}

						travelled += spacing;
					}

					travelled -= length;
				}
			}
		}

		private static bool Orchard(GenerationSettings.EcologySettings settings, float s, float a, CellRandom rng,
			InstancePrototypes library, List<Instance> list, float h)
		{
			// Blocks of orchard along each bank, between the fields
			if (!Farm.Orchard(s, a)) return false;
			// Snap to the orchard's rows: only the cell nearest each row point plants
			var spacing = settings.orchardSpacing;
			var rs = Mathf.Round(s / spacing) * spacing;
			var ra = Mathf.Round(a / spacing) * spacing;
			if (Mathf.Abs(rs - s) > settings.treeCell / 2 || Mathf.Abs(ra - a) > settings.treeCell / 2) return true;
			var def = settings.species.Find(x => x.name == (Mathf.PerlinNoise(s / 400, 3) > 0.5f ? "Apple" : "Orange"));
			if (def != null) Add(list, library, def, rs + (rng.Next() - 0.5f) * 0.8f, ra + (rng.Next() - 0.5f) * 0.8f, h, rng);
			return true;
		}

		private static string PickSpecies(GenerationSettings.Community community, CellRandom rng, bool byWater, float h, float absA,
			GenerationSettings.EcologySettings settings)
		{
			if (byWater && rng.Next() < settings.willowByWater) return "Willow";
			if ((h > settings.pineAbove || absA > 170) && rng.Next() < 0.7f) return "Pine";
			return Pick(rng, community.treeMix);
		}

		private static string Pick(CellRandom rng, params string[] names) => names.Length == 0 ? null : names[(int)(rng.Next() * names.Length) % names.Length];

		private static string Pick(CellRandom rng, List<GenerationSettings.Weighted> mix)
		{
			var total = mix.Sum(m => m.weight);
			var x = rng.Next() * total;
			foreach (var m in mix)
			{
				if ((x -= m.weight) <= 0) return m.name;
			}

			return mix.Count > 0 ? mix[^1].name : null;
		}

		private static void Add(List<Instance> list, InstancePrototypes library, GenerationSettings.Species def, float s, float a, float h, CellRandom rng,
			float height = 0)
		{
			var variant = def.models[(int)(rng.Next() * def.models.Count) % def.models.Count];
			var index = library.IndexOf(PrototypeBaker.PrototypeName(def, variant));
			if (index < 0) return;
			var prototype = library.prototypes[index];
			var target = height > 0 ? height : Mathf.Lerp(def.height.x, def.height.y, rng.Next());
			list.Add(new Instance
			{
				prototype = (ushort)index,
				s = s,
				a = a,
				h = h - def.sink,
				yaw = rng.Next() * 360,
				scale = target / Mathf.Max(0.01f, prototype.height),
			});
		}
	}

	/// A deterministic random stream for one grid cell: the same cell always gives the same numbers, whichever chunk
	/// or run asks
	public struct CellRandom
	{
		private uint _state;

		public CellRandom(int seed, int i, int j, int salt)
		{
			unchecked
			{
				_state = (uint)seed ^ ((uint)i * 73856093u) ^ ((uint)j * 19349663u) ^ ((uint)salt * 83492791u);
				Next();
				Next();
			}
		}

		public float Next()
		{
			unchecked
			{
				_state ^= _state << 13;
				_state ^= _state >> 17;
				_state ^= _state << 5;
				return (_state & 0xFFFFFF) / 16777216f;
			}
		}
	}

	/// Makes the instanced prototypes (the library the renderer draws from) out of the species' CC0 models: their
	/// meshes with instanced copies of their materials, and generated far stand-ins
	public static class PrototypeBaker
	{
		public const string LibraryPath = GenStore.Root + "/Prototypes.asset";
		private const string MaterialFolder = GenStore.Root + "/Materials";

		public static InstancePrototypes Bake(GenContext context)
		{
			GenStore.EnsureFolder(MaterialFolder);
			var library = AssetDatabase.LoadAssetAtPath<InstancePrototypes>(LibraryPath);
			if (!library)
			{
				library = ScriptableObject.CreateInstance<InstancePrototypes>();
				AssetDatabase.CreateAsset(library, LibraryPath);
			}

			var shader = Shader.Find("FairWeather/Instanced");
			foreach (var species in context.Settings.ecology.species)
			{
				foreach (var path in species.models)
				{
					var name = PrototypeName(species, path);
					if (library.IndexOf(name) >= 0) continue;
					var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
					var filter = model ? model.GetComponentInChildren<MeshFilter>() : null;
					var renderer = filter ? filter.GetComponent<MeshRenderer>() : null;
					if (!renderer)
					{
						Debug.LogWarning($"Fair Weather ecology: no mesh in {path}");
						continue;
					}

					var modelMatrix = Matrix4x4.TRS(Vector3.zero, filter.transform.rotation, filter.transform.lossyScale);
					var prototype = new InstancePrototypes.Prototype { name = name, model = modelMatrix, trunkRadius = species.trunkRadius, castShadows = true };
					var bounds = TransformedBounds(filter.sharedMesh, modelMatrix);
					prototype.height = bounds.max.y;
					var materials = renderer.sharedMaterials;
					var leaf = LeafMaterial(materials);
					var tint = species.leafTint.a > 0 ? species.leafTint : (Color?)null;
					for (var k = 0; k < materials.Length; k++)
					{
						var material = InstancedMaterial(materials[k], shader, materials[k] == leaf ? tint : null);
						prototype.near.Add(new InstancePrototypes.Part { mesh = filter.sharedMesh, submesh = k, material = material });
					}

					var far = StandIn(name, bounds, modelMatrix, materials, species.shape, tint);
					AssetDatabase.AddObjectToAsset(far, library);
					prototype.far.Add(new InstancePrototypes.Part { mesh = far, submesh = 0, material = StandInMaterial(shader) });
					library.prototypes.Add(prototype);
				}
			}

			EditorUtility.SetDirty(library);
			AssetDatabase.SaveAssets();
			return library;
		}

		/// The prototype's name: the model's, or for a recoloured species (blossom) the model's and the species'
		public static string PrototypeName(GenerationSettings.Species species, string modelPath)
		{
			var name = Path.GetFileNameWithoutExtension(modelPath);
			return species.leafTint.a > 0 ? $"{name}@{species.name}" : name;
		}

		private static Material WoodMaterial(Material[] materials) =>
			materials.FirstOrDefault(m => m.name.Contains("Wood") || m.name.Contains("White") || m.name.Contains("Rock"));

		private static Material LeafMaterial(Material[] materials)
		{
			var wood = WoodMaterial(materials);
			var leafWords = new[] { "Green", "Orange", "Leaves", "Yellow", "Tree", "Bush" };
			return materials.FirstOrDefault(m => m != wood && leafWords.Any(w => m.name.Contains(w)))
			       ?? materials.FirstOrDefault(m => m != wood && !m.name.Contains("Black")) ?? wood;
		}

		private static Bounds TransformedBounds(Mesh mesh, Matrix4x4 m)
		{
			var vertices = mesh.vertices;
			var b = new Bounds(m.MultiplyPoint3x4(vertices[0]), Vector3.zero);
			foreach (var v in vertices) b.Encapsulate(m.MultiplyPoint3x4(v));
			return b;
		}

		/// The CC0 colours are linear values read as display colours (several shades too dark); converted back and
		/// lifted a little, as for the first gardens
		private static Color Lift(Color c)
		{
			c = c.gamma;
			Color.RGBToHSV(c, out var h, out var s, out var v);
			return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.1f), Mathf.Clamp01(v * 1.3f));
		}

		private static Material InstancedMaterial(Material source, Shader shader, Color? tint = null)
		{
			var baseName = System.Text.RegularExpressions.Regex.Replace(source.name, @"\.\d+$", "");
			var colour = tint ?? (source.mainTexture ? source.color : Lift(source.color));
			var path = $"{MaterialFolder}/{baseName}_{ColorUtility.ToHtmlStringRGB(colour)}.mat";
			var material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material) return material;
			material = new Material(shader) { color = colour, mainTexture = source.mainTexture, enableInstancing = true };
			AssetDatabase.CreateAsset(material, path);
			return material;
		}

		private static Material StandInMaterial(Shader shader)
		{
			var path = $"{MaterialFolder}/StandIn.mat";
			var material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material) return material;
			material = new Material(shader) { enableInstancing = true };
			material.SetFloat("_UseVertexColour", 1);
			AssetDatabase.CreateAsset(material, path);
			return material;
		}

		/// A far-away stand-in: a trunk and a canopy (a blob, or a cone for pines) in the model's colours, a few
		/// dozen triangles. Built in the model's frame, so it takes the same matrix as the full mesh.
		private static Mesh StandIn(string name, Bounds b, Matrix4x4 model, Material[] materials, string shape, Color? tint)
		{
			var wood = WoodMaterial(materials);
			var leaf = LeafMaterial(materials);
			var woodColour = wood ? Lift(wood.color) : new Color(0.4f, 0.3f, 0.25f);
			var leafColour = tint ?? (leaf ? Lift(leaf.color) : woodColour);

			var vertices = new List<Vector3>();
			var colours = new List<Color>();
			var triangles = new List<int>();
			var inverse = model.inverse;
			void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color c)
			{
				var k = vertices.Count;
				foreach (var p in new[] { p0, p1, p2, p3 })
				{
					vertices.Add(inverse.MultiplyPoint3x4(p));
					colours.Add(c);
				}

				triangles.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
			}

			var centre = new Vector3(b.center.x, 0, b.center.z);
			var height = b.max.y;
			var radius = Mathf.Max(b.extents.x, b.extents.z);
			const int sides = 6;
			Vector3 Ring(float y, float r, int k) => centre + new Vector3(Mathf.Cos(k * Mathf.PI * 2 / sides) * r, y, Mathf.Sin(k * Mathf.PI * 2 / sides) * r);

			if (shape == "Rock")
			{
				for (var k = 0; k < sides; k++)
				{
					Quad(Ring(0, radius, k), Ring(height * 0.7f, radius * 0.8f, k), Ring(height * 0.7f, radius * 0.8f, k + 1), Ring(0, radius, k + 1), leafColour);
					Quad(Ring(height * 0.7f, radius * 0.8f, k), Ring(height, 0.01f, k), Ring(height, 0.01f, k + 1), Ring(height * 0.7f, radius * 0.8f, k + 1), leafColour);
				}
			}
			else
			{
				var trunkTop = shape == "Cone" ? 0.25f : 0.4f;
				var trunkR = Mathf.Max(0.05f, radius * 0.12f);
				for (var k = 0; k < sides; k++)
				{
					Quad(Ring(0, trunkR, k), Ring(height * trunkTop, trunkR, k), Ring(height * trunkTop, trunkR, k + 1), Ring(0, trunkR, k + 1), woodColour);
				}

				if (shape == "Cone")
				{
					for (var k = 0; k < sides; k++)
					{
						Quad(Ring(height * 0.2f, radius, k), Ring(height, 0.01f, k), Ring(height, 0.01f, k + 1), Ring(height * 0.2f, radius, k + 1), leafColour);
						Quad(Ring(height * 0.2f, radius, k + 1), Ring(height * 0.2f, 0.01f, k + 1), Ring(height * 0.2f, 0.01f, k), Ring(height * 0.2f, radius, k), leafColour * 0.8f);
					}
				}
				else
				{
					var y0 = height * 0.35f;
					var y1 = height * 0.65f;
					for (var k = 0; k < sides; k++)
					{
						Quad(Ring(y0, radius * 0.6f, k), Ring(y1, radius, k), Ring(y1, radius, k + 1), Ring(y0, radius * 0.6f, k + 1), leafColour * 0.9f);
						Quad(Ring(y1, radius, k), Ring(height, radius * 0.5f, k), Ring(height, radius * 0.5f, k + 1), Ring(y1, radius, k + 1), leafColour);
						Quad(Ring(height, radius * 0.5f, k), Ring(height, 0.01f, k), Ring(height, 0.01f, k + 1), Ring(height, radius * 0.5f, k + 1), leafColour);
						Quad(Ring(y0, radius * 0.6f, k + 1), Ring(y0, 0.01f, k + 1), Ring(y0, 0.01f, k), Ring(y0, radius * 0.6f, k), leafColour * 0.7f);
					}
				}
			}

			var mesh = new Mesh { name = name + "_StandIn" };
			mesh.SetVertices(vertices);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}
	}

	/// The Instances object in the Fair Weather prefab, pointing the renderer at the library and the layers
	public static class InstancesSetup
	{
		public static void Ensure(InstancePrototypes library, IEnumerable<string> layerPaths)
		{
			var layers = layerPaths.Select(AssetDatabase.LoadAssetAtPath<TextAsset>).Where(t => t).ToList();
			var root = PrefabUtility.LoadPrefabContents(TerrainSurfaceNode.PrefabPath);
			try
			{
				var holder = root.transform.Find("Instances");
				if (!holder)
				{
					holder = new GameObject("Instances").transform;
					holder.SetParent(root.transform, false);
				}

				var renderer = holder.GetComponent<FairWeatherInstances>() ?? holder.gameObject.AddComponent<FairWeatherInstances>();
				var changed = renderer.prototypes != library;
				renderer.prototypes = library;
				foreach (var layer in layers)
				{
					if (!renderer.layers.Contains(layer))
					{
						renderer.layers.Add(layer);
						changed = true;
					}
				}

				if (changed) PrefabUtility.SaveAsPrefabAsset(root, TerrainSurfaceNode.PrefabPath);
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}

			foreach (var renderer in UnityEngine.Object.FindObjectsByType<FairWeatherInstances>(FindObjectsSortMode.None))
			{
				renderer.Reload();
			}
		}
	}
}
