using System.IO;
using UnityEditor;
using UnityEngine;

namespace World
{
	/// Heliopause > World: bakes the ground field from the planet and plans Humble Abode from it. The planning
	/// itself is pure C# and also runs outside Unity: dotnet run --project tools/world-plan
	public static class WorldPlanMenu
	{
		[MenuItem("Heliopause/World/Bake ground field")]
		private static void BakeGroundMenu()
		{
			Debug.Log(BakeGround());
		}

		[MenuItem("Heliopause/World/Plan Humble Abode")]
		private static void PlanMenu()
		{
			Debug.Log(Plan());
		}

		/// Eval entry point: bakes the ground field (the planet's heights, climate and provinces)
		public static string BakeGround()
		{
			string log = GroundFieldBaker.Bake();
			AssetDatabase.ImportAsset(GroundFieldBaker.Output);
			return log;
		}

		/// Eval entry point: plans Humble Abode from the ground field (baked first if there is none)
		public static string Plan()
		{
			string log = "";
			if (!File.Exists(GroundFieldBaker.Output))
			{
				log = BakeGround() + "\n";
			}

			log += WorldBuilder.PlanFiles(GroundFieldBaker.Output, WorldBuilder.PlanFile, WorldBuilder.RasterFile,
				WorldBuilder.HumbleAbodeSeed);
			AssetDatabase.ImportAsset(WorldBuilder.PlanFile);
			AssetDatabase.ImportAsset(WorldBuilder.RasterFile);
			return log;
		}
	}
}
