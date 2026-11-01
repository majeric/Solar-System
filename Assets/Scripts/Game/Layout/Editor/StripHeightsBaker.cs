using FairWeather;
using FairWeather.Generation;
using UnityEngine;

namespace Layout
{
	/// Bakes Fair Weather's world heights from the ring's own height grid: the land stays as it is, and the world layout
	/// reads it through a StripGrid. The grid's corners are the height grid's, so nothing is resampled
	public static class StripHeightsBaker
	{
		private const string HeightGrid = GenStore.Root + "/height.bytes";

		public static WorldHeights Bake(string bodyName)
		{
			return Bake(bodyName, out float _);
		}

		/// Also gives the largest step (m) between neighbouring chunks' edges, which the height grid stores twice
		public static WorldHeights Bake(string bodyName, out float largestStep)
		{
			RingStrip space = GroundSpace.Ring;
			RingGrid ring = RingGrid.Load(space, HeightGrid);
			if (ring == null)
			{
				throw new System.IO.InvalidDataException($"no height grid at {HeightGrid}");
			}

			StripGrid grid = new StripGrid(space, space.Chunks * RingGrid.CellsAlong, RingGrid.CellsAcross);
			float[] metres = new float[grid.CornerCount];
			largestStep = 0;
			for (int chunk = 0; chunk < space.Chunks; chunk++)
			{
				for (int j = 0; j < RingGrid.VertsAcross; j++)
				{
					for (int i = 0; i < RingGrid.CellsAlong; i++)
					{
						metres[grid.Corner(chunk * RingGrid.CellsAlong + i, j)] = ring.Get(chunk, i, j);
					}
					largestStep = Mathf.Max(largestStep, Mathf.Abs(ring.Get(chunk, RingGrid.CellsAlong, j) - ring.Get((chunk + 1) % space.Chunks, 0, j)));
				}
			}

			return new WorldHeights(bodyName, grid, metres);
		}
	}
}
