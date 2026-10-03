using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// A 50 x 50 grid of cells a metre apart, seeded by Kerr's algorithm
		private static GraphResult Seeded(int seed, float cover = 0.4f, System.Func<GraphBuilder, GraphBuilder.NodeRef> canGrow = null) => Run(b =>
		{
			var grid = b.Node("Mesh/Grid").Set("Size X", 49f).Set("Size Y", 49f).Set("Vertices X", 50).Set("Vertices Y", 50);
			var kerr = b.Node("Terrain/Kerr Seeding").From(grid, "Mesh", "Cells").Set("Initial Trees", 5).Set("Seed Radius", 2.5f).Set("Seed Strength", 0.15f)
				.Set("Decay", 0.2f).Set("Target Cover", cover).Set("Seed", seed);
			if (canGrow != null) kerr.From(canGrow(b), "Result", "Can Grow");
			b.Output(kerr, "Trees");
			b.Graph.AddOutput("Cover", ValueKind.Float);
			b.Graph.Link(kerr.Data.id, "Cover", b.OutputNode.Data.id, "Cover");
		});

		/// Groups of points that touch (within 1.5 m: a cell and its diagonal neighbours)
		private static int Stands(IList<Vector3> points)
		{
			var seen = new bool[points.Count];
			var stands = 0;
			for (var i = 0; i < points.Count; i++)
			{
				if (seen[i]) continue;
				stands++;
				var stack = new Stack<int>();
				stack.Push(i);
				seen[i] = true;
				while (stack.Count > 0)
				{
					var a = stack.Pop();
					for (var j = 0; j < points.Count; j++)
					{
						if (seen[j] || (points[a] - points[j]).sqrMagnitude > 1.5f * 1.5f) continue;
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
			var r = Seeded(7);
			var trees = r.Geometry.Points.Positions;
			var cover = trees.Count / 2500f;
			Assert.That(cover, Is.InRange(0.4f, 0.55f), "stops at the target cover (a round can overshoot a little)");
			Assert.AreEqual(cover, (float)r.Outputs["Cover"], 1e-4f);
			// Forest-like: the trees stand in a few stands that grew from five first trees, where the same number of
			// trees scattered at random over the cells fall into a great many groups
			var random = new List<Vector3>();
			for (var j = 0; j < 50; j++)
			for (var i = 0; i < 50; i++)
				if (GeoRandom.Value(j * 50 + i, 3) < cover) random.Add(new Vector3(i, 0, j));
			var stands = Stands(trees);
			Assert.Less(stands, 25, "a few stands");
			Assert.Greater(Stands(random), 3 * stands, "random trees scatter into many more groups");
			// The first trees are the oldest; ages run from 1 down
			var ages = r.Geometry.Points.Attrs.Get("age").Floats();
			Assert.AreEqual(5, ages.Count(a => a == 1f), "the five first trees");
			Assert.IsTrue(ages.All(a => a >= 0 && a <= 1));
		}

		[Test]
		public void KerrSeedingIsTheSameForTheSameSeedAndKeepsToWhereTreesCanGrow()
		{
			var a = Seeded(7).Geometry.Points.Positions;
			var again = Seeded(7).Geometry.Points.Positions;
			var other = Seeded(8).Geometry.Points.Positions;
			CollectionAssert.AreEqual(a, again, "same seed, same forest");
			CollectionAssert.AreNotEqual(a, other, "another seed, another forest");
			// Only on the west half: nothing grows east of x = 0
			var west = Seeded(7, 0.3f, b => b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 0f)
				.From(b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector"), "X", "A"));
			var trees = west.Geometry.Points.Positions;
			Assert.Greater(trees.Count, 100);
			Assert.IsTrue(trees.All(p => p.x < 0), "no tree where Can Grow is false");
		}

		[Test]
		public void SlopeMeasuresTheGroundsSteepness()
		{
			// A plane tilted 30 degrees: every point reads 30; the same plane level reads 0
			foreach (var tilt in new[] { 0f, 30f })
			{
				var r = Run(b =>
				{
					var plane = b.Node("Geometry/Transform").Set("Rotation", new Vector3(tilt, 0, 0)).From(b.Node("Mesh/Grid").Set("Vertices X", 3).Set("Vertices Y", 3), "Mesh", "Geometry");
					var slope = b.Node("Terrain/Slope");
					b.Output(b.Node("Attribute/Store Named Attribute").Setting("Domain", "Point").Set("Name", "slope").From(plane, "Geometry", "Geometry").From(slope, "Angle", "Value"));
				});
				foreach (var angle in r.Geometry.Mesh.PointAttrs.Get("slope").Floats()) Assert.AreEqual(tilt, angle, 0.01f);
			}
		}

		[Test]
		public void HeightfieldIsNoiseHillsThatFaceUpAndChangeWithTheSeed()
		{
			MeshData Hills(int seed) => Run(b => b.Output(b.Node("Terrain/Heightfield").Set("Vertices X", 21).Set("Vertices Y", 11).Set("Height", 5f).Set("Seed", seed), "Mesh")).Geometry.Mesh;
			var m = Hills(1);
			Assert.AreEqual(21 * 11, m.PointCount);
			Assert.AreEqual(20 * 10, m.FaceCount);
			Assert.IsTrue(m.Positions.All(p => p.y >= 0 && p.y <= 5), "between 0 and Height");
			Assert.Greater(m.Positions.Max(p => p.y) - m.Positions.Min(p => p.y), 0.5f, "hills, not flat");
			for (var f = 0; f < m.FaceCount; f++) Assert.Greater(m.FaceNormal(f).y, 0, "faces up");
			CollectionAssert.AreEqual(m.Positions, Hills(1).Positions, "the same seed, the same ground");
			CollectionAssert.AreNotEqual(m.Positions, Hills(2).Positions);
		}

		[Test]
		public void KerrForestExampleGrowsTreesOnTheGentleGround()
		{
			var b = GraphBuilder.New("Kerr Forest");
			try
			{
				ExampleGraphs.KerrForest(b);
				var r = b.Graph.Evaluate();
				Assert.AreEqual(0, r.Errors.Count, string.Join("; ", r.Errors));
				Assert.Greater(r.Geometry.Instances.Count, 100, "a forest");
				Assert.Less(r.Geometry.Instances.Count, 61 * 61 * 0.6f, "not everywhere");
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}
	}
}
