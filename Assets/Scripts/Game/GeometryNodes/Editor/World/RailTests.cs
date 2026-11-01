using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The rail kit: every graph builds, follows a curve within a tolerance, stays inside its tolerances across the
	/// line, has floors that can be walked on, and costs what it should per 100 m.
	public partial class HeliopauseNodesTests
	{
		private static Dictionary<string, GeometryGraph> _rail;

		private static GeometryGraph Rail(string name)
		{
			_rail ??= RailGraphs.CreateAll(save: false);
			return _rail[name];
		}

		private static GraphResult RailRun(string name, IList<Vector3> line = null, Dictionary<string, object> set = null)
		{
			Dictionary<string, object> parameters = new Dictionary<string, object> { ["Seed"] = 2 };
			if (line != null)
			{
				parameters["Curve"] = RailBench.CurveGeometry(line);
			}

			if (set != null)
			{
				foreach (KeyValuePair<string, object> p in set)
				{
					parameters[p.Key] = p.Value;
				}
			}

			GraphResult r = Rail(name).Evaluate(parameters);
			Assert.IsTrue(r.Ok, name + ": " + string.Join("; ", r.Errors));
			return r;
		}

		/// A straight run along z at a height, for counting by the hundred metres
		private static List<Vector3> RailStraight(float length, float y = 0) =>
			Enumerable.Range(0, Mathf.RoundToInt(length / 2f) + 1).Select(i => new Vector3(0, y, i * 2f)).ToList();

		/// How far a plan position is from a line (the nearest point on any of its segments)
		private static float RailPlanDistance(Vector3 p, IList<Vector3> line)
		{
			float best = float.MaxValue;
			for (int i = 0; i < line.Count - 1; i++)
			{
				Vector2 a = new Vector2(line[i].x, line[i].z), b = new Vector2(line[i + 1].x, line[i + 1].z), q = new Vector2(p.x, p.z);
				Vector2 ab = b - a;
				float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
				best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
			}
			return best;
		}

		private static List<Vector3> RailVertices(GraphResult r)
		{
			GeometryOutput output = GeometryOutput.From(r);
			GameObject root = new GameObject("Rail test");
			try
			{
				output.Build(root.transform, null, colliders: false);
				return root.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToList();
			}
			finally
			{
				Object.DestroyImmediate(root);
			}
		}

		private static int RailTriangles(GraphResult r) => GeometryOutput.From(r).Triangles;

		[Test]
		public void EveryRailGraphBuildsAlongACurve()
		{
			foreach (string name in new[] { "Rail Track", "Rail Viaduct", "Rail Bore", "Rail Glass Tunnel" })
			{
				GraphResult r = RailRun(name, RailBench.PartLine(80));
				Assert.Greater(RailTriangles(r), 500, name + " is something");
			}

			foreach (string name in new[] { "Rail Mountain Portal", "Rail Shore Portal", "Rail Station", "Rail Train" })
			{
				Assert.Greater(RailTriangles(RailRun(name)), 100, name + " is something");
			}
		}

		/// The track stays on its curve: all of it within its width, the rails 1.435 m apart whatever the bend
		[Test]
		public void TheTrackFollowsItsCurve()
		{
			List<Vector3> line = RailBench.PartLine(80);
			List<Vector3> vertices = RailVertices(RailRun("Rail Track", line));
			float widest = vertices.Max(v => RailPlanDistance(v, line));
			Assert.LessOrEqual(widest, 4.4f, "nothing strays from the line by more than the verge");
			Assert.Greater(widest, 3.5f, "and the verges are there");
			// Rail heads: the points between 0.30 and 0.34 m up, a rail's width either side of 0.7175 m from the line
			List<float> heads = vertices.Where(v => v.y > 0.32f && v.y < 0.34f).Select(v => RailPlanDistance(v, line)).ToList();
			Assert.IsNotEmpty(heads, "rail heads stand 0.33 m above the ballast");
			Assert.AreEqual(0.7175f, heads.Average(), 0.06f, "each rail is 0.7175 m from the centre, half the gauge");
			Assert.Less(heads.Max(), 0.85f, "and none strays");
		}

		[Test]
		public void TheBoreLiningHugsTheLineAtItsWidth()
		{
			List<Vector3> line = RailBench.PartLine(80);
			List<Vector3> vertices = RailVertices(RailRun("Rail Bore", line));
			float widest = vertices.Where(v => v.y > 1.2f).Max(v => RailPlanDistance(v, line));
			Assert.AreEqual(3.3f, widest, 0.25f, "the horseshoe is 6.6 m wide");
			Assert.AreEqual(1.9f + 3.3f, vertices.Max(v => v.y), 0.3f, "and 5.2 m high over the ballast");
		}

		[Test]
		public void TheGlassTubeFollowsTheLineAtItsRadius()
		{
			List<Vector3> line = RailBench.PartLine(80);
			GraphResult r = RailRun("Rail Glass Tunnel", line);
			List<Vector3> vertices = RailVertices(r);
			Assert.AreEqual(3.95f + 0.2f, vertices.Where(v => v.y > 1f).Max(v => RailPlanDistance(v, line)), 0.3f, "a round tube about 8 m across with its ribs");
			Assert.AreEqual(1.4f + 3.9f, vertices.Max(v => v.y), 0.45f, "about 5.3 m over the ballast");
		}

		[Test]
		public void TheViaductCarriesTheTrackAndStandsOnPiers()
		{
			List<Vector3> line = RailBench.PartLine(96, 14);
			GraphResult r = RailRun("Rail Viaduct", line);
			List<Vector3> vertices = RailVertices(r);
			// The arch ribs run straight along each span, so on this tight test bend (36 m radius) they stand off the line
			Assert.Less(vertices.Max(v => RailPlanDistance(v, line)), 5.6f, "the deck is 6 m wide and the arches stay close to it");
			Assert.Less(vertices.Min(v => v.y), 14 - 1.3f - 3.5f, "and piers reach well below the deck");
		}

		/// Nothing wide stands over the track at a deck's ends: a run's end used to carry a wall across the rails, from its cap
		[Test]
		public void NoWallCrossesTheTrackAtADecksEnd()
		{
			foreach (string name in new[] { "Rail Viaduct", "Rail Viaduct Deck" })
			{
				GameObject root = new GameObject("Rail test");
				try
				{
					GeometryOutput.From(RailRun(name, RailStraight(28, 14))).Build(root.transform, null, colliders: false);
					foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
					{
						Vector3[] vertices = filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v)).ToArray();
						int[] triangles = filter.sharedMesh.triangles;
						for (int i = 0; i < triangles.Length; i += 3)
						{
							Vector3[] corners = { vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]] };
							float wide = corners.Max(c => c.x) - corners.Min(c => c.x);
							float top = corners.Max(c => c.y) - 14;
							Assert.IsFalse(wide > 1 && top > 0.4f && top < 2, $"{name}: {filter.name} has a face {wide:F1} m wide across the track, up to {top:F2} m");
						}
					}
				}
				finally
				{
					Object.DestroyImmediate(root);
				}
			}
		}

		/// A deck, floor or platform you can walk on has colliders under it
		[Test]
		public void TheFloorsCanBeWalkedOn()
		{
			foreach (string name in new[] { "Rail Viaduct", "Rail Bore", "Rail Glass Tunnel" })
			{
				GeometryOutput output = GeometryOutput.From(RailRun(name, RailBench.PartLine(80)));
				Assert.Greater(output.Colliders.Count, 15, name + " has a box under each piece of floor");
			}

			Assert.GreaterOrEqual(GeometryOutput.From(RailRun("Rail Station")).Colliders.Count, 3, "the platform and its two ramps");
		}

		[Test]
		public void TheStationHoldsTheTrain()
		{
			Bounds station = RailRun("Rail Station").Geometry.Bounds();
			Bounds train = RailRun("Rail Train").Geometry.Bounds();
			Assert.Greater(station.size.z, train.size.z + 4f, "the platform is longer than the three cars");
			Assert.Less(Mathf.Abs(station.center.z), 1f, "and centred on them");
			Assert.AreEqual(3, Mathf.RoundToInt((train.size.z - 5.2f) / 21f), "three cars long");
		}

		/// Per hundred metres, so the railway builder can budget a line; the limits are generous and the measurement is
		/// logged
		[Test]
		public void EachSweptPartCostsLittlePerHundredMetres()
		{
			Dictionary<string, int> budget = new Dictionary<string, int>
			{
				["Rail Track"] = 4500, ["Rail Viaduct"] = 8000, ["Rail Bore"] = 7000, ["Rail Glass Tunnel"] = 9500,
			};
			foreach (KeyValuePair<string, int> kind in budget)
			{
				int a = RailTriangles(RailRun(kind.Key, RailStraight(100)));
				int b = RailTriangles(RailRun(kind.Key, RailStraight(300)));
				int per100 = (b - a) / 2;
				Debug.Log($"{kind.Key}: {per100} triangles per 100 m ({a} for the first 100 m)");
				Assert.LessOrEqual(per100, kind.Value, kind.Key + " costs " + per100 + " triangles per 100 m");
			}
		}

		[Test]
		public void EveryRailGraphIsNamedPartsInsideTheNodeBudget()
		{
			foreach (string name in RailGraphs.Names)
			{
				GeometryGraph graph = Rail(name);
				Assert.LessOrEqual(graph.nodes.Count, 25, name + " itself is one screenful (" + graph.nodes.Count + " nodes)");
				foreach (NodeData n in graph.nodes.Where(n => n.type == "Group/Node Group"))
				{
					GeometryGraph inner = n.GetDefault("Graph")?.obj as GeometryGraph;
					Assert.IsNotNull(inner, name + "'s group " + n.label + " has a graph");
					if (inner.name != null && RailGraphs.Names.Contains(inner.name))
					{
						continue;
					}

					Assert.LessOrEqual(inner.nodes.Count, 25, name + " > " + inner.name + " is one screenful (" + inner.nodes.Count + " nodes)");
				}
			}
		}
	}
}
