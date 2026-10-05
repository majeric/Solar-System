using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	/// Kerr seeding: stands of trees grown to a cover, and the Kerr Forest example
	public partial class HeliopauseNodesTests
	{
		/// A 50 x 50 grid of cells a metre apart, seeded by Kerr's algorithm
		private static GraphResult Seeded(int seed, float cover = 0.4f, System.Func<GraphBuilder, GraphBuilder.NodeRef> canGrow = null) => Run(b =>
		{
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 49f).Set("Size Y", 49f).Set("Vertices X", 50).Set("Vertices Y", 50);
			GraphBuilder.NodeRef kerr = b.Node("Terrain/Kerr Seeding").From(grid, "Mesh", "Cells").Set("Initial Trees", 5).Set("Seed Radius", 2.5f).Set("Seed Strength", 0.15f)
				.Set("Decay", 0.2f).Set("Target Cover", cover).Set("Seed", seed);
			if (canGrow != null)
			{
				kerr.From(canGrow(b), "Result", "Can Grow");
			}
			b.Output(kerr, "Trees");
			b.Graph.AddOutput("Cover", ValueKind.Float);
			b.Graph.Link(kerr.Data.id, "Cover", b.OutputNode.Data.id, "Cover");
		});

		/// Groups of points that touch (within 1.5 m: a cell and its diagonal neighbours)
		private static int Stands(IList<Vector3> points)
		{
			bool[] seen = new bool[points.Count];
			int stands = 0;
			for (int i = 0; i < points.Count; i++)
			{
				if (seen[i])
				{
					continue;
				}
				stands++;
				Stack<int> stack = new Stack<int>();
				stack.Push(i);
				seen[i] = true;
				while (stack.Count > 0)
				{
					int a = stack.Pop();
					for (int j = 0; j < points.Count; j++)
					{
						if (seen[j] || (points[a] - points[j]).sqrMagnitude > 1.5f * 1.5f)
						{
							continue;
						}
						seen[j] = true;
						stack.Push(j);
					}
				}
			}

			return stands;
		}

		[Test]
		public void KerrSeedingGrowsAFewStandsToTheCoverAskedFor()
		{
			GraphResult r = Seeded(7);
			List<Vector3> trees = r.Geometry.Points.Positions;
			float cover = trees.Count / 2500f;
			Assert.That(cover, Is.InRange(0.4f, 0.55f), "stops at the target cover (a round can overshoot a little)");
			Assert.AreEqual(cover, (float)r.Outputs["Cover"], 1e-4f);
			// Forest-like: the trees stand in a few stands that grew from five first trees, where the same number of
			// trees scattered at random over the cells fall into a great many groups
			List<Vector3> random = new List<Vector3>();
			for (int j = 0; j < 50; j++)
			{
				for (int i = 0; i < 50; i++)
			{
				if (GeoRandom.Value(j * 50 + i, 3) < cover)
				{
					random.Add(new Vector3(i, 0, j));
				}
			}
			}
			int stands = Stands(trees);
			Assert.Less(stands, 25, "a few stands");
			Assert.Greater(Stands(random), 3 * stands, "random trees scatter into many more groups");
			// The first trees are the oldest; ages run from 1 down
			float[] ages = r.Geometry.Points.Attrs.Get("age").Floats();
			Assert.AreEqual(5, ages.Count(a => a == 1f), "the five first trees");
			Assert.IsTrue(ages.All(a => a >= 0 && a <= 1));
		}

		[Test]
		public void KerrSeedingIsTheSameForTheSameSeedAndKeepsToWhereTreesCanGrow()
		{
			List<Vector3> a = Seeded(7).Geometry.Points.Positions;
			List<Vector3> again = Seeded(7).Geometry.Points.Positions;
			List<Vector3> other = Seeded(8).Geometry.Points.Positions;
			CollectionAssert.AreEqual(a, again, "same seed, same forest");
			CollectionAssert.AreNotEqual(a, other, "another seed, another forest");
			// Only on the west half: nothing grows east of x = 0
			GraphResult west = Seeded(7, 0.3f, b => b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 0f)
				.From(b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector"), "X", "A"));
			List<Vector3> trees = west.Geometry.Points.Positions;
			Assert.Greater(trees.Count, 100);
			Assert.IsTrue(trees.All(p => p.x < 0), "no tree where Can Grow is false");
		}

		[Test]
		public void KerrForestExampleGrowsTreesOnTheGentleGround()
		{
			GraphBuilder b = GraphBuilder.New("Kerr Forest");
			try
			{
				HeliopauseExampleGraphs.KerrForest(b);
				GraphResult r = b.Graph.Evaluate();
				Assert.AreEqual(0, r.Errors.Count, string.Join("; ", r.Errors));
				Assert.Greater(r.Geometry.Instances.Count, 100, "a forest");
				Assert.Less(r.Geometry.Instances.Count, 61 * 61 * 0.6f, "not everywhere");
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}
	}
}
