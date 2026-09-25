using System.Collections.Generic;
using UnityEngine;

/// Works out which body each body orbits, so moons, binaries and planets can be treated differently.
public static class OrbitHierarchy
{
	// Primary of each body: the more massive body with the strongest tidal dominance (m / d³),
	// which approximates the owner of the Hill sphere the body sits in. Equal masses (binaries) break the tie by index.
	public static int[] FindPrimaries(float[] masses, Vector3[] pos)
	{
		var n = masses.Length;
		var primary = new int[n];
		for (var i = 0; i < n; i++)
		{
			primary[i] = -1;
			var best = 0f;
			for (var j = 0; j < n; j++)
			{
				var heavier = masses[j] > masses[i] || (masses[j] == masses[i] && j < i);
				if (j == i || !heavier)
				{
					continue;
				}

				var d = (pos[j] - pos[i]).magnitude;
				var dominance = masses[j] / (d * d * d);
				if (dominance > best)
				{
					best = dominance;
					primary[i] = j;
				}
			}
		}

		return primary;
	}

	/// Bodies grouped into systems: the root (the sun) on its own, then one group per body orbiting the root,
	/// holding that body followed by everything that orbits it (moons, a binary partner), each in tour order.
	public static List<List<int>> Systems(float[] masses, Vector3[] pos)
	{
		var primary = FindPrimaries(masses, pos);
		var order = TourOrder(masses, pos);
		var systems = new List<List<int>>();
		foreach (var body in order)
		{
			// Walk up to the body directly orbiting the root; that body names the system
			var head = body;
			while (primary[head] >= 0 && primary[primary[head]] >= 0)
			{
				head = primary[head];
			}

			var system = systems.Find(s => s[0] == head);
			if (system == null)
			{
				systems.Add(new List<int> { body });
			}
			else
			{
				system.Add(body);
			}
		}

		return systems;
	}

	/// Bodies ordered as a solar-system tour: root (the sun) first, then each satellite by distance from its
	/// primary, immediately followed by its own satellites.
	public static List<int> TourOrder(float[] masses, Vector3[] pos)
	{
		var primary = FindPrimaries(masses, pos);
		var order = new List<int>();

		void Visit(int node)
		{
			order.Add(node);
			var children = new List<int>();
			for (var i = 0; i < primary.Length; i++)
			{
				if (primary[i] == node)
				{
					children.Add(i);
				}
			}

			children.Sort((a, b) => (pos[a] - pos[node]).sqrMagnitude.CompareTo((pos[b] - pos[node]).sqrMagnitude));
			foreach (var child in children)
			{
				Visit(child);
			}
		}

		for (var i = 0; i < primary.Length; i++)
		{
			if (primary[i] < 0)
			{
				Visit(i);
			}
		}

		return order;
	}
}
