using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace Layout
{
	/// A solar garden's heads, following the sun and opening with the day (Majeric, 2026-11-02: "the panels should point at the
	/// sun and open on sunrise and close at sunset"). A head is a hub, a truss and sixteen petals, instances of shared parts
	/// (LayoutTiles), and every frame their matrices are worked out from the real sun's direction in the planet's frame, so the
	/// planet's turning needs nothing else. How far a head is open and where it points go by the sun's height at its panel
	/// alone, so a jump of the clock lands in the right pose. The fold is SolarFlower's: closing, each petal turns edge-on,
	/// then swings forward into a bud; the truss only holds together fully open
	public class SolarFlowers
	{
		private const int Petals = 16;

		/// How far a folded petal swings forward, and how far a feathered one turns edge-on (degrees)
		private const float FoldAngle = 84, TwistAngle = 90;

		/// The sun's height at a panel where its head has shut, and where it's fully open (-1 midnight, 1 overhead)
		private const float ShutBelow = -0.04f, OpenAbove = 0.14f;

		/// Where a head turns, up its mast, how far its face stands forward of that, and the petals' hinge from its middle (m)
		private const float PivotHeight = 9, PivotToFace = 0.65f, Hinge = 0.77f;

		private class Flower
		{
			public int cell;
			public Vector2 spot;
			public Vector3 foot, up;
			public Quaternion rest;
			public float open = -1;
			public LayoutTiles.Placed hub, truss;
			public readonly LayoutTiles.Placed[] petals = new LayoutTiles.Placed[Petals];
		}

		private static readonly Quaternion[] Round = MakeRound();

		private readonly List<Flower> flowers = new List<Flower>();
		private CelestialBody sun;

		/// The last frame's cost and the worst since the last look (ms), and the heads moved, for reports
		public static double LastMs { get; private set; }
		public static double WorstMs { get; set; }
		public static int Moved { get; private set; }

		private static Quaternion[] MakeRound()
		{
			Quaternion[] round = new Quaternion[Petals];
			for (int p = 0; p < Petals; p++)
			{
				round[p] = Quaternion.AngleAxis(360f * p / Petals, Vector3.up);
			}
			return round;
		}

		/// Takes on one part of a head: its hub, its truss, or its sixteen petals
		public void Add(LayoutTiles tiles, int cell, int kit, CellFeature feature, Vector3 foot, Vector3 up, Quaternion rest)
		{
			Flower flower = flowers.Find(one => one.cell == cell && one.spot == feature.at);
			if (flower == null)
			{
				flower = new Flower { cell = cell, spot = feature.at, foot = foot, up = up, rest = rest };
				flowers.Add(flower);
			}
			Matrix4x4 start = Matrix4x4.TRS(foot + up * PivotHeight, rest, Vector3.one);
			if (feature.kind == CellFeatureKind.SolarHead)
			{
				flower.hub = tiles.Add(cell, kit, start);
			}
			else if (feature.kind == CellFeatureKind.SolarTruss)
			{
				flower.truss = tiles.Add(cell, kit, start);
			}
			else
			{
				for (int p = 0; p < Petals; p++)
				{
					flower.petals[p] = tiles.Add(cell, kit, start);
				}
			}
			flower.open = -1;
		}

		public void Remove(int cell)
		{
			flowers.RemoveAll(flower => flower.cell == cell);
		}

		/// Sets every head for this frame, from where the sun is now
		public void Follow(Transform planet)
		{
			if (flowers.Count == 0)
			{
				return;
			}
			if (!sun)
			{
				foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
				{
					if (body.bodyType == CelestialBody.BodyType.Sun)
					{
						sun = body;
					}
				}
				if (!sun)
				{
					return;
				}
			}
			long started = Stopwatch.GetTimestamp();
			Vector3 toSun = planet.InverseTransformPoint(sun.Position).normalized;
			int moved = 0;
			foreach (Flower flower in flowers)
			{
				if (flower.hub == null || flower.truss == null || flower.petals[Petals - 1] == null)
				{
					continue;
				}
				float height = Vector3.Dot(toSun, flower.up);
				float open = Mathf.InverseLerp(ShutBelow, OpenAbove, height);
				if (open == 0 && flower.open == 0)
				{
					continue;
				}
				flower.open = open;
				moved++;
				Pose(flower, toSun, height, open);
			}
			Moved = moved;
			LastMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
			WorstMs = System.Math.Max(WorstMs, LastMs);
		}

		private static void Pose(Flower flower, Vector3 toSun, float height, float open)
		{
			// Up at night, swinging round to the sun as it opens; a sun under the horizon is aimed at along the horizon
			Vector3 facing = flower.up;
			if (open > 0)
			{
				Vector3 aim = height >= 0 ? toSun : (toSun - flower.up * height).normalized;
				facing = Vector3.Slerp(flower.up, aim, Mathf.SmoothStep(0, 1, open));
			}
			Quaternion head = Quaternion.FromToRotation(flower.up, facing) * flower.rest;
			Vector3 middle = flower.foot + flower.up * PivotHeight + facing * PivotToFace;
			flower.hub.local = Matrix4x4.TRS(middle, head, Vector3.one);
			flower.truss.local = Matrix4x4.TRS(middle, head, open >= 0.999f ? Vector3.one : Vector3.zero);

			// In the petal's own frame (x out along it, y to the sun, z across it): swing forward about z, turn about x
			float fold = (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(open * 2))) * FoldAngle;
			float twist = (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(open * 2 - 1))) * TwistAngle;
			Quaternion pose = Quaternion.AngleAxis(fold, Vector3.forward) * Quaternion.AngleAxis(twist, Vector3.right);
			for (int p = 0; p < Petals; p++)
			{
				Quaternion round = head * Round[p];
				flower.petals[p].local = Matrix4x4.TRS(middle + round * Vector3.right * Hinge, round * pose, Vector3.one);
			}
		}
	}
}
