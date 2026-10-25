using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The proof that the world heights are the ground the game makes, run in play once the planet is generated: the
	/// near mesh's every vertex against the baked corner it should be, and rays dropped onto the planet's collider
	/// against the height query. Returns a report; the worst places are given by latitude and longitude
	public static class GroundAgreement
	{
		public static string Check(string bodyName, int rays = 20000)
		{
			CelestialBody body = WorldHeightsBaker.Find(bodyName);
			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			if (!generator || generator.NearVertices == null)
			{
				return $"{bodyName} has no generated near mesh: run this in play once the planet is made";
			}
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			System.Text.StringBuilder report = new System.Text.StringBuilder();

			// The drawn mesh: vertex i of the near mesh is corner i
			Vector3[] vertices = generator.NearVertices;
			float scale = generator.BodyScale;
			if (vertices.Length != heights.Metres.Length)
			{
				return $"the near mesh has {vertices.Length} vertices, the baked heights {heights.Metres.Length} corners: bake again";
			}
			Stats mesh = new Stats();
			for (int i = 0; i < vertices.Length; i++)
			{
				Vector3 drawn = vertices[i] * scale;
				mesh.Add(Vector3.Distance(drawn, heights.Position(i)), drawn);
			}
			report.AppendLine($"Near mesh, {vertices.Length} vertices against the baked corners: {mesh}");
			if (mesh.OverCentimetre > 0)
			{
				report.AppendLine(Explained(generator, heights, vertices, scale));
			}

			// The walked-on ground: rays straight down onto the collider, in the physics frame (PlanetPose)
			Stats ground = new Stats();
			int missed = 0;
			float above = 2000;
			System.Random random = new System.Random(7);
			RaycastHit[] hits = new RaycastHit[16];
			for (int r = 0; r < rays; r++)
			{
				Vector3 d = RandomDirection(random);
				float radius = ((SphereGrid)heights.Grid).Radius;
				Vector3 from = World.PlanetPose.ToPhysics(body, d * (radius + above));
				Vector3 down = World.PlanetPose.DirectionToPhysics(body, -d).normalized;
				int count = Physics.RaycastNonAlloc(from, down, hits, above * 2, ~0, QueryTriggerInteraction.Ignore);
				float nearest = float.PositiveInfinity;
				for (int h = 0; h < count; h++)
				{
					if (CelestialBodyGenerator.IsTerrain(hits[h].collider) && hits[h].distance < nearest)
					{
						nearest = hits[h].distance;
					}
				}
				if (float.IsPositiveInfinity(nearest))
				{
					missed++;
					continue;
				}
				ground.Add(Mathf.Abs(above - nearest - heights.HeightAt(d)), d * radius);
			}
			report.AppendLine($"Collider, {rays - missed} rays against the query ({missed} missed: holes or nothing there): {ground}");
			return report.ToString();
		}

		/// How many of the mismatched vertices the world's ground edits (CelestialBodyShape.HeightEdits, installed by the
		/// old world code) account for: the planet's height pass run again with them, against the drawn mesh
		private static string Explained(CelestialBodyGenerator generator, WorldHeights heights, Vector3[] vertices, float scale)
		{
			SphereMesh grid = new SphereMesh(((SphereGrid)heights.Grid).World.Divisions);
			ComputeBuffer buffer = null;
			try
			{
				ComputeHelper.CreateStructuredBuffer(ref buffer, grid.Vertices);
				float[] edited = generator.body.shape.CalculateHeights(buffer);
				int mismatched = 0;
				int explained = 0;
				for (int i = 0; i < vertices.Length; i++)
				{
					Vector3 drawn = vertices[i] * scale;
					if (Vector3.Distance(drawn, heights.Position(i)) <= 0.01f)
					{
						continue;
					}
					mismatched++;
					Vector3 withEdits = ((SphereGrid)heights.Grid).World.Corners[i] * (edited[i] * scale);
					explained += Vector3.Distance(drawn, withEdits) <= 0.01f ? 1 : 0;
				}
				return $"  Of the {mismatched} vertices over 1 cm out, the world's ground edits (the old world code's) account for {explained}";
			}
			finally
			{
				ComputeHelper.Release(buffer);
			}
		}

		private static Vector3 RandomDirection(System.Random random)
		{
			Vector3 d;
			do
			{
				d = new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1);
			}
			while (d.sqrMagnitude > 1 || d.sqrMagnitude < 1e-4f);
			return d.normalized;
		}

		/// How far apart two sets of positions are: the spread, and the worst places
		private class Stats
		{
			private int count;
			private double sum;
			private float most;
			public int OverCentimetre => overCentimetre;

			private int overCentimetre;
			private int overDecimetre;
			private int overMetre;
			private readonly List<(float gap, Vector3 where)> worst = new List<(float, Vector3)>();

			public void Add(float gap, Vector3 where)
			{
				count++;
				sum += gap;
				most = Mathf.Max(most, gap);
				overCentimetre += gap > 0.01f ? 1 : 0;
				overDecimetre += gap > 0.1f ? 1 : 0;
				overMetre += gap > 1 ? 1 : 0;
				if (gap > 0.01f)
				{
					worst.Add((gap, where));
					if (worst.Count > 200)
					{
						worst.Sort((a, b) => b.gap.CompareTo(a.gap));
						worst.RemoveRange(100, worst.Count - 100);
					}
				}
			}

			public override string ToString()
			{
				worst.Sort((a, b) => b.gap.CompareTo(a.gap));
				System.Text.StringBuilder places = new System.Text.StringBuilder();
				for (int i = 0; i < Mathf.Min(5, worst.Count); i++)
				{
					Vector3 d = worst[i].where.normalized;
					float latitude = Mathf.Asin(d.y) * Mathf.Rad2Deg;
					float longitude = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
					places.Append($" {worst[i].gap:F3} m at {latitude:F2}, {longitude:F2};");
				}
				return $"mean {sum / Mathf.Max(1, count) * 1000:F2} mm, most {most:F4} m; over 1 cm {overCentimetre}, over 10 cm {overDecimetre}, " +
				       $"over 1 m {overMetre}." + (worst.Count > 0 ? " Worst (lat, long):" + places : "");
			}
		}
	}
}
