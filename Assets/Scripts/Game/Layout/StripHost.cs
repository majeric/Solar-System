using System;
using UnityEngine;

namespace Layout
{
	/// A ring's facts for the streamers: its surface, frame, cells and water, and heights answered at once from the baked
	/// grid rather than asked of a planet's shape. Becomes the ring's ILayoutHost when that interface lands
	/// (docs/shared-builder-plan.md). Reads the same files the planet's streamers do
	public class StripHost
	{
		public readonly CelestialBody Body;
		public readonly StripSurface Surface;
		public readonly IRotatingFrame Frame;
		public readonly WorldCells Cells;
		public readonly float SeaLevel;

		private readonly WorldHeights heights;
		private readonly FairWeather.RingStrip space;

		public StripHost(CelestialBody body)
		{
			string folder = GameAssets.Data("Assets/Generated/Layout");
			heights = WorldHeights.FromBytes(System.IO.File.ReadAllBytes($"{folder}/{body.bodyName} Heights.bytes"));
			space = ((StripGrid)heights.Grid).Space;
			Body = body;
			Surface = new StripSurface(space);
			Frame = RotatingFrame.Of(body);
			Cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{folder}/{body.bodyName} Cells.bytes"));
			SeaLevel = space.WaterLevel;
		}

		/// The ground's height over each foot, in metres. Answered before this returns: a ring's heights need no GPU
		public void AskHeights(Vector3[] feet, Action<float[]> answer)
		{
			float[] metres = new float[feet.Length];
			for (int i = 0; i < feet.Length; i++)
			{
				metres[i] = heights.HeightAt(feet[i]);
			}
			answer(metres);
		}

		/// Where a thing stands, at a height over a foot
		public Vector3 Stand(Vector3 foot, float height) => heights.Grid.Lift(foot, height);
	}
}
