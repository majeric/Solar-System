using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// The Structures object in the Fair Weather prefab, pointing at the networks and the height grid (set up once),
	/// and rebuilt wherever it is loaded
	public static class StructuresSetup
	{
		private const string MaterialPath = GenStore.ConfigRoot + "/Structure.mat";
		private const int Layer = 10;   // the ring's layer: walkable, and the ship's ground

		public static Material Material()
		{
			var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
			if (material)
			{
				return material;
			}
			material = new Material(Shader.Find("FairWeather/Structure"));
			AssetDatabase.CreateAsset(material, MaterialPath);
			return material;
		}

		public static void Ensure()
		{
			var networks = AssetDatabase.LoadAssetAtPath<TextAsset>(NetworkNode.JsonPath);
			var height = AssetDatabase.LoadAssetAtPath<TextAsset>(GenStore.Root + "/height.bytes");
			var material = Material();
			var root = PrefabUtility.LoadPrefabContents(TerrainSurfaceNode.PrefabPath);
			try
			{
				var holder = root.transform.Find("Structures");
				if (!holder)
				{
					holder = new GameObject("Structures") { layer = Layer }.transform;
					holder.SetParent(root.transform, false);
				}

				var trains = root.transform.Find("Monorail Trains");
				if (!trains)
				{
					trains = new GameObject("Monorail Trains").transform;
					trains.SetParent(root.transform, false);
				}

				var train = trains.GetComponent<MonorailTrain>() ?? trains.gameObject.AddComponent<MonorailTrain>();
				var trainChanged = train.networks != networks || train.material != material;
				train.networks = networks;
				train.material = material;

				var structures = holder.GetComponent<FairWeatherStructures>() ?? holder.gameObject.AddComponent<FairWeatherStructures>();
				if (trainChanged || structures.networks != networks || structures.heightGrid != height || structures.material != material)
				{
					structures.networks = networks;
					structures.heightGrid = height;
					structures.material = material;
					PrefabUtility.SaveAsPrefabAsset(root, TerrainSurfaceNode.PrefabPath);
				}
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}

			foreach (var structures in Object.FindObjectsByType<FairWeatherStructures>(FindObjectsSortMode.None))
			{
				structures.Build();
			}
		}
	}
}
