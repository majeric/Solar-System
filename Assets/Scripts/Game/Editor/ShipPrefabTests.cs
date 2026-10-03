using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using GeometryNodes;

/// The game's ship prefab (GeometryShipBuilder's): in the game's editor assembly, since it uses the game's door
/// and ladder (the Geometry Nodes assembly can't see the game)
public class ShipPrefabTests
{
		/// The player's ship as the game has it (Space Ship (Geometry), its graph baked with the blades and ladder
		/// sections as moving pieces): the door and ladder drive the graph, and posing the bake opens the iris (shut
		/// it covers the doorway, open it clears more than a metre) and lowers the ladder, as play mode does. Play mode
		/// always shows the saved bake, so the test does too, stale or not.
		[Test]
		public void ShipPrefabIrisOpensAndLadderComesDown()
		{
			if (!System.IO.File.Exists(GeometryShipBuilder.PrefabPath)) Assert.Inconclusive("Tools/Ship/Build Geometry Nodes ship prefab hasn't run");
			var root = PrefabUtility.LoadPrefabContents(GeometryShipBuilder.PrefabPath);
			try
			{
				var r = root.GetComponentInChildren<GeometryGraphRenderer>(true);
				var door = root.GetComponentInChildren<IrisDoor>(true);
				var ladder = root.GetComponentInChildren<Ladder>(true);
				Assert.IsNotNull(door, "the iris door");
				Assert.AreSame(r, door.graph, "the door drives the graph");
				Assert.AreSame(r, ladder.graph, "the ladder drives the graph");
				Assert.IsNotNull(door.blocker, "a blocker makes the shut door solid");
				CollectionAssert.IsSubsetOf(new[] { "Iris Open", "Ladder Down" }, r.savedLive, "baked with the door and ladder live");
				r.keepBakeWhenStale = true;

				var centre = door.transform.position;
				var axis = door.transform.forward;
				float Nearest()
				{
					var nearest = float.MaxValue;
					foreach (var piece in r.savedPieces)
					foreach (var mf in piece.transform.GetComponentsInChildren<MeshFilter>(true))
					foreach (var v in mf.sharedMesh.vertices)
					{
						var w = mf.transform.TransformPoint(v);
						if (Mathf.Abs(Vector3.Dot(w - centre, axis)) < 0.5f) nearest = Mathf.Min(nearest, Vector3.ProjectOnPlane(w - centre, axis).magnitude);
					}

					return nearest;
				}

				float Lowest()
				{
					var low = float.MaxValue;
					foreach (var piece in r.savedPieces)
					foreach (var mf in piece.transform.GetComponentsInChildren<MeshFilter>(true))
						low = Mathf.Min(low, root.transform.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.min)).y);
					return low;
				}

				r.SetLive("Ladder Down", 0f);
				r.SetLive("Iris Open", 0f);
				Assert.Less(Nearest(), 0.3f, "shut, the blades meet in the middle");
				var stowed = Lowest();
				r.SetLive("Iris Open", 1f);
				Assert.Greater(Nearest(), 1f, "open, the blades clear a metre round the middle");
				r.SetLive("Ladder Down", 1f);
				Assert.Less(Lowest(), stowed - 2f, "the ladder comes down");
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}
		}
}
