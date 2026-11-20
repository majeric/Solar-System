using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What the game rereads as it plays, so a cell can be corrected with Majeric standing in it (Majeric, 2026-11-02: "there
	/// should be no reason why I would even need to leave the runtime for you to correct it"). The file lies outside Assets, so
	/// saving it imports and compiles nothing. Without the file, and outside play, everything is the compiled defaults, so a
	/// bake or a checksum never sees a tuned value. In the editor only; what's kept goes into the defaults here
	public class LiveTuning : MonoBehaviour
	{
		/// The seeding of an Energy garden's planting (WoodRecipes), and how the two shrubs share it
		[Serializable]
		public class EnergyPlanting
		{
			public int firstPlants = 30;
			public float seedRadius = 10;
			public float seedStrength = 0.1f;
			public float seedDecay = 0.5f;
			public float cover = 0.2f;
			public float hawthorn = 1;
			public float heather = 1;

			/// Keeps a mistyped value from stopping the seeding
			public void Keep()
			{
				firstPlants = Mathf.Max(1, firstPlants);
				seedRadius = Mathf.Max(1, seedRadius);
				seedStrength = Mathf.Clamp01(seedStrength);
				seedDecay = Mathf.Clamp01(seedDecay);
				cover = Mathf.Clamp01(cover);
				hawthorn = Mathf.Max(0, hawthorn);
				heather = Mathf.Max(0, heather);
				if (hawthorn + heather <= 0)
				{
					hawthorn = 1;
				}
			}
		}

		/// A solar garden's panels (EnergyPlanter.Panels): how many, how far apart the spots tried are (m), the room planting
		/// leaves past each head (m), and the chances of a bench and then of a second
		[Serializable]
		public class SolarPanels
		{
			public int fewest = 3;
			public int most = 6;
			public float spacing = 18;
			public float plantingRoom = 1;
			public float benchChance = 0.7f;
			public float secondBench = 0.35f;

			/// Keeps a mistyped value from stopping the planning
			public void Keep()
			{
				fewest = Mathf.Max(1, fewest);
				most = Mathf.Max(fewest, most);
				spacing = Mathf.Max(8, spacing);
				plantingRoom = Mathf.Max(0, plantingRoom);
				benchChance = Mathf.Clamp01(benchChance);
				secondBench = Mathf.Clamp01(secondBench);
			}
		}

		/// Woods that run across cells (WoodSeeding): the seeding, how many first trees a hectare of wood starts with, and how far
		/// into an accepting cell a wood may come, at the least and the most (m). rounds times seedRadius is how far seed can
		/// travel, so raising either makes each cell read more of its neighbours
		[Serializable]
		public class SeededWoods
		{
			public float firstPerHectare = 14;
			public int rounds = 8;
			public float seedRadius = 12;
			public float seedStrength = 0.5f;
			public float seedDecay = 0.2f;
			public float bandLeast = 40;
			public float bandMost = 110;
			public int thinningPasses = 3;

			/// How much of a recipe's spacing is kept, and how tall a tree deep in the wood stands for its species: so crowns meet
			public float closeness = 0.8f;
			public float deepHeight = 1.25f;

			/// How much of the wave that shapes a wood is left open, as glades and bays (0 to 1)
			public float glades = 0.4f;

			/// Keeps a mistyped value from stopping the planning
			public void Keep()
			{
				firstPerHectare = Mathf.Max(0, firstPerHectare);
				rounds = Mathf.Clamp(rounds, 1, 16);
				seedRadius = Mathf.Clamp(seedRadius, 4, 24);
				seedStrength = Mathf.Clamp01(seedStrength);
				seedDecay = Mathf.Clamp01(seedDecay);
				bandLeast = Mathf.Max(0, bandLeast);
				bandMost = Mathf.Max(bandLeast, bandMost);
				thinningPasses = Mathf.Clamp(thinningPasses, 1, 5);
				closeness = Mathf.Clamp(closeness, 0.5f, 1.5f);
				deepHeight = Mathf.Clamp(deepHeight, 0.6f, 2);
				glades = Mathf.Clamp01(glades);
			}
		}

		[Serializable]
		private class Settings
		{
			public EnergyPlanting energyGardens = new EnergyPlanting();
			public SolarPanels solarPanels = new SolarPanels();
			public SeededWoods seededWoods = new SeededWoods();
		}

		/// How often the file's date is looked at (s)
		private const float Every = 1;

		/// The planting as it stands: replaced whole, so a worker planning a cell reads one set of values
		public static EnergyPlanting Planting { get; private set; } = new EnergyPlanting();

		/// A solar garden's panels as they stand, replaced whole in the same way
		public static SolarPanels Panels { get; private set; } = new SolarPanels();

		/// Woods across cells as they stand, replaced whole in the same way
		public static SeededWoods Woods { get; private set; } = new SeededWoods();

		/// The settings file, beside Assets
		public static string SettingsPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "LiveTuning", "settings.json");

		/// The file as it would stand with nothing changed, to start from
		public static string Defaults => JsonUtility.ToJson(new Settings(), true);

		private float nextLook;
		private DateTime seen = DateTime.MinValue;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (Application.isEditor)
			{
				GameObject made = new GameObject("Live Tuning");
				DontDestroyOnLoad(made);
				made.AddComponent<LiveTuning>();
			}
		}

		/// Plans a cell of Humble Abode over again, for an agent's eval or a menu
		public static void Rebuild(int cell)
		{
			LayoutWoods.Replan("Humble Abode", cell);
			LayoutEdges.Rebuild("Humble Abode", cell);
			// The loader's round follows, so the cell goes back in at its place (docs/cell-loading-plan.md, the seams)
			CellLoader.Rebuild("Humble Abode", cell);
		}

		/// Plans every built Energy garden over again, its panels and its planting; how many
		public static int RebuildEnergyGardens()
		{
			List<int> cells = LayoutWoods.ReplanEnergyGardens();
			foreach (int cell in cells)
			{
				LayoutEdges.Rebuild("Humble Abode", cell);
				CellLoader.Rebuild("Humble Abode", cell);
			}
			return cells.Count;
		}

		private void Update()
		{
			if (Time.unscaledTime < nextLook)
			{
				return;
			}
			nextLook = Time.unscaledTime + Every;
			string path = SettingsPath;
			DateTime stamp = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
			if (stamp != seen && Load(path))
			{
				seen = stamp;
			}
		}

		/// Takes the file's values and rebuilds what they change; false if it's still being written, to look again next time
		private static bool Load(string path)
		{
			string text;
			try
			{
				text = File.Exists(path) ? File.ReadAllText(path) : "{}";
			}
			catch (IOException)
			{
				return false;
			}
			Settings settings = new Settings();
			try
			{
				JsonUtility.FromJsonOverwrite(text, settings);
			}
			catch (ArgumentException e)
			{
				Debug.LogWarning($"Live tuning: {path} doesn't read, so it's left as it was: {e.Message}");
				return true;
			}
			settings.energyGardens.Keep();
			settings.solarPanels.Keep();
			settings.seededWoods.Keep();
			if (JsonUtility.ToJson(settings.seededWoods) != JsonUtility.ToJson(Woods))
			{
				Woods = settings.seededWoods;
				LayoutWoods.ReplanSeeded();
				Debug.Log("Live tuning: woods across cells changed, being planned again");
			}
			if (JsonUtility.ToJson(settings.energyGardens) != JsonUtility.ToJson(Planting) || JsonUtility.ToJson(settings.solarPanels) != JsonUtility.ToJson(Panels))
			{
				Planting = settings.energyGardens;
				Panels = settings.solarPanels;
				Debug.Log($"Live tuning: Energy gardens changed, {RebuildEnergyGardens()} cells being planned again");
			}
			return true;
		}

		private void OnDestroy()
		{
			Planting = new EnergyPlanting();
			Panels = new SolarPanels();
			Woods = new SeededWoods();
		}
	}
}
