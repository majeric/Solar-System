using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// Humble Abode's older ruins (LandmarkGraphs.Ruins): each graph builds on its ground, has its silhouette, keeps to
	/// its triangle budget, has its box colliders, differs by seed, and is kept (nothing growing on it)
	public partial class HeliopauseNodesTests
	{
		/// A ground grid sx by sz metres at step, its heights from h(x, z)
		private static MeshData RuinGround(float sx, float sz, float step, System.Func<float, float, float> h)
		{
			MeshData m = new MeshData();
			int nx = Mathf.RoundToInt(sx / step) + 1, nz = Mathf.RoundToInt(sz / step) + 1;
			for (int j = 0; j < nz; j++)
			{
				for (int i = 0; i < nx; i++)
				{
					float x = -sx / 2 + i * step, z = -sz / 2 + j * step;
					m.AddPoint(new Vector3(x, h(x, z), z));
				}
			}
			for (int j = 0; j + 1 < nz; j++)
			{
				for (int i = 0; i + 1 < nx; i++)
				{
					int a = j * nx + i;
					m.AddFace(a, a + nx, a + nx + 1, a + 1);
				}
			}
			return m;
		}

		private static GraphResult Ruin(string kind, Dictionary<string, object> parameters)
		{
			GeometryGraph graph = LandmarkGraphs.LoadRuins()[kind];
			GraphResult r = graph.Evaluate(parameters);
			Assert.IsTrue(r.Ok, $"{kind}: " + string.Join("; ", r.Errors));
			return r;
		}

		private static int FacesOn(MeshData m, int material) => m.FaceAttrs.Get("material").Ints().Count(x => x == material);

		/// Faces that read as something growing (Majeric, 2026-10-08: the ruins are kept, never overgrown): on the
		/// plants' material, or greener than old stone's weathering leaves it (RuinWriter.Weathering lerped into stone
		/// stays under this); glass and the temple's prayer flags (Plain) aside
		private static int Overgrown(MeshData m)
		{
			int[] materials = m.FaceAttrs.Get("material").Ints();
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			int count = 0;
			for (int k = 0; k < colours.Length; k++)
			{
				Color c = colours[k];
				bool green = c.a > 0.5f && c.g > c.r + 0.04f && materials[k] != LandmarkGraphs.Plain;
				bool plant = materials[k] == LandmarkGraphs.Plants && c.g > c.r;
				count += green || plant ? 1 : 0;
			}
			return count;
		}

		/// A V valley 32 m deep, its floor 2 m under the origin, its rims at 30 m from 110 m out
		private static float Valley(float x, float z) => 32 * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(x) / 110), 1.5f) - 2;

		private static Dictionary<string, object> ViaductInputs(int seed) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(320, 80, 4, Valley) }, ["Seed"] = seed, ["Length"] = 230f, ["Deck Level"] = 30f, ["Planet Radius"] = 6000f,
		};

		[Test]
		public void ViaductCrossesItsValleyOnPiersWithARunFallen()
		{
			GraphResult r = Ruin("Viaduct", ViaductInputs(1));
			MeshData m = r.Geometry.Mesh;
			Bounds bounds = r.Geometry.Bounds();
			Assert.AreEqual(230 + 18, bounds.size.x, 1, "the length between abutments, and the abutments 9 m into the hillsides");
			Assert.Less(bounds.min.y, -2, "piers down into the valley floor");
			Assert.Greater(bounds.max.y, 30.5f, "parapets over the deck");
			Assert.Less(bounds.max.y, 30 + 1.5f, "nothing over the deck but its parapets");
			Assert.Less(Triangles(m), 30000, "within its budget");

			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			List<BoxColliderData> piers = boxes.Where(b => b.Name.StartsWith("Pier")).ToList();
			List<BoxColliderData> decks = boxes.Where(b => b.Name.StartsWith("Deck")).ToList();
			int spans = Mathf.RoundToInt(230 / 18f);
			Assert.AreEqual(spans - 1, piers.Count, "a pier between every two spans");
			Assert.AreEqual(spans - 2, decks.Count, "two spans fallen");
			Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("Abutment")) && boxes.Any(b => b.Name.Contains("haunch")) && boxes.Any(b => b.Name.StartsWith("Parapet")));
			Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("Fallen piece")), "great pieces lying in the valley");
			foreach (BoxColliderData pier in piers)
			{
				float x = pier.Centre.x;
				Assert.LessOrEqual(pier.Centre.y - pier.Size.y / 2, Valley(x, 0), $"{pier.Name} stands in the ground");
			}
			foreach (BoxColliderData deck in decks)
			{
				Assert.AreEqual(30 - deck.Centre.x * deck.Centre.x / 12000, deck.Centre.y + deck.Size.y / 2, 0.05f, $"{deck.Name}'s top is the deck, level round the planet");
			}

			Assert.AreEqual(0, Overgrown(m), "kept: no bushes, trees or ivy, the deck stone");
			Assert.Greater(FacesOn(m, LandmarkGraphs.Stone), 1000, "stone");
		}

		[Test]
		public void ViaductSeedsDiffer()
		{
			MeshData a = Ruin("Viaduct", ViaductInputs(1)).Geometry.Mesh;
			MeshData b = Ruin("Viaduct", ViaductInputs(2)).Geometry.Mesh;
			MeshData again = Ruin("Viaduct", ViaductInputs(1)).Geometry.Mesh;
			Assert.AreEqual(a.FaceCount, again.FaceCount, "the same seed builds the same");
			Assert.AreEqual(a.Positions.Sum(p => p.y), again.Positions.Sum(p => p.y), 1e-2f);
			Assert.AreNotEqual(a.Positions.Sum(p => p.x * 0.37f + p.y), b.Positions.Sum(p => p.x * 0.37f + p.y), "another seed breaks it differently");
		}

		/// A cliff top: level ground to 14 m out, then down 2.5 m a metre to the sea far below
		private static float Cliff(float x, float z) => z < 14 ? 0.3f * Mathf.Sin(x * 0.2f) : -(z - 14) * 2.5f;

		private static Dictionary<string, object> LighthouseInputs(int seed) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(120, 120, 3, Cliff) }, ["Seed"] = seed, ["Height"] = 28f,
		};

		[Test]
		public void LighthouseIsBrokenOpenToTheSeaOverItsStair()
		{
			GraphResult r = Ruin("Sea Lighthouse", LighthouseInputs(1));
			MeshData m = r.Geometry.Mesh;
			Bounds bounds = r.Geometry.Bounds();
			Assert.Greater(bounds.max.y, 28 + 4, "the lamp room's frame over the 28 m tower");
			Assert.Less(Triangles(m), 15000, "within its budget");
			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			List<BoxColliderData> sides = boxes.Where(b => b.Name.StartsWith("Tower side")).ToList();
			Assert.AreEqual(16, sides.Count);
			float Top(BoxColliderData b) => b.Centre.y + b.Size.y / 2;
			float landward = sides.Where(b => b.Centre.z < -2).Min(Top), seaward = sides.Where(b => b.Centre.z > 3).Max(Top);
			Assert.AreEqual(28, landward, 0.6f, "the landward wall stands to the gallery");
			Assert.Less(seaward, 28 * 0.7f, "the seaward wall has fallen away");
			Assert.Greater(boxes.Count(b => b.Name.StartsWith("Step")), 60, "a spiral stair inside");
			Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("Gallery")) && boxes.Any(b => b.Name.StartsWith("Cottage")) && boxes.Any(b => b.Name.StartsWith("Boundary")));
			Assert.Less(boxes.Where(b => b.Name.StartsWith("Cottage")).Max(b => b.Centre.z), -8, "the cottage stands landward");
			Assert.AreEqual(0, Overgrown(m), "kept: nothing growing in the cottage or on the tower");
			MeshData other = Ruin("Sea Lighthouse", LighthouseInputs(2)).Geometry.Mesh;
			Assert.AreNotEqual(m.Positions.Sum(p => p.x * 0.37f + p.y), other.Positions.Sum(p => p.x * 0.37f + p.y), "seeds differ");
		}

		/// Gently rolling plain
		private static float Plain(float x, float z) => 1.5f * Mathf.Sin(x * 0.03f) + Mathf.Cos(z * 0.04f);

		private static Dictionary<string, object> GantryInputs(int seed) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(520, 160, 5, Plain) }, ["Seed"] = seed, ["Height"] = 80f,
		};

		[Test]
		public void GantryTowersOverItsPadAndBlastPit()
		{
			GraphResult r = Ruin("Launch Gantry", GantryInputs(1));
			MeshData m = r.Geometry.Mesh;
			Bounds bounds = r.Geometry.Bounds();
			Assert.Greater(bounds.max.y, 80 + 10, "the tower and its lightning mast, seen from far off");
			Assert.Greater(bounds.max.x, 28 + 190, "the crawlerway runs off along +x");
			Assert.Less(Triangles(m), 20000, "within its budget");
			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			Assert.AreEqual(4, boxes.Count(b => b.Name.StartsWith("Pad ")), "the pad round the pit");
			BoxColliderData pit = boxes.Single(b => b.Name == "Pit floor");
			float padTop = boxes.Where(b => b.Name.StartsWith("Pad ")).Max(b => b.Centre.y + b.Size.y / 2);
			Assert.AreEqual(9, padTop - (pit.Centre.y + pit.Size.y / 2), 0.2f, "the blast pit 9 m deep");
			Assert.Greater(padTop, 2.5f, "the pad over the highest ground under it");
			Assert.AreEqual(4, boxes.Count(b => b.Name.StartsWith("Tower leg")));
			Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("Fallen arm")) && boxes.Any(b => b.Name.StartsWith("Tower platform")));
			Assert.AreEqual(0, Overgrown(m), "kept: no bushes in the pad's cracks or the pit, no creeper on the legs");
			MeshData other = Ruin("Launch Gantry", GantryInputs(2)).Geometry.Mesh;
			Assert.AreNotEqual(m.Positions.Sum(p => p.x * 0.37f + p.y), other.Positions.Sum(p => p.x * 0.37f + p.y), "seeds differ");
		}

		private static Dictionary<string, object> ArcologyInputs(int seed) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(260, 260, 5, (x, z) => 6 * Mathf.Sin(x * 0.02f) + 4 * Mathf.Cos(z * 0.025f)) }, ["Seed"] = seed,
		};

		[Test]
		public void ArcologyFrameStandsRibbedRoundItsFloor()
		{
			GraphResult r = Ruin("Arcology Frame", ArcologyInputs(1));
			MeshData m = r.Geometry.Mesh;
			Bounds bounds = r.Geometry.Bounds();
			Assert.AreEqual(2 * 110 + 4, bounds.size.x, 3, "110 m out to the footings");
			Assert.Greater(bounds.max.y, 50, "the dome's ribs high over the floor");
			Assert.Less(Triangles(m), 20000, "within its budget");
			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			Assert.AreEqual(20, boxes.Count(b => b.Name.StartsWith("Footing")));
			for (int k = 0; k < 20; k++)
			{
				Vector2 foot = ArcologyNode.Foot(k, 20, 110);
				BoxColliderData footing = boxes.Single(b => b.Name == $"Footing {k + 1}");
				Assert.AreEqual(foot.x, footing.Centre.x, 0.01f, "the footings where the plan keeps the wild off them");
				Assert.AreEqual(foot.y, footing.Centre.z, 0.01f);
			}
			Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("Wall")) && boxes.Any(b => b.Name.StartsWith("Rib")));
			Assert.Greater(m.FaceAttrs.Get("color").Colors().Count(c => c.a < 0.5f), 0, "a pane or two of glass left");
			Assert.AreEqual(0, Overgrown(m), "kept: nothing growing on it");
			MeshData other = Ruin("Arcology Frame", ArcologyInputs(2)).Geometry.Mesh;
			Assert.AreNotEqual(m.Positions.Sum(p => p.x * 0.37f + p.y), other.Positions.Sum(p => p.x * 0.37f + p.y), "seeds differ");
		}

		/// A crag: level to 28 m out, then falling 0.9 m a metre, but only 0.35 towards +z (the gate's side)
		private static float Crag(float x, float z)
		{
			float r = Mathf.Sqrt(x * x + z * z);
			return r < 28 ? 0.15f * Mathf.Sin(x * 0.3f) : -(r - 28) * (z > 0 ? 0.35f : 0.9f);
		}

		private static Dictionary<string, object> CastleInputs(int seed) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(240, 300, 4, Crag) }, ["Seed"] = seed,
		};

		[Test]
		public void CastleCrownsItsCragWithWallsTowersGateAndKeep()
		{
			GraphResult r = Ruin("Hill Castle", CastleInputs(1));
			MeshData m = r.Geometry.Mesh;
			Bounds bounds = r.Geometry.Bounds();
			Assert.Greater(bounds.max.y, 20, "the keep stands over the walls");
			Assert.Less(bounds.min.y, -20, "the walls' feet and the rubble down the crag's sides");
			Assert.Less(Triangles(m), 15000, "within its budget");
			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			float Top(BoxColliderData b) => b.Centre.y + b.Size.y / 2;

			// The curtain: 8 m over the ground inside, but for the breach; the wall walk walkable on top
			List<BoxColliderData> curtain = boxes.Where(b => b.Name.StartsWith("Curtain wall")).ToList();
			Assert.Greater(curtain.Count, 30);
			Assert.Greater(curtain.Count(b => Mathf.Abs(Top(b) - 8) < 0.6f), curtain.Count * 2 / 3, "the wall walk at the wall's height");
			Assert.GreaterOrEqual(curtain.Count(b => Top(b) < 3), 2, "a breach");
			Assert.Greater(boxes.Count(b => b.Name.StartsWith("Parapet")), 15, "merlons along the outer edges");
			// Seven towers round the corners, the gatehouse and its arch towards +z, the keep at the back
			for (int k = 1; k <= 7; k++)
			{
				Assert.AreEqual(12, boxes.Count(b => b.Name.StartsWith($"Tower {k} side")), $"tower {k}");
			}
			Assert.AreEqual(2, boxes.Count(b => b.Name.StartsWith("Gatehouse tower")));
			BoxColliderData arch = boxes.Single(b => b.Name == "Gate arch");
			Assert.Greater(arch.Centre.z, 25, "the gate towards +z");
			Assert.Greater(arch.Centre.y - arch.Size.y / 2, 4, "head room through the gate");
			List<BoxColliderData> keep = boxes.Where(b => b.Name.StartsWith("Keep wall")).ToList();
			Assert.AreEqual(16, keep.Count);
			Assert.Less(keep.Max(b => b.Centre.z), -2, "the keep at the back of the court");
			Assert.AreEqual(22, keep.Max(Top), 0.5f, "the keep's height");
			Assert.Less(keep.Min(Top), 22 * 0.6f, "a wall of it broken open");
			// The ramp down from the gate along +z, never rising, gentler than 22 degrees
			List<BoxColliderData> ramp = boxes.Where(b => b.Name.StartsWith("Ramp ") && !b.Name.StartsWith("Ramp wall")).OrderBy(b => b.Centre.z).ToList();
			Assert.Greater(ramp.Count, 4);
			for (int k = 1; k < ramp.Count; k++)
			{
				Assert.LessOrEqual(ramp[k].Centre.y, ramp[k - 1].Centre.y + 0.01f, $"{ramp[k].Name} doesn't rise");
				Assert.Less(Vector3.Angle(ramp[k].Rotation * Vector3.up, Vector3.up), 22.5f, $"{ramp[k].Name} is walkable");
			}
			// The stair to the wall walk: from the court up to the wall's top
			List<BoxColliderData> stair = boxes.Where(b => b.Name.StartsWith("Wall stair")).ToList();
			Assert.AreEqual(2, stair.Count);
			Assert.AreEqual(8, stair.Max(Top), 0.7f, "the stair reaches the wall walk");
			Assert.Less(stair.Max(b => Vector3.Angle(b.Rotation * Vector3.up, Vector3.up)), 45, "the stair is walkable");

			Assert.AreEqual(0, Overgrown(m), "kept: no trees in the court, the keep or the towers, no ivy on the walls");
			MeshData other = Ruin("Hill Castle", CastleInputs(2)).Geometry.Mesh;
			Assert.AreNotEqual(m.Positions.Sum(p => p.x * 0.37f + p.y), other.Positions.Sum(p => p.x * 0.37f + p.y), "seeds differ");
		}

		private static Dictionary<string, object> PyramidInputs(int seed) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(200, 200, 4, Plain) }, ["Seed"] = seed,
		};

		[Test]
		public void PyramidRisesInTiersToItsShrineUpAWalkableStair()
		{
			GraphResult r = Ruin("Step Pyramid", PyramidInputs(1));
			MeshData m = r.Geometry.Mesh;
			Bounds bounds = r.Geometry.Bounds();
			Assert.Greater(bounds.max.y, 40, "the shrine's roof comb over the 36 m platform");
			Assert.Less(bounds.max.y, 60, "40-60 m tall in all");
			Assert.Less(Triangles(m), 15000, "within its budget");
			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			float Top(BoxColliderData b) => b.Centre.y + b.Size.y / 2;

			// Nine tiers, each narrower and higher; the platform on top
			List<BoxColliderData> tiers = boxes.Where(b => b.Name.StartsWith("Tier")).OrderBy(b => b.Centre.y).ToList();
			Assert.AreEqual(9, tiers.Count);
			Assert.AreEqual(72, tiers[0].Size.x, 1.5f, "the base 72 m across");
			for (int k = 1; k < tiers.Count; k++)
			{
				Assert.Less(tiers[k].Size.x, tiers[k - 1].Size.x - 1, $"{tiers[k].Name} steps in, leaving a terrace");
				Assert.Greater(Top(tiers[k]), Top(tiers[k - 1]) + 3);
			}
			BoxColliderData platform = boxes.Single(b => b.Name == "Platform");
			// The platform 36 m over the lowest of the gently rolling ground (about 1.2 m down)
			Assert.AreEqual(36 - 1.2f, Top(platform), 0.6f);

			// The stair: up the +z face from the ground to the platform's height, walkable (under 50 degrees)
			BoxColliderData stair = boxes.Single(b => b.Name == "Stair");
			float lean = Vector3.Angle(stair.Rotation * Vector3.up, Vector3.up);
			Assert.Less(lean, 48, "the stair's slope");
			Assert.Greater(lean, 38, "a steep temple stair");
			Assert.Greater(stair.Centre.z, 20, "up the +z face");
			BoxColliderData landing = boxes.Single(b => b.Name == "Stair landing");
			Assert.AreEqual(Top(platform), Top(landing), 0.05f, "the stair arrives at the platform's level");
			Assert.AreEqual(2, boxes.Count(b => b.Name.StartsWith("Balustrade")));

			// The shrine: three doorways in its front, a roof comb, a corner fallen
			List<BoxColliderData> walls = boxes.Where(b => b.Name.StartsWith("Shrine wall")).ToList();
			Assert.AreEqual(3, walls.Count(b => b.Name.StartsWith("Shrine wall 3.") && b.Centre.y - b.Size.y / 2 > Top(platform) + 3), "three doorways");
			Assert.AreEqual(3, boxes.Count(b => b.Name.StartsWith("Shrine roof")), "a quarter of the roof fallen in with its corner");
			Assert.IsTrue(boxes.Any(b => b.Name == "Roof comb"));

			Assert.AreEqual(0, Overgrown(m), "kept: no trees on its terraces, no vines down its faces");
			MeshData other = Ruin("Step Pyramid", PyramidInputs(2)).Geometry.Mesh;
			Assert.AreNotEqual(m.Positions.Sum(p => p.x * 0.37f + p.y), other.Positions.Sum(p => p.x * 0.37f + p.y), "seeds differ");
		}

		/// A mountainside falling 0.55 m a metre towards +z, a little uneven across
		private static float Mountainside(float x, float z) => -0.55f * z + 2 * Mathf.Sin(x * 0.07f);

		private static Dictionary<string, object> TempleInputs(int seed, float snow) => new()
		{
			["Ground"] = new Geometry { Mesh = RuinGround(120, 200, 4, Mountainside) }, ["Seed"] = seed, ["Snow"] = snow,
		};

		[Test]
		public void TempleStepsUpItsMountainsideWithAStairFromBelow()
		{
			GraphResult r = Ruin("Mountain Temple", TempleInputs(1, 1));
			MeshData m = r.Geometry.Mesh;
			Assert.Less(Triangles(m), 15000, "within its budget");
			List<BoxColliderData> boxes = r.Geometry.Colliders.OfType<BoxColliderData>().ToList();
			float Top(BoxColliderData b) => b.Centre.y + b.Size.y / 2;

			// Three halls, each floor higher up the slope; the middle one roofless, a corner of the lowest's roof fallen
			float[] floors = Enumerable.Range(1, 3).Select(k => Top(boxes.Single(b => b.Name == $"Hall {k} floor"))).ToArray();
			Assert.Greater(floors[1], floors[0] + 6, "the second hall a tier up");
			Assert.Greater(floors[2], floors[1] + 6, "the third higher again");
			Assert.AreEqual(3, boxes.Count(b => b.Name.StartsWith("Hall 1 roof")));
			Assert.AreEqual(0, boxes.Count(b => b.Name.StartsWith("Hall 2 roof")), "the middle hall roofless");
			Assert.AreEqual(4, boxes.Count(b => b.Name.StartsWith("Hall 3 roof")));
			// The halls' fronts stand tall over the slope below them
			BoxColliderData front = boxes.Where(b => b.Name.StartsWith("Hall 1 wall 3.")).OrderBy(b => b.Centre.y - b.Size.y / 2).First();
			Assert.Greater(Top(front) - (front.Centre.y - front.Size.y / 2), 12, "the lowest hall's front down to the rock");
			Assert.IsTrue(boxes.Any(b => b.Name == "Pavilion"), "the gilt pavilion on the top hall's roof");

			// The stair: from 60 m below the door up to its landing at the lowest hall's floor, walkable all the way
			List<BoxColliderData> stair = boxes.Where(b => b.Name.StartsWith("Stair flight")).ToList();
			Assert.Greater(stair.Count, 30);
			Assert.Less(stair.Min(Top), floors[0] - 40, "it starts far down the slope");
			Assert.AreEqual(floors[0], Top(boxes.Single(b => b.Name == "Door landing")), 0.05f, "it arrives at the door");
			Assert.Less(stair.Max(b => Vector3.Angle(b.Rotation * Vector3.up, Vector3.up)), 38, "no flight steeper than 0.65");
			Assert.Greater(stair.Max(b => b.Centre.x) - stair.Min(b => b.Centre.x), 20, "zig-zagging across the slope");

			// Two stupas, one's spire fallen; five flag poles and their flags
			Assert.AreEqual(2, boxes.Count(b => b.Name.EndsWith(" base") && b.Name.StartsWith("Stupa")));
			Assert.IsTrue(boxes.Any(b => b.Name == "Stupa 2 spire"));
			Assert.AreEqual(5, boxes.Count(b => b.Name.StartsWith("Flag pole")));
			Assert.Greater(FacesOn(m, LandmarkGraphs.Plain), 300, "the prayer flags, both faces");
			Assert.AreEqual(0, Overgrown(m), "kept: nothing growing on it");

			// Snow on the ledges when it's cold, none when it isn't
			int Snowy(MeshData mesh) => mesh.FaceAttrs.Get("color").Colors().Count(c => c.r > 0.85f && c.g > 0.85f && c.b > 0.9f);
			MeshData bare = Ruin("Mountain Temple", TempleInputs(1, 0)).Geometry.Mesh;
			Assert.Greater(Snowy(m), 200, "snow on the roofs, ledges and steps");
			Assert.Less(Snowy(bare), 20);
			MeshData other = Ruin("Mountain Temple", TempleInputs(2, 1)).Geometry.Mesh;
			Assert.AreNotEqual(m.Positions.Sum(p => p.x * 0.37f + p.y), other.Positions.Sum(p => p.x * 0.37f + p.y), "seeds differ");
		}
	}
}
