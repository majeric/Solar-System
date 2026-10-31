using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Which celestial bodies (and places) the ship has charted. Everything must be found through the ship's telescope and
/// charted before the cockpit will mark it, list it or lock onto it (and so before the ship can travel to it): the
/// sun and the stars too. Only where the voyage starts is known from the beginning (Majeric, 2026-10-03). Remembered
/// between sessions. With the debug tools on, the uncharted are listed and lockable as well (Hud).
///
/// Places (a landing pad, the space elevator's dock, a hill of the asteroid belt) are charted one by one, each on its
/// own, and stored in the same list with a "place:" prefix, so saved games (which copy the list) keep them too. A place
/// on a body can only be picked out once its body is charted (Hud).
public static class Charts
{
	private const string SaveKey = "ChartedBodies";
	private const string PlacePrefix = "place:";
	private static HashSet<string> _charted;
	// A place's key in the saved list, made once: the HUD asks about every target every frame, and building the key
	// (the name is built too) each time was garbage
	private static readonly Dictionary<NavTarget, string> PlaceKeys = new();

	private static string PlaceKey(NavTarget target)
	{
		if (!PlaceKeys.TryGetValue(target, out string key))
		{
			key = PlacePrefix + target.Name;
			PlaceKeys[target] = key;
		}

		return key;
	}

	private static HashSet<string> Charted
	{
		get
		{
			if (_charted != null)
			{
				return _charted;
			}
			_charted = new HashSet<string>(PlayerPrefs.GetString(SaveKey, "").Split('|').Where(n => n.Length > 0));
			return _charted;
		}
	}

	public static bool IsCharted(CelestialBody body) => body && Charted.Contains(body.bodyName);

	public static void Chart(CelestialBody body)
	{
		if (!body || !Charted.Add(body.bodyName))
		{
			return;
		}
		Save();
		Added?.Invoke(body.bodyName);
	}

	public static bool IsCharted(NavTarget target)
	{
		if (target == null)
		{
			return false;
		}
		if (target.Kind == NavTargetKind.Crewmate)
		{
			return true; // the crew know where each other are
		}
		if (target.Kind == NavTargetKind.Body)
		{
			return IsCharted(target.Body);
		}
		return Charted.Contains(PlaceKey(target));
	}

	public static void Chart(NavTarget target)
	{
		if (target == null)
		{
			return;
		}
		if (target.Kind == NavTargetKind.Body)
		{
			Chart(target.Body);
			return;
		}

		string key = PlaceKey(target);
		if (target.Kind == NavTargetKind.Crewmate || !Charted.Add(key))
		{
			return;
		}
		Save();
		Added?.Invoke(key);
	}

	/// Charted by this player: a body's name, or a place's key (multiplayer passes it on: CrewWorld)
	public static event System.Action<string> Added;

	/// Everything charted, as kept
	public static IEnumerable<string> Keys => Charted;

	/// Charted by another player (nothing is sent back)
	public static void ChartFromNetwork(string key)
	{
		if (!string.IsNullOrEmpty(key) && Charted.Add(key))
		{
			Save();
		}
	}

	/// Whether the telescope charts it: anything but a crewmate
	public static bool ChartedOnItsOwn(NavTarget target) => target != null && target.Kind != NavTargetKind.Crewmate;

	private static void Save()
	{
		PlayerPrefs.SetString(SaveKey, string.Join("|", Charted));
		PlayerPrefs.Save();
	}

	public static int Count => NBodySimulation.Bodies.Count(b => IsCharted(b));

	/// For testing: forget every chart
	public static void Forget()
	{
		PlayerPrefs.DeleteKey(SaveKey);
		_charted = null;
		PlaceKeys.Clear();
	}
}
