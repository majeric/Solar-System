using System;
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
			public int firstPlants = 9;
			public float seedRadius = 10;
			public float seedStrength = 0.15f;
			public float seedDecay = 0.4f;
			public float cover = 0.1f;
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

		[Serializable]
		private class Settings
		{
			public EnergyPlanting energyGardens = new EnergyPlanting();
		}

		/// How often the file's date is looked at (s)
		private const float Every = 1;

		/// The planting as it stands: replaced whole, so a worker planning a cell reads one set of values
		public static EnergyPlanting Planting { get; private set; } = new EnergyPlanting();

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
			if (JsonUtility.ToJson(settings.energyGardens) != JsonUtility.ToJson(Planting))
			{
				Planting = settings.energyGardens;
				int cells = LayoutWoods.ReplanEnergyGardens();
				Debug.Log($"Live tuning: Energy garden planting changed, {cells} cells being planned again");
			}
			return true;
		}

		private void OnDestroy()
		{
			Planting = new EnergyPlanting();
		}
	}
}
