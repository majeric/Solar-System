using System.Collections.Generic;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// A river's course, smoothed: where each station stands (a direction from the planet's middle), its bed's height
	/// and half width (m), and how far along it is (m)
	public class RiverCourse
	{
		public Vector3[] directions;
		public float[] bed;
		public float[] half;
		public float[] along;
	}

	/// A building of a village, a town or a city as the cell's plan has it, standing on its plot
	public class PlannedBuilding
	{
		public int cell;
		public CellFeature feature;
		public bool village;

		/// Where its foot's middle stands, in the body's metres, and how it is turned
		public Vector3 at, forward, up;
	}

	/// The shapes of a world's ground, read from what the layout has already planned for it: the rivers' courses and
	/// beds (the ground edits' lines) and the settlements' buildings (the cells' plans, completed as the game
	/// completes them). Nothing here plans anything anew.
	public static class GroundShapes
	{
		/// A river's stations are this far apart (m)
		private const float Spacing = 4;

		/// The rivers as channels in the recipe, and their courses for the water
		public static List<RiverCourse> Rivers(WorldGroundEdits edits, GroundRecipe recipe)
		{
			List<RiverCourse> rivers = new List<RiverCourse>();
			List<Vector3> directions = new List<Vector3>();
			List<float> beds = new List<float>(), halves = new List<float>(), alongs = new List<float>();
			foreach (LineEdit line in edits.Lines)
			{
				if (line == null || line.railway || line.points == null || line.points.Length < 2)
				{
					continue;
				}
				directions.Clear();
				beds.Clear();
				halves.Clear();
				alongs.Clear();
				int n = line.points.Length;
				float along = 0;
				for (int i = 0; i < n - 1; i++)
				{
					if (float.IsNaN(line.height[i]) || float.IsNaN(line.height[i + 1]))
					{
						continue;
					}
					Vector3 p0 = line.points[Mathf.Max(i - 1, 0)], p1 = line.points[i], p2 = line.points[i + 1], p3 = line.points[Mathf.Min(i + 2, n - 1)];
					float length = Vector3.Distance(p1, p2);
					int steps = Mathf.Max(1, Mathf.CeilToInt(length / Spacing));
					// (the last stretch's own end too)
					int last = i == n - 2 ? steps : steps - 1;
					for (int s = 0; s <= last; s++)
					{
						float t = s / (float)steps;
						directions.Add(Smooth(p0, p1, p2, p3, t).normalized);
						// The bed and the width go straight from point to point: a curve through them could rise downstream
						beds.Add(Mathf.Lerp(line.height[i], line.height[i + 1], t));
						halves.Add(Mathf.Lerp(line.half[i], line.half[i + 1], t));
						alongs.Add(along + length * t);
					}
					along += length;
				}
				if (directions.Count < 2)
				{
					continue;
				}

				RiverCourse river = new RiverCourse { directions = directions.ToArray(), bed = beds.ToArray(), half = halves.ToArray(), along = alongs.ToArray() };
				rivers.Add(river);
				for (int i = 0; i < river.directions.Length - 1; i++)
				{
					recipe.Add(new ChannelReach
					{
						a = river.directions[i] * (recipe.BaseRadius + river.bed[i]),
						b = river.directions[i + 1] * (recipe.BaseRadius + river.bed[i + 1]),
						halfA = river.half[i],
						halfB = river.half[i + 1],
						// (over a hollow the river fills, a lake, the natural ground lies under the bed: no banks there)
						banked = recipe.Heights.HeightAt(river.directions[i]) > river.bed[i] && recipe.Heights.HeightAt(river.directions[i + 1]) > river.bed[i + 1],
					});
				}
			}
			return rivers;
		}

		/// A point on the smooth curve through p1 and p2 (Catmull-Rom)
		private static Vector3 Smooth(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
		{
			float t2 = t * t, t3 = t2 * t;
			return 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
		}

		/// A cell's buildings, each on a plot added to the recipe: the plan completed as the game completes it
		/// (TownPlanner.Gather), each building's ground held level at the mean height of the natural ground under it,
		/// so as much is cut as filled. Returns the lattice boxes the new plots reach in changed.
		public static List<PlannedBuilding> Buildings(CellPlan plan, GroundRecipe recipe, HashSet<Vector3Int> changed)
		{
			List<PlannedBuilding> buildings = new List<PlannedBuilding>();
			TownPlanner.Gather(plan);
			foreach (CellFeature feature in plan.features)
			{
				if (!LayoutEdges.IsComposed(feature, out bool village))
				{
					continue;
				}
				Vector3 foot = plan.ToWorld(feature.at);
				Vector3 up = foot.normalized;
				Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
				Vector3 forward = Vector3.ProjectOnPlane(plan.ToWorld(feature.at + facing) - foot, up).normalized;
				if (forward.sqrMagnitude < 0.5f)
				{
					forward = Vector3.Cross(up, Vector3.up).normalized;
				}
				Vector3 right = Vector3.Cross(up, forward);
				float halfX = feature.size.x / 2 + GroundRecipe.Apron, halfZ = feature.size.z / 2 + GroundRecipe.Apron;

				// The mean of the natural ground over the building's foot: its middle, corners and sides
				float level = 0;
				for (int z = -1; z <= 1; z++)
				{
					for (int x = -1; x <= 1; x++)
					{
						level += recipe.Heights.HeightAt(foot + right * (x * feature.size.x / 2) + forward * (z * feature.size.z / 2));
					}
				}
				level /= 9;

				BuildingPlot plot = new BuildingPlot
				{
					centre = up * (recipe.BaseRadius + level),
					right = right,
					forward = forward,
					up = up,
					halfX = halfX,
					halfZ = halfZ,
					margin = Mathf.Clamp(Mathf.Max(feature.size.x, feature.size.z) * 0.9f, 6, 14),
				};
				recipe.Add(plot);
				float reach = new Vector2(halfX, halfZ).magnitude + plot.margin + 4;
				Vector3Int low = recipe.Box(plot.centre - Vector3.one * reach), high = recipe.Box(plot.centre + Vector3.one * reach);
				for (int z = low.z; z <= high.z; z++)
				{
					for (int y = low.y; y <= high.y; y++)
					{
						for (int x = low.x; x <= high.x; x++)
						{
							changed.Add(new Vector3Int(x, y, z));
						}
					}
				}
				buildings.Add(new PlannedBuilding { cell = plan.cell, feature = feature, village = village, at = plot.centre, forward = forward, up = up });
			}
			return buildings;
		}
	}
}
