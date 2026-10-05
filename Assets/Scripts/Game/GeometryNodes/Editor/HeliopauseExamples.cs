using System;
using GeometryNodes;
using GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// Heliopause's examples (towns, buildings, the landscape's forest, the ship), added to the package's examples scene
	/// (GeometryNodesExamples) when the editor loads, each with its plot's ground and its renderer's needs
	public static partial class HeliopauseExamples
	{
		[InitializeOnLoadMethod]
		private static void Register()
		{
			GeometryNodesExamples.Add("Terraced Tower", HeliopauseExampleGraphs.TerracedTower);
			GeometryNodesExamples.Add("Buildings on a Slope", HeliopauseExampleGraphs.BuildingsOnASlope,
				(x, z) => 0.15f * x + 3f * (Mathf.PerlinNoise(x * 0.08f + 13.1f, z * 0.08f + 7.3f) - 0.5f));
			GeometryNodesExamples.Add("Ways", HeliopauseExampleGraphs.Ways,
				(x, z) => 1.5f * (Mathf.PerlinNoise(x * 0.06f + 3.7f, z * 0.06f + 1.9f) - 0.5f));
			GeometryNodesExamples.Add("Along a Way", HeliopauseExampleGraphs.AlongAWay);
			GeometryNodesExamples.Add("Roof Gardens and Crowns", HeliopauseExampleGraphs.RoofGardensAndCrowns);
			GeometryNodesExamples.Add("Doors", HeliopauseExampleGraphs.Doors);
			GeometryNodesExamples.Add("Grammar Forms", HeliopauseExampleGraphs.GrammarForms);
			GeometryNodesExamples.Add("Stairs", HeliopauseExampleGraphs.Stairs);
			GeometryNodesExamples.Add("Plots Along a Way", HeliopauseExampleGraphs.PlotsAlongAWay, (_, z) => z < -8 ? (-8 - z) * 0.8f : 0);
			GeometryNodesExamples.Add("Abandoned Lane", HeliopauseExampleGraphs.AbandonedLane);
			GeometryNodesExamples.Add("Ruins", HeliopauseExampleGraphs.Ruins);
			GeometryNodesExamples.Add("Hill Town", HeliopauseExampleGraphs.HillTown, HillTownGround);
			// The forest's trees drawn by GPU instancing: one tree mesh, a transform per tree
			GeometryNodesExamples.Add("Kerr Forest", HeliopauseExampleGraphs.KerrForest, null, (r, _) =>
			{
				r.realiseInstances = false;
				r.gpuInstancing = true;
			});
			GeometryNodesExamples.Add("Ship", ShipGraph.Build, null, (r, plot) =>
			{
				// Slot 0 the default vertex-colour material; the window's glass in its own slots, as in the model
				r.materials = new System.Collections.Generic.List<Material> { null,
					AssetDatabase.LoadAssetAtPath<Material>(ShipGraph.WindowMaterialPath),
					AssetDatabase.LoadAssetAtPath<Material>(ShipGraph.WindowInsideMaterialPath) };
				ShipReference(plot);
			});
			GeometryNodesExamples.Add("Abandoned Town", HeliopauseExampleGraphs.AbandonedTown);
			GeometryNodesExamples.Add("Land Use", HeliopauseExampleGraphs.LandUse);
			foreach ((string name, Action<GraphBuilder> build) in Buildings)
			{
				GeometryNodesExamples.Add(name, build);
			}
		}

		/// A slope rising 1 in 10 to the east, rolling noise, and a steep knoll in the north-west corner
		private static float HillTownGround(float x, float z)
		{
			float knoll = (x + 14) * (x + 14) + (z - 14) * (z - 14);
			return 0.1f * x + 3.6f * (Mathf.PerlinNoise(x * 0.07f + 5.1f, z * 0.07f + 2.3f) - 0.5f) + 4f * Mathf.Exp(-knoll / 45f);
		}

		/// The real ship's model (Ship.fbx, built by build_ship.py) beside the graph-built ship, to compare them; only
		/// its visible parts (its COL_ collider meshes hidden, as the ship prefab does), no scripts or colliders
		private static void ShipReference(Transform plot)
		{
			GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Graphics/Models/Ship/Ship.fbx");
			if (model == null)
			{
				return;
			}
			GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(model);
			copy.name = "Reference - real ship (Ship.fbx)";
			copy.transform.SetParent(plot, false);
			copy.transform.localPosition = new Vector3(16, 0, 0);
			copy.transform.localRotation = model.transform.localRotation;
			foreach (Transform t in copy.GetComponentsInChildren<Transform>(true))
			{
				if (!t.name.StartsWith("COL_"))
				{
					continue;
				}
				MeshRenderer mesh = t.GetComponent<MeshRenderer>();
				if (mesh)
				{
					mesh.enabled = false;
				}
			}
		}
	}
}
