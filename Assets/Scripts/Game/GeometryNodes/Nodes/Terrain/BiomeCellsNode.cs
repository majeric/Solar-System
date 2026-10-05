using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Candidate points for one or more of the landscape's biomes (LandscapeMap): a grid of Spacing over the map,
	/// each jittered within its cell, kept where its biome (LandscapeMap.AtScattered, so plants mingle across borders)
	/// is one of Biomes ("Forest", or "Meadow, Orchard"), and set
	/// on the ground: the landscape's own terrain tiles when they're loaded (their real surface), else the map's height.
	/// Each point carries "normal", "slope" (degrees), "height" (m), "wetness" (0..1), "biome" (its number) and
	/// "region" (which Voronoi region of the map), and for fields "crop" (LandscapeMap.Crop) and "rows along x" (1 or
	/// 0), for the graph to choose and shape what grows there.
	[GeoNode("Terrain/Biome Cells")]
	public class BiomeCellsNode : GeoNode
	{
		/// The coarse pass's step (m): the map is read this often first, and only tiles near a wanted biome are scanned
		/// at Spacing. Biome regions are tens of metres across (LandscapeMap.RegionSpacing 70), so none hides between.
		public const float CoarseStep = 8;

		/// Tests turn the coarse pass off to compare against a scan of every cell
		public static bool FullScan;

		public override void Define()
		{
			InString("Biomes", "Forest");
			InFloat("Spacing", 4);
			InFloat("Jitter", 0.8f);
			InInt("Seed");
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			var wanted = new HashSet<int>();
			foreach (var name in ctx.String("Biomes").Split(','))
			{
				if (System.Enum.TryParse<LandscapeMap.Biome>(name.Trim(), true, out var b))
				{
					wanted.Add((int)b);
				}
			}
			var spacing = Mathf.Max(0.5f, ctx.Float("Spacing"));
			var jitter = Mathf.Clamp01(ctx.Float("Jitter"));
			var seed = ctx.Int("Seed");
			var ground = new LandscapeGround(ctx.Evaluator.LocalToWorld);
			var cloud = new PointCloud();
			var normals = new List<Vector3>();
			var slopes = new List<float>();
			var heights = new List<float>();
			var wetness = new List<float>();
			var biomes = new List<int>();
			var regions = new List<int>();
			var crops = new List<int>();
			var rowsAlongX = new List<int>();
			var near = FullScan ? null : Near(wanted);
			var cells = Mathf.FloorToInt(LandscapeMap.Size / spacing);
			for (var j = 0; j < cells; j++)
			{
				for (var i = 0; i < cells; i++)
			{
				if (i == 0)
				{
					ctx.CheckBudget();
				}
				var id = j * cells + i;
				var x = (i + 0.5f + jitter * (GeoRandom.Value(id, seed, 1) - 0.5f)) * spacing;
				var z = (j + 0.5f + jitter * (GeoRandom.Value(id, seed, 2) - 0.5f)) * spacing;
				if (near != null && !Tile(near, x, z))
				{
					continue;
				}
				var biome = (int)LandscapeMap.AtScattered(x, z, id);
				if (!wanted.Contains(biome))
				{
					continue;
				}
				var p = ground.Point(x, z, out var normal);
				cloud.Positions.Add(p);
				normals.Add(normal);
				slopes.Add(Vector3.Angle(normal, Vector3.up));
				heights.Add(p.y);
				wetness.Add(LandscapeMap.Wetness(x, z));
				biomes.Add(biome);
				var region = LandscapeMap.RegionAt(x, z);
				regions.Add(region);
				LandscapeMap.Field(region, out var crop, out var alongX);
				crops.Add((int)crop);
				rowsAlongX.Add(alongX ? 1 : 0);
			}
			}

			cloud.Attrs.Grow(cloud.Positions.Count);
			cloud.Attrs.Set("normal", normals.ToArray());
			cloud.Attrs.Set("slope", slopes.ToArray());
			cloud.Attrs.Set("height", heights.ToArray());
			cloud.Attrs.Set("wetness", wetness.ToArray());
			cloud.Attrs.Set("biome", biomes.ToArray());
			cloud.Attrs.Set("region", regions.ToArray());
			cloud.Attrs.Set("crop", crops.ToArray());
			cloud.Attrs.Set("rows along x", rowsAlongX.ToArray());
			ctx.Set("Points", new Geometry { Points = cloud });
		}

		/// The coarse tiles worth scanning: those within reach of a wanted biome read on the coarse grid. The reach covers
		/// a point's scatter across a border (LandscapeMap.BorderScatter) plus a coarse step either side, so a wanted
		/// patch found between two coarse reads is still inside a marked tile.
		public static bool[,] Near(HashSet<int> wanted)
		{
			var n = Mathf.CeilToInt(LandscapeMap.Size / CoarseStep);
			var found = new bool[n, n];
			for (var j = 0; j <= n; j++)
			{
				for (var i = 0; i <= n; i++)
			{
				if (!wanted.Contains((int)LandscapeMap.At(Mathf.Min(i * CoarseStep, LandscapeMap.Size), Mathf.Min(j * CoarseStep, LandscapeMap.Size))))
				{
					continue;
				}
				// A read at a tile corner speaks for the four tiles round it
				for (var dj = -1; dj <= 0; dj++)
				{
					for (var di = -1; di <= 0; di++)
				{
					var ti = i + di;
					var tj = j + dj;
					if (ti >= 0 && tj >= 0 && ti < n && tj < n)
					{
						found[ti, tj] = true;
					}
				}
				}
			}
			}

			var reach = Mathf.CeilToInt(LandscapeMap.BorderScatter / CoarseStep) + 1;
			var near = new bool[n, n];
			for (var j = 0; j < n; j++)
			{
				for (var i = 0; i < n; i++)
			{
				if (!found[i, j])
				{
					continue;
				}
				for (var tj = Mathf.Max(0, j - reach); tj <= Mathf.Min(n - 1, j + reach); tj++)
				{
					for (var ti = Mathf.Max(0, i - reach); ti <= Mathf.Min(n - 1, i + reach); ti++)
				{
					near[ti, tj] = true;
				}
				}
			}
			}

			return near;
		}

		private static bool Tile(bool[,] near, float x, float z)
		{
			var n = near.GetLength(0);
			var i = Mathf.Clamp(Mathf.FloorToInt(x / CoarseStep), 0, n - 1);
			var j = Mathf.Clamp(Mathf.FloorToInt(z / CoarseStep), 0, n - 1);
			return near[i, j];
		}
	}

	/// The landscape's ground at a map point, in the graph's space: from its terrain tiles when they're loaded (their
	/// real surface and normal), else from LandscapeMap's heights
	public sealed class LandscapeGround
	{
		private readonly Matrix4x4 _toWorld;
		private readonly Matrix4x4 _toLocal;
		private readonly List<Terrain> _tiles = new();

		public LandscapeGround(Matrix4x4 localToWorld)
		{
			_toWorld = localToWorld;
			_toLocal = localToWorld.inverse;
			foreach (var t in Terrain.activeTerrains)
			{
				if (t && t.terrainData && t.terrainData.name.StartsWith("Tile "))
				{
					_tiles.Add(t);
				}
			}
		}

		public Vector3 Point(float x, float z, out Vector3 normal)
		{
			var world = _toWorld.MultiplyPoint3x4(new Vector3(x, 0, z));
			foreach (var t in _tiles)
			{
				var o = t.transform.position;
				var size = t.terrainData.size;
				if (world.x < o.x || world.z < o.z || world.x > o.x + size.x || world.z > o.z + size.z)
				{
					continue;
				}
				world.y = t.SampleHeight(world) + o.y;
				normal = _toLocal.MultiplyVector(t.terrainData.GetInterpolatedNormal((world.x - o.x) / size.x, (world.z - o.z) / size.z)).normalized;
				return _toLocal.MultiplyPoint3x4(world);
			}

			const float d = 1;
			var h = LandscapeMap.Height(x, z);
			normal = new Vector3(LandscapeMap.Height(x - d, z) - LandscapeMap.Height(x + d, z), 2 * d, LandscapeMap.Height(x, z - d) - LandscapeMap.Height(x, z + d)).normalized;
			return new Vector3(x, h, z);
		}
	}
}
