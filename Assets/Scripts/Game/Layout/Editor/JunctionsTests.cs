using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Where ways meet (Junctions): each way stops where its edges meet its neighbours', and the patch between fills the
	/// rest, with no gap and no overlap
	public class JunctionsTests
	{
		private static Vector2 At(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

		[Test]
		public void ATeeStopsEveryWayAtTheCrossingWaysEdge()
		{
			List<Vector2> outline = new List<Vector2>();
			float[] trims = Junctions.Solve(new[] { At(0), At(90), At(180) }, new[] { 2f, 2f, 2f }, outline);
			Assert.AreEqual(2, trims[0], 1e-4f);
			Assert.AreEqual(2, trims[1], 1e-4f);
			Assert.AreEqual(2, trims[2], 1e-4f);
			// The patch is the square where the three meet
			Assert.AreEqual(16, Junctions.Area(outline), 1e-3f);
		}

		[Test]
		public void AWayRunningStraightOnNeedsNoPatch()
		{
			List<Vector2> outline = new List<Vector2>();
			float[] trims = Junctions.Solve(new[] { At(30), At(210) }, new[] { 2f, 2f }, outline);
			Assert.AreEqual(0, trims[0], 1e-4f);
			Assert.AreEqual(0, trims[1], 1e-4f);
			Assert.AreEqual(0, Junctions.Area(outline), 1e-3f);
		}

		[Test]
		public void ALoneWayEndsSquarePastTheNode()
		{
			List<Vector2> outline = new List<Vector2>();
			float[] trims = Junctions.Solve(new[] { At(45) }, new[] { 2f }, outline);
			Assert.AreEqual(-2, trims[0], 1e-4f);
			Assert.AreEqual(0, outline.Count);
		}

		[Test]
		public void ABendFillsItsOutsideAndStopsAtItsInside()
		{
			// Two ways at a right angle: they stop where their inside edges cross, the patch fills the outside corner
			List<Vector2> outline = new List<Vector2>();
			float[] trims = Junctions.Solve(new[] { At(0), At(90) }, new[] { 2f, 2f }, outline);
			Assert.AreEqual(2, trims[0], 1e-4f);
			Assert.AreEqual(2, trims[1], 1e-4f);
			// The square where they cross, its outside corner mitred
			Assert.AreEqual(16, Junctions.Area(outline), 1e-3f);
		}

		[Test]
		public void ANarrowForkStopsWithinItsReach()
		{
			List<Vector2> outline = new List<Vector2>();
			float[] trims = Junctions.Solve(new[] { At(0), At(5), At(180) }, new[] { 2f, 2f, 2f }, outline);
			foreach (float trim in trims)
			{
				Assert.LessOrEqual(trim, 8.001f);
			}
			Assert.Greater(Junctions.Area(outline), 0);
		}
	}
}
