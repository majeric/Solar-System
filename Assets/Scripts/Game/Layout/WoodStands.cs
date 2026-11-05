using System;
using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A plant a wood's cell holds, in the cell's frame
	public struct WoodPlant
	{
		public string model;
		public Vector2 at;
		public float height;
		public float yaw;

		/// Whether a walker is stopped by it (a tree; a coppice stool or a shrub is pushed through)
		public bool solid;

		/// The ground under it (m from the planet's centre), where the planner read it; 0: from the cell's lattice
		public float metres;
	}

	/// The ground a wooded cell is planned on: a lattice of points over it, read from the planet's heights
	public class WoodGround
	{
		/// How far apart the lattice's points are (m)
		public const float Step = 4;

		private Vector2 origin;
		private int width, height;
		private int[] index;

		/// Each lattice point inside the cell, in the cell's frame
		public readonly List<Vector2> Points = new List<Vector2>();

		/// Each point's height above the planet's centre (m), once read
		public float[] Metres;

		public static WoodGround Over(CellPlan plan)
		{
			Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			WoodGround ground = new WoodGround { origin = low };
			ground.width = Mathf.CeilToInt((high.x - low.x) / Step) + 1;
			ground.height = Mathf.CeilToInt((high.y - low.y) / Step) + 1;
			ground.index = new int[ground.width * ground.height];
			for (int y = 0; y < ground.height; y++)
			{
				for (int x = 0; x < ground.width; x++)
				{
					Vector2 p = low + new Vector2(x, y) * Step;
					bool inside = WorldStreets.Inside(plan.corners, p);
					ground.index[x + y * ground.width] = inside ? ground.Points.Count : -1;
					if (inside)
					{
						ground.Points.Add(p);
					}
				}
			}
			return ground;
		}

		/// The height at a point, from the nearest lattice point; NaN outside the cell
		public float At(Vector2 p)
		{
			int x = Mathf.RoundToInt((p.x - origin.x) / Step), y = Mathf.RoundToInt((p.y - origin.y) / Step);
			if (x < 0 || y < 0 || x >= width || y >= height || index[x + y * width] < 0)
			{
				return float.NaN;
			}
			return Metres[index[x + y * width]];
		}

		/// The height at a point, blended from the lattice points round it that the cell holds
		public float Between(Vector2 p)
		{
			float across = (p.x - origin.x) / Step, up = (p.y - origin.y) / Step;
			int x = Mathf.FloorToInt(across), y = Mathf.FloorToInt(up);
			across -= x;
			up -= y;
			float sum = 0, weight = 0;
			for (int dy = 0; dy <= 1; dy++)
			{
				for (int dx = 0; dx <= 1; dx++)
				{
					int ix = x + dx, iy = y + dy;
					if (ix >= 0 && iy >= 0 && ix < width && iy < height && index[ix + iy * width] >= 0)
					{
						float share = (dx == 0 ? 1 - across : across) * (dy == 0 ? 1 - up : up);
						sum += share * Metres[index[ix + iy * width]];
						weight += share;
					}
				}
			}
			return weight > 0 ? sum / weight : At(p);
		}

		/// The ground's slope at a point (rise over run), from the points either side
		public float Slope(Vector2 p)
		{
			float here = At(p);
			float dx = Difference(here, At(p + Vector2.right * Step), At(p - Vector2.right * Step));
			float dy = Difference(here, At(p + Vector2.up * Step), At(p - Vector2.up * Step));
			return Mathf.Sqrt(dx * dx + dy * dy);
		}

		private static float Difference(float here, float up, float down)
		{
			if (float.IsNaN(up))
			{
				return float.IsNaN(down) ? 0 : (here - down) / Step;
			}
			return float.IsNaN(down) ? (up - here) / Step : (up - down) / (2 * Step);
		}

		/// Downhill across the whole cell, unnormalised: only its direction is wanted
		public Vector2 Downhill()
		{
			float mean = 0;
			foreach (float metres in Metres)
			{
				mean += metres;
			}
			mean /= Mathf.Max(1, Metres.Length);
			Vector2 sum = Vector2.zero;
			for (int i = 0; i < Points.Count; i++)
			{
				sum += Points[i] * (mean - Metres[i]);
			}
			return sum / Mathf.Max(1, Points.Count);
		}
	}

	/// Plans one wooded cell's plants, the same every visit, in the plan's three steps (docs/cells/woodland.html): Kerr's
	/// seeding on a lattice gives the grouping, each stand's smooth outline along the contour and the ride cut through it
	/// give the tending, and thinning to the species' spacing gives the even, managed stand. Everything asks the claim
	/// rules, trunk and crown, before it stands. Pure arithmetic, for a worker
	public static class WoodStands
	{
		/// The steepest ground a tree stands on (rise over run: 45 degrees), read under the tree: the woods are on hills,
		/// and the cells' own figures are whole-cell ones
		public const float SteepestTree = 1;

		/// Kept off the cell's lanes and hedges (m), so a crown stands clear of the hedge line 6 m in
		public const float EdgeMargin = 9;

		/// How wide the tended band at a stand's edge is (m), where trees stand shorter, and how short at the very edge
		private const float EdgeBand = 12;
		public const float EdgeTree = 0.6f;

		/// The share of cells with a hero, among recipes that have one
		private const float HeroChance = 0.14f;

		/// How much of a cell deep in a large wood is trees (Majeric's answer 12)
		private const float DeepLeast = 0.3f, DeepMost = 0.5f;

		/// Height above the sea the trees keep (m); a shoreline's stand comes nearly to the water
		public const float DrySea = 1.5f, ShoreSea = 0.2f;

		private const float GladeRadius = 19, RingRadius = 20, CrownOfTree = 3;

		/// A woodland path's points along its ride (m), and how far it runs on past its stand's ends, out through the gap in
		/// the tended edge (m)
		private const float PathStep = 2, PathPast = 6;

		/// How far a plant's trunk keeps from a woodland path's middle (m): the path's half and a trunk's room
		private const float PathClear = 2.5f;

		private struct Stand
		{
			public Vector2 centre, along;
			public float length, depth, age;
		}

		public static float Hash(int cell, int salt, int index = 0) => GeoRandom.Value(cell, salt, index);

		/// The plants of a cell. wooded: how many of its neighbours are wooded. half: the wild's half measure of the recipe.
		/// paths, if given, takes the woodland path down each stand's ride, a line of points in the cell's frame
		public static List<WoodPlant> Plan(CellPlan plan, WoodGround ground, WoodRecipe recipe, ClaimRules rules, float seaRadius, int wooded, int neighbours, float half = 1,
			List<List<Vector2>> paths = null)
		{
			List<WoodPlant> plants = new List<WoodPlant>();
			if (ground.Points.Count == 0)
			{
				return plants;
			}
			EnergyGardens.Gather(plan);
			bool deep = wooded == neighbours && neighbours > 0;
			float share = recipe.share * half;
			if (deep)
			{
				share = Mathf.Max(share, Mathf.Lerp(DeepLeast, DeepMost, Hash(plan.cell, 11)) * half);
			}
			Vector2 downhill = ground.Downhill();
			Vector2 contour = downhill.sqrMagnitude > 1e-4f ? new Vector2(-downhill.y, downhill.x).normalized : Angle(Hash(plan.cell, 12) * 360);
			float sea = seaRadius + (recipe.shoreline ? ShoreSea : DrySea);

			bool Fertile(Vector2 p)
			{
				float height = ground.At(p);
				return !float.IsNaN(height) && height > sea && OffEdges(plan, p, deep) && ground.Slope(p) < SteepestTree && Clear(plan, p, rules);
			}

			if (recipe.seedRadius > 0)
			{
				EnergyPlanter.Plant(plants, plan, ground, recipe, rules, Fertile);
				return plants;
			}

			// The stands: laid along the contour on the best of a few spots
			List<Stand> stands = new List<Stand>();
			float standArea = share * Area(plan.corners) / recipe.stands * 4 / Mathf.PI;
			for (int s = 0; s < recipe.stands; s++)
			{
				stands.Add(PlaceStand(plan, ground, recipe, stands, contour, standArea, s, Fertile));
			}

			// A hero: only some cells, and any cell the plan names for an old tree
			Vector2 heroAt = stands[0].centre;
			WoodHero hero = Hash(plan.cell, 13) < HeroChance && Clear(plan, heroAt, rules) ? recipe.hero : WoodHero.None;
			foreach (CellSpecial special in plan.specials)
			{
				if (special.kind == SpecialKind.AncientTree || special.kind == SpecialKind.GreatTree)
				{
					hero = recipe.hero == WoodHero.None ? WoodHero.GreatTree : recipe.hero;
					heroAt = special.at;
				}
			}

			// Kerr's seeding over the lattice points in a stand, clear of its ride and any glade
			List<Vector2> lattice = new List<Vector2>();
			List<float> depths = new List<float>();
			foreach (Vector2 p in ground.Points)
			{
				float depth = Depth(stands, p, recipe, plan.cell, out bool onRide);
				bool glade = hero != WoodHero.None && (p - heroAt).sqrMagnitude < GladeRadius * GladeRadius;
				if (depth > 0 && !onRide && !glade && Fertile(p))
				{
					lattice.Add(p);
					depths.Add(depth);
				}
			}
			if (lattice.Count > 0)
			{
				Vector3[] cells = new Vector3[lattice.Count];
				bool[] canGrow = new bool[lattice.Count];
				for (int i = 0; i < cells.Length; i++)
				{
					cells[i] = new Vector3(lattice[i].x, 0, lattice[i].y);
					canGrow[i] = true;
				}
				int[] rounds = KerrSeedingNode.Grow(cells, canGrow, 3 + lattice.Count / 60, 14, 0.35f, 0.2f, recipe.fill, 40, plan.cell, out int _, out float _);
				Thin(plants, plan, rules, lattice, depths, rounds, stands, recipe);
			}
			Edge(plants, plan.cell, stands, recipe, Fertile);
			paths ??= new List<List<Vector2>>();
			if (recipe.ride > 0)
			{
				// (on ground the trees could stand on, but for its slope: a path may climb)
				bool Walkable(Vector2 p)
				{
					float height = ground.At(p);
					return !float.IsNaN(height) && height > sea && OffEdges(plan, p, deep) && Clear(plan, p, rules);
				}
				for (int s = 0; s < stands.Count; s++)
				{
					WoodlandPath(paths, stands[s], s, Walkable);
				}
			}
			Floor(plants, plan.cell, recipe, Fertile);
			Field(plants, plan.cell, ground, stands, recipe, Fertile);
			Hero(plants, plan, hero, heroAt, contour, recipe, rules);
			// (the paths kept clear of every plant: the edge's belt, a neighbouring stand's trees and the field's stand over them)
			if (paths.Count > 0)
			{
				plants.RemoveAll(plant => OnPath(paths, plant.at));
			}
			return plants;
		}

		private static bool OnPath(List<List<Vector2>> paths, Vector2 at)
		{
			foreach (List<Vector2> path in paths)
			{
				for (int i = 0; i + 1 < path.Count; i++)
				{
					if (ClaimRules.Distance(at, path[i], path[i + 1], out float _) < PathClear)
					{
						return true;
					}
				}
			}
			return false;
		}

		/// The woodland path down a stand's ride (docs/world-plan.md, the path types: "Woodland path and ride"): along the ride's
		/// own wobble (Depth), from past one end of the stand to past the other, out through the gaps the tended edge leaves for it,
		/// in pieces where it can't be walked
		private static void WoodlandPath(List<List<Vector2>> paths, Stand stand, int index, Func<Vector2, bool> walkable)
		{
			Vector2 across = new Vector2(-stand.along.y, stand.along.x);
			float reach = stand.length / 2 + PathPast;
			List<Vector2> piece = new List<Vector2>();
			for (float u = -reach; u <= reach + 0.01f; u += PathStep)
			{
				Vector2 p = stand.centre + stand.along * u + across * (3 * Mathf.Sin(u * 0.04f + index));
				if (walkable(p))
				{
					piece.Add(p);
					continue;
				}
				if (piece.Count >= 3)
				{
					paths.Add(piece);
				}
				piece = new List<Vector2>();
			}
			if (piece.Count >= 3)
			{
				paths.Add(piece);
			}
		}

		private static float Area(Vector2[] polygon)
		{
			float sum = 0;
			for (int k = 0; k < polygon.Length; k++)
			{
				Vector2 a = polygon[k], b = polygon[(k + 1) % polygon.Length];
				sum += a.x * b.y - b.x * a.y;
			}
			return Mathf.Abs(sum) / 2;
		}

		private static Vector2 Angle(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

		private static Vector2 Rotate(Vector2 v, float degrees)
		{
			float c = Mathf.Cos(degrees * Mathf.Deg2Rad), s = Mathf.Sin(degrees * Mathf.Deg2Rad);
			return new Vector2(c * v.x - s * v.y, s * v.x + c * v.y);
		}

		/// Whether a point keeps off the cell's edges: lanes, hedges and walls by a crown's width; a plain edge deep in a
		/// wood hardly at all, so the wood runs on across it
		private static bool OffEdges(CellPlan plan, Vector2 p, bool deep)
		{
			for (int k = 0; k < plan.corners.Length; k++)
			{
				float keep = deep && plan.edges[k] == EdgeKind.None ? 2 : EdgeMargin;
				if (ClaimRules.Distance(p, plan.corners[k], plan.corners[(k + 1) % plan.corners.Length], out float _) < keep)
				{
					return false;
				}
			}
			return true;
		}

		/// The rule table, asked for the trunk and round the crown
		public static bool Clear(CellPlan plan, Vector2 p, ClaimRules rules)
		{
			if (!rules.Allows(plan, p, Occupant.Tree) || !EnergyGardens.ClearOfParts(plan, p))
			{
				return false;
			}
			for (int k = 0; k < 4; k++)
			{
				if (!rules.Allows(plan, p + Angle(45 + 90 * k) * CrownOfTree, Occupant.Tree))
				{
					return false;
				}
			}
			return true;
		}

		/// The same where a wood runs across cells, and the one check for it: the cell's own answer, then each crown point past
		/// its edge asked of the cell that holds it, claims and Energy garden parts alike. around: the planted cells beside this
		/// one. A point in none of those is in a cell that refuses, and no plant reaches into that
		public static bool ClearAcross(CellPlan plan, Vector2 p, ClaimRules rules, List<CellPlan> around)
		{
			if (!Clear(plan, p, rules))
			{
				return false;
			}
			for (int k = 0; k < 4; k++)
			{
				Vector2 crown = p + Angle(45 + 90 * k) * CrownOfTree;
				if (WorldStreets.Inside(plan.corners, crown))
				{
					continue;
				}
				Vector3 point = plan.ToWorld(crown);
				CellPlan holder = around.Find(other => WorldStreets.Inside(other.corners, other.ToLocal(point)));
				if (holder == null || !rules.Allows(holder, holder.ToLocal(point), Occupant.Tree) || !EnergyGardens.ClearOfParts(holder, holder.ToLocal(point)))
				{
					return false;
				}
			}
			return true;
		}

		/// The best of a few spots for a stand: most of it on ground that can grow, clear of the stands before; a
		/// shoreline's stand wants the lowest ground
		private static Stand PlaceStand(CellPlan plan, WoodGround ground, WoodRecipe recipe, List<Stand> others, Vector2 contour, float area, int number, Func<Vector2, bool> fertile)
		{
			const int Tries = 14;
			float length = Mathf.Sqrt(area * recipe.aspect), depth = Mathf.Sqrt(area / recipe.aspect);
			float low = float.PositiveInfinity, high = float.NegativeInfinity;
			foreach (float metres in ground.Metres)
			{
				low = Mathf.Min(low, metres);
				high = Mathf.Max(high, metres);
			}
			Stand best = default;
			float bestScore = float.NegativeInfinity;
			for (int t = 0; t < Tries; t++)
			{
				Vector2 centre = ground.Points[(int)(Hash(plan.cell, 20 + number, t) * ground.Points.Count) % ground.Points.Count];
				Vector2 along = Rotate(contour, (Hash(plan.cell, 40 + number, t) - 0.5f) * 30);
				Vector2 across = new Vector2(-along.y, along.x);
				float score = 0;
				for (int u = -3; u <= 3; u++)
				{
					for (int v = -2; v <= 2; v++)
					{
						if (fertile(centre + along * (u / 3f * length / 2) + across * (v / 2f * depth / 2)))
						{
							score++;
						}
					}
				}
				foreach (Stand other in others)
				{
					score -= Mathf.Max(0, (other.depth + depth) * 0.8f - (other.centre - centre).magnitude);
				}
				if (recipe.shoreline)
				{
					score -= 70 * Mathf.InverseLerp(low, high, ground.At(centre));
				}
				if (score > bestScore)
				{
					bestScore = score;
					best = new Stand
					{
						centre = centre, along = along, length = length, depth = depth, age = recipe.ages ? (number == 0 ? 1 : 0.55f + 0.2f * Hash(plan.cell, 61, number)) : 1,
					};
				}
			}
			return best;
		}

		/// How far in from its stand's outline a point lies (m; 0 outside), and whether it is on the stand's ride
		private static float Depth(List<Stand> stands, Vector2 p, WoodRecipe recipe, int cell, out bool onRide)
		{
			float best = 0;
			onRide = false;
			for (int s = 0; s < stands.Count; s++)
			{
				Stand stand = stands[s];
				Vector2 d = p - stand.centre;
				float u = Vector2.Dot(d, stand.along), v = Vector2.Dot(d, new Vector2(-stand.along.y, stand.along.x));
				float x = Mathf.Abs(u) / (stand.length / 2), y = Mathf.Abs(v) / (stand.depth / 2);
				float field = Mathf.Pow(Mathf.Pow(x, recipe.squareness) + Mathf.Pow(y, recipe.squareness), 1 / recipe.squareness);
				// A long gentle wobble, so an outline looks walked rather than drawn with compasses
				field += 0.08f * Mathf.Sin(Mathf.Atan2(y, x) * 5 + s + cell);
				float depth = (1 - field) * Mathf.Min(stand.length, stand.depth) / 2;
				if (depth > best)
				{
					best = depth;
					onRide = recipe.ride > 0 && Mathf.Abs(v - 3 * Mathf.Sin(u * 0.04f + s)) < recipe.ride / 2;
				}
			}
			return best;
		}

		private static WoodSpecies Pick(WoodSpecies[] species, float chance)
		{
			float total = 0;
			foreach (WoodSpecies one in species)
			{
				total += one.weight;
			}
			chance *= total;
			foreach (WoodSpecies one in species)
			{
				chance -= one.weight;
				if (chance <= 0)
				{
					return one;
				}
			}
			return species[species.Length - 1];
		}

		public static void Add(List<WoodPlant> plants, int cell, int number, WoodSpecies[] species, Vector2 at, float scale, bool solid)
		{
			WoodSpecies one = Pick(species, Hash(cell, 70, number));
			plants.Add(new WoodPlant
			{
				model = one.models[(int)(Hash(cell, 71, number) * one.models.Length) % one.models.Length], at = at,
				height = Mathf.Lerp(one.low, one.high, Hash(cell, 72, number)) * scale, yaw = Hash(cell, 73, number) * 360, solid = solid,
			});
		}

		/// Thinning: the oldest seedlings first, each kept only if the spacing round it is free. What's left is an even,
		/// managed stand in Kerr's groups, the trees near the edge standing shorter
		private static void Thin(List<WoodPlant> plants, CellPlan plan, ClaimRules rules, List<Vector2> lattice, List<float> depths, int[] rounds, List<Stand> stands, WoodRecipe recipe)
		{
			int cell = plan.cell;
			List<int> order = new List<int>();
			for (int i = 0; i < lattice.Count; i++)
			{
				if (rounds[i] >= 0)
				{
					order.Add(i);
				}
			}
			order.Sort((a, b) => rounds[a] != rounds[b] ? rounds[a].CompareTo(rounds[b]) : a.CompareTo(b));
			List<Vector2> kept = new List<Vector2>();
			float gap = recipe.spacing * recipe.spacing;
			foreach (int i in order)
			{
				Vector2 at = lattice[i] + new Vector2(Hash(cell, 80, i) - 0.5f, Hash(cell, 81, i) - 0.5f) * (WoodGround.Step * 0.7f);
				if (!rules.Allows(plan, at, Occupant.Tree))
				{
					at = lattice[i];
				}
				bool free = true;
				foreach (Vector2 other in kept)
				{
					free &= (other - at).sqrMagnitude >= gap;
				}
				if (!free)
				{
					continue;
				}
				kept.Add(at);
				if (recipe.standards != null && Hash(cell, 82, i) < recipe.standardShare)
				{
					Add(plants, cell, i + 5000, recipe.standards, at, 1, true);
				}
				else
				{
					float scale = recipe.ages ? NearestAge(stands, at) : Mathf.Lerp(EdgeTree, 1, Mathf.Clamp01(depths[i] / EdgeBand));
					Add(plants, cell, i, recipe.trees, at, scale, recipe.standards == null);
				}
			}
		}

		private static float NearestAge(List<Stand> stands, Vector2 at)
		{
			float best = float.PositiveInfinity, age = 1;
			foreach (Stand stand in stands)
			{
				float d = (stand.centre - at).sqrMagnitude;
				if (d < best)
				{
					best = d;
					age = stand.age;
				}
			}
			return age;
		}

		/// The tended edge: a belt of shrubs walked round each stand's outline, with a gap where its ride comes out
		private static void Edge(List<WoodPlant> plants, int cell, List<Stand> stands, WoodRecipe recipe, Func<Vector2, bool> fertile)
		{
			if (recipe.edge == null)
			{
				return;
			}
			float power = 2 / recipe.squareness;
			for (int s = 0; s < stands.Count; s++)
			{
				Stand stand = stands[s];
				Vector2 across = new Vector2(-stand.along.y, stand.along.x);
				int count = Mathf.CeilToInt(Mathf.PI * (stand.length + stand.depth) / 2 / recipe.edgeSpacing);
				for (int k = 0; k < count; k++)
				{
					float angle = (k + 0.4f * Hash(cell, 90 + s, k)) / count * 2 * Mathf.PI;
					float c = Mathf.Cos(angle), n = Mathf.Sin(angle);
					float x = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power), y = Mathf.Sign(n) * Mathf.Pow(Mathf.Abs(n), power);
					Vector2 at = stand.centre + stand.along * (x * (stand.length / 2 + 1.5f)) + across * (y * (stand.depth / 2 + 1.5f));
					bool rideEnd = recipe.ride > 0 && Mathf.Abs(y * stand.depth / 2) < recipe.ride * 0.8f;
					if (!rideEnd && Hash(cell, 95 + s, k) < 0.8f && fertile(at))
					{
						Add(plants, cell, 9000 + s * 500 + k, recipe.edge, at, 1, false);
					}
				}
			}
		}

		/// Bushes beside the trees, where a recipe wants any; otherwise a clear swept floor
		private static void Floor(List<WoodPlant> plants, int cell, WoodRecipe recipe, Func<Vector2, bool> fertile)
		{
			if (recipe.floor == null)
			{
				return;
			}
			int trees = plants.Count;
			for (int i = 0; i < trees; i++)
			{
				if (Hash(cell, 100, i) * recipe.floorEvery >= 1)
				{
					continue;
				}
				Vector2 at = plants[i].at + Angle(Hash(cell, 101, i) * 360) * (2 + 2 * Hash(cell, 102, i));
				if (fertile(at))
				{
					Add(plants, cell, 13000 + i, recipe.floor, at, 1, false);
				}
			}
		}

		/// Single trees standing out in the open round the stand
		private static void Field(List<WoodPlant> plants, int cell, WoodGround ground, List<Stand> stands, WoodRecipe recipe, Func<Vector2, bool> fertile)
		{
			int placed = 0;
			for (int k = 0; k < recipe.fieldTrees * 4 && placed < recipe.fieldTrees; k++)
			{
				Vector2 at = ground.Points[(int)(Hash(cell, 110, k) * ground.Points.Count) % ground.Points.Count];
				if (Depth(stands, at, recipe, cell, out bool _) <= 0 && fertile(at))
				{
					Add(plants, cell, 15000 + k, recipe.trees, at, 1.1f, true);
					placed++;
				}
			}
		}

		/// The hero, if the cell has one. A great tree stands in the glade Plan left for it
		private static void Hero(List<WoodPlant> plants, CellPlan plan, WoodHero hero, Vector2 at, Vector2 contour, WoodRecipe recipe, ClaimRules rules)
		{
			WoodSpecies[] trees = recipe.standards ?? recipe.trees;
			switch (hero)
			{
				case WoodHero.GreatTree:
					WoodSpecies one = Pick(trees, 0.1f);
					plants.Add(new WoodPlant { model = one.models[0], at = at, height = one.high * 1.9f, yaw = Hash(plan.cell, 120) * 360, solid = true });
					break;
				case WoodHero.RingClump:
					for (int k = 0; k < 13; k++)
					{
						Vector2 p = at + Angle(k * 360f / 13) * RingRadius;
						if (rules.Allows(plan, p, Occupant.Tree) && WorldStreets.Inside(plan.corners, p))
						{
							Add(plants, plan.cell, 16000 + k, trees, p, 1.05f, true);
						}
					}
					break;
				case WoodHero.Avenue:
					WoodSpecies[] tall = { new WoodSpecies(1, 13, 16, "WildTree_ItalianCypress_1", "WildTree_ItalianCypress_2") };
					Vector2 across = new Vector2(-contour.y, contour.x);
					for (int k = -5; k <= 5; k++)
					{
						foreach (int side in new[] { -1, 1 })
						{
							Vector2 p = at + contour * (k * 9f) + across * (side * 5f);
							if (rules.Allows(plan, p, Occupant.Tree) && WorldStreets.Inside(plan.corners, p))
							{
								Add(plants, plan.cell, 16100 + k * 2 + side, tall, p, 1, true);
							}
						}
					}
					break;
			}
		}
	}
}
