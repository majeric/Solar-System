using UnityEngine;

/// The game's own sounds, one call each, for the one-line hooks in the game's code (the HUD, the grappling hook, the
/// autopilot...), so the choice of clip, channel and loudness lives here rather than scattered through it. The sounds
/// Majeric picked are in Resources/Sounds/ (Ship/, Suit/, UI/); the ship's and the suit's continuous sounds are in
/// ShipSounds and PlayerSounds.
public static class GameSounds
{
	public const string ShipFolder = "Sounds/Ship/";
	public const string SuitFolder = "Sounds/Suit/";
	public const string UiFolder = "Sounds/UI/";

	/// A notice's radio blip is left out when a sound of its own has just said the same thing (charted, rescued, error)
	private const float CueCovers = 0.4f;
	private static float _lastCue = -100;

	// =================================================================== the HUD
	/// The telescope raised or lowered: a small motor in the cockpit, carried by the hull
	public static void Telescope()
	{
		var ship = GameAudio.WorldShip;
		var clip = GameAudio.Clip(ShipFolder + "telescope_zoom");
		if (ship && ship.camViewPoint)
		{
			GameAudio.PlayAt(clip, ship.camViewPoint, SoundChannel.Ship, 0.5f, ship.Rigidbody, 10);
		}
		else
		{
			GameAudio.Play2D(clip, SoundChannel.Ship, 0.5f);
		}
	}

	/// A body charted with the telescope
	public static void BodyCharted()
	{
		Cue(UiFolder + "body_charted", 0.8f);
	}

	/// A cat rescued (the cat's own mewpurr plays too, in the world: see CatVoice.Rescued)
	public static void CatRescued()
	{
		Cue(UiFolder + "cat_rescued", 0.8f);
	}

	/// Something asked for can't be done (the autopilot without a target)
	public static void Error()
	{
		Cue(UiFolder + "error", 0.8f);
	}

	/// A message on the HUD (the region's story, entering an atmosphere, the autopilot's reports): a radio blip
	public static void Notice()
	{
		if (Time.unscaledTime - _lastCue < CueCovers || Loading)
		{
			return;
		}
		GameAudio.PlayUI(GameAudio.Clip(UiFolder + "radio_blip"), 0.6f);
	}

	/// Behind the loading screen the world runs for a moment to settle; its messages then aren't for the player
	private static bool Loading => Frontend.Instance && Frontend.Instance.CurrentPage == Frontend.Page.Loading;

	private static void Cue(string path, float volume)
	{
		if (Loading)
		{
			return;
		}
		_lastCue = Time.unscaledTime;
		GameAudio.PlayUI(GameAudio.Clip(path), volume);
	}

	// =================================================================== the suit
	/// The grappling hook fired: the launcher on the suit
	public static void GrappleFired(PlayerController player)
	{
		if (!player)
		{
			return;
		}
		GameAudio.PlayAt(GameAudio.Clip(SuitFolder + "grapple"), player.transform, SoundChannel.Suit, 0.8f, player.Rigidbody, 40,
			Random.Range(0.95f, 1.05f));
	}

	/// The hook caught: its thunk comes back along the line to the suit, lower
	public static void GrappleAttached(PlayerController player)
	{
		if (!player)
		{
			return;
		}
		GameAudio.PlayAt(GameAudio.Clip(SuitFolder + "grapple"), player.transform, SoundChannel.Suit, 0.5f, player.Rigidbody, 40, 0.7f);
	}
}
