using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// The town buildings' kit of parts (Majeric, 2026-10-28: "buildings from blocks mixed and matched"; 2026-11-03: "more modular
	/// building to take advantage of batching"). Each part is one small mesh, drawn in one batch for every building in view, so a town
	/// costs by the parts it uses and not by its buildings: LayoutEdges draws them through LayoutTiles, as it does the lanes' trees.
	/// Straight lengths are a metre long and stretched; corners are turned and scaled, with their straights' depth scaled to match. The
	/// style is what already reads as solarpunk: white bullnose slabs proud of glass set in, planted trays, soft corners, pale rails
	public static class TownKit
	{
		public const float Storey = HumanScale.Storey, RimHeight = 0.4f, CornerRadius = 1.6f;

		/// Where the parts are kept, under Assets/GeometryNodes
		public const string Folder = "World/Town Kit";

		private const int Arcs = 4;

		private static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		/// A pool's and a railing's glass sit a touch above alpha 0, so the structure shader doesn't light them as windows at night
		private static readonly Color Pool = new(0.35f, 0.62f, 0.78f, 0.05f);
		private static readonly Color Lime = new(0.95f, 0.93f, 0.87f);
		private static readonly Color Wash = new(0.96f, 0.90f, 0.79f);
		private static readonly Color RailGlass = new(0.66f, 0.82f, 0.88f, 0.05f);
		private static readonly Color Timber = new(0.80f, 0.68f, 0.50f);

		/// A wall's section as (out from the wall's line, height) from the foot up, each stretch in its own colour. The floor is the slab's
		/// top, so the white under the glass is the sill (HumanScale): the eye stands in the glass, not under it
		private static (float Out, float Y)[] Band(float spandrel) => new[]
		{
			(0f, 0f), (0.18f, 0f), (0.3f, 0.1f), (0.3f, 0.3f), (0.18f, 0.4f), (0f, 0.4f), (0f, 0.4f + spandrel), (-0.2f, 0.4f + spandrel), (-0.2f, Storey),
		};

		private static Color[] BandColours(Color wall) => new[] { wall, wall, wall, wall, wall, wall, wall, Glass };

		private static readonly (float Out, float Y)[] WallSection = { (0.14f, 0f), (0.14f, 0.3f), (0f, 0.3f), (0f, Storey) };
		private static readonly Color[] WallColours = { Lime, Lime, White };
		private static readonly (float Out, float Y)[] RimSection = { (0f, 0f), (0.18f, 0f), (0.3f, 0.1f), (0.3f, 0.3f), (0.18f, RimHeight), (-0.75f, RimHeight) };
		private static readonly Color[] RimColours = { White, White, White, White, White };
		private static readonly (float Out, float Y)[] RailSection = { (0f, 0f), (0f, HumanScale.Rail), (-0.05f, HumanScale.Rail), (-0.05f, 0f), (0f, 0f) };
		private static readonly Color[] RailColours = { RailGlass, RailGlass, RailGlass, RailGlass };

		/// One part: what it's called, whose it is (empty: every province's) and how it's drawn
		public sealed class Part
		{
			public string Name, Province;
			public Action<PrismWriter> Draw;

			public string Graph => $"{Folder}/{Name}";
			public string Path => $"Assets/GeometryNodes/{Graph}.asset";

			/// The part with its levels of detail (LodGraphs), for drawing far off
			public string LevelsGraph => $"{Folder}/Levels/{Name}";
			public string LevelsPath => $"Assets/GeometryNodes/{LevelsGraph}.asset";
		}

		private static Part P(string name, string province, Action<PrismWriter> draw) => new Part { Name = name, Province = province, Draw = draw };

		public static readonly Part[] Parts =
		{
			P("Band Straight", "", w => Straight(w, Band(HumanScale.Sill), BandColours(White))),
			P("Band Corner", "", w => Corner(w, Band(HumanScale.Sill), BandColours(White))),
			P("Wash Straight", "", w => Straight(w, Band(HumanScale.Sill), BandColours(Wash))),
			P("Wash Corner", "", w => Corner(w, Band(HumanScale.Sill), BandColours(Wash))),
			P("Wall Straight", "", w => Straight(w, WallSection, WallColours)),
			P("Wall Corner", "", w => Corner(w, WallSection, WallColours)),
			P("Rim Straight", "", w => Straight(w, RimSection, RimColours, true)),
			P("Rim Corner", "", w => Corner(w, RimSection, RimColours, true)),
			P("Rail Straight", "", w => Straight(w, RailSection, RailColours)),
			P("Rail Corner", "", w => Corner(w, RailSection, RailColours)),
			P("Roof Tray", "", w => w.Polygon(FarmKit.Ring(Vector3.zero, 0.5f, 0.5f, 2.6f, 16), Vector3.up, Garden)),
			P("Shrub Round", "", w => Shrub(w, Vector3.zero, 1, 1.5f, Hedge, 1)),
			P("Shrub Tall", "", w => Shrub(w, Vector3.zero, 0.7f, 2.2f, Tone(Hedge, 1.3f), 2)),
			P("Slit Window", "", w => ArchZ(w, 0, 0, 0.7f, 2.2f, 0, 1, Glass, 4)),
			P("Arch Door", "", w =>
			{
				ArchZ(w, 0, 0, HumanScale.DoorWidth + 0.5f, HumanScale.Door + 0.45f, 0, 1, White, 4);
				ArchZ(w, 0, 0, HumanScale.DoorWidth + 0.25f, HumanScale.Door + 0.2f, 0.03f, 1, Wood, 4);
			}),
			P("Foot Bed", "", FootBed),
			P("Dome", "", w => Dome(w, Vector3.zero, 1, White)),
			P("Plinth", "", w => Box(w, -0.5f, 0.5f, -1, 0, -0.5f, 0.5f, DarkStone, BoxSides.Walls)),
			P("Court Tree", "", CourtTree),
			P("Wind Tower", "Dryfield", w => FormKit.Cylinder(w, Vector3.zero, 1, 1, 10, White, -1, false)),
			P("Wind Head", "Dryfield", WindHead),
			P("Court Pool", "Dryfield", CourtPool),
			P("Bell Gable", "Saltmere", w => Gable(w, White)),
			P("Wash Gable", "Saltmere", w => Gable(w, Wash)),
			P("Pier", "Saltmere", w => FormKit.Cylinder(w, Vector3.zero, 0.14f, 1, 6, DarkWood, -1, false)),
			P("Deck Floor", "Saltmere", w => w.Polygon(FarmKit.Ring(Vector3.zero, 0.5f, 0.5f, 2.6f, 16), Vector3.up, Timber)),
			P("Boat Vault", "Saltmere", BoatVault),
			P("Deck Stair", "Saltmere", DeckStair),
		};

		private static readonly Dictionary<string, int> Numbers = new Dictionary<string, int>();

		/// A part's number, by its name
		public static int Of(string name)
		{
			if (Numbers.Count == 0)
			{
				for (int i = 0; i < Parts.Length; i++)
				{
					Numbers[Parts[i].Name] = i;
				}
			}

			return Numbers[name];
		}

		/// A section closed into an outline: from its top back to its rearmost line, down to its foot and out to where it began. One that
		/// ends back where it began (a rail) is closed already; one that ends on its rearmost line (endsAtBack: a rim) goes straight down
		/// from there, since a step back along its top would add a point in line with the others
		private static (List<(float Out, float Y)> Section, List<Color> Colours) Solid(IList<(float Out, float Y)> section, IList<Color> colours, bool endsAtBack)
		{
			(float lastOut, float lastY) = section[section.Count - 1];
			if (lastOut == section[0].Out && lastY == section[0].Y)
			{
				return (new List<(float, float)>(section), new List<Color>(colours));
			}

			if (endsAtBack)
			{
				return (new List<(float, float)>(section) { (lastOut, section[0].Y), section[0] }, new List<Color>(colours) { White, White });
			}

			float back = float.PositiveInfinity;
			foreach ((float o, float _) in section)
			{
				back = Mathf.Min(back, o);
			}
			back -= 0.05f;
			List<(float, float)> closed = new List<(float, float)>(section) { (back, section[section.Count - 1].Y), (back, section[0].Y), section[0] };
			List<Color> painted = new List<Color>(colours) { White, White, White };
			return (closed, painted);
		}

		/// A section swept a metre along x, centred, facing +z out, closed into a solid
		private static void Straight(PrismWriter w, IList<(float Out, float Y)> open, IList<Color> openColours, bool endsAtBack = false)
		{
			(List<(float Out, float Y)> section, List<Color> colours) = Solid(open, openColours, endsAtBack);
			for (int k = 0; k + 1 < section.Count; k++)
			{
				(float o0, float y0) = section[k];
				(float o1, float y1) = section[k + 1];
				w.Polygon(new[] { V(-0.5f, y0, o0), V(0.5f, y0, o0), V(0.5f, y1, o1), V(-0.5f, y1, o1) }, new Vector3(0, o0 - o1, y1 - y0), colours[k]);
			}
		}

		/// A section swept a quarter turn from facing +z to facing +x, about the origin, the wall's line CornerRadius out, closed
		private static void Corner(PrismWriter w, IList<(float Out, float Y)> open, IList<Color> openColours, bool endsAtBack = false)
		{
			(List<(float Out, float Y)> section, List<Color> colours) = Solid(open, openColours, endsAtBack);
			for (int a = 0; a < Arcs; a++)
			{
				float a0 = a * Mathf.PI / 2 / Arcs, a1 = (a + 1) * Mathf.PI / 2 / Arcs;
				Vector3 d0 = V(Mathf.Sin(a0), 0, Mathf.Cos(a0)), d1 = V(Mathf.Sin(a1), 0, Mathf.Cos(a1));
				Vector3 middle = (d0 + d1).normalized;
				for (int k = 0; k + 1 < section.Count; k++)
				{
					(float o0, float y0) = section[k];
					(float o1, float y1) = section[k + 1];
					Vector3 p0 = d0 * (CornerRadius + o0) + Vector3.up * y0, p1 = d1 * (CornerRadius + o0) + Vector3.up * y0;
					Vector3 q0 = d0 * (CornerRadius + o1) + Vector3.up * y1, q1 = d1 * (CornerRadius + o1) + Vector3.up * y1;
					w.Polygon(new[] { p0, p1, q1, q0 }, middle * (y1 - y0) + Vector3.up * (o0 - o1), colours[k]);
				}
			}
		}

		/// A metre of planted bed at a wall's foot
		private static void FootBed(PrismWriter w)
		{
			Box(w, -0.5f, 0.5f, 0, 0.3f, 0, 0.28f, White, BoxSides.All, Garden);
			Shrub(w, V(0, 0.3f, 0.14f), 0.24f, 0.5f, Hedge, 3);
		}

		private static void Dome(PrismWriter w, Vector3 at, float radius, Color colour)
		{
			List<Vector3[]> rings = new List<Vector3[]>();
			const int Bands = 4;
			for (int k = 0; k <= Bands; k++)
			{
				float a = k / (float)Bands * Mathf.PI * 0.46f;
				rings.Add(FarmKit.Ring(at + Vector3.up * (Mathf.Sin(a) * radius * 0.8f), radius * Mathf.Cos(a), radius * Mathf.Cos(a), 1, 10));
			}

			// The top is fanned from its second point: the ring is a diamond with three points on each side, and a fan from the first
			// would run a triangle along a side
			FarmKit.Loft(w, rings, colour, 1, 0.02f, false);
			Vector3[] top = rings[Bands];
			for (int k = 2; k < top.Length; k++)
			{
				w.Polygon(new[] { top[1], top[k], top[(k + 1) % top.Length] }, Vector3.up, colour);
			}
		}

		private static void CourtTree(PrismWriter w)
		{
			FormKit.Cylinder(w, Vector3.zero, 0.05f, 0.5f, 5, DarkWood, 0.03f, false);
			FormKit.Blob(w, V(0, 0.72f, 0), V(0.3f, 0.3f, 0.3f), Tone(Garden, 0.9f), 1);
		}

		/// A wind catcher's head, a metre across: its openings in blue under a soft cap
		private static void WindHead(PrismWriter w)
		{
			FormKit.Cylinder(w, Vector3.zero, 0.92f, 1, 10, Glass, -1, false);
			FormKit.Cylinder(w, V(0, 1, 0), 1.14f, 0.25f, 10, White);
			Dome(w, V(0, 1.25f, 0), 1.02f, White);
		}

		private static void CourtPool(PrismWriter w)
		{
			w.Polygon(FarmKit.Ring(V(0, 0.08f, 0), 0.5f, 0.5f, 2.6f, 12), Vector3.up, Pool);
			Vector3[] rim = FarmKit.Ring(V(0, 0.06f, 0), 0.56f, 0.56f, 2.6f, 12);
			w.Polygon(rim, Vector3.up, White);
		}

		/// A soft bell gable a unit wide at its foot: out at the foot, drawn in at the neck, round at the head, an arched window in it
		private static void Gable(PrismWriter w, Color colour)
		{
			List<Vector3> front = new List<Vector3>();
			List<Vector3> back = new List<Vector3>();
			const int Steps = 8;
			for (int k = 0; k <= Steps; k++)
			{
				float a = k / (float)Steps * Mathf.PI;
				float across = Mathf.Cos(a) * (0.42f + 0.58f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 4));
				float up = Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 0.7f) * 1.8f;
				front.Add(V(across, up, 0));
				back.Add(V(across, up, -0.15f));
			}

			Fill(w, front, Vector3.forward, colour);
			Fill(w, back, Vector3.back, colour);
			for (int k = 0; k < Steps; k++)
			{
				Vector3 out0 = (front[k] + front[k + 1]) / 2;
				w.Polygon(new[] { front[k], front[k + 1], back[k + 1], back[k] }, new Vector3(out0.x, out0.y, 0), colour);
			}

			ArchZ(w, 0, 0.25f, 0.5f, 0.85f, 0.02f, 1, Glass, 4);
		}

		/// A planted vault a unit each way
		private static void BoatVault(PrismWriter w)
		{
			List<Vector3[]> rings = new List<Vector3[]>();
			float[] shape = { 1, 0.96f, 0.82f, 0.56f, 0.2f };
			for (int k = 0; k < shape.Length; k++)
			{
				rings.Add(FarmKit.Ring(V(0, k * 0.2f, 0), 0.5f * shape[k], 0.5f, 3, 14));
			}

			FarmKit.Loft(w, rings, Garden, 1, 0.08f);
		}

		/// How high a stilt house's deck stands (m), and how far its stair reaches out from it at a comfortable rise
		public const float StiltDeck = 0.9f;
		public static float StairReach => HumanScale.Steps(StiltDeck) * HumanScale.Tread;

		/// Steps down from a stilt house's deck, the top one against the deck's edge at the origin: one solid, its sides the stepped
		/// outline, so no step shares a face with the next
		private static void DeckStair(PrismWriter w)
		{
			int steps = HumanScale.Steps(StiltDeck);
			float tread = HumanScale.Tread;
			float Height(int k) => k >= steps ? 0 : StiltDeck * (steps - k) / steps;
			List<Vector3> outline = new List<Vector3> { V(0, 0, 0) };
			// (its quads are the faces of one solid, so it is bracketed as one: a quad on its own is a plate, FormKitB.Sheet)
			FormMesh.Begin(w);
			for (int k = 0; k < steps; k++)
			{
				outline.Add(V(0, Height(k), k * tread));
				outline.Add(V(0, Height(k), (k + 1) * tread));
				QuadY(w, -0.7f, 0.7f, k * tread, (k + 1) * tread, Height(k), 1, White);
				QuadZ(w, -0.7f, 0.7f, Height(k + 1), Height(k), (k + 1) * tread, 1, White);
			}

			outline.Add(V(0, 0, steps * tread));
			QuadZ(w, -0.7f, 0.7f, 0, StiltDeck, 0, -1, White);
			QuadY(w, -0.7f, 0.7f, 0, steps * tread, 0, -1, White);
			Fill(w, outline.Select(p => V(0.7f, p.y, p.z)).ToList(), Vector3.right, White);
			Fill(w, outline.Select(p => V(-0.7f, p.y, p.z)).ToList(), Vector3.left, White);
			FormMesh.End(w);
		}
	}

	/// One part of the kit, as a graph: a mesh to be drawn in batches, no collider. The kit's graphs are this and nothing else
	[GeoNode("World/Town Part")]
	public class TownPartNode : GeoNode
	{
		public override void Define()
		{
			InString("Part", "Band Straight");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			PrismWriter w = new PrismWriter();
			TownKit.Parts[TownKit.Of(ctx.String("Part"))].Draw(w);
			w.CloseHoles();
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
		}
	}
}
