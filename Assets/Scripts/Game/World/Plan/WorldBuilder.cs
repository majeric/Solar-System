using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace World
{
	/// The master builder: runs the plan's layers in order over one shared claims map, each its own builder so a slow
	/// or fragile layer can be rebuilt alone, and times each one so a slow builder shows up by name. Pure C#: the same
	/// code runs in the editor (Heliopause > World > Plan Humble Abode) and outside Unity (tools/world-plan).
	public static class WorldBuilder
	{
		/// Humble Abode's world seed
		public const int HumbleAbodeSeed = 221026;

		public const string PlanFile = "Assets/Resources/World/HumbleAbodePlan.json";
		public const string RasterFile = "Assets/Resources/World/HumbleAbodePlanRaster.bytes";

		/// The layers, in order
		public static readonly (string Name, Action<PlanContext> Build)[] Layers =
		{
			("water", WaterBuilder.Build),
			("provinces", ProvinceBuilder.Build),
			("biome cells", BiomeCellBuilder.Build),
			("settlements", SettlementBuilder.Build),
			("ancient sites", AncientSiteBuilder.Build),
			("farms and industry", FarmBuilder.Build),
			("forests and wild", ForestBuilder.Build),
			("railways", RailwayBuilder.Build),
			("rail corridors", RailCorridorBuilder.Build),
			("settlement paths", SettlementPathsBuilder.Build),
			("blocks and plots", BlockBuilder.Build),
		};

		/// Plans a world from its ground field. The raster gives each ground sample's cell and water, for maps and lookups
		public static PlanContext Plan(GroundField ground, int seed)
		{
			PlanContext ctx = new PlanContext
			{
				Ground = ground,
				Seed = seed,
				Plan = new WorldPlan
				{
					world = "Humble Abode",
					seed = seed,
					radius = ground.Radius,
					cellSpacing = (float)BiomeCellBuilder.Spacing,
					elevatorX = (float)ground.Elevator.X,
					elevatorY = (float)ground.Elevator.Y,
					elevatorZ = (float)ground.Elevator.Z,
					biomeNames = WorldPlan.Names<Biome>(),
					useNames = WorldPlan.Names<Use>(),
					kindNames = WorldPlan.Names<SettlementKind>(),
					railHalfWidth = (float)RailCorridorBuilder.HalfWidth,
					railMargin = (float)RailCorridorBuilder.Margin,
				},
			};

			List<string> timings = new List<string>();
			Stopwatch all = Stopwatch.StartNew();
			foreach ((string name, Action<PlanContext> build) in Layers)
			{
				Stopwatch watch = Stopwatch.StartNew();
				build(ctx);
				timings.Add($"{name}: {watch.ElapsedMilliseconds} ms");
			}

			timings.Add($"all: {all.ElapsedMilliseconds} ms");
			ctx.Plan.timings = timings.ToArray();
			return ctx;
		}

		/// Plans from a ground field file and writes the plan and its raster beside each other; returns the log
		public static string PlanFiles(string groundPath, string planPath, string rasterPath, int seed)
		{
			GroundField ground = GroundField.Read(File.ReadAllBytes(groundPath));
			PlanContext ctx = Plan(ground, seed);
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(planPath)));
			File.WriteAllText(planPath, PlanJson.Write(ctx.Plan));
			File.WriteAllBytes(rasterPath, Raster(ctx));
			List<string> log = new List<string>(ctx.Log);
			log.AddRange(ctx.Plan.timings);
			log.AddRange(PlanChecks.Run(ctx));
			return string.Join("\n", log);
		}

		/// Each ground sample's cell (ushort) and water (byte), after a small header
		public static byte[] Raster(PlanContext ctx)
		{
			GroundField g = ctx.Ground;
			using (MemoryStream stream = new MemoryStream())
			{
				using (BinaryWriter w = new BinaryWriter(stream))
				{
					w.Write(0x31525057); // "WPR1"
					w.Write(g.Width);
					w.Write(g.Height);
					for (int k = 0; k < g.Count; k++)
					{
						w.Write((ushort)ctx.CellOf[k]);
					}

					w.Write(ctx.Water);
					for (int k = 0; k < g.Count; k++)
					{
						w.Write((short)Math.Round(g.Heights[k] * 10));
					}
				}

				return stream.ToArray();
			}
		}
	}
}
