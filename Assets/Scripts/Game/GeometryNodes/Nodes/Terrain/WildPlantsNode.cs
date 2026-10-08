using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The wild's own plants on a planet's points (Terrain/Planet Cells, Kerr Seeding's trees): for each point the planet's
	/// plants of Kind in its climate band (IPlanetGround.Plants: Humble Abode's are its wild's catalogue, Fair Weather's
	/// models) that grow in its wetness, height over the sea and slope, one picked by their shares, stood upright along
	/// the planet's up, turned at random, sunk by its own sink and sized within its heights by "age" (1 the tallest; a
	/// random draw without it). Points with no plant that suits stay bare. With a Cell Area (square metres, each point's
	/// share of the ground) the points are thinned to the planet's density for the kind there (IPlanetGround.Density,
	/// per hectare): the understorey's cells; without one (0) every point gets a plant: Kerr's trees. Rocks and logs
	/// lean with the ground ("normal"). Out come instances named "Wild/&lt;model&gt;".
	[GeoNode("Terrain/Wild Plants")]
	public class WildPlantsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InString("Kind", "Tree");
			InFloat("Cell Area", 0);
			InInt("Seed");
			OutGeometry("Instances");
		}

		public override void Run(NodeContext ctx)
		{
			Geometry points = ctx.GeometryRead("Points");
			PointCloud cloud = points?.Points;
			InstanceData placed = new InstanceData();
			IPlanetGround planet = PlanetSurface.Find?.Invoke(ctx.Evaluator.LocalToWorld.MultiplyPoint3x4(Vector3.zero));
			if (cloud == null || cloud.Count == 0 || planet == null)
			{
				ctx.Set("Instances", new Geometry { Instances = placed });
				return;
			}

			string kind = ctx.String("Kind");
			int seed = ctx.Int("Seed");
			float cellArea = Mathf.Max(0, ctx.Float("Cell Area"));
			Matrix4x4 toWorld = ctx.Evaluator.LocalToWorld;
			Quaternion back = Quaternion.Inverse(planet.Rotation);
			Vector3[] normal = cloud.Attrs.Get("normal")?.Vectors();
			int[] band = cloud.Attrs.Get("band")?.Ints();
			float[] wetness = cloud.Attrs.Get("wetness")?.Floats();
			float[] height = cloud.Attrs.Get("height")?.Floats();
			float[] slope = cloud.Attrs.Get("slope")?.Floats();
			float[] age = cloud.Attrs.Get("age")?.Floats();
			Vector3[] up = cloud.Attrs.Get("up")?.Vectors();
			Dictionary<int, IReadOnlyList<PlanetPlant>> byBand = new Dictionary<int, IReadOnlyList<PlanetPlant>>();
			Dictionary<PlanetPlant, int> refs = new Dictionary<PlanetPlant, int>();
			List<PlanetPlant> suits = new List<PlanetPlant>();
			for (int k = 0; k < cloud.Count; k++)
			{
				if (k % 256 == 0)
				{
					ctx.CheckBudget();
				}
				int b = band != null ? band[k] : 2;
				if (!byBand.TryGetValue(b, out IReadOnlyList<PlanetPlant> plants))
				{
					plants = planet.Plants(b, kind) ?? new List<PlanetPlant>();
					byBand[b] = plants;
				}

				// As thick as the land here has them
				if (cellArea > 0)
				{
					Vector3 direction = (back * (toWorld.MultiplyPoint3x4(cloud.Positions[k]) - planet.Centre)).normalized;
					if (GeoRandom.Value(k, seed, 14) >= planet.Density(direction, b, kind) * cellArea / 10000)
					{
						continue;
					}
				}

				// The plants that grow here, and one of them by their shares
				float wet = wetness != null ? wetness[k] : 0.5f;
				float over = height != null ? height[k] : float.MaxValue;
				float steep = slope != null ? slope[k] : 0;
				suits.Clear();
				float total = 0;
				foreach (PlanetPlant plant in plants)
				{
					if (plant.Shape != null && wet >= plant.Wetness.x && wet <= plant.Wetness.y && over >= plant.MinAboveSea && steep <= plant.MaxSlope)
					{
						suits.Add(plant);
						total += plant.Weight;
					}
				}
				if (suits.Count == 0 || total <= 0)
				{
					continue;
				}
				float draw = GeoRandom.Value(k, seed, 11) * total;
				PlanetPlant chosen = suits[^1];
				foreach (PlanetPlant plant in suits)
				{
					draw -= plant.Weight;
					if (draw <= 0)
					{
						chosen = plant;
						break;
					}
				}

				if (!refs.TryGetValue(chosen, out int index))
				{
					index = placed.AddRef(new InstanceRef { Geometry = chosen.Shape, Name = "Wild/" + chosen.Name });
					refs[chosen] = index;
				}
				float grown = age != null ? Mathf.Clamp01(age[k]) : GeoRandom.Value(k, seed, 12);
				float scale = Mathf.Lerp(chosen.Height.x, chosen.Height.y, grown) / Mathf.Max(0.01f, chosen.ModelHeight);
				Vector3 standUp = chosen.FollowGround && normal != null ? normal[k] : up != null ? up[k] : Vector3.up;
				Quaternion turn = Quaternion.FromToRotation(Vector3.up, standUp) * Quaternion.Euler(0, GeoRandom.Value(k, seed, 13) * 360, 0);
				placed.Add(index, Matrix4x4.TRS(cloud.Positions[k] - standUp * chosen.Sink, turn, Vector3.one * scale));
			}

			ctx.Set("Instances", new Geometry { Instances = placed });
		}
	}
}
