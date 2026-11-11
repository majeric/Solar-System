namespace HumbleAbode
{
	/// Switches for Humble Abode's old systems, superseded by the world builder (World.WorldStreamer and the plan). Off
	/// rather than deleted: Majeric will remove the old code later.
	public static class OldSystems
	{
		/// The old procedural settlements and their landing pads (SettlementStreamer): off, every place comes from the plan
		public static bool Settlements = false;

		/// The old planned ruins (RuinStreamer); the ruin graphs themselves stay
		public static bool Ruins = false;
	}
}
