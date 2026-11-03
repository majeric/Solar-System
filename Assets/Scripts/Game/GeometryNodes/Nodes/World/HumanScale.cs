using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The size of a person, for everything built to be walked into (Majeric, 2026-11-03: "Make sure that building proportions are
	/// aligned with the player's size"). Taken from the astronaut as the player prefab has them: 1.8 m in the suit on a 2 m capsule
	/// 0.3 m round, eyes 1.67 m up, and a step of 0.6 m the controller climbs. The rest are the usual human dimensions, so a door
	/// clears the capsule with room and a window has the eye in it
	public static class HumanScale
	{
		/// The astronaut: their height in the suit, the capsule they move as, where their eyes are and the most they step up
		public const float Astronaut = 1.8f, Capsule = 2.0f, Eye = 1.67f, StepUp = 0.6f;

		/// The lowest clear height anywhere one walks, eaves and passages included: the capsule and a little over
		public const float Headroom = 2.3f;

		/// A door's leaf, at the least: tall and wide enough for the capsule
		public const float Door = 2.2f, DoorWidth = 1.0f;

		/// Floor to floor, and a window's sill and head over its floor: the eye, 1.67 m up, always in the glass
		public const float Storey = 3.1f, Sill = 0.9f, WindowHead = 2.4f;

		/// A rail's top, and a stair's rise and going
		public const float Rail = 1.05f, Riser = 0.18f, Tread = 0.28f;

		/// How many steps climb a height at a comfortable rise
		public static int Steps(float rise) => Mathf.Max(1, Mathf.CeilToInt(rise / Riser));
	}
}
