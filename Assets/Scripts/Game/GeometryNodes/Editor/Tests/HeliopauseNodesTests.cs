using GeometryNodes.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The tests of Heliopause's own nodes, graphs and examples: their own class in the Test Runner, and run after the
	/// package's by GeometryNodesTests.RunAll (tools/geonodes-tests.sh). The package's helpers (Run, ModellingVolume...)
	/// come in through using static GeometryNodes.Editor.GeometryNodesTests.
	public partial class HeliopauseNodesTests
	{
		[InitializeOnLoadMethod]
		private static void AddToRunAll() => GeometryNodesTests.AddSuite(typeof(HeliopauseNodesTests));

		[Test]
		public void FoundationHasItsDebugView()
		{
			Assert.IsTrue(DebugViews.Views.ContainsKey("Building/Foundation"));
		}
	}
}
