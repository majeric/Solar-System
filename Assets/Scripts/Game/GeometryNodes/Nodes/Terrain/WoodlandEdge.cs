using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The woodland's edge band (Majeric's landscaping research, 2026-10-07: "a real edge band from distance to the
	/// stand edge"): a wood does not stop dead at its last tree. Coming out of one you pass full-grown timber, then
	/// lower edge trees open to the wind, a belt of shrubs, a fringe of taller herbs in their shelter, and at last open
	/// meadow. All of it goes by one number, how many cells a cell lies from the wood's edge: positive into the wood
	/// (1 the last cells with trees, counting up into its body), negative out in the open (-1 the first cells without).
	/// The bake (WildMapBaker) and the game (WildScatter) read the band through this one class, so the two agree.
	public static class WoodlandEdge
	{
		/// How far the band is followed either side of the edge, in cells (depths are capped here)
		public const int Reach = 6;

		/// How deep into a wood, in cells, trees stand at their full height
		public const int Body = 4;

		/// How tall the last ring of trees grows, as a share of its full height
		public const float EdgeTree = 0.6f;

		/// How far out the shrub belt holds, and where it has faded away, in cells
		public const int BeltInner = 2, Belt = 5;

		/// How far out the herb fringe reaches, in cells, and its patches at its thickest and under the trees, as
		/// shares of the open meadow's own
		public const int Fringe = 5;
		public const float FringeMost = 2, UnderTrees = 1.5f;

		/// Every cell's depth from the wood's edge over a rectangle of cells, from which of them hold a tree: positive
		/// into the wood, negative out in the open, capped at Reach either way. Cells within Reach of the rectangle's
		/// own border take their depth from what is in it, so a window widened by Reach gives the same depths inside it
		/// as the whole face would.
		public static sbyte[] Depths(bool[] treed, int width, int height)
		{
			byte[] toTree = Distance(treed, width, height, Reach);
			bool[] open = new bool[treed.Length];
			for (int k = 0; k < treed.Length; k++)
			{
				open[k] = !treed[k];
			}
			byte[] toOpen = Distance(open, width, height, Reach);
			sbyte[] depths = new sbyte[treed.Length];
			for (int k = 0; k < treed.Length; k++)
			{
				depths[k] = (sbyte)(treed[k] ? toOpen[k] : -toTree[k]);
			}
			return depths;
		}

		/// How far each cell of a rectangle is from the nearest marked one, in cells (0 on a marked cell, capped at
		/// cap): a two-pass chamfer (a step 1 along a row or column, 1.4 across a corner)
		public static byte[] Distance(bool[] marked, int width, int height, int cap)
		{
			const float Corner = 1.4142f;
			float[] d = new float[marked.Length];
			for (int k = 0; k < d.Length; k++)
			{
				d[k] = marked[k] ? 0 : cap;
			}
			for (int j = 0; j < height; j++)
			{
				for (int i = 0; i < width; i++)
				{
					int k = j * width + i;
					if (i > 0)
					{
						d[k] = Mathf.Min(d[k], d[k - 1] + 1);
					}
					if (j > 0)
					{
						d[k] = Mathf.Min(d[k], d[k - width] + 1);
					}
					if (i > 0 && j > 0)
					{
						d[k] = Mathf.Min(d[k], d[k - width - 1] + Corner);
					}
					if (i < width - 1 && j > 0)
					{
						d[k] = Mathf.Min(d[k], d[k - width + 1] + Corner);
					}
				}
			}
			for (int j = height - 1; j >= 0; j--)
			{
				for (int i = width - 1; i >= 0; i--)
				{
					int k = j * width + i;
					if (i < width - 1)
					{
						d[k] = Mathf.Min(d[k], d[k + 1] + 1);
					}
					if (j < height - 1)
					{
						d[k] = Mathf.Min(d[k], d[k + width] + 1);
					}
					if (i < width - 1 && j < height - 1)
					{
						d[k] = Mathf.Min(d[k], d[k + width + 1] + Corner);
					}
					if (i > 0 && j < height - 1)
					{
						d[k] = Mathf.Min(d[k], d[k + width - 1] + Corner);
					}
				}
			}
			byte[] result = new byte[marked.Length];
			for (int k = 0; k < result.Length; k++)
			{
				result[k] = (byte)Mathf.Min(cap, Mathf.RoundToInt(d[k]));
			}
			return result;
		}

		/// How tall a tree grows at this depth, as a share of its full height: full-grown Body cells into the wood,
		/// down to EdgeTree at the last ring, where the light and the wind get at it
		public static float TreeHeight(float depth) => Mathf.Lerp(EdgeTree, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, Body, depth)));

		/// How strongly a thicket may start in an open cell at this depth (a weight for Kerr's first trees): the shrub
		/// belt, full where the wood's shade and shelter end and faded away Belt cells out. Nothing under the trees.
		public static float ShrubBelt(float depth) => depth >= 0 ? 0 : Mathf.Lerp(1, 0, Mathf.InverseLerp(-BeltInner, -Belt, depth));

		/// How many patches of ground plants a cell grows at this depth, as a share of the open meadow's own: the herb
		/// fringe thickest just outside the trees and the meadow's own Fringe cells out; the shade plants' own within
		public static float HerbFringe(float depth) => depth >= 1 ? UnderTrees : Mathf.Lerp(FringeMost, 1, Mathf.InverseLerp(-1, -Fringe, depth));
	}
}
