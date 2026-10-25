using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// Each industry graph's triangle budget
		private static readonly Dictionary<string, int> IndustryBudgets = new()
		{
			["Sheepfold"] = 1200, ["Salt Pans"] = 2500, ["Quarry"] = 1500, ["Brickworks"] = 3500, ["Small Hydro"] = 1200,
			["Lighthouse"] = 1500, ["Polar Station"] = 2500, ["Polar Station Module"] = 1500, ["Polar Mast"] = 500, ["Timber Yard"] = 3500,
		};

		[Test]
		public void EveryIndustryGraphBuildsStandsOnTheGroundHasCollidersAndIsInBudget()
		{
			List<string> report = new List<string>();
			GeometryGraph[] graphs = IndustryGraphs.CreateAll(false);
			foreach (GeometryGraph graph in graphs)
			{
				string name = graph.name.Replace("Working ", "");
				for (int seed = 1; seed <= 2; seed++)
				{
					GraphResult r = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = seed });
					Assert.IsTrue(r.Ok, $"{graph.name} {seed}: " + string.Join("; ", r.Errors));
					Geometry g = r.Geometry;
					Assert.IsNotNull(g.Mesh, graph.name + " made no mesh");
					int triangles = TreeWriter.Triangles(g.Mesh);
					Bounds bounds = g.Bounds();
					if (seed == 1)
					{
						report.Add($"{graph.name}: {triangles} tris, {bounds.size.x:0.#} x {bounds.size.y:0.#} x {bounds.size.z:0.#}, {g.Colliders.Count} colliders, {g.Lights.Count} lights");
					}

					Assert.LessOrEqual(triangles, IndustryBudgets[graph.name], $"{graph.name} {seed}: over budget");
					Assert.Greater(g.Colliders.Count, 0, $"{graph.name} {seed}: no colliders");
					Assert.That(bounds.min.y, Is.InRange(-0.05f, 0.2f), $"{graph.name} {seed}: stands on y = 0");
				}
			}

			File.WriteAllLines("Temp/industry-triangles.txt", report);
		}

		[Test]
		public void TheLighthouseHasARealLampAndTheSeedChangesTheSheepfold()
		{
			GeometryGraph lighthouse = null, fold = null;
			foreach (GeometryGraph graph in IndustryGraphs.CreateAll(false))
			{
				if (graph.name == "Lighthouse")
				{
					lighthouse = graph;
				}
				else if (graph.name == "Sheepfold")
				{
					fold = graph;
				}
			}

			Geometry g = lighthouse.Evaluate(new Dictionary<string, object> { ["Seed"] = 1 }).Geometry;
			Assert.AreEqual(1, g.Lights.Count, "one lamp");
			Assert.Greater(g.Lights[0].Position.y, 20f, "at the top of the tower");
			Geometry a = fold.Evaluate(new Dictionary<string, object> { ["Seed"] = 1 }).Geometry;
			Geometry b = fold.Evaluate(new Dictionary<string, object> { ["Seed"] = 2 }).Geometry;
			Assert.AreNotEqual(a.Mesh.Positions[a.Mesh.Positions.Count - 1], b.Mesh.Positions[b.Mesh.Positions.Count - 1], "the seed moves the shelter");
		}
	}
}
