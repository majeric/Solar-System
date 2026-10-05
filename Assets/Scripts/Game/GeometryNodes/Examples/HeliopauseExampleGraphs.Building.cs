using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);

		/// Fair Weather's terraced tower (TownGrammar.Towers): tiers of floors on a superellipse footprint, each tier
		/// shrinking, drifting back and turning, the ring of roof it leaves bare planted as a terrace
		public static void TerracedTower(GraphBuilder b)
		{
			b.Parameter("Tiers", ValueKind.Int, 4, 1, 8, true)
				.Parameter("Floors per Tier", ValueKind.Int, 4, 2, 6, true)
				.Parameter("Width", ValueKind.Float, 22f, 10, 40, true)
				.Parameter("Depth", ValueKind.Float, 16f, 8, 30, true)
				.Parameter("Shrink", ValueKind.Float, 0.85f, 0.6f, 0.95f, true)
				.Parameter("Turn", ValueKind.Float, 6f, -10, 10, true);

			GraphBuilder.NodeRef tower = b.Node("Group/Repeat").Set("Graph", TowerTier()).FromInput("Tiers", "Iterations")
				.FromInput("Floors per Tier", "Floors").FromInput("Width", "Width").FromInput("Depth", "Depth")
				.FromInput("Shrink", "Shrink").FromInput("Turn", "Turn").Label("Stack the tiers");
			b.Output(tower);
		}

		/// Repeat's body for TerracedTower: tier Iteration on top of the Geometry so far
		private static GeometryGraph TowerTier()
		{
			GraphBuilder b = GraphBuilder.New("Tower Tier");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0)
				.Parameter("Floors", ValueKind.Int, 4).Parameter("Width", ValueKind.Float, 22f).Parameter("Depth", ValueKind.Float, 16f)
				.Parameter("Shrink", ValueKind.Float, 0.85f).Parameter("Turn", ValueKind.Float, 6f);

			GraphBuilder.NodeRef footprint = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Resolution", 32)
				.FromInput("Width", "Width").FromInput("Depth", "Depth");
			GraphBuilder.NodeRef scale = b.Node("Utility/Math").Setting("Operation", "Power").FromInput("Shrink", "A").FromInput("Iteration", "B").Label("Shrink per tier");
			GraphBuilder.NodeRef scaleXZ = b.Node("Utility/Combine XYZ").Set("Y", 1f).From(scale, "Value", "X").From(scale, "Value", "Z");
			GraphBuilder.NodeRef turn = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Iteration", "A").FromInput("Turn", "B");
			GraphBuilder.NodeRef turnY = b.Node("Utility/Combine XYZ").From(turn, "Value", "Y");
			GraphBuilder.NodeRef drift = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", -1.8f).FromInput("Iteration", "A").Label("Drift back");
			GraphBuilder.NodeRef driftZ = b.Node("Utility/Combine XYZ").From(drift, "Value", "Z");
			GraphBuilder.NodeRef shaped = b.Node("Geometry/Transform").From(footprint, "Curve", "Geometry").From(driftZ, "Vector", "Translation")
				.From(turnY, "Vector", "Rotation").From(scaleXZ, "Vector", "Scale");

			// Each tier stands on the last one's roof rim: floors x 3.5 m plus the 0.5 m rim
			GraphBuilder.NodeRef tierHeight = b.Node("Utility/Math").Setting("Operation", "Multiply Add").Set("C", 0.5f).FromInput("Floors", "A").Set("B", FloorsNode.FloorHeight);
			GraphBuilder.NodeRef baseHeight = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Iteration", "A").From(tierHeight, "Value", "B");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").From(shaped, "Geometry", "Footprint").FromInput("Floors", "Floors")
				.From(baseHeight, "Value", "Base Height").Label("The tier's floors");

			// The roof planted just above the rim; the next tier covers its middle, leaving a terrace ring
			GraphBuilder.NodeRef tray = b.Node("Curve/Fill Curve").From(floors, "Roof", "Curve");
			GraphBuilder.NodeRef trayUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.05f, 0)).From(tray, "Mesh", "Geometry");
			GraphBuilder.NodeRef terrace = b.Node("Mesh/Set Color").Set("Color", Garden).From(trayUp, "Geometry", "Geometry").Label("Planted terrace");

			b.Output(b.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(floors, "Mesh", "Geometry 2")
				.From(terrace, "Geometry", "Geometry 3"));
			return b.Graph;
		}
	}
}
