using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// The open railway's track levels straight from the plan, for builders that must keep over it (Majeric,
	/// 2026-10-24: Teakside's sky tram crossed Line 9 too low for the train). Ready as soon as a settlement starts
	/// building, before the railway itself is planned in 3D; read-only once made, so workers can share it.
	public static class RailLevels
	{
		/// How high over the top of the rail a crossing must keep its underside (m): the train's loading gauge with
		/// its margin (RailClearance)
		public const float Headroom = RailClearance.Roof + RailClearance.Margin;

		private const float Cell = 40;
		private static readonly object Gate = new object();
		private static WorldPlan _plan;
		private static float _radius;
		private static Dictionary<Vector3Int, List<(Vector3 Point, float Top)>> _hash;

		/// Indexes the plan's open line (track and viaducts) once per plan; bodyRadius is where its levels are measured
		public static void Use(WorldPlan plan, float bodyRadius)
		{
			lock (Gate)
			{
				if (_plan == plan || plan?.rails == null)
				{
					return;
				}

				Dictionary<Vector3Int, List<(Vector3, float)>> hash = new Dictionary<Vector3Int, List<(Vector3, float)>>();
				foreach (PlanRail r in plan.rails)
				{
					if (r.points == null || r.grades == null || string.IsNullOrEmpty(r.segs))
					{
						continue;
					}

					// The line as the railway lays it: the plan's curve every 5 m with its grades rounded into vertical
					// curves (RailLine.Sampled), so a crossing keeps clear of the track actually built
					RailLine line = RailLine.Sampled(r, bodyRadius);
					if (line == null)
					{
						continue;
					}

					for (int i = 0; i < line.Count; i++)
					{
						if (!RailCorridorBuilder.Open(line.Kind[i]) && !RailCorridorBuilder.Open(line.Kind[Mathf.Max(0, i - 1)]))
						{
							continue;
						}

						Vector3 p = line.Up[i] * bodyRadius;
						Vector3Int key = Vector3Int.FloorToInt(p / Cell);
						if (!hash.TryGetValue(key, out List<(Vector3, float)> list))
						{
							list = new List<(Vector3, float)>();
							hash[key] = list;
						}

						list.Add((p, bodyRadius + line.Level[i]));
					}
				}

				_radius = bodyRadius;
				_hash = hash;
				_plan = plan;
			}
		}

		/// The highest top of rail (m from the planet's centre) within reach (m, at most Cell) of a direction, or
		/// float.NegativeInfinity where no open line is near
		public static float Highest(Vector3 direction, float reach)
		{
			Dictionary<Vector3Int, List<(Vector3 Point, float Top)>> hash = _hash;
			if (hash == null)
			{
				return float.NegativeInfinity;
			}

			Vector3 p = direction.normalized * _radius;
			Vector3Int key = Vector3Int.FloorToInt(p / Cell);
			float best = float.NegativeInfinity;
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (!hash.TryGetValue(key + new Vector3Int(x, y, z), out List<(Vector3 Point, float Top)> list))
						{
							continue;
						}

						foreach ((Vector3 q, float top) in list)
						{
							if ((q - p).sqrMagnitude < reach * reach)
							{
								best = Mathf.Max(best, top);
							}
						}
					}
				}
			}

			return best;
		}
	}
}
