using GeometryNodes;
using GeometryNodes.Editor;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The arcology: a city's tall heart in one building, to take the sky towers' place (Majeric, 2026-11-25: "I think I want to
	/// replace the towers with an arcology"; the target docs/visual-targets/arcology.png). A tall glass spire in white blades over a
	/// low glass dome, four lesser spires round it, planted terraces up every spire, white buttresses sweeping from the great spire to
	/// the ground, arches looping between the lesser spires and skybridges from each to the great one, all on a white plinth with a
	/// garden ring and four arched gateways. Standing on y = 0 at the origin, its front towards +Z. Each piece is a closed solid of
	/// its own, stacked a hair apart, so the whole is manifold piece by piece
	public static partial class LandmarkGraphs
	{
		/// The great spire's tip, the plinth's radius and its top (m)
		public const float ArcologyHeight = 250, ArcologyRadius = 108, ArcologyFloor = 3;

		/// The gap left between stacked solids (m), so none shares a face with the next
		private const float Hair = 0.01f;

		/// The dome's profile: radius over height, from the plinth's top to its crown, which the great spire stands on
		private static readonly Vector2[] DomeProfile = { new(62, ArcologyFloor), new(60, 12), new(54, 21), new(44, 28), new(34, 32.5f) };

		private const float DomeCrown = 33.5f;

		/// A spire: where it stands round the middle (degrees from +X, m out), its foot's height and radius, its tip's height, and how
		/// many blades it wears
		private readonly struct SpireShape
		{
			public readonly string name;
			public readonly float angle, distance, foot, radius, tip;
			public readonly int blades;

			public SpireShape(string name, float angle, float distance, float foot, float radius, float tip, int blades)
			{
				this.name = name;
				this.angle = angle;
				this.distance = distance;
				this.foot = foot;
				this.radius = radius;
				this.tip = tip;
				this.blades = blades;
			}

			public Vector3 Centre => new(Mathf.Cos(angle * Mathf.Deg2Rad) * distance, 0, Mathf.Sin(angle * Mathf.Deg2Rad) * distance);

			/// Its shaft's radius at a height: tapering fast near the top, as the target's spires do
			public float RadiusAt(float y)
			{
				float u = Mathf.Clamp01((y - foot) / (tip - foot));
				return u >= NeedleFrom ? radius * NeedleRadius * (1 - u) / (1 - NeedleFrom) : radius * Taper(u);
			}

			public float At(float u) => foot + (tip - foot) * u;

			/// The shaft's radius over its foot's at a fraction of its height: flared at the foot like a trumpet's bell, then slender
			public static float Taper(float u) => 0.22f + 0.78f * Mathf.Pow(1 - u, 2.4f);
		}

		/// Where the terraces stand up a spire, and where its needle begins (fractions of its height over its foot), and the needle's
		/// foot radius (a fraction of the spire's foot radius: the shaft's radius there)
		private static readonly float[] TerraceAt = { 0.18f, 0.36f, 0.54f, 0.72f };

		private const float NeedleFrom = 0.9f;

		private static readonly float NeedleRadius = SpireShape.Taper(NeedleFrom);

		/// A terrace's white disc: how far it stands out from the glass, and how thick; the planting's band on it
		private const float TerraceOut = 3.5f, TerraceThick = 1.6f, PlantingHeight = 0.9f;

		private static readonly SpireShape Great = new("Great Spire", 90, 0, DomeCrown + Hair, 34, ArcologyHeight, 4);

		private static readonly SpireShape[] Lesser =
		{
			new("Spire Front Right", 45, 84, ArcologyFloor + Hair, 19, 180, 3),
			new("Spire Front Left", 135, 84, ArcologyFloor + Hair, 19, 180, 3),
			new("Spire Back Left", 225, 84, ArcologyFloor + Hair, 15, 145, 3),
			new("Spire Back Right", 315, 84, ArcologyFloor + Hair, 15, 145, 3),
		};

		/// Makes (or remakes, keeping its asset id) the arcology's graph
		public static GeometryGraph CreateArcology()
		{
			GeometryGraph graph = Save("Arcology", Arcology);
			AssetDatabase.SaveAssets();
			return graph;
		}

		private static void Arcology(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				CityGraphs.Part(b, "Podium", Podium),
				CityGraphs.Part(b, Great.name, inner => Spire(inner, Great)),
			};
			foreach (SpireShape spire in Lesser)
			{
				SpireShape shape = spire;
				parts.Add(Place(b, CityGraphs.Part(b, shape.name, inner => Spire(inner, shape)), shape.Centre));
			}
			parts.Add(CityGraphs.Part(b, "Buttresses", Buttresses));
			parts.Add(CityGraphs.Part(b, "Arches", Arches));
			parts.Add(CityGraphs.Part(b, "Skybridges", Skybridges));
			b.Output(Join(b, parts.ToArray()));
		}

		// ---- the podium

		private static GraphBuilder.NodeRef Podium(GraphBuilder b) => Join(b,
			CityGraphs.Part(b, "Plinth and Dome", PlinthAndDome),
			CityGraphs.Part(b, "Dome Ribs", DomeRibs),
			CityGraphs.Part(b, "Gateways", Gateways),
			CityGraphs.Part(b, "Garden Ring", GardenRing));

		/// The white plinth, running on 6 m below the floor so it meets falling ground; the glass dome as stacked frustums, faceted as
		/// the game's low poly is, and its white crown; the plinth and dome the collider
		private static GraphBuilder.NodeRef PlinthAndDome(GraphBuilder b)
		{
			const float below = 6;
			GraphBuilder.NodeRef plinth = Prim(b, Cyl(b, 48, ArcologyRadius, ArcologyFloor + below), new Vector3(0, (ArcologyFloor - below) / 2, 0), White).Label("Plinth");
			List<GraphBuilder.NodeRef> dome = new List<GraphBuilder.NodeRef>();
			for (int i = 0; i + 1 < DomeProfile.Length; i++)
			{
				Vector2 low = DomeProfile[i], high = DomeProfile[i + 1];
				float y0 = low.y + Hair, y1 = high.y;
				dome.Add(Prim(b, Cone(b, 32, high.x, low.x, y1 - y0), new Vector3(0, (y0 + y1) / 2, 0), i % 2 == 0 ? LightGlass : DarkGlass));
			}
			Vector2 top = DomeProfile[DomeProfile.Length - 1];
			GraphBuilder.NodeRef crown = Prim(b, Cyl(b, 32, top.x + 1, DomeCrown - top.y - Hair), new Vector3(0, (top.y + Hair + DomeCrown) / 2, 0), White).Label("Crown");
			GraphBuilder.NodeRef glass = Join(b, dome.ToArray()).Label("Glass dome");
			return b.Node("Geometry/Box Collider").From(Join(b, plinth, glass, crown), "Geometry", "Geometry").Set("Name", "Arcology Podium");
		}

		/// White ribs over the dome, standing a little off its glass: eight, between the gateways
		private static GraphBuilder.NodeRef DomeRibs(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> ribs = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 8; k++)
			{
				float angle = (22.5f + 45 * k) * Mathf.Deg2Rad;
				Vector3 out1 = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
				List<Vector3> along = new List<Vector3>();
				foreach (Vector2 p in DomeProfile)
				{
					along.Add(out1 * (p.x + 1.2f) + Vector3.up * (p.y + 0.9f));
				}
				ribs.Add(Points(b, along));
			}
			return Sweep(b, Join(b, ribs.ToArray()), 0.9f, 6, White);
		}

		/// Four arched gateways at the dome's foot, one each way, the front's (+Z) the tallest
		private static GraphBuilder.NodeRef Gateways(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> arches = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 4; k++)
			{
				float angle = 90 * k * Mathf.Deg2Rad;
				Vector3 out1 = new(Mathf.Cos(angle), 0, Mathf.Sin(angle)), side = new(-out1.z, 0, out1.x);
				float rise = k == 1 ? 16 : 12, half = k == 1 ? 13 : 10;
				List<Vector3> along = new List<Vector3>();
				for (int i = 0; i <= 12; i++)
				{
					float t = Mathf.PI * i / 12;
					along.Add(out1 * 65 + side * (Mathf.Cos(t) * half) + Vector3.up * (ArcologyFloor + 1.1f + Mathf.Sin(t) * rise));
				}
				arches.Add(Points(b, along));
			}
			return Sweep(b, Join(b, arches.ToArray()), Quad(b, 2.2f, 2.2f), White);
		}

		/// A ring of planting on the plinth round the dome's foot, with shrubs along it
		private static GraphBuilder.NodeRef GardenRing(GraphBuilder b)
		{
			GraphBuilder.NodeRef band = Planting(b, 66, 74, ArcologyFloor + Hair);
			GraphBuilder.NodeRef shrubs = Bushes(b, RingPoints(b, 48, 70, 0.5f, ArcologyFloor + PlantingHeight), 2.4f, Hedge, 11);
			return Join(b, band, shrubs);
		}

		/// A band of planting from rIn to rOut on the plants' material, standing on y
		private static GraphBuilder.NodeRef Planting(GraphBuilder b, float rIn, float rOut, float y) =>
			Prim(b, b.Node("Mesh/Set Material").Set("Material Index", Plants).From(LightRing(b, rIn, rOut, PlantingHeight), "Mesh", "Geometry"), new Vector3(0, y, 0), Garden);

		// ---- the spires

		/// A spire at its own origin: its glass shaft, its planted terraces and its white blades
		private static GraphBuilder.NodeRef Spire(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { CityGraphs.Part(b, "Shaft", inner => Shaft(inner, spire)) };
			for (int i = 0; i < TerraceAt.Length; i++)
			{
				float y = spire.At(TerraceAt[i]);
				int number = i;
				parts.Add(CityGraphs.Part(b, $"Terrace {number + 1}", inner => Terrace(inner, spire, y, number)));
			}
			parts.Add(CityGraphs.Part(b, "Blades", inner => Blades(inner, spire)));
			return Join(b, parts.ToArray());
		}

		/// The shaft as glass frustums between the terraces, banded light and dark, and a white needle over the last
		private static GraphBuilder.NodeRef Shaft(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> pieces = new List<GraphBuilder.NodeRef>();
			float from = spire.foot;
			int sides = spire.radius > 15 ? 24 : 16;
			for (int i = 0; i <= TerraceAt.Length; i++)
			{
				float to = i < TerraceAt.Length ? spire.At(TerraceAt[i]) - Hair : spire.At(NeedleFrom);
				pieces.Add(Prim(b, Cone(b, sides, spire.RadiusAt(to), spire.RadiusAt(from), to - from), new Vector3(0, (from + to) / 2, 0), LightGlass));
				from = to + TerraceThick + 2 * Hair;
			}
			float needle = spire.At(NeedleFrom) + Hair;
			pieces.Add(Prim(b, Cone(b, sides, 0, spire.RadiusAt(needle), spire.tip - needle), new Vector3(0, (needle + spire.tip) / 2, 0), White).Label("Needle"));
			return Join(b, pieces.ToArray());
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

		/// White blades standing off the spire, following its taper from its foot nearly to its tip
		private static GraphBuilder.NodeRef Blades(GraphBuilder b, SpireShape spire)
		{
			List<GraphBuilder.NodeRef> blades = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < spire.blades; k++)
			{
				float angle = (spire.angle + 90 + 360f * k / spire.blades) * Mathf.Deg2Rad;
				Vector3 out1 = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
				List<Vector3> along = new List<Vector3>();
				float width = BladeWidth(spire);
				for (int i = 0; i <= 19; i++)
				{
					float y = spire.At(0.95f * i / 19);
					along.Add(out1 * (spire.RadiusAt(y) + TerraceOut + width / 2 + 0.3f) + Vector3.up * y);
				}
				blades.Add(Points(b, along));
			}
			return Sweep(b, Join(b, blades.ToArray()), Quad(b, BladeWidth(spire), spire.radius * 0.18f), White);
		}

		/// A blade's depth out from the spire (m): its broad side faces out
		private static float BladeWidth(SpireShape spire) => spire.radius * 0.12f;

		// ---- what joins them

		/// A point on a spire's glass at height y facing a direction in plan, a little inside its facets so a joining piece meets it
		private static Vector3 OnSpire(SpireShape spire, float y, Vector3 toward)
		{
			Vector3 flat = new Vector3(toward.x, 0, toward.z).normalized;
			return spire.Centre + flat * (spire.RadiusAt(y) * 0.96f) + Vector3.up * y;
		}

		/// A curve from start to end bowed through middle
		private static GraphBuilder.NodeRef Bow(GraphBuilder b, Vector3 start, Vector3 middle, Vector3 end) =>
			b.Node("Curve/Quadratic Bezier").Set("Resolution", 16).Set("Start", start).Set("Middle", middle).Set("End", end);

		/// Four white buttresses sweeping from high on the great spire over the dome to the plinth, between the lesser spires
		private static GraphBuilder.NodeRef Buttresses(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> legs = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 4; k++)
			{
				float angle = 90 * k * Mathf.Deg2Rad;
				Vector3 out1 = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
				legs.Add(Bow(b, OnSpire(Great, 85, out1), out1 * 86 + Vector3.up * 70, out1 * 100 + Vector3.up * (ArcologyFloor + 1.6f)));
			}
			return Sweep(b, Join(b, legs.ToArray()), Quad(b, 7f, 3.2f), White);
		}

		/// Arches looping up and out between neighbouring lesser spires
		private static GraphBuilder.NodeRef Arches(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> arches = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < Lesser.Length; k++)
			{
				SpireShape a = Lesser[k], c = Lesser[(k + 1) % Lesser.Length];
				Vector3 between = (a.Centre + c.Centre) / 2, out1 = between.normalized;
				const float y = 70;
				arches.Add(Bow(b, OnSpire(a, y, c.Centre - a.Centre), out1 * between.magnitude * 1.15f + Vector3.up * 150, OnSpire(c, y, a.Centre - c.Centre)));
			}
			return Sweep(b, Join(b, arches.ToArray()), Quad(b, 7f, 3f), White);
		}

		/// A skybridge from each lesser spire to the great one, rising a little to its middle
		private static GraphBuilder.NodeRef Skybridges(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> bridges = new List<GraphBuilder.NodeRef>();
			foreach (SpireShape spire in Lesser)
			{
				float y = spire.At(0.6f);
				Vector3 start = OnSpire(spire, y, -spire.Centre), end = OnSpire(Great, y + 8, spire.Centre);
				bridges.Add(Bow(b, start, (start + end) / 2 + Vector3.up * 10, end));
			}
			return Sweep(b, Join(b, bridges.ToArray()), Quad(b, 7f, 3.5f), White);
		}
	}
}
