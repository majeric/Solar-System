using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The walk-in train: it builds within budget, its pieces are named for the game, its door openings are clear of
	/// colliders, and a standing astronaut can be walked from the rear cab to the front cab.
	public partial class HeliopauseNodesTests
	{
		private static GeometryGraph _walkIn;

		private static GraphResult TrainRun(float doorsOpen = 0f)
		{
			_walkIn ??= TrainGraphs.Create(save: false);
			GraphResult r = _walkIn.Evaluate(new Dictionary<string, object> { ["Doors Open"] = doorsOpen });
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			return r;
		}

		/// Every box collider in the train's frame as a world-aligned box (they are all axis-aligned boxes, turned by
		/// quarter turns at most)
		private static List<(string Name, Bounds Box)> TrainBoxes(GeometryOutput output)
		{
			List<(string, Bounds)> boxes = new List<(string, Bounds)>();
			foreach (IColliderData c in output.Colliders)
			{
				BoxColliderData box = (BoxColliderData)c;
				Bounds b = new Bounds(box.Transform.MultiplyPoint3x4(box.Centre), Vector3.zero);
				for (int i = 0; i < 8; i++)
				{
					Vector3 corner = box.Centre + Vector3.Scale(box.Size / 2, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
					b.Encapsulate(box.Transform.MultiplyPoint3x4(corner));
				}
				boxes.Add((c.Name, b));
			}
			return boxes;
		}

		private static void TrainGraphsInside(GeometryGraph graph, string path, List<string> tooBig)
		{
			if (graph.nodes.Count > 25)
			{
				tooBig.Add($"{path} ({graph.nodes.Count})");
			}
			foreach (NodeData n in graph.nodes.Where(n => n.type == "Group/Node Group"))
			{
				GeometryGraph inner = n.GetDefault("Graph")?.obj as GeometryGraph;
				Assert.IsNotNull(inner, path + " has a group with no graph");
				TrainGraphsInside(inner, path + " > " + (string.IsNullOrEmpty(n.label) ? inner.name : n.label), tooBig);
			}
		}

		[Test]
		public void TheWalkInTrainIsInsideItsBudgetAndTheOldTrainsFootprint()
		{
			GraphResult r = TrainRun();
			GeometryOutput output = GeometryOutput.From(r);
			Debug.Log($"Walk-in train: {output.Triangles} triangles, {output.Colliders.Count} colliders, {output.Objects.Count} named objects, {output.Anchors.Count} anchors, {output.Lights.Count} lights");
			Assert.Less(output.Triangles, 25000, "triangles");
			Bounds all = r.Geometry.Bounds();
			Assert.AreEqual(66f, all.size.z, 3f, "about the old train's length");
			Assert.Less(all.size.x, 3.2f, "no wider than the track's clearance");
			Assert.Less(all.max.y, 5.2f, "under the contact wire");
			Assert.AreEqual(0f, all.center.z, 0.5f, "centred, so the station holds it");
			Assert.AreEqual(6, output.Lights.Count, "two real lights a car");
		}

		[Test]
		public void EveryWalkInTrainGraphIsNamedPartsInsideTheNodeBudget()
		{
			TrainRun();
			List<string> tooBig = new List<string>();
			TrainGraphsInside(_walkIn, "Train", tooBig);
			Assert.IsEmpty(tooBig, "graphs over a screenful: " + string.Join("; ", tooBig));
		}

		[Test]
		public void TheDoorsAndCabControlsAreNamedForTheGame()
		{
			GeometryOutput output = GeometryOutput.From(TrainRun());
			foreach (string car in new[] { "Front Car", "Middle Car", "Rear Car" })
			{
				foreach (string side in new[] { "Left", "Right" })
				{
					foreach (int n in new[] { 1, 2 })
					{
						string name = $"{car} Door {side} {n}";
						Assert.AreEqual(1, output.Objects.Count(o => o.Name == name), name);
					}
				}
			}

			foreach (string name in new[] { "Front Cab Control", "Rear Cab Control", "Front Cab Seat", "Rear Cab Seat" })
			{
				Assert.AreEqual(1, output.Anchors.Count(a => a.Name == name), name);
			}
			Assert.AreEqual(32, output.Anchors.Count(a => a.Name.Contains(" Seat ")), "a sitting anchor for every bench seat");
			Assert.Greater(output.Anchors.First(a => a.Name == "Front Cab Control").Matrix.GetColumn(3).z, 28f, "the front cab is at the front");
			Assert.Less(output.Anchors.First(a => a.Name == "Rear Cab Control").Matrix.GetColumn(3).z, -28f, "and the rear cab at the back");
		}

		private static Bounds TrainObjectBounds(GeometryOutput output, string name)
		{
			(string Name, List<GeometryOutput.MeshPart> Meshes, GeometryGraph Source) o = output.Objects.First(x => x.Name == name);
			Bounds b = o.Meshes[0].Mesh.bounds;
			foreach (GeometryOutput.MeshPart part in o.Meshes)
			{
				b.Encapsulate(part.Mesh.bounds);
			}
			return b;
		}

		[Test]
		public void TheDoorsSlideAlongTheCarWhenOpened()
		{
			GeometryOutput shut = GeometryOutput.From(TrainRun(0f));
			GeometryOutput open = GeometryOutput.From(TrainRun(1f));
			foreach (string name in new[] { "Front Car Door Right 1", "Middle Car Door Left 2", "Rear Car Door Right 2" })
			{
				Bounds a = TrainObjectBounds(shut, name), b = TrainObjectBounds(open, name);
				Assert.AreEqual(1.55f, Mathf.Abs(b.center.z - a.center.z), 0.01f, name + " slides 1.55 m");
				Assert.AreEqual(a.center.x, b.center.x, 0.001f, name + " stays in its wall");
			}
		}

		/// The doorway of every door has no collider in it, and wall colliders stand either side of it
		[Test]
		public void TheDoorOpeningsAreClearOfColliders()
		{
			GeometryOutput output = GeometryOutput.From(TrainRun());
			List<(string Name, Bounds Box)> boxes = TrainBoxes(output);
			List<float> doorZs = new List<float>();
			foreach (float d in new[] { -4.6f, 2.4f })
			{
				doorZs.Add(21f + d);
				doorZs.Add(-21f - d);
			}
			doorZs.Add(-4.2f);
			doorZs.Add(4.2f);

			foreach (float z in doorZs)
			{
				foreach (int side in new[] { 1, -1 })
				{
					// What a person walking in or out sweeps: the doorway's width, from the platform to the aisle
					Bounds opening = new Bounds();
					opening.SetMinMax(new Vector3(Mathf.Min(side * 1.0f, side * 1.9f), 1.0f, z - 0.65f), new Vector3(Mathf.Max(side * 1.0f, side * 1.9f), 3.0f, z + 0.65f));
					foreach ((string name, Bounds box) in boxes)
					{
						Assert.IsFalse(opening.Intersects(box), $"{name} {box} blocks the doorway at z {z} on side {side}");
					}

					bool wallBeside = boxes.Any(b => b.Name == "Car Wall" && Mathf.Abs(b.Box.center.x - side * 1.375f) < 0.02f
						&& (Mathf.Abs(b.Box.max.z - (z - 0.7f)) < 0.02f || Mathf.Abs(b.Box.min.z - (z + 0.7f)) < 0.02f));
					Assert.IsTrue(wallBeside, $"a wall stands beside the door at z {z} on side {side}");
				}
			}
		}

		/// A standing astronaut (0.6 m wide, 1.8 m tall, feet on the floor with a 0.1 m step allowed) walks the aisle
		/// from the rear cab through the gangways to the front cab: a floor all the way, nothing in the way
		[Test]
		public void TheAstronautCanWalkTheWholeTrainAndIntoBothCabs()
		{
			GeometryOutput output = GeometryOutput.From(TrainRun());
			List<(string Name, Bounds Box)> boxes = TrainBoxes(output);

			for (float z = -30.4f; z <= 30.4f; z += 0.25f)
			{
				Vector3 foot = new Vector3(z < -24.5f ? 0.8f : z > 24.5f ? -0.8f : 0f, 0.9f, z);
				Assert.IsTrue(boxes.Any(b => b.Box.Contains(foot)), $"a floor under the walker at z {z}");
			}

			void Corridor(float x, float z0, float z1)
			{
				Bounds walker = new Bounds();
				walker.SetMinMax(new Vector3(x - 0.3f, 1.05f, Mathf.Min(z0, z1)), new Vector3(x + 0.3f, 0.95f + 1.8f, Mathf.Max(z0, z1)));
				foreach ((string name, Bounds box) in boxes)
				{
					Assert.IsFalse(walker.Intersects(box), $"{name} {box} is in the way between z {z0} and {z1} at x {x}");
				}
			}

			// The rear cab's bulkhead door is on the train's right, the front cab's on its left
			Corridor(0.8f, -30.4f, -24f);
			Corridor(0f, -26f, 26f);
			Corridor(-0.8f, 24f, 30.4f);
		}

		[Test]
		public void TheInsideFitsAStandingAstronaut()
		{
			List<(string Name, Bounds Box)> boxes = TrainBoxes(GeometryOutput.From(TrainRun()));
			float ceiling = boxes.Where(b => b.Name == "Car Roof").Min(b => b.Box.min.y);
			Assert.GreaterOrEqual(ceiling - TrainGraphs.FloorTop, 2.1f, "head room above the floor");
			Assert.AreEqual(TrainGraphs.FloorTop, boxes.Where(b => b.Name == "Car Floor").Max(b => b.Box.max.y), 0.001f, "floor level with the platform");
		}
	}
}
