using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Which celestial bodies (and places) the ship has charted. A body must be found through the ship's telescope and
/// charted before the cockpit will mark it, list it or lock onto it (and so before the ship can travel to it); the sun
/// and wherever the voyage starts are known from the beginning. Remembered between sessions.
///
/// A place on a body (the space elevator's dock) is known as soon as its body is: it's in plain sight on it, and
/// charting a planet means looking it over. So it's never stored, and a save made before places existed still knows
/// the dock. A place with no body (a hill of the asteroid belt) is charted through the telescope like a body and
/// stored in the same list with a "place:" prefix, so saved games (which copy the list) keep it too.
public static class Charts
{
	private const string SaveKey = "ChartedBodies";
	private const string PlacePrefix = "place:";
	private static HashSet<string> _charted;

	private static HashSet<string> Charted
	{
		get
		{
			if (_charted != null) return _charted;
			_charted = new HashSet<string>(PlayerPrefs.GetString(SaveKey, "").Split('|').Where(n => n.Length > 0));
			return _charted;
		}
	}

	public static bool IsCharted(CelestialBody body) => body && (body.bodyType is CelestialBody.BodyType.Sun or CelestialBody.BodyType.Star || Charted.Contains(body.bodyName));

	public static void Chart(CelestialBody body)
	{
		if (!body || !Charted.Add(body.bodyName)) return;
		Save();
	}

	public static bool IsCharted(NavTarget target)
	{
		if (target == null) return false;
		if (target.Body) return IsCharted(target.Body);   // a body, or a place on one
		return Charted.Contains(PlacePrefix + target.Name);
	}

	public static void Chart(NavTarget target)
	{
		if (target == null) return;
		if (target.Body)
		{
			Chart(target.Body);
			return;
		}

		if (Charted.Add(PlacePrefix + target.Name)) Save();
	}

	/// Whether the telescope can chart it by itself: a body, or a place with no body (a place on a body comes with it)
	public static bool ChartedOnItsOwn(NavTarget target) => target != null && (target.Kind == NavTargetKind.Body || !target.Body);

	private static void Save()
	{
		PlayerPrefs.SetString(SaveKey, string.Join("|", Charted));
		PlayerPrefs.Save();
	}

	public static int Count => NBodySimulation.Bodies.Count(b => IsCharted(b));

	/// For testing: forget every chart but the sun
	public static void Forget()
	{
		PlayerPrefs.DeleteKey(SaveKey);
		_charted = null;
	}
}
