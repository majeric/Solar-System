using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Level 6: the living landscape. Trees and undergrowth from recipes (after Far Cry 5): every region's community
	/// sets a density and a species mix, and the fields (slope, height, water nearby, the walls) push the choice at
	/// each spot: willows by water, pines on high ground and under the walls, orchards in rows on farmland. Positions
	/// come from a jittered grid keyed by ring position, so any chunk regenerates alone, seamlessly, without
	/// reshuffling its neighbours.
	public class EcologyNode : GenNode
	{
		public override string Id => "Ecology.Plants";
		public override int Level => 6;
		public override string Description => "Trees and undergrowth by region community, slope, water and walls";
		public override string[] Inputs => new[] { "Terrain.Height", "Terrain.Fields" };
		public override string Fingerprint(GenContext context) => JsonUtility.ToJson(context.Settings.ecology) + JsonUtility.ToJson(context.Plan);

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
			var pad = (s: RingSpace.SFromDegrees(180), a: -100f);
			var lampStep = RingSpace.Circumference / 192;

			bool Clear(float s, float a, float margin)
			{
				var abs = Mathf.Abs(a);
				if (abs < RingSpace.PathOuter + 3 + margin || abs > RingSpace.HalfWidth - 3 - margin) return false;
				if (RingSpace.Distance(s, a, pad.s, pad.a) < settings.padClearing) return false;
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

			foreach (var chunk in scope.Each())
			{
				var treeList = trees.Chunk(chunk);
				var shrubList = undergrowth.Chunk(chunk);
				treeList.Clear();
				shrubList.Clear();
				var s0 = RingSpace.ChunkStart(chunk);
				var s1 = s0 + RingSpace.ChunkLength;

				// ---- trees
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
						var h = height.Sample(s, a);
						var region = context.Plan.RegionAt(s, a);
						var community = settings.Community(region?.type ?? FairWeatherPlan.RegionType.Parkland);

						// Farmland: orchards in rows, in blocks along the ring
						if (region?.type == FairWeatherPlan.RegionType.Farmland)
						{
							if (Orchard(context, settings, s, a, rng, library, treeList, h)) continue;
						}

						var clump = Mathf.PerlinNoise(s / settings.clumpScale + 50, a / settings.clumpScale + 50);
						var density = community.density * Mathf.Lerp(1 - settings.clumpStrength, 1 + settings.clumpStrength, clump);
						if (region?.type == FairWeatherPlan.RegionType.Mountain && h > settings.treeline)
						{
							density *= Mathf.Clamp01(1 - (h - settings.treeline) / 15);
						}

						if (rng.Next() > density) continue;

						// The spot pushes the species: water, height, the walls
						var byWater = NearWater(s, a, 14);
						var species = PickSpecies(community, rng, byWater, h, Mathf.Abs(a), settings);
						var def = settings.species.Find(x => x.name == species);
						if (def == null) continue;
						Add(treeList, library, def, s, a, h, rng);
					}
				}

				// ---- undergrowth: bushes at the edges and under the trees, rocks and fallen wood in the woods
				cell = settings.shrubCell;
				for (var ci = Mathf.FloorToInt(s0 / cell); ci * cell < s1; ci++)
				{
					for (var cj = Mathf.FloorToInt(-RingSpace.HalfWidth / cell); cj * cell < RingSpace.HalfWidth; cj++)
					{
						var rng = new CellRandom(planSeed, ci, cj, 2);
						var s = (ci + 0.1f + 0.8f * rng.Next()) * cell;
						var a = (cj + 0.1f + 0.8f * rng.Next()) * cell;
						if (s < s0 || s >= s1 || !Clear(s, a, -2)) continue;
						if (water.Sample(s, a) > 0) continue;
						var region = context.Plan.RegionAt(s, a);
						var community = settings.Community(region?.type ?? FairWeatherPlan.RegionType.Parkland);
						var steep = slope.Sample(s, a);
						var density = community.undergrowth * (steep > 30 ? 1.6f : 1);
						if (rng.Next() > density) continue;
						var name = steep > 30 ? Pick(rng, "Rock", "MossRock") : Pick(rng, community.undergrowthMix);
						var def = settings.species.Find(x => x.name == name);
						if (def == null) continue;
						Add(shrubList, library, def, s, a, height.Sample(s, a), rng);
					}
				}
			}

			trees.Save(TreesPath);
			undergrowth.Save(UndergrowthPath);
			AssetDatabase.ImportAsset(TreesPath, ImportAssetOptions.ForceUpdate);
			AssetDatabase.ImportAsset(UndergrowthPath, ImportAssetOptions.ForceUpdate);
			context.Log.Add($"{trees.Count} trees, {undergrowth.Count} undergrowth");
			InstancesSetup.Ensure(library, new[] { TreesPath, UndergrowthPath });
		}

		private static bool Orchard(GenContext context, GenerationSettings.EcologySettings settings, float s, float a, CellRandom rng,
			InstancePrototypes library, List<Instance> list, float h)
		{
			// Blocks of orchard along each bank, with meadows between
			var block = Mathf.PerlinNoise(s / 180 + (a > 0 ? 7 : 3), 11);
			if (block < 0.45f) return false;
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

		private static void Add(List<Instance> list, InstancePrototypes library, GenerationSettings.Species def, float s, float a, float h, CellRandom rng)
		{
			var variant = def.models[(int)(rng.Next() * def.models.Count) % def.models.Count];
			var index = library.IndexOf(Path.GetFileNameWithoutExtension(variant));
			if (index < 0) return;
			var prototype = library.prototypes[index];
			var target = Mathf.Lerp(def.height.x, def.height.y, rng.Next());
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
					var name = Path.GetFileNameWithoutExtension(path);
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
					for (var k = 0; k < materials.Length; k++)
					{
						prototype.near.Add(new InstancePrototypes.Part { mesh = filter.sharedMesh, submesh = k, material = InstancedMaterial(materials[k], shader) });
					}

					var far = StandIn(name, bounds, modelMatrix, materials, species.shape);
					AssetDatabase.AddObjectToAsset(far, library);
					prototype.far.Add(new InstancePrototypes.Part { mesh = far, submesh = 0, material = StandInMaterial(shader) });
					library.prototypes.Add(prototype);
				}
			}

			EditorUtility.SetDirty(library);
			AssetDatabase.SaveAssets();
			return library;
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

		private static Material InstancedMaterial(Material source, Shader shader)
		{
			var baseName = System.Text.RegularExpressions.Regex.Replace(source.name, @"\.\d+$", "");
			var colour = source.mainTexture ? source.color : Lift(source.color);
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
		private static Mesh StandIn(string name, Bounds b, Matrix4x4 model, Material[] materials, string shape)
		{
			var wood = materials.FirstOrDefault(m => m.name.Contains("Wood") || m.name.Contains("White") || m.name.Contains("Rock"));
			var leafWords = new[] { "Green", "Orange", "Leaves", "Yellow", "Tree", "Bush" };
			var leaf = materials.FirstOrDefault(m => m != wood && leafWords.Any(w => m.name.Contains(w)))
			           ?? materials.FirstOrDefault(m => m != wood && !m.name.Contains("Black")) ?? wood;
			var woodColour = wood ? Lift(wood.color) : new Color(0.4f, 0.3f, 0.25f);
			var leafColour = leaf ? Lift(leaf.color) : woodColour;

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
