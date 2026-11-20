using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The villages' own solarpunk, earthen where the city is white and blue (Majeric, 2026-10-01: "Maybe villages
	/// have a different kind of 'solarpunk'"), after Temp/village-reference: cob earth houses with raked glass
	/// fronts, perforated wind towers, planted roofs, pergolas, shade sails, raised beds and low cob garden walls.
	/// Built entirely as a hierarchy of graphs (Majeric's mandate for the landscape): Earth House is a body for For
	/// Each Region (Region, Seed, Paths) that loads its parts (Cob Shell, Planted Roof, Glazed Front, Entrance, Wind
	/// Tower) and props as Node Groups; each part is plain nodes, so every piece can be opened and changed in the
	/// graph window. All are assets in Assets/GeometryNodes/Village.
	public static class VillageGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Village";

		/// The earthen stucco's material slot (the walls); everything else stays on slot 0's vertex colours
		public const int StuccoSlot = 2;

		// Flat colours, Quaternius's middle ground. Glass has alpha 0: the structure shaders make it glossy, so it
		// reflects the sky (a darker base keeps it reading as glass)
		public static readonly Color Cob = new(0.84f, 0.68f, 0.46f);
		public static readonly Color CobRose = new(0.82f, 0.62f, 0.46f);
		public static readonly Color CobLight = new(0.89f, 0.76f, 0.56f);
		public static readonly Color Glass = new(0.28f, 0.42f, 0.58f, 0f);
		public static readonly Color Orb = new(0.66f, 0.84f, 0.90f, 0f);
		public static readonly Color Brass = new(0.80f, 0.60f, 0.26f);
		public static readonly Color Hole = new(0.24f, 0.16f, 0.10f);
		public static readonly Color DoorWood = new(0.52f, 0.32f, 0.17f);
		public static readonly Color DarkTimber = new(0.33f, 0.23f, 0.15f);
		public static readonly Color Timber = new(0.50f, 0.34f, 0.20f);
		public static readonly Color Moss = new(0.42f, 0.55f, 0.25f);
		public static readonly Color Soil = new(0.38f, 0.29f, 0.19f);
		public static readonly Color Vine = new(0.36f, 0.52f, 0.22f);
		public static readonly Color VineLight = new(0.48f, 0.62f, 0.26f);
		public static readonly Color Canvas = new(0.95f, 0.93f, 0.87f);
		public static readonly Color Lavender = new(0.58f, 0.46f, 0.78f);
		public static readonly Color Barrel = new(0.36f, 0.50f, 0.56f);
		public static readonly Color BarrelBand = new(0.26f, 0.36f, 0.40f);
		public static readonly Color Panel = new(0.14f, 0.20f, 0.38f);
		public static readonly Color PanelFrame = new(0.62f, 0.64f, 0.66f);
		public static readonly Color FieldStone = new(0.66f, 0.60f, 0.50f);

		/// The shell's batter (how far its walls step in by the top, m): fixed, as the glazed front's fit assumes it
		private const float Batter = 1.3f;

		/// The cob wall's profile as (share of the batter stepped in, share of the height): nearly upright at the
		/// foot, rounding over at the top as cob does
		private const string WallProfile = "0,0,0; 0.04,0.17,0; 0.30,0.62,0; 0.64,0.89,0; 1,1,0";

		/// The share of the batter stepped in at the glazing's top (0.8 of the height), read off WallProfile
		private const float BatterAtGlassTop = 0.527f;

		private static GeometryGraph _shell, _roof, _glazed, _entrance, _tower, _lavender;
		private static GeometryGraph _pergola, _sail, _bed, _wall, _barrel, _solar;

		[MenuItem("Tools/Geometry Nodes/Create Village Graphs")]
		private static void Menu() => CreateAll();

		/// Makes (or remakes, keeping their asset ids) the parts, the props and the house; returns the Earth House
		public static GeometryGraph CreateAll()
		{
			Directory.CreateDirectory(Folder);
			_shell = Save("Cob Shell", CobShell);
			_roof = Save("Planted Roof", PlantedRoof);
			_glazed = Save("Glazed Front", GlazedFront);
			_entrance = Save("Entrance", Entrance);
			_tower = Save("Wind Tower", WindTower);
			_lavender = Save("Lavender", LavenderClumps);
			_pergola = Save("Pergola", Pergola);
			_sail = Save("Shade Sail", ShadeSail);
			_bed = Save("Raised Bed", RaisedBed);
			_wall = Save("Garden Wall", GardenWall);
			_barrel = Save("Water Barrel", WaterBarrel);
			_solar = Save("Solar Panel", SolarPanel);
			GeometryGraph house = Save("Earth House", EarthHouse);
			AssetDatabase.SaveAssets();
			return house;
		}

		public static GeometryGraph Load() => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/Earth House.asset"));

		// ---- the house

		/// An earth house on its plot. The seed picks its size, which side of the front the glass takes (the door
		/// takes the other), which back shoulder the wind tower stands on and how tall it is, how many glazed bays,
		/// one of two earth colours, and whether there's a pergola over the door, a solar panel on the roof, a shade
		/// sail in the side yard and a second raised bed. The house is set back in the plot; a front garden with
		/// raised beds, a water barrel and low cob walls (a gap at the door for the path) lies before it, lavender
		/// round its sides and back. Everything stands on the Foundation's height under the house.
		private static void EarthHouse(GraphBuilder b)
		{
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			GraphBuilder.NodeRef frame = b.Node("Building/Plot Frame").FromInput("Region", "Plot").FromInput("Paths", "Face Towards").Label("The plot, facing its path");
			V plotW = V.Of(frame, "Width");
			V plotD = V.Of(frame, "Depth");

			// The seed's choices
			V side = V.Of(b.Node("Utility/Switch").From(Chance(b, 1, 0.5f), "Value", "Switch").Set("False", -1f).Set("True", 1f).Label("Glass side"), "Output");
			V towerSide = V.Of(b.Node("Utility/Switch").From(Chance(b, 2, 0.5f), "Value", "Switch").Set("False", -1f).Set("True", 1f).Label("Tower side"), "Output");
			GraphBuilder.NodeRef w = M(b, "Minimum", M(b, "Subtract", plotW, 3.6f), Rnd(b, 3, 7.0f, 9.2f)).Label("House width");
			GraphBuilder.NodeRef d = M(b, "Minimum", M(b, "Subtract", plotD, 3.8f), Rnd(b, 4, 5.4f, 6.4f)).Label("House depth");
			GraphBuilder.NodeRef h = Rnd(b, 5, 3.4f, 4.0f).Label("Wall height");
			GraphBuilder.NodeRef halfW = M(b, "Multiply", w, 0.5f);
			GraphBuilder.NodeRef halfD = M(b, "Multiply", d, 0.5f);
			V wallColour = V.Of(b.Node("Utility/Switch").Setting("Type", "Color").From(Chance(b, 6, 0.5f), "Value", "Switch")
				.Set("False", Cob).Set("True", CobRose).Label("Earth colour"), "Output");

			// The shell and its planted roof on the footprint
			GraphBuilder.NodeRef footprint = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 2.6f).Set("Resolution", 28)
				.From(w, "Value", "Width").From(d, "Value", "Depth").Label("Footprint");
			GraphBuilder.NodeRef shell = wallColour.To(Group(b, _shell).From(footprint, "Curve", "Footprint").From(h, "Value", "Height").Set("Batter", Batter), "Color");
			GraphBuilder.NodeRef roof = wallColour.To(Group(b, _roof).From(footprint, "Curve", "Footprint").From(h, "Value", "Height").Set("Batter", Batter)
				.FromInput("Seed", "Seed"), "Color");

			// The glazed front on one side of the front, its top tucked under the leaning wall at 0.8 of its height
			GraphBuilder.NodeRef bays = Rnd(b, 7, 3, 5, "Int").Label("Glazed bays");
			GraphBuilder.NodeRef glassW = M(b, "Minimum", M(b, "Multiply", bays, 0.95f), M(b, "Multiply", w, 0.45f));
			GraphBuilder.NodeRef glassX = M(b, "Multiply", M(b, "Multiply", w, 0.2f), side);
			GraphBuilder.NodeRef glassH = M(b, "Multiply", h, 0.8f);
			GraphBuilder.NodeRef glassTop = M(b, "Subtract", M(b, "Multiply", FrontShare(b, glassX, halfW), halfD), Batter * BatterAtGlassTop + 0.15f);
			GraphBuilder.NodeRef glazed = Place(b, wallColour.To(Group(b, _glazed).From(glassW, "Value", "Width").From(glassH, "Value", "Height")
				.From(M(b, "Multiply", glassH, 0.62f), "Value", "Run").From(bays, "Value", "Bays"), "Color"), Vec(b, glassX, 0f, glassTop));

			// The entrance on the other side, standing 0.2 m proud of the wall's foot
			GraphBuilder.NodeRef doorAt = M(b, "Multiply", M(b, "Multiply", w, -0.22f), side).Label("Door, opposite the glass");
			GraphBuilder.NodeRef doorZ = M(b, "Add", M(b, "Multiply", FrontShare(b, doorAt, halfW), halfD), 0.2f);
			GraphBuilder.NodeRef entrance = Place(b, wallColour.To(Group(b, _entrance), "Color"), Vec(b, doorAt, 0f, doorZ));
			GraphBuilder.NodeRef pergola = Place(b, Group(b, _pergola).Set("Width", 2.8f).Set("Depth", 2.0f).Set("Height", 2.8f), Vec(b, doorAt, 0f, M(b, "Add", doorZ, 1.0f)));

			// The wind tower at a back shoulder, well over the roof: the house's hero piece
			GraphBuilder.NodeRef tower = Place(b, wallColour.To(Group(b, _tower).From(M(b, "Add", h, Rnd(b, 9, 1.3f, 2.1f)), "Value", "Height")
				.From(Rnd(b, 10, 1.05f, 1.3f), "Value", "Radius"), "Color"),
				Vec(b, M(b, "Multiply", M(b, "Multiply", halfW, 0.78f), towerSide), 0f, M(b, "Multiply", halfD, -0.35f)));
			GraphBuilder.NodeRef solar = Place(b, Group(b, _solar),
				Vec(b, M(b, "Multiply", M(b, "Multiply", halfW, -0.3f), towerSide), M(b, "Subtract", h, 0.2f), M(b, "Multiply", halfD, -0.2f)));

			// Lavender round the sides and back, 0.45 m out from the wall's foot
			GraphBuilder.NodeRef border = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 0.75f)
				.From(b.Node("Curve/Offset Curve").From(footprint, "Curve", "Curve").Set("Offset", 0.45f), "Curve", "Curve");
			GraphBuilder.NodeRef front = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector"), "Z", "A")
				.From(M(b, "Multiply", halfD, 0.25f), "Value", "B");
			GraphBuilder.NodeRef sides = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(border, "Points", "Geometry").From(front, "Result", "Selection").Label("Not across the front");

			GraphBuilder.NodeRef house = Join(b, shell, roof, glazed, tower, Maybe(b, solar, 12, 0.6f));
			// Set back 0.7 m from the plot's back edge, leaving a front garden
			GraphBuilder.NodeRef houseZ = M(b, "Add", M(b, "Multiply", M(b, "Subtract", d, plotD), 0.5f), 0.7f);
			GraphBuilder.NodeRef SetBack(GraphBuilder.NodeRef part) => b.Node("Geometry/Transform").From(part, "Geometry", "Geometry").From(Vec(b, 0f, 0f, houseZ), "Vector", "Translation");
			GraphBuilder.NodeRef houseLocal = SetBack(house).Label("House, set back");

			// The garden, in the plot's frame (front edge at plotD / 2). The sail is tied to the house's wall on the
			// door's side and spreads over the side yard to two posts
			GraphBuilder.NodeRef plotFront = M(b, "Multiply", plotD, 0.5f);
			GraphBuilder.NodeRef halfPlotW = M(b, "Multiply", plotW, 0.5f);
			GraphBuilder.NodeRef sideYard = M(b, "Subtract", halfPlotW, halfW);
			GraphBuilder.NodeRef sailSide = M(b, "Multiply", side, -1f);
			GraphBuilder.NodeRef sail = b.Node("Geometry/Transform").From(Group(b, _sail).From(M(b, "Add", sideYard, 0.35f), "Value", "Width").Set("Depth", 2.6f).Set("Height", 2.8f), "Geometry", "Geometry")
				.From(Vec(b, M(b, "Multiply", M(b, "Subtract", halfW, 0.75f), sailSide), 0f, M(b, "Add", houseZ, 0.2f)), "Vector", "Translation")
				.From(Vec(b, 0f, M(b, "Multiply", M(b, "Add", side, 1f), 90f), 0f), "Vector", "Rotation").Label("Shade Sail");
			GraphBuilder.NodeRef bedX = M(b, "Multiply", M(b, "Multiply", halfW, 0.55f), side);
			GraphBuilder.NodeRef bedZ = M(b, "Subtract", plotFront, 1.2f);
			GraphBuilder.NodeRef bed = Place(b, Group(b, _bed).Set("Radius", 0.7f), Vec(b, bedX, 0f, bedZ));
			GraphBuilder.NodeRef bed2 = Place(b, Group(b, _bed).Set("Radius", 0.55f), Vec(b, M(b, "Add", bedX, M(b, "Multiply", side, 1.7f)), 0f, M(b, "Subtract", bedZ, 0.3f)));
			GraphBuilder.NodeRef barrel = Place(b, Group(b, _barrel), Vec(b, M(b, "Subtract", doorAt, M(b, "Multiply", side, 1.3f)), 0f, M(b, "Add", houseZ, M(b, "Subtract", doorZ, 0.25f))));

			// Low cob walls along the front, a 2 m gap at the door for the path
			GraphBuilder.NodeRef wallZ = M(b, "Subtract", plotFront, 0.45f);
			GraphBuilder.NodeRef leftStart = M(b, "Add", M(b, "Multiply", plotW, -0.5f), 0.5f);
			GraphBuilder.NodeRef leftEnd = M(b, "Subtract", doorAt, 1.0f);
			GraphBuilder.NodeRef rightStart = M(b, "Add", doorAt, 1.0f);
			GraphBuilder.NodeRef rightEnd = M(b, "Subtract", halfPlotW, 0.5f);
			GraphBuilder.NodeRef GardenWallFrom(GraphBuilder.NodeRef start, GraphBuilder.NodeRef end) => Place(b,
				wallColour.To(Group(b, _wall).Set("Height", 0.6f).Set("Bow", 0.5f).From(M(b, "Subtract", end, start), "Value", "Length"), "Color"),
				Vec(b, M(b, "Multiply", M(b, "Add", start, end), 0.5f), 0f, wallZ));
			GraphBuilder.NodeRef[] gardenItems = new[] { bed, Join(b, Maybe(b, bed2, 14, 0.5f)), barrel, GardenWallFrom(leftStart, leftEnd), GardenWallFrom(rightStart, rightEnd) };
			// Fixed to the house: they keep its height and only reach down to the ground
			GraphBuilder.NodeRef fixedToHouse = Join(b, Maybe(b, sail, 13, 0.5f), Maybe(b, SetBack(pergola), 11, 0.7f), SetBack(entrance));

			// Stand it all on the ground under the house: the footprint on the plot, Foundation's height
			GraphBuilder.NodeRef footprintBack = b.Node("Geometry/Transform").From(footprint, "Curve", "Geometry").From(Vec(b, 0f, 0f, houseZ), "Vector", "Translation");
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", 0.3f).Set("Color", FieldStone).From(OnPlot(b, frame, footprintBack), "Geometry", "Footprint");
			GraphBuilder.NodeRef centre = b.Node("Utility/Separate XYZ").From(frame, "Centre", "Vector");
			GraphBuilder.NodeRef lift = M(b, "Subtract", V.Of(foundation, "Base Height"), V.Of(centre, "Y"));
			GraphBuilder.NodeRef Lifted(GraphBuilder.NodeRef part) => b.Node("Geometry/Transform").From(part, "Geometry", "Geometry").From(Vec(b, 0f, lift, 0f), "Vector", "Translation");
			// The garden's pieces each settle on the ground under them, so on a slope none floats (one at a time: joined,
			// the lavender's ring and the beds would touch and move as one)
			GraphBuilder.NodeRef gardenOnGround = Join(b, gardenItems.Select(item => b.Node("Building/Settle on Ground").From(OnPlot(b, frame, Lifted(item)), "Geometry", "Geometry")
				.Label("On the ground")).ToArray());
			GraphBuilder.NodeRef fixedOnGround = b.Node("Building/Settle on Ground").Setting("Mode", "Reach Down").From(OnPlot(b, frame, Lifted(fixedToHouse)), "Geometry", "Geometry")
				.Label("Pergola, sail posts and the door's step down to the ground");
			GraphBuilder.NodeRef standing = b.Node("Building/Settle on Ground").Setting("Mode", "Reach Down").From(Join(b, foundation, OnPlot(b, frame, Lifted(houseLocal))), "Geometry", "Geometry")
				.Label("The house on its plot, its step and lavender down to the ground");
			// The lavender's spots set on the plot and each on the ground, then grown there
			GraphBuilder.NodeRef lavenderSpots = b.Node("Building/Settle on Ground").From(OnPlot(b, frame, Lifted(SetBack(sides))), "Geometry", "Geometry").Label("Lavender spots on the ground");
			GraphBuilder.NodeRef lavender = Group(b, _lavender).From(lavenderSpots, "Geometry", "Points").FromInput("Seed", "Seed");
			// With no plot given (a width of nothing) there is no house: the sizes below would be negative and turn it inside out
			GraphBuilder.NodeRef planned = plotW.To(b.Node("Utility/Compare").Setting("Operation", "Greater Than"), "A").Set("B", 0.5f);
			GraphBuilder.NodeRef everything = Join(b, standing, gardenOnGround, fixedOnGround, lavender);
			b.Output(b.Node("Utility/Switch").Setting("Type", "Geometry").From(planned, "Result", "Switch").From(everything, "Geometry", "True").Label("Only on a plot"), "Output");
		}

		/// How far forward the footprint's front reaches at x, as a share of its half depth: the superellipse
		/// (exponent 2.6) solved for z, (1 - |x / halfW|^2.6)^(1 / 2.6)
		private static GraphBuilder.NodeRef FrontShare(GraphBuilder b, V x, V halfW)
		{
			GraphBuilder.NodeRef across = M(b, "Power", M(b, "Absolute", M(b, "Divide", x, halfW), 0f), 2.6f);
			return M(b, "Power", M(b, "Maximum", M(b, "Subtract", 1f, across), 0.01f), 1 / 2.6f).Label("Front at x");
		}

		/// Geometry built in the plot's frame, set on the plot
		private static GraphBuilder.NodeRef OnPlot(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef local) =>
			b.Node("Geometry/Transform").From(local, "Geometry", "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation");

		// ---- the house's parts, each a graph built at the origin standing on y = 0

		/// The leaning cob walls: the wall profile, scaled to the batter and height, swept round the footprint
		private static void CobShell(GraphBuilder b)
		{
			Inputs(b, ("Footprint", null), ("Height", 3.2f), ("Batter", Batter), ("Color", Cob));
			// Closed by a chord from the top back to the foot, so the wall is a solid and the mesh a closed shell
			GraphBuilder.NodeRef profile = b.Node("Geometry/Transform").From(Text(b, WallProfile + "; 0,0,0"), "Curve", "Geometry").From(Vec(b, "Batter", "Height", 1f), "Vector", "Scale")
				.Label("Wall profile");
			GraphBuilder.NodeRef walls = b.Node("Building/Inset Sweep").FromInput("Footprint", "Footprint").From(profile, "Geometry", "Profile");
			b.Output(Stucco(b, walls, "Mesh", "Color"));
		}

		/// The roof: a 0.3 m rim round the top of the walls, the planted roof sunk 0.2 m inside it, bushes on it
		private static void PlantedRoof(GraphBuilder b)
		{
			Inputs(b, ("Footprint", null), ("Height", 3.2f), ("Batter", Batter), ("Seed", 0), ("Color", Cob));
			// The soil's outline is the open profile's last ring. The rim itself is a closed triangular section (0.3 m wide and
			// deep, 0.5 mm above the wall's top so its rings never lie on the shell's), the soil a slab 8 cm thick against it
			GraphBuilder.NodeRef profile = b.Node("Geometry/Transform").From(Text(b, "0,0,0; 0.3,0,0; 0.3,-0.2,0"), "Curve", "Geometry")
				.From(Vec(b, "Batter", "Height", 0f), "Vector", "Translation").Label("Rim profile, at the wall's top");
			GraphBuilder.NodeRef outline = b.Node("Building/Inset Sweep").FromInput("Footprint", "Footprint").From(profile, "Geometry", "Profile").Label("Soil outline");
			GraphBuilder.NodeRef rimProfile = b.Node("Geometry/Transform").From(Text(b, "0,0,0; 0.3,0,0; 0.3,-0.3,0; 0,0,0"), "Curve", "Geometry")
				.From(Vec(b, "Batter", M(b, "Add", "Height", 0.0005f), 0f), "Vector", "Translation").Label("Closed rim section");
			GraphBuilder.NodeRef rim = b.Node("Building/Inset Sweep").FromInput("Footprint", "Footprint").From(rimProfile, "Geometry", "Profile").Label("Rim");
			GraphBuilder.NodeRef soil = Paint(b, b.Node("Curve/Fill Curve").From(outline, "Inner", "Curve"), "Mesh", Moss);
			GraphBuilder.NodeRef soilBed = Slab(b, b.Node("Geometry/Transform").From(soil, "Geometry", "Geometry").Set("Translation", new Vector3(0, -0.08f, 0)), "Geometry", 0.08f, Moss)
				.Label("Soil slab");
			GraphBuilder.NodeRef spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 1.3f).Set("Density Max", 6f)
				.From(soil, "Geometry", "Mesh").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef size = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(0.7f, 0.5f, 0.7f)).Set("Max Vector", new Vector3(1.1f, 0.8f, 1.1f))
				.FromInput("Seed", "Seed");
			GraphBuilder.NodeRef light = b.Node("Input/Random Value").Setting("Type", "Bool").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry").From(light, "Value", "Selection");
			GraphBuilder.NodeRef Bushes(string port, Color colour) => b.Node("Point/Instance on Points").From(split, port, "Points")
				.From(Prim(b, Ico(b, 0.45f, 1), new Vector3(0, 0.15f, 0), colour), "Geometry", "Instance").From(size, "Value", "Scale")
				.From(b.Node("Input/Vector"), "Value", "Rotation");
			GraphBuilder.NodeRef bushes = b.Node("Point/Realize Instances").From(Join(b, Bushes("Selection", Vine), Bushes("Inverted", VineLight)), "Geometry", "Geometry").Label("Roof planting");
			b.Output(Join(b, Stucco(b, rim, "Mesh", "Color"), soilBed, bushes));
		}

		/// An earthship's glazing: a glass slope Run out from the wall's foot rising to Height at the origin, framed
		/// in timber (a mullion at each bay, a transom, sill and head), closed at the ends by cob cheeks and covered
		/// by a planted cob header that runs back into the shell
		private static void GlazedFront(GraphBuilder b)
		{
			Inputs(b, ("Width", 3f), ("Height", 2.6f), ("Run", 1.6f), ("Bays", 4), ("Color", Cob));
			GraphBuilder.NodeRef slope = M(b, "Square Root", M(b, "Add", M(b, "Power", "Height", 2f), M(b, "Power", "Run", 2f)), 0f).Label("Slope length");
			GraphBuilder.NodeRef tilt = Vec(b, M(b, "To Degrees", M(b, "Arctan2", "Height", "Run"), 0f), 0f, 0f).Label("Tilt");
			GraphBuilder.NodeRef middle = Vec(b, 0f, M(b, "Multiply", "Height", 0.5f), M(b, "Multiply", "Run", 0.5f));
			GraphBuilder.NodeRef glass = Box(b, Vec(b, "Width", 0.03f, slope), middle, Glass, tilt).Label("Glass");
			GraphBuilder.NodeRef transom = Box(b, Vec(b, "Width", 0.07f, 0.07f), middle, DarkTimber, tilt);
			GraphBuilder.NodeRef sill = Box(b, Vec(b, M(b, "Add", "Width", 0.24f), 0.16f, 0.16f), Vec(b, 0f, 0.08f, "Run"), DarkTimber);
			GraphBuilder.NodeRef head = Box(b, Vec(b, M(b, "Add", "Width", 0.24f), 0.16f, 0.16f), Vec(b, 0f, "Height", 0f), DarkTimber);

			// A mullion at each bay's side: a bar on points along the foot
			GraphBuilder.NodeRef halfWidth = M(b, "Multiply", "Width", 0.5f);
			GraphBuilder.NodeRef foot = b.Node("Curve/Curve Line").From(Vec(b, M(b, "Multiply", halfWidth, -1f), 0f, 0f), "Vector", "Start").From(Vec(b, halfWidth, 0f, 0f), "Vector", "End");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").From(foot, "Curve", "Curve").From(M(b, "Add", "Bays", 1f), "Value", "Count");
			GraphBuilder.NodeRef bar = Box(b, Vec(b, 0.08f, 0.1f, M(b, "Add", slope, 0.05f)), middle, DarkTimber, tilt);
			GraphBuilder.NodeRef mullions = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(bar, "Geometry", "Instance")
				.From(b.Node("Input/Vector"), "Value", "Rotation"), "Instances", "Geometry").Label("Mullions");

			// Cob cheeks filling the slope's sides from the wall's face (z = 0) to the glass's foot, their top in the glass's plane, and a header
			// over it standing out from the wall, planted. Both stop at the wall's face (Majeric's review, "Window intersects wall": they ran
			// 1.6 and 1.9 m back into the house; his call, "Cut it to the wall"). A cheek is the side's triangle (0, 0), (Run, 0), (0, Height)
			// in z and y, made as a prism a quarter metre thick and turned so the prism's x runs out along z, its z up y and its thickness along x
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { glass, transom, sill, head, mullions };
			GraphBuilder.NodeRef side = b.Node("Geometry/Transform").From(Text(b, "0,0,0; 1,0,0; 0,0,1", true), "Curve", "Geometry").From(Vec(b, "Run", 1f, "Height"), "Vector", "Scale");
			GraphBuilder.NodeRef wedge = b.Node("Building/Prism").From(side, "Geometry", "Outline").Set("Bottom", -0.125f).Set("Height", 0.25f);
			foreach (float s in new[] { -1f, 1f })
			{
				GraphBuilder.NodeRef x = M(b, "Multiply", M(b, "Add", halfWidth, 0.125f), s);
				GraphBuilder.NodeRef cheek = b.Node("Geometry/Transform").From(wedge, "Mesh", "Geometry").Set("Rotation", new Vector3(-90, -90, 0)).From(Vec(b, x, 0f, 0f), "Vector", "Translation");
				parts.Add(Stucco(b, cheek, "Geometry", "Color").Label("Cheek"));
			}

			parts.Add(Stucco(b, Box(b, Vec(b, M(b, "Add", "Width", 0.7f), 0.25f, 0.7f), Vec(b, 0f, M(b, "Add", "Height", 0.205f), 0.35f), Cob), "Geometry", "Color").Label("Header"));
			parts.Add(Box(b, Vec(b, M(b, "Add", "Width", 0.5f), 0.06f, 0.6f), Vec(b, 0f, M(b, "Add", "Height", 0.35f), 0.35f), Moss).Label("Planting on the header"));
			b.Output(Join(b, parts.ToArray()));
		}

		/// The entrance: a squared cob block (its face at z = 0, 1.2 m deep into the wall, sunk 0.6 m), an arched
		/// timber frame and door on its face, a stone step. The door fits the astronaut (a 2 m capsule).
		private static void Entrance(GraphBuilder b)
		{
			Inputs(b, ("Color", Cob));
			GraphBuilder.NodeRef block = Stucco(b, Box(b, new Vector3(1.9f, 3.75f, 1.2f), new Vector3(0, 1.275f, -0.6f), Cob), "Geometry", "Color");
			// Slabs, not bare fills: the frame 1 cm thick on the block's face, the door 1.5 cm on the frame, so each is a closed shell
			GraphBuilder.NodeRef frame = Slab(b, b.Node("Curve/Fill Curve").From(Text(b, Arch(0.68f, 2.58f, 0f), true), "Curve", "Curve"), "Mesh", 0.01f, DarkTimber).Label("Door frame");
			GraphBuilder.NodeRef door = Slab(b, b.Node("Curve/Fill Curve").From(Text(b, Arch(0.55f, 2.45f, 0.01f), true), "Curve", "Curve"), "Mesh", 0.015f, DoorWood).Label("Arched door");
			GraphBuilder.NodeRef step = Box(b, new Vector3(1.5f, 0.52f, 0.56f), new Vector3(0, -0.14f, 0.28f), FieldStone);
			b.Output(Join(b, block, frame, door, step));
		}

		/// The wind tower (the cob chimney full of holes): a beehive profile turned round, hexagonal holes on
		/// staggered rows round it (Rows on Revolve), a brass collar, rod, glass orb and spike on top
		private static void WindTower(GraphBuilder b)
		{
			Inputs(b, ("Radius", 1.15f), ("Height", 5f), ("Color", Cob), ("Segments", 18), ("Rows", 3), ("Holes", 6));
			GraphBuilder.NodeRef profile = b.Node("Geometry/Transform").From(Text(b, Beehive()), "Curve", "Geometry").From(Vec(b, "Radius", "Height", 1f), "Vector", "Scale").Label("Beehive profile");
			// The body's profile closed along the axis and across the foot, so the tower has a floor
			GraphBuilder.NodeRef solidProfile = b.Node("Geometry/Transform").From(Text(b, Beehive() + "; 0,0,0", true), "Curve", "Geometry").From(Vec(b, "Radius", "Height", 1f), "Vector", "Scale")
				.Label("Closed beehive profile");
			GraphBuilder.NodeRef body = Stucco(b, b.Node("Mesh/Revolve").Setting("Axis", "Y").FromInput("Segments", "Segments").From(solidProfile, "Geometry", "Profile"), "Mesh", "Color");
			GraphBuilder.NodeRef spots = b.Node("Point/Rows on Revolve").From(profile, "Geometry", "Profile").FromInput("Rows", "Rows").FromInput("Holes", "Count").Set("From", 0.15f).Set("To", 0.82f).Set("Offset", 0.03f);
			// Each hole a recess, not a flat patch: a hexagonal cob lip, bevelled, standing 8 cm proud round a dark
			// hexagon set back at the wall's face, its inner walls in shade (a triangle turned six times: 36 triangles a
			// hole, so 18 holes keep the house inside its 4000-triangle budget)
			GraphBuilder.NodeRef lip = Stucco(b, b.Node("Mesh/Revolve").Setting("Axis", "Z").Set("Segments", 6)
				.From(Text(b, "0.15,0,-0.06; 0.26,0,-0.06; 0.15,0,0.05", true), "Curve", "Profile"), "Mesh", "Color");
			// The dark hexagon is the base of a hexagonal pyramid pointing into the wall, so it is a closed shell
			GraphBuilder.NodeRef back = Prim(b, Cone(b, 6, 0.155f, 0.03f), new Vector3(0, 0, -0.035f), Hole, null, new Vector3(-90, 0, 0)).Label("Hole's dark back");
			GraphBuilder.NodeRef hole = Join(b, lip, back).Label("Recessed hole");
			GraphBuilder.NodeRef holes = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(hole, "Geometry", "Instance"), "Instances", "Geometry")
				.Label("Holes");
			GraphBuilder.NodeRef collar = Prim(b, Cyl(b, 8, 0.16f, 0.12f), Vec(b, 0f, M(b, "Add", "Height", 0.04f), 0f), Brass);
			GraphBuilder.NodeRef rod = Prim(b, Cyl(b, 6, 0.035f, 1.0f), Vec(b, 0f, M(b, "Add", "Height", 0.55f), 0f), Brass);
			GraphBuilder.NodeRef orb = Prim(b, Ico(b, 0.17f, 1), Vec(b, 0f, M(b, "Add", "Height", 0.62f), 0f), Orb);
			GraphBuilder.NodeRef spike = Prim(b, Cone(b, 6, 0.09f, 0.22f), Vec(b, 0f, M(b, "Add", "Height", 1.15f), 0f), Brass);
			b.Output(Join(b, body, holes, collar, rod, orb, spike));
		}

		/// Lavender clumps on points (a green base, a purple spike), sized at random
		private static void LavenderClumps(GraphBuilder b)
		{
			Inputs(b, ("Points", null), ("Seed", 0));
			GraphBuilder.NodeRef clump = Join(b, Prim(b, Cone(b, 5, 0.2f, 0.3f), new Vector3(0, 0.15f, 0), Vine), Prim(b, Cone(b, 5, 0.13f, 0.5f), new Vector3(0, 0.3f, 0), Lavender));
			GraphBuilder.NodeRef size = b.Node("Input/Random Value").Set("Min", 0.8f).Set("Max", 1.25f).FromInput("Seed", "Seed");
			GraphBuilder.NodeRef scale = Vec(b, size, size, size);
			b.Output(b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").FromInput("Points", "Points").From(clump, "Geometry", "Instance")
				.From(scale, "Vector", "Scale").From(b.Node("Input/Vector"), "Value", "Rotation"), "Instances", "Geometry"));
		}

		/// A beehive profile, unit radius at the foot and unit height: the radius falls slowly then faster to 0.38,
		/// then rounds over to the axis
		private static string Beehive()
		{
			List<Vector2> points = new List<Vector2>();
			foreach (float y in new[] { 0f, 0.12f, 0.26f, 0.4f, 0.54f, 0.68f, 0.8f, 0.9f })
			{
				points.Add(new Vector2(1 - 0.62f * Mathf.Pow(y / 0.9f, 1.4f), y));
			}
			points.Add(new Vector2(0.3f, 0.96f));
			points.Add(new Vector2(0.17f, 1f));
			points.Add(new Vector2(0, 1f));
			return string.Join("; ", points.Select(p => F(p.x) + "," + F(p.y) + ",0"));
		}

		/// An arched outline in XY at depth z, centred on x = 0, standing from y = 0: jambs and a round head,
		/// anticlockwise seen from +z so its fill faces +z
		internal static string Arch(float halfWidth, float height, float z, int steps = 6)
		{
			float spring = height - halfWidth;
			List<Vector3> points = new List<Vector3> { new(-halfWidth, 0, z), new(halfWidth, 0, z) };
			for (int i = 0; i <= steps; i++)
			{
				float a = Mathf.PI * i / steps;
				points.Add(new Vector3(Mathf.Cos(a) * halfWidth, spring + Mathf.Sin(a) * halfWidth, z));
			}

			return string.Join("; ", points.Select(p => F(p.x) + "," + F(p.y) + "," + F(p.z)));
		}

		internal static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

		// ---- the props, each a graph of its own built at the origin, standing on y = 0

		/// A timber pergola: four posts, two beams across the front and back, five rafters, vines over the top and
		/// one climbing a front post
		private static void Pergola(GraphBuilder b)
		{
			b.Parameter("Width", ValueKind.Float, 2.8f, 1.5f, 5, hasRange: true).Parameter("Depth", ValueKind.Float, 2.0f, 1.2f, 4, hasRange: true)
				.Parameter("Height", ValueKind.Float, 2.5f, 2.1f, 3.5f, hasRange: true);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			GraphBuilder.NodeRef halfH = M(b, "Multiply", "Height", 0.5f);
			foreach (float sx in new[] { -0.5f, 0.5f })
			{
				foreach (float sz in new[] { -0.5f, 0.5f })
				{
					parts.Add(Box(b, Vec(b, 0.14f, "Height", 0.14f), Vec(b, M(b, "Multiply", "Width", sx), halfH, M(b, "Multiply", "Depth", sz)), Timber));
				}
			}

			foreach (float sz in new[] { -0.5f, 0.5f })
			{
				parts.Add(Box(b, Vec(b, M(b, "Add", "Width", 0.5f), 0.16f, 0.12f), Vec(b, 0f, M(b, "Add", "Height", 0.08f), M(b, "Multiply", "Depth", sz)), Timber));
			}
			for (int i = 0; i < 5; i++)
			{
				parts.Add(Box(b, Vec(b, 0.08f, 0.12f, M(b, "Add", "Depth", 0.6f)), Vec(b, M(b, "Multiply", "Width", i / 4f - 0.5f), M(b, "Add", "Height", 0.22f), 0f), Timber));
			}
			parts.Add(Blob(b, Vec(b, M(b, "Multiply", "Width", -0.22f), M(b, "Add", "Height", 0.32f), M(b, "Multiply", "Depth", 0.12f)), new Vector3(1.5f, 0.35f, 0.9f), Vine));
			parts.Add(Blob(b, Vec(b, M(b, "Multiply", "Width", 0.25f), M(b, "Add", "Height", 0.3f), M(b, "Multiply", "Depth", -0.15f)), new Vector3(1.1f, 0.3f, 1.2f), VineLight));
			parts.Add(Blob(b, Vec(b, M(b, "Multiply", "Width", 0.5f), M(b, "Multiply", "Height", 0.62f), M(b, "Multiply", "Depth", 0.5f)), new Vector3(0.4f, 1.6f, 0.4f), Vine));
			b.Output(Join(b, parts.ToArray()));
		}

		/// A triangular white shade sail tied to a wall at the origin (Height up) and spread Width out along +x to
		/// two posts Depth apart, its free corners a little lower; a table and two benches under it
		private static void ShadeSail(GraphBuilder b)
		{
			b.Parameter("Width", ValueKind.Float, 2.4f, 1, 5, hasRange: true).Parameter("Depth", ValueKind.Float, 2.6f, 1, 5, hasRange: true)
				.Parameter("Height", ValueKind.Float, 2.5f, 2.1f, 3.5f, hasRange: true);
			// Unit triangle: the tie at the origin, the free corners at x = 1, 0.25 m and 0.1 m lower
			GraphBuilder.NodeRef triangle = b.Node("Geometry/Transform").From(Text(b, "0,0,0; 1,-0.25,0.5; 1,-0.1,-0.5", true), "Curve", "Geometry")
				.From(Vec(b, "Width", 1f, "Depth"), "Vector", "Scale").From(Vec(b, 0f, "Height", 0f), "Vector", "Translation");
			GraphBuilder.NodeRef top = b.Node("Curve/Fill Curve").From(triangle, "Geometry", "Curve");
			// (the canvas 3 cm thick: the triangle pushed up into a plate and closed under, not two faces back to back; Majeric, 2026-11-20,
			// "not have any planes")
			GraphBuilder.NodeRef plate = b.Node("Mesh/Extrude Faces").From(top, "Mesh", "Mesh").Set("Offset", new Vector3(0, 0.03f, 0));
			GraphBuilder.NodeRef sail = Paint(b, Join(b, plate, b.Node("Mesh/Flip Faces").From(top, "Mesh", "Mesh")), "Geometry", Canvas).Label("Sail, a thin plate");
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { sail, Box(b, new Vector3(0.12f, 0.12f, 0.12f), Vec(b, 0f, "Height", 0f), Brass) };
			foreach ((float z, float drop) in new[] { (0.5f, 0.25f), (-0.5f, 0.1f) })
			{
				GraphBuilder.NodeRef post = M(b, "Subtract", "Height", drop - 0.15f);
				parts.Add(Box(b, Vec(b, 0.1f, post, 0.1f), Vec(b, "Width", M(b, "Multiply", post, 0.5f), M(b, "Multiply", "Depth", z)), Timber));
			}

			GraphBuilder.NodeRef table = M(b, "Multiply", "Width", 0.6f);
			parts.Add(Box(b, new Vector3(0.6f, 0.06f, 1.0f), Vec(b, table, 0.72f, 0f), Timber));
			parts.Add(Box(b, new Vector3(0.12f, 0.72f, 0.12f), Vec(b, table, 0.36f, 0f), Timber));
			foreach (float dx in new[] { -0.62f, 0.62f })
			{
				GraphBuilder.NodeRef x = M(b, "Add", table, dx);
				parts.Add(Box(b, new Vector3(0.3f, 0.06f, 1.0f), Vec(b, x, 0.42f, 0f), Timber));
				parts.Add(Box(b, new Vector3(0.1f, 0.42f, 0.1f), Vec(b, x, 0.21f, 0f), Timber));
			}

			b.Output(Join(b, parts.ToArray()));
		}

		/// A round raised bed: a field-stone ring 0.45 m high (sunk half a metre for uneven ground), soil, greens
		/// and lavender
		private static void RaisedBed(GraphBuilder b)
		{
			b.Parameter("Radius", ValueKind.Float, 0.7f, 0.3f, 2, hasRange: true);
			GraphBuilder.NodeRef ring = Prim(b, b.Node("Mesh/Cylinder").Set("Vertices", 10).FromInput("Radius", "Radius").Set("Depth", 0.95f), new Vector3(0, -0.025f, 0), FieldStone);
			GraphBuilder.NodeRef soil = Prim(b, b.Node("Mesh/Cylinder").Set("Vertices", 10).From(M(b, "Subtract", "Radius", 0.08f), "Value", "Radius").Set("Depth", 0.04f),
				new Vector3(0, 0.46f, 0), Soil);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { ring, soil };
			foreach ((float x, float z, Color c) in new[] { (0.3f, 0.15f, Vine), (-0.25f, -0.3f, VineLight) })
			{
				parts.Add(Blob(b, Vec(b, M(b, "Multiply", "Radius", x), 0.62f, M(b, "Multiply", "Radius", z)), new Vector3(0.7f, 0.55f, 0.7f), c));
			}
			foreach ((float x, float z) in new[] { (-0.4f, 0.3f), (0.35f, -0.4f), (0f, 0.55f) })
			{
				parts.Add(Prim(b, Cone(b, 5, 0.12f, 0.4f), Vec(b, M(b, "Multiply", "Radius", x), 0.68f, M(b, "Multiply", "Radius", z)), Lavender));
			}
			b.Output(Join(b, parts.ToArray()));
		}

		/// A low curved cob garden wall along x, Length long, bowing Bow back towards -z: a rounded-top section
		/// (sunk 0.7 of its height for uneven ground) swept along a curve
		private static void GardenWall(GraphBuilder b)
		{
			b.Parameter("Length", ValueKind.Float, 4f, 0.5f, 20, hasRange: true).Parameter("Bow", ValueKind.Float, 0.35f, -2, 2, hasRange: true)
				.Parameter("Height", ValueKind.Float, 0.7f, 0.3f, 1.5f, hasRange: true).Parameter("Thickness", ValueKind.Float, 0.35f, 0.1f, hasRange: true)
				.Parameter("Color", ValueKind.Color, CobLight);
			GraphBuilder.NodeRef half = M(b, "Multiply", "Length", 0.5f);
			GraphBuilder.NodeRef curve = b.Node("Curve/Quadratic Bezier").Set("Resolution", 8).From(Vec(b, M(b, "Multiply", half, -1f), 0f, 0f), "Vector", "Start")
				.From(Vec(b, 0f, 0f, M(b, "Multiply", "Bow", -2f)), "Vector", "Middle").From(Vec(b, half, 0f, 0f), "Vector", "End");
			GraphBuilder.NodeRef section = b.Node("Geometry/Transform").From(Text(b, "-0.5,-0.7,0; -0.5,0.85,0; -0.22,1,0; 0.22,1,0; 0.5,0.85,0; 0.5,-0.7,0", true), "Curve", "Geometry")
				.From(Vec(b, "Thickness", "Height", 1f), "Vector", "Scale").Label("Section");
			GraphBuilder.NodeRef wall = b.Node("Curve/Curve to Mesh").From(curve, "Curve", "Curve").From(section, "Geometry", "Profile Curve").Set("Fill Caps", true);
			b.Output(Stucco(b, wall, "Mesh", "Color"));
		}

		/// A rain barrel: a blue-grey drum with two bands and a lid
		private static void WaterBarrel(GraphBuilder b) => b.Output(Join(b,
			Prim(b, Cyl(b, 10, 0.32f, 0.9f), new Vector3(0, 0.45f, 0), Barrel),
			Prim(b, Cyl(b, 10, 0.335f, 0.06f), new Vector3(0, 0.2f, 0), BarrelBand),
			Prim(b, Cyl(b, 10, 0.335f, 0.06f), new Vector3(0, 0.7f, 0), BarrelBand),
			Prim(b, Cyl(b, 10, 0.3f, 0.04f), new Vector3(0, 0.92f, 0), BarrelBand)));

		/// A small solar panel on a timber stand, tipped 25 degrees up at the back
		private static void SolarPanel(GraphBuilder b)
		{
			Vector3 tilt = new Vector3(25, 0, 0);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Box(b, new Vector3(1.5f, 0.05f, 0.95f), new Vector3(0, 0.5f, 0), Panel, tilt),
				Box(b, new Vector3(1.56f, 0.03f, 1.01f), new Vector3(0, 0.47f, 0), PanelFrame, tilt),
			};
			foreach (float x in new[] { -0.6f, 0.6f })
			{
				parts.Add(Box(b, new Vector3(0.07f, 0.72f, 0.07f), new Vector3(x, 0.36f, -0.3f), Timber));
				parts.Add(Box(b, new Vector3(0.07f, 0.3f, 0.07f), new Vector3(x, 0.15f, 0.3f), Timber));
			}

			b.Output(Join(b, parts.ToArray()));
		}

		// ---- building blocks

		/// A value for a port: a constant, a graph input's name, or a node's output
		internal readonly struct V
		{
			public readonly float Constant;
			public readonly string Input;
			public readonly GraphBuilder.NodeRef Node;
			public readonly string Port;

			private V(float constant, string input, GraphBuilder.NodeRef node, string port)
			{
				Constant = constant;
				Input = input;
				Node = node;
				Port = port;
			}

			public static implicit operator V(float f) => new(f, null, default, null);
			public static implicit operator V(string input) => new(0, input, default, null);
			public static implicit operator V(GraphBuilder.NodeRef n) => new(0, null, n, "Value");
			public static V Of(GraphBuilder.NodeRef n, string port) => new(0, null, n, port);

			public GraphBuilder.NodeRef To(GraphBuilder.NodeRef target, string port)
			{
				if (Port != null)
				{
					return target.From(Node, Port, port);
				}
				if (Input != null)
				{
					return target.FromInput(Input, port);
				}
				return target.Set(port, Constant);
			}
		}

		/// Declares a part graph's inputs: (name, default), the kind from the default (null: Geometry)
		internal static void Inputs(GraphBuilder b, params (string name, object value)[] inputs)
		{
			foreach ((string name, object value) in inputs)
			{
				ValueKind kind = value switch { null => ValueKind.Geometry, int => ValueKind.Int, float => ValueKind.Float, Color => ValueKind.Color, _ => ValueKind.Float };
				b.Parameter(name, kind, value);
			}
		}

		internal static GraphBuilder.NodeRef Group(GraphBuilder b, GeometryGraph graph) => b.Node("Group/Node Group").Set("Graph", graph).Label(graph.name);

		internal static GraphBuilder.NodeRef Text(GraphBuilder b, string points, bool cyclic = false) =>
			b.Node("Curve/Curve From Points").Setting("Cyclic", cyclic).Set("Points", points);

		/// A flat fill made solid: pushed a thickness along its normal, its flipped copy closing it behind, painted
		internal static GraphBuilder.NodeRef Slab(GraphBuilder b, GraphBuilder.NodeRef fill, string port, float thickness, Color colour)
		{
			GraphBuilder.NodeRef front = b.Node("Mesh/Extrude Faces").From(fill, port, "Mesh").Set("Offset Scale", thickness);
			GraphBuilder.NodeRef behind = b.Node("Mesh/Flip Faces").From(fill, port, "Mesh");
			return Paint(b, Join(b, front, behind), "Geometry", colour);
		}

		/// Earthen stucco: painted with a colour input's name or a colour, on the stucco material slot
		private static GraphBuilder.NodeRef Stucco(GraphBuilder b, GraphBuilder.NodeRef mesh, string port, object colour) =>
			b.Node("Mesh/Set Material").From(Paint(b, mesh, port, colour), "Geometry", "Geometry").Set("Material Index", StuccoSlot);

		internal static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef mesh, string port, object colour)
		{
			GraphBuilder.NodeRef paint = b.Node("Mesh/Set Color").From(mesh, port, "Geometry");
			return colour is Color c ? paint.Set("Color", c) : paint.FromInput((string)colour, "Color");
		}

		internal static GraphBuilder.NodeRef M(GraphBuilder b, string op, V a, V c) =>
			c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B");

		internal static GraphBuilder.NodeRef Vec(GraphBuilder b, V x, V y, V z) =>
			z.To(y.To(x.To(b.Node("Utility/Combine XYZ"), "X"), "Y"), "Z");

		/// A random number from the plot's seed; salt picks which (wired from an Integer node, as Random Value
		/// ignores an ID that isn't connected)
		internal static GraphBuilder.NodeRef Rnd(GraphBuilder b, int salt, float min, float max, string type = "Float") =>
			b.Node("Input/Random Value").Setting("Type", type).Set("Min", min).Set("Max", max)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		internal static GraphBuilder.NodeRef Chance(GraphBuilder b, int salt, float probability) =>
			b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", probability)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		/// Kept on a chance from the seed (salt picks which), else nothing
		internal static GraphBuilder.NodeRef Maybe(GraphBuilder b, GraphBuilder.NodeRef part, int salt, float probability) =>
			b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, salt, probability), "Value", "Switch").From(part, "Geometry", "True");

		/// A Node Group's geometry moved to a place
		internal static GraphBuilder.NodeRef Place(GraphBuilder b, GraphBuilder.NodeRef group, GraphBuilder.NodeRef at) =>
			b.Node("Geometry/Transform").From(group, "Geometry", "Geometry").From(at, "Vector", "Translation").Label(group.Data.label);

		internal static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth) =>
			b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth);

		internal static GraphBuilder.NodeRef Cone(GraphBuilder b, int sides, float radius, float depth) =>
			b.Node("Mesh/Cone").Set("Vertices", sides).Set("Radius Bottom", radius).Set("Radius Top", 0f).Set("Depth", depth);

		internal static GraphBuilder.NodeRef Ico(GraphBuilder b, float radius, int subdivisions) =>
			b.Node("Mesh/Ico Sphere").Set("Radius", radius).Set("Subdivisions", subdivisions);

		/// A mesh moved (to a Vector3 or a Combine XYZ), scaled and turned (a Vector3 or a Combine XYZ), painted
		internal static GraphBuilder.NodeRef Prim(GraphBuilder b, GraphBuilder.NodeRef mesh, object at, Color colour, Vector3? scale = null, object rotation = null)
		{
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Scale", scale ?? Vector3.one).From(mesh, "Mesh", "Geometry");
			if (at is GraphBuilder.NodeRef n)
			{
				moved.From(n, "Vector", "Translation");
			}
			else
			{
				moved.Set("Translation", (Vector3)at);
			}
			if (rotation is GraphBuilder.NodeRef r)
			{
				moved.From(r, "Vector", "Rotation");
			}
			else
			{
				moved.Set("Rotation", rotation is Vector3 v ? v : Vector3.zero);
			}
			return b.Node("Mesh/Set Color").From(moved, "Geometry", "Geometry").Set("Color", colour);
		}

		/// A box of a size (a Vector3 or a Combine XYZ) centred at a place, turned
		internal static GraphBuilder.NodeRef Box(GraphBuilder b, object size, object at, Color colour, object rotation = null)
		{
			GraphBuilder.NodeRef cube = b.Node("Mesh/Cube");
			if (size is GraphBuilder.NodeRef n)
			{
				cube.From(n, "Vector", "Size");
			}
			else
			{
				cube.Set("Size", (Vector3)size);
			}
			return Prim(b, cube, at, colour, null, rotation);
		}

		/// A leafy blob (an icosphere squashed by scale)
		internal static GraphBuilder.NodeRef Blob(GraphBuilder b, object at, Vector3 scale, Color colour) => Prim(b, Ico(b, 0.5f, 1), at, colour, scale);

		/// Joins any number of parts, in eights (Join Geometry has eight inputs)
		internal static GraphBuilder.NodeRef Join(GraphBuilder b, params GraphBuilder.NodeRef[] parts)
		{
			if (parts.Length > 8)
			{
				List<GraphBuilder.NodeRef> groups = new List<GraphBuilder.NodeRef>();
				for (int i = 0; i < parts.Length; i += 8)
				{
					groups.Add(Join(b, parts.Skip(i).Take(8).ToArray()));
				}
				return Join(b, groups.ToArray());
			}

			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < parts.Length; i++)
			{
				join.From(parts[i], NodeRegistry.Create(parts[i].Data.type, parts[i].Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name, "Geometry " + (i + 1));
			}
			return join;
		}

		private static GeometryGraph Save(string name, System.Action<GraphBuilder> build) => GeometryNodesExamples.CreateGraphAt($"{Folder}/{name}.asset", build);

		// ---- the contact sheet

		/// Far from everything else (the tree lineup stands at x = 20 km)
		private static readonly Vector3 Far = new(0, 0, 24000);

		/// A plot as For Each Region hands it over: the face and its outline, width along x, depth along z, at c
		public static Geometry Plot(Vector3 c, float width, float depth)
		{
			List<Vector3> corners = new List<Vector3>
			{
				c + new Vector3(-width / 2, 0, -depth / 2), c + new Vector3(width / 2, 0, -depth / 2),
				c + new Vector3(width / 2, 0, depth / 2), c + new Vector3(-width / 2, 0, depth / 2),
			};
			MeshData mesh = new MeshData();
			int[] ids = corners.Select(mesh.AddPoint).ToArray();
			// Facing up: the corners run clockwise seen from above
			mesh.AddFace(ids[3], ids[2], ids[1], ids[0]);
			CurveData curves = new CurveData();
			curves.AddSpline(corners, true);
			return new Geometry { Mesh = mesh, Curves = curves };
		}

		/// A straight path centre line from a to b
		public static Geometry PathLine(Vector3 a, Vector3 b)
		{
			CurveData curves = new CurveData();
			curves.AddSpline(new List<Vector3> { a, b }, false);
			return new Geometry { Curves = curves };
		}

		/// Renders seeds of the Earth House, each on a 13 x 10 plot facing a path, from a three-quarter view above
		/// the path, in a temporary scene with its own sun, camera and a ground collider for the Foundation to find;
		/// tiles two across. Run it from an editor job (a few seconds).
		public static string RenderSheet(string path, int seeds = 4, int tileWidth = 900, int tileHeight = 600)
		{
			GeometryGraph graph = Load() ?? CreateAll();
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			// The open scenes' own suns light everything, however far off: switched off for the render, then back
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			try
			{
				foreach (Light l in others)
				{
					l.enabled = false;
				}
				GameObject Make(string name)
				{
					GameObject go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				Light sun = Make("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.0f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(38, 28, 0);

				// Grass, a sandy path, and a box collider under them for Foundation's rays
				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				Color grass = new Color(0.46f, 0.60f, 0.30f);
				Color sand = new Color(0.80f, 0.70f, 0.52f);
				const float g = 120, pathZ = -6.5f;
				ground.vertices = new[]
				{
					new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g),
					new Vector3(-g, 0.02f, pathZ - 1.2f), new Vector3(-g, 0.02f, pathZ + 1.2f), new Vector3(g, 0.02f, pathZ + 1.2f), new Vector3(g, 0.02f, pathZ - 1.2f),
				};
				ground.normals = Enumerable.Repeat(Vector3.up, 8).ToArray();
				ground.colors = new[] { grass, grass, grass, grass, sand, sand, sand, sand };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
				GameObject plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				BoxCollider box = plane.AddComponent<BoxCollider>();
				box.center = new Vector3(0, -0.5f, 0);
				box.size = new Vector3(2 * g, 1, 2 * g);
				Physics.SyncTransforms();

				Camera cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 40;
				cam.farClipPlane = 500;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				int rows = (seeds + 1) / 2;
				Texture2D sheet = new Texture2D(tileWidth * 2, tileHeight * rows, TextureFormat.RGB24, false);
				for (int seed = 1; seed <= seeds; seed++)
				{
					Dictionary<string, object> parameters = new Dictionary<string, object>
					{
						["Region"] = Plot(Far, 13, 10), ["Seed"] = seed, ["Paths"] = PathLine(Far + new Vector3(-30, 0, pathZ), Far + new Vector3(30, 0, pathZ)),
					};
					GeometryOutput output = GeometryOutput.From(graph.Evaluate(parameters, Matrix4x4.identity));
					foreach (GeometryOutput.MeshPart part in output.Meshes)
					{
						meshes.Add(part.Mesh);
					}
					GameObject holder = Make("Earth House " + seed);
					output.Build(holder.transform, null, colliders: false);
					cam.transform.position = Far + new Vector3(9.5f, 8.5f, -17.5f);
					cam.transform.LookAt(Far + new Vector3(0, 2.2f, 0));
					cam.Render();
					RenderTexture.active = rt;
					int i = seed - 1;
					sheet.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), (i % 2) * tileWidth, (rows - 1 - i / 2) * tileHeight);
					RenderTexture.active = null;
					Object.DestroyImmediate(holder);
				}

				sheet.Apply();
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllBytes(path, sheet.EncodeToPNG());
				Object.DestroyImmediate(sheet);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
				return "ok " + path;
			}
			finally
			{
				foreach (Mesh m in meshes)
				{
					Object.DestroyImmediate(m);
				}
				foreach (Light l in others)
				{
					if (l != null)
					{
						l.enabled = true;
					}
				}
				EditorSceneManager.CloseScene(scene, true);
			}
		}

	}
}
