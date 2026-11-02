using System.Collections.Generic;
using FairWeather;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace HumbleAbode
{
	/// Humble Abode's ground for the Geometry Nodes graphs (Terrain/Planet Cells, PlanetSurface): the planet's own shape
	/// read back on the GPU for a whole grid at once (as PatchGround's true heights are), its sea, the wild's share of
	/// woods from the land-use map (WildScatter.WoodOf), the climate as the wild feels it (Climate.Sample with the
	/// wild's settings), and the wild's own plants (its catalogue, drawn with Fair Weather's models, copied once into
	/// vertex-coloured graph shapes: their meshes need Read/Write for a built game). Works in play (the generator's shape and sea) and in edit
	/// mode, before the spawner has made the generator (the placeholder's settings at the body's radius; the sea there
	/// the radius times the ocean level, exact for Humble Abode's level of 1).
	public class HumbleAbodeGround : IPlanetGround
	{
		private readonly CelestialBody _body;
		private readonly CelestialBodyGenerator _generator;
		private readonly CelestialBodySettings _settings;
		private LandUseMap _map;
		private bool _mapTried;

		private HumbleAbodeGround(CelestialBody body, CelestialBodyGenerator generator, CelestialBodySettings settings)
		{
			_body = body;
			_generator = generator;
			_settings = settings;
		}

		public Vector3 Centre => _body.transform.position;

		public Quaternion Rotation => _body.transform.rotation;

		public float SeaRadius => _generator ? _generator.GetOceanRadius() : _settings.shading && _settings.shading.hasOcean ? _body.radius * _settings.shading.oceanLevel : 0;

		public float[] Radii(Vector3[] directions)
		{
			CelestialBodyShape shape = _settings.shape;
			ComputeBuffer buffer = null;
			try
			{
				// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				ComputeHelper.CreateStructuredBuffer(ref buffer, directions);
				float[] heights = shape.CalculateHeights(buffer);
				float scale = _generator ? _generator.BodyScale : _body.radius;
				for (int k = 0; k < heights.Length; k++)
				{
					heights[k] *= scale;
				}
				return heights;
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
			}
		}

		public float WoodAt(Vector3 direction)
		{
			LandUseMap map = Map();
			return map == null ? 0.5f : WildScatter.WoodOf(map.At(direction).Use);
		}

		public float Density(Vector3 direction, int band, string kind)
		{
			WildCatalogue catalogue = WildScatter.Instance ? WildScatter.Instance.catalogue : WildCatalogue.Default();
			WildBand wild = catalogue[(ClimateBand)Mathf.Clamp(band, 0, ClimateSample.Bands - 1)];
			if (wild == null || !System.Enum.TryParse(kind, true, out WildKind wanted))
			{
				return 0;
			}
			LandUseMap map = Map();
			// (a settlement's or post's region grows like gardens gone wild, as the scatter has it)
			LandUse use = map == null ? LandUse.Meadow : map.At(direction).Use;
			if (use is LandUse.TownCentre or LandUse.Suburb or LandUse.Village or LandUse.CityCore or LandUse.CityDistrict)
			{
				use = LandUse.Meadow;
			}
			return wild.Density(wanted) * WildScatter.ShareOf(use, wanted);
		}

		private LandUseMap Map()
		{
			if (!_mapTried)
			{
				_mapTried = true;
				_map = LandUseMap.Load();
			}
			return _map;
		}

		public int Band(Vector3 direction, float heightAboveSea, float draw, out float wetness)
		{
			ClimateSettings settings = WildScatter.Instance ? WildScatter.Instance.climate : DefaultClimate;
			settings.planetRadius = SeaRadius > 0 ? SeaRadius : _body.radius;
			// The sea's damp on top of the latitude's own rain, from the baked field; without it a place gets its rain
			// alone, and a shore inside the dry belt would read as desert while the ground beside it reads green
			CoastMap coast = CoastMap.Load();
			ClimateSample here = Climate.Sample(direction, heightAboveSea, coast != null ? coast.At(direction) : -1, settings);
			wetness = here.wetness;
			float[] weights = { here.tropical, here.warm, here.temperate, here.boreal, here.polar };
			for (int b = 0; b < weights.Length; b++)
			{
				draw -= weights[b];
				if (draw <= 0)
				{
					return b;
				}
			}
			return weights.Length - 1;
		}

		private static readonly ClimateSettings DefaultClimate = new();

		private readonly Dictionary<(int, string), List<PlanetPlant>> _plants = new();

		public IReadOnlyList<PlanetPlant> Plants(int band, string kind)
		{
			if (_plants.TryGetValue((band, kind), out List<PlanetPlant> found))
			{
				return found;
			}
			found = new List<PlanetPlant>();
			_plants[(band, kind)] = found;
			WildCatalogue catalogue = WildScatter.Instance ? WildScatter.Instance.catalogue : WildCatalogue.Default();
			InstancePrototypes library = Library();
			WildBand wild = catalogue[(ClimateBand)Mathf.Clamp(band, 0, ClimateSample.Bands - 1)];
			if (wild == null || !library || !System.Enum.TryParse(kind, true, out WildKind wanted))
			{
				return found;
			}
			foreach (WildPlant plant in wild.plants)
			{
				if (plant.kind != wanted || plant.prototypes == null || plant.prototypes.Length == 0)
				{
					continue;
				}
				foreach (string name in plant.prototypes)
				{
					Geometry shape = Shape(library, name, out float modelHeight);
					if (shape == null)
					{
						continue;
					}
					found.Add(new PlanetPlant
					{
						Name = name, Shape = shape, ModelHeight = modelHeight, Height = plant.height, Weight = plant.weight / plant.prototypes.Length,
						Wetness = plant.wetness, MinAboveSea = plant.minAboveSea, MaxSlope = plant.maxSlope, Sink = plant.sink, FollowGround = plant.followGround,
					});
				}
			}
			return found;
		}

		/// Fair Weather's prototype library: the wild's own, else any loaded (the scene's Fair Weather holds it)
		private static InstancePrototypes Library()
		{
			if (WildScatter.Instance && WildScatter.Instance.prototypes)
			{
				return WildScatter.Instance.prototypes;
			}
			InstancePrototypes[] loaded = Resources.FindObjectsOfTypeAll<InstancePrototypes>();
			return loaded.Length > 0 ? loaded[0] : null;
		}

		private static readonly Dictionary<string, (Geometry shape, float height)> Shapes = new();

		/// A prototype's near parts as one vertex-coloured shape in metres (its model matrix applied), its foot at the
		/// origin, and its height; null if there's no such prototype or its meshes can't be read
		private static Geometry Shape(InstancePrototypes library, string name, out float height)
		{
			height = 1;
			if (Shapes.TryGetValue(name, out (Geometry shape, float height) known))
			{
				height = known.height;
				return known.shape;
			}
			int index = library.IndexOf(name);
			if (index < 0)
			{
				return null;
			}
			InstancePrototypes.Prototype prototype = library.prototypes[index];
			MeshData mesh = new MeshData();
			List<Color> colours = new List<Color>();
			float top = 0;
			foreach (InstancePrototypes.Part part in prototype.near)
			{
				if (!part.mesh || (!part.mesh.isReadable && !Application.isEditor))
				{
					continue;
				}
				Vector3[] vertices = part.mesh.vertices;
				int first = mesh.Positions.Count;
				foreach (Vector3 v in vertices)
				{
					Vector3 p = prototype.model.MultiplyPoint3x4(v);
					mesh.AddPoint(p);
					top = Mathf.Max(top, p.y);
				}
				Color colour = !part.material ? Color.white : part.material.HasProperty("_BaseColor") ? part.material.GetColor("_BaseColor") : part.material.HasProperty("_Color") ? part.material.GetColor("_Color") : Color.white;
				// A vertex-coloured prototype (the code-built bushes and trees: one white material) takes its faces'
				// colours from its vertices
				Color[] vertexColours = part.material && part.material.HasProperty("_UseVertexColour") && part.material.GetFloat("_UseVertexColour") > 0.5f ? part.mesh.colors : null;
				bool byVertex = vertexColours != null && vertexColours.Length == vertices.Length;
				int[] triangles = part.mesh.GetTriangles(part.submesh);
				for (int t = 0; t + 2 < triangles.Length; t += 3)
				{
					mesh.AddFace(first + triangles[t], first + triangles[t + 1], first + triangles[t + 2]);
					if (byVertex)
					{
						Color face = (vertexColours[triangles[t]] + vertexColours[triangles[t + 1]] + vertexColours[triangles[t + 2]]) / 3;
						colours.Add(new Color(face.r * colour.r, face.g * colour.g, face.b * colour.b, colour.a));
					}
					else
					{
						colours.Add(colour);
					}
				}
			}
			Geometry shape = null;
			if (mesh.FaceCount > 0)
			{
				mesh.FaceAttrs.Set("color", colours.ToArray());
				shape = new Geometry { Mesh = mesh };
				height = Mathf.Max(0.01f, top);
			}
			Shapes[name] = (shape, height);
			return shape;
		}

		// ---- finding it: the graphs ask for the planet under a point

		private static readonly Dictionary<CelestialBody, HumbleAbodeGround> Known = new();

		/// The planet whose ground a world point is near (within half its radius above it), or null
		private static IPlanetGround Under(Vector3 world)
		{
			foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
			{
				if (body.bodyName != "Humble Abode")
				{
					continue;
				}
				CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
				if (!Known.TryGetValue(body, out HumbleAbodeGround ground) || ground._generator != generator)
				{
					// In play the spawner's generator; before it (edit mode) the placeholder's settings
					BodyPlaceholder placeholder = generator ? null : body.GetComponentInChildren<BodyPlaceholder>(true);
					CelestialBodySettings settings = generator ? generator.body : placeholder ? placeholder.bodySettings : null;
					if (!settings || !settings.shape)
					{
						continue;
					}
					ground = new HumbleAbodeGround(body, generator, settings);
					Known[body] = ground;
				}
				if ((world - ground.Centre).magnitude < ground.SeaRadius * 1.5f)
				{
					return ground;
				}
			}
			return null;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Install()
		{
			Known.Clear();
			PlanetSurface.Find = Under;
		}

#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
		private static void InstallInEditor() => PlanetSurface.Find = Under;
#endif
	}
}
