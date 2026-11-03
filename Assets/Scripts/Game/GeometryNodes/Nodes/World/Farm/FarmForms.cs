using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// What a farm building is for: the house, or a building the farm works from
	public enum FarmRole
	{
		Farmhouse,
		Working,
	}

	/// One farm building: who builds it, what for, the graph that draws it and the block it fills best
	public sealed class FarmForm
	{
		public string Province, Name, Node;
		public FarmRole Role;
		public float Width, Depth;
		public int Storeys;

		/// The graph, for GameAssets.Load
		public string Path => $"{FarmForms.Root}/{Province}/Farm/{Name}.asset";

		/// The same building with its far levels (LodGraphs): near, then simplified from 120 m, a massing block from 300 m. Its
		/// meshes carry Level 0, 1 and 2 and the inputs are the same
		public string LevelsPath => $"{FarmForms.Root}/{Province}/Farm/Levels/{Name}.asset";
	}

	/// Humble Abode's farm buildings by province and role. Each graph takes Width, Depth, Storeys, Seed, Warmth and Wetness (0 to
	/// 1, a half being the form as its tradition builds it), stands on y = 0 centred on the block, and faces +z. Every province
	/// has a farmhouse and at least one working building; Of gives them in their order
	public static class FarmForms
	{
		public const string Root = "Assets/GeometryNodes/World";

		public static readonly FarmForm[] All =
		{
			new() { Province = "Dryfield", Role = FarmRole.Farmhouse, Name = "Masseria", Node = "World/Masseria", Width = 24, Depth = 20, Storeys = 2 },
			new() { Province = "Dryfield", Role = FarmRole.Working, Name = "Trullo Store", Node = "World/Trullo Store", Width = 16, Depth = 6.5f, Storeys = 1 },
			new() { Province = "Dryfield", Role = FarmRole.Working, Name = "Vault Byre", Node = "World/Vault Byre", Width = 15, Depth = 12, Storeys = 1 },
			new() { Province = "Saltmere", Role = FarmRole.Farmhouse, Name = "Stolp Farmhouse", Node = "World/Stolp Farmhouse", Width = 20, Depth = 20, Storeys = 1 },
			new() { Province = "Saltmere", Role = FarmRole.Working, Name = "Hay Barrack", Node = "World/Hay Barrack", Width = 8, Depth = 8, Storeys = 2 },
			new() { Province = "Thwaite", Role = FarmRole.Farmhouse, Name = "Bale Tani", Node = "World/Bale Tani", Width = 13, Depth = 11, Storeys = 1 },
			new() { Province = "Thwaite", Role = FarmRole.Working, Name = "Lumbung", Node = "World/Lumbung", Width = 7, Depth = 6, Storeys = 1 },
			new() { Province = "Carrowmoor", Role = FarmRole.Farmhouse, Name = "Einhof", Node = "World/Einhof", Width = 14, Depth = 24, Storeys = 2 },
			new() { Province = "Carrowmoor", Role = FarmRole.Working, Name = "Stadel", Node = "World/Stadel", Width = 7, Depth = 6, Storeys = 1 },
			new() { Province = "Appleforth", Role = FarmRole.Farmhouse, Name = "Gassho Farmhouse", Node = "World/Gassho Farmhouse", Width = 12, Depth = 18, Storeys = 3 },
			new() { Province = "Appleforth", Role = FarmRole.Working, Name = "Oast Barn", Node = "World/Oast Barn", Width = 20, Depth = 9, Storeys = 1 },
			new() { Province = "Appleforth", Role = FarmRole.Working, Name = "Kura", Node = "World/Kura", Width = 7, Depth = 6, Storeys = 2 },
			new() { Province = "Wintermarch", Role = FarmRole.Farmhouse, Name = "Burstabaer", Node = "World/Burstabaer", Width = 18, Depth = 11, Storeys = 1 },
			new() { Province = "Wintermarch", Role = FarmRole.Working, Name = "Turf Byre", Node = "World/Turf Byre", Width = 11, Depth = 11, Storeys = 1 },
			new() { Province = "Wintermarch", Role = FarmRole.Working, Name = "Njalla", Node = "World/Njalla", Width = 5, Depth = 5, Storeys = 1 },
		};

		/// The province of each of the layout's regions on Humble Abode, by number, ranked from their land and farm cells as the
		/// provinces' characters are (Regions.bytes, Climate.bytes, 2026-11-02): Wintermarch the coldest, Carrowmoor the higher of
		/// the two temperate regions, Saltmere the low wet coast, Dryfield the great warm dry interior, Appleforth the lower
		/// temperate one, Thwaite the wettest and hilliest. Holds for the regions as baked: growing them again means reading it again
		public static readonly string[] RegionProvinces = { "Wintermarch", "Carrowmoor", "Saltmere", "Dryfield", "Appleforth", "Thwaite" };

		/// A layout region's province, or null for the ice caps and the open sea (WorldRegions.International, OpenSea)
		public static string ProvinceOfRegion(int region) => region >= 0 && region < RegionProvinces.Length ? RegionProvinces[region] : null;

		/// What suits Fair Weather's brief among the forms: white walls, curves and planted roofs, no timber, thatch or tar. Not
		/// tuned for the ring yet
		private static readonly string[] OnTheRing = { "Masseria", "Trullo Store", "Vault Byre", "Turf Byre", "Kura" };

		/// The climate the ring's farms are built for, always: mild, kept watered, warm enough for a vine
		public const float RingWarmth = 0.65f, RingWetness = 0.4f;

		/// The ring's buildings of a role, in order
		public static List<FarmForm> OnRing(FarmRole role)
		{
			List<FarmForm> found = new List<FarmForm>();
			foreach (string name in OnTheRing)
			{
				foreach (FarmForm form in All)
				{
					if (form.Name == name && form.Role == role)
					{
						found.Add(form);
					}
				}
			}

			return found;
		}

		/// A province's buildings of a role, in order; none for a province that isn't one of the six
		public static List<FarmForm> Of(string province, FarmRole role)
		{
			List<FarmForm> found = new List<FarmForm>();
			foreach (FarmForm form in All)
			{
				if (form.Province == province && form.Role == role)
				{
					found.Add(form);
				}
			}

			return found;
		}
	}

	/// Registers the farm buildings' nodes by their own module, as the other province forms do
	public static class FarmNodes
	{
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		public static void Register()
		{
			global::GeometryNodes.NodeRegistry.Register(Add);
		}

		private static void Add(global::GeometryNodes.NodeModule m)
		{
			m.Add(() => new MasseriaNode());
			m.Add(() => new TrulloStoreNode());
			m.Add(() => new VaultByreNode());
			m.Add(() => new StolpFarmhouseNode());
			m.Add(() => new HayBarrackNode());
			m.Add(() => new BaleTaniNode());
			m.Add(() => new LumbungNode());
			m.Add(() => new EinhofNode());
			m.Add(() => new StadelNode());
			m.Add(() => new GasshoFarmhouseNode());
			m.Add(() => new OastBarnNode());
			m.Add(() => new KuraNode());
			m.Add(() => new BurstabaerNode());
			m.Add(() => new TurfByreNode());
			m.Add(() => new NjallaNode());
			m.Add(() => new TownPlinthNode());
		}
	}
}
