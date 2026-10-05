using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using Debug = UnityEngine.Debug;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void HillTownStandsOnItsTerrainWithNothingOnThePaths()
		{
			// The town's own plot terrain, stood far off in the open scene, the graph evaluated over it
			Vector3 at = new Vector3(7000, 7000, -7000);
			TerrainData data = GeometryNodesExamples.PlotTerrainData("Hill Town");
			GameObject go = Terrain.CreateTerrainGameObject(data);
			go.transform.position = at + GeometryNodesExamples.PlotTerrainOffset;
			Terrain terrain = go.GetComponent<Terrain>();
			GraphBuilder b = GraphBuilder.New();
			try
			{
				HeliopauseExampleGraphs.HillTown(b);
				Physics.SyncTransforms();
				Stopwatch watch = Stopwatch.StartNew();
				GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(at));
				Debug.Log($"Hill Town: {watch.ElapsedMilliseconds} ms, {r.Geometry.Count(Domain.Face)} faces");
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				float Ground(float x, float z) => terrain.SampleHeight(at + new Vector3(x, 0, z)) + go.transform.position.y - at.y;

				// Plots: several, inside the 50 m plot, none on ground rising more than 3 m (so none on the knoll)
				MeshData plots = ((Geometry)r.Outputs["Plots"]).Mesh;
				Assert.GreaterOrEqual(plots.FaceCount, 8, "a town, not a hamlet");
				for (int f = 0; f < plots.FaceCount; f++)
				{
					float low = float.MaxValue;
					float high = float.MinValue;
					for (int i = 0; i < 4; i++)
					{
						Vector3 p = plots.Positions[plots.Corner(f, i)];
						Assert.LessOrEqual(Mathf.Abs(p.x), 25f, "inside the plot");
						Assert.LessOrEqual(Mathf.Abs(p.z), 25f, "inside the plot");
						low = Mathf.Min(low, Ground(p.x, p.z));
						high = Mathf.Max(high, Ground(p.x, p.z));
					}

					Assert.LessOrEqual(high - low, 3f + 0.1f, "gentle ground under plot " + f);
					Vector3 c = plots.FaceCentre(f);
					Assert.Greater(new Vector2(c.x + 14, c.z - 14).magnitude, 6f, "the knoll stays wild");
				}

				// No path runs over a plot: every point of every path is over half the main path's width off each plot
				CurveData paths = ((Geometry)r.Outputs["Paths"]).Curves;
				for (int s = 0; s < paths.SplineCount; s++)
				{
					for (int i = 0; i + 1 < paths.SplineSize[s]; i++)
					{
						Vector3 a = paths.Point(s, i);
						Vector3 d = paths.Point(s, i + 1);
						for (float t = 0f; t <= 1; t += 0.02f)
						{
							Vector3 q = Vector3.Lerp(a, d, t);
							for (int f = 0; f < plots.FaceCount; f++)
							{
								Assert.Greater(OutsideRect(plots, f, new Vector2(q.x, q.z)), 2.25f, "path clear of plot " + f);
							}
						}
					}
				}

				// Each house on its foundation: one stone plinth top per plot, never under the ground at its corners,
				// the house's floor 5 cm under it, and the plinth reaching down below the ground's low point
				MeshData m = r.Geometry.Mesh;
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				List<int> tops = new List<int>();
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (colours[f] == FoundationNode.Stone && m.FaceNormal(f).y > 0.99f)
					{
						tops.Add(f);
					}
				}

				// A curved block's plinth top is concave, so several faces: one plinth per plot, its highest top face
				List<int> plinths = new List<int>();
				for (int p = 0; p < plots.FaceCount; p++)
				{
					List<Vector2> plot = RegionOps.FacePolygon(plots, p);
					List<int> mine = tops.FindAll(f => RegionOps.Contains(plot, new Vector2(m.FaceCentre(f).x, m.FaceCentre(f).z)));
					Assert.Greater(mine.Count, 0, "plot " + p + "'s foundation found the terrain");
					plinths.Add(mine.Find(f => m.FaceArea(f) == mine.ConvertAll(m.FaceArea).Max()));
				}

				foreach (int f in plinths)
				{
					float y = m.FaceCentre(f).y;
					Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
					Vector2 max = new Vector2(float.MinValue, float.MinValue);
					float groundLow = float.MaxValue;
					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						Vector3 p = m.Positions[m.Corner(f, i)];
						min = Vector2.Min(min, new Vector2(p.x, p.z));
						max = Vector2.Max(max, new Vector2(p.x, p.z));
						Assert.GreaterOrEqual(y, Ground(p.x, p.z) - 0.4f, "the plinth isn't buried");
						groundLow = Mathf.Min(groundLow, Ground(p.x, p.z));
					}

					bool floor = false;
					float foot = float.MaxValue;
					for (int g = 0; g < m.FaceCount; g++)
					{
						Vector3 c = m.FaceCentre(g);
						if (c.x < min.x || c.x > max.x || c.z < min.y || c.z > max.y)
						{
							continue;
						}
						if (colours[g] == FloorsNode.White && m.FaceNormal(g).y < -0.99f && Mathf.Abs(c.y - (y - 0.05f)) < 1e-3f)
						{
							floor = true;
						}
						if (colours[g] == FoundationNode.Stone)
						{
							foot = Mathf.Min(foot, Bottom(m, g));
						}
					}

					Assert.IsTrue(floor, "the house's floor sits on the plinth");
					Assert.LessOrEqual(foot, groundLow, "the plinth reaches into the ground");
				}

				// Lamps: each a real light, standing on the ground beside the main path
				PointCloud lamps = ((Geometry)r.Outputs["Lamps"]).Points;
				Assert.GreaterOrEqual(lamps.Count, 2);
				Assert.AreEqual(lamps.Count, r.Geometry.AllLights().Count);
				foreach (Vector3 p in lamps.Positions)
				{
					Assert.AreEqual(Ground(p.x, p.z), p.y, 0.1f, "on the ground");
				}
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(go);
				Object.DestroyImmediate(data);
			}
		}

		/// How far p is outside plot face f (negative inside)
		private static float OutsideRect(MeshData m, int f, Vector2 p)
		{
			float worst = float.MinValue;
			int n = m.FaceSize[f];
			Vector3 c = m.FaceCentre(f);
			for (int i = 0; i < n; i++)
			{
				Vector3 a = m.Positions[m.Corner(f, i)];
				Vector3 d = m.Positions[m.Corner(f, (i + 1) % n)];
				Vector2 edge = new Vector2(d.x - a.x, d.z - a.z).normalized;
				Vector2 normal = new Vector2(edge.y, -edge.x);
				if (Vector2.Dot(normal, new Vector2(c.x - a.x, c.z - a.z)) > 0)
				{
					normal = -normal;
				}
				worst = Mathf.Max(worst, Vector2.Dot(p - new Vector2(a.x, a.z), normal));
			}

			return worst;
		}

		private static float Bottom(MeshData m, int f)
		{
			float y = float.MaxValue;
			for (int i = 0; i < m.FaceSize[f]; i++)
			{
				y = Mathf.Min(y, m.Positions[m.Corner(f, i)].y);
			}
			return y;
		}
	}
}
