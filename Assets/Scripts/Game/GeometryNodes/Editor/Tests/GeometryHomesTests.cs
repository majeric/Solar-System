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
		/// Far from any scene collider, so Foundation finds no ground and stands each building on its plot's height
		private static readonly Vector3 HomesPlot = new(-37000, 0, 15000);

		/// Triangles each building may have, shrubs and crown trees realised: a home is one of many on screen, a tower
		/// one of a few
		private static readonly Dictionary<string, int> HomesTriangleBudget = new()
		{
			["Terrace Row"] = 14000, ["Mid-Rise"] = 30000, ["Disc Tower"] = 40000, ["Glass Tower"] = 30000, ["Farmhouse"] = 9000,
			["Barn"] = 3000, ["Shed"] = 2000, ["Summit Hut"] = 2000, ["Silo"] = 2500, ["Greenhouse"] = 4000,
		};

		private static Dictionary<string, GeometryGraph> _homes;

		private static GeometryGraph Home(string name)
		{
			_homes ??= HomesGraphs.CreateAll();
			return _homes[name];
		}

		/// A building on its plot (HomesGraphs.PlotSizes) with a path running past one side, realised
		private static MeshData HomeOn(string name, int seed, bool pathAtSide = false)
		{
			var size = HomesGraphs.PlotSizes[name];
			var path = pathAtSide
				? HomesGraphs.PathLine(HomesPlot + new Vector3(size.x / 2 + 1.5f, 0, -60), HomesPlot + new Vector3(size.x / 2 + 1.5f, 0, 60))
				: HomesGraphs.PathLine(HomesPlot + new Vector3(-60, 0, -size.y / 2 - 1.5f), HomesPlot + new Vector3(60, 0, -size.y / 2 - 1.5f));
			var r = Home(name).Evaluate(new Dictionary<string, object> { ["Region"] = HomesGraphs.Plot(HomesPlot, size.x, size.y), ["Seed"] = seed, ["Paths"] = path });
			Assert.IsTrue(r.Ok, $"{name} seed {seed}: " + string.Join("; ", r.Errors));
			var m = RealizeInstancesNode.Realize(r.Geometry, 0).Mesh;
			Assert.IsNotNull(m, $"{name} seed {seed}: no mesh");
			return m;
		}

		[Test]
		public void HomesFitTheirPlotsWithinBudgetAndVaryBySeed()
		{
			foreach (var name in HomesGraphs.PlotSizes.Keys)
			{
				var size = HomesGraphs.PlotSizes[name];
				var looks = new HashSet<string>();
				for (var seed = 1; seed <= 3; seed++)
				{
					var m = HomeOn(name, seed);
					var triangles = Triangles(m);
					Assert.Less(triangles, HomesTriangleBudget[name], $"{name} seed {seed}: over budget");
					var bounds = new Geometry { Mesh = m }.Bounds();
					Assert.LessOrEqual(bounds.max.x - HomesPlot.x, size.x / 2 + 0.05f, $"{name} seed {seed}: over the plot's side");
					Assert.LessOrEqual(HomesPlot.x - bounds.min.x, size.x / 2 + 0.05f, $"{name} seed {seed}: over the plot's side");
					Assert.LessOrEqual(bounds.max.z - HomesPlot.z, size.y / 2 + 0.05f, $"{name} seed {seed}: over the plot's back");
					Assert.LessOrEqual(HomesPlot.z - bounds.min.z, size.y / 2 + 0.05f, $"{name} seed {seed}: over the plot's front");
					Assert.That(bounds.min.y, Is.InRange(-1.5f, 0f), $"{name} seed {seed}: stands on the plot");
					Assert.Greater(bounds.size.x * bounds.size.z, size.x * size.y * 0.15f, $"{name} seed {seed}: fills its plot");
					var colours = m.FaceAttrs.Get("color").Colors();
					var tint = colours.Aggregate(Vector4.zero, (s, c) => s + (Vector4)c);
					looks.Add($"{triangles} {bounds.size} {tint}");
				}

				Assert.AreEqual(3, looks.Count, $"{name}: each seed makes a different building");
			}
		}

		[Test]
		public void HomesDoorsFaceThePath()
		{
			foreach (var name in HomesGraphs.PlotSizes.Keys)
			{
				foreach (var side in new[] { false, true })
				{
					var m = HomeOn(name, 2, side);
					var colours = m.FaceAttrs.Get("color").Colors();
					// Doors' glass, or the sheds' dark slot
					var door = name is "Barn" or "Shed" or "Summit Hut" ? HomesGraphs.Dark : HomesGraphs.DoorGlass;
					var at = Vector3.zero;
					var count = 0;
					for (var f = 0; f < m.FaceCount; f++)
					{
						if (colours[f] != door) continue;
						at += m.FaceCentre(f);
						count++;
					}

					Assert.Greater(count, 0, $"{name}: a door");
					var towards = side ? Vector3.right : Vector3.back;
					var offset = at / count - HomesPlot;
					offset.y = 0;
					Assert.Greater(Vector3.Dot(offset.normalized, towards), 0.7f, $"{name}: the doors are on the side facing the path ({towards})");
				}
			}
		}

		[Test]
		public void RowUnitsTileTheBandAndBarrelVaultFacesOut()
		{
			var r = Run(b => b.Output(b.Node("Building/Row Units").Set("Width", 30f).Set("Depth", 10f).Set("Sag", 3f).Set("Units", 5).Set("Seed", 4), "Units"));
			var plan = r.Geometry.Mesh;
			Assert.AreEqual(5, plan.FaceCount);
			var area = 0f;
			for (var f = 0; f < plan.FaceCount; f++)
			{
				Assert.Greater(plan.FaceNormal(f).y, 0.99f, "each house's plan faces up (a region)");
				area += plan.FaceArea(f);
			}

			// 10 m deep along a centre line bowed 3 m over 30 m (about 30.8 m long)
			Assert.That(area, Is.InRange(300f, 315f), "the houses fill the band");
			Assert.That(plan.FaceAttrs.Get("floors").Ints(), Is.All.InRange(2, 4));

			var vault = Run(b => b.Output(b.Node("Building/Barrel Vault").Set("Width", 8f).Set("Length", 12f).Set("Rise", 3f), "Mesh")).Geometry;
			Assert.AreEqual(3f, vault.Bounds().max.y, 1e-3f);
			// Half the shell faces out (away from the vault's axis), half in; the ends face along z
			var m = vault.Mesh;
			int outward = 0, inward = 0;
			for (var f = 0; f < m.FaceCount; f++)
			{
				var n = m.FaceNormal(f);
				if (Mathf.Abs(n.z) > 0.9f) continue;
				var c = m.FaceCentre(f);
				if (Vector3.Dot(n, new Vector3(c.x, c.y, 0)) > 0) outward++;
				else inward++;
			}

			Assert.AreEqual(12, outward);
			Assert.AreEqual(12, inward);
		}
	}
}
