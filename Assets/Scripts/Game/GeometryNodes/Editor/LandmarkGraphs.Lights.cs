using System.Globalization;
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
		/// its lamp; its collider the tower and plinth. In the house style (the solarpunk revision, docs/solarpunk-building-review.md): a
		/// ring of planting on the plinth's ledge round the tower's foot, a sloping collar of solar panels round the lantern's foot on the
		/// gallery, the lantern round, and over it a white cap curving in two steps to a finial in place of the dark cone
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
			// (each piece stands a hair on the one under it, so they are solids apart: gallery top 0.245, solar to 0.698, lantern to 1.85)
			GraphBuilder.NodeRef solar = Prim(b, Cone(b, 16, 1.15f, 2.0f, 0.45f), At(0.473f), new Color(0.16f, 0.26f, 0.42f)).Label("Solar collar");
			GraphBuilder.NodeRef lantern = Prim(b, Cyl(b, 16, 1.1f, 1.15f), At(1.275f), new Color(0.62f, 0.78f, 0.9f)).Label("Lantern");
			GraphBuilder.NodeRef lamp = Prim(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.4f).Set("Subdivisions", 1), At(1.275f), new Color(1f, 0.86f, 0.56f)).Label("Lamp");
			GraphBuilder.NodeRef cap = Join(b,
				Prim(b, Cone(b, 16, 0.95f, 1.3f, 0.3f), At(2.002f), White),
				Prim(b, Cone(b, 16, 0.3f, 0.95f, 0.32f), At(2.314f), White),
				Prim(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.18f).Set("Subdivisions", 1), At(2.66f), White)).Label("White cap");
			GraphBuilder.NodeRef planting = Prim(b, b.Node("Mesh/Set Material").Set("Material Index", CivicGraphs.PlantsMaterial).From(LightRing(b, 2.25f, 2.55f, 0.35f), "Mesh", "Geometry"),
				new Vector3(0, 0.802f, 0), CivicGraphs.Hedge).Label("Planting round the foot");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Box Collider").From(Join(b, plinth, tower), "Geometry", "Geometry").Set("Name", "Harbour Light");
			b.Output(Join(b, solid, planting, gallery, solar, lantern, lamp, cap));
		}

		/// A ring from radius rIn to rOut, height tall, on y = 0: a rectangle turned round y, one closed solid
		private static GraphBuilder.NodeRef LightRing(GraphBuilder b, float rIn, float rOut, float height)
		{
			string Point(float x, float y) => string.Format(CultureInfo.InvariantCulture, "{0},{1},0", x, y);
			GraphBuilder.NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true)
				.Set("Points", string.Join("; ", Point(rIn, 0), Point(rOut, 0), Point(rOut, height), Point(rIn, height)));
			return b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 16).From(section, "Curve", "Profile");
		}
	}
}
