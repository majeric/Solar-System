using UnityEngine;

/// A string the HUD shows, rebuilt only when what it shows has changed (at the precision shown): the caller keys it on
/// the rounded values, so an unchanged readout costs no formatting and no garbage. One per readout:
/// <code>if (_memo.Changed(TextMemo.Q(speed, 10))) { _memo.Text = $"{speed:F1} m/s"; }</code>
public sealed class TextMemo
{
	private bool _set;
	private long _a, _b, _c, _d, _e;
	private object _o, _p;

	/// The text built the last time the key changed
	public string Text;

	/// Whether the key differs from the last call's (always the first time); remembers it. The objects (strings) are
	/// compared by value
	public bool Changed(long a = 0, long b = 0, long c = 0, object o = null, object p = null, long d = 0, long e = 0)
	{
		if (_set && a == _a && b == _b && c == _c && d == _d && e == _e && Equals(o, _o) && Equals(p, _p))
		{
			return false;
		}

		_set = true;
		_a = a;
		_b = b;
		_c = c;
		_d = d;
		_e = e;
		_o = o;
		_p = p;
		return true;
	}

	/// Whether a number, as shown to the step 1 / scale (scale 10: tenths), has changed; its sign and scale are in the key
	/// too, since a format may show "-0.0" for a small negative
	public bool ChangedValue(float value, float scale, object o = null, object p = null)
	{
		return Changed(Q(value, scale), value < 0 ? 1 : 0, (long)scale, o, p);
	}

	/// A value as a whole number of steps, for a key (NaN and infinity get a key of their own)
	public static long Q(float value, float scale)
	{
		if (float.IsNaN(value))
		{
			return long.MinValue;
		}

		if (float.IsInfinity(value))
		{
			return value > 0 ? long.MaxValue : long.MinValue + 1;
		}

		return (long)Mathf.Round(value * scale);
	}

	/// A whole number of seconds, rounded down, for a countdown's key
	public static long Whole(double value)
	{
		return (long)System.Math.Floor(value);
	}
}
