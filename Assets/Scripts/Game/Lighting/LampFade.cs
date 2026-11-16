using System.Collections.Generic;
using UnityEngine;

/// Lamps come on and go out over a moment, not in one frame (Majeric, 2026-11-15: "can you also phase in lights rather
/// than have them snap on? Like how models phase in"). Anything that switches a lamp calls Switch in place of setting
/// its enabled: the lamp is enabled at once and its intensity brought up from nothing, or brought down and the lamp
/// disabled at the end. Asked for the state a lamp is already in or heading to, it does nothing, so it can be called
/// every frame. For lamps whose intensity nothing else writes: one that a script drives every frame fades by that
/// script. LampFalloff steps the fades each frame, and starts one for a lamp made already lit.
public static class LampFade
{
	/// How long a lamp takes to come on, and to go out (s): about what a model takes to appear (Appear)
	private const float OnTime = 1.2f, OffTime = 0.6f;

	private class Fade
	{
		public Light Lamp;
		/// The lamp's own intensity, put back when the fade ends
		public float Full;
		/// How far on it is, 0 to 1, and where it is heading
		public float Level;
		public bool On;
	}

	private static readonly List<Fade> Fades = new List<Fade>();
	private static readonly Dictionary<Light, Fade> ByLamp = new Dictionary<Light, Fade>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Fades.Clear();
		ByLamp.Clear();
	}

	/// Switches a lamp on or off over a moment
	public static void Switch(Light lamp, bool on)
	{
		if (!lamp)
		{
			return;
		}

		if (ByLamp.TryGetValue(lamp, out Fade fade))
		{
			fade.On = on;
			return;
		}

		if (lamp.enabled == on)
		{
			return;
		}

		// (not in play, or a lamp that can't be seen yet: nothing to watch, and no one to step the fade)
		if (!Application.isPlaying || !lamp.gameObject.activeInHierarchy)
		{
			lamp.enabled = on;
			return;
		}

		fade = new Fade { Lamp = lamp, Full = lamp.intensity, Level = on ? 0 : 1, On = on };
		Fades.Add(fade);
		ByLamp[lamp] = fade;
		if (on)
		{
			lamp.intensity = 0;
			lamp.enabled = true;
		}
	}

	/// Brings up from nothing a lamp that was made already lit
	public static void Begin(Light lamp)
	{
		if (!lamp || !lamp.isActiveAndEnabled || ByLamp.ContainsKey(lamp) || lamp.intensity <= 0)
		{
			return;
		}

		Fade fade = new Fade { Lamp = lamp, Full = lamp.intensity, Level = 0, On = true };
		Fades.Add(fade);
		ByLamp[lamp] = fade;
		lamp.intensity = 0;
	}

	/// A frame of every fade under way (LampFalloff's Update)
	public static void Step(float seconds)
	{
		for (int i = Fades.Count - 1; i >= 0; i--)
		{
			Fade fade = Fades[i];
			if (!fade.Lamp)
			{
				Fades.RemoveAt(i);
				continue;
			}

			fade.Level = Mathf.MoveTowards(fade.Level, fade.On ? 1 : 0, seconds / (fade.On ? OnTime : OffTime));
			bool done = fade.On ? fade.Level >= 1 : fade.Level <= 0;
			if (!done)
			{
				fade.Lamp.intensity = fade.Full * Mathf.SmoothStep(0, 1, fade.Level);
				continue;
			}

			fade.Lamp.intensity = fade.Full;
			if (!fade.On)
			{
				fade.Lamp.enabled = false;
			}

			ByLamp.Remove(fade.Lamp);
			Fades.RemoveAt(i);
		}

		// (lamps destroyed mid-fade leave their key behind: cleared when no fade is under way)
		if (Fades.Count == 0 && ByLamp.Count > 0)
		{
			ByLamp.Clear();
		}
	}
}
