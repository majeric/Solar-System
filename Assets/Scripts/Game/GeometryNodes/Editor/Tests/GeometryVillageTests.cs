using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// A village house is one of many on screen: keep it light
		private const int EarthHouseTriangleBudget = 4000;

		/// Far from any scene collider, so Foundation finds no ground and stands the house on the plot's own height
		private static readonly Vector3 VillagePlot = new(-31000, 0, 9000);

		private static MeshData EarthHouseOn(Vector3 pathFrom, Vector3 pathTo, int seed)
		{
			GeometryGraph graph = VillageGraphs.Load() ?? VillageGraphs.CreateAll();
			GraphResult r = graph.Evaluate(new Dictionary<string, object>
			{
				["Region"] = VillageGraphs.Plot(VillagePlot, 13, 10), ["Seed"] = seed,
				["Paths"] = VillageGraphs.PathLine(VillagePlot + pathFrom, VillagePlot + pathTo),
			});
			Assert.IsTrue(r.Ok, $"seed {seed}: " + string.Join("; ", r.Errors));
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, "everything realised into the one mesh");
			Assert.IsNotNull(r.Geometry.Mesh, $"seed {seed}: no mesh");
			return r.Geometry.Mesh;
		}

		private static int Triangles(MeshData m)
		{
			int t = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				t += m.FaceSize[f] - 2;
			}
			return t;
		}

		private static int FacesOfColour(MeshData m, Color c) => m.FaceAttrs.Get("color").Colors().Count(x => x == c);

		[Test]
		public void EarthHouseFitsItsVillagePlotWithinBudgetAndVariesBySeed()
		{
			HashSet<string> looks = new HashSet<string>();
			for (int seed = 1; seed <= 3; seed++)
			{
				// A 13 x 10 plot with its path along the front, 1.5 m off it
				MeshData m = EarthHouseOn(new Vector3(-30, 0, -6.5f), new Vector3(30, 0, -6.5f), seed);
				int triangles = Triangles(m);
				Assert.Less(triangles, EarthHouseTriangleBudget, $"seed {seed}: over budget");
				Assert.Greater(triangles, 1000, $"seed {seed}: too bare");
				Bounds bounds = new Geometry { Mesh = m }.Bounds();
				Assert.LessOrEqual(Mathf.Abs(bounds.min.x - VillagePlot.x), 6.55f, $"seed {seed}: over the plot's side");
				Assert.LessOrEqual(Mathf.Abs(bounds.max.x - VillagePlot.x), 6.55f, $"seed {seed}: over the plot's side");
				Assert.LessOrEqual(Mathf.Abs(bounds.min.z - VillagePlot.z), 5.05f, $"seed {seed}: over the plot's front or back");
				Assert.LessOrEqual(Mathf.Abs(bounds.max.z - VillagePlot.z), 5.05f, $"seed {seed}: over the plot's front or back");
				Assert.That(bounds.min.y, Is.InRange(-1f, 0f), $"seed {seed}: stands on the plot, sunk a little");
				Assert.Greater(bounds.max.y, 5.5f, $"seed {seed}: the wind tower rises over the roof");
				Assert.Greater(FacesOfColour(m, VillageGraphs.Glass), 0, $"seed {seed}: raked glass (alpha 0)");
				Assert.AreEqual(3 * 6, FacesOfColour(m, VillageGraphs.Hole), $"seed {seed}: the tower's holes, each a recess");
				Assert.Greater(FacesOfColour(m, VillageGraphs.Moss), 0, $"seed {seed}: a planted roof");
				Assert.Greater(FacesOfColour(m, VillageGraphs.Lavender), 10, $"seed {seed}: lavender");
				int[] materials = m.FaceAttrs.Get("material")?.Ints();
				Assert.IsNotNull(materials, "material slots set");
				Assert.Greater(materials.Count(i => i == VillageGraphs.StuccoSlot), 200, $"seed {seed}: the walls on the stucco slot");
				looks.Add($"{triangles} {bounds.size}");
			}

			Assert.AreEqual(3, looks.Count, "each seed makes a different house");
		}

		[Test]
		public void EarthHouseDoorFacesThePath()
		{
			foreach ((Vector3 from, Vector3 to, Vector3 towards) in new[]
			{
				(new Vector3(-30, 0, -6.5f), new Vector3(30, 0, -6.5f), Vector3.back),
				(new Vector3(8, 0, -30), new Vector3(8, 0, 30), Vector3.right),
			})
			{
				MeshData m = EarthHouseOn(from, to, 2);
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				Vector3 facing = Vector3.zero;
				int doors = 0;
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (colours[f] != VillageGraphs.DoorWood)
					{
						continue;
					}
					facing += m.FaceNormal(f);
					doors++;
				}

				Assert.Greater(doors, 0, "a door");
				Assert.Greater(Vector3.Dot(facing.normalized, towards), 0.95f, $"the door faces the path ({towards})");
			}
		}

		[Test]
		public void EarthHouseIsAHierarchyOfGraphParts()
		{
			GeometryGraph graph = VillageGraphs.Load() ?? VillageGraphs.CreateAll();
			List<string> groups = graph.nodes.Where(n => n.type == "Group/Node Group").Select(n => (n.GetDefault("Graph")?.obj as GeometryGraph)?.name).ToList();
			foreach (string part in new[] { "Cob Shell", "Planted Roof", "Glazed Front", "Entrance", "Wind Tower", "Lavender", "Garden Wall", "Pergola", "Raised Bed" })
			{
				Assert.Contains(part, groups, $"Earth House loads {part} as a Node Group");
			}
		}

		[Test]
		public void InsetSweepRunsUpOverAndDownIntoTheFootprint()
		{
			// A 4 m square; the profile rises 2 m, steps in 0.5 m on the level, comes down 0.2 m inside
			GraphResult r;
			GraphBuilder b = GraphBuilder.New();
			try
			{
				GraphBuilder.NodeRef square = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "-2,0,-2; 2,0,-2; 2,0,2; -2,0,2");
				GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 0,2,0; 0.5,2,0; 0.5,1.8,0");
				GraphBuilder.NodeRef sweep = b.Node("Building/Inset Sweep").From(square, "Curve", "Footprint").From(profile, "Curve", "Profile");
				b.Graph.AddOutput("Inner", ValueKind.Geometry);
				b.Output(sweep, "Mesh");
				b.Output(sweep, "Inner", "Inner");
				r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}

			MeshData m = r.Geometry.Mesh;
			Assert.AreEqual(12, m.FaceCount, "three bands of four");
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 c = m.FaceCentre(f);
				Vector3 n = m.FaceNormal(f);
				Vector3 outward = Mathf.Abs(c.x) > Mathf.Abs(c.z) ? new Vector3(Mathf.Sign(c.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(c.z));
				if (c.y < 1.5f)
				{
					Assert.Greater(Vector3.Dot(n, outward), 0.99f, $"wall face {f} faces out");
				}
				else if (Mathf.Abs(c.y - 2) < 1e-3f)
				{
					Assert.Greater(n.y, 0.99f, $"ledge face {f} faces up");
				}
				else
				{
					Assert.Less(Vector3.Dot(n, outward), -0.99f, $"inner face {f} faces in");
				}
			}

			CurveData inner = ((Geometry)r.Outputs["Inner"]).Curves;
			Assert.AreEqual(4, inner.PointCount);
			Assert.AreEqual(1.5f, Mathf.Abs(inner.Positions[0].x), 1e-3f, "inset 0.5 m");
			Assert.AreEqual(1.8f, inner.Positions[0].y, 1e-3f);
		}

		[Test]
		public void RowsOnRevolveLieOnTheSurfaceFacingOut()
		{
			GraphResult r = Run(b => b.Output(b.Node("Point/Rows on Revolve").From(b.Node("Curve/Curve From Points").Set("Points", "1,0,0; 0.4,2,0"), "Curve", "Profile")
				.Set("Rows", 3).Set("Count", 5).Set("From", 0f).Set("To", 1f).Set("Offset", 0f), "Points"));
			PointCloud p = r.Geometry.Points;
			Assert.AreEqual(15, p.Count);
			Vector3[] rotations = p.Attrs.Get("rotation").Vectors();
			Vector3[] normals = p.Attrs.Get("normal").Vectors();
			for (int i = 0; i < p.Count; i++)
			{
				Vector3 q = p.Positions[i];
				Assert.AreEqual(1 - 0.3f * q.y, new Vector2(q.x, q.z).magnitude, 1e-3f, $"point {i} on the cone");
				Assert.Greater(Vector3.Dot(normals[i], new Vector3(q.x, 0, q.z)), 0, $"point {i} faces out");
				Assert.Greater(normals[i].y, 0, "a narrowing cone's surface looks up a little");
				Assert.Greater(Vector3.Dot(Quaternion.Euler(rotations[i]) * Vector3.forward, normals[i]), 0.999f, "rotation turns +Z onto the normal");
			}

			// Staggered: the second row is turned half a step (36 degrees) from the first
			float a0 = Mathf.Atan2(p.Positions[0].z, p.Positions[0].x) * Mathf.Rad2Deg;
			float a1 = Mathf.Atan2(p.Positions[5].z, p.Positions[5].x) * Mathf.Rad2Deg;
			Assert.AreEqual(36f, Mathf.DeltaAngle(a0, a1), 1e-2f);
		}
	}
}
