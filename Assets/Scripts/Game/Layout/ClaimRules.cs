using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// What may be placed on the ground, as the claims' rules see it: each placer says which of these it is placing
	[System.Flags]
	public enum Occupant : ushort
	{
		None = 0,

		/// Grass, flowers, crops and ground cover
		Plant = 1,

		/// Reeds and bank grass at the water's edge
		BankPlant = 2,
		Tree = 4,
		Rock = 8,
		Building = 16,

		/// Signposts, benches, lamps and the like
		Prop = 32,

		/// Hedges, walls and fences
		Border = 64,

		/// Lanes, streets, paths and their junctions and crossings
		Way = 128,

		/// A railway's structures standing on the ground: a viaduct's piers (RailPierSpots), an overhead line's mast footings
		RailStructure = 256,
	}

	/// One row of the rule table: what a kind of claim keeps off its core (the strip's width, the spot, the cell) and off
	/// its margin (a river's banks, a railway's margin, a town path's verges, a bridge's parapets)
	[System.Serializable]
	public struct ClaimRule
	{
		public ClaimKind kind;
		public Occupant core;
		public Occupant margin;
	}

	/// What each kind of claim keeps off its ground (Majeric, 2026-10-29: "The item placed should have a rule for
	/// excluding other content. Like a paved road doesn't have plants on top of it"). A compatibility table, like
	/// Unity's layer collision matrix: every placer asks one question, "does anything covering this spot exclude me?",
	/// of every claim covering the spot, so the order things are planned or built in makes no difference. The defaults
	/// are here; the World Layout window's claims panel edits a copy kept in the planet's layout settings, and writes it
	/// beside the plan for the game to read
	[System.Serializable]
	public class ClaimRules
	{
		public ClaimRule[] rows;

		/// The occupants the rows were written knowing (none: a table from before this was kept, which knew those up to Way):
		/// for an occupant added since, every row takes the default's say
		public Occupant known;

		/// A town way's planted verge either side (m), its margin (as LayoutEdges lays them)
		public const float TownVerge = 1;

		/// A lane crossing's deck and parapets beyond the lane each side (m), its margin
		public const float CrossingFlare = 1;

		[System.NonSerialized] private Occupant[] lookup;

		/// Set on a table that asks which claim covers a spot and nothing else (RailPierSpots'): the ground's say (GroundSay) is left out
		[System.NonSerialized] public bool claimsOnly;

		private const Occupant All = Occupant.Plant | Occupant.BankPlant | Occupant.Tree | Occupant.Rock | Occupant.Building | Occupant.Prop | Occupant.Border;

		/// What an old table knew, and what one written now knows
		private const Occupant KnownBefore = All | Occupant.Way;
		public const Occupant KnownNow = KnownBefore | Occupant.RailStructure;

		/// A railway's structures keep off ways, join tiles, rivers' channels and plots (Majeric, 2026-11-05: "You need to check if
		/// tressel pilots intersect paths")
		private const Occupant Rail = Occupant.RailStructure;
		private const Occupant Water = Occupant.Plant | Occupant.Tree | Occupant.Building | Occupant.Prop | Occupant.Border;
		private const Occupant Kept = Occupant.Tree | Occupant.Building | Occupant.Border;

		/// (known left as none: a settings asset takes its rules field from this before reading its saved rows, so a saved table
		/// without known would otherwise seem to know every occupant; the default rows say the same either way)
		public static ClaimRules Default => new ClaimRules { rows = DefaultRows() };

		/// The rows as built: paths, crossings and railways keep everything off; water keeps off what can't stand in it
		/// (bank plants and stones welcome); banks and margins keep off buildings and borders; hedges, walls and fences keep
		/// off trees and buildings (grass at their foot is fine); plots keep off plants, trees and rocks. A lake keeps
		/// everything off its water and shore but shore plants, ways too: otherwise only what a way can't pass keeps it off,
		/// as ways cross the rest
		public static ClaimRule[] DefaultRows()
		{
			return new[]
			{
				Row(ClaimKind.River, Water | Rail, Occupant.Building | Occupant.Border),
				Row(ClaimKind.MainLine, All, Occupant.Tree | Occupant.Rock | Occupant.Building | Occupant.Border),
				Row(ClaimKind.BranchLine, All, Occupant.Tree | Occupant.Rock | Occupant.Building | Occupant.Border),
				Row(ClaimKind.Settlement, Occupant.None),
				Row(ClaimKind.Lake, All & ~Occupant.BankPlant | Occupant.Way),
				Row(ClaimKind.Landmark, Kept),
				Row(ClaimKind.AncientSite, Kept),
				Row(ClaimKind.Bridge, All),
				Row(ClaimKind.GradeCrossing, All),
				Row(ClaimKind.Confluence, Water),
				Row(ClaimKind.Junction, All),
				Row(ClaimKind.Lane, All | Rail),
				Row(ClaimKind.Hedge, Occupant.Tree | Occupant.Building),
				Row(ClaimKind.Wall, Occupant.Tree | Occupant.Building),
				Row(ClaimKind.Fence, Occupant.Tree | Occupant.Building),
				Row(ClaimKind.LaneCrossing, All | Rail, All),
				Row(ClaimKind.Station, Occupant.Tree | Occupant.Rock),
				Row(ClaimKind.Spring, Water),
				Row(ClaimKind.TownPath, All | Rail, Occupant.BankPlant | Occupant.Tree | Occupant.Rock | Occupant.Building | Occupant.Border),
				Row(ClaimKind.Plot, Occupant.Plant | Occupant.BankPlant | Occupant.Tree | Occupant.Rock | Rail),
				Row(ClaimKind.ElevatorSite, All | Occupant.Way),
				Row(ClaimKind.LandingPad, All | Occupant.Way),
				Row(ClaimKind.RailPortal, All | Occupant.Way),
				Row(ClaimKind.JoinTile, All | Rail),
				Row(ClaimKind.Spine, All | Occupant.Way | Rail, Occupant.Tree | Occupant.Rock | Occupant.Building | Occupant.Border),
			};
		}

		private static ClaimRule Row(ClaimKind kind, Occupant core, Occupant margin = Occupant.None) => new ClaimRule { kind = kind, core = core, margin = margin };

		/// What a kind of claim keeps off its core or its margin: this table's row, or the default row for a kind it lacks
		public Occupant Excluded(ClaimKind kind, bool margin)
		{
			Occupant[] table = lookup ??= Build();
			int i = (int)kind * 2 + (margin ? 1 : 0);
			return i < table.Length ? table[i] : Occupant.None;
		}

		public bool Excludes(ClaimKind kind, bool margin, Occupant who) => (Excluded(kind, margin) & who) != 0;

		/// Call after the rows change, so the next question reads them
		public void Changed() => lookup = null;

		private Occupant[] Build()
		{
			int kinds = 0;
			foreach (ClaimKind kind in System.Enum.GetValues(typeof(ClaimKind)))
			{
				kinds = Mathf.Max(kinds, (int)kind + 1);
			}
			Occupant[] table = new Occupant[kinds * 2];
			foreach (ClaimRule row in DefaultRows())
			{
				table[(int)row.kind * 2] = row.core;
				table[(int)row.kind * 2 + 1] = row.margin;
			}
			// This table's rows over the defaults, for the occupants it knew
			Occupant knew = known == Occupant.None ? KnownBefore : known;
			foreach (ClaimRule row in rows ?? new ClaimRule[0])
			{
				if ((int)row.kind < kinds)
				{
					table[(int)row.kind * 2] = row.core & knew | table[(int)row.kind * 2] & ~knew;
					table[(int)row.kind * 2 + 1] = row.margin & knew | table[(int)row.kind * 2 + 1] & ~knew;
				}
			}
			return table;
		}

		/// Every kind's row, the defaults filling any this table lacks, in the kinds' order (for the window)
		public ClaimRule[] Complete()
		{
			List<ClaimRule> all = new List<ClaimRule>();
			foreach (ClaimKind kind in System.Enum.GetValues(typeof(ClaimKind)))
			{
				if (kind != ClaimKind.None)
				{
					all.Add(Row(kind, Excluded(kind, false), Excluded(kind, true)));
				}
			}
			return all.ToArray();
		}

		/// Where the game reads a planet's rules (beside its cell plans)
		public static string PathFor(string body) => GameAssets.Data($"Assets/Generated/Layout/{body} Claim Rules.json");

		public void Save(string body) => System.IO.File.WriteAllText(PathFor(body), JsonUtility.ToJson(new ClaimRules { rows = Complete(), known = KnownNow }, true));

		/// A planet's rules as last written by the World Layout window, or the defaults
		public static ClaimRules Load(string body)
		{
			string path = PathFor(body);
			if (!System.IO.File.Exists(path))
			{
				return Default;
			}
			try
			{
				return JsonUtility.FromJson<ClaimRules>(System.IO.File.ReadAllText(path)) ?? Default;
			}
			catch (System.Exception e)
			{
				Debug.LogWarning($"Claim rules: couldn't read {path} ({e.Message}); using the defaults");
				return Default;
			}
		}

		/// How far a railway's bed and earthworks reach on a point's side of its line: a cutting on a hillside claims the hill,
		/// not as much of the valley too
		private static float Earthworks(CellPiece piece, int i, float along, Vector2 local)
		{
			Vector2 at = piece.points[i], forward = piece.points[i + 1] - at;
			float[] sides = forward.x * (local.y - at.y) - forward.y * (local.x - at.x) > 0 ? piece.editOver : piece.editUnder;
			return Mathf.Lerp(piece.editHalf[i] + sides[i], piece.editHalf[i + 1] + sides[i + 1], along);
		}

		/// Whether anything covering a point of a cell (in its frame) keeps this occupant off, asked of the cell's plan:
		/// the whole cell's claim, its rivers' and railways' strips, its spots, its lanes, the lanes' crossings and
		/// junctions, the town's paths and their junctions, and its plots. Every claim covering the point is asked, not
		/// just the first; then the ground itself is asked, for what people build (GroundSay). Allocates nothing
		public bool Allows(CellPlan plan, Vector2 local, Occupant who)
		{
			if (plan.settlement >= 0 && Excludes(ClaimKind.Settlement, false, who) || plan.station && Excludes(ClaimKind.Station, false, who))
			{
				return false;
			}
			foreach (CellPiece piece in plan.pieces)
			{
				bool railway = WorldCorridors.IsRailway(piece.kind);
				Occupant core = Excluded(piece.kind, false);
				Occupant margin = Excluded(piece.kind, true);
				if (((core | margin) & who) == 0)
				{
					continue;
				}
				for (int i = 0; i < piece.points.Length - 1; i++)
				{
					float distance = Distance(local, piece.points[i], piece.points[i + 1], out float along);
					// A railway with its ground edit claims its bed and earthworks (as WorldClaims does), nothing more
					bool edited = railway && piece.editHalf != null && piece.editSides != null;
					float half = edited
						? Earthworks(piece, i, along, local)
						: Mathf.Lerp(piece.widths[i], piece.widths[i + 1], along) / 2;
					float beyond = edited ? 0 : piece.margin;
					if (distance <= half && (core & who) != 0 || distance <= half + beyond && distance > half && (margin & who) != 0)
					{
						return false;
					}
				}
			}
			if (!TilesAllow(plan, local, who))
			{
				return false;
			}
			foreach (CellSpot spot in plan.spots)
			{
				if ((spot.centre - local).sqrMagnitude <= spot.radius * spot.radius && Excludes(spot.kind, false, who))
				{
					return false;
				}
			}
			float lane = plan.laneWidth > 0 ? plan.laneWidth : 4;
			int count = plan.corners.Length;
			if (Excludes(ClaimKind.Lane, false, who))
			{
				for (int k = 0; k < count; k++)
				{
					if (plan.edges[k] == EdgeKind.Lane && Distance(local, plan.NodeAt(k), plan.NodeAt((k + 1) % count), out float _) <= lane / 2)
					{
						return false;
					}
				}
			}
			foreach (CellCrossing crossing in plan.crossings)
			{
				if (crossing.kind == LaneCrossing.Refused)
				{
					continue;
				}
				Vector2 reach = crossing.along * (crossing.span / 2);
				float distance = Distance(local, crossing.centre - reach, crossing.centre + reach, out float _);
				if (distance <= lane / 2 && Excludes(ClaimKind.LaneCrossing, false, who) ||
				    distance <= lane / 2 + CrossingFlare && Excludes(ClaimKind.LaneCrossing, true, who))
				{
					return false;
				}
			}
			foreach (CellJunction junction in plan.junctions)
			{
				if (Excludes(junction.paved ? ClaimKind.TownPath : ClaimKind.Lane, false, who) && InFan(junction.points, local))
				{
					return false;
				}
			}
			foreach (CellPath path in plan.paths)
			{
				float distance = Distance(local, path.a, path.b, out float _);
				if (distance <= path.width / 2 && Excludes(ClaimKind.TownPath, false, who) ||
				    distance <= path.width / 2 + TownVerge && Excludes(ClaimKind.TownPath, true, who))
				{
					return false;
				}
			}
			if (Excludes(ClaimKind.Plot, false, who))
			{
				foreach (CellPlot plot in plan.plots)
				{
					if (WorldStreets.Inside(plot.corners, local))
					{
						return false;
					}
				}
			}
			// The claims passed: the ground's own say, for what people build (too steep, or under the water)
			return claimsOnly || GroundSay.Holds(plan, local, who);
		}

		/// Whether the join tiles reaching a cell leave a point free for this occupant
		public bool TilesAllow(CellPlan plan, Vector2 local, Occupant who)
		{
			if (!Excludes(ClaimKind.JoinTile, false, who))
			{
				return true;
			}
			foreach (CellTile tile in plan.tiles)
			{
				if ((plan.ToLocal(tile.at) - local).sqrMagnitude <= tile.clear * tile.clear)
				{
					return false;
				}
			}
			return true;
		}

		/// The same for a point of the planet (any point along its line from the planet's centre)
		public bool Allows(CellPlan plan, Vector3 point, Occupant who) => Allows(plan, plan.ToLocal(point), who);

		/// The distance from a point to a segment, and how far along it the nearest point is (0 .. 1)
		public static float Distance(Vector2 p, Vector2 a, Vector2 b, out float along)
		{
			Vector2 ab = b - a;
			along = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
			return (a + ab * along - p).magnitude;
		}

		/// Whether a point is inside a fan: its first point the hub, the rest the outline round it
		private static bool InFan(Vector2[] points, Vector2 p)
		{
			int n = points.Length;
			for (int i = 1; i < n; i++)
			{
				Vector2 a = points[0], b = points[i], c = points[i == n - 1 ? 1 : i + 1];
				float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
				bool negative = d1 < 0 || d2 < 0 || d3 < 0;
				bool positive = d1 > 0 || d2 > 0 || d3 > 0;
				if (!(negative && positive) && Mathf.Abs(Cross(b - a, c - a)) > 1e-6f)
				{
					return true;
				}
			}
			return false;
		}

		private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
	}
}
