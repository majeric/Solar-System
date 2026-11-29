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
	/// it always did. Nothing steps itself any more, and no builder has a share of its own.
	///
	/// How much a frame: lent from what the frame has spare (docs/frame-rate-governor-plan.md, lever 1), between Least
	/// and Most, so the land fills in sooner on a light frame and the builders don't make a heavy one late
	public static class FrameBudget
	{
		/// The builders' main thread time a frame, all of them together (ms), when it is fixed: FromSpare off, or the
		/// engine giving no frame timings (a release build with Frame Timing Stats off). Settable in play
		public static double Milliseconds = 4;

		/// Whether the builders' time is lent from what the frame has spare. Off, it is Milliseconds always, as it was
		/// before. Settable in play
		public static bool FromSpare = true;

		/// The frame aimed at (ms: 60 a second), what is kept back of it, and the least and the most the builders are lent
		/// whatever the frame holds (all ms). Settable in play
		public static double Target = 1000.0 / 60, KeptBack = 1, Least = 1, Most = 8;

		/// The builders' time this frame (ms): Milliseconds, or what the frames before left spare
		public static double Now { get; private set; } = 4;

		/// The main thread's work a frame without the builders, smoothed (ms): what Now is worked out from. 0 until known
		public static double Other { get; private set; }

		/// How much of a new reading the smoothed ones take up a frame: the main thread's work and the builders' own, and
		/// the work without the builders when it rises (fast: a heavy stretch cuts the builders at once) and when it falls
		/// (slowly: a light stretch lends more only once it has lasted)
		private const double Smooth = 0.2, Rise = 0.5, Fall = 0.05;

		private static readonly FrameTiming[] Timings = new FrameTiming[1];
		private static double mainSmooth, spentSmooth;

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
			mainSmooth = 0;
			spentSmooth = 0;
			Other = 0;
			Now = Milliseconds;
		}

		private static void NewFrame()
		{
			if (frame == Time.frameCount)
			{
				return;
			}
			frame = Time.frameCount;
			Govern(spentAll);
			spentAll = 0;
			for (int i = 0; i < Count; i++)
			{
				Spent[i] = 0;
			}
		}

		/// Works out Now at a frame's start from the frames before: the main thread's own work by the engine's frame
		/// timings (they leave out its waits for the screen and the render thread, so a frame held to the screen's rate
		/// still shows what it has spare), less what the builders spent of it. One long frame (a hitch) counts for no more
		/// than twice the run of frames before it: it is not load
		private static void Govern(double spentLast)
		{
			Now = Milliseconds;
			if (!FromSpare)
			{
				return;
			}
			FrameTimingManager.CaptureFrameTimings();
			if (FrameTimingManager.GetLatestTimings(1, Timings) == 0 || Timings[0].cpuMainThreadFrameTime <= 0)
			{
				return;
			}
			double main = Timings[0].cpuMainThreadFrameTime;
			if (mainSmooth > 0)
			{
				main = System.Math.Min(main, mainSmooth * 2 + 1);
			}
			mainSmooth = mainSmooth > 0 ? mainSmooth + (main - mainSmooth) * Smooth : main;
			spentSmooth += (spentLast - spentSmooth) * Smooth;
			double other = System.Math.Max(0, mainSmooth - spentSmooth);
			Other = Other > 0 ? Other + (other - Other) * (other > Other ? Rise : Fall) : other;
			Now = System.Math.Min(System.Math.Max(Target - KeptBack - Other, Least), Most);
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
			return Now - spentAll;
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
			return Now - SpentSoFar;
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
