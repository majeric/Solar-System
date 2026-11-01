using System;
using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// A ring's answers for what streams on it. Its ground is a baked lattice, so heights come back at once, in metres; its
	/// water stands at one level; and it has no horizon, so its woods reach right round to the far side
	public sealed class StripHost : ILayoutHost
	{
		/// Further than the ring is across, so the far side stays built
		private const float WholeRing = 3300;

		private readonly RingStrip space = GroundSpace.Ring;
		private WorldHeights heights;

		public StripHost(CelestialBody body)
		{
			Body = body;
		}

		public CelestialBody Body { get; }

		public ISurface Surface => LayoutSurfaces.For(Body.bodyName);

		public bool Ready => true;

		public bool TerrainReady => true;

		public float Scale => 1;

		public float SeaRadius => space.Radius - space.WaterLevel;

		public float SeaLevel => space.WaterLevel;

		public float HorizonFrom(Vector3 point) => float.PositiveInfinity;

		/// Answered before this returns: a ring's heights need no GPU
		public void AskHeights(Vector3[] feet, Action<float[]> got)
		{
			heights ??= WorldHeights.FromBytes(System.IO.File.ReadAllBytes($"{GameAssets.Data("Assets/Generated/Layout")}/{Body.bodyName} Heights.bytes"));
			float[] metres = new float[feet.Length];
			for (int i = 0; i < feet.Length; i++)
			{
				metres[i] = heights.HeightAt(feet[i]);
			}
			got(metres);
		}

		public int Edit(Vector3[] feet, float[] metres) => 0;

		public float EdgeReach => 300;

		public float WoodReach => WholeRing;

		public INearGround NearGround => null;
	}
}
