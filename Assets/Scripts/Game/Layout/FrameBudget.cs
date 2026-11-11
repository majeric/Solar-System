using System.Diagnostics;
using UnityEngine;

namespace Layout
{
	/// The main thread's time a frame shared by everything that builds round the player (the fine ground, the lanes and
	/// borders, the rivers): together they spend at most Milliseconds a frame, a step at a time (the time-sliced work of
	/// streaming games: a fixed slice of each frame, the rest left for the game). Each builder asks Left before its next
	/// step and gives the time back with End. So that none starves, each one busy last frame is promised an equal share,
	/// and may take more when the others don't need theirs. A step is never cut short: each must be small (a few ms)
	/// for the budget to hold, so long loops inside a step ask Left too and wait for the next frame when it is spent
	public static class FrameBudget
	{
		/// The builders' main thread time a frame, all of them together (ms): settable in play
		public static double Milliseconds = 4;

		/// The builders that share it
		public enum Builder
		{
			Ground,
			Edges,
			Rivers,
			Woods,
		}

		private const int Count = 4;

		/// What a build step yields while it waits on a worker, a job or the GPU: its builder stops for this frame
		/// rather than asking again and again (asking until the budget ran out spent the frame's whole budget waiting)
		public static readonly object Wait = new object();

		private static readonly Stopwatch Clock = Stopwatch.StartNew();
		private static int frame = -1;
		private static readonly double[] Spent = new double[Count];
		private static readonly bool[] Ran = new bool[Count];
		private static readonly bool[] Busy = new bool[Count];
		private static readonly bool[] BusyLast = new bool[Count];
		private static double spentAll;

		/// Who is stepping now, and since when (ms on the clock); -1 when no one
		private static int running = -1;
		private static double since;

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
			for (int i = 0; i < Count; i++)
			{
				BusyLast[i] = false;
			}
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
				BusyLast[i] = Busy[i];
				Busy[i] = false;
				Spent[i] = 0;
				Ran[i] = false;
			}
		}

		/// What a builder has spent in the frame last counted (ms), for reports: read before the builders' turn, it is the frame before's
		public static double SpentBy(Builder who) => Spent[(int)who];

		/// A builder starts its turn this frame (it has work to do)
		public static void Begin(Builder who)
		{
			NewFrame();
			int i = (int)who;
			Ran[i] = true;
			running = i;
			since = Clock.Elapsed.TotalMilliseconds;
		}

		/// The time it may still spend this frame (ms): its promised share, or what the others leave, whichever is more
		public static double Left(Builder who)
		{
			NewFrame();
			int i = (int)who;
			double now = Clock.Elapsed.TotalMilliseconds;
			double mine = Spent[i] + (running == i ? now - since : 0);
			double all = spentAll + (running == i ? now - since : 0);
			int sharing = 0;
			double promised = 0;
			for (int k = 0; k < Count; k++)
			{
				sharing += BusyLast[k] || k == i ? 1 : 0;
			}
			double share = Milliseconds / Mathf.Max(1, sharing);
			for (int k = 0; k < Count; k++)
			{
				// The shares of those still to take their turn this frame are kept for them
				if (k != i && BusyLast[k] && !Ran[k])
				{
					promised += share;
				}
			}
			return System.Math.Max(share - mine, Milliseconds - all - promised);
		}

		/// Whether it may take another step this frame
		public static bool Has(Builder who)
		{
			return Left(who) > 0;
		}

		/// Its turn ends: the time it spent is counted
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
			// (a turn with nothing to do takes no time, and no share next frame)
			Busy[i] = Spent[i] > 0.02;
			if (Spent[i] > Worst)
			{
				Worst = Spent[i];
				WorstBy = who.ToString();
			}
		}
	}
}
