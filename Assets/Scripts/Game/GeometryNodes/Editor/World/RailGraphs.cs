using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The railway kit (Majeric, 2026-10-22: "I would like trains to connect them over land", with tunnels through
	/// mountains, and glass walls where one goes through the ocean). The railway builder will sweep these along its
	/// lines, so every graph that follows a line takes a Curve input and shows a default one when nothing is connected.
	///
	/// The line is the centre of the track at the top of the ballast; everything is built around it in its own frame
	/// (x across, y up, z along), so a graph gives the same shape on a hill as on the flat. Right of travel is +x.
	/// Repeating parts (sleepers, masts, ribs, lamps, floor slabs) are instances on points along the line; the long
	/// parts (ballast, rails, lining, deck, glass) are one section swept along it.
	///
	/// Materials by slot: 0 plain, 1 dappled plants, 2 earth, 3 rail glass (tinted by vertex colour, seen from both
	/// sides), 4 warm lamp strip, 5 cyan transit strip. Saved to Assets/GeometryNodes/World/Rail.
	public static partial class RailGraphs
	{
		public const string Folder = "Assets/GeometryNodes/World/Rail";

		public static readonly string[] Names =
		{
			"Rail Track", "Rail Viaduct", "Rail Viaduct Deck", "Rail Pier", "Rail Tall Pier", "Rail Pier Head", "Rail Bore", "Rail Hill Portal", "Rail Mountain Portal", "Rail Glass Tunnel", "Rail Shore Portal", "Rail Station", "Rail Train", "Rail Demo",
			"Lane Bridge", "Rail Level Crossing", "Rail Block", "Rail Block Dark",
			"Rail Viaduct Arch", "Rail Arch Shop Head", "Rail Arch Shopfront", "Rail Pier Leg", "Rail Pier Lintel",
		};

		public const int GlassSlot = 3, LampSlot = 4, CyanSlot = 5;

		public static readonly Color Ballast = new(0.56f, 0.54f, 0.51f);
		public static readonly Color Sleeper = new(0.70f, 0.68f, 0.64f);
		public static readonly Color Steel = new(0.50f, 0.52f, 0.55f);
		public static readonly Color Concrete = new(0.93f, 0.93f, 0.91f);
		public static readonly Color Lining = new(0.86f, 0.86f, 0.83f);
		public static readonly Color Dado = new(0.62f, 0.64f, 0.64f);
		public static readonly Color PortalStone = new(0.60f, 0.55f, 0.46f);
		public static readonly Color SeaGlass = new(0.36f, 0.64f, 0.88f, 0.30f);
		public static readonly Color Floor = new(0.70f, 0.71f, 0.70f);
		public static readonly Color LampWhite = new(1f, 0.93f, 0.78f);
		public static readonly Color Barrel = new(0.32f, 0.33f, 0.33f);

		private static bool _save;
		private static Dictionary<string, GeometryGraph> _made;

		[MenuItem("Tools/Geometry Nodes/Create Rail Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} rail graphs in {Folder}");

		/// Makes (or remakes, keeping their asset ids) every rail graph in dependency order; save false builds them in
		/// memory only
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				EnsureFolder(Folder);
				BoreMaterial();
			}
			_made = new Dictionary<string, GeometryGraph>();
			Add("Rail Track", TrackGraph);
			Add("Rail Viaduct", ViaductGraph);
			Add("Rail Viaduct Deck", ViaductDeckGraph);
			Add("Rail Pier", PierGraph);
			Add("Rail Tall Pier", TallPierGraph);
			Add("Rail Pier Head", PierHeadGraph);
			Add("Rail Viaduct Arch", g => KitGraph(g, ViaductKit.Part.ArchBay));
			Add("Rail Arch Shop Head", g => KitGraph(g, ViaductKit.Part.ShopHead));
			Add("Rail Arch Shopfront", g => KitGraph(g, ViaductKit.Part.Shopfront));
			Add("Rail Pier Leg", g => KitGraph(g, ViaductKit.Part.Leg));
			Add("Rail Pier Lintel", g => KitGraph(g, ViaductKit.Part.Lintel));
			Add("Rail Bore", BoreGraph);
			Add("Rail Hill Portal", HillPortalGraph);
			Add("Rail Mountain Portal", MountainPortalGraph);
			Add("Rail Glass Tunnel", GlassTunnelGraph);
			Add("Rail Shore Portal", ShorePortalGraph);
			Add("Rail Station", StationGraph);
			Add("Rail Train", TrainGraph);
			Add("Rail Demo", DemoGraph);
			Add("Lane Bridge", LaneBridgeGraph);
			Add("Rail Level Crossing", LevelCrossingGraph);
			Add("Rail Block", BlockGraph);
			Add("Rail Block Dark", DarkBlockGraph);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return _made;
		}

		/// The two graphs with a viaduct's deck in them, without making every rail graph again (the track they carry as it is saved)
		public static void CreateViaductDecks()
		{
			_save = true;
			_made ??= new Dictionary<string, GeometryGraph>();
			EnsureFolder(Folder);
			_made["Rail Track"] = Load("Rail Track");
			Add("Rail Viaduct", ViaductGraph);
			Add("Rail Viaduct Deck", ViaductDeckGraph);
			AssetDatabase.SaveAssets();
		}

		/// The station's graph alone, without making every rail graph again (it holds no other rail graph)
		public static void CreateStation()
		{
			_save = true;
			_made ??= new Dictionary<string, GeometryGraph>();
			EnsureFolder(Folder);
			Add("Rail Station", StationGraph);
			AssetDatabase.SaveAssets();
		}

		private static void Add(string name, System.Action<GraphBuilder> build) => _made[name] = Make(Folder, name, build, _save);

		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		// ------------------------------------------------------------------------------------------------------------
		// Shared pieces

		/// A closed section from x, y pairs (x across, y up)
		private static GraphBuilder.NodeRef Poly(GraphBuilder b, params float[] xy) =>
			Profile(b, Enumerable.Range(0, xy.Length / 2).Select(i => new Vector2(xy[2 * i], xy[2 * i + 1])).ToArray(), 0);

		/// An open curve through points in a plane, "x,y,z; ..." (also an open section for a lining)
		private static GraphBuilder.NodeRef Path(GraphBuilder b, IEnumerable<Vector3> points) =>
			b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", points.Select(p => Fmt(p.x, p.y, p.z))));

		/// Points on an arc about (cx, cy), angles in degrees, both ends included
		private static List<Vector2> Arc(float cx, float cy, float radius, float from, float to, int steps)
		{
			List<Vector2> points = new List<Vector2>();
			for (int i = 0; i <= steps; i++)
			{
				float a = Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad;
				points.Add(new Vector2(cx + radius * Mathf.Cos(a), cy + radius * Mathf.Sin(a)));
			}
			return points;
		}

		/// The graph's Curve input (or a default one) cut into pieces no longer than Segment Length, so what is swept
		/// along it costs the same per metre whatever points the railway builder gives
		private static GraphBuilder.NodeRef Line(GraphBuilder b)
		{
			GraphBuilder.NodeRef curve = CurveIn(b, DefaultArc(b, 30, 4));
			return b.Node("Curve/Resample Curve").Setting("Mode", "Length").FromInput("Segment Length", "Length").From(curve, Out(curve), "Curve").Label("The line, in pieces");
		}

		/// Points along a line every so many metres (a number, or a graph input's name), facing along it
		private static GraphBuilder.NodeRef Spots(GraphBuilder b, GraphBuilder.NodeRef line, object spacing, float least = 1f)
		{
			GraphBuilder.NodeRef gap = Math(b, "Maximum", spacing, least).Node;
			return b.Node("Curve/Curve to Points").Setting("Mode", "Length").From(line, "Curve", "Curve").From(gap, "Value", "Length");
		}

		/// A part set on the points of a line, turned along it, made real
		private static GraphBuilder.NodeRef Along(GraphBuilder b, GraphBuilder.NodeRef spots, GraphBuilder.NodeRef part, string label, F? scale = null) =>
			Realize(b, Instance(b, spots, "Points", part, new F(spots, "Rotation"), scale).Label(label));

		/// The geometry when a graph input is above nothing, else empty
		private static GraphBuilder.NodeRef When(GraphBuilder b, string input, GraphBuilder.NodeRef geometry, string label)
		{
			GraphBuilder.NodeRef wanted = b.Node("Utility/Compare").Setting("Operation", "Greater Than").FromInput(input, "A").Set("B", 0.5f).Label(label);
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(wanted, "Result", "Switch").From(geometry, Out(geometry), "True")
				.From(b.Node("Geometry/Join Geometry").Label("None"), "Geometry", "False").Label(label);
		}

		/// A box that can be walked on and is not drawn: the box collider of the geometry's bounds, with the geometry
		/// itself taken away. The drawn floor is a swept section; this is what stands under it.
		private static GraphBuilder.NodeRef Walkable(GraphBuilder b, GraphBuilder.NodeRef box, string name)
		{
			GraphBuilder.NodeRef collider = b.Node("Geometry/Box Collider").Set("Name", name).From(box, Out(box), "Geometry");
			return b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true).From(collider, "Geometry", "Geometry").Label("Collider only");
		}

		/// Pieces of a kit that meet face to face stand this far apart (m), so each is a closed shell of its own: touching,
		/// they shared edges with four faces, which isn't a solid (Majeric, 2026-11-03: manifold models)
		private const float Apart = 0.001f;

		/// A thin wall along a path in a section, as narrow closed strips, one a segment, Apart from each other: a single
		/// swept band would be capped by a fan across its curve, which stood a sheet over the line at each end. The strips
		/// run from inner to outer off the path, away from centre
		private static GraphBuilder.NodeRef Bands(GraphBuilder b, IReadOnlyList<Vector2> path, Vector2 centre, float inner, float outer)
		{
			List<GraphBuilder.NodeRef> strips = new List<GraphBuilder.NodeRef>();
			for (int i = 0; i + 1 < path.Count; i++)
			{
				Vector2 along = (path[i + 1] - path[i]).normalized;
				Vector2 a = path[i] + along * Apart, c = path[i + 1] - along * Apart;
				Vector2 normal = new Vector2(-along.y, along.x);
				normal = Vector2.Dot(normal, (a + c) / 2 - centre) < 0 ? -normal : normal;
				Vector2[] quad = { a + normal * inner, c + normal * inner, c + normal * outer, a + normal * outer };
				float area = 0;
				for (int k = 0; k < 4; k++)
				{
					area += quad[k].x * quad[(k + 1) % 4].y - quad[(k + 1) % 4].x * quad[k].y;
				}
				if (area < 0)
				{
					System.Array.Reverse(quad);
				}
				strips.Add(Poly(b, quad.SelectMany(q => new[] { q.x, q.y }).ToArray()));
			}
			return Join(b, strips.ToArray());
		}

		/// A wall with an opening cut in from its bottom edge: x across, u up; filled flat, thickened back from the
		/// face (which looks towards -z at z = 0), lying in the portal's frame
		private static GraphBuilder.NodeRef WallWithOpening(GraphBuilder b, List<Vector2> opening, float bottom, float halfWidth, float top, float thickness, Color colour)
		{
			List<Vector3> outline = new List<Vector3>
			{
				new(-halfWidth, 0, bottom), new(opening[0].x, 0, bottom),
			};
			outline.AddRange(opening.Select(p => new Vector3(p.x, 0, p.y)));
			outline.Add(new Vector3(opening[opening.Count - 1].x, 0, bottom));
			outline.Add(new Vector3(halfWidth, 0, bottom));
			outline.Add(new Vector3(halfWidth, 0, top));
			outline.Add(new Vector3(-halfWidth, 0, top));
			GraphBuilder.NodeRef face = b.Node("Curve/Fill Curve").From(Path(b, outline).Setting("Cyclic", true), "Curve", "Curve");
			return Paint(b, Move(b, Thick(b, face, thickness), new Vector3(0, 0, thickness), null, new Vector3(-90, 0, 0)), colour);
		}

		/// A filled face thickened up into a closed slab: extruded, with the face it started from kept, turned, as its
		/// bottom (extruding takes it away, and left the wall open underneath)
		private static GraphBuilder.NodeRef Thick(GraphBuilder b, GraphBuilder.NodeRef face, float thickness)
		{
			GraphBuilder.NodeRef slab = b.Node("Mesh/Extrude Faces").Set("Offset", Vector3.up).Set("Offset Scale", thickness).From(face, "Mesh", "Mesh");
			return Join(b, slab, b.Node("Mesh/Flip Faces").From(face, "Mesh", "Mesh").Label("Its bottom"));
		}

		// ------------------------------------------------------------------------------------------------------------
		// Track

		/// The track: ballast and planted verges, sleepers, two rails, and catenary (a slim white mast every Mast
		/// Spacing with a contact wire along the line). Standard gauge, rail head 0.33 m above the ballast's top.
		private static void TrackGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the track follows: its centre at the top of the ballast");
			Param(b, "Segment Length", ValueKind.Float, 4f, "The longest piece swept at a time (m)", 1, 10, true);
			Param(b, "Sleeper Spacing", ValueKind.Float, 0.7f, "Between sleepers (m)", 0.4f, 1.5f, true);
			Param(b, "Mast Spacing", ValueKind.Float, 40f, "A catenary mast every so many metres (0: none)", 0, 120, true);
			Param(b, "Wire Height", ValueKind.Float, 5.2f, "The contact wire above the ballast (m; 0: no wire)", 0, 7, true);
			b.Output(Join(b, Part(b, "Ballast", TrackBallast), Part(b, "Sleepers", TrackSleepers), Part(b, "Rails", TrackRails), Part(b, "Catenary", TrackCatenary)), "Geometry");
		}

		/// A trapezoid of ballast sunk into the ground, and no verge of its own: the ground's own texture runs up to the ballast, on a deck
		/// the deck's stone edge (Majeric, 2026-11-11: accents "should really match the surrounding texture and colouring")
		private static GraphBuilder.NodeRef TrackBallast(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			GraphBuilder.NodeRef bed = Paint(b, Sweep(b, line, Poly(b, -2.1f, -0.55f, 2.1f, -0.55f, 1.65f, 0f, -1.65f, 0f)), Ballast).Label("Ballast");
			return Slot(b, bed, Plain);
		}

		/// Concrete sleepers across the line, one box each
		private static GraphBuilder.NodeRef TrackSleepers(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Sleeper Spacing", 0.4f);
			GraphBuilder.NodeRef sleeper = BoxAt(b, new Vector3(2.6f, 0.16f, 0.26f), new Vector3(0, 0.08f, 0), Sleeper).Label("A sleeper");
			return Slot(b, Along(b, spots, sleeper, "Sleepers"), Plain);
		}

		/// Two rails 1.435 m apart: a six-sided section, foot to head, with its foot on the sleepers
		private static GraphBuilder.NodeRef TrackRails(GraphBuilder b)
		{
			GraphBuilder.NodeRef Rail(float x) => Poly(b, x - 0.07f, 0.16f, x + 0.07f, 0.16f, x + 0.025f, 0.23f, x + 0.04f, 0.33f, x - 0.04f, 0.33f, x - 0.025f, 0.23f);
			return Slot(b, Paint(b, Sweep(b, Line(b), Join(b, Rail(-0.7175f), Rail(0.7175f))), Steel), Plain).Label("Rails");
		}

		/// Masts to the right of travel with an arm over the line, and the wire. Slim and white, with a planted foot.
		private static GraphBuilder.NodeRef TrackCatenary(GraphBuilder b) =>
			Join(b, Part(b, "Masts", TrackMasts), Part(b, "Wire", TrackWire));

		private static GraphBuilder.NodeRef TrackMasts(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Mast Spacing", 5f);
			GraphBuilder.NodeRef pole = Paint(b, Move(b, Cyl(b, 6, 0.09f, 6.9f), new Vector3(3.1f, 2.95f, 0)), Concrete).Label("Pole");
			GraphBuilder.NodeRef arm = BoxAt(b, new Vector3(3.3f, 0.1f, 0.12f), new Vector3(1.45f, 5.75f, 0), Concrete).Label("Arm");
			GraphBuilder.NodeRef hanger = BoxAt(b, new Vector3(0.04f, 0.5f, 0.04f), new Vector3(0, 5.45f, 0), Dark).Label("Hanger");
			// (no planted foot: a green block at each mast, on a deck as on the ground, was another accent of its own colour)
			GraphBuilder.NodeRef masts = Slot(b, Along(b, spots, Join(b, pole, arm, hanger), "Masts"), Plain);
			return When(b, "Mast Spacing", masts, "Masts wanted?");
		}

		private static GraphBuilder.NodeRef TrackWire(GraphBuilder b)
		{
			GraphBuilder.NodeRef wire = Slot(b, Place(b, Paint(b, Sweep(b, Line(b), Rect(b, -0.025f, 0.025f, -0.025f, 0.025f)), Dark), Vec(b, null, "Wire Height", null)), Plain).Label("Contact wire");
			return When(b, "Wire Height", wire, "Wire wanted?");
		}

		/// The track as a group, ready to wire: its curve and pieces from this graph's inputs; masts and wire by number
		private static GraphBuilder.NodeRef TrackGroup(GraphBuilder b, float mastSpacing, float wireHeight) =>
			Group(b, _made["Rail Track"], "Track").FromInput("Curve", "Curve").FromInput("Segment Length", "Segment Length")
				.Set("Mast Spacing", mastSpacing).Set("Wire Height", wireHeight);

		// ------------------------------------------------------------------------------------------------------------
		// Viaduct

		private const float DeckDepth = 1.3f, ArchRise = 5.0f, ArchHalfSpan = 11.5f;

		/// The province's stone, the viaduct's every structural part's (PathStyle.Stone; Layout.LayoutEdges.ViaductInputs): no white
		/// concrete on civil works (docs/intersections-kit.md)
		private static void StoneParam(GraphBuilder b) =>
			Param(b, "Stone", ValueKind.Color, PathStyle.Stone(null), "The province's stone (PathStyle.Stone): piers, arches, deck and parapets");

		/// A deck's two sides, each its parapet and kerb: the builder leaves one off where another track shares the deck on that side
		/// (a turnout's two lines, Layout.LayoutEdges.DeckSides), since it would stand across the other's rails
		private static void SidesParam(GraphBuilder b)
		{
			Param(b, "Left Side", ValueKind.Float, 1f, "The parapet and kerb to the left of travel (0: none, where another track shares the deck)", 0, 1, true);
			Param(b, "Right Side", ValueKind.Float, 1f, "The parapet and kerb to the right of travel (0: none, where another track shares the deck)", 0, 1, true);
		}

		/// A box of a size centred at a place, in the Stone input's colour
		private static GraphBuilder.NodeRef StoneBox(GraphBuilder b, Vector3 size, Vector3 at) => Paint(b, Move(b, Box(b, size), at), "Stone");

		/// One part of the viaduct kit (ViaductKit: the arcade's arch bay, a shop's head and front, a straddle's leg and lintel) in the
		/// Stone input's colour; the builder copies and stretches it (Layout.LayoutEdges.Piers)
		private static void KitGraph(GraphBuilder b, ViaductKit.Part part)
		{
			StoneParam(b);
			b.Output(b.Node("World/Rail Viaduct").Setting("Part", part.ToString()).FromInput("Stone", "Stone").Label(part.ToString()), "Mesh");
		}

		/// A viaduct for rivers and valleys in the province's stone: a deck with parapets carrying the track, paired arch ribs
		/// under it, and twin piers every Span that reach down to whatever ground the physics scene has below
		private static void ViaductGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the viaduct carries: the top of the ballast");
			Param(b, "Segment Length", ValueKind.Float, 4f, "The longest piece swept at a time (m)", 1, 10, true);
			Param(b, "Span", ValueKind.Float, 24f, "Between piers (m)", 12, 40, true);
			Param(b, "Reach", ValueKind.Float, 120f, "How far below the deck to look for ground (m)", 10, 300, true);
			StoneParam(b);
			SidesParam(b);
			b.Output(Join(b, TrackGroup(b, 40f, 5.2f), Part(b, "Deck", ViaductDeck), Part(b, "Walkway", ViaductWalkway), Part(b, "Piers", ViaductPiers), Part(b, "Caps", ViaductCaps), Part(b, "Arches", ViaductArches)), "Geometry");
		}

		/// The viaduct without its piers, for a builder that stands its own piers on ground it already knows
		/// (Layout.LayoutEdges): the full viaduct finds the ground by physics raycast, which only works on the main thread
		private static void ViaductDeckGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the viaduct carries: the top of the ballast");
			Param(b, "Segment Length", ValueKind.Float, 4f, "The longest piece swept at a time (m)", 1, 10, true);
			StoneParam(b);
			SidesParam(b);
			b.Output(Join(b, TrackGroup(b, 40f, 5.2f), Part(b, "Deck", ViaductDeck), Part(b, "Walkway", ViaductWalkway)), "Geometry");
		}

		/// A metre cube of stone standing on its corner at the origin, and one of the shadowed stone inside a culvert: a river
		/// crossing's headwalls, wing walls and trough are copies of these stretched to size (LayoutEdges.RiverCrossings, which tints
		/// them to the province's stone)
		private static void BlockGraph(GraphBuilder b)
		{
			StoneParam(b);
			b.Output(Slot(b, StoneBox(b, Vector3.one, Vector3.one / 2).Label("Block"), Plain), "Geometry");
		}

		private static void DarkBlockGraph(GraphBuilder b) => b.Output(Slot(b, BoxAt(b, Vector3.one, Vector3.one / 2, Barrel).Label("Block"), Plain), "Geometry");

		/// One pier: a stone pier a metre high hanging from the deck's underside (the origin), its foot a little wider, a copy of it
		/// scaled to reach the ground (ViaductKit's; the viaduct's arcade and its deck spans both stand on it)
		private static void PierGraph(GraphBuilder b) => KitGraph(b, ViaductKit.Part.Pier);

		/// A tall viaduct's tower (Layout.RailPiers): three stone tiers a metre tall in all, hanging from the deck's underside
		/// (the origin), a copy of it scaled to reach the ground, so a tall tower has tall tiers
		private static void TallPierGraph(GraphBuilder b)
		{
			StoneParam(b);
			b.Output(Slot(b, Part(b, "Tower Tiers", TowerTiers), Plain), "Geometry");
		}

		private static GraphBuilder.NodeRef TowerTiers(GraphBuilder b) => Join(b, StoneBox(b, new Vector3(4.4f, 0.5f, 2.6f), new Vector3(0, -0.25f, 0)).Label("Top tier"),
			StoneBox(b, new Vector3(5.8f, 0.3f, 3.6f), new Vector3(0, -0.65f, 0)).Label("Middle tier"), StoneBox(b, new Vector3(7.4f, 0.2f, 4.8f), new Vector3(0, -0.9f, 0)).Label("Foot tier"));

		/// The girder a tower carries, 60 m long and deepest over the tower (haunched, as a balanced cantilever is), its top at
		/// the deck's underside: the deck alone can't span so far
		private static void PierHeadGraph(GraphBuilder b)
		{
			StoneParam(b);
			b.Output(Slot(b, Part(b, "Haunched Girder", HaunchedGirder), Plain), "Geometry");
		}

		private static GraphBuilder.NodeRef HaunchedGirder(GraphBuilder b)
		{
			const float half = 30, shallow = 0.6f, deep = 5, haunch = 4;
			GraphBuilder.NodeRef across = Path(b, new[] { new Vector3(-2.4f, 0, 0), new Vector3(2.4f, 0, 0) });
			GraphBuilder.NodeRef side = Poly(b, -half, 0, half, 0, half, -shallow, haunch, -deep, -haunch, -deep, -half, -shallow);
			return Paint(b, Sweep(b, across, side), "Stone").Label("Girder");
		}

		/// The deck: a slab and two parapets, and a stone kerb each side of the ballast, all the province's stone (no green strip: the
		/// deck's edge is stone like the deck). Closed sections of their own rather than one tray: a sweep's end cap is a fan, which
		/// across a tray's concave section stood a wall over the track at every run's end. A side's parapet and kerb are left off
		/// by its input (SidesParam); the slab and shoulders stay, lying under the other track's ballast
		private static GraphBuilder.NodeRef ViaductDeck(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			// The slab stops under the ballast (the track's trapezoid, 0.55 m deep) and a shoulder of stone each side of it
			// carries the deck's top out to the parapets, its inner face the ballast's own slope. As one slab up to the deck's
			// top, the ballast lay sunk half a metre in the stone, and at a run's end the two end faces lay in one another
			const float shoulder = 2.1f - 0.45f * 0.5f / 0.55f;
			GraphBuilder.NodeRef tray = Slot(b, Paint(b, Sweep(b, line, Join(b, Rect(b, -3f, 3f, -DeckDepth, -0.55f), Poly(b, -3f, -0.55f + Apart, -2.1f, -0.55f + Apart, -shoulder, -0.05f, -3f, -0.05f),
					Poly(b, 2.1f, -0.55f + Apart, 3f, -0.55f + Apart, 3f, -0.05f, shoulder, -0.05f))), "Stone"), Plain)
				.Label("Deck slab and shoulders");
			GraphBuilder.NodeRef Side(float parapetFrom, float parapetTo, float kerbFrom, float kerbTo, string input)
			{
				GraphBuilder.NodeRef side = Slot(b, Paint(b, Sweep(b, line, Join(b, Rect(b, parapetFrom, parapetTo, -0.05f + Apart, 0.55f), Rect(b, kerbFrom, kerbTo, -0.05f + Apart, 0.12f))), "Stone"), Plain)
					.Label($"{input}: parapet and kerb");
				return When(b, input, side, $"{input} wanted?");
			}
			// (a section swept along the line lies with its +x to the left of the way the line's points run: measured, a deck on a
			// line running +z with only the +x parapet has it at -x in the world. The inputs are named for the side of travel)
			return Join(b, tray, Side(2.8f, 3f, 2.15f, 2.75f, "Left Side"), Side(-3f, -2.8f, -2.75f, -2.15f, "Right Side"));
		}

		/// The floor you can walk on: a box collider under each piece of deck, not drawn
		private static GraphBuilder.NodeRef ViaductWalkway(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 2f);
			GraphBuilder.NodeRef slab = Walkable(b, Move(b, Box(b, Vector3.one), new Vector3(0, -0.6f, 0), new Vector3(5.7f, 1.0f, 4.4f)), "Viaduct Deck");
			return Along(b, spots, slab, "Deck colliders");
		}

		/// How many whole spans fit the line, and how long each really is, so piers land on both ends of any length
		private static (GraphBuilder.NodeRef Line, GraphBuilder.NodeRef Length, GraphBuilder.NodeRef Count, F Spacing) Spans(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			GraphBuilder.NodeRef length = b.Node("Curve/Curve Length").From(line, "Curve", "Curve");
			F ratio = Math(b, "Maximum", Math(b, "Divide", new F(length, "Length"), "Span"), 1f);
			GraphBuilder.NodeRef count = ratio.To(b.Node("Utility/Float to Integer").Setting("Mode", "Round"), "Float").Label("Whole spans");
			return (line, length, count, Math(b, "Divide", new F(length, "Length"), new F(count, "Integer")));
		}

		/// Twin columns under the parapets at every span, as long as the ground is far below (at least 4 m, and 1.5 m
		/// sunk), under a cross beam
		private static GraphBuilder.NodeRef ViaductPiers(GraphBuilder b)
		{
			(GraphBuilder.NodeRef line, GraphBuilder.NodeRef _, GraphBuilder.NodeRef count, F _) = Spans(b);
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(line, "Curve", "Curve").From(Math(b, "Add", new F(count, "Integer"), 1f).Node, "Value", "Count");
			GraphBuilder.NodeRef under = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, -DeckDepth, 0)).From(spots, "Points", "Geometry").Label("Underside of the deck");
			GraphBuilder.NodeRef ray = b.Node("Sample/Physics Raycast").Set("Ray Length", 400f).FromInput("Reach", "Ray Length").Label("Ground below");
			F reach = Math(b, "Add", Math(b, "Maximum", new F(ray, "Hit Distance"), 4f), 1.5f);
			GraphBuilder.NodeRef columns = Part(b, "Pier Columns", PierColumns);
			GraphBuilder.NodeRef tall = Realize(b, Instance(b, under, "Geometry", columns, new F(spots, "Rotation"), Vec(b, 1f, reach, 1f)).Label("Columns to the ground"));
			return Slot(b, tall, Plain);
		}

		/// The cross beam under the deck at each pier
		private static GraphBuilder.NodeRef ViaductCaps(GraphBuilder b)
		{
			(GraphBuilder.NodeRef line, GraphBuilder.NodeRef _, GraphBuilder.NodeRef count, F _) = Spans(b);
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(line, "Curve", "Curve").From(Math(b, "Add", new F(count, "Integer"), 1f).Node, "Value", "Count");
			GraphBuilder.NodeRef beam = StoneBox(b, new Vector3(6.4f, 0.9f, 2.2f), new Vector3(0, -DeckDepth - 0.45f, 0)).Label("Cross beam");
			return Slot(b, Along(b, spots, beam, "Cross beams"), Plain);
		}

		/// A pair of columns one metre high, hanging from the origin, scaled to the ground by the pier
		private static GraphBuilder.NodeRef PierColumns(GraphBuilder b) => Join(b, StoneBox(b, new Vector3(1.0f, 1f, 1.8f), new Vector3(2.3f, -0.5f, 0)),
			StoneBox(b, new Vector3(1.0f, 1f, 1.8f), new Vector3(-2.3f, -0.5f, 0)));

		/// Paired arch ribs half a span after each pier: half ellipses whose crown touches the deck
		private static GraphBuilder.NodeRef ViaductArches(GraphBuilder b)
		{
			(GraphBuilder.NodeRef line, GraphBuilder.NodeRef length, GraphBuilder.NodeRef count, F spacing) = Spans(b);
			F half = Math(b, "Multiply", spacing, 0.5f);
			GraphBuilder.NodeRef cut = b.Node("Curve/Trim Curve").Setting("Mode", "Length").From(line, "Curve", "Curve").From(half.Node, half.Port, "Start")
				.From(Math(b, "Subtract", new F(length, "Length"), half).Node, "Value", "End").Label("Half a span in from each end");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(cut, "Curve", "Curve").From(count, "Integer", "Count");
			GraphBuilder.NodeRef ribs = Part(b, "Arch Ribs", ArchRibs);
			return Slot(b, Along(b, spots, ribs, "Arches", Vec(b, 1f, 1f, Math(b, "Divide", spacing, 24f))), Plain);
		}

		private static GraphBuilder.NodeRef ArchRibs(GraphBuilder b)
		{
			List<Vector3> Rib(float x)
			{
				float crown = -DeckDepth - 0.4f;
				List<Vector3> points = new List<Vector3>();
				foreach (Vector2 p in Arc(0, 0, 1, 0, 180, 12))
				{
					points.Add(new Vector3(x, crown - ArchRise + ArchRise * p.y, ArchHalfSpan * p.x));
				}
				return points;
			}

			return Paint(b, Sweep(b, Join(b, Path(b, Rib(2.3f)), Path(b, Rib(-2.3f))), Rect(b, -0.35f, 0.35f, -0.35f, 0.35f)), "Stone").Label("Two ribs");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Mountain tunnel

		private const float BoreHalfWidth = 3.3f, BoreSpring = 1.9f;

		/// The inside of the bore, left wall base up over the crown to the right: a horseshoe 6.6 m wide and 5.2 m high
		private static List<Vector2> Horseshoe(float halfWidth, float spring, int steps)
		{
			List<Vector2> points = new List<Vector2> { new(-halfWidth, -0.05f) };
			points.AddRange(Arc(0, spring, halfWidth, 180, 0, steps));
			points.Add(new Vector2(halfWidth, -0.05f));
			return points;
		}

		/// A lined bore along the line: a white horseshoe lining with a dark dado, track and floor inside, emissive
		/// strips either side, and a real lamp every Lamp Spacing. The portals are separate graphs, set at the ends.
		private static void BoreGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the bore follows: the top of the ballast");
			Param(b, "Segment Length", ValueKind.Float, 6f, "The longest piece swept at a time (m)", 1, 10, true);
			Param(b, "Lamp Spacing", ValueKind.Float, 24f, "A lamp every so many metres", 10, 120, true);
			b.Output(Join(b, TrackGroup(b, 0f, 4.7f), Part(b, "Lining", BoreLining), Part(b, "Floor", BoreFloor), Part(b, "Solid Floor", p => BoreSolid(p, new Vector3(0, -0.45f, 0), 10.6f, 0.8f, "Bore Floor")),
				Part(b, "Solid Crown", p => BoreSolid(p, new Vector3(0, 5.7f, 0), 10.6f, 1f, "Bore Crown")), Part(b, "Solid Left", p => BoreSolid(p, new Vector3(-4.3f, 2.8f, 0), 2f, 6f, "Bore Wall")),
				Part(b, "Solid Right", p => BoreSolid(p, new Vector3(4.3f, 2.8f, 0), 2f, 6f, "Bore Wall")), Part(b, "Lighting", BoreLighting)), "Geometry");
		}

		/// The lining, a wall 0.2 m thick whose inside is the horseshoe, and the dado along its foot
		private static GraphBuilder.NodeRef BoreLining(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			GraphBuilder.NodeRef shell = Paint(b, Sweep(b, line, Bands(b, Horseshoe(BoreHalfWidth, BoreSpring, 10), new Vector2(0, BoreSpring), 0, 0.2f)), Lining).Label("Lining");
			GraphBuilder.NodeRef dado = Paint(b, Sweep(b, line, Join(b, Rect(b, -3.28f, -3.1f, -0.05f, 1.0f), Rect(b, 3.1f, 3.28f, -0.05f, 1.0f))), Dado).Label("Dado");
			return Slot(b, Join(b, shell, dado), Plain);
		}

		/// The floor: concrete slabs a piece each, under the track, each long enough to meet the next however the points
		/// along a short run are stretched to fit it (up to twice their spacing)
		private static GraphBuilder.NodeRef BoreFloor(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 2f);
			GraphBuilder.NodeRef slab = Move(b, Box(b, Vector3.one), new Vector3(0, -0.45f, 0), new Vector3(6.6f, 0.8f, 12.4f));
			return Slot(b, Along(b, spots, Paint(b, slab, Floor), "Floor slabs"), Plain);
		}

		/// What stands round you in the bore, long boxes at a time, none drawn. Under the hill there is no ground to catch
		/// anyone who gets through the lining. Each reaches past the next point but one, as the points of a short run are
		/// stretched to fit it
		private static GraphBuilder.NodeRef BoreSolid(GraphBuilder b, Vector3 at, float width, float height, string name)
		{
			const float spacing = 8f, length = 2 * spacing + 0.6f;
			GraphBuilder.NodeRef box = Walkable(b, Move(b, Box(b, Vector3.one), at, new Vector3(width, height, length)), name);
			return Along(b, Spots(b, Line(b), spacing, spacing), box, name + "s");
		}

		/// Emissive strips along both walls, and the real lamps: a fixture and a point light every Lamp Spacing
		private static GraphBuilder.NodeRef BoreLighting(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			float angle = 38f * Mathf.Deg2Rad;
			float x = BoreHalfWidth * Mathf.Cos(angle) - 0.02f, y = BoreSpring + BoreHalfWidth * Mathf.Sin(angle) - 0.02f;
			GraphBuilder.NodeRef strips = Slot(b, Paint(b, Sweep(b, line, Join(b, Rect(b, x - 0.07f, x + 0.07f, y - 0.05f, y + 0.05f), Rect(b, -x - 0.07f, -x + 0.07f, y - 0.05f, y + 0.05f))), LampWhite), LampSlot)
				.Label("Light strips");
			GraphBuilder.NodeRef spots = Spots(b, line, "Lamp Spacing", 10f);
			GraphBuilder.NodeRef fixture = BoxAt(b, new Vector3(0.5f, 0.12f, 1.1f), new Vector3(0, BoreSpring + BoreHalfWidth - 0.1f, 0), White).Label("Lamp fixture");
			GraphBuilder.NodeRef lights = b.Node("Geometry/Point Light").Setting("Mode", "At Points").Set("Position", new Vector3(0, BoreSpring + BoreHalfWidth - 0.7f, 0))
				.Set("Range", 28f).Set("Intensity", 1.1f).From(spots, "Points", "Geometry").Label("Lamps");
			return Join(b, strips, Slot(b, Along(b, spots, fixture, "Fixtures"), Plain), lights);
		}
	}
}
