namespace HumbleAbode
{
	/// Switches for Humble Abode's old systems, superseded by the world builder (World.WorldStreamer and the plan). Off
	/// rather than deleted: Majeric will remove the old code later. The countryside builder reads and sets WildScatter.
	public static class OldSystems
	{
		/// The old procedural settlements and their landing pads (SettlementStreamer): off, every place comes from the plan
		public static bool Settlements = false;

		/// The old planned ruins (RuinStreamer); the ruin graphs themselves stay
		public static bool Ruins = false;

		/// The old wild scatter of trees and rocks (WildScatter). Still on until the new countryside covers the ground;
		/// it already keeps clear of every plan settlement (WorldStreamer.Claim). Set false once the countryside is built.
		public static bool WildScatter = true;
	}
}
