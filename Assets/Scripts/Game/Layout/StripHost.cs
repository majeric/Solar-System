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
		private LayoutGround edits;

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

		public float BaseLevel => 0;

		public float Apart(Vector3 footA, Vector3 footB)
		{
			Vector3 a = space.FromLocal(footA);
			Vector3 b = space.FromLocal(footB);
			return space.Distance(a.x, a.y, b.x, b.y);
		}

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

		/// The layout's edits on heights from AskHeights, in place
		public int Edit(Vector3[] feet, float[] metres)
		{
			edits ??= LayoutGround.Read(Body.bodyName, 1);
			return edits == null ? 0 : EditMetres(edits, feet, metres);
		}

		/// The edits read heights as multiples of a radius, 1 at the base surface: a ring's radius for this is a metre
		private static int EditMetres(LayoutGround ground, Vector3[] feet, float[] metres)
		{
			for (int i = 0; i < metres.Length; i++)
			{
				metres[i] += 1;
			}
			int changed = ground.Edit(feet, metres);
			for (int i = 0; i < metres.Length; i++)
			{
				metres[i] -= 1;
			}
			return changed;
		}

		/// The layout's edits on a ring's height grid when it loads, as a planet's shape takes them in its height pass, so
		/// the ground and its colliders carry them too
		public static void EditGround(RingGrid grid, RingStrip space, string bodyName)
		{
			LayoutGround ground = LayoutGround.Read(bodyName, 1);
			if (ground == null || !ground.AnyEdits)
			{
				return;
			}
			Vector3[] feet = new Vector3[RingGrid.VertsAlong * RingGrid.VertsAcross];
			for (int chunk = 0; chunk < space.Chunks; chunk++)
			{
				float[] metres = grid.Chunk(chunk);
				for (int i = 0; i < RingGrid.VertsAlong; i++)
				{
					for (int j = 0; j < RingGrid.VertsAcross; j++)
					{
						feet[i * RingGrid.VertsAcross + j] = space.ToLocal(space.Wrap(grid.S(chunk, i)), grid.A(j), 0);
					}
				}
				EditMetres(ground, feet, metres);
			}
		}

		public float EdgeReach => 300;

		public float WoodReach => WholeRing;

		public INearGround NearGround => null;
	}
}
