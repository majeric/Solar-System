using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Registers the industry structure nodes (sheepfold, salt pans, quarry, brickworks, small hydro, lighthouse,
	/// polar station and mast, timber yard) with the package, by their own module like the province forms.
	public static class IndustryNodes
	{
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		public static void Register()
		{
			NodeRegistry.Register(Add);
		}

		private static void Add(NodeModule m)
		{
			m.Add(() => new SheepfoldNode());
			m.Add(() => new SaltPansNode());
			m.Add(() => new QuarryNode());
			m.Add(() => new BrickworksNode());
			m.Add(() => new SmallHydroNode());
			m.Add(() => new WorkingLighthouseNode());
			m.Add(() => new PolarStationNode());
			m.Add(() => new PolarMastNode());
			m.Add(() => new TimberYardNode());
		}
	}
}
