using UnityEngine;

/// The game's clock (seconds): Unity's physics clock plus the time the warp has passed on rails (TimeWarp), which
/// Unity's clock never sees. Read it wherever game time is meant (the plan's burns, the autopilot, the predictor), so
/// they agree with the orbits however the time went by. Unity's own Time.fixedTimeAsDouble only counts real steps.
public static class GameClock
{
	/// Seconds passed on rails so far, in this play session
	public static double Skipped { get; private set; }

	/// The game's time: the physics clock plus what the warp skipped
	public static double Now => Time.fixedTimeAsDouble + Skipped;

	/// The warp passed this much time on rails
	internal static void Skip(double seconds) => Skipped += seconds;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset() => Skipped = 0;
}
