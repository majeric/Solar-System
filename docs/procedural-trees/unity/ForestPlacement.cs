using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tutorial.Trees
{
	/// Where the trees go. Three ways of choosing positions on a rectangle of ground, from the cheapest up:
	/// a jittered grid, Poisson-disc sampling, and Kerr's seeding, which grows a forest outwards from a few trees
	/// the way a real one spreads. Each returns positions in metres; the caller decides what stands on them.
	public static class ForestPlacement
	{
		/// One tree per cell of a grid, moved a random share of the cell from its centre. Even coverage, no two
		/// trunks together, and any cell can be regenerated on its own from its own seed: this is how Fair Weather
		/// places its groves (EcologyNode.cs, treeCell) and Humble Abode its wild (WildScatter.cs, treeJitter).
		public static List<Vector2> JitteredGrid(float width, float depth, float cell, float jitter, int seed)
		{
			var points = new List<Vector2>();
			for (var j = 0; j * cell < depth; j++)
			{
				for (var i = 0; i * cell < width; i++)
				{
					// Each cell's own random stream: the same cell gives the same tree whichever run asks
					var rng = new System.Random(seed ^ (i * 73856093) ^ (j * 19349663));
					var x = (i + 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter) * cell;
					var y = (j + 0.5f + ((float)rng.NextDouble() - 0.5f) * jitter) * cell;
					points.Add(new Vector2(x, y));
				}
			}

			return points;
		}

		/// Bridson's fast Poisson-disc sampling (2007): points at least r apart, as many as fit. A grid of cell
		/// size r / sqrt(2) holds at most one point per cell, so the distance check looks at a 5 by 5 block of
		/// cells instead of every point. Each new point is tried k times in the ring between r and 2r round an
		/// active point; a point that fails k times is retired.
		public static List<Vector2> PoissonDisc(float width, float depth, float r, int seed, int k = 30)
		{
			var rng = new System.Random(seed);
			var cell = r / Mathf.Sqrt(2);
			var cols = Mathf.CeilToInt(width / cell);
			var rows = Mathf.CeilToInt(depth / cell);
			var grid = new int[cols * rows];
			for (var g = 0; g < grid.Length; g++) grid[g] = -1;
			var points = new List<Vector2>();
			var active = new List<int>();

			void Accept(Vector2 p)
			{
				grid[(int)(p.y / cell) * cols + (int)(p.x / cell)] = points.Count;
				active.Add(points.Count);
				points.Add(p);
			}

			bool Fits(Vector2 p)
			{
				if (p.x < 0 || p.y < 0 || p.x >= width || p.y >= depth) return false;
				var ci = (int)(p.x / cell);
				var cj = (int)(p.y / cell);
				for (var j = Mathf.Max(0, cj - 2); j <= Mathf.Min(rows - 1, cj + 2); j++)
				{
					for (var i = Mathf.Max(0, ci - 2); i <= Mathf.Min(cols - 1, ci + 2); i++)
					{
						var other = grid[j * cols + i];
						if (other >= 0 && (points[other] - p).sqrMagnitude < r * r) return false;
					}
				}

				return true;
			}

			Accept(new Vector2((float)rng.NextDouble() * width, (float)rng.NextDouble() * depth));
			while (active.Count > 0)
			{
				var slot = rng.Next(active.Count);
				var from = points[active[slot]];
				var placed = false;
				for (var tries = 0; tries < k; tries++)
				{
					var angle = (float)rng.NextDouble() * Mathf.PI * 2;
					var distance = r * (1 + (float)rng.NextDouble());
					var candidate = from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
					if (!Fits(candidate)) continue;
					Accept(candidate);
					placed = true;
					break;
				}

				if (!placed)
				{
					active[slot] = active[^1];
					active.RemoveAt(active.Count - 1);
				}
			}

			return points;
		}

		/// Kerr's forest seeding (2004, written up in 2014): a grid of cells, a few trees to start, and rounds of
		/// growth. Each round the seeds on the ground decay by ds; cells sprout a tree with a chance that rises
		/// with the seed lying there; then every tree drops Ss seed on the cells within Rs of it. Where canopies
		/// overlap the seed piles up, so the forest fills in from its edges and closes over, and stops at the cover
		/// asked for. The result is patches: stands with clear ground between, which is how woods look from above.
		public class Seeder
		{
			public readonly bool[,] Trees;
			public readonly float[,] Seeds;
			public readonly int Cols, Rows;
			public float Cover => (float)_count / (Cols * Rows);

			private readonly System.Random _rng;
			private int _count;

			public Seeder(int cols, int rows, int initialTrees, int seed)
			{
				Cols = cols;
				Rows = rows;
				Trees = new bool[cols, rows];
				Seeds = new float[cols, rows];
				_rng = new System.Random(seed);
				for (var k = 0; k < initialTrees; k++) Plant(_rng.Next(cols), _rng.Next(rows));
			}

			private void Plant(int i, int j)
			{
				if (Trees[i, j]) return;
				Trees[i, j] = true;
				_count++;
			}

			/// One round of growth. Returns false once the cover is reached.
			public bool Step(float seedRadius, float seedStrength, float decay, float targetCover)
			{
				if (Cover >= targetCover) return false;

				// Decay, then sprouting: the chance is the seed lying in the cell, capped at one
				for (var j = 0; j < Rows; j++)
				{
					for (var i = 0; i < Cols; i++)
					{
						Seeds[i, j] *= decay;
						if (!Trees[i, j] && _rng.NextDouble() < Seeds[i, j]) Plant(i, j);
					}
				}

				// Seeding: every tree drops seed on the cells under its canopy, less towards the edge
				var reach = Mathf.CeilToInt(seedRadius);
				for (var j = 0; j < Rows; j++)
				{
					for (var i = 0; i < Cols; i++)
					{
						if (!Trees[i, j]) continue;
						for (var dj = -reach; dj <= reach; dj++)
						{
							for (var di = -reach; di <= reach; di++)
							{
								var x = i + di;
								var y = j + dj;
								if (x < 0 || y < 0 || x >= Cols || y >= Rows) continue;
								var d = Mathf.Sqrt(di * di + dj * dj) / seedRadius;
								if (d <= 1) Seeds[x, y] += seedStrength * (1 - d);
							}
						}
					}
				}

				return true;
			}
		}
	}
}
