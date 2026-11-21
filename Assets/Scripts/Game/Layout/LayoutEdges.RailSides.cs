using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Where two tracks share a deck. A viaduct's deck has a parapet and a kerb down each side, and where a line leaves
	/// another at a turnout the two decks lie in one another until the lines are a deck's width apart: each one's inner
	/// side ran on across the other's rails (Majeric, 2026-11-20: "IRL, that would detrail a train. They need to be
	/// removed"). As a real viaduct does under a junction, the two are one deck there with a parapet down each outside
	/// only: a deck leaves its side off wherever another line runs on that side within its width. Asked of the railway's
	/// own lines (World.RailNetwork), not the cell's plan, since the other track is often the next cell's
	public partial class LayoutEdges
	{
		/// Another line this far to a side (m) shares the deck: from where it has parted enough to be a track of its own
		/// (nearer, it is this very track, on another route), to where the two decks, 3 m to a side each, stand clear
		private const float SharedFrom = 1, SharedTo = 6;

		/// Lines further apart in height than this (m) don't share a deck: one passes over the other
		private const float SharedLevel = 2;

		/// The size of the squares the lines' samples are filed in (m): three times a line's spacing, so a search of a
		/// square and its neighbours finds every line within a deck's width
		private const float SidesSquare = 16;

		/// Between a run's points a side is asked for at this many places, so a share that starts and ends inside a step is found
		private const int SidesSteps = 4;

		/// Every line's samples by the square they stand in (their line, and the sample that starts the step)
		private Dictionary<Vector3Int, List<(World.RailLine line, int sample)>> railSquares;

		/// A deck's points cut where a side starts or stops being shared, each piece with the sides it keeps (left of the
		/// way the points run, and right): the graph's Left Side and Right Side. One piece with both where no line is
		/// known (another body, the railways not yet read)
		private List<(Vector3[] points, bool left, bool right)> DeckSides(Vector3[] points)
		{
			List<(Vector3[] points, bool left, bool right)> pieces = new List<(Vector3[], bool, bool)>();
			World.RailNetwork network = World.RailNetwork.Instance;
			if (!network || !network.Ready || network.Body != body || points.Length < 2)
			{
				pieces.Add((points, true, true));
				return pieces;
			}
			if (railSquares == null)
			{
				railSquares = new Dictionary<Vector3Int, List<(World.RailLine, int)>>();
				float perSquare = network.Radius / SidesSquare;
				foreach (World.RailLine line in network.Lines)
				{
					for (int i = 0; i + 1 < line.Count; i++)
					{
						Vector3Int square = Vector3Int.RoundToInt(line.Up[i] * perSquare);
						if (!railSquares.TryGetValue(square, out List<(World.RailLine, int)> held))
						{
							held = new List<(World.RailLine, int)>();
							railSquares[square] = held;
						}
						held.Add((line, i));
					}
				}
			}
			int first = 0;
			bool keptLeft = true, keptRight = true;
			for (int i = 0; i + 1 < points.Length; i++)
			{
				bool left = true, right = true;
				Vector3 along = points[i + 1] - points[i];
				for (int step = 0; step <= SidesSteps; step++)
				{
					Shared(network, Vector3.Lerp(points[i], points[i + 1], step / (float)SidesSteps), along, ref left, ref right);
				}
				if (i > 0 && (left != keptLeft || right != keptRight))
				{
					pieces.Add((points[first..(i + 1)], keptLeft, keptRight));
					first = i;
				}
				keptLeft = left;
				keptRight = right;
			}
			pieces.Add((first == 0 ? points : points[first..], keptLeft, keptRight));
			return pieces;
		}

		/// Whether another line shares the deck to the left or the right of a place on a run (in the builder's frame, the
		/// way it runs given): a side found shared is set false
		private void Shared(World.RailNetwork network, Vector3 place, Vector3 along, ref bool left, ref bool right)
		{
			float radius = network.Radius;
			Vector3 up = place.normalized;
			float level = (place.magnitude / host.Scale - 1) * body.radius;
			Vector3 forward = Vector3.ProjectOnPlane(along, up).normalized;
			Vector3 toRight = Vector3.Cross(up, forward);
			Vector3Int at = Vector3Int.RoundToInt(up * (radius / SidesSquare));
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!railSquares.TryGetValue(at + new Vector3Int(x, y, z), out List<(World.RailLine line, int sample)> held))
						{
							continue;
						}
						foreach ((World.RailLine line, int sample) in held)
						{
							// Where the line's step passes abreast of the place, and how far to the side it is there
							Vector3 a = (line.Up[sample] - up) * radius, b = (line.Up[sample + 1] - up) * radius;
							float before = Vector3.Dot(a, forward), after = Vector3.Dot(b, forward);
							if (before * after > 0 || Mathf.Approximately(before, after))
							{
								continue;
							}
							float abreast = before / (before - after);
							if (Mathf.Abs(Mathf.Lerp(line.Level[sample], line.Level[sample + 1], abreast) - level) > SharedLevel)
							{
								continue;
							}
							float aside = Vector3.Dot(Vector3.Lerp(a, b, abreast), toRight);
							if (Mathf.Abs(aside) >= SharedFrom && Mathf.Abs(aside) < SharedTo)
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
