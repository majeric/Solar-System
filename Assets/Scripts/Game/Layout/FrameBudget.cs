using System.Diagnostics;
using UnityEngine;

namespace Layout
{
	/// The main thread's time a frame shared by everything that builds round the player (the fine ground, the lanes and
	/// borders, the rivers, the woods, the railways, the stand-ins): together they spend at most Milliseconds a frame, a
	/// step at a time (the time-sliced work of streaming games: a fixed slice of each frame, the rest left for the game).
	/// A step is never cut short: each must be small (a few ms) for the budget to hold, so long loops inside a step ask
	/// Has too and wait for the next frame when it is spent.
	///
	/// Shared by priority (docs/cell-loading-plan.md, section 6): CellLoader steps the work in its order and lends each
	/// step what is left of the frame (Lend); Has and Left inside that step answer from the loan, so build code asks as
	/// it always did. Nothing steps itself any more, and no builder has a share of its own
	public static class FrameBudget
	{
		/// The builders' main thread time a frame, all of them together (ms): settable in play
		public static double Milliseconds = 4;

		/// The builders that share it: CellLoader's lanes
		public enum Builder
		{
			Ground,
			Edges,
			Rivers,
			Woods,
			Rail,
			StandIns,
		}

		/// How many builders there are
		public const int Count = 6;

		/// What a build step yields while it waits on a worker, a job or the GPU: its work stops for this frame
		/// rather than being asked again and again (asking until the budget ran out spent the frame's whole budget waiting)
		public static readonly object Wait = new object();

		private static readonly Stopwatch Clock = Stopwatch.StartNew();
		private static int frame = -1;
		private static readonly double[] Spent = new double[Count];
		private static double spentAll;

		/// Who is stepping now, since when (ms on the clock) and with what loan (ms from since); -1 when no one
		private static int running = -1;
		private static double since;
		private static double lent;

		/// The most any builder spent in one frame, and which (for reports)
		public static double Worst { get; private set; }
		public static string WorstBy { get; private set; } = "";

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			frame = -1;
			running = -1;
			Worst = 0;
			WorstBy = "";
		}

		private static void NewFrame()
		{
			if (frame == Time.frameCount)
			{
				return;
			}
			frame = Time.frameCount;
			spentAll = 0;
			for (int i = 0; i < Count; i++)
			{
				Spent[i] = 0;
			}
		}

		/// What a builder has spent in the frame last counted (ms), for reports: read before the loader's turn, it is the frame before's
		public static double SpentBy(Builder who) => Spent[(int)who];

		/// What all of them have spent so far this frame (ms)
		public static double SpentSoFar
		{
			get
			{
				NewFrame();
				return spentAll + (running >= 0 ? Clock.Elapsed.TotalMilliseconds - since : 0);
			}
		}

		/// What a loader may spend on its lanes from now this frame (ms): the budget less what is spent (by this body's
		/// loader or another's)
		public static double LeftForLoader()
		{
			NewFrame();
			return Milliseconds - spentAll;
		}

		/// The loader starts one step of a lane's work and lends it so long (ms). Has and Left for that lane answer from
		/// the loan until End, whoever asks (the build code inside the step). End must follow
		public static void Lend(Builder who, double milliseconds)
		{
			NewFrame();
			running = (int)who;
			lent = milliseconds;
			since = Clock.Elapsed.TotalMilliseconds;
		}

		/// The time it may still spend this frame (ms): inside a step the loader lent it, what is left of the loan;
		/// asked from anywhere else, what is left of the frame's budget
		public static double Left(Builder who)
		{
			NewFrame();
			if (running == (int)who)
			{
				return lent - (Clock.Elapsed.TotalMilliseconds - since);
			}
			return Milliseconds - SpentSoFar;
		}

		/// Whether the step it is in may carry on this frame
		public static bool Has(Builder who)
		{
			return Left(who) > 0;
		}

		/// The step the loader lent it ends: the time it spent is counted
		public static void End(Builder who)
		{
			int i = (int)who;
			if (running != i)
			{
				return;
			}
			double spent = Clock.Elapsed.TotalMilliseconds - since;
			Spent[i] += spent;
			spentAll += spent;
			running = -1;
			if (Spent[i] > Worst)
			{
				Worst = Spent[i];
				WorstBy = who.ToString();
			}
		}
	}
}
