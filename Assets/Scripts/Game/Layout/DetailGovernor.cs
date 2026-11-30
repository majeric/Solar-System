using UnityEngine;

namespace Layout
{
	/// How much of their range the smaller things are drawn to (docs/frame-rate-governor-plan.md, lever 2): one number,
	/// 1 for all of it, that the drawing multiplies into the range of a kind under LayoutTiles.LargeHeight and of the
	/// walls, hedges and fences merged into a cell's meshes. Drawing only: what is built, the loader's judgement and
	/// every collider are as they were, so a thing left undrawn still stands and dissolves back in when the number
	/// rises. Never more than 1, so nothing is drawn further than it is built.
	///
	/// Set by hand for now (Layout.DetailGovernor.Scale = 0.5f in play); nothing moves it by itself yet
	public static class DetailGovernor
	{
		/// The least the scale may be set to
		public const float Least = 0.1f;

		private static float scale = 1;

		/// The share of its range a smaller thing is drawn to: Least to 1. Settable in play
		public static float Scale
		{
			get => scale;
			set
			{
				float to = Mathf.Clamp(value, Least, 1);
				if (!Mathf.Approximately(to, scale))
				{
					scale = to;
					Version++;
				}
			}
		}

		/// Goes up each time the scale changes: what draws by it compares this with what it last saw
		public static int Version { get; private set; }

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			scale = 1;
			Version++;
		}
	}
}
