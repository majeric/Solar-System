using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// A viaduct's deck laid without its side where another railway shares it (SharedDecks: a turnout's two tracks are
	/// one deck with a parapet down each outside only)
	public partial class LayoutEdges
	{
		/// Between a run's points a side is asked for at this many places, so a share that starts and ends inside a step is found
		private const int SidesSteps = 4;

		/// The layout's railways, filed for asking who runs beside a place; made once the railways are read
		private SharedDecks sharedDecks;

		/// A deck's points cut where a side starts or stops being shared, each piece with the sides it keeps (left of the
		/// way the points run, and right): the graph's Left Side and Right Side. One piece with both where no railway is
		/// known (another body, the railways not yet read)
		private List<(Vector3[] points, bool left, bool right)> DeckSides(Vector3[] points)
		{
			List<(Vector3[] points, bool left, bool right)> pieces = new List<(Vector3[], bool, bool)>();
			World.RailNetwork network = World.RailNetwork.Instance;
			if (!network || !network.Ready || network.Body != body || network.Routes == null || points.Length < 2)
			{
				pieces.Add((points, true, true));
				return pieces;
			}
			sharedDecks ??= new SharedDecks(network.Routes.Corridors);
			int first = 0;
			bool keptLeft = true, keptRight = true;
			for (int i = 0; i + 1 < points.Length; i++)
			{
				bool left = true, right = true;
				Vector3 along = points[i + 1] - points[i];
				for (int step = 0; step <= SidesSteps; step++)
				{
					Vector3 place = Vector3.Lerp(points[i], points[i + 1], step / (float)SidesSteps);
					sharedDecks.Sides(place.normalized, (place.magnitude / host.Scale - 1) * body.radius, along, ref left, ref right);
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
	}
}
