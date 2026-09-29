/// What a sound is, for its volume: each channel has its own level in Settings (see GameSettings.ChannelVolume), and
/// the master volume (AudioListener.volume) scales them all. Ship, Suit and Animals are finer groups under Effects:
/// they follow the Effects slider, and are kept apart so they can have their own sliders or mixer groups later.
/// The values index the saved levels, so they must stay 0, 1, 2... with no gaps.
public enum SoundChannel
{
	/// The score. Not part of the world, so vacuum doesn't touch it
	Music,
	/// Sounds of the world: machines, doors, impacts
	Effects,
	/// The world's steady background: wind, water, the cabin's hum
	Ambience,
	/// The frontend's and the HUD's clicks
	Ui,
	/// The ship computer's voice and radio
	Voice,
	/// The ship's engines and thrusters (under Effects)
	Ship,
	/// The suit: breathing, the jetpack, footsteps as the suit hears them (under Effects)
	Suit,
	/// The cats (under Effects)
	Animals
}
