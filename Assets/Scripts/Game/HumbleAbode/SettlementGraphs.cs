using GeometryNodes;
using UnityEngine;

namespace HumbleAbode
{
	/// The landscape's settlement graphs as the game reaches them at run time: a reference to each graph asset (and so,
	/// in a build, to every graph and material it uses) from Resources, without moving or regenerating the graphs
	/// (they stay where LandscapeGraphs saves them). SettlementGraphs.asset in Resources/HumbleAbode; Settlement.Build
	/// streams a place through them.
	[CreateAssetMenu(menuName = "Heliopause/Settlement Graphs")]
	public class SettlementGraphs : ScriptableObject
	{
		public const string Path = "HumbleAbode/SettlementGraphs";

		/// Where a place's own graph lives in Resources, named for the place (Settlements/Quillcombe): a place with one is
		/// streamed through it instead of the grammar, so each settlement can have a form of its own
		public const string PlaceFolder = "HumbleAbode/Settlements/";

		/// The market town (Landscape/Graphs/Town)
		public GeometryGraph town;

		/// The graphs' material slots past the plain one (LandscapeGraphs.PlantsMaterial, EarthMaterial)
		public Material plants, earth;

		private static SettlementGraphs _loaded;

		public static SettlementGraphs Load()
		{
			if (!_loaded)
			{
				_loaded = Resources.Load<SettlementGraphs>(Path);
			}
			return _loaded;
		}
	}
}
