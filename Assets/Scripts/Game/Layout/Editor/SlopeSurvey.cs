using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// How steep a body's land is at cell scale, for its shape as it is or a trial copy with changed settings: each land
	/// cell's slope as the rise across it (its highest ground less its lowest, over its size), counted in the bands
	/// that decide its use: under 10 degrees fields, 10-20 pasture, 20-30 terraces, over 30 woods and rock. The heights
	/// come straight from the shape at the cells' seeds, corners and the points halfway out (no facets), with the
	/// sea where the game puts it for those heights. Never changes the shape asset: trials work on a copy
	public static class SlopeSurvey
	{
		public static readonly float[] Bands = { 10, 20, 30 };

		public class Result
		{
			public int Land;
			public int[] Counts = new int[4];
			public float SeaLevel;
			public float Low;
			public float High;

			public float Share(int band) => Land > 0 ? Counts[band] / (float)Land : 0;

			public override string ToString()
			{
				return $"land cells {Land:N0} (sea at {SeaLevel:F0} m, ground {Low:F0} to {High:F0} m): " +
				       $"under 10° {Share(0):P0}, 10-20° {Share(1):P0}, 20-30° {Share(2):P0}, over 30° {Share(3):P0}";
			}
		}

		/// The survey of a shape, or of a copy changed by the trial (null: the shape as it is)
		public static Result Survey(CelestialBodyShape shape, float oceanLevel, WorldCells cells, float radius, System.Action<CelestialBodyShape> trial = null)
		{
			CelestialBodyShape surveyed = shape;
			if (trial != null)
			{
				surveyed = Object.Instantiate(shape);
				trial(surveyed);
			}

			// The points: each cell's seed, its corners and the points halfway out to them
			List<Vector3> points = new List<Vector3>();
			int[] first = new int[cells.Count + 1];
			for (int c = 0; c < cells.Count; c++)
			{
				first[c] = points.Count;
				Vector3 seed = cells.Seeds[c].normalized;
				points.Add(seed);
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					Vector3 corner = cells.Corner(c, k).normalized;
					points.Add(corner);
					points.Add((seed + corner).normalized);
				}
			}
			first[cells.Count] = points.Count;

			float[] heights;
			ComputeBuffer buffer = null;
			try
			{
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				surveyed.CalculatePlannedHeights(buffer);
				ComputeHelper.CreateStructuredBuffer(ref buffer, points.ToArray());
				heights = surveyed.CalculatePlannedHeights(buffer);
			}
			finally
			{
				ComputeHelper.Release(buffer);
				surveyed.ReleaseBuffers();
				if (surveyed != shape)
				{
					Object.DestroyImmediate(surveyed);
				}
			}

			Result result = new Result { Low = float.PositiveInfinity, High = float.NegativeInfinity };
			foreach (float h in heights)
			{
				result.Low = Mathf.Min(result.Low, (h - 1) * radius);
				result.High = Mathf.Max(result.High, (h - 1) * radius);
			}
			// The game's sea: between the lowest ground and the radius by the ocean level (CelestialBodyGenerator)
			result.SeaLevel = Mathf.Lerp(result.Low, 0, oceanLevel);
			for (int c = 0; c < cells.Count; c++)
			{
				float low = float.PositiveInfinity;
				float high = float.NegativeInfinity;
				float sum = 0;
				for (int i = first[c]; i < first[c + 1]; i++)
				{
					float h = (heights[i] - 1) * radius;
					low = Mathf.Min(low, h);
					high = Mathf.Max(high, h);
					sum += h;
				}
				if (sum / (first[c + 1] - first[c]) <= result.SeaLevel)
				{
					continue;
				}
				result.Land++;
				float degrees = Mathf.Atan2(high - low, cells.Settings.Size) * Mathf.Rad2Deg;
				int band = 0;
				while (band < Bands.Length && degrees > Bands[band])
				{
					band++;
				}
				result.Counts[band]++;
			}
			return result;
		}

		/// The body's shape and ocean level from the open scene
		public static void ShapeOf(string bodyName, out CelestialBodyShape shape, out float oceanLevel, out float radius)
		{
			CelestialBody body = WorldHeightsBaker.Find(bodyName);
			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
			shape = WorldHeightsBaker.ShapeOf(body);
			oceanLevel = placeholder.bodySettings.shading ? placeholder.bodySettings.shading.oceanLevel : 0;
			radius = body.radius;
		}
	}
}
