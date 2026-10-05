using System.Collections.Generic;
using UnityEngine;

/// The player's settings, kept in PlayerPrefs: the volumes (master, and each sound channel's), graphics quality, and the mouse (stored under InputSettings's
/// own keys, so the old settings menu's saved values carry over). Screen mode and resolution are remembered by Unity
/// itself in a build, so they are only changed here, not stored.
public static class GameSettings
{
	private const string VolumeKey = "Settings.MasterVolume";
	/// Each channel's level is kept under this and the channel's name ("Settings.Volume.Music")
	private const string ChannelVolumeKey = "Settings.Volume.";
	private const string QualityKey = "Settings.QualityLevel";
	private const string MicrophoneKey = "Settings.Microphone";
	// InputSettings.SaveSettings writes these; its LoadSettings reads them without keeping the result, so they are
	// applied here at startup instead
	private const string SensitivityKey = "mouseSensitivity";
	private const string SmoothingKey = "mouseSmoothing";

	public const float MinSensitivity = 10;
	public const float MaxSensitivity = 400;

	/// Applies the saved settings at startup (after the controllers' Awake, which calls InputSettings.Begin)
	public static void ApplySaved(IReadOnlyList<InputSettings> inputs)
	{
		ApplySavedVolume();

		if (PlayerPrefs.HasKey(QualityKey))
		{
			var level = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1);
			if (level != QualitySettings.GetQualityLevel())
			{
				QualitySettings.SetQualityLevel(level, true);
			}
		}

		foreach (var input in inputs)
		{
			if (PlayerPrefs.HasKey(SensitivityKey))
			{
				input.mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey), MinSensitivity, MaxSensitivity);
			}

			if (PlayerPrefs.HasKey(SmoothingKey))
			{
				input.mouseSmoothing = Mathf.Clamp01(PlayerPrefs.GetFloat(SmoothingKey));
			}
		}
	}

	/// The master volume, on the listener, so it scales every sound. Applied by GameAudio as soon as the game starts
	/// (the menus had none before, the game scene only once loaded)
	public static void ApplySavedVolume()
	{
		AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1));
	}

	public static float Volume
	{
		get => AudioListener.volume;
		set
		{
			AudioListener.volume = Mathf.Clamp01(value);
			PlayerPrefs.SetFloat(VolumeKey, AudioListener.volume);
		}
	}

	// Each channel's level, 0..1, read once from PlayerPrefs and kept here: GameAudio asks for them every frame
	private static float[] _channelVolumes;

	public static float ChannelVolume(SoundChannel channel)
	{
		LoadChannelVolumes();
		var i = (int)channel;
		return i >= 0 && i < _channelVolumes.Length ? _channelVolumes[i] : 1;
	}

	/// Sets a channel's level; it's heard at once (GameAudio reads it each frame) and saved with the other settings
	public static void SetChannelVolume(SoundChannel channel, float value)
	{
		LoadChannelVolumes();
		var i = (int)channel;
		if (i < 0 || i >= _channelVolumes.Length)
		{
			return;
		}
		_channelVolumes[i] = Mathf.Clamp01(value);
		PlayerPrefs.SetFloat(ChannelVolumeKey + channel, _channelVolumes[i]);
	}

	private static void LoadChannelVolumes()
	{
		if (_channelVolumes != null)
		{
			return;
		}
		var channels = (SoundChannel[])System.Enum.GetValues(typeof(SoundChannel));
		_channelVolumes = new float[channels.Length];
		foreach (var channel in channels)
		{
			var i = (int)channel;
			if (i < 0 || i >= _channelVolumes.Length)
			{
				continue;
			}
			_channelVolumes[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(ChannelVolumeKey + channel, DefaultChannelVolume(channel)));
		}
	}

	/// The music starts a little under the effects, so it sits behind the world rather than over it
	private static float DefaultChannelVolume(SoundChannel channel)
	{
		return channel == SoundChannel.Music ? 0.7f : 1;
	}

	public static float MouseSensitivity(IReadOnlyList<InputSettings> inputs)
	{
		return inputs.Count > 0 ? inputs[0].mouseSensitivity : 100;
	}

	public static void SetMouseSensitivity(IReadOnlyList<InputSettings> inputs, float value)
	{
		foreach (var input in inputs)
		{
			input.mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
		}
	}

	public static float MouseSmoothing(IReadOnlyList<InputSettings> inputs)
	{
		return inputs.Count > 0 ? inputs[0].mouseSmoothing : 0.2f;
	}

	public static void SetMouseSmoothing(IReadOnlyList<InputSettings> inputs, float value)
	{
		foreach (var input in inputs)
		{
			input.mouseSmoothing = Mathf.Clamp01(value);
		}
	}

	/// The microphone voice chat records from, by its device name; empty for the system's default. (There is no
	/// speaker setting: Unity plays through the system's default output device and can't pick another)
	public static string MicrophoneDevice
	{
		get => PlayerPrefs.GetString(MicrophoneKey, "");
		set => PlayerPrefs.SetString(MicrophoneKey, value ?? "");
	}

	public static bool Fullscreen
	{
		get => Screen.fullScreenMode != FullScreenMode.Windowed;
		set => Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
	}

	public static int Quality
	{
		get => QualitySettings.GetQualityLevel();
		set
		{
			var level = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1);
			QualitySettings.SetQualityLevel(level, true);
			PlayerPrefs.SetInt(QualityKey, level);
		}
	}

	/// The screen sizes on offer (each once, smallest first), always including the current one
	public static List<Vector2Int> Resolutions(out int current)
	{
		var list = new List<Vector2Int>();
		foreach (var r in Screen.resolutions)
		{
			var size = new Vector2Int(r.width, r.height);
			if (!list.Contains(size))
			{
				list.Add(size);
			}
		}

		var now = new Vector2Int(Screen.width, Screen.height);
		if (!list.Contains(now))
		{
			list.Add(now);
		}

		list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
		current = list.IndexOf(now);
		return list;
	}

	public static void SetResolution(Vector2Int size)
	{
		Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
	}

	/// Writes everything to disk (InputSettings keeps the mouse settings under its own keys)
	public static void Save(IReadOnlyList<InputSettings> inputs)
	{
		if (inputs.Count > 0)
		{
			inputs[0].SaveSettings();
		}

		PlayerPrefs.Save();
	}
}
