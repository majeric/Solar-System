using GeometryNodes;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// Where lanes cross rivers and railways (see RailGraphs; Layout.LayoutEdges sweeps them along the lane): a lane
	/// bridge over a river or a railway's cutting, and the panels of a level crossing set between and beside the rails.
	/// The curve runs along the lane, so x is across the lane here. Each is a piece of its own, as wide as the way it
	/// carries (Width): the way stops at its ends rather than running on under it
	public static partial class RailGraphs
	{
		private static void CrossingWidth(GraphBuilder b) =>
			Param(b, "Width", ValueKind.Float, 4f, "The way it carries, verges and all (m)", 1, 12, true);

		/// Across the way from its middle: half the width, and this much more
		private static F Beside(GraphBuilder b, float more, float sign) => Math(b, "Multiply", Math(b, "Add", Math(b, "Multiply", "Width", 0.5f), more), sign);

		/// The width and this much more, across; the rest as given
		private static F Wide(GraphBuilder b, float more, float y, float z) => Vec(b, Math(b, "Add", "Width", more), y, z);

		/// The way and its verges or planted edges, across
		private static F AcrossDeck(GraphBuilder b) => Math(b, "Add", "Width", Math(b, "Multiply", "Verge", 2f));

		/// Across the deck from its middle: half the way, the verge, and this much more
		private static F BesideDeck(GraphBuilder b, float sign) => Math(b, "Multiply", Math(b, "Add", Math(b, "Multiply", "Width", 0.5f), "Verge"), sign);

		/// A lane bridge: a white deck exactly the way's width, its verges carried over it as planted strips flush with the
		/// deck, and low parapets outside those, carried along its curve (the top of the deck), and a collider under each
		/// piece to walk on. So the way's edges and its verges run straight on across
		private static void LaneBridgeGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The lane over the bridge: the middle of the deck's top");
			Param(b, "Segment Length", ValueKind.Float, 2f, "The longest piece swept at a time (m)", 0.5f, 10, true);
			Param(b, "Width", ValueKind.Float, 4f, "The way it carries, without its verges (m)", 1, 12, true);
			Param(b, "Verge", ValueKind.Float, 0.4f, "The way's verge carried over each side (m)", 0.1f, 3, true);
			b.Output(Join(b, Part(b, "Deck", LaneBridgeDeck), Part(b, "Parapets", LaneBridgeParapets), Part(b, "Planted Edges", LaneBridgeEdges), Part(b, "Walkway", LaneBridgeWalkway)), "Geometry");
		}

		private static GraphBuilder.NodeRef LaneBridgeDeck(GraphBuilder b)
		{
			GraphBuilder.NodeRef slab = Place(b, Rect(b, -0.5f, 0.5f, -0.5f, 0f), Vector3.zero, null, Vec(b, AcrossDeck(b), 1f, 1f)).Label("Deck");
			return Slot(b, Paint(b, Sweep(b, Line(b), slab), Concrete), Plain).Label("Deck");
		}

		private static GraphBuilder.NodeRef LaneBridgeParapets(GraphBuilder b)
		{
			// (Apart from the deck's side, which they'd otherwise share edges with)
			GraphBuilder.NodeRef left = Place(b, Rect(b, -0.25f - Apart, -Apart, -0.5f, 0.95f), Vec(b, BesideDeck(b, -1), 0f, 0f)).Label("Left parapet");
			GraphBuilder.NodeRef right = Place(b, Rect(b, Apart, 0.25f + Apart, -0.5f, 0.95f), Vec(b, BesideDeck(b, 1), 0f, 0f)).Label("Right parapet");
			return Slot(b, Paint(b, Sweep(b, Line(b), Join(b, left, right)), Concrete), Plain).Label("Parapets");
		}

		private static GraphBuilder.NodeRef LaneBridgeEdges(GraphBuilder b)
		{
			F verge = Math(b, "Add", "Verge", 0f);
			GraphBuilder.NodeRef beds = Join(b, Place(b, Rect(b, 0f, 1f, Apart, 0.03f), Vec(b, BesideDeck(b, -1), 0f, 0f), null, Vec(b, verge, 1f, 1f)),
				Place(b, Rect(b, -1f, 0f, Apart, 0.03f), Vec(b, BesideDeck(b, 1), 0f, 0f), null, Vec(b, verge, 1f, 1f)));
			return Slot(b, Paint(b, Sweep(b, Line(b), beds), Grass), Dappled).Label("Planted deck edges");
		}

		private static GraphBuilder.NodeRef LaneBridgeWalkway(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 0.5f);
			GraphBuilder.NodeRef slab = Walkable(b, Place(b, Box(b, Vector3.one), new Vector3(0, -0.25f, 0), null, Vec(b, AcrossDeck(b), 0.5f, 2.2f)), "Lane Bridge Deck");
			return Along(b, spots, slab, "Deck colliders");
		}

		/// A level crossing: pale panels exactly the way's width, their tops just under the rails' heads (0.33 m above the
		/// ballast) so the rails show through, a cyan strip (transit's colour) let into each edge, flush. The curve runs
		/// along the way at the top of the ballast; the way's ground comes up to the panels' top each side (Layout.WaySeats)
		private static void LevelCrossingGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The lane over the line, at the top of the ballast");
			Param(b, "Segment Length", ValueKind.Float, 1f, "The longest piece swept at a time (m)", 0.25f, 10, true);
			CrossingWidth(b);
			b.Output(Join(b, Part(b, "Panels", LevelCrossingPanels), Part(b, "Walkway", LevelCrossingWalkway)), "Geometry");
		}

		private static GraphBuilder.NodeRef LevelCrossingPanels(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			// (the shelf the strips stand on is 2 cm over the ballast's top, not at it: there it lay in the ballast's top, under the panels)
			const float shelf = 0.02f;
			// Full width below the shelf, and above it only between the cyan strips (0.12 m each): one section
			// right across, the strips stood inside the panels, and at the crossing's ends their end faces lay in the panels'
			GraphBuilder.NodeRef section = Join(b, Place(b, Rect(b, -0.5f, 0.5f, -0.3f, shelf), Vector3.zero, null, Wide(b, 0, 1, 1)),
				Place(b, Rect(b, -0.5f, 0.5f, shelf, 0.31f), Vector3.zero, null, Wide(b, -0.24f, 1, 1))).Label("Panel section");
			GraphBuilder.NodeRef panels = Slot(b, Paint(b, Sweep(b, line, section), Sleeper), TileKit.PathSlot).Label("Panels");
			// The strips stand 5 mm proud of the panels' sides as they do of their top: flush, their outer faces lay in the
			// panels' side faces, cyan against sleeper brown
			GraphBuilder.NodeRef sides = Join(b, Place(b, Rect(b, -0.005f, 0.118f, shelf, 0.315f), Vec(b, Beside(b, 0f, -1), 0f, 0f)),
				Place(b, Rect(b, -0.118f, 0.005f, shelf, 0.315f), Vec(b, Beside(b, 0f, 1), 0f, 0f)));
			GraphBuilder.NodeRef edges = Slot(b, Paint(b, Sweep(b, line, sides), Accent), CyanSlot).Label("Cyan edges");
			return Join(b, panels, edges);
		}

		private static GraphBuilder.NodeRef LevelCrossingWalkway(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 0.25f);
			GraphBuilder.NodeRef slab = Walkable(b, Place(b, Box(b, Vector3.one), new Vector3(0, 0.06f, 0), null, Wide(b, 0, 0.5f, 1.2f)), "Level Crossing");
			return Along(b, spots, slab, "Panel colliders");
		}
	}
}
