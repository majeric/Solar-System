using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Rocks placed from the ground's geology on a square grid of heights (Majeric, 2026-10-07: "Do the rocks from
	/// geology next", after the research report "Wild by Design"): every stone has a cause. Tors on hilltops and knolls,
	/// with clitter (boulders) trailing downhill from them; outcrops on steep ridges, with shorter trails; scree below
	/// cliffs, small stones near the top and the big ones rolled to the foot; stones along stream beds (where the water
	/// from many cells gathers: flow accumulation, steepest descent); and the odd erratic train on open ground. The rest of
	/// the land stays bare. Each cell gets a role: 0 none, 1 a small stone, 2 a member of a group, 3 a parent (a boulder).
	/// A tor is its summit cell and the four round it all parents (Majeric, 2026-10-07: "make tors a stack of
	/// boulders"): the runtime reads a parent beside two or more others as a tor's core and stacks boulders there.
	public static class RockGeology
	{
		public const byte None = 0, Small = 1, Member = 2, Parent = 3;

		/// The pass's numbers: chances are per qualifying cell, before the land's rock density scales them
		public struct Settings
		{
			public float TorChance, OutcropChance, ErraticChance, ScreeChance, StreamChance;
			/// Slopes (degrees): a cliff's, the least for a ridge's outcrop, the most for an erratic
			public float CliffSlope, OutcropSlope, ErraticSlope;
			/// Cells of catchment that make a stream, and the least slope its bed keeps stones on
			public int StreamCells;
			public float StreamSlope;
			/// Trail lengths in cells: tors', outcrops', erratics' and scree's
			public int TorTrail, OutcropTrail, ErraticTrail, ScreeLength;

			public static Settings Default => new()
			{
				TorChance = 0.6f, OutcropChance = 0.015f, ErraticChance = 0.0002f, ScreeChance = 0.12f, StreamChance = 0.25f,
				CliffSlope = 38, OutcropSlope = 14, ErraticSlope = 10, StreamCells = 300, StreamSlope = 2,
				TorTrail = 14, OutcropTrail = 6, ErraticTrail = 4, ScreeLength = 6,
			};
		}

		/// Rocks for one grid of size by size cells: height (m) and slope (degrees) per cell, row by row, and the land's
		/// rock density per cell (0 none: the sea, the ice; 1 a band's ordinary share). Seeds hash from id + the cell's index,
		/// so a face of a planet-wide grid passes its first cell's number as id.
		public static byte[] Place(int size, float[] height, float[] slope, float[] density, int seed, int id, Settings settings)
		{
			int n = size * size;
			byte[] roles = new byte[n];
			float Draw(int k, int salt) => GeoRandom.Value(id + k, seed, salt);

			// The water: each cell's steepest way down, and how many cells drain through it
			int[] down = new int[n];
			for (int k = 0; k < n; k++)
			{
				down[k] = Downhill(size, height, k);
			}
			int[] order = new int[n];
			float[] keys = new float[n];
			for (int k = 0; k < n; k++)
			{
				order[k] = k;
				keys[k] = -height[k];
			}
			System.Array.Sort(keys, order);
			int[] flow = new int[n];
			foreach (int k in order)
			{
				flow[k]++;
				if (down[k] >= 0)
				{
					flow[down[k]] += flow[k];
				}
			}

			void Set(int k, byte role)
			{
				if (k >= 0 && density[k] > 0 && role > roles[k])
				{
					roles[k] = role;
				}
			}

			// A group: the parent, then members trailing down the steepest way with small stones beside them, thinning out
			void Trail(int k, int length, int salt)
			{
				Set(k, Parent);
				int at = k;
				for (int step = 1; step <= length; step++)
				{
					int next = down[at];
					if (next < 0)
					{
						break;
					}
					float fade = 1 - step / (float)(length + 1);
					if (Draw(next, salt + step) < 0.5f + 0.45f * fade)
					{
						Set(next, Member);
					}
					int i = next % size, j = next / size;
					for (int side = 0; side < 2; side++)
					{
						int di = Draw(next, salt + 40 + step * 2 + side) < 0.5f ? -1 : 1;
						int dj = Draw(next, salt + 80 + step * 2 + side) < 0.5f ? -1 : 1;
						int a = i + (side == 0 ? di : 0), b = j + (side == 0 ? 0 : dj);
						if (a >= 0 && b >= 0 && a < size && b < size && Draw(next, salt + 120 + step * 2 + side) < 0.45f * fade)
						{
							Set(b * size + a, Small);
						}
					}
					at = next;
				}
			}

			for (int k = 0; k < n; k++)
			{
				if (density[k] <= 0)
				{
					continue;
				}
				float d = density[k];
				// Tors: hilltops and knolls (the highest cell of the 5 by 5 round it)
				if (Peak(size, height, k) && Draw(k, 1) < settings.TorChance * d)
				{
					Trail(k, settings.TorTrail, 1000);
					int ti = k % size, tj = k / size;
					foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
					{
						int a = ti + di, b = tj + dj;
						if (a >= 0 && b >= 0 && a < size && b < size)
						{
							Set(b * size + a, Parent);
						}
					}
				}
				// Outcrops: on steep ridges (higher than its neighbours across at least two ways)
				else if (slope[k] > settings.OutcropSlope && Ridge(size, height, k) && Draw(k, 2) < settings.OutcropChance * d)
				{
					Trail(k, settings.OutcropTrail, 2000);
				}
				// Erratics: a lone boulder and a short train on open, gentle ground
				else if (slope[k] < settings.ErraticSlope && Draw(k, 3) < settings.ErraticChance * d)
				{
					Trail(k, settings.ErraticTrail, 3000);
				}

				// Scree below cliffs: small stones near the top of the fan, larger lower down, boulders at its foot
				if (slope[k] > settings.CliffSlope && Draw(k, 4) < settings.ScreeChance * d)
				{
					int at = k;
					for (int step = 1; step <= settings.ScreeLength; step++)
					{
						int next = down[at];
						if (next < 0)
						{
							break;
						}
						bool foot = step == settings.ScreeLength || slope[next] < settings.CliffSlope - 12;
						// (never on the face itself: only where the ground has eased off below it)
						if (slope[next] < settings.CliffSlope)
						{
							Set(next, foot ? (Draw(next, 50 + step) < 0.4f ? Parent : Member) : step <= settings.ScreeLength / 2 ? Small : Member);
						}
						if (foot)
						{
							break;
						}
						at = next;
					}
				}

				// Stream beds: stones in the channels of the hills (not on the grid's border, where water that would leave
				// it runs along the edge and gathers into false streams)
				int bi = k % size, bj = k / size;
				bool inside = bi > 0 && bj > 0 && bi < size - 1 && bj < size - 1;
				if (inside && flow[k] >= settings.StreamCells && slope[k] > settings.StreamSlope && Draw(k, 5) < settings.StreamChance * d)
				{
					Set(k, Draw(k, 6) < 0.3f ? Member : Small);
				}
			}
			return roles;
		}

		/// The lowest of a cell's eight neighbours if it's lower than the cell, else -1
		public static int Downhill(int size, float[] height, int k)
		{
			int i = k % size, j = k / size, best = -1;
			float lowest = height[k];
			for (int dj = -1; dj <= 1; dj++)
			{
				for (int di = -1; di <= 1; di++)
				{
					int a = i + di, b = j + dj;
					if ((di != 0 || dj != 0) && a >= 0 && b >= 0 && a < size && b < size && height[b * size + a] < lowest)
					{
						lowest = height[b * size + a];
						best = b * size + a;
					}
				}
			}
			return best;
		}

		/// The highest cell in the 5 by 5 round it, and higher than at least one of them
		private static bool Peak(int size, float[] height, int k)
		{
			int i = k % size, j = k / size;
			if (i < 2 || j < 2 || i >= size - 2 || j >= size - 2)
			{
				return false;
			}
			bool above = false;
			for (int dj = -2; dj <= 2; dj++)
			{
				for (int di = -2; di <= 2; di++)
				{
					float h = height[(j + dj) * size + i + di];
					if (h > height[k])
					{
						return false;
					}
					above |= h < height[k] - 0.5f;
				}
			}
			return above;
		}

		/// Higher than both its neighbours, by a little, along at least two of the four ways through it
		private static bool Ridge(int size, float[] height, int k)
		{
			int i = k % size, j = k / size;
			if (i < 1 || j < 1 || i >= size - 1 || j >= size - 1)
			{
				return false;
			}
			int ways = 0;
			foreach ((int di, int dj) in new[] { (1, 0), (0, 1), (1, 1), (1, -1) })
			{
				if (height[k] > height[(j + dj) * size + i + di] + 0.2f && height[k] > height[(j - dj) * size + i - di] + 0.2f)
				{
					ways++;
				}
			}
			return ways >= 2;
		}
	}
}
