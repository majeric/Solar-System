using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	/// The wild on a planet: Terrain/Planet Cells on a stand-in planet (PlanetSurface), and WildGraph's trees on it
	public partial class HeliopauseNodesTests
	{
		/// A stand-in planet 6,200 m round (the sea at 6,000) centred under the graph's origin: woods on its +x side only,
		/// and, if steep, ground rising at 45 degrees towards +x on the -z side; all temperate (band 2), wet on the +z side
		/// and dry on the -z, with a tall wet-ground tree and a short dry-ground one
		private class TestPlanet : IPlanetGround
		{
			public bool Steep;
			public Vector3 Centre => new(0, -6200, 0);
			public Quaternion Rotation => Quaternion.identity;
			public float SeaRadius => 6000;

			public float[] Radii(Vector3[] directions)
			{
				float[] radii = new float[directions.Length];
				for (int k = 0; k < radii.Length; k++)
				{
					Vector3 d = directions[k];
					radii[k] = 6200 + (Steep && d.z < 0 ? d.x * 6200 : 0);
				}
				return radii;
			}

			public float WoodAt(Vector3 direction) => direction.x > 0 ? 1 : 0;

			public int Band(Vector3 direction, float heightAboveSea, float draw, out float wetness)
			{
				wetness = direction.z > 0 ? 0.8f : 0.2f;
				return 2;
			}

			public IReadOnlyList<PlanetPlant> Plants(int band, string kind) => band != 2 ? Nothing : kind switch
			{
				"Tree" => Trees,
				"Bush" => Bushes,
				"Rock" => Rocks,
				_ => Nothing,
			};

			/// Bushes 200 to the hectare everywhere, no rocks at all
			public float Density(Vector3 direction, int band, string kind) => kind == "Bush" ? 200 : 0;

			private static readonly List<PlanetPlant> Nothing = new();
			private static readonly List<PlanetPlant> Bushes = new() { new PlanetPlant { Name = "Bush", Shape = Post(), ModelHeight = 1, Height = new Vector2(1, 2) } };
			private static readonly List<PlanetPlant> Rocks = new() { new PlanetPlant { Name = "Rock", Shape = Post(), ModelHeight = 1, Height = new Vector2(1, 2), FollowGround = true } };

			private static readonly List<PlanetPlant> Trees = new()
			{
				new PlanetPlant { Name = "Wet tree", Shape = Post(), ModelHeight = 1, Height = new Vector2(8, 12), Wetness = new Vector2(0.6f, 1), MaxSlope = 40 },
				new PlanetPlant { Name = "Dry tree", Shape = Post(), ModelHeight = 1, Height = new Vector2(4, 6), Wetness = new Vector2(0, 0.4f), MaxSlope = 40 },
			};

			/// A 1 m post, its foot at the origin
			private static Geometry Post()
			{
				MeshData m = new MeshData();
				m.AddPoint(new Vector3(-0.1f, 0, 0));
				m.AddPoint(new Vector3(0.1f, 0, 0));
				m.AddPoint(new Vector3(0, 1, 0));
				m.AddFace(0, 1, 2);
				return new Geometry { Mesh = m };
			}
		}

		/// Runs build with the stand-in planet as the planet under every point
		private static GraphResult OnTestPlanet(System.Action<GraphBuilder> build, bool steep = false, Dictionary<string, object> parameters = null)
		{
			System.Func<Vector3, IPlanetGround> was = PlanetSurface.Find;
			TestPlanet planet = new TestPlanet { Steep = steep };
			PlanetSurface.Find = _ => planet;
			try
			{
				return Run(build, parameters);
			}
			finally
			{
				PlanetSurface.Find = was;
			}
		}

		[Test]
		public void PlanetCellsLieOnTheGroundWithTheirSlopeHeightAndWood()
		{
			GraphResult r = OnTestPlanet(b => b.Output(b.Node("Terrain/Planet Cells").Set("Size", 40f).Set("Spacing", 4f).Set("Jitter", 0f), "Points"));
			Assert.AreEqual(0, r.Errors.Count, string.Join("; ", r.Errors));
			PointCloud points = r.Geometry.Points;
			Assert.AreEqual(100, points.Count, "a 40 m square at 4 m: 10 by 10");
			float[] slope = points.Attrs.Get("slope").Floats();
			float[] height = points.Attrs.Get("height").Floats();
			float[] wood = points.Attrs.Get("wood").Floats();
			for (int k = 0; k < points.Count; k++)
			{
				Vector3 p = points.Positions[k];
				Assert.AreEqual(6200, (p - new Vector3(0, -6200, 0)).magnitude, 0.01f, "on the ground");
				Assert.Less(slope[k], 0.5f, "a round planet is level underfoot");
				Assert.AreEqual(200, height[k], 0.01f, "200 m over the sea");
				Assert.AreEqual(p.x > 0 ? 1 : 0, wood[k], "the woods where the map has them");
			}
		}

		[Test]
		public void PlanetCellsFindNoGroundWithNoPlanet()
		{
			System.Func<Vector3, IPlanetGround> was = PlanetSurface.Find;
			PlanetSurface.Find = null;
			try
			{
				GraphResult r = Run(b => b.Output(b.Node("Terrain/Planet Cells"), "Points"));
				Assert.AreEqual(0, r.Errors.Count, string.Join("; ", r.Errors));
				Assert.AreEqual(0, r.Geometry.Points?.Count ?? 0);
			}
			finally
			{
				PlanetSurface.Find = was;
			}
		}

		/// The wild's trees (its bushes and rocks left out)
		private static List<Vector3> WildTrees(bool steep = false, int seed = 0)
		{
			InstanceData wild = OnTestPlanet(WildGraph.Build, steep, new Dictionary<string, object> { ["Size"] = 80f, ["Seed"] = seed }).Geometry.Instances;
			return Enumerable.Range(0, wild.Count).Where(k => wild.Refs[wild.RefIndex[k]].Name.EndsWith("tree")).Select(k => (Vector3)wild.Transforms[k].GetColumn(3)).ToList();
		}

		[Test]
		public void PlanetWildGrowsTreesOnlyInTheWoodsOnGentleGround()
		{
			List<Vector3> level = WildTrees();
			Assert.Greater(level.Count, 20, "a wood on the +x side");
			Assert.IsTrue(level.All(p => p.x > -1.5f), "no trees where the map has no woods (a cell's jitter aside)");
			List<Vector3> steep = WildTrees(steep: true);
			Assert.IsTrue(steep.All(p => p.z > -1.5f), "none on the 45 degree ground");
			Assert.Greater(steep.Count, 5, "but still some on the level +z side");
		}

		[Test]
		public void PlanetWildPicksItsBandsPlantForTheWetnessAtItsSize()
		{
			InstanceData trees = OnTestPlanet(WildGraph.Build, false, new Dictionary<string, object> { ["Size"] = 80f }).Geometry.Instances;
			Assert.Greater(trees.Count, 20);
			int wet = 0, dry = 0;
			for (int k = 0; k < trees.Count; k++)
			{
				string name = trees.Refs[trees.RefIndex[k]].Name;
				if (!name.EndsWith("tree"))
				{
					continue;
				}
				Vector3 at = trees.Transforms[k].GetColumn(3);
				float tall = trees.Transforms[k].lossyScale.y;
				if (at.z > 2)
				{
					Assert.AreEqual("Wild/Wet tree", name, "the wet side's tree");
					Assert.That(tall, Is.InRange(7.99f, 12.01f), "a wet tree's height");
					wet++;
				}
				else if (at.z < -2)
				{
					Assert.AreEqual("Wild/Dry tree", name, "the dry side's tree");
					Assert.That(tall, Is.InRange(3.99f, 6.01f), "a dry tree's height");
					dry++;
				}
			}
			Assert.Greater(wet, 0);
			Assert.Greater(dry, 0);
		}

		[Test]
		public void PlanetWildUnderstoreyKeepsClearOfTheTrunksAtTheLandsDensity()
		{
			InstanceData wild = OnTestPlanet(WildGraph.Build, false, new Dictionary<string, object> { ["Size"] = 80f }).Geometry.Instances;
			List<Vector3> trees = new List<Vector3>(), bushes = new List<Vector3>();
			for (int k = 0; k < wild.Count; k++)
			{
				string name = wild.Refs[wild.RefIndex[k]].Name;
				Vector3 at = wild.Transforms[k].GetColumn(3);
				Assert.AreNotEqual("Wild/Rock", name, "no rocks where the density is 0");
				(name == "Wild/Bush" ? bushes : trees).Add(at);
			}
			foreach (Vector3 bush in bushes)
			{
				Assert.Greater(trees.Min(t => (t - bush).magnitude), 1.49f, "a bush on a trunk");
			}
			// 200 to the hectare over 0.64 ha, less what the trunks keep clear
			Assert.That(bushes.Count, Is.InRange(40, 150), "about as many bushes as the density gives");
		}

		[Test]
		public void PlanetWildIsTheSameEveryVisit()
		{
			List<Vector3> once = WildTrees(seed: 3);
			List<Vector3> again = WildTrees(seed: 3);
			Assert.AreEqual(once.Count, again.Count);
			for (int k = 0; k < once.Count; k++)
			{
				Assert.Less((once[k] - again[k]).magnitude, 1e-4f);
			}
			Assert.AreNotEqual(string.Join(";", once), string.Join(";", WildTrees(seed: 4)), "another seed, another wild");
		}
	}
}
