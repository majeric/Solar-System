using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Wesley Kerr's forest seeding (2004, written up in 2014; docs/procedural-trees/README.md "Seeding"): the cells are
	/// the incoming points (a terrain's vertices, a grid dropped onto the ground, points on a planet). A few trees to
	/// start; then rounds: the seed lying on every cell decays, empty cells sprout with a chance equal to the seed lying
	/// there, and every tree drops seed on the cells within Seed Radius of it, less towards the edge. Where canopies
	/// overlap the seed piles up, so stands fill in from their edges and close over; an isolated stand stays a stand.
	/// It stops at Target Cover (of the cells that can grow). Kerr's intuitions: Initial Trees sets how many stands;
	/// a small Seed Radius gives tight clumps, a large one a looser wood; a high Seed Strength fills every seeded cell
	/// (round blobs); a high Decay gives many small patches. Out come the tree cells as points with "age" (1 for the
	/// first trees, falling to 0 for the last round's) and "normal"; jitter them within a cell for a natural look.
	[GeoNode("Terrain/Kerr Seeding")]
	public class KerrSeedingNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Cells");
			In("Can Grow", ValueKind.Bool, true);
			InInt("Initial Trees", 6);
			InFloat("Seed Radius", 3);
			InFloat("Seed Strength", 0.15f);
			InFloat("Decay", 0.2f);
			InFloat("Target Cover", 0.4f);
			InInt("Max Rounds", 200);
			InInt("Seed");
			OutGeometry("Trees");
			Out("Cover", ValueKind.Float);
			Out("Rounds", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Cells");
			Vector3[] positions;
			Vector3[] normals;
			AttributeSet attrs;
			if (g.Mesh != null && g.Mesh.PointCount > 0)
			{
				positions = g.Mesh.Positions.ToArray();
				normals = g.Mesh.PointNormals();
				attrs = g.Mesh.PointAttrs;
			}
			else if (g.Points != null && g.Points.Count > 0)
			{
				positions = g.Points.Positions.ToArray();
				normals = MeshOps.Normals(g, Domain.Point);
				attrs = g.Points.Attrs;
			}
			else
			{
				ctx.Set("Trees", Geometry.Empty);
				return;
			}

			var canGrow = ctx.Field("Can Grow").Bools(new FieldContext(g, Domain.Point, positions.Length));
			var planted = Grow(positions, canGrow, ctx.Int("Initial Trees"), ctx.Float("Seed Radius"), ctx.Float("Seed Strength"), ctx.Float("Decay"),
				ctx.Float("Target Cover"), ctx.Int("Max Rounds"), ctx.Int("Seed"), out var rounds, out var cover);

			var kept = new List<int>();
			for (var i = 0; i < planted.Length; i++)
			{
				if (planted[i] >= 0)
				{
					kept.Add(i);
				}
			}
			var cloud = new PointCloud();
			foreach (var i in kept)
			{
				cloud.Positions.Add(positions[i]);
			}
			cloud.Attrs.CopyFrom(attrs, kept);
			var age = new float[kept.Count];
			var normal = new Vector3[kept.Count];
			for (var k = 0; k < kept.Count; k++)
			{
				age[k] = rounds > 0 ? 1 - planted[kept[k]] / (float)rounds : 1;
				normal[k] = normals[kept[k]];
			}

			cloud.Attrs.Set("age", age);
			cloud.Attrs.Set("normal", normal);
			ctx.Set("Trees", new Geometry { Points = cloud });
			ctx.Set("Cover", cover);
			ctx.Set("Rounds", rounds);
		}

		/// The round each cell's tree was planted in (0 for the first trees), or -1 for none. Neighbours are by distance,
		/// so cells needn't be a grid; every random draw is hashed from the cell, the seed and the round, so the result
		/// doesn't depend on the order cells are visited.
		public static int[] Grow(Vector3[] cells, bool[] canGrow, int initialTrees, float seedRadius, float seedStrength, float decay, float targetCover,
			int maxRounds, int seed, out int rounds, out float cover)
		{
			var n = cells.Length;
			var planted = new int[n];
			for (var i = 0; i < n; i++)
			{
				planted[i] = -1;
			}
			rounds = 0;
			cover = 0;
			var fertile = new List<int>();
			for (var i = 0; i < n; i++)
			{
				if (canGrow[i])
				{
					fertile.Add(i);
				}
			}
			if (fertile.Count == 0)
			{
				return planted;
			}

			// The first trees: the fertile cells that draw the lowest numbers
			fertile.Sort((a, b) => GeoRandom.Value(a, seed, 1).CompareTo(GeoRandom.Value(b, seed, 1)));
			var trees = 0;
			for (var k = 0; k < Mathf.Min(initialTrees, fertile.Count); k++)
			{
				planted[fertile[k]] = 0;
				trees++;
			}

			// Each cell's neighbours within the seed radius and how much seed reaches them (1 - d / radius)
			var radius = Mathf.Max(1e-3f, seedRadius);
			var near = Neighbours(cells, radius);
			var seeds = new float[n];
			var keep = Mathf.Clamp01(1 - decay);
			for (var round = 1; round <= maxRounds; round++)
			{
				cover = trees / (float)fertile.Count;
				if (cover >= targetCover)
				{
					break;
				}
				rounds = round;
				// Decay, then sprouting: the chance is the seed lying in the cell
				foreach (var i in fertile)
				{
					seeds[i] *= keep;
					if (planted[i] < 0 && GeoRandom.Value(i, seed, 1000 + round) < seeds[i])
					{
						planted[i] = round;
						trees++;
					}
				}

				// Seeding: every tree drops seed on the cells within reach, less towards the edge
				for (var i = 0; i < n; i++)
				{
					if (planted[i] < 0)
					{
						continue;
					}
					foreach (var (j, weight) in near[i])
					{
						seeds[j] += seedStrength * weight;
					}
				}
			}

			cover = trees / (float)fertile.Count;
			return planted;
		}

		/// Grow with a fixed reach, for woods that run across cells (WoodSeeding): a fixed count of rounds and no cover counted, and
		/// every draw from a point's own id, so nothing can pass from further off than rounds times the seed radius. firstChance:
		/// each point's chance of being a first tree. Give the points in order of id and two runs over different sets agree to
		/// the last bit wherever the reach is covered. Returns each point's round (0 for the first trees), or -1 for none
		public static int[] GrowLocal(Vector3[] cells, int[] ids, float[] firstChance, float seedRadius, float seedStrength, float decay, int rounds, int seed)
		{
			int n = cells.Length;
			int[] planted = new int[n];
			for (int i = 0; i < n; i++)
			{
				planted[i] = GeoRandom.Value(ids[i], seed, 1) < firstChance[i] ? 0 : -1;
			}
			List<(int, float)>[] near = Neighbours(cells, Mathf.Max(1e-3f, seedRadius));
			float[] seeds = new float[n];
			float keep = Mathf.Clamp01(1 - decay);
			for (int round = 1; round <= rounds; round++)
			{
				for (int i = 0; i < n; i++)
				{
					seeds[i] *= keep;
					if (planted[i] < 0 && GeoRandom.Value(ids[i], seed, 1000 + round) < seeds[i])
					{
						planted[i] = round;
					}
				}
				for (int i = 0; i < n; i++)
				{
					if (planted[i] >= 0)
					{
						foreach ((int j, float weight) in near[i])
						{
							seeds[j] += seedStrength * weight;
						}
					}
				}
			}
			return planted;
		}

		/// Kerr's seeding on square grids, for maps too big for Grow's neighbour lists (a whole planet's cube-sphere faces,
		/// millions of cells): faces of size by size cells of cellSize metres, numbered face by face, row by row; a cell's
		/// neighbours are fixed offsets within the seed radius, on its own face only (seed doesn't cross a face's edge).
		/// The first trees are the fertile cells whose number draws under initialPerKm2's share of a cell's ground, times
		/// the cell's firstChance if given (so stands can start where they'd like to: bushes at the woods' edges). Faces
		/// grow on worker threads, a round at a time, to one cover over all of them. Returns each cell's planting round
		/// (0 for the first trees) or 255 for none; every draw is hashed from the cell, the seed and the round.
		public static byte[] GrowGrid(int faces, int size, float cellSize, bool[] fertile, float initialPerKm2, float seedRadius, float seedStrength,
			float decay, float targetCover, int maxRounds, int seed, out int rounds, out float cover, float[] firstChance = null)
		{
			const byte None = 255;
			int perFace = size * size;
			byte[] planted = new byte[faces * perFace];
			for (int i = 0; i < planted.Length; i++)
			{
				planted[i] = None;
			}
			rounds = 0;
			cover = 0;
			maxRounds = Mathf.Clamp(maxRounds, 0, None - 1);

			// The first trees, and how many cells can grow
			float first = initialPerKm2 * cellSize * cellSize / 1e6f;
			long fertileCells = 0, trees = 0;
			for (int i = 0; i < planted.Length; i++)
			{
				if (!fertile[i])
				{
					continue;
				}
				fertileCells++;
				if (GeoRandom.Value(i, seed, 1) < first * (firstChance != null ? firstChance[i] : 1))
				{
					planted[i] = 0;
					trees++;
				}
			}
			if (fertileCells == 0)
			{
				return planted;
			}

			// The offsets within the seed radius and how much seed reaches them (1 - d / radius)
			List<(int di, int dj, float weight)> offsets = new List<(int, int, float)>();
			int reach = Mathf.FloorToInt(seedRadius / cellSize);
			for (int dj = -reach; dj <= reach; dj++)
			{
				for (int di = -reach; di <= reach; di++)
				{
					float d = Mathf.Sqrt(di * di + dj * dj) * cellSize;
					if ((di != 0 || dj != 0) && d <= seedRadius)
					{
						offsets.Add((di, dj, 1 - d / seedRadius));
					}
				}
			}

			float[] seeds = new float[planted.Length];
			float keep = Mathf.Clamp01(1 - decay);
			long[] sprouted = new long[faces];
			for (int round = 1; round <= maxRounds; round++)
			{
				cover = trees / (float)fertileCells;
				if (cover >= targetCover)
				{
					break;
				}
				rounds = round;
				int thisRound = round;
				System.Threading.Tasks.Parallel.For(0, faces, f =>
				{
					// Decay, then sprouting: the chance is the seed lying in the cell
					long grown = 0;
					int start = f * perFace;
					for (int i = start; i < start + perFace; i++)
					{
						if (!fertile[i])
						{
							continue;
						}
						seeds[i] *= keep;
						if (planted[i] == None && seeds[i] > 0 && GeoRandom.Value(i, seed, 1000 + thisRound) < seeds[i])
						{
							planted[i] = (byte)thisRound;
							grown++;
						}
					}
					sprouted[f] = grown;

					// Seeding: every tree drops seed on the fertile cells within reach on its face, less towards the edge
					for (int j = 0; j < size; j++)
					{
						for (int i = 0; i < size; i++)
						{
							if (planted[start + j * size + i] == None)
							{
								continue;
							}
							foreach ((int di, int dj, float weight) in offsets)
							{
								int ti = i + di, tj = j + dj;
								if (ti < 0 || tj < 0 || ti >= size || tj >= size)
								{
									continue;
								}
								int target = start + tj * size + ti;
								if (fertile[target] && planted[target] == None)
								{
									seeds[target] += seedStrength * weight;
								}
							}
						}
					}
				});
				foreach (long grown in sprouted)
				{
					trees += grown;
				}
			}
			cover = trees / (float)fertileCells;
			return planted;
		}

		/// How far each cell of GrowGrid's faces is from the nearest planted one, in cells (0 a planted cell, capped at cap):
		/// a chamfer over each face, on its own face only (WoodlandEdge.Distance). For woodland edges: the shrub belt and the
		/// herb fringe go by it (Majeric, 2026-10-07)
		public static byte[] DistanceToStands(int faces, int size, byte[] planted, int cap)
		{
			int perFace = size * size;
			byte[] result = new byte[faces * perFace];
			System.Threading.Tasks.Parallel.For(0, faces, f =>
			{
				int start = f * perFace;
				bool[] stands = new bool[perFace];
				for (int k = 0; k < perFace; k++)
				{
					stands[k] = planted[start + k] != 255;
				}
				byte[] distance = WoodlandEdge.Distance(stands, size, size, cap);
				for (int k = 0; k < perFace; k++)
				{
					result[start + k] = distance[k];
				}
			});
			return result;
		}

		/// For each cell, the cells within radius and their weights, found through a hash of radius-sized boxes
		private static List<(int, float)>[] Neighbours(Vector3[] cells, float radius)
		{
			var boxes = new Dictionary<Vector3Int, List<int>>();
			Vector3Int Box(Vector3 p) => Vector3Int.FloorToInt(p / radius);
			for (var i = 0; i < cells.Length; i++)
			{
				var b = Box(cells[i]);
				if (!boxes.TryGetValue(b, out var list))
				{
					boxes[b] = list = new List<int>();
				}
				list.Add(i);
			}

			var near = new List<(int, float)>[cells.Length];
			for (var i = 0; i < cells.Length; i++)
			{
				near[i] = new List<(int, float)>();
				var b = Box(cells[i]);
				for (var x = -1; x <= 1; x++)
				{
					for (var y = -1; y <= 1; y++)
				{
					for (var z = -1; z <= 1; z++)
				{
					if (!boxes.TryGetValue(b + new Vector3Int(x, y, z), out var list))
					{
						continue;
					}
					foreach (var j in list)
					{
						var d = Vector3.Distance(cells[i], cells[j]) / radius;
						if (d <= 1)
						{
							near[i].Add((j, 1 - d));
						}
					}
				}
				}
				}
			}

			return near;
		}
	}
}
