using NUnit.Framework;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void PoissonDensityFactorThinsWithNoDistanceMin()
		{
			// Poisson with Distance Min 0 on a 20 m square at 10 a square metre: Density Factor 0.5 keeps about half
			// the points Factor 1 does (it used to keep them all)
			int Count(float factor) => Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 20f).Set("Size Y", 20f);
				b.Output(b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 0f).Set("Density Max", 10f).Set("Density Factor", factor).From(grid, "Mesh", "Mesh"), "Points");
			}).Geometry.Points.Count;
			int all = Count(1), half = Count(0.5f);
			Assert.Greater(all, 3500, "about 4,000 points at full density");
			Assert.AreEqual(0.5f, half / (float)all, 0.05f, $"{half} of {all} kept at half density");
		}

		[Test]
		public void FlipFacesFlipsTheMeshesOfInstancesToo()
		{
			// A cube instanced on two points (both at the origin), then flipped and realised: every face of the copies
			// faces in, towards the cube's middle, as a flipped plain cube's do (instances used to be left untouched)
			var r = Run(b =>
			{
				var cube = b.Node("Mesh/Cube");
				var points = b.Node("Mesh/Points").Set("Count", 2);
				var placed = b.Node("Point/Instance on Points").From(points, "Points", "Points").From(cube, "Mesh", "Instance");
				var flipped = b.Node("Mesh/Flip Faces").From(placed, "Instances", "Mesh");
				b.Output(b.Node("Point/Realize Instances").From(flipped, "Mesh", "Geometry"), "Geometry");
			});
			var m = r.Geometry.Mesh;
			Assert.IsNotNull(m, "the copies realised into a mesh");
			Assert.AreEqual(12, m.FaceCount, "two cubes' faces");
			for (var f = 0; f < m.FaceCount; f++)
			{
				Assert.Less(UnityEngine.Vector3.Dot(m.FaceNormal(f), m.FaceCentre(f)), 0, $"face {f} still faces out");
			}
		}

		[Test]
		public void ResampleCurveCarriesPointAttributesOntoItsNewPoints()
		{
			// A 10 m line whose points carry "weight" 0 and 10: resampled to 11 points, each new point's weight is
			// blended from the two it lies between (it used to be dropped)
			var r = Run(b =>
			{
				var line = b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 10,0,0");
				var x = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
				var weighed = b.Node("Attribute/Store Named Attribute").Setting("Domain", "Point").Set("Name", "weight").From(line, "Curve", "Geometry").From(x, "X", "Value");
				b.Output(b.Node("Curve/Resample Curve").Set("Count", 11).From(weighed, "Geometry", "Curve"), "Curve");
			});
			var c = r.Geometry.Curves;
			Assert.AreEqual(11, c.PointCount);
			var weight = c.PointAttrs.Get("weight").Floats();
			for (var i = 0; i < 11; i++)
			{
				Assert.AreEqual(i, c.Positions[i].x, 1e-4f);
				Assert.AreEqual(i, weight[i], 1e-4f, "blended along the line");
			}
		}

		[Test]
		public void GraphBuilderRefusesLinksToPortsANodeDoesntHave()
		{
			var b = GraphBuilder.New();
			try
			{
				var cube = b.Node("Mesh/Cube");
				var boolean = b.Node("Mesh/Boolean");
				// Boolean's output is "Mesh"; a link from "Geometry" used to connect nothing and lose the part silently
				var e = Assert.Throws<System.ArgumentException>(() => b.Node("Geometry/Transform").From(boolean, "Geometry", "Geometry"));
				StringAssert.Contains("Mesh", e.Message, "it names the ports the node does have");
				Assert.Throws<System.ArgumentException>(() => b.Node("Geometry/Transform").From(cube, "Mesh", "Geometry 2"), "Transform has one Geometry input");
				Assert.DoesNotThrow(() => b.Node("Geometry/Join Geometry").From(cube, "Mesh", "Geometry 9"), "Join Geometry grows an input for each linked");
				Assert.DoesNotThrow(() => b.Node("Geometry/Transform").From(cube, "Mesh", "Geometry"));
				Assert.DoesNotThrow(() => b.Node("Geometry/Transform").FromInput("Anything", "Geometry"), "the graph's inputs can be declared after linking");
			}
			finally { GeometryGraph.Free(b.Graph); }
		}

		[Test]
		public void AnEvaluationPastItsBudgetStopsWithAnError()
		{
			// 400 regions each running a body: on a millisecond's budget the evaluation must stop, not run them all
			// (a city of For Each Region houses froze the editor for half an hour)
			var body = GraphBuilder.New("Body");
			body.Parameter("Region", ValueKind.Geometry, null);
			body.Output(body.Node("Mesh/Ico Sphere").Set("Subdivisions", 3), "Mesh");
			var b = GraphBuilder.New();
			try
			{
				var grid = b.Node("Mesh/Grid").Set("Vertices X", 21).Set("Vertices Y", 21).Set("Size X", 100f).Set("Size Y", 100f);
				b.Output(b.Node("Group/For Each Region").Set("Graph", body.Graph).From(grid, "Mesh", "Regions"));
				var watch = System.Diagnostics.Stopwatch.StartNew();
				var r = new GraphEvaluator { BudgetSeconds = 0.001 }.Run(b.Graph, null);
				Assert.Less(watch.Elapsed.TotalSeconds, 2, "stopped early");
				Assert.IsFalse(r.Ok);
				StringAssert.Contains("budget", r.Errors[0].Message);

				var full = new GraphEvaluator().Run(b.Graph, null);
				Assert.IsTrue(full.Ok, "the default budget lets it finish");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(body.Graph);
			}
		}
	}
}
