using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Cells on a planet's ground round where the graph stands (td-planet-frame): a grid of Spacing over a square of
	/// Size about the graph's origin, in its plane (its y the planet's up there), each nudged within its cell by Jitter
	/// (so what grows there isn't in rows; the same every time, from Seed) and dropped along the planet's down onto
	/// its true ground (PlanetSurface: the planet's own shape, read back for the whole grid at once). Each point carries
	/// "normal" (from its neighbours), "up" (the planet's up there), "slope" (degrees between them), "height" (m over the
	/// sea; under 0 is sea), "wood" (0..1, the share of woods the wild has there, from the land-use map), "band" (the
	/// climate band, drawn across a blended edge) and "wetness" (0..1), all in the graph's space: cells for Kerr Seeding,
	/// or anything else that grows on a planet. No planet there, no points.
	[GeoNode("Terrain/Planet Cells")]
	public class PlanetCellsNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Size", 160);
			InFloat("Spacing", 4);
			InFloat("Jitter", 0.8f);
			InInt("Seed");
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			float spacing = Mathf.Max(0.5f, ctx.Float("Spacing"));
			float jitter = Mathf.Clamp01(ctx.Float("Jitter")) * spacing;
			int seed = ctx.Int("Seed");
			int n = Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(spacing, ctx.Float("Size")) / spacing), 1, 2000);
			Matrix4x4 toWorld = ctx.Evaluator.LocalToWorld;
			Matrix4x4 toLocal = toWorld.inverse;
			IPlanetGround planet = PlanetSurface.Find?.Invoke(toWorld.MultiplyPoint3x4(Vector3.zero));
			if (planet == null)
			{
				ctx.Set("Points", new Geometry { Points = new PointCloud() });
				return;
			}

			// The grid with a ring of cells round it, for the edge cells' normals
			int m = n + 2;
			float start = -(n - 1) * spacing / 2 - spacing;
			Quaternion back = Quaternion.Inverse(planet.Rotation);
			Vector3[] directions = new Vector3[m * m];
			for (int j = 0; j < m; j++)
			{
				for (int i = 0; i < m; i++)
				{
					int id = j * m + i;
					float x = start + i * spacing + jitter * (GeoRandom.Value(id, seed, 1) - 0.5f);
					float z = start + j * spacing + jitter * (GeoRandom.Value(id, seed, 2) - 0.5f);
					Vector3 world = toWorld.MultiplyPoint3x4(new Vector3(x, 0, z));
					directions[j * m + i] = (back * (world - planet.Centre)).normalized;
				}
			}

			float[] radii = planet.Radii(directions);
			if (radii == null || radii.Length != directions.Length)
			{
				ctx.Set("Points", new Geometry { Points = new PointCloud() });
				return;
			}
			Vector3[] ground = new Vector3[m * m];
			for (int k = 0; k < ground.Length; k++)
			{
				ground[k] = toLocal.MultiplyPoint3x4(planet.Centre + planet.Rotation * directions[k] * radii[k]);
			}

			PointCloud cloud = new PointCloud();
			List<Vector3> normals = new List<Vector3>();
			List<Vector3> ups = new List<Vector3>();
			List<float> slopes = new List<float>();
			List<float> heights = new List<float>();
			List<float> woods = new List<float>();
			List<int> bands = new List<int>();
			List<float> wetness = new List<float>();
			for (int j = 1; j <= n; j++)
			{
				ctx.CheckBudget();
				for (int i = 1; i <= n; i++)
				{
					int k = j * m + i;
					Vector3 along = ground[k + m] - ground[k - m];
					Vector3 across = ground[k + 1] - ground[k - 1];
					Vector3 normal = Vector3.Cross(along, across).normalized;
					Vector3 up = toLocal.MultiplyVector(planet.Rotation * directions[k]).normalized;
					if (Vector3.Dot(normal, up) < 0)
					{
						normal = -normal;
					}
					cloud.Positions.Add(ground[k]);
					normals.Add(normal);
					ups.Add(up);
					slopes.Add(Vector3.Angle(normal, up));
					heights.Add(radii[k] - planet.SeaRadius);
					woods.Add(Mathf.Clamp01(planet.WoodAt(directions[k])));
					bands.Add(planet.Band(directions[k], radii[k] - planet.SeaRadius, GeoRandom.Value(k, seed, 3), out float wet));
					wetness.Add(Mathf.Clamp01(wet));
				}
			}

			cloud.Attrs.Grow(cloud.Positions.Count);
			cloud.Attrs.Set("normal", normals.ToArray());
			cloud.Attrs.Set("up", ups.ToArray());
			cloud.Attrs.Set("slope", slopes.ToArray());
			cloud.Attrs.Set("height", heights.ToArray());
			cloud.Attrs.Set("wood", woods.ToArray());
			cloud.Attrs.Set("band", bands.ToArray());
			cloud.Attrs.Set("wetness", wetness.ToArray());
			ctx.Set("Points", new Geometry { Points = cloud });
		}
	}
}
