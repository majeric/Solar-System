using GeometryNodes;
using GeometryNodes.Editor;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The arcology: a city's tall heart in one building, to take the sky towers' place (Majeric, 2026-11-25: "I think I want to
	/// replace the towers with an arcology"; the target docs/visual-targets/arcology.png), in Art Nouveau's organic lines ("More
	/// organic. Art nouveau?"), and fitted to its cell ("I like the idea of it fitting the cell size and shape, and so the generated
	/// building is unique to the cell"). The layout is ArcologyShape's, handed in: the plinth's outline (Region), the lesser spires
	/// (Spires: points carrying "scale" and "yaw") and the curves joining them (Sweeps), and the dome's scale in plan (Dome). This
	/// graph draws the solids: a white plinth on the outline with planting over its top, the great spire in white blades over a glass
	/// dome with green ironwork ribs at the middle, a lesser spire on each point (white foot, glass, planted terraces, twisting blades
	/// rooted across the deck, green tendrils, a white bud and needle), the curves swept white. With no layout given (a picture, the
	/// bake) it is drawn on a hexagon. Standing on y = 0 at the origin, its front towards +Z. Each piece is a closed solid of its own,
	/// stacked a hair apart, so the whole is manifold piece by piece
	public static partial class LandmarkGraphs
	{
		private const float Hair = ArcologyShape.Hair;

		/// The radius of the hexagon the graph is drawn on with no layout given (m)
		private const float DefaultCell = 112;

		/// The dome's profile: radius over height, from the deck to its crown, which the great spire stands on
		private static readonly Vector2[] DomeProfile =
		{
			new(62, ArcologyShape.Deck), new(60, 12.9f), new(54, 21.9f), new(44, 28.9f), new(34, ArcologyShape.Deck + ArcologyShape.DomeCrown - 1),
		};

		private const float DomeTop = ArcologyShape.Deck + ArcologyShape.DomeCrown;

		/// A spire: its foot's height and radius, its tip's height, how many blades it wears, and whether its blades root out across the
		/// deck
		private readonly struct SpireShape
		{
			public readonly float foot, radius, tip;
			public readonly int blades;
			public readonly bool rooted;

			public SpireShape(float foot, float radius, float tip, int blades, bool rooted)
			{
				this.foot = foot;
				this.radius = radius;
				this.tip = tip;
				this.blades = blades;
				this.rooted = rooted;
			}

			public float RadiusAt(float y) => ArcologyShape.RadiusAt(radius, (y - foot) / (tip - foot));

			public float At(float u) => foot + (tip - foot) * u;
		}

		/// A terrace's white disc: how far it stands out from the glass, and how thick; the planting's band on it
		private const float TerraceOut = 3.5f, TerraceThick = 1.6f, PlantingHeight = ArcologyShape.Planting;

		/// The great spire at the middle, and a lesser spire at full size at its own origin (scaled and turned onto each point)
		private static readonly SpireShape Great = new(DomeTop + Hair, ArcologyShape.GreatRadius, ArcologyShape.GreatTip, 4, false);

		private static readonly SpireShape Lesser = new(0, ArcologyShape.LesserRadius, ArcologyShape.LesserTip, 3, true);

		/// The green of weathered copper, for the Art Nouveau ironwork: the dome's ribs and the tendrils climbing the spires
		private static readonly Color Verdigris = new(0.30f, 0.55f, 0.47f);

		/// Makes (or remakes, keeping its asset id) the arcology's graph
		public static GeometryGraph CreateArcology()
		{
			GeometryGraph graph = Save("Arcology", Arcology);
			AssetDatabase.SaveAssets();
			return graph;
		}

		private static void Arcology(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0)
				.Parameter("Region", ValueKind.Geometry, null, tooltip: "The plinth's outline: the cell's, a little in from its edges (ArcologyShape.Lay)")
				.Parameter("Spires", ValueKind.Geometry, null, tooltip: "The lesser spires: points on the deck carrying scale and yaw (degrees)")
				.Parameter("Sweeps", ValueKind.Geometry, null, tooltip: "The arches, skybridges and buttresses, as curves")
				.Parameter("Dome", ValueKind.Float, 1f, tooltip: "The dome's and great spire's scale in plan");
			ArcologyShape.Plan fallback = ArcologyShape.Lay(ArcologyShape.Hexagon(DefaultCell), 1);
			GraphBuilder.NodeRef region = OrDefault(b, "Region", Points(b, fallback.outline).Setting("Cyclic", true), "Spline Count").Label("The outline, or a hexagon's");
			GraphBuilder.NodeRef spires = OrDefault(b, "Spires", b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated")
				.From(Points(b, fallback.spires.ConvertAll(s => s.at)), "Curve", "Curve"), "Point Count").Label("The spires, or the hexagon's");
			List<GraphBuilder.NodeRef> sweeps = new List<GraphBuilder.NodeRef>();
			foreach (Vector3[] curve in fallback.curves)
			{
				sweeps.Add(Points(b, curve));
			}
			GraphBuilder.NodeRef curves = OrDefault(b, "Sweeps", Join(b, sweeps.ToArray()), "Spline Count").Label("The sweeps, or the hexagon's");
			GraphBuilder.NodeRef middle = b.Node("Geometry/Transform").From(Vec(b, "Dome", 1f, "Dome"), "Vector", "Scale")
				.From(Join(b, CityGraphs.Part(b, "Dome", Dome), CityGraphs.Part(b, "Great Spire", inner => Spire(inner, Great))), "Geometry", "Geometry").Label("Dome and great spire, sized to the room");
			GraphBuilder.NodeRef lesser = LesserSpires(b, spires);
			b.Output(Join(b, Plinth(b, region), middle, lesser, Sweep(b, curves, Quad(b, 6f, 3f), White).Label("Arches, skybridges and buttresses")));
		}

		/// A geometry input, or a fallback where it holds none (sizePort: what to count, Domain Size's)
		private static GraphBuilder.NodeRef OrDefault(GraphBuilder b, string input, GraphBuilder.NodeRef fallback, string sizePort)
		{
			GraphBuilder.NodeRef size = b.Node("Input/Domain Size").FromInput(input, "Geometry");
			GraphBuilder.NodeRef has = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(size, sizePort, "A").Set("B", 0f);
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(has, "Result", "Switch").FromInput(input, "True").From(fallback, GeometryPort(fallback), "False");
		}

		// ---- the podium

		/// The white plinth on the outline, running on 6 m below the floor so it meets falling ground, planting over its top a little in
		/// from its edge; the plinth the collider
		private static GraphBuilder.NodeRef Plinth(GraphBuilder b, GraphBuilder.NodeRef outline)
		{
			const float below = 6;
			GraphBuilder.NodeRef plinth = b.Node("Building/Prism").From(outline, GeometryPort(outline), "Outline").Set("Bottom", -below).Set("Height", ArcologyShape.Floor + below)
				.Set("Wall Color", White).Set("Top Color", White).Set("Bottom Color", White).Label("Plinth");
			GraphBuilder.NodeRef planting = b.Node("Building/Prism").From(outline, GeometryPort(outline), "Outline").Set("Bottom", ArcologyShape.Floor + Hair)
				.Set("Height", PlantingHeight).Set("Inset", 1.2f).Set("Wall Color", Garden).Set("Top Color", Garden).Set("Bottom Color", Garden);
			GraphBuilder.NodeRef garden = b.Node("Mesh/Set Material").Set("Material Index", Plants).From(planting, "Mesh", "Geometry").Label("Planting over the plinth");
			return Join(b, b.Node("Geometry/Box Collider").From(plinth, "Mesh", "Geometry").Set("Name", "Arcology Plinth"), garden);
		}

		/// The glass dome as stacked frustums, faceted as the game's low poly is, its white crown, and its ribs of green ironwork
		private static GraphBuilder.NodeRef Dome(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> dome = new List<GraphBuilder.NodeRef>();
			for (int i = 0; i + 1 < DomeProfile.Length; i++)
			{
				Vector2 low = DomeProfile[i], high = DomeProfile[i + 1];
				float y0 = low.y + Hair, y1 = high.y;
				dome.Add(Prim(b, Cone(b, 32, high.x, low.x, y1 - y0), new Vector3(0, (y0 + y1) / 2, 0), i % 2 == 0 ? LightGlass : DarkGlass));
			}
			Vector2 top = DomeProfile[DomeProfile.Length - 1];
			GraphBuilder.NodeRef crown = Prim(b, Cyl(b, 32, top.x + 1, DomeTop - top.y - Hair), new Vector3(0, (top.y + Hair + DomeTop) / 2, 0), White).Label("Crown");
			return Join(b, Join(b, dome.ToArray()).Label("Glass dome"), crown, DomeRibs(b));
		}

		/// Ribs of green ironwork over the dome, standing a little off its glass, curling round it as they rise: eight
		private static GraphBuilder.NodeRef DomeRibs(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> ribs = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 8; k++)
			{
				float angle = (22.5f + 45 * k) * Mathf.Deg2Rad;
				List<Vector3> along = new List<Vector3>();
				const int steps = 4;
				for (int i = 0; i + 1 < DomeProfile.Length; i++)
				{
					for (int s = 0; s < steps || (i + 2 == DomeProfile.Length && s == steps); s++)
					{
						float f = (i + s / (float)steps) / (DomeProfile.Length - 1);
						Vector2 p = Vector2.Lerp(DomeProfile[i], DomeProfile[i + 1], s / (float)steps);
						float turn = angle + 40 * Mathf.Deg2Rad * f * f;
						along.Add(new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * (p.x + 1.1f) + Vector3.up * (p.y + 0.8f));
					}
				}
				ribs.Add(Points(b, along));
			}
			return Sweep(b, Join(b, ribs.ToArray()), 0.7f, 6, Verdigris).Label("Ribs");
		}

		/// A planting band from rIn to rOut on the plants' material, standing on y
		private static GraphBuilder.NodeRef Planting(GraphBuilder b, float rIn, float rOut, float y) =>
			Prim(b, b.Node("Mesh/Set Material").Set("Material Index", Plants).From(LightRing(b, rIn, rOut, PlantingHeight), "Mesh", "Geometry"), new Vector3(0, y, 0), Garden);

		// ---- the spires

		/// A lesser spire on each point, scaled and turned by its own numbers (a point with none, the hexagon's, at three quarters and
		/// turned by its number)
		private static GraphBuilder.NodeRef LesserSpires(GraphBuilder b, GraphBuilder.NodeRef points)
		{
			GraphBuilder.NodeRef scale = b.Node("Input/Named Attribute").Setting("Type", "Float").Set("Name", "scale");
			GraphBuilder.NodeRef yaw = b.Node("Input/Named Attribute").Setting("Type", "Float").Set("Name", "yaw");
			GraphBuilder.NodeRef none = M(b, "Less Than", V.Of(scale, "Attribute"), 0.01f);
			GraphBuilder.NodeRef size = M(b, "Add", V.Of(scale, "Attribute"), M(b, "Multiply", none, 0.75f));
			GraphBuilder.NodeRef turn = M(b, "Add", V.Of(yaw, "Attribute"), M(b, "Multiply", none, M(b, "Multiply", V.Of(b.Node("Input/Index"), "Index"), 77f)));
			GraphBuilder.NodeRef spire = CityGraphs.Part(b, "Lesser Spire", inner => Spire(inner, Lesser));
			GraphBuilder.NodeRef placed = b.Node("Point/Instance on Points").From(points, GeometryPort(points), "Points").From(spire, "Geometry", "Instance")
				.From(Vec(b, size, size, size), "Vector", "Scale").From(Vec(b, 0f, turn, 0f), "Vector", "Rotation");
			return b.Node("Point/Realize Instances").From(placed, "Instances", "Geometry").Label("Lesser spires");
		}

		/// A spire at its own origin: its shaft, its planted terraces, its white blades and its green tendrils
		private static GraphBuilder.NodeRef Spire(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { CityGraphs.Part(b, "Shaft", inner => Shaft(inner, spire)) };
			for (int i = 0; i < ArcologyShape.TerraceAt.Length; i++)
			{
				float y = spire.At(ArcologyShape.TerraceAt[i]);
				int number = i;
				parts.Add(CityGraphs.Part(b, $"Terrace {number + 1}", inner => Terrace(inner, spire, y, number)));
			}
			parts.Add(CityGraphs.Part(b, "Blades", inner => Blades(inner, spire)));
			parts.Add(CityGraphs.Part(b, "Tendrils", inner => Tendrils(inner, spire)));
			return Join(b, parts.ToArray());
		}

		/// The shaft: white from its foot to the first terrace, glass between the terraces above, each stretch three frustums so its
		/// curve reads, and over the last a white bud and a needle
		private static GraphBuilder.NodeRef Shaft(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> pieces = new List<GraphBuilder.NodeRef>();
			float from = spire.foot;
			for (int i = 0; i <= ArcologyShape.TerraceAt.Length; i++)
			{
				float to = i < ArcologyShape.TerraceAt.Length ? spire.At(ArcologyShape.TerraceAt[i]) - Hair : spire.At(ArcologyShape.NeedleFrom);
				float low = from, high = to;
				Color colour = i == 0 ? White : LightGlass;
				pieces.Add(CityGraphs.Part(b, i == 0 ? "White Foot" : $"Glass {i + 1}", inner => Glass(inner, spire, low, high, colour)));
				from = to + TerraceThick + 2 * Hair;
			}
			pieces.Add(CityGraphs.Part(b, "Bud and Needle", inner => Bud(inner, spire)));
			return Join(b, pieces.ToArray());
		}

		private static int Sides(SpireShape spire) => spire.radius > 25 ? 32 : 24;

		/// A stretch of the shaft from y0 to y1 in a colour (glass, or white at its foot), as three frustums a hair apart
		private static GraphBuilder.NodeRef Glass(GraphBuilder b, SpireShape spire, float y0, float y1, Color colour)
		{
			const int count = 3;
			GraphBuilder.NodeRef[] pieces = new GraphBuilder.NodeRef[count];
			for (int k = 0; k < count; k++)
			{
				float a = Mathf.Lerp(y0, y1, k / (float)count) + (k > 0 ? Hair / 2 : 0), c = Mathf.Lerp(y0, y1, (k + 1) / (float)count) - (k + 1 < count ? Hair / 2 : 0);
				pieces[k] = Prim(b, Cone(b, Sides(spire), spire.RadiusAt(c), spire.RadiusAt(a), c - a), new Vector3(0, (a + c) / 2, 0), colour);
			}
			return Join(b, pieces);
		}

		/// Over the shaft, a white bud (a sphere) and the needle rising from it
		private static GraphBuilder.NodeRef Bud(GraphBuilder b, SpireShape spire)
		{
			float foot = spire.At(ArcologyShape.NeedleFrom) + Hair, neck = spire.RadiusAt(foot), bud = neck * 1.5f;
			GraphBuilder.NodeRef ball = Prim(b, b.Node("Mesh/UV Sphere").Set("Segments", Sides(spire)).Set("Rings", 10).Set("Radius", bud),
				new Vector3(0, foot + bud * 0.8f, 0), White, new Vector3(1, 0.8f, 1)).Label("Bud");
			float needle = foot + bud * 1.6f + Hair;
			GraphBuilder.NodeRef spike = Prim(b, Cone(b, Sides(spire) / 2, 0, neck * 0.45f, spire.tip - needle), new Vector3(0, (needle + spire.tip) / 2, 0), White).Label("Needle");
			return Join(b, ball, spike);
		}

		/// A terrace at y: a white disc standing out from the glass, a band of planting on it round the shaft, shrubs along the band
		private static GraphBuilder.NodeRef Terrace(GraphBuilder b, SpireShape spire, float y, int number)
		{
			float under = spire.RadiusAt(y), over = spire.RadiusAt(y + TerraceThick + 2 * Hair);
			float rIn = over + 0.4f, rOut = under + TerraceOut - 0.4f, middle = (rIn + rOut) / 2;
			GraphBuilder.NodeRef disc = Prim(b, Cyl(b, 32, under + TerraceOut, TerraceThick), new Vector3(0, y + TerraceThick / 2, 0), White).Label("Disc");
			float top = y + TerraceThick + Hair;
			GraphBuilder.NodeRef band = Planting(b, rIn, rOut, top);
			int count = Mathf.Max(6, Mathf.RoundToInt(2 * Mathf.PI * middle / 4.5f));
			GraphBuilder.NodeRef shrubs = Bushes(b, RingPoints(b, count, middle, number * 0.37f, top + PlantingHeight), Mathf.Min(2.2f, (rOut - rIn) * 0.55f), Hedge, 20 + number);
			return Join(b, disc, band, shrubs);
		}

		/// White blades standing off the spire, following its taper from its foot nearly to its tip, turning round it and swaying out
		/// as they rise, and at a lesser spire's foot spreading out across the deck like roots
		private static GraphBuilder.NodeRef Blades(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> blades = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < spire.blades; k++)
			{
				float angle = (90 + 360f * k / spire.blades) * Mathf.Deg2Rad;
				List<Vector3> along = new List<Vector3>();
				float width = BladeWidth(spire);
				for (int i = 0; i <= 31; i++)
				{
					float u = 0.95f * i / 31, y = spire.At(u);
					float turn = angle + BladeTwist * Mathf.Deg2Rad * u;
					float sway = spire.radius * 0.12f * Mathf.Pow(Mathf.Sin(u * Mathf.PI * 1.5f), 2);
					float root = spire.rooted && u < 0.2f ? spire.radius * 0.55f * Mathf.Pow(1 - u / 0.2f, 2) : 0;
					along.Add(new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * (spire.RadiusAt(y) + TerraceOut + width / 2 + 0.3f + sway + root) + Vector3.up * (y + (i == 0 ? width : 0)));
				}
				blades.Add(Points(b, along));
			}
			return Sweep(b, Join(b, blades.ToArray()), Quad(b, BladeWidth(spire), spire.radius * 0.18f), White);
		}

		/// A blade's depth out from the spire (m): its broad side faces out
		private static float BladeWidth(SpireShape spire) => spire.radius * 0.12f;

		/// How far a blade turns round its spire from foot to tip (degrees)
		private const float BladeTwist = 70;

		/// Two tendrils of green ironwork climbing each spire in slow spirals outside its blades, from over its roots to near its bud
		private static GraphBuilder.NodeRef Tendrils(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> tendrils = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 2; k++)
			{
				float start = (90 + 180 * k) * Mathf.Deg2Rad;
				List<Vector3> along = new List<Vector3>();
				for (int i = 0; i <= 48; i++)
				{
					float u = Mathf.Lerp(0.22f, 0.86f, i / 48f), y = spire.At(u);
					float turn = start - 1.25f * 2 * Mathf.PI * (i / 48f);
					float r = spire.RadiusAt(y) + TerraceOut + BladeWidth(spire) + spire.radius * 0.12f + 1.2f;
					along.Add(new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * r + Vector3.up * y);
				}
				tendrils.Add(Points(b, along));
			}
			return Sweep(b, Join(b, tendrils.ToArray()), Mathf.Max(0.4f, spire.radius * 0.025f), 6, Verdigris);
		}
	}
}
