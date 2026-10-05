using System.Collections.Generic;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Which of the landscape's biomes (LandscapeMap) each element stands in, read at its position in the graph's space:
	/// Biome (its number) and Is (true where it's one of Biomes, "CityCore" or "Suburb, TownCentre"). For keeping a
	/// district's plots to its own ground, or anything else to its part of the map.
	[GeoNode("Terrain/Biome At")]
	public class BiomeAtNode : GeoNode
	{
		public override void Define()
		{
			InString("Biomes", "Forest");
			Out("Is", ValueKind.Bool);
			Out("Biome", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var wanted = Parse(ctx.String("Biomes"));
			ctx.Set("Biome", Field.Of(c =>
			{
				var p = c.Geometry?.Positions(c.Domain);
				var r = new int[c.Count];
				for (var i = 0; p != null && i < r.Length && i < p.Length; i++)
				{
					r[i] = (int)LandscapeMap.At(p[i].x, p[i].z);
				}
				return r;
			}));
			ctx.Set("Is", Field.Of(c =>
			{
				var p = c.Geometry?.Positions(c.Domain);
				var r = new bool[c.Count];
				for (var i = 0; p != null && i < r.Length && i < p.Length; i++)
				{
					r[i] = wanted.Contains((int)LandscapeMap.At(p[i].x, p[i].z));
				}
				return r;
			}));
		}

		/// "Forest, Meadow" to the biomes' numbers
		public static HashSet<int> Parse(string biomes)
		{
			var wanted = new HashSet<int>();
			foreach (var name in biomes.Split(','))
			{
				if (System.Enum.TryParse<LandscapeMap.Biome>(name.Trim(), true, out var b))
				{
					wanted.Add((int)b);
				}
			}
			return wanted;
		}
	}
}
