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

		/// A lane bridge: a white deck a little wider than the lane with low parapets and a planted strip inside each,
		/// carried along its curve (the top of the deck), and a collider under each piece to walk on
		private static void LaneBridgeGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The lane over the bridge: the middle of the deck's top");
			Param(b, "Segment Length", ValueKind.Float, 2f, "The longest piece swept at a time (m)", 0.5f, 10, true);
			CrossingWidth(b);
			b.Output(Join(b, Part(b, "Deck", LaneBridgeDeck), Part(b, "Walkway", LaneBridgeWalkway)), "Geometry");
		}

		private static GraphBuilder.NodeRef LaneBridgeDeck(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			// Half a metre each side of the way to the parapets' inner faces
			GraphBuilder.NodeRef slab = Place(b, Rect(b, -0.5f, 0.5f, -0.5f, 0f), Vector3.zero, null, Wide(b, 1, 1, 1)).Label("Deck");
			GraphBuilder.NodeRef left = Place(b, Rect(b, -0.25f, 0f, -0.5f, 0.95f), Vec(b, Beside(b, 0.5f, -1), 0f, 0f)).Label("Left parapet");
			GraphBuilder.NodeRef right = Place(b, Rect(b, 0f, 0.25f, -0.5f, 0.95f), Vec(b, Beside(b, 0.5f, 1), 0f, 0f)).Label("Right parapet");
			GraphBuilder.NodeRef deck = Slot(b, Paint(b, Sweep(b, line, Join(b, slab, left, right)), Concrete), Plain).Label("Deck with parapets");
			GraphBuilder.NodeRef beds = Join(b, Place(b, Rect(b, 0f, 0.4f, 0f, 0.25f), Vec(b, Beside(b, 0.5f, -1), 0f, 0f)),
				Place(b, Rect(b, -0.4f, 0f, 0f, 0.25f), Vec(b, Beside(b, 0.5f, 1), 0f, 0f)));
			GraphBuilder.NodeRef planting = Slot(b, Paint(b, Sweep(b, line, beds), Grass), Dappled).Label("Planted deck edges");
			return Join(b, deck, planting);
		}

		private static GraphBuilder.NodeRef LaneBridgeWalkway(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 0.5f);
			GraphBuilder.NodeRef slab = Walkable(b, Place(b, Box(b, Vector3.one), new Vector3(0, -0.25f, 0), null, Wide(b, 1, 0.5f, 2.2f)), "Lane Bridge Deck");
			return Along(b, spots, slab, "Deck colliders");
		}

		/// A level crossing: pale panels across the lane, their tops just under the rails' heads (0.33 m above the
		/// ballast) so the rails show through, with a cyan strip at each end (transit's colour) where the lane meets the
		/// line. The curve runs along the lane at the top of the ballast; its ends a step lower ramp down to the lane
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
			// 0.3 m each side of the way to the cyan edges
			GraphBuilder.NodeRef section = Place(b, Rect(b, -0.5f, 0.5f, -0.3f, 0.31f), Vector3.zero, null, Wide(b, 0.6f, 1, 1)).Label("Panel section");
			GraphBuilder.NodeRef panels = Slot(b, Paint(b, Sweep(b, line, section), Sleeper), Plain).Label("Panels");
			GraphBuilder.NodeRef sides = Join(b, Place(b, Rect(b, -0.12f, 0f, -0.3f, 0.33f), Vec(b, Beside(b, 0.3f, -1), 0f, 0f)),
				Place(b, Rect(b, 0f, 0.12f, -0.3f, 0.33f), Vec(b, Beside(b, 0.3f, 1), 0f, 0f)));
			GraphBuilder.NodeRef edges = Slot(b, Paint(b, Sweep(b, line, sides), Accent), CyanSlot).Label("Cyan edges");
			return Join(b, panels, edges);
		}

		private static GraphBuilder.NodeRef LevelCrossingWalkway(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 0.25f);
			GraphBuilder.NodeRef slab = Walkable(b, Place(b, Box(b, Vector3.one), new Vector3(0, 0.06f, 0), null, Wide(b, 0.6f, 0.5f, 1.2f)), "Level Crossing");
			return Along(b, spots, slab, "Panel colliders");
		}
	}
}
