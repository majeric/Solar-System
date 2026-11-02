using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// Plans a ring with the world layout's layers (Majeric, 2026-10-22: "the constraints and shape are how fair weather
	/// and humble abode will deviate"). The ring has no climate, drainage or free siting, so its layers are worked here,
	/// and each gives the same data the planet's does, for the later layers to read the ring like a planet
	public static class StripPlanner
	{
		/// How far from the spine a seed counts as on it (m): the spine's are pinned to it, and land's are a cell away
		private const float OnSpine = 1;

		/// How far apart a round-the-ring strip's points are (m): close enough to follow the floor's curve
		private const float RoundStep = 25;

		/// Cells labelled by the water as on a planet, with its lakes at the ring's one water level. The river's row is
		/// always water, though its banks stand above it, and the wall caps are deep sea, which keeps both out of every
		/// later layer
		public static WorldShore Shore(WorldCells cells, RingStrip space, ShoreSettings settings)
		{
			settings.SeaLevel = space.WaterLevel;
			WorldShore shore = WorldShore.Label(cells, settings);
			int caps = StripVoronoi.SouthCap(cells);
			for (int c = 0; c < caps; c++)
			{
				if (Mathf.Abs(space.FromLocal(cells.Seeds[c]).y) < OnSpine)
				{
					shore.Kinds[c] = CellKind.Sea;
				}
			}
			shore.Kinds[StripVoronoi.SouthCap(cells)] = CellKind.DeepSea;
			shore.Kinds[StripVoronoi.NorthCap(cells)] = CellKind.DeepSea;
			return shore;
		}

		/// The ground that stays the spine's (Majeric, 2026-11-01: "the river, the walk way beside the river and the train
		/// should be exclusive zones in the cells"): the river, its walkway along each bank, and the tram with the bridges
		/// and stairs that reach down to the land. Claimed first, so nothing later is placed on it; cells stay whole, as on
		/// the planet, and a land cell's usable ground is what the walkway and bridges leave it. Stations and pads stand
		/// over the river and the walkways, so those claims already hold their ground. The walkways and the tram's ways are
		/// claimed as Spine, which keeps ways off too: a way stops short of them rather than running along or across
		public static WorldClaims SpineClaims(WorldCells cells, WorldShore shore, RingStrip space, Networks networks, ClaimSettings settings)
		{
			float walkway = space.PathOuter - space.CanalHalfWidth;
			float walkwayMiddle = (space.PathOuter + space.CanalHalfWidth) / 2;
			List<LineClaim> reachOut = new List<LineClaim>();
			List<LineClaim> lines = new List<LineClaim>
			{
				Round(space, 0, 2 * space.CanalHalfWidth, ClaimKind.River),
				Round(space, -walkwayMiddle, walkway, ClaimKind.Spine),
				Round(space, walkwayMiddle, walkway, ClaimKind.Spine),
			};
			foreach (Networks.Route route in networks.routes)
			{
				if (route.kind == Networks.Kind.Monorail)
				{
					lines.Add(Round(space, 0, route.width, ClaimKind.MainLine));
				}
				else if (route.kind == Networks.Kind.StationBridge || route.stairs)
				{
					LineClaim way = Along(space, route, settings.RailwayMargin);
					reachOut.Add(way);
					lines.Add(way);
				}
			}

			ClaimKind[] whole = new ClaimKind[cells.Count];
			float[] usable = new float[cells.Count];
			System.Threading.Tasks.Parallel.For(0, cells.Count, c =>
			{
				if (shore.Kinds[c] == CellKind.Land)
				{
					usable[c] = Usable(cells, c, space, reachOut, settings.SampleSpacing);
				}
				else if (shore.Kinds[c] != CellKind.DeepSea)
				{
					bool spine = Mathf.Abs(space.FromLocal(cells.Seeds[c]).y) < OnSpine;
					whole[c] = spine ? ClaimKind.River : ClaimKind.Lake;
				}
			});
			return new WorldClaims(settings, lines.ToArray(), new SpotClaim[0], whole, usable);
		}

		/// A strip all the way round the ring, a steady distance across from the spine
		private static LineClaim Round(RingStrip space, float across, float width, ClaimKind kind)
		{
			int count = Mathf.CeilToInt(space.Length / RoundStep);
			Vector3[] points = new Vector3[count + 1];
			float[] widths = new float[count + 1];
			for (int i = 0; i <= count; i++)
			{
				points[i] = space.ToLocal(space.Wrap((float)i / count * space.Length), across, 0);
				widths[i] = width;
			}
			return new LineClaim { kind = kind, points = points, widths = widths, margin = 0 };
		}

		/// A way of the tram's on the ground under it (a route's points are s, a, h)
		private static LineClaim Along(RingStrip space, Networks.Route route, float margin)
		{
			Vector3[] points = new Vector3[route.points.Count];
			float[] widths = new float[route.points.Count];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = space.ToLocal(space.Wrap(route.points[i].x), route.points[i].y, 0);
				widths[i] = route.width;
			}
			return new LineClaim { kind = ClaimKind.Spine, points = points, widths = widths, margin = margin };
		}

		/// A land cell's share clear of the walkways and of the tram's ways, sampled on the chart
		private static float Usable(WorldCells cells, int cell, RingStrip space, List<LineClaim> reachOut, float spacing)
		{
			Vector3 seed = space.FromLocal(cells.Seeds[cell]);
			float reach = cells.Settings.Size * 2;
			int steps = Mathf.CeilToInt(reach / spacing);
			int inside = 0;
			int claimed = 0;
			for (int x = -steps; x <= steps; x++)
			{
				for (int y = -steps; y <= steps; y++)
				{
					float a = seed.y + y * spacing;
					if (Mathf.Abs(a) > space.HalfWidth)
					{
						continue;
					}
					Vector3 point = space.ToLocal(space.Wrap(seed.x + x * spacing), a, 0);
					if (cells.CellAt(point) != cell)
					{
						continue;
					}
					inside++;
					claimed += Mathf.Abs(a) <= space.PathOuter || OnAny(point, reachOut) ? 1 : 0;
				}
			}
			return inside > 0 ? 1 - claimed / (float)inside : 1;
		}

		private static bool OnAny(Vector3 point, List<LineClaim> claims)
		{
			foreach (LineClaim claim in claims)
			{
				for (int i = 0; i + 1 < claim.points.Length; i++)
				{
					Vector3 from = claim.points[i];
					Vector3 along = claim.points[i + 1] - from;
					float t = Mathf.Clamp01(Vector3.Dot(point - from, along) / Mathf.Max(1e-6f, along.sqrMagnitude));
					if ((from + along * t - point).magnitude <= claim.HalfWidth(i, t))
					{
						return true;
					}
				}
			}
			return false;
		}
	}
}
