using GeometryNodes;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The harbour light: a coastal place's hero (Layout.Heroes), and taller, a lighthouse on a cape
	public static partial class LandmarkGraphs
	{
		/// Makes (or remakes, keeping its asset id) the harbour light's graph on its own
		public static GeometryGraph CreateHarbourLight()
		{
			GeometryGraph graph = Save("Harbour Light", HarbourLight);
			AssetDatabase.SaveAssets();
			return graph;
		}

		/// A white tower Height tall, tapering, on a stone plinth: a gallery round its top, the lantern of light glass over it with
		/// its lamp, and a dark cap; its collider the tower and plinth
		private static void HarbourLight(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0).Parameter("Height", ValueKind.Float, 12f, 6, 30, hasRange: true);
			// (the plinth runs on below the floor line as far as its footprint falls on a hero's steepest ground, GroundRule.Depth at HeroSlope,
			// so it meets falling ground: Majeric's review, "a foundation that makes the building look like it's actually standing on the ground")
			float below = GroundRule.Depth(5.4f, GroundRule.HeroSlope);
			GraphBuilder.NodeRef plinth = Prim(b, Cyl(b, 12, 2.7f, 0.8f + below), new Vector3(0, (0.8f - below) / 2, 0), RuinWallNode.StoneLight).Label("Plinth");
			GraphBuilder.NodeRef unit = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.5f, 0)).From(Cone(b, 12, 1.5f, 2.2f, 1), "Mesh", "Geometry");
			GraphBuilder.NodeRef tower = b.Node("Mesh/Set Color").Set("Color", White).From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.8f, 0))
				.From(Vec(b, 1f, "Height", 1f), "Vector", "Scale").From(unit, "Geometry", "Geometry"), "Geometry", "Geometry").Label("Tower");
			GraphBuilder.NodeRef top = M(b, "Add", "Height", 0.8f).Label("Top of the tower");
			GraphBuilder.NodeRef At(float up) => Vec(b, 0f, M(b, "Add", top, up), 0f);
			GraphBuilder.NodeRef gallery = Prim(b, Cyl(b, 12, 2.3f, 0.25f), At(0.12f), White).Label("Gallery");
			GraphBuilder.NodeRef lantern = Prim(b, Cyl(b, 8, 1.1f, 1.6f), At(1.05f), new Color(0.62f, 0.78f, 0.9f)).Label("Lantern");
			GraphBuilder.NodeRef lamp = Prim(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.45f).Set("Subdivisions", 1), At(1.05f), new Color(1f, 0.86f, 0.56f)).Label("Lamp");
			GraphBuilder.NodeRef cap = Prim(b, Cone(b, 8, 0.05f, 1.3f, 1f), At(2.35f), new Color(0.30f, 0.35f, 0.40f)).Label("Cap");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Box Collider").From(Join(b, plinth, tower), "Geometry", "Geometry").Set("Name", "Harbour Light");
			b.Output(Join(b, solid, gallery, lantern, lamp, cap));
		}
	}
}
