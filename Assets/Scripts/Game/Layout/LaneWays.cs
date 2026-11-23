using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Layout
{
	/// What the rivers ask of a cell's ways, kept once worked out (docs/gc-recycling-study.md, option C): every point its
	/// lanes, paths and verges are laid along, and each junction patch as a hub and a reach, in metres from the planet's
	/// centre. A river's bed thins away round them (LayoutRivers.KeepBedOffWays), and each cell's water asked this of the
	/// cell and all its neighbours by preparing every one's edges whole (LayoutEdges.Prepare: farms, towns, planting and
	/// all) and throwing the rest away, about seven times a cell. They come from the baked plan alone, so they keep.
	/// Read only once made; safe from any thread
	public class LaneWays
	{
		public Vector3[] points;
		public (Vector3 hub, float reach)[] patches;

		private int version;

		private static readonly ConditionalWeakTable<CellPack.Reader, ConcurrentDictionary<int, LaneWays>> ByPack =
			new ConditionalWeakTable<CellPack.Reader, ConcurrentDictionary<int, LaneWays>>();

		/// Raised when cells are planned again (LiveTuning): what was kept before is worked out afresh when next asked
		private static int current;

		/// The most cells kept for a pack: past it they are all let go, and made again as they are asked
		private const int MostKept = 2048;

		public static void ForgetAll()
		{
			System.Threading.Interlocked.Increment(ref current);
		}

		public static LaneWays Of(CellPack.Reader source, int cell)
		{
			ConcurrentDictionary<int, LaneWays> kept = ByPack.GetOrCreateValue(source);
			int now = current;
			if (kept.TryGetValue(cell, out LaneWays ways) && ways.version == now)
			{
				return ways;
			}
			if (kept.Count > MostKept)
			{
				kept.Clear();
			}
			ways = Make(source, cell);
			ways.version = now;
			kept[cell] = ways;
			return ways;
		}

		private static LaneWays Make(CellPack.Reader source, int cell)
		{
			LayoutEdges.Prepared prepared = LayoutEdges.Prepare(source, cell);
			float radius = prepared.plan.seed.magnitude;
			System.Collections.Generic.List<Vector3> points = Lent<Vector3>.List();
			System.Collections.Generic.List<(Vector3 hub, float reach)> patches = Lent<(Vector3 hub, float reach)>.List();
			foreach ((string what, EdgeKind kind, int from, int count, float _) in prepared.pieces)
			{
				if (kind != EdgeKind.Lane)
				{
					continue;
				}
				if (what.Contains("unction"))
				{
					Vector3 hub = prepared.directions[from] * radius;
					float reach = 0;
					for (int i = 1; i < count; i++)
					{
						reach = Mathf.Max(reach, (prepared.directions[from + i] * radius - hub).magnitude);
					}
					patches.Add((hub, reach));
					continue;
				}
				for (int i = 0; i < count; i++)
				{
					points.Add(prepared.directions[from + i] * radius);
				}
			}
			LaneWays ways = new LaneWays { points = points.ToArray(), patches = patches.ToArray() };
			Lent<Vector3>.Give(points);
			Lent<(Vector3 hub, float reach)>.Give(patches);
			return ways;
		}
	}
}
