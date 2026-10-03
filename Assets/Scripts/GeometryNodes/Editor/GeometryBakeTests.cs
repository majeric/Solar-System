using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// A face for comparing: its corners placed by at, its colour and material
		private struct BakeFace
		{
			public Vector3[] Corners;
			public string Look;
			public Vector3 Centre;
		}

		private static List<BakeFace> BakeFaces(MeshData m, Matrix4x4 at)
		{
			var colours = m.FaceAttrs.Get("color")?.Colors();
			var materials = m.FaceAttrs.Get("material")?.Ints();
			var faces = new List<BakeFace>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				var corners = new Vector3[m.FaceSize[f]];
				var centre = Vector3.zero;
				for (var i = 0; i < corners.Length; i++)
				{
					corners[i] = at.MultiplyPoint3x4(m.Positions[m.Corner(f, i)]);
					centre += corners[i] / corners.Length;
				}

				faces.Add(new BakeFace { Corners = corners, Centre = centre,
					Look = (colours == null ? "-" : colours[f].ToString("F3")) + (materials == null ? 0 : materials[f]) });
			}

			return faces;
		}

		/// How many of a's faces have no twin in b (same look, every corner within a millimetre, in order); each face
		/// of b twins at most one
		private static int Unmatched(List<BakeFace> a, List<BakeFace> b)
		{
			Vector3Int Cell(Vector3 p) => Vector3Int.FloorToInt(p * 20);
			var grid = new Dictionary<Vector3Int, List<int>>();
			for (var i = 0; i < b.Count; i++)
			{
				var c = Cell(b[i].Centre);
				if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<int>();
				list.Add(i);
			}

			var used = new bool[b.Count];
			var missing = 0;
			foreach (var face in a)
			{
				var found = false;
				var cell = Cell(face.Centre);
				for (var dx = -1; dx <= 1 && !found; dx++)
				for (var dy = -1; dy <= 1 && !found; dy++)
				for (var dz = -1; dz <= 1 && !found; dz++)
				{
					if (!grid.TryGetValue(cell + new Vector3Int(dx, dy, dz), out var list)) continue;
					foreach (var j in list)
					{
						var other = b[j];
						if (used[j] || other.Look != face.Look || other.Corners.Length != face.Corners.Length) continue;
						var same = true;
						for (var k = 0; k < face.Corners.Length && same; k++) same = (face.Corners[k] - other.Corners[k]).sqrMagnitude < 1e-6f;
						if (!same) continue;
						used[j] = found = true;
						break;
					}
				}

				if (!found) missing++;
			}

			return missing;
		}

		/// Frees a ship graph and the groups inside it (they're in memory only, and pile up otherwise)
		private static void FreeShip(GeometryGraph graph) => GeometryGraph.Free(graph);

		private static GeometryGraph BakeShip()
		{
			var b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			return b.Graph;
		}

		[Test]
		public void BakedShipIsTheFrozenHullPlusTheIrisBladesAndLadderSectionsPosedExactly()
		{
			var graph = BakeShip();
			try
			{
				var baked = GraphBaker.Bake(graph, null, Matrix4x4.identity);
				Assert.IsTrue(baked.Ok, string.Join("; ", baked.Problems.Concat(baked.Errors.Select(e => e.ToString()))));
				CollectionAssert.AreEquivalent(new[] { "Iris Open", "Ladder Down" }, baked.LiveInputs);
				Assert.AreEqual(12, baked.Pieces.Count(p => p.Name.Contains("Blade swing")), "a piece per iris blade");
				Assert.AreEqual(5, baked.Pieces.Count(p => p.Name.Contains("Section")), "a piece per ladder section");
				Assert.AreEqual(17, baked.Pieces.Count);
				Assert.IsTrue(baked.Static.Colliders.Any(c => c.Name == "COL_Door"), "the colliders stay with the frozen part");
				Assert.IsNotNull(baked.Plan, "the pose flattens");
				// At other Live values, the frozen part plus the pieces placed by a pose is the full evaluation, face
				// for face (positions to 2 mm, colours, materials)
				foreach (var (iris, ladder) in new[] { (0f, 1f), (0.6f, 0.3f), (1f, 0f) })
				{
					var values = new Dictionary<string, object> { ["Iris Open"] = iris, ["Ladder Down"] = ladder };
					var full = BakeFaces(graph.Evaluate(values).Geometry.Mesh, Matrix4x4.identity);
					var pose = GraphBaker.Pose(graph, values, Matrix4x4.identity);
					// The flattened pose places every piece where the full pose does
					var flat = baked.Plan.Run(values);
					foreach (var piece in baked.Pieces)
					for (var k = 0; k < 16; k++)
						Assert.AreEqual(pose[piece.Id][k], flat[piece.Id][k], 1e-5f, piece.Name);
					var rebuilt = BakeFaces(baked.Static.Mesh, Matrix4x4.identity);
					foreach (var piece in baked.Pieces) rebuilt.AddRange(BakeFaces(piece.Geometry.Mesh, pose[piece.Id]));
					Assert.AreEqual(full.Count, rebuilt.Count, $"faces at iris {iris}, ladder {ladder}");
					Assert.AreEqual(0, Unmatched(full, rebuilt), $"faces of the full evaluation missing from the baked one at iris {iris}, ladder {ladder}");
				}
			}
			finally { FreeShip(graph); }
		}

		[Test]
		public void PosingBuildsNoFrozenGeometry()
		{
			var graph = BakeShip();
			try
			{
				// A pose skips every node no Live input reaches: no hull, cabin or skids are built, only matrices
				var tracking = new PieceTracking { Pose = true };
				var result = GraphBaker.Run(graph, new Dictionary<string, object> { ["Iris Open"] = 0.5f }, Matrix4x4.identity, tracking);
				Assert.AreEqual(0, result.Errors.Count);
				CollectionAssert.IsEmpty(tracking.Problems);
				Assert.AreEqual(0, result.Geometry.Mesh?.FaceCount ?? 0);
				Assert.AreEqual(17, result.Geometry.Pieces.Count);
			}
			finally { FreeShip(graph); }
		}

		[Test]
		public void BakeReportsALiveInputThatReshapesGeometry()
		{
			var b = GraphBuilder.New("Reshaping");
			try
			{
				// A Live radius changes the cylinder's shape, not its transform: the bake can't freeze it, and says so
				b.Parameter("Radius", ValueKind.Float, 1f, 0.5f, 2f, hasRange: true);
				b.Graph.Input("Radius").live = true;
				b.Output(b.Node("Mesh/Cylinder").FromInput("Radius", "Radius"), "Mesh");
				var baked = GraphBaker.Bake(b.Graph, null, Matrix4x4.identity);
				Assert.IsFalse(baked.Ok);
				Assert.That(baked.Problems, Has.Some.Contains("changes the frozen geometry"));
				// One Live input moving a cube is clean, and a graph without Live inputs is all frozen
				var c = GraphBuilder.New("Moving");
				c.Parameter("Height", ValueKind.Float, 0f);
				c.Graph.Input("Height").live = true;
				var at = c.Node("Utility/Combine XYZ").FromInput("Height", "Y");
				c.Output(c.Node("Geometry/Transform").From(c.Node("Mesh/Cube"), "Mesh", "Geometry").From(at, "Vector", "Translation"));
				var moving = GraphBaker.Bake(c.Graph, new Dictionary<string, object> { ["Height"] = 2f }, Matrix4x4.identity);
				Assert.IsTrue(moving.Ok, string.Join("; ", moving.Problems));
				Assert.AreEqual(1, moving.Pieces.Count);
				Assert.AreEqual(0, moving.Static.Mesh?.FaceCount ?? 0);
				Assert.AreEqual(2f, moving.Pieces[0].Matrix.GetColumn(3).y, 1e-5f);
				Assert.AreEqual(0.5f, moving.Pieces[0].Geometry.Mesh.Positions.Max(p => p.y), 1e-5f, "the cube in its own space, not moved");
				c.Graph.Input("Height").live = false;
				var still = GraphBaker.Bake(c.Graph, null, Matrix4x4.identity);
				Assert.AreEqual(0, still.Pieces.Count);
				Assert.AreEqual(6, still.Static.Mesh.FaceCount);
				Object.DestroyImmediate(c.Graph);
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void RendererBakesALiveGraphAndOnlyPosesWhenALiveInputChanges()
		{
			var graph = BakeShip();
			var go = new GameObject("Baked ship");
			try
			{
				var renderer = go.AddComponent<GeometryGraphRenderer>();
				renderer.graph = graph;
				renderer.SyncParameters();
				renderer.Rebuild();
				Assert.IsNotNull(renderer.Baked, renderer.Status);
				Assert.IsTrue(renderer.Baked.Ok, renderer.Status);
				var bake = renderer.Baked;
				var holder = go.transform.Find("GN Ship");
				var blade = holder.Cast<Transform>().First(t => t.name.EndsWith("Blade swing"));
				var section = holder.Cast<Transform>().First(t => t.name.EndsWith("Section 4"));
				var closed = blade.localRotation;
				var down = section.localPosition;
				renderer.SetLive("Iris Open", 1f);
				renderer.SetLive("Ladder Down", 0f);
				Assert.AreSame(bake, renderer.Baked, "a Live input doesn't rebake");
				Assert.Greater(Quaternion.Angle(closed, blade.localRotation), 50f, "the blade swung open");
				Assert.Greater(section.localPosition.y - down.y, 2f, "the bottom section slid up");
				renderer.SetLive("Hull Length", 13f);
				Assert.AreNotSame(bake, renderer.Baked, "a baked input does");
			}
			finally
			{
				Object.DestroyImmediate(go);
				FreeShip(graph);
			}
		}

		[Test]
		public void CollidersAnchorsAndNamedObjectsBuildAsNamedObjects()
		{
			var b = GraphBuilder.New("Named");
			var parent = new GameObject("Named output");
			try
			{
				// A trigger box named for the game, an anchor moved with its part, and a mesh made its own object
				var zone = b.Node("Geometry/Box Collider").From(b.Node("Mesh/Cube"), "Mesh", "Geometry").Set("Name", "Zone_Test").Set("Is Trigger", true);
				var anchor = b.Node("Geometry/Anchor").From(zone, "Geometry", "Geometry").Set("Name", "Seat_Point").Set("Translation", new Vector3(0, 1, 0)).Set("Rotation", new Vector3(0, 90, 0));
				var moved = b.Node("Geometry/Transform").From(anchor, "Geometry", "Geometry").Set("Translation", new Vector3(5, 0, 0));
				var window = b.Node("Geometry/Named Object").From(b.Node("Mesh/Cube").Set("Size", Vector3.one * 0.5f), "Mesh", "Geometry").Set("Name", "Front Window");
				b.Output(b.Node("Geometry/Join Geometry").From(moved, "Geometry", "Geometry 1").From(window, "Geometry", "Geometry 2"));
				var result = b.Graph.Evaluate();
				Assert.AreEqual(0, result.Errors.Count, string.Join("; ", result.Errors));
				var output = GeometryOutput.From(result);
				Assert.AreEqual(1, output.Objects.Count);
				Assert.AreEqual("Front Window", output.Objects[0].Name);
				output.Build(parent.transform, null);
				var trigger = parent.transform.Find("Zone_Test").GetComponent<BoxCollider>();
				Assert.IsTrue(trigger.isTrigger);
				var seat = parent.transform.Find("Seat_Point");
				Assert.AreEqual(new Vector3(5, 1, 0), seat.localPosition);
				Assert.AreEqual(90f, seat.localEulerAngles.y, 1e-3f);
				Assert.AreEqual(6, parent.transform.Find("Front Window").GetComponentInChildren<MeshFilter>().sharedMesh.triangles.Length / 6, "the small cube, on its own");
			}
			finally
			{
				Object.DestroyImmediate(parent);
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void AnchorsAndCollidersOnAMovingPartRideOnItsPiece()
		{
			var b = GraphBuilder.New("Moving door");
			try
			{
				b.Parameter("Open", ValueKind.Float, 0f, 0, 1, hasRange: true);
				b.Graph.Input("Open").live = true;
				var door = b.Node("Geometry/Box Collider").From(b.Node("Mesh/Cube"), "Mesh", "Geometry").Set("Name", "COL_Door");
				var handle = b.Node("Geometry/Anchor").From(door, "Geometry", "Geometry").Set("Name", "Handle").Set("Translation", new Vector3(0.4f, 0, 0));
				var slide = b.Node("Utility/Combine XYZ").FromInput("Open", "X");
				var slid = b.Node("Geometry/Transform").From(handle, "Geometry", "Geometry").From(slide, "Vector", "Translation");
				var frame = b.Node("Geometry/Anchor").From(b.Node("Mesh/Cube").Set("Size", Vector3.one * 3), "Mesh", "Geometry").Set("Name", "Frame");
				b.Output(b.Node("Geometry/Join Geometry").From(slid, "Geometry", "Geometry 1").From(frame, "Geometry", "Geometry 2"));
				var baked = GraphBaker.Bake(b.Graph, new Dictionary<string, object> { ["Open"] = 0.5f }, Matrix4x4.identity);
				Assert.IsTrue(baked.Ok, string.Join("; ", baked.Problems));
				Assert.AreEqual(1, baked.Pieces.Count);
				var piece = baked.Pieces[0].Geometry;
				Assert.AreEqual("COL_Door", piece.Colliders.Single().Name, "the door's collider moves with the door");
				Assert.AreEqual(0.4f, piece.Anchors.Single(a => a.Name == "Handle").Matrix.GetColumn(3).x, 1e-5f, "in the piece's own space");
				Assert.AreEqual(0, baked.Static.Colliders.Count);
				Assert.AreEqual("Frame", baked.Static.Anchors.Single().Name, "the frame's anchor stays with the frozen part");
				Assert.AreEqual(1f, baked.Plan.Run(new Dictionary<string, object> { ["Open"] = 1f })[baked.Pieces[0].Id].GetColumn(3).x, 1e-5f);
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void ARendererCanBakeALiveInputAsAConstant()
		{
			var graph = BakeShip();
			var go = new GameObject("Ship with a shut iris");
			try
			{
				// The iris never opens on this ship: baking Iris Open merges the blades with the rest
				var renderer = go.AddComponent<GeometryGraphRenderer>();
				renderer.graph = graph;
				renderer.constants.Add("Iris Open");
				renderer.SyncParameters();
				renderer.Rebuild();
				Assert.IsTrue(renderer.Baked.Ok, renderer.Status);
				CollectionAssert.AreEqual(new[] { "Ladder Down" }, renderer.Baked.LiveInputs);
				Assert.AreEqual(5, renderer.Baked.Pieces.Count, "only the ladder's sections move");
			}
			finally
			{
				Object.DestroyImmediate(go);
				FreeShip(graph);
			}
		}

		[Test]
		public void BakingSavesIntoThePrefabWithMeshesThatKeepTheirIdsWhenReBaked()
		{
			const string folder = "Assets/GeometryNodes/BakeTest";
			const string prefabPath = folder + "/Door.prefab";
			GameObject instance = null;
			try
			{
				if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) UnityEditor.AssetDatabase.CreateFolder("Assets/GeometryNodes", "BakeTest");
				// A frame (with a cylinder collider, so a collider mesh is saved too) and a door a Live input slides
				var graph = ScriptableObject.CreateInstance<GeometryGraph>();
				UnityEditor.AssetDatabase.CreateAsset(graph, folder + "/Door Graph.asset");
				var b = new GraphBuilder(graph);
				b.Parameter("Open", ValueKind.Float, 0f, 0, 1, hasRange: true).Parameter("Size", ValueKind.Float, 1f);
				graph.Input("Open").live = true;
				var size = b.Node("Utility/Combine XYZ").FromInput("Size", "X").FromInput("Size", "Y").FromInput("Size", "Z");
				var frame = b.Node("Geometry/Cylinder Collider").From(b.Node("Mesh/Cube").From(size, "Vector", "Size"), "Mesh", "Geometry").Set("Name", "COL_Frame");
				var slide = b.Node("Utility/Combine XYZ").FromInput("Open", "X");
				var door = b.Node("Geometry/Transform").From(b.Node("Mesh/Cube"), "Mesh", "Geometry").From(slide, "Vector", "Translation");
				b.Output(b.Node("Geometry/Join Geometry").From(frame, "Geometry", "Geometry 1").From(door, "Geometry", "Geometry 2"));
				UnityEditor.EditorUtility.SetDirty(graph);
				UnityEditor.AssetDatabase.SaveAssets();
				var go = new GameObject("Door");
				var made = go.AddComponent<GeometryGraphRenderer>();
				made.graph = graph;
				made.SyncParameters();
				UnityEditor.PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
				Object.DestroyImmediate(go);

				Assert.AreEqual(1, GeometryBaking.BakePrefab(prefabPath));
				var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
				var renderer = prefab.GetComponent<GeometryGraphRenderer>();
				Assert.IsNotNull(renderer.savedBake, "the bake is in the prefab");
				Assert.AreEqual(1, renderer.savedPieces.Count);
				var meshes = renderer.savedBake.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh)
					.Concat(renderer.savedBake.GetComponentsInChildren<MeshCollider>(true).Select(c => c.sharedMesh)).ToList();
				Assert.That(meshes.Count, Is.GreaterThanOrEqualTo(3), "the frame, the door and the frame's collider mesh");
				foreach (var m in meshes) StringAssert.StartsWith(folder + "/Door.Baked/", UnityEditor.AssetDatabase.GetAssetPath(m));
				Assert.AreEqual(0, renderer.savedBake.GetComponentsInChildren<GeneratedColliderMesh>(true).Length, "saved meshes belong to their assets");
				// Every material an asset (the default made in memory came out magenta in the saved prefab)
				foreach (var r in renderer.savedBake.GetComponentsInChildren<Renderer>(true))
				foreach (var m in r.sharedMaterials)
					Assert.IsTrue(m != null && UnityEditor.EditorUtility.IsPersistent(m), $"{r.name}: a material that isn't an asset");
				var ids = meshes.Select(m => UnityEditor.AssetDatabase.GetAssetPath(m)).ToDictionary(p => p, UnityEditor.AssetDatabase.AssetPathToGUID);

				// A fresh clone has no bake folder: re-baking makes the same files with the same ids
				UnityEditor.AssetDatabase.DeleteAsset(folder + "/Door.Baked");
				GeometryBaking.BakePrefab(prefabPath);
				foreach (var kv in ids) Assert.AreEqual(kv.Value, UnityEditor.AssetDatabase.AssetPathToGUID(kv.Key), kv.Key);

				// An instance shows the saved bake without evaluating, and a Live input slides its door
				instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
				var live = instance.GetComponent<GeometryGraphRenderer>();
				Assert.IsTrue(live.SavedIsCurrent(), live.Status);
				Assert.IsNull(instance.transform.Find("GN Door Graph"), "nothing evaluated");
				live.SetLive("Open", 1f);
				Assert.AreEqual(1f, live.savedPieces[0].transform.localPosition.x, 1e-4f);
				// Changing a baked input makes it stale: the live result shows until it's baked again
				live.SetParameter("Size", 2f);
				Assert.IsTrue(GeometryBaking.NeedsBake(live));
				live.Refresh();
				Assert.IsNotNull(instance.transform.Find("GN Door Graph"), "the live result");
				Assert.IsTrue(live.savedBake.GetComponentsInChildren<Renderer>().All(r => r.forceRenderingOff), "the stale bake hidden");
			}
			finally
			{
				if (instance) Object.DestroyImmediate(instance);
				UnityEditor.AssetDatabase.DeleteAsset(folder);
				GeometryBaking.Forget(prefabPath);
			}
		}
	}
}
