using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// Which of the landscape's biomes (LandscapeMap) each element stands in, read at its position in the graph's space:
	/// Biome (its number) and Is (true where it's one of Biomes, "CityCore" or "Suburb, TownCentre"). For keeping a
	/// district's plots to its own ground, or anything else to its part of the map. The map is LandscapeMap unless a
	/// place installs its own (Source), as Humble Abode can to answer from its land use.
	[GeoNode("Terrain/Biome At")]
	public class BiomeAtNode : GeoNode
	{
		/// A biome map: the biome's number at a position in the graph's space, given where that space sits in the world
		public delegate int BiomeSource(Vector3 position, Matrix4x4 localToWorld);

		/// The map Biome At reads; null for the default, LandscapeMap. Read once per run, so a change takes effect on
		/// the next evaluation. Global, like PlanetSurface.Find: whoever installs one restores null when done.
		public static BiomeSource Source;

		/// The landscape test scene's map, read in plan in the graph's own space
		public static int Landscape(Vector3 position, Matrix4x4 localToWorld) => (int)LandscapeMap.At(position.x, position.z);

		public override void Define()
		{
			InString("Biomes", "Forest");
			Out("Is", ValueKind.Bool);
			Out("Biome", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var wanted = Parse(ctx.String("Biomes"));
			BiomeSource source = Source ?? Landscape;
			Matrix4x4 toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
			ctx.Set("Biome", Field.Of(c =>
			{
				var p = c.Geometry?.Positions(c.Domain);
				var r = new int[c.Count];
				for (var i = 0; p != null && i < r.Length && i < p.Length; i++)
				{
					r[i] = source(p[i], toWorld);
				}
				return r;
			}));
			ctx.Set("Is", Field.Of(c =>
			{
				var p = c.Geometry?.Positions(c.Domain);
				var r = new bool[c.Count];
				for (var i = 0; p != null && i < r.Length && i < p.Length; i++)
				{
					r[i] = wanted.Contains(source(p[i], toWorld));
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
