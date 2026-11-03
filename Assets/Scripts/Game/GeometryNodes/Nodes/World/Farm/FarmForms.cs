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

		/// The graph whose shape it takes instead of a node of its own (the Homes Barn's, for the Field Barn), made at the form's size
		public string Source;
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

			// Every province's (Majeric, 2026-11-03): the barn of the target picture (docs/visual-targets/landscape-farm.webp), the Homes
			// Barn the Landscape scene's Farmland places, at its own size. Its greenhouse stands among the fields as a crop (FarmPlanner)
			new() { Province = Anywhere, Role = FarmRole.Working, Name = "Field Barn", Source = "Assets/GeometryNodes/Buildings/Homes/Barn.asset", Width = 20, Depth = 12, Storeys = 1 },
		};

		/// The province of the buildings every province has
		public const string Anywhere = "Every";

		/// What suits Fair Weather's brief among the forms: white walls, curves and planted roofs, no timber, thatch or tar, and the
		/// shared Field Barn (its planted vault suits the ring too). Not tuned for the ring yet
		private static readonly string[] OnTheRing = { "Masseria", "Trullo Store", "Vault Byre", "Turf Byre", "Kura", "Field Barn" };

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
				if ((form.Province == province || form.Province == Anywhere && province != null) && form.Role == role)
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
			m.Add(() => new TownPartNode());
		}
	}
}
