using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Where a railway shares its deck with another. A viaduct's deck has a parapet and a kerb down each side, and where a
	/// line leaves another at a turnout the two decks lie in one another until the lines are a deck's width apart: each
	/// one's inner side ran on across the other's rails (Majeric, 2026-11-20: "IRL, that would detrail a train. They need
	/// to be removed"). As a real viaduct does under a junction, the two are one deck there with a parapet down each
	/// outside only: a deck leaves a side off wherever another railway runs on that side within its width. Asked of every
	/// railway corridor of the layout, whichever cell it is in and whether a train runs on it or not (the lines the
	/// trains run on leave the rack stretches out)
	public sealed class SharedDecks
	{
		/// Another railway this far to a side (m) shares the deck: from where it has parted enough to be a track of its
		/// own (nearer, it is this very track), to where the two decks, 3 m to a side each, stand clear
		public const float From = 1, To = 6;

		/// Railways further apart in height than this (m) don't share a deck: one passes over the other
		public const float Level = 2;

		/// The size of the squares the corridors' points are filed in (m): more than a step and a deck's width, so a
		/// search of a square and its neighbours finds every railway within a deck's width
		private const float Square = 16;

		private readonly Corridor[] corridors;
		private readonly float radius;
		private readonly Dictionary<Vector3Int, List<(int corridor, int point)>> squares = new Dictionary<Vector3Int, List<(int, int)>>();

		public SharedDecks(WorldCorridors world)
		{
			corridors = world.Corridors;
			for (int c = 0; c < corridors.Length; c++)
			{
				if (!WorldCorridors.IsRailway(corridors[c].kind) || corridors[c].track == null)
				{
					continue;
				}
				Vector3[] points = corridors[c].points;
				for (int i = 0; i + 1 < points.Length; i++)
				{
					radius = points[i].magnitude;
					Vector3Int square = Vector3Int.RoundToInt(points[i] / Square);
					if (!squares.TryGetValue(square, out List<(int, int)> held))
					{
						held = new List<(int, int)>();
						squares[square] = held;
					}
					held.Add((c, i));
				}
			}
		}

		/// Whether another railway shares the deck to the left or the right of a place on a track: the place's direction
		/// from the body's centre, the track's height there (m over the base surface) and the way the track runs. A side
		/// found shared is set false. asides, if given, takes how far to the side each railway found abreast is (m, to
		/// the right positive), this track's own among them
		public void Sides(Vector3 up, float level, Vector3 along, ref bool left, ref bool right, List<float> asides = null)
		{
			Vector3 forward = Vector3.ProjectOnPlane(along, up).normalized;
			Vector3 toRight = Vector3.Cross(up, forward);
			Vector3Int at = Vector3Int.RoundToInt(up * (radius / Square));
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!squares.TryGetValue(at + new Vector3Int(x, y, z), out List<(int corridor, int point)> held))
						{
							continue;
						}
						foreach ((int corridor, int point) in held)
						{
							// Where the railway's step passes abreast of the place, and how far to the side it is there
							Corridor other = corridors[corridor];
							Vector3 a = other.points[point] - up * other.points[point].magnitude, b = other.points[point + 1] - up * other.points[point + 1].magnitude;
							float before = Vector3.Dot(a, forward), after = Vector3.Dot(b, forward);
							if (before * after > 0 || Mathf.Approximately(before, after))
							{
								continue;
							}
							float abreast = before / (before - after);
							if (Mathf.Abs(Mathf.Lerp(other.track[point], other.track[point + 1], abreast) - level) > Level)
							{
								continue;
							}
							float aside = Vector3.Dot(Vector3.Lerp(a, b, abreast), toRight);
							asides?.Add(aside);
							if (Mathf.Abs(aside) >= From && Mathf.Abs(aside) < To)
							{
								left &= aside > 0;
								right &= aside < 0;
							}
						}
					}
				}
			}
		}
	}
}
