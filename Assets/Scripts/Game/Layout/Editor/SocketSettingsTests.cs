using Heliopause.GeometryNodes;
using NUnit.Framework;

namespace Layout
{
	/// Socket can't read the lanes' settings (its assembly stands below the game's), so this holds the two together: a
	/// change to the lanes' widths fails here until the kit is changed with it
	public class SocketSettingsTests
	{
		[Test]
		public void SocketsMatchTheWays()
		{
			Assert.AreEqual(LaneSettings.Default.LaneWidth, Socket.Lane.WayWidth, 1e-4f);
			Assert.AreEqual(StreetSettings.Default.TerracePathWidth, Socket.TownPath.WayWidth, 1e-4f);
			Assert.AreEqual(LayoutEdges.VergeWidth, Socket.Lane.VergeWidth, 1e-4f);
			Assert.AreEqual(LayoutEdges.VergeWidth, Socket.TownPath.VergeWidth, 1e-4f);
			Assert.AreEqual(LayoutEdges.GroundToTop, Socket.Lane.Surface, 1e-4f);
		}
	}
}
