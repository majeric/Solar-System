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
		/// Far from any scene collider, so the ruins find no ground and stand at the site's own height
		private static readonly Vector3 LandmarkSite = new(-33000, 0, -9000);

		private static Dictionary<string, GeometryGraph> _landmarks;

		/// The landmarks rebuilt once per compile, so the tests check the code, not graphs saved by an older build
		private static Dictionary<string, GeometryGraph> Landmarks() => _landmarks ??= LandmarkGraphs.CreateAll();

		private static GraphResult Landmark(string name, int seed, Dictionary<string, object> more = null)
		{
			GeometryGraph graph = Landmarks()[name];
			Dictionary<string, object> parameters = new Dictionary<string, object> { ["Seed"] = seed };
			if (more != null)
			{
				foreach (KeyValuePair<string, object> kv in more)
				{
					parameters[kv.Key] = kv.Value;
				}
			}
			GraphResult r = graph.Evaluate(parameters, Matrix4x4.Translate(LandmarkSite));
			Assert.IsTrue(r.Ok, $"{name} seed {seed}: " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, $"{name} seed {seed}: no mesh");
			return r;
		}

		private static int LandmarkTriangles(MeshData m)
		{
			int t = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				t += m.FaceSize[f] - 2;
			}
			return t;
		}

		/// Builds a landmark for seeds 1-3, checks it builds, keeps its budget and size, and that seeds differ
		private static void LandmarkVaries(string name, int budget, System.Action<int, GraphResult, Bounds> check)
		{
			HashSet<string> looks = new HashSet<string>();
			for (int seed = 1; seed <= 3; seed++)
			{
				GraphResult r = Landmark(name, seed);
				MeshData m = r.Geometry.Mesh;
				int triangles = LandmarkTriangles(m);
				Assert.Less(triangles, budget, $"{name} seed {seed}: over budget");
				Bounds bounds = r.Geometry.Bounds();
				check(seed, r, bounds);
				// Seeds move vertices, not only colours: hash a sample of positions and the colours
				long hash = 17L;
				for (int i = 0; i < m.PointCount; i += 7)
				{
					hash = hash * 31 + Mathf.RoundToInt(m.Positions[i].x * 100) * 7 + Mathf.RoundToInt(m.Positions[i].y * 100);
				}
				Color[] colours = m.FaceAttrs.Get("color")?.Colors();
				if (colours != null)
				{
					foreach (Color c in colours)
					{
						hash = hash * 31 + Mathf.RoundToInt(c.g * 1000);
					}
				}
				looks.Add($"{triangles} {hash}");
				Debug.Log($"{name} seed {seed}: {triangles} triangles, {bounds.size}");
			}

			Assert.AreEqual(3, looks.Count, $"{name}: each seed makes a different one");
		}

		[Test]
		public void LatticeMastHasItsBarsAndHeight()
		{
			Geometry mast = Run(b => b.Output(b.Node("Mesh/Lattice Mast").Set("Height", 22f).Set("Pitch", 1.4f), "Mesh")).Geometry;
			// 3 legs, 17 rings of 3, 16 levels of 3 diagonals, 12 triangles a bar
			Assert.AreEqual((3 + 17 * 3 + 16 * 3) * 12, LandmarkTriangles(mast.Mesh));
			Assert.AreEqual(22, mast.Bounds().max.y, 0.05f);
			Assert.AreEqual(1 / Mathf.Sqrt(3), mast.Bounds().max.z, 0.06f, "a corner towards +z");
		}

		[Test]
		public void WeatherMastStandsTwentyTwoMetresWithItsRedBeacon()
		{
			LandmarkVaries("Weather Mast", 4000, (seed, r, bounds) =>
			{
				Assert.That(bounds.max.y, Is.InRange(24.4f, 25f), $"seed {seed}: the mast, the tip and its beacon");
				Assert.That(bounds.min.y, Is.InRange(-0.7f, -0.5f), $"seed {seed}: the plinth sunk into the ground");
				Assert.That(bounds.size.x, Is.InRange(20f, 23f), $"seed {seed}: the guys' anchors 12 m out");
				List<PointLightData> lights = r.Geometry.AllLights();
				Assert.AreEqual(1, lights.Count, $"seed {seed}: one beacon");
				Assert.Greater(lights[0].Position.y, 24.3f, "the beacon on the tip");
				Assert.Less(new Vector2(lights[0].Position.x, lights[0].Position.z).magnitude, 0.1f, "over the mast");
				Assert.Greater(lights[0].Color.r, 0.9f);
				Assert.Less(lights[0].Color.g, 0.2f, "red");
				Assert.Greater(r.Geometry.Colliders.Count, 0, "the mast is solid");
			});
		}

		[Test]
		public void SeedStationHasItsDomeSilosAndRacks()
		{
			LandmarkVaries("Seed Station", 9000, (seed, r, bounds) =>
			{
				Assert.That(bounds.max.x, Is.InRange(10.3f, 11.2f), $"seed {seed}: the dome, radius 5 at x = 5");
				Assert.That(bounds.max.y, Is.InRange(8.5f, 9.5f), $"seed {seed}: the taller silo, 8 m and its cap");
				Assert.That(bounds.min.y, Is.InRange(-0.8f, -0.5f), $"seed {seed}: footings sunk");
				MeshData m = r.Geometry.Mesh;
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				Assert.Greater(colours.Count(c => c == LandmarkGraphs.LightGlass), 100, "a glass dome and drum");
				Assert.AreEqual(40 * 6, colours.Count(c => System.Array.IndexOf(new[]
				{
					new Color(0.55f, 0.42f, 0.28f), new Color(0.47f, 0.60f, 0.30f), new Color(0.62f, 0.52f, 0.33f), new Color(0.38f, 0.52f, 0.26f),
				}, c) >= 0), "forty trays");
				int[] materials = m.FaceAttrs.Get("material")?.Ints();
				Assert.IsNotNull(materials);
				Assert.Greater(materials.Count(x => x == LandmarkGraphs.Plants), 20, "planting on the plants' material");
				Assert.AreEqual(0, r.Geometry.AllLights().Count, "no lights");
			});
		}

		[Test]
		public void SolarFlowerArrayOpensThreeHeadsToTheSouth()
		{
			LandmarkVaries("Solar Flower Array", 16000, (seed, r, bounds) =>
			{
				Assert.That(bounds.size.x, Is.InRange(48f, 54f), $"seed {seed}: three 16 m heads 18 m apart");
				Assert.That(bounds.max.y, Is.InRange(13.5f, 16f), $"seed {seed}: the heads' high (north) edges");
				MeshData m = r.Geometry.Mesh;
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				// The panels face up and south: their upward faces lean towards -z
				Vector3 facing = Vector3.zero;
				float lowest = float.MaxValue;
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (colours[f] != LandmarkGraphs.Panel)
					{
						continue;
					}
					Vector3 n = m.FaceNormal(f);
					if (n.y > 0)
					{
						facing += n * m.FaceArea(f);
					}
					lowest = Mathf.Min(lowest, m.FaceCentre(f).y);
				}

				Assert.Greater(facing.normalized.y, 0.7f, $"seed {seed}: panels face up");
				Assert.Less(facing.normalized.z, -0.45f, $"seed {seed}: and south");
				Assert.Greater(lowest, 3.5f, $"seed {seed}: the lowest petal clears the ground");
			});
		}

		[Test]
		public void LandingPadHasItsDeckLightsCollidersAndPath()
		{
			LandmarkVaries("Landing Pad", 3000, (seed, r, bounds) =>
			{
				Assert.AreEqual(2 * LandmarkGraphs.PadRadius, bounds.size.x, 0.1f, $"seed {seed}: 15 m radius");
				Assert.AreEqual(LandmarkGraphs.PadTop + 0.4f, bounds.max.y, 0.1f, $"seed {seed}: the posts' glass tops over the deck");
				MeshData m = r.Geometry.Mesh;
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				for (int f = 0; f < m.FaceCount; f++)
				{
					Vector3 c = m.FaceCentre(f);
					if (Mathf.Abs(c.y - LandmarkGraphs.PadTop) > 0.0045f || new Vector2(c.x, c.z).magnitude > 14)
					{
						continue;
					}
					// The deck's slabs (not the dashes' ends, which stand at its height too) face up
					if (Mathf.Abs(m.FaceNormal(f).y) > 0.5f)
					{
						Assert.Greater(m.FaceNormal(f).y, 0.99f, $"deck face {f} at {c} faces up");
					}
				}

				Assert.Greater(colours.Count(c => c == LandmarkGraphs.PadBlue), 20, "blue markings");
				Assert.Greater(colours.Count(c => c == LandmarkGraphs.PadGreening), 0, "some slabs greening");
				List<PointLightData> lights = r.Geometry.AllLights();
				Assert.AreEqual(4, lights.Count, "every other post lit");
				foreach (PointLightData l in lights)
				{
					Assert.AreEqual(LandmarkGraphs.PadRadius - 0.6f, new Vector2(l.Position.x, l.Position.z).magnitude, 0.05f, "at the edge");
					Assert.AreEqual(LandmarkGraphs.PadTop + 0.6f, l.Position.y, 0.05f, "over a post");
					Assert.Greater(l.Color.b, l.Color.r, "cool light");
				}

				Assert.AreEqual(1, r.Geometry.Colliders.Count, "one round deck collider");
				MeshColliderData round = r.Geometry.Colliders[0] as MeshColliderData;
				Assert.IsNotNull(round, "a mesh collider");
				Assert.IsTrue(round.Convex, "convex");
				// Every way out from the centre, the collider reaches within 10 cm of the rim (the old star reached 11.5 m
				// between its points), and nowhere past it
				float nearest = float.MaxValue, furthest = 0;
				for (int k = 0; k < round.Mesh.PointCount; k++)
				{
					Vector3 p = round.Transform.MultiplyPoint3x4(round.Mesh.Positions[k]);
					furthest = Mathf.Max(furthest, new Vector2(p.x, p.z).magnitude);
				}
				for (int f = 0; f < round.Mesh.FaceCount; f++)
				{
					Vector3 c = round.Transform.MultiplyPoint3x4(round.Mesh.FaceCentre(f));
					Vector3 n = round.Transform.MultiplyVector(round.Mesh.FaceNormal(f));
					if (Mathf.Abs(n.y) < 0.1f)
					{
						nearest = Mathf.Min(nearest, new Vector2(c.x, c.z).magnitude);
					}
				}
				Assert.Greater(nearest, LandmarkGraphs.PadRadius - 0.1f, "its sides reach the rim all round");
				Assert.LessOrEqual(furthest, LandmarkGraphs.PadRadius + 0.01f, "and not past it");
				Bounds solid = new Geometry { Mesh = round.Mesh }.Bounds();
				Assert.AreEqual(LandmarkGraphs.PadTop, round.Transform.MultiplyPoint3x4(solid.max).y, 0.01f, "its top at the deck");
				Geometry path = r.Outputs["Path"] as Geometry;
				Assert.IsNotNull(path?.Curves, "a path stub");
				Assert.AreEqual(1, path.Curves.SplineCount);
				Vector3 start = path.Curves.Point(0, 0);
				Vector3 end = path.Curves.Point(0, path.Curves.SplineSize[0] - 1);
				Assert.AreEqual(new Vector3(0, 0, 15), start, "from the pad's edge");
				Assert.AreEqual(27, end.z, 0.01f, "12 m towards its place, +z");
			});
		}

		[Test]
		public void RuinSiteHasItsPiecesAndVariesBySeed()
		{
			LandmarkVaries("Ruin Site", 20000, (seed, r, bounds) =>
			{
				Assert.IsTrue(bounds.size.x > 50 && bounds.size.z > 50, $"seed {seed}: spread over the site ({bounds.size})");
				Assert.Less(bounds.size.x, 92, $"seed {seed}: within its 80 m plan");
				Assert.Less(bounds.size.z, 92, $"seed {seed}: within its 80 m plan");
				Assert.That(bounds.max.y, Is.InRange(3.5f, 11f), $"seed {seed}: a tower stump the tallest");
				Assert.Greater(bounds.min.y, -1f, $"seed {seed}: sunk no more than a metre");
				MeshData m = r.Geometry.Mesh;
				int[] materials = m.FaceAttrs.Get("material").Ints();
				Assert.IsTrue(materials.All(x => x == LandmarkGraphs.Stone), "stone, all of it");
				Color[] colours = m.FaceAttrs.Get("color").Colors();
				Assert.Greater(colours.Count(c => c == RuinWallNode.Moss), 50, "moss on the tops");
				Assert.Greater(colours.Count(c => c == RuinWallNode.Lichen), 10, "lichen on some slabs");
			});
		}

		[Test]
		public void RuinsBodyBuildsASiteOnItsRegion()
		{
			Vector3 c = LandmarkSite + new Vector3(500, 0, 0);
			List<Vector3> corners = new List<Vector3> { c + new Vector3(-35, 0, -30), c + new Vector3(35, 0, -30), c + new Vector3(35, 0, 30), c + new Vector3(-35, 0, 30) };
			MeshData mesh = new MeshData();
			int[] ids = corners.Select(mesh.AddPoint).ToArray();
			mesh.AddFace(ids[3], ids[2], ids[1], ids[0]);
			CurveData outline = new CurveData();
			outline.AddSpline(corners, true);
			CurveData path = new CurveData();
			path.AddSpline(new List<Vector3> { c + new Vector3(-50, 0, -36), c + new Vector3(50, 0, -36) }, false);
			GraphResult r = Landmarks()["Ruins"].Evaluate(new Dictionary<string, object>
			{
				["Region"] = new Geometry { Mesh = mesh, Curves = outline }, ["Seed"] = 4, ["Paths"] = new Geometry { Curves = path },
			});
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			Bounds bounds = r.Geometry.Bounds();
			Assert.Less((new Vector2(bounds.center.x, bounds.center.z) - new Vector2(c.x, c.z)).magnitude, 8, "centred on the region");
			Assert.Less(bounds.size.x, 72, "the plan shrunk to the region's 60 m side");
			Assert.Less(bounds.size.z, 72, "the plan shrunk to the region's 60 m side");
		}
	}
}
