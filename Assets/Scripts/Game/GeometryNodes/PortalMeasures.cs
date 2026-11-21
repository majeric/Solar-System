namespace Heliopause.GeometryNodes
{
	/// A railway hill portal's measurements, the one place they come from: the portal's model is drawn to them (RailGraphs,
	/// Rail Hill Portal) and the hill is cut to them (Layout.WorldTunnels), so the wall, its roof and the ground behind
	/// meet. In metres, over the ballast and along the line from the wall's face into the hill. Change one here and
	/// rebuild the rail graphs: the ground follows by itself
	public static class PortalMeasures
	{
		/// The top of the wall over the ballast: over the bore's crown (5.2) and the box behind it
		public const float WallTop = 8;

		/// The half width of the wall's flat top: a main line's bed and margin
		public const float WallHalf = 7.5f;

		/// Where the ground steps up behind the wall, from its face (the wall itself is a little thicker, and hides the step)
		public const float WallDepth = 3;

		/// The roof's slab behind the wall: where it starts from the face and how far it runs into the hill, how thick it
		/// is, where its middle stands over the wall's top, and how far it reaches past the flat top each side. The ground
		/// under it is level with the wall's top (WorldTunnels.Shelf), and the hole the bore opens through ends inside it
		public const float RoofFront = 0.8f, RoofDepth = 7, RoofThickness = 0.5f, RoofMiddle = 0.15f, RoofPast = 0.5f;
	}
}
