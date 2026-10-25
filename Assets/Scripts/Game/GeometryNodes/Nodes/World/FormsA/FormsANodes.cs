using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Registers the province form nodes (Dryfield, Thwaite, Wintermarch) with the package. HeliopauseNodes holds the
	/// game's main list; these arrive by their own module so the forms can be added without touching it.
	public static class FormsANodes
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
			m.Add(() => new CourtyardHouseNode());
			m.Add(() => new WindCatcherNode());
			m.Add(() => new SaddleRoofNode());
			m.Add(() => new StiltedHouseNode());
			m.Add(() => new NordicHallNode());
			m.Add(() => new GlasshouseNode());
		}
	}
}
