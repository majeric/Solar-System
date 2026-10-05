using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// Far from any scene collider, so Foundation finds no ground and stands each building on its plot's height
		private static readonly Vector3 CivicPlot = new(-33000, 0, 9000);

		/// Triangles each may use (seed 1-3's counts with some room): a town has one or two of each
		private static readonly Dictionary<string, int> CivicTriangleBudgets = new()
		{
			["Civic Hall"] = 7000, ["School"] = 4000, ["Lab"] = 3200, ["Pavilion"] = 600, ["Fountain"] = 600, ["Shelter"] = 400,
			["Sculpture"] = 300, ["Lookout"] = 700, ["Observatory"] = 600, ["Boathouse"] = 450, ["Playground"] = 450, ["Sports Stand"] = 300,
		};

		/// The ones with a door, which must face the path
		private static readonly string[] CivicWithDoors = { "Civic Hall", "School", "Lab", "Lookout", "Observatory", "Boathouse" };

		private static GeometryGraph CivicGraph(string name) => CivicGraphs.Load(name) ?? CivicGraphs.CreateAll()[name];

		private static MeshData CivicOn(string name, Dictionary<string, object> parameters)
		{
			GraphResult r = CivicGraph(name).Evaluate(parameters);
			Assert.IsTrue(r.Ok, $"{name}: " + string.Join("; ", r.Errors));
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, $"{name}: everything realised into the one mesh");
			Assert.IsNotNull(r.Geometry.Mesh, $"{name}: no mesh");
			return r.Geometry.Mesh;
		}

		private static int CivicTriangles(MeshData m)
		{
			int t = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				t += m.FaceSize[f] - 2;
			}
			return t;
		}

		[Test]
		public void CivicBuildingsFitTheirPlotsWithinBudgetAndVaryBySeed()
		{
			foreach (string name in CivicGraphs.Plots.Keys)
			{
				Vector2 size = CivicGraphs.Plots[name];
				HashSet<string> looks = new HashSet<string>();
				for (int seed = 1; seed <= 3; seed++)
				{
					MeshData m = CivicOn(name, CivicGraphs.OnPlot(name, CivicPlot, seed));
					int triangles = CivicTriangles(m);
					Assert.Less(triangles, CivicTriangleBudgets[name], $"{name} seed {seed}: over budget");
					Bounds bounds = new Geometry { Mesh = m }.Bounds();
					Assert.LessOrEqual(Mathf.Abs(bounds.min.x - CivicPlot.x), size.x / 2 + 0.05f, $"{name} seed {seed}: over the plot's side");
					Assert.LessOrEqual(Mathf.Abs(bounds.max.x - CivicPlot.x), size.x / 2 + 0.05f, $"{name} seed {seed}: over the plot's side");
					Assert.LessOrEqual(Mathf.Abs(bounds.min.z - CivicPlot.z), size.y / 2 + 0.05f, $"{name} seed {seed}: over the plot's front or back");
					Assert.LessOrEqual(Mathf.Abs(bounds.max.z - CivicPlot.z), size.y / 2 + 0.05f, $"{name} seed {seed}: over the plot's front or back");
					// Plinths and the jetty's posts go a little below the plot; nothing floats
					Assert.That(bounds.min.y, Is.InRange(-3.5f, 0f), $"{name} seed {seed}: stands on the plot");
					Vector3 sum = Vector3.zero;
					foreach (Vector3 p in m.Positions)
					{
						sum += p - CivicPlot;
					}
					looks.Add($"{triangles} {sum / m.PointCount:F3} {bounds.size:F3}");
				}

				Assert.AreEqual(3, looks.Count, $"{name}: each seed makes a different one");
			}
		}

		[Test]
		public void CivicBuildingsShrinkToFitSmallerPlotsAndStayTheirSizeOnBigger()
		{
			foreach (string name in CivicGraphs.Plots.Keys)
			{
				Vector3 own = new Geometry { Mesh = CivicOn(name, CivicGraphs.OnPlot(name, CivicPlot, 2)) }.Bounds().size;
				foreach (float factor in new[] { 0.8f, 1.25f })
				{
					Vector2 size = CivicGraphs.Plots[name] * factor;
					MeshData m = CivicOn(name, new Dictionary<string, object>
					{
						["Region"] = CivicGraphs.Plot(CivicPlot, size.x, size.y), ["Seed"] = 2,
						["Paths"] = CivicGraphs.PathLine(CivicPlot + new Vector3(-60, 0, -size.y / 2 - 2), CivicPlot + new Vector3(60, 0, -size.y / 2 - 2)),
					});
					Bounds bounds = new Geometry { Mesh = m }.Bounds();
					Assert.LessOrEqual(bounds.size.x, size.x + 0.1f, $"{name} x {factor}: wider than its plot");
					Assert.LessOrEqual(bounds.size.z, size.y + 0.1f, $"{name} x {factor}: deeper than its plot");
					if (factor > 1)
					{
						Assert.AreEqual(own.x, bounds.size.x, 0.05f, $"{name} x {factor}: grew on a bigger plot");
					}
					else
					{
						Assert.Greater(bounds.size.x, own.x * 0.7f, $"{name} x {factor}: shrank more than it had to");
					}
				}
			}
		}

		[Test]
		public void CivicDoorsFaceThePath()
		{
			foreach (string name in CivicWithDoors)
			{
				Vector2 size = CivicGraphs.Plots[name];
				// A path along the front (-z), then one down the right-hand side (+x) of a square plot
				float square = Mathf.Max(size.x, size.y);
				foreach ((Vector2 plot, Vector3 from, Vector3 to, Vector3 towards) in new[]
				{
					(size, new Vector3(-60, 0, -size.y / 2 - 2), new Vector3(60, 0, -size.y / 2 - 2), Vector3.back),
					(new Vector2(square, square), new Vector3(square / 2 + 2, 0, -60), new Vector3(square / 2 + 2, 0, 60), Vector3.right),
				})
				{
					MeshData m = CivicOn(name, new Dictionary<string, object>
					{
						["Region"] = CivicGraphs.Plot(CivicPlot, plot.x, plot.y), ["Seed"] = 1,
						["Paths"] = CivicGraphs.PathLine(CivicPlot + from, CivicPlot + to),
					});
					Color[] colours = m.FaceAttrs.Get("color").Colors();
					// The door leaves are closed boxes (their faces' normals cancel), so judge by where they stand
					Vector3 at = Vector3.zero;
					int doors = 0;
					for (int f = 0; f < m.FaceCount; f++)
					{
						if (colours[f] != CivicGraphs.DoorGlass)
						{
							continue;
						}
						at += m.FaceCentre(f);
						doors++;
					}

					Assert.Greater(doors, 0, $"{name}: a door");
					// From the middle of the building's upper part (the house, not the boathouse's jetty)
					Vector3 body = Vector3.zero;
					int high = 0;
					foreach (Vector3 p in m.Positions)
					{
						if (p.y < CivicPlot.y + 2.5f)
						{
							continue;
						}
						body += p;
						high++;
					}

					Vector3 offset = at / doors - body / high;
					offset.y = 0;
					Assert.Greater(Vector3.Dot(offset.normalized, towards), 0.8f, $"{name}: the doors on the side facing the path ({towards})");
				}
			}
		}

		[Test]
		public void CivicPlantingIsOnThePlantsMaterialAndGlassIsClear()
		{
			foreach (string name in new[] { "Civic Hall", "School", "Lab" })
			{
				MeshData m = CivicOn(name, CivicGraphs.OnPlot(name, CivicPlot, 1));
				int[] materials = m.FaceAttrs.Get("material")?.Ints();
				Assert.IsNotNull(materials, $"{name}: material slots");
				Assert.Greater(materials.Count(x => x == CivicGraphs.PlantsMaterial), 50, $"{name}: planting on the plants material");
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				Assert.Greater(colours.Count(c => c == CivicGraphs.Glass || c == CivicGraphs.LightGlass), 10, $"{name}: glass");
				Assert.IsFalse(colours.Any(c => c.a > 0.01f && Mathf.Abs(c.r - 0.20f) < 1e-3f && Mathf.Abs(c.g - 0.42f) < 1e-3f), $"{name}: opaque glass left");
			}
		}

		[Test]
		public void GoalHasTwoPostsAndACrossbar()
		{
			GraphResult r = CivicGraph("Goal").Evaluate(new Dictionary<string, object> { ["Width"] = 6f, ["Height"] = 2f });
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			Bounds bounds = r.Geometry.Bounds();
			Assert.AreEqual(6.12f, bounds.size.x, 0.02f, "posts the width apart, the bar over them");
			Assert.AreEqual(2f, bounds.max.y, 0.01f, "the bar's top at the height");
			Assert.AreEqual(0f, bounds.min.y, 0.01f, "standing on the ground");
		}
	}
}
