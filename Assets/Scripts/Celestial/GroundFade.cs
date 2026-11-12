using System.Collections.Generic;
using UnityEngine;

/// The ground's dissolve, where the world layout's fine ground takes over from a body's own near ground or gives it
/// back (Majeric, 2026-11-11: "Instead of the land changes popping in. Can we cross fade them too?"). Everything that
/// draws ground holds two times on one clock: when it began to appear and when it began to go (0 for never). The
/// shaders (GroundFade.hlsl) turn each into how far that change has come, all by the same curve, and keep a pixel or
/// drop it by its dither against the two. What comes and what goes in one swap are given the same time, so each pixel
/// shows the one or the other, never both and never neither: no holes, and nothing drawn over itself. An earlier
/// change has always come further than a later one, so swaps that overlap sort themselves out as well, each pixel
/// showing the whole ground of one moment. The times are set once, at the swap: nothing is worked out each frame but
/// the clock
public static class GroundFade
{
	/// Set false for the ground to change at once, as it did before (for comparing; read at each swap)
	public static bool Enabled = true;

	/// How long a dissolve takes (s): HumbleAbode.Appear's, which the things on the ground come in by
	public static float Seconds = 1.5f;

	/// A time long past on the clock: for what went at once
	public const float LongAgo = 1;

	/// A material's or a renderer's two times (x: began to appear, y: began to go)
	public static readonly int TimesId = Shader.PropertyToID("_GroundFade");

	private static readonly int ClockId = Shader.PropertyToID("_GroundFadeClock");
	private static readonly int SecondsId = Shader.PropertyToID("_GroundFadeSeconds");
	private static int tickedFrame = -1;

	/// The clock (s): game time, begun well past LongAgo and never 0, which as a time means never
	public static float Now => Time.time + 100;

	/// Whether a change begun at a time has finished
	public static bool Done(float began)
	{
		return began <= 0 || Now - began >= Seconds;
	}

	/// Gives the shaders the clock, once a frame however many ask
	public static void Tick()
	{
		if (tickedFrame == Time.frameCount)
		{
			return;
		}
		tickedFrame = Time.frameCount;
		Shader.SetGlobalFloat(ClockId, Now);
		Shader.SetGlobalFloat(SecondsId, Seconds);
	}

	/// A body's own ground by the layout's cells: each cell's two times, as the texture its shader reads them from
	/// holds them (two floats a texel: began to appear, began to go)
	public sealed class Cells
	{
		/// For the texture (RGFloat), a texel a cell
		public readonly float[] Times;

		private HashSet<int> hidden = new HashSet<int>(), wanted = new HashSet<int>();

		public Cells(int texels)
		{
			Times = new float[texels * 2];
		}

		/// How many cells are hidden
		public int Hidden => hidden.Count;

		/// The cells hidden from now on, replacing those hidden before: those newly hidden begin to go at a time on the
		/// clock and those no longer hidden begin to appear (0: at once). Returns whether anything changed
		public bool Hide(IEnumerable<int> cells, float now)
		{
			wanted.Clear();
			foreach (int c in cells)
			{
				if (c >= 0 && c * 2 + 1 < Times.Length)
				{
					wanted.Add(c);
				}
			}
			bool changed = false;
			foreach (int c in wanted)
			{
				if (hidden.Contains(c))
				{
					continue;
				}
				// (when it began to appear stays: if that is still under way, it is drawn between the two)
				Times[c * 2 + 1] = now > 0 ? now : LongAgo;
				if (now <= 0)
				{
					Times[c * 2] = 0;
				}
				changed = true;
			}
			foreach (int c in hidden)
			{
				if (wanted.Contains(c))
				{
					continue;
				}
				// (when it began to go stays: if that is still under way, it is drawn outside the two)
				Times[c * 2] = now > 0 ? now : 0;
				if (now <= 0)
				{
					Times[c * 2 + 1] = 0;
				}
				changed = true;
			}
			(hidden, wanted) = (wanted, hidden);
			return changed;
		}
	}
}
