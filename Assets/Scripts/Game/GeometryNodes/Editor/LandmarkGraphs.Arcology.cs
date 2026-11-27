using GeometryNodes;
using GeometryNodes.Editor;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The arcology: a city's heart in one building, in place of the sky towers (Majeric, 2026-11-25: "I think I want to replace the
	/// towers with an arcology"; the target docs/visual-targets/arcology.png), drawn to Majeric's brief
	/// (docs/visual-targets/arcology-brief.md, 2026-11-26, after "This is really not the source image at all") and fitted to its cell
	/// ("I like the idea of it fitting the cell size and shape, and so the generated building is unique to the cell"). The layout is
	/// ArcologyShape's, handed in: the plinth's outline (Region), the podium's (Podium), the towers (Towers: points carrying "radius"),
	/// the white limbs (Ribbons), the skybridges (Bridges) and their planting (Gardens), the podium's ribs (Ribs), its arched
	/// entrances (Entrances) and the trees (Trees). This graph draws the solids in the brief's palette: a white plinth with a park over
	/// it; the podium, a habitable building of glazed ground floor, white slab, sloping roof of solar panels and then planting,
	/// clerestory and a roof garden; each tower a faceted tent of blue glass drawn in across its front, broad at its foot, with two
	/// planted terraces and two broad white fins up its sides that splay onto the roof at its foot and rise past its top as two narrow
	/// points; the ribbons broad and white, planted along the skybridges; white ribs over the podium; glass barrel vaults for its
	/// entrances; faceted trees. With no layout given (a picture, the bake) it is drawn on a hexagon. Standing on y = 0 at the origin,
	/// its front towards +Z
	public static partial class LandmarkGraphs
	{
		private const float Hair = ArcologyShape.Hair;

		/// The radius of the hexagon the graph is drawn on with no layout given (m)
		private const float DefaultCell = 112;

		/// The brief's palette: ivory white for the exoskeleton, sky blue glazing, deep blue solar panels, leaf green and yellow-green
		/// planting (glass colours carry alpha 0, the glass material's mark)
		private static readonly Color Ivory = new(0.949f, 0.933f, 0.898f);

		private static readonly Color SkyGlass = new(0.294f, 0.624f, 0.780f, 0);

		private static readonly Color Solar = new(0.149f, 0.369f, 0.545f);

		private static readonly Color Leaf = new(0.549f, 0.659f, 0.235f);

		private static readonly Color Lime = new(0.827f, 0.851f, 0.353f);

		/// A terrace's white disc: how far it stands out from the glass, and how thick; the planting's band on it
		private const float TerraceOut = 3.5f, TerraceThick = 1.6f, PlantingHeight = ArcologyShape.Planting;

		/// A tower's sides (its facets)
		private const int TowerSides = 12;

		/// The white walls: how far round the tower each reaches either side of its middle (degrees), how thick each is (a share of
		/// its radius), and how many facets its curve has
		private const float WallReach = 62, WallThick = 0.08f;

		private const int WallFacets = 8;

		/// How far past the glass's top the walls run (a share of the tower's height), and the height clear of the terraces above which
		/// they draw in onto the glass
		private const float FinOver = 1.14f;

		private static float Clear => ArcologyShape.TerraceAt[ArcologyShape.TerraceAt.Length - 1] + 0.03f;

		/// An entrance's barrel vault: across, out from the wall and up
		private const float VaultWidth = 22, VaultLength = 9, VaultRise = 15;

		/// Makes (or remakes, keeping its asset id) the arcology's graph
		public static GeometryGraph CreateArcology()
		{
			GeometryGraph graph = Save("Arcology", Arcology);
			AssetDatabase.SaveAssets();
			return graph;
		}

		private static void Arcology(GraphBuilder b)
		{
			CityGraphs.Param(b, "Seed", ValueKind.Int, 0, "");
			CityGraphs.Param(b, "Region", ValueKind.Geometry, null, "The plinth's outline: the cell's, a little in from its edges (ArcologyShape.Lay)");
			CityGraphs.Param(b, "Podium", ValueKind.Geometry, null, "The podium's outline, a park's width in from the plinth's");
			CityGraphs.Param(b, "Towers", ValueKind.Geometry, null, "The towers' feet on the roof garden, each carrying its foot's radius");
			CityGraphs.Param(b, "Ribbons", ValueKind.Geometry, null, "The white limbs sweeping down to the deck, as curves");
			CityGraphs.Param(b, "Bridges", ValueKind.Geometry, null, "The skybridges, as curves");
			CityGraphs.Param(b, "Gardens", ValueKind.Geometry, null, "The planting along the skybridges' tops, as curves");
			CityGraphs.Param(b, "Ribs", ValueKind.Geometry, null, "The ribs up the podium's glass and over its slope, as curves");
			CityGraphs.Param(b, "Entrances", ValueKind.Geometry, null, "The arched entrances at the podium's wall, as points");
			CityGraphs.Param(b, "Trees", ValueKind.Geometry, null, "The trees, as points");
			ArcologyShape.Plan fallback = ArcologyShape.Lay(ArcologyShape.Hexagon(DefaultCell), 1);
			GraphBuilder.NodeRef region = OrDefault(b, "Region", Points(b, fallback.outline).Setting("Cyclic", true), "Spline Count").Label("The outline, or a hexagon's");
			b.Output(Join(b,
				Plinth(b, region),
				CityGraphs.Part(b, "Podium", inner => Podium(inner, OrDefault(inner, "Podium", Points(inner, fallback.podium).Setting("Cyclic", true), "Spline Count"))),
				CityGraphs.Part(b, "Towers", inner => Towers(inner, fallback)),
				CityGraphs.Part(b, "Exoskeleton", inner => Exoskeleton(inner, OrDefault(inner, "Ribbons", Curves(inner, fallback.ribbons), "Spline Count"),
					OrDefault(inner, "Bridges", Curves(inner, fallback.bridges), "Spline Count"),
					OrDefault(inner, "Gardens", Curves(inner, fallback.gardens), "Spline Count"), OrDefault(inner, "Ribs", Curves(inner, fallback.ribs), "Spline Count"))),
				CityGraphs.Part(b, "Entrances", inner => Entrances(inner, OrDefault(inner, "Entrances", PointsOf(inner, fallback.entrances), "Point Count"))),
				CityGraphs.Part(b, "Trees", inner => Trees(inner, OrDefault(inner, "Trees", PointsOf(inner, fallback.trees), "Point Count")))));
		}

		/// A geometry input, or a fallback where it holds none (sizePort: what to count, Domain Size's)
		private static GraphBuilder.NodeRef OrDefault(GraphBuilder b, string input, GraphBuilder.NodeRef fallback, string sizePort)
		{
			GraphBuilder.NodeRef has = Has(b, input, sizePort);
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(has, "Result", "Switch").FromInput(input, "True").From(fallback, GeometryPort(fallback), "False");
		}

		/// Whether a geometry input holds anything
		private static GraphBuilder.NodeRef Has(GraphBuilder b, string input, string sizePort)
		{
			GraphBuilder.NodeRef size = b.Node("Input/Domain Size").FromInput(input, "Geometry");
			return b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(size, sizePort, "A").Set("B", 0f);
		}

		/// Curves through each list of points, joined
		private static GraphBuilder.NodeRef Curves(GraphBuilder b, List<Vector3[]> curves)
		{
			List<GraphBuilder.NodeRef> each = new List<GraphBuilder.NodeRef>();
			foreach (Vector3[] curve in curves)
			{
				each.Add(Points(b, curve));
			}
			return Join(b, each.ToArray());
		}

		/// Points at places (a curve through them, its points taken)
		private static GraphBuilder.NodeRef PointsOf(GraphBuilder b, List<Vector3> places) =>
			b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated").From(Points(b, places), "Curve", "Curve");

		/// Each point's bearing from the middle in degrees (about up, from +z towards +x)
		private static GraphBuilder.NodeRef Bearing(GraphBuilder b)
		{
			GraphBuilder.NodeRef at = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			return M(b, "To Degrees", M(b, "Arctan2", V.Of(at, "X"), V.Of(at, "Z")), 0f);
		}

		/// Something instanced on points, turned about up by a number of degrees and scaled, then made real
		private static GraphBuilder.NodeRef OnPoints(GraphBuilder b, GraphBuilder.NodeRef points, GraphBuilder.NodeRef thing, V yaw, V scale)
		{
			GraphBuilder.NodeRef placed = b.Node("Point/Instance on Points").From(points, GeometryPort(points), "Points").From(thing, GeometryPort(thing), "Instance")
				.From(Vec(b, 0f, yaw, 0f), "Vector", "Rotation").From(Vec(b, scale, scale, scale), "Vector", "Scale");
			return b.Node("Point/Realize Instances").From(placed, "Instances", "Geometry");
		}

		// ---- the plinth and the podium

		/// The white plinth on the outline, running on 6 m below the floor so it meets falling ground, the park's planting over its top a
		/// little in from its edge; the plinth the collider
		private static GraphBuilder.NodeRef Plinth(GraphBuilder b, GraphBuilder.NodeRef outline)
		{
			const float below = 6;
			GraphBuilder.NodeRef plinth = b.Node("Building/Prism").From(outline, GeometryPort(outline), "Outline").Set("Bottom", -below).Set("Height", ArcologyShape.Floor + below)
				.Set("Wall Color", Ivory).Set("Top Color", Ivory).Set("Bottom Color", Ivory).Label("Plinth");
			GraphBuilder.NodeRef planting = b.Node("Building/Prism").From(outline, GeometryPort(outline), "Outline").Set("Bottom", ArcologyShape.Floor + Hair)
				.Set("Height", PlantingHeight).Set("Inset", 1.2f).Set("Wall Color", Leaf).Set("Top Color", Leaf).Set("Bottom Color", Leaf);
			GraphBuilder.NodeRef park = b.Node("Mesh/Set Material").Set("Material Index", Plants).From(planting, "Mesh", "Geometry").Label("The park over the plinth");
			return Join(b, b.Node("Geometry/Box Collider").From(plinth, "Mesh", "Geometry").Set("Name", "Arcology Plinth"), park);
		}

		/// The podium, a habitable building on its outline, its section swept round it in bands that meet ring on ring: the glazed
		/// ground floor, the white slab, the sloping roof (solar panels, then planting), the clerestory, the white rim, and the roof
		/// garden filling its top; closed underneath on the deck
		private static GraphBuilder.NodeRef Podium(GraphBuilder b, GraphBuilder.NodeRef outline)
		{
			const float deck = ArcologyShape.Deck, wall = deck + ArcologyShape.Wall, slab = wall + ArcologyShape.Slab;
			const float slope = slab + ArcologyShape.SlopeUp, clerestory = slope + ArcologyShape.Clerestory, @in = ArcologyShape.SlopeIn;
			GraphBuilder.NodeRef Band(string name, Color colour, int material, params Vector3[] profile)
			{
				GraphBuilder.NodeRef swept = b.Node("Building/Inset Sweep").From(outline, GeometryPort(outline), "Footprint").From(Points(b, profile), "Curve", "Profile");
				GraphBuilder.NodeRef painted = b.Node("Mesh/Set Color").Set("Color", colour).From(swept, "Mesh", "Geometry");
				return (material < 0 ? painted : b.Node("Mesh/Set Material").Set("Material Index", material).From(painted, "Geometry", "Geometry")).Label(name);
			}
			GraphBuilder.NodeRef rim = b.Node("Building/Inset Sweep").From(outline, GeometryPort(outline), "Footprint")
				.From(Points(b, new[] { new Vector3(@in, clerestory, 0), new Vector3(@in + ArcologyShape.Rim, clerestory, 0) }), "Curve", "Profile");
			GraphBuilder.NodeRef roof = b.Node("Mesh/Set Material").Set("Material Index", Plants)
				.From(Prim(b, b.Node("Curve/Fill Curve").From(rim, "Inner", "Curve"), Vector3.zero, Leaf), "Geometry", "Geometry").Label("Roof garden");
			GraphBuilder.NodeRef floor = b.Node("Mesh/Flip Faces").From(Prim(b, b.Node("Curve/Fill Curve").From(outline, GeometryPort(outline), "Curve"), Vector3.up * deck, Ivory), "Geometry", "Mesh")
				.Label("Underside");
			return Join(b,
				Band("Glazed ground floor", SkyGlass, -1, new Vector3(0, deck, 0), new Vector3(0, wall, 0)),
				Band("Slab", Ivory, -1, new Vector3(0, wall, 0), new Vector3(0, slab, 0)),
				Band("Solar panels", Solar, -1, new Vector3(0, slab, 0), new Vector3(@in / 2, slab + ArcologyShape.SlopeUp / 2, 0)),
				Band("Green roof", Leaf, Plants, new Vector3(@in / 2, slab + ArcologyShape.SlopeUp / 2, 0), new Vector3(@in, slope, 0)),
				Band("Clerestory", SkyGlass, -1, new Vector3(@in, slope, 0), new Vector3(@in, clerestory, 0)),
				b.Node("Mesh/Set Color").Set("Color", Ivory).From(rim, "Mesh", "Geometry").Label("Rim"),
				roof, floor);
		}

		// ---- the towers

		/// The towers on their points, each the one tower scaled to its radius and turned a little in towards the middle (the hexagon's
		/// where none are given)
		private static GraphBuilder.NodeRef Towers(GraphBuilder b, ArcologyShape.Plan fallback)
		{
			GraphBuilder.NodeRef tower = CityGraphs.Part(b, "Tower", Tower);
			GraphBuilder.NodeRef drawn = b.Node("Geometry/Transform").Set("Scale", new Vector3(1, 1, ArcologyShape.Elongate)).From(tower, "Geometry", "Geometry").Label("Drawn in across its front");
			GraphBuilder.NodeRef scale = M(b, "Divide", V.Of(b.Node("Input/Radius"), "Radius"), ArcologyShape.TowerRadius);
			GraphBuilder.NodeRef given = OnPoints(b, b.Node("Geometry/Join Geometry").FromInput("Towers", "Geometry 1"), drawn, M(b, "Multiply", Bearing(b), ArcologyShape.TurnIn), scale);
			List<GraphBuilder.NodeRef> laid = new List<GraphBuilder.NodeRef>();
			foreach (ArcologyShape.Tower t in fallback.towers)
			{
				float s = t.radius / ArcologyShape.TowerRadius;
				laid.Add(b.Node("Geometry/Transform").Set("Translation", t.at).Set("Rotation", new Vector3(0, t.Yaw, 0)).Set("Scale", Vector3.one * s).From(drawn, "Geometry", "Geometry"));
			}
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(Has(b, "Towers", "Point Count"), "Result", "Switch").From(given, "Geometry", "True")
				.From(Join(b, laid.ToArray()), "Geometry", "False");
		}

		/// A tower at full size at its own origin: its glass, its planted terraces and its two white walls
		private static GraphBuilder.NodeRef Tower(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { CityGraphs.Part(b, "Glass", Glass) };
			for (int i = 0; i < ArcologyShape.TerraceAt.Length; i++)
			{
				float y = ArcologyShape.TowerTip * ArcologyShape.TerraceAt[i];
				int number = i;
				parts.Add(CityGraphs.Part(b, $"Terrace {number + 1}", inner => Terrace(inner, y, number)));
			}
			parts.Add(CityGraphs.Part(b, "Walls", Walls));
			return (Join(b, parts.ToArray()));
		}

		private static float TowerRadiusAt(float y) => ArcologyShape.RadiusAt(ArcologyShape.TowerRadius, y / ArcologyShape.TowerTip);

		/// The glass from the foot to the top between the terraces, each stretch three faceted frustums a hair apart, and a white cap
		private static GraphBuilder.NodeRef Glass(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> pieces = new List<GraphBuilder.NodeRef>();
			float from = 0;
			for (int i = 0; i <= ArcologyShape.TerraceAt.Length; i++)
			{
				float to = i < ArcologyShape.TerraceAt.Length ? ArcologyShape.TowerTip * ArcologyShape.TerraceAt[i] - Hair : ArcologyShape.TowerTip;
				const int count = 3;
				for (int k = 0; k < count; k++)
				{
					float a = Mathf.Lerp(from, to, k / (float)count) + (k > 0 ? Hair / 2 : 0), c = Mathf.Lerp(from, to, (k + 1) / (float)count) - (k + 1 < count ? Hair / 2 : 0);
					pieces.Add(Prim(b, Cone(b, TowerSides, TowerRadiusAt(c), TowerRadiusAt(a), c - a), new Vector3(0, (a + c) / 2, 0), SkyGlass));
				}
				from = to + TerraceThick + 2 * Hair;
			}
			float top = TowerRadiusAt(ArcologyShape.TowerTip);
			pieces.Add(Prim(b, Cyl(b, TowerSides, top + 0.4f, 1.2f), new Vector3(0, ArcologyShape.TowerTip + Hair + 0.6f, 0), Ivory).Label("Cap"));
			return (Join(b, pieces.ToArray()));
		}

		/// A terrace at y: a white disc standing out from the glass, a band of planting on it round the glass, shrubs along the band
		private static GraphBuilder.NodeRef Terrace(GraphBuilder b, float y, int number)
		{
			float under = TowerRadiusAt(y), over = TowerRadiusAt(y + TerraceThick + 2 * Hair);
			float rIn = over + 0.4f, rOut = under + TerraceOut - 0.4f, middle = (rIn + rOut) / 2;
			GraphBuilder.NodeRef disc = Prim(b, Cyl(b, TowerSides * 2, under + TerraceOut, TerraceThick), new Vector3(0, y + TerraceThick / 2, 0), Ivory).Label("Disc");
			float top = y + TerraceThick + Hair;
			GraphBuilder.NodeRef band = Prim(b, b.Node("Mesh/Set Material").Set("Material Index", Plants).From(LightRing(b, rIn, rOut, PlantingHeight), "Mesh", "Geometry"), new Vector3(0, top, 0), Leaf);
			int count = Mathf.Max(6, Mathf.RoundToInt(2 * Mathf.PI * middle / 4.5f));
			GraphBuilder.NodeRef shrubs = Bushes(b, RingPoints(b, count, middle, number * 0.37f, top + PlantingHeight), Mathf.Min(2.2f, (rOut - rIn) * 0.55f), Hedge, 20 + number);
			return (Join(b, disc, band, shrubs));
		}

		/// Two broad white walls wrapping the tower's sides (+x and -x), the glass showing between them front and back: each a curved
		/// shell round the glass, standing off its terraces and drawn in onto the glass above them, flared out onto the roof at its
		/// foot, and running on past the glass's top, closing to a narrow point
		private static GraphBuilder.NodeRef Walls(GraphBuilder b)
		{
			GraphBuilder.NodeRef wall = Sweep(b, Points(b, WallLine()), WallSection(b), Ivory).Label("Wall");
			GraphBuilder.NodeRef other = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 180, 0)).From(wall, "Geometry", "Geometry").Label("The other wall");
			return Join(b, wall, other);
		}

		/// The wall's line up the tower's +x side, each point carrying its distance from the tower's axis as its radius, so the section
		/// (drawn for a radius of 1) wraps the glass round the axis; past the top the radius falls away and the section closes to a point
		private static List<Vector4> WallLine()
		{
			const float radius = ArcologyShape.TowerRadius, tip = ArcologyShape.TowerTip;
			List<Vector4> along = new List<Vector4>();
			const int steps = 44;
			for (int i = 0; i <= steps; i++)
			{
				float u = FinOver * i / steps, y = Mathf.Max(tip * u, Hair);
				float flare = u < 0.25f ? radius * 0.5f * Mathf.Pow(1 - u / 0.25f, 2) : 0;
				float off = TerraceOut * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Clear, Clear + 0.15f, u)));
				float r = (TowerRadiusAt(Mathf.Min(y, tip)) + off + 0.3f + flare) / (1 - WallThick);
				float size = u > 1 ? Mathf.Max(r * (1 - (u - 1) / (FinOver - 1)), 0.6f) : r;
				along.Add(new Vector4(r, y, 0, size));
			}
			return along;
		}

		/// The wall's section for a radius of 1: an arc of a shell, WallReach either side of the line, its outer face on the line and its
		/// inner face WallThick in, both curving in towards the axis
		private static GraphBuilder.NodeRef WallSection(GraphBuilder b)
		{
			List<Vector3> section = new List<Vector3>();
			for (int k = 0; k <= WallFacets; k++)
			{
				float a = Mathf.Lerp(-WallReach, WallReach, k / (float)WallFacets) * Mathf.Deg2Rad;
				section.Add(new Vector3(Mathf.Sin(a), Mathf.Cos(a) - 1, 0));
			}
			for (int k = WallFacets; k >= 0; k--)
			{
				float a = Mathf.Lerp(-WallReach, WallReach, k / (float)WallFacets) * Mathf.Deg2Rad;
				section.Add(new Vector3((1 - WallThick) * Mathf.Sin(a), (1 - WallThick) * Mathf.Cos(a) - 1, 0));
			}
			return Points(b, section).Setting("Cyclic", true);
		}

		// ---- the exoskeleton, the entrances and the trees

		/// The broad white ribbons (limbs and skybridges), the planting and shrubs along the skybridges, and the ribs over the podium
		private static GraphBuilder.NodeRef Exoskeleton(GraphBuilder b, GraphBuilder.NodeRef ribbons, GraphBuilder.NodeRef bridges, GraphBuilder.NodeRef gardens, GraphBuilder.NodeRef ribs)
		{
			// a limb's breadth lies in its own sweep, as the target's ribbons face out; a skybridge's lies flat, a deck to walk and plant
			GraphBuilder.NodeRef white = Sweep(b, ribbons, Quad(b, ArcologyShape.RibbonDepth, ArcologyShape.RibbonBreadth), Ivory).Label("Limbs");
			GraphBuilder.NodeRef decks = Sweep(b, bridges, Quad(b, ArcologyShape.RibbonBreadth, ArcologyShape.RibbonDepth), Ivory).Label("Skybridges");
			GraphBuilder.NodeRef planted = b.Node("Mesh/Set Material").Set("Material Index", Plants)
				.From(Sweep(b, gardens, Quad(b, ArcologyShape.RibbonBreadth - 2, 0.9f), Leaf), "Geometry", "Geometry").Label("Skybridge planting");
			GraphBuilder.NodeRef along = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 4.5f).From(gardens, GeometryPort(gardens), "Curve");
			GraphBuilder.NodeRef shrubs = Bushes(b, along, 1.5f, Hedge, 31).Label("Skybridge shrubs");
			GraphBuilder.NodeRef ribbed = Sweep(b, ribs, Quad(b, 1.4f, 1.4f), Ivory).Label("Podium ribs");
			return (Join(b, white, decks, planted, shrubs, ribbed));
		}

		/// A glass barrel vault at each entrance, white-ribbed and open at its end, running out from the wall, facing away from the middle
		private static GraphBuilder.NodeRef Entrances(GraphBuilder b, GraphBuilder.NodeRef points)
		{
			GraphBuilder.NodeRef vault = b.Node("Building/Barrel Vault").Set("Width", VaultWidth).Set("Length", VaultLength).Set("Rise", VaultRise).Set("Segments", 12)
				.Set("Shell Color", SkyGlass).Set("Ends", false).Set("Ribs", true).Set("Rib Color", Ivory).Set("Rib Spacing", 3f);
			GraphBuilder.NodeRef outward = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0, VaultLength / 2 - 0.5f)).From(vault, "Mesh", "Geometry").Label("Out from the wall");
			return (OnPoints(b, points, outward, Bearing(b), 1f));
		}

		/// A small faceted deciduous tree on each point, turned and sized its own way
		private static GraphBuilder.NodeRef Trees(GraphBuilder b, GraphBuilder.NodeRef points)
		{
			GraphBuilder.NodeRef trunk = Prim(b, Cyl(b, 6, 0.3f, 3.2f), new Vector3(0, 1.6f, 0), new Color(0.45f, 0.36f, 0.27f)).Label("Trunk");
			GraphBuilder.NodeRef crown = Blob(b, new Vector3(0, 4.6f, 0), new Vector3(4.6f, 3.8f, 4.6f), Leaf, Plants).Label("Crown");
			GraphBuilder.NodeRef sunlit = Blob(b, new Vector3(0.6f, 5.7f, 0.3f), new Vector3(3f, 2.4f, 3f), Lime, Plants).Label("Sunlit crown");
			GraphBuilder.NodeRef tree = Join(b, trunk, crown, sunlit);
			GraphBuilder.NodeRef turn = b.Node("Input/Random Value").Set("Min", 0f).Set("Max", 360f).Set("Seed", 41);
			GraphBuilder.NodeRef size = b.Node("Input/Random Value").Set("Min", 0.8f).Set("Max", 1.25f).Set("Seed", 42);
			return (OnPoints(b, points, tree, turn, size));
		}
	}
}
