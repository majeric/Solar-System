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
	/// graph draws the solids, after the target's forms (Majeric, 2026-11-26: "This is really not the source image at all"): a white
	/// plinth on the outline with planting over its top, a broad low glass hall at the middle under white ribs with the great spire
	/// rising from it, a lesser spire on each point, each a tent of glass broad at its foot with two planted terraces and broad white
	/// fins up its edges that splay onto the deck below and rise past its top as a forked crown, the curves swept as broad white
	/// bands. With no layout given (a picture, the
	/// bake) it is drawn on a hexagon. Standing on y = 0 at the origin, its front towards +Z. Each piece is a closed solid of its own,
	/// stacked a hair apart, so the whole is manifold piece by piece
	public static partial class LandmarkGraphs
	{
		private const float Hair = ArcologyShape.Hair;

		/// The radius of the hexagon the graph is drawn on with no layout given (m)
		private const float DefaultCell = 112;

		/// The hall's profile: radius over height, from the deck to its crown, which the great spire stands on
		private static readonly Vector2[] DomeProfile =
		{
			new(70, ArcologyShape.Deck), new(67, ArcologyShape.Deck + 7), new(60, ArcologyShape.Deck + 13), new(52, ArcologyShape.Deck + 17), new(46, ArcologyShape.Deck + ArcologyShape.DomeCrown - 1),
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
		private static readonly SpireShape Great = new(DomeTop + Hair, ArcologyShape.GreatRadius, ArcologyShape.GreatTip, 3, false);

		private static readonly SpireShape Lesser = new(0, ArcologyShape.LesserRadius, ArcologyShape.LesserTip, 2, true);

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
				.Parameter("Sweeps", ValueKind.Geometry, null, tooltip: "The skybridges and buttresses, as curves")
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
			b.Output(Join(b, Plinth(b, region), middle, lesser, Sweep(b, curves, Quad(b, 2.5f, 12f), White).Label("Skybridges and buttresses")));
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

		/// The low glass hall as stacked frustums, faceted as the game's low poly is, its white crown, and its white ribs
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
			return Join(b, Join(b, dome.ToArray()).Label("Glass hall"), crown, DomeRibs(b));
		}

		/// White ribs over the hall, standing a little off its glass, from its foot to its crown: eight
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
						Vector2 p = Vector2.Lerp(DomeProfile[i], DomeProfile[i + 1], s / (float)steps);
						along.Add(new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (p.x + 1.4f) + Vector3.up * (p.y + 1.2f));
					}
				}
				ribs.Add(Points(b, along));
			}
			return Sweep(b, Join(b, ribs.ToArray()), Quad(b, 1.2f, 2.4f), White).Label("Ribs");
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

		/// A spire at its own origin: its glass, its planted terraces and its white fins
		private static GraphBuilder.NodeRef Spire(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { CityGraphs.Part(b, "Shaft", inner => Shaft(inner, spire)) };
			for (int i = 0; i < ArcologyShape.TerraceAt.Length; i++)
			{
				float y = spire.At(ArcologyShape.TerraceAt[i]);
				int number = i;
				parts.Add(CityGraphs.Part(b, $"Terrace {number + 1}", inner => Terrace(inner, spire, y, number)));
			}
			parts.Add(CityGraphs.Part(b, "Fins", inner => Fins(inner, spire)));
			return Join(b, parts.ToArray());
		}

		/// The shaft: glass from its foot to its top between the terraces, each stretch three frustums so its curve reads, and a white
		/// cap on its top
		private static GraphBuilder.NodeRef Shaft(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> pieces = new List<GraphBuilder.NodeRef>();
			float from = spire.foot;
			for (int i = 0; i <= ArcologyShape.TerraceAt.Length; i++)
			{
				float to = i < ArcologyShape.TerraceAt.Length ? spire.At(ArcologyShape.TerraceAt[i]) - Hair : spire.tip;
				float low = from, high = to;
				pieces.Add(CityGraphs.Part(b, $"Glass {i + 1}", inner => Glass(inner, spire, low, high, LightGlass)));
				from = to + TerraceThick + 2 * Hair;
			}
			float top = spire.RadiusAt(spire.tip);
			pieces.Add(Prim(b, Cyl(b, Sides(spire), top + 0.6f, 1.5f), new Vector3(0, spire.tip + Hair + 0.75f, 0), White).Label("Cap"));
			return Join(b, pieces.ToArray());
		}

		private static int Sides(SpireShape spire) => spire.radius > 25 ? 32 : 24;

		/// A stretch of the shaft from y0 to y1 in a colour, as three frustums a hair apart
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

		/// Broad white fins up the spire's edges, standing off its terraces and drawn in onto the glass above them: at a lesser spire's
		/// foot they splay out onto the deck, and over its top they run on past the glass to meet in a point, as the target's do
		private static GraphBuilder.NodeRef Fins(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> fins = new List<GraphBuilder.NodeRef>();
			float depth = FinDepth(spire);
			for (int k = 0; k < spire.blades; k++)
			{
				float angle = (90 + 360f * k / spire.blades) * Mathf.Deg2Rad;
				List<Vector3> along = new List<Vector3>();
				const int steps = 36;
				for (int i = 0; i <= steps; i++)
				{
					float u = FinOver * i / steps, y = spire.foot + (spire.tip - spire.foot) * u;
					float turn = angle + FinTwist * Mathf.Deg2Rad * u;
					float splay = spire.rooted && u < 0.3f ? spire.radius * 0.9f * Mathf.Pow(1 - u / 0.3f, 2) : 0;
					float off = TerraceOut * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Clear, Clear + 0.15f, u)));
					float r = spire.RadiusAt(y) + off + depth / 2 + 0.3f + splay;
					if (u > 1)
					{
						r *= 1 - (u - 1) / (FinOver - 1);
						r = Mathf.Max(r, depth / 2 + 0.2f);
					}
					along.Add(new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * r + Vector3.up * (y + (i == 0 ? depth : 0)));
				}
				fins.Add(Points(b, along));
			}
			// broad at the foot, narrowing to the point
			GraphBuilder.NodeRef taper = M(b, "Multiply Add", V.Of(b.Node("Input/Spline Parameter"), "Factor"), -1.05f).Set("C", 1.3f);
			GraphBuilder.NodeRef tapered = b.Node("Curve/Set Curve Radius").From(Join(b, fins.ToArray()), "Geometry", "Curve").From(taper, "Value", "Radius");
			return Sweep(b, tapered, Quad(b, spire.radius * 0.34f, depth), White);
		}

		/// A fin's depth out from the spire (m): its broad side faces out
		private static float FinDepth(SpireShape spire) => spire.radius * 0.09f;

		/// How far past the glass's top the fins run (a fraction of the spire's height), how far they turn round it (degrees), and the
		/// height clear of the terraces above which they draw in onto the glass
		private const float FinOver = 1.07f, FinTwist = 12;

		private static float Clear => ArcologyShape.TerraceAt[ArcologyShape.TerraceAt.Length - 1] + 0.03f;
	}
}
