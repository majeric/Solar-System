using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// The city graphs built fresh in memory from CityGraphs (the saved assets may be older than the code)
		private static Dictionary<string, GeometryGraph> _cityGraphs;

		private static Dictionary<string, GeometryGraph> CityGraphSet => _cityGraphs ??= CityGraphs.CreateAll(save: false);

		/// Where content tests evaluate: far from anything in the open scenes, so a foundation's ray finds nothing
		private static readonly Matrix4x4 ContentFar = Matrix4x4.Translate(new Vector3(0, 0, -40000));

		/// Each city graph's triangle budget (with its default or sample inputs), height range (m) and widest plan size
		/// (m); curve-driven ones are checked against their curve instead (0 width)
		private static readonly Dictionary<string, (int Budget, float MinHeight, float MaxHeight, float MaxWidth)> CitySizes = new()
		{
			["Tram"] = (3000, 3.9f, 4.3f, 32),
			["Tram Track"] = (3000, 0, 0, 0),
			["Tram Stop"] = (1500, 4.5f, 5f, 16.2f),
			["Skywalk"] = (1500, 0, 0, 0),
			["Cycle Lane"] = (1500, 0, 0, 0),
			["Wind Turbine"] = (1000, 40, 56, 33),
			["Roof Solar Array"] = (1500, 0.6f, 1.2f, 10),
			["Roof Cafe"] = (1500, 3, 3.6f, 12.5f),
			["Facade Vines"] = (1500, 0, 0, 0),
			["Blossom Tree"] = (1500, 4.6f, 6.4f, 8),
			["White Blossom Tree"] = (1500, 4.6f, 6.4f, 8),
			["Fountain Plaza"] = (14000, 4.5f, 8, 32.5f),
			["Garden Gone Wild"] = (9000, 0.4f, 6, 18),
			["Roof Planting"] = (6000, 1, 5, 12),
		};

		/// The curve-driven graphs, and how far from their curve (in plan) their geometry may reach
		private static readonly Dictionary<string, float> CityReach = new()
		{
			["Tram Track"] = 2, ["Cycle Lane"] = 5.3f, ["Facade Vines"] = 0.6f,
		};

		internal static MeshData ContentMesh(GeometryGraph graph, string name, Dictionary<string, object> parameters)
		{
			var r = graph.Evaluate(parameters, ContentFar);
			Assert.IsTrue(r.Ok, $"{name}: " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, name + " made no mesh");
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, name + " left instances unrealised");
			return r.Geometry.Mesh;
		}

		/// Colours on every face, no degenerate faces, only the landscape's three material slots
		internal static void CheckContentFaces(MeshData m, string what)
		{
			Assert.IsNotNull(m.FaceAttrs.Get("color")?.Colors(), what + ": no colours");
			var slots = m.FaceAttrs.Get("material")?.Ints();
			if (slots != null) Assert.IsTrue(slots.All(s => s >= 0 && s <= 2), what + ": a material slot beyond the landscape's three");
			for (var f = 0; f < m.FaceCount; f++) Assert.IsFalse(float.IsNaN(m.FaceNormal(f).x), $"{what}: degenerate face {f}");
		}

		/// A bent path in plan, well off the origin: an L with a long and a short leg, at height y
		internal static Geometry BentPath(float y = 2)
		{
			var curves = new CurveData();
			var pts = new List<Vector3>();
			for (var k = 0; k <= 10; k++) pts.Add(new Vector3(40 + k * 3, y, 25));
			for (var k = 1; k <= 6; k++) pts.Add(new Vector3(70, y, 25 + k * 3));
			curves.AddSpline(pts, false);
			return new Geometry { Curves = curves };
		}

		/// The plan distance from every point of the mesh to the curve, at most reach; and (unless it leaves gaps at
		/// random) something reaches near both of the curve's ends
		internal static void CheckFollows(MeshData m, CurveData curve, float reach, string what, bool ends = true)
		{
			var worst = 0f;
			foreach (var p in m.Positions) worst = Mathf.Max(worst, WayNode.Distance(curve, new Vector2(p.x, p.z)));
			Assert.LessOrEqual(worst, reach, what + ": strays from its curve");
			if (!ends) return;
			foreach (var end in new[] { curve.Point(0, 0), curve.Point(0, curve.SplineSize[0] - 1) })
			{
				var nearest = m.Positions.Min(p => new Vector2(p.x - end.x, p.z - end.z).magnitude);
				Assert.Less(nearest, reach + 3, $"{what}: doesn't reach the curve's end at {end}");
			}
		}

		[Test]
		public void EveryCityGraphBuildsForSeedsOneToThreeAtItsSizeWithinItsBudget()
		{
			Assert.AreEqual(CityGraphs.Names.Length, CityGraphSet.Count);
			var report = new List<string>();
			foreach (var name in CityGraphs.Names)
			{
				for (var seed = 1; seed <= 3; seed++)
				{
					var m = ContentMesh(CityGraphSet[name], name, CityGraphs.SampleInputs(name, seed));
					var triangles = TreeWriter.Triangles(m);
					var bounds = new Geometry { Mesh = m }.Bounds();
					if (seed == 1) report.Add($"{name}: {triangles} tris, {bounds.size.x:0.#} x {bounds.size.y:0.#} x {bounds.size.z:0.#}");
					var (budget, low, high, width) = CitySizes[name];
					Assert.LessOrEqual(triangles, budget, $"{name} {seed}: over budget");
					CheckContentFaces(m, $"{name} {seed}");
					if (width <= 0) continue;
					Assert.That(bounds.max.y, Is.InRange(low, high), $"{name} {seed}: height");
					Assert.LessOrEqual(Mathf.Max(bounds.size.x, bounds.size.z), width, $"{name} {seed}: width");
					Assert.That(bounds.min.y, Is.InRange(-1.5f, 0.1f), $"{name} {seed}: stands on y = 0");
				}
			}

			Debug.Log("City graphs:\n" + string.Join("\n", report));
		}

		[Test]
		public void CurveDrivenCityGraphsFollowTheirCurve()
		{
			var path = BentPath();
			foreach (var kv in CityReach)
			{
				var m = ContentMesh(CityGraphSet[kv.Key], kv.Key, new Dictionary<string, object> { ["Seed"] = 2, ["Curve"] = path });
				CheckFollows(m, path.Curves, kv.Value, kv.Key);
			}

			// The rails' tops are RailTop above the curve, for the tram to stand on
			var track = ContentMesh(CityGraphSet["Tram Track"], "Tram Track", new Dictionary<string, object> { ["Seed"] = 1, ["Curve"] = path });
			Assert.AreEqual(2 + CityGraphs.RailTop, track.Positions.Max(p => p.y), 0.01f, "rail tops");
			// Vines hang below the curve they hang from
			var vines = ContentMesh(CityGraphSet["Facade Vines"], "Facade Vines", new Dictionary<string, object> { ["Seed"] = 1, ["Curve"] = path, ["Length"] = 4f });
			Assert.That(vines.Positions.Max(p => p.y), Is.InRange(1.9f, 2.05f), "vines' tops at the curve");
			Assert.Less(vines.Positions.Min(p => p.y), 0.5f, "vines hang down");
		}

		[Test]
		public void TheSkywalkRunsFromStartToEndUnderAGlassRoof()
		{
			var start = new Vector3(5, 14, -3);
			var end = new Vector3(5, 14, 27);
			var m = ContentMesh(CityGraphSet["Skywalk"], "Skywalk", new Dictionary<string, object> { ["Seed"] = 1, ["Start"] = start, ["End"] = end, ["Width"] = 3f });
			var line = new CurveData();
			line.AddSpline(new List<Vector3> { start, end }, false);
			CheckFollows(m, line, 1.8f, "Skywalk");
			var bounds = new Geometry { Mesh = m }.Bounds();
			Assert.That(bounds.max.y, Is.InRange(16.5f, 17), "the roof's crown");
			Assert.That(bounds.min.y, Is.InRange(13, 14), "no piers without ground");
			var colours = m.FaceAttrs.Get("color").Colors();
			Assert.Greater(Enumerable.Range(0, m.FaceCount).Count(f => colours[f].a < 0.01f && m.FaceCentre(f).y > 15.5f), 10, "glass in the roof");
		}

		[Test]
		public void TheTramIsLongerByTheSeedAndTheTurbineTurns()
		{
			var lengths = new HashSet<int>();
			for (var seed = 1; seed <= 8; seed++)
				lengths.Add(Mathf.RoundToInt(new Geometry { Mesh = ContentMesh(CityGraphSet["Tram"], "Tram", new Dictionary<string, object> { ["Seed"] = seed }) }.Bounds().size.z));
			Assert.AreEqual(2, lengths.Count, "two and three sections among eight seeds");
			var a = ContentMesh(CityGraphSet["Wind Turbine"], "Wind Turbine", new Dictionary<string, object> { ["Seed"] = 1 });
			var b = ContentMesh(CityGraphSet["Wind Turbine"], "Wind Turbine", new Dictionary<string, object> { ["Seed"] = 2 });
			Assert.AreNotEqual(new Geometry { Mesh = a }.Bounds().max.y, new Geometry { Mesh = b }.Bounds().max.y, "the seed sets the hub and turns the rotor");
		}

		[Test]
		public void TheStopAndThePlazaHaveRealLamps()
		{
			foreach (var (name, count) in new[] { ("Tram Stop", 1), ("Fountain Plaza", 4) })
			{
				var r = CityGraphSet[name].Evaluate(CityGraphs.SampleInputs(name, 1), ContentFar);
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(count, r.Geometry.AllLights().Count, name + ": lamps");
			}
		}

		[Test]
		public void RoofGraphsFitTheirRoofAndPlantingFollowsItsSpots()
		{
			foreach (var name in new[] { "Roof Solar Array", "Roof Cafe" })
			{
				var m = ContentMesh(CityGraphSet[name], name, new Dictionary<string, object> { ["Seed"] = 1, ["Width"] = 20f, ["Depth"] = 14f });
				var bounds = new Geometry { Mesh = m }.Bounds();
				Assert.LessOrEqual(bounds.size.x, 20.6f, name + ": width");
				Assert.LessOrEqual(bounds.size.z, 14.6f, name + ": depth");
				Assert.Greater(bounds.size.x, 15, name + ": fills the roof's width");
			}

			// A small roof planting's tree is a tree, its shrubs shrubs
			var planting = ContentMesh(CityGraphSet["Roof Planting"], "Roof Planting", CityGraphs.SampleInputs("Roof Planting", 1));
			Assert.Greater(planting.Positions.Max(p => p.y), 2.8f, "trees at size 3");
			var garden = ContentMesh(CityGraphSet["Garden Gone Wild"], "Garden Gone Wild", CityGraphs.SampleInputs("Garden Gone Wild", 1));
			var slots = garden.FaceAttrs.Get("material").Ints();
			Assert.IsTrue(slots.All(s => s == 1), "the garden is all on the plants slot");
		}
	}
}
