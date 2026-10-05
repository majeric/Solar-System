using System.Collections.Generic;
using UnityEngine;

/// Somewhere out in the open that holds its own air: a station's rooms, an airlock's collar. Surroundings.Outside asks
/// these first, so a point inside one reads as station air rather than the vacuum (or thin air) around it.
public interface IPressurisedVolume
{
	/// Whether a physics position (a rigidbody's) is inside it, and it holds air just now
	bool Contains(Vector3 point);
}

/// The pressurised volumes in the scene. A volume adds itself when it's built and takes itself out when it goes
public static class PressurisedVolumes
{
	private static readonly List<IPressurisedVolume> All = new();

	public static void Add(IPressurisedVolume volume)
	{
		if (volume != null && !All.Contains(volume))
		{
			All.Add(volume);
		}
	}

	public static void Remove(IPressurisedVolume volume)
	{
		All.Remove(volume);
	}

	/// Whether a physics position is inside any of them
	public static bool Contains(Vector3 point)
	{
		for (var i = All.Count - 1; i >= 0; i--)
		{
			var volume = All[i];
			// A destroyed component still answers the interface: drop it
			if (volume == null || (volume is Object o && !o))
			{
				All.RemoveAt(i);
				continue;
			}

			if (volume.Contains(point))
			{
				return true;
			}
		}

		return false;
	}
}
