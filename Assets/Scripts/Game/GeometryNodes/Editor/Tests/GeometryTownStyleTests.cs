using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// A town building's budget (the brief's): the town hall is the heaviest
		private const int TownBuildingTriangleBudget = 8000;

		/// Far from any scene collider, so Foundation finds no ground and stands the building on the plot's own height
		private static readonly Vector3 TownStylePlot = new(-33000, 0, 9000);

		private static Dictionary<string, GeometryGraph> _townGraphs;

		private static GeometryGraph TownGraph(string name)
		{
			GeometryGraph graph = TownGraphs.Load(name);
			if (graph != null)
			{
				return graph;
			}
			_townGraphs ??= TownGraphs.CreateAll();
			return _townGraphs[name];
		}

		/// A town building on its plot, its path 1.5 m off the plot's front (pathFrom, pathTo relative to the plot)
		private static MeshData TownBuildingOn(string name, Vector3 pathFrom, Vector3 pathTo, int seed)
		{
			Vector2 size = TownGraphs.Plots[name];
			GraphResult r = TownGraph(name).Evaluate(new Dictionary<string, object>
			{
				["Region"] = VillageGraphs.Plot(TownStylePlot, size.x, size.y), ["Seed"] = seed,
				["Paths"] = VillageGraphs.PathLine(TownStylePlot + pathFrom, TownStylePlot + pathTo),
			});
			Assert.IsTrue(r.Ok, $"{name} seed {seed}: " + string.Join("; ", r.Errors));
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, $"{name}: everything realised into the one mesh");
			Assert.IsNotNull(r.Geometry.Mesh, $"{name} seed {seed}: no mesh");
			return r.Geometry.Mesh;
		}

		private static Vector3 FrontPathFrom(string name) => new(-60, 0, -TownGraphs.Plots[name].y / 2 - 1.5f);
		private static Vector3 FrontPathTo(string name) => new(60, 0, -TownGraphs.Plots[name].y / 2 - 1.5f);

		[Test]
		public void TownBuildingsFitTheirPlotsWithinBudgetAndVaryBySeed()
		{
			foreach (string name in TownGraphs.Buildings)
			{
				Vector2 size = TownGraphs.Plots[name];
				HashSet<string> looks = new HashSet<string>();
				for (int seed = 1; seed <= 3; seed++)
				{
					MeshData m = TownBuildingOn(name, FrontPathFrom(name), FrontPathTo(name), seed);
					int triangles = Triangles(m);
					Assert.Less(triangles, TownBuildingTriangleBudget, $"{name} seed {seed}: over budget");
					Assert.Greater(triangles, 1500, $"{name} seed {seed}: too bare");
					Bounds bounds = new Geometry { Mesh = m }.Bounds();
					Assert.LessOrEqual(Mathf.Max(Mathf.Abs(bounds.min.x - TownStylePlot.x), Mathf.Abs(bounds.max.x - TownStylePlot.x)), size.x / 2 + 0.05f,
						$"{name} seed {seed}: over the plot's side");
					Assert.LessOrEqual(Mathf.Max(Mathf.Abs(bounds.min.z - TownStylePlot.z), Mathf.Abs(bounds.max.z - TownStylePlot.z)), size.y / 2 + 0.05f,
						$"{name} seed {seed}: over the plot's front or back");
					Assert.That(bounds.min.y, Is.InRange(-1f, 0f), $"{name} seed {seed}: stands on the plot, sunk a little");
					Assert.Greater(bounds.max.y, FloorsNode.FloorHeight * 2, $"{name} seed {seed}: an earth storey and white floors over it");
					looks.Add($"{triangles} {bounds.size}");
				}

				Assert.AreEqual(3, looks.Count, $"{name}: each seed makes a different building");
			}
		}

		[Test]
		public void TownBuildingsAreEarthBelowWhiteAboveWithCleanGlass()
		{
			foreach (string name in TownGraphs.Buildings)
			{
				MeshData m = TownBuildingOn(name, FrontPathFrom(name), FrontPathTo(name), 2);
				int[] materials = m.FaceAttrs.Get("material")?.Ints();
				Assert.IsNotNull(materials, $"{name}: material slots set");
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				int earthLow = 0, whiteHigh = 0, glass = 0, opaqueGlass = 0, plants = 0;
				for (int f = 0; f < m.FaceCount; f++)
				{
					float y = m.FaceCentre(f).y;
					if (materials[f] == TownGraphs.StuccoSlot && y < FloorsNode.FloorHeight)
					{
						earthLow++;
					}
					if (colours[f] == TownGraphs.White && y > FloorsNode.FloorHeight)
					{
						whiteHigh++;
					}
					if (colours[f] == TownGraphs.Glass)
					{
						glass++;
					}
					if (colours[f] == FloorsNode.Glass)
					{
						opaqueGlass++;
					}
					if (materials[f] == TownGraphs.PlantSlot)
					{
						plants++;
					}
				}

				Assert.Greater(earthLow, 20, $"{name}: an earthen ground floor on the stucco slot");
				// Faces, not area: the terrace's bow at three segments a house (its triangle budget) gives it 47
				Assert.Greater(whiteHigh, 40, $"{name}: white floors above it");
				Assert.Greater(glass, 10, $"{name}: glass with alpha 0");
				Assert.AreEqual(0, opaqueGlass, $"{name}: no glass left at alpha 1");
				Assert.Greater(plants, 50, $"{name}: planting on the plants slot");
				Assert.Greater(FacesOfColour(m, TownGraphs.Terracotta), 0, $"{name}: terracotta accents");
				Assert.Greater(FacesOfColour(m, TownGraphs.Timber) + FacesOfColour(m, TownGraphs.DarkTimber), 20, $"{name}: timber");
			}
		}

		[Test]
		public void TownBuildingDoorsFaceThePath()
		{
			foreach (string name in TownGraphs.Buildings)
			{
				Vector2 size = TownGraphs.Plots[name];
				foreach ((Vector3 from, Vector3 to, Vector3 towards) in new[]
				{
					(FrontPathFrom(name), FrontPathTo(name), Vector3.back),
					(new Vector3(size.x / 2 + 1.5f, 0, -60), new Vector3(size.x / 2 + 1.5f, 0, 60), Vector3.right),
				})
				{
					MeshData m = TownBuildingOn(name, from, to, 1);
					Color[] colours = m.FaceAttrs.Get("color").Colors();
					Vector3 facing = Vector3.zero;
					int doors = 0;
					for (int f = 0; f < m.FaceCount; f++)
					{
						if (colours[f] != TownGraphs.DoorWood)
						{
							continue;
						}
						facing += m.FaceNormal(f);
						doors++;
					}

					Assert.Greater(doors, 0, $"{name}: a door");
					Assert.Greater(Vector3.Dot(facing.normalized, towards), 0.95f, $"{name}: the doors face the path ({towards})");
				}
			}
		}

		[Test]
		public void TownHallIsTheTownsTallestWithItsBellTower()
		{
			Bounds hall = new Geometry { Mesh = TownBuildingOn("Town Hall", FrontPathFrom("Town Hall"), FrontPathTo("Town Hall"), 1) }.Bounds();
			Assert.Greater(hall.max.y, 20f, "the bell tower rises well over the town");
			foreach (string name in TownGraphs.Buildings.Where(n => n != "Town Hall"))
			{
				for (int seed = 1; seed <= 3; seed++)
				{
					Assert.Less(new Geometry { Mesh = TownBuildingOn(name, FrontPathFrom(name), FrontPathTo(name), seed) }.Bounds().max.y, hall.max.y - 3, $"{name} seed {seed}");
				}
			}
		}

		[Test]
		public void TownBuildingsAreHierarchiesOfGraphParts()
		{
			foreach ((string name, string[] parts) in new[]
			{
				("Shop House", new[] { "Earth Storey", "Shopfront", "Striped Awning", "Shade Sail", "Arched Door", "Timber Balcony", "Window Box", "Town Roof", "Wind Tower", "Solar Panel" }),
				("Corner House", new[] { "Earth Storey", "Arcade", "Arched Door", "Shopfront", "Timber Balcony", "Town Roof", "Square Pergola" }),
				("Town Hall", new[] { "Earth Storey", "Arcade", "Arched Door", "Town Roof", "Square Pergola", "Bell Tower" }),
				("Bell Tower", new[] { "Arcade", "Wind Tower" }),
			})
			{
				List<string> groups = TownGraph(name).nodes.Where(n => n.type == "Group/Node Group").Select(n => (n.GetDefault("Graph")?.obj as GeometryGraph)?.name).ToList();
				foreach (string part in parts)
				{
					Assert.Contains(part, groups, $"{name} loads {part} as a Node Group");
				}
			}

			GeometryGraph terrace = TownGraph("Town Terrace");
			Assert.IsTrue(terrace.nodes.Any(n => n.type == "Group/For Each Region"), "Town Terrace builds each house with For Each Region");
		}

		[Test]
		public void TownPropsStandOnTheGroundAtTheirSize()
		{
			foreach (string name in new[] { "Market Stall", "Square Pergola" })
			{
				Vector2 size = TownGraphs.Plots[name];
				HashSet<string> looks = new HashSet<string>();
				for (int seed = 1; seed <= 3; seed++)
				{
					GraphResult r = TownGraph(name).Evaluate(new Dictionary<string, object> { ["Seed"] = seed });
					Assert.IsTrue(r.Ok, $"{name} seed {seed}: " + string.Join("; ", r.Errors));
					MeshData m = r.Geometry.Mesh;
					Bounds bounds = r.Geometry.Bounds();
					Assert.AreEqual(0f, bounds.min.y, 0.01f, $"{name}: stands on y = 0");
					Assert.LessOrEqual(bounds.size.x, size.x + 0.5f, $"{name}: its width");
					Assert.LessOrEqual(bounds.size.z, size.y + 0.5f, $"{name}: its depth");
					Assert.Greater(bounds.size.x, size.x - 0.5f, $"{name}: its width");
					Assert.Less(Triangles(m), 2500, $"{name}: a light prop");
					int[] materials = m.FaceAttrs.Get("material")?.Ints();
					Assert.IsNotNull(materials, $"{name}: material slots set");
					Assert.Greater(materials.Count(i => i == TownGraphs.PlantSlot), 20, $"{name}: produce or vines on the plants slot");
					looks.Add(string.Join(",", m.FaceAttrs.Get("color").Colors().Distinct().OrderBy(c => c.r + c.g * 3 + c.b * 7)));
				}

				if (name == "Market Stall")
				{
					Assert.Greater(looks.Count, 1, "the seed picks the stall's colours");
				}
			}
		}
	}
}
