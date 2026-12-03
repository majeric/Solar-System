using System.Collections.Generic;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// A stretch of river channel between two points on its bed (the ground's own metres): the bed is flat for half
	/// its width either side, and the banks rise from its edges at the recipe's slope for as high as the ground stands,
	/// so a rise the river crosses is opened into a small valley, not left as a wall
	public struct ChannelReach
	{
		public Vector3 a, b;
		public float halfA, halfB;

		/// Whether the ground is made up to the bed, and the banks to hold the water, where it lies lower than them (a
		/// river along a hillside, or its smoothed course crossing a dip): not in a lake or beside one
		public bool banked;

		/// A ball holding everything the reach can change, worked out as it is added: its middle and its radius squared
		public Vector3 middle;
		public float reach2;
	}

	/// A stretch of railway between two points on its track (the top of the ballast, the ground's own metres). In the
	/// open its bed is flat for half its width either side, and the ground is brought to it: where the ground stands
	/// over it, a cutting, its sides rising at the rock's slope for as high as the ground stands; where the ground
	/// lies under it, an embankment, its sides falling at the soil's until they meet it. In a bore it is a tunnel: a horseshoe through the ground, which closes over it.
	public struct RailReach
	{
		public Vector3 a, b;

		/// A cutting's bed's half width at each end (m); a bore has its own
		public float halfA, halfB;

		public bool bore;

		/// An end at a bore's mouth. A cutting's runs on square to the back of the portal's wall and stops, where
		/// anywhere else its end is round; a bore's makes up no cover as far as the wall's back, where the wall stands
		public bool headA, headB;

		/// A ball holding everything the reach can change, worked out as it is added: its middle and its radius squared
		public Vector3 middle;
		public float reach2;
	}

	/// Where a culvert's stone face stands (the layout's Bank Face): the crossing on the river's bed, square across the
	/// line and square across the stream there, how far from the line the bank stops (inside the headwall's
	/// thickness), how far from the stream the face reaches, and how far from the line the bank's sides can run. Past
	/// where the bank stops, over the face's reach, the ground is the river's own, with no bank made up over it; before
	/// it the bank is whole, with no way through it but the face's own barrel
	public struct FaceCut
	{
		public Vector3 centre, side, across;
		public float inner, reach, far;
	}

	/// The ground eased level for one building: held at the plot's level under the building and a little round it,
	/// then let go over the margin, so nothing looks levelled
	public struct BuildingPlot
	{
		/// The middle of the building's foot, at the plot's level
		public Vector3 centre;
		public Vector3 right, forward, up;

		/// Half the held ground's width and depth (m)
		public float halfX, halfZ;

		/// How far past the held ground the easing reaches (m)
		public float margin;
	}

	/// A stretch of a way (a lane, a street, a path, a farm's track) between two points on its middle line, each at
	/// the way's level there; or a junction's patch, its two points the same. The ground is held level across the way,
	/// its level running from one end to the other, and let go over a few metres either side (Majeric, 2026-11-23:
	/// "Terrain can be gently smoothed for roads and paths")
	public struct WayReach
	{
		public Vector3 a, b;

		/// Half the way's width at each end (m); a patch's reach
		public float halfA, halfB;

		/// The way's look, for the ground's shader (GroundShapes.WayLook): its kind in the low three bits, the leading
		/// kinds highest, and its province above them; nought, a lane's
		public int look;

		/// A seat alone: the ground is held level as under a way, and nothing is drawn on it (a join tile's plate lies there)
		public bool unseen;

		/// A ball holding everything the reach can change, worked out as it is added: its middle and its radius squared
		public Vector3 middle;
		public float reach2;
	}

	/// The one ground (docs/dual-contouring-plan.md, "One ground"): the natural height map shaped by a list of shapes,
	/// as a density, negative in the ground and positive in the air, about a metre a metre. The mesher's chunks, a
	/// building's level and the water all ask this, so they agree. Read-only once made, so any thread may ask.
	///
	/// Beside the density it says how the ground is to look: how far a point is inside a river's or a lake's bed (m,
	/// negative outside), which the mesher carries to the ground's vertices and the ground's shader draws as bed.
	public class GroundRecipe
	{
		/// A bank's run for each metre it rises
		public const float BankRun = 1.25f;

		/// A made-up bank stands this far over the water (m), is this wide on top, falls away outward at one in
		/// BankFall, and raises the ground by no more than BankMost
		public const float Freeboard = 0.4f, BankTop = 1.5f, BankFall = 2.5f, BankMost = 3;

		/// How far from its middle line a reach can change the ground, past its bed's half width (m)
		private const float ChannelReaches = 40;

		/// No shape raises the ground further than this over the natural ground (m)
		private const float ShapesOver = 12;

		/// The most a portal's own rule changes the ground beside its mouth (m), less by a metre for every metre out from
		/// the hole behind its wall, so that 30 m out the hill is its own again; and over how many metres of that its say
		/// gives way to what the cuttings and banks made
		private const float PortalMost = 30, PortalFade = 4;

		/// A cutting's side runs this far for each metre it rises: a railway's rock face (WorldGroundEdits.RailFace),
		/// which the portal's wall and wings are drawn to meet
		public const float CutRun = WorldGroundEdits.RailFace;

		/// A bore's half width and its crown over the ballast (m): the inside of its lining, 6.6 m wide and 5.2 high (the
		/// Rail Bore graph's horseshoe, and the portal's opening), upright to where the arch springs and round over it
		public const float BoreHalf = 3.3f, BoreCrown = 5.2f;

		/// The ground is cut this far clear of the lining's inside all round, and this far under the ballast (m): the
		/// lining's own thickness (0.2 m, and its floor's 0.85) and room for the ground's 2 m cells to wander in, so no
		/// ground comes through the lining. What is seen in a bore is the lining, never the cut
		public const float BoreClear = 0.8f, BoreUnder = 1;

		/// The ground over a bore stands at least this far over the ballast, for this far either side of the line, and
		/// falls away outward at one in CoverFall (m; the ground edits' own cover): a bore carried under a dip is covered
		public const float CoverOver = 8, CoverHalf = 6, CoverFall = 2;

		/// An embankment's side runs this far for each metre it falls: soil's (GroundEditSettings.SideSlope on Humble Abode)
		public const float FillRun = 2;

		/// The most an embankment raises the ground (m): what this world banks up (GroundShapes.BankUpTo) and a little over.
		/// Less by a metre for every FillRun out from the bed's edge, which is where a bank that high meets level ground. On
		/// a hillside that falls away faster than the bank's side the side never met the ground, and stood out from the
		/// hill as a shelf with nothing under it (Majeric, 2026-11-29: "Mountain shouldn't overhang this much")
		private const float FillMost = GroundShapes.BankUpTo + 3;

		/// And no bank at all over ground this far under the track (m), dying away over the last FillMost of it: such
		/// ground is a viaduct's to cross, and a bank's side on it ran past the reach's own ball and ended in a lip
		private const float FillDeep = 45;

		/// The most a cutting takes off the ground (m), less by a metre for every CutRun out from the floor's edge, as the
		/// bank's FillMost: on a hillside rising faster than the cutting's side, the side never came out and went on up
		/// the hill as a chute, ending in a notch where the reach's own ball ended
		private const float CutMost = 24;

		/// Where a river passes under an embankment: a bed up to CulvertMost either side of its middle (m) goes through
		/// in a barrel BarrelHigh over its bed, a culvert; a wider one keeps its channel open to the sky, for a bridge
		public const float CulvertMost = 3, BarrelHigh = 2.5f;

		/// The ballast is drawn up to this far over the track's level (m): well over the floor, so its edge is the bed's
		/// width and nothing else. At 0.3 m the floor sat on the edge itself, and the ballast came out in patches
		private const float BallastOver = 1.5f;

		/// How far from its line a cutting can change the ground, past its bed's half width (m): the sides' run up a
		/// cutting as deep as any is left open (WorldTunnels bores past 18 m, and a junction's is held open deeper)
		private const float CutReaches = 64;

		/// The ground is drawn as bed up to this far over the water (m)
		public const float BedOver = 0.4f;

		/// A bed's say is kept within this far of its edge, either way (m)
		public const float BedFar = 4;

		/// A way's ground is held level this far past its edges, and eased back to the ground round it over WaySides
		/// more (m). It is drawn by its outline alone, on whatever ground lies inside it, as the first world lays a way on the
		/// ground's own triangles (Majeric, 2026-11-27: "They took their direction from the underlying geometry so there was
		/// never any clipping"): WayThick over or under its level is only how far that reaches, so a way isn't drawn on a
		/// bore's floor far under it
		public const float WayPast = 0.5f, WaySides = 6, WayThick = 8;

		/// The tiles whose paving is drawn in the ground, and the ways' ends no such tile has met yet (where it ends, half
		/// its width, its look): a way and the tile it ends at are often two cells', read at different times, so whichever
		/// comes second finds the other here (GroundShapes.Paved)
		public readonly List<Layout.CellTile> PavedTiles = new List<Layout.CellTile>();

		public readonly List<(Vector3 end, float half, int look)> WayEnds = new List<(Vector3 end, float half, int look)>();

		/// The held ground past a building's walls (m)
		public const float Apron = 1.5f;

		public readonly WorldHeights Heights;

		/// The body whose ground this is, and what its claims keep off their ground (the rivers' dressing: loaded on first
		/// asking, ClaimRules.Load, best on the main thread)
		public string Body;
		public ClaimRules Rules;

		/// The space the recipe works in: the planet's ball or the ring's unrolled strip (GroundFrame)
		public readonly GroundFrame Frame;

		/// The level heights are measured from (m): the planet's radius, nought on the strip
		public readonly float BaseRadius;

		/// The lattice's box (m): shapes are listed by the boxes they reach
		public readonly float BoxSize;

		/// Held by whoever adds shapes while the world runs (a round's work) and by anyone asking the ground from another
		/// thread meanwhile (the woods' seating), so the lists are never read half changed. A round's own threads ask
		/// freely: nothing is added while they fill
		public readonly object Gate = new object();

		private readonly List<ChannelReach> channels = new List<ChannelReach>();
		private readonly List<BuildingPlot> plots = new List<BuildingPlot>();
		private readonly Dictionary<Vector3Int, List<int>> channelsByBox = new Dictionary<Vector3Int, List<int>>();
		private readonly Dictionary<Vector3Int, List<int>> plotsByBox = new Dictionary<Vector3Int, List<int>>();

		// Farmed cells' fields, which shape nothing: the ground's vertices carry each field's crop for its look
		private readonly List<(Layout.CellPlan plan, Layout.FarmPlan farm)> fields = new List<(Layout.CellPlan, Layout.FarmPlan)>();
		private readonly Dictionary<Vector3Int, List<int>> fieldsByBox = new Dictionary<Vector3Int, List<int>>();

		public int FieldCount => fields.Count;
		private readonly List<RailReach> rails = new List<RailReach>();
		private readonly Dictionary<Vector3Int, List<int>> railsByBox = new Dictionary<Vector3Int, List<int>>();
		private readonly List<WayReach> ways = new List<WayReach>();
		private readonly Dictionary<Vector3Int, List<int>> waysByBox = new Dictionary<Vector3Int, List<int>>();
		private readonly HashSet<(Vector3Int, int)> waysSeen = new HashSet<(Vector3Int, int)>();
		private readonly List<PadEdit> portals = new List<PadEdit>();
		private readonly List<FaceCut> faceCuts = new List<FaceCut>();
		private readonly Dictionary<Vector3Int, List<int>> faceCutsByBox = new Dictionary<Vector3Int, List<int>>();
		private readonly HashSet<Vector3Int> faceCutsSeen = new HashSet<Vector3Int>();

		public int FaceCutCount => faceCuts.Count;
		private readonly Dictionary<Vector3Int, List<int>> portalsByBox = new Dictionary<Vector3Int, List<int>>();

		/// The height grid's triangles under a lake, by their three corners in order, and the lake's surface there (m)
		private Dictionary<(int, int, int), float> lakeFacets;

		/// A near triangle's facet, kept by a thread while it works through a chunk: its plane and the three planes that
		/// bound it, a point inside where its distance along each plane's normal is at least that plane's offset (through
		/// the planet's middle on the sphere, offsets nought; upright through its edges on the strip)
		public struct Facet
		{
			public int triangle;
			public double nx, ny, nz, k;
			public Vector3 e0, e1, e2;
			public float o0, o1, o2;

			/// The surface of the lake over this facet (m), NaN with none
			public float lake;
		}

		/// What one thread keeps between samples: the facets it has met in this chunk, and the last
		public class Scratch
		{
			public readonly Dictionary<int, Facet> facets = new Dictionary<int, Facet>();
			public readonly List<Facet> met = new List<Facet>();
			public Facet last;
			public bool any;

			/// How far inside a bed the last point asked of Density is (m, negative outside)
			public float bed;

			/// How far inside a way's edge that point is (m, negative outside)
			public float way;

			/// The look of the leading way within BedFar of that point (WayReach.look); nought, none
			public int wayLook;

			/// Whether an embankment raised the ground at that point
			public bool banked;
			public List<int> channels, plots, rails, portals, ways, fields, faceCuts;

			/// The box's channels that reach the row of samples being worked through (Fill), or all the box's
			public List<int> rowChannels;
			public readonly List<int> row = new List<int>();
		}

		public GroundRecipe(WorldHeights heights, GroundFrame frame, float boxSize)
		{
			Heights = heights;
			Frame = frame;
			BaseRadius = frame.BaseRadius;
			BoxSize = boxSize;
		}

		/// The natural ground's height (m) under or over a point of the recipe's space
		public float HeightAt(Vector3 point)
		{
			return Heights.HeightAt(Frame.ToSurface(point));
		}

		public int ChannelCount => channels.Count;

		public int PlotCount => plots.Count;

		public int RailCount => rails.Count;

		public IReadOnlyList<WayReach> Ways => ways;

		/// A stretch of way, once: a way two cells' plans both hold is the same stretch from each (the same place and the
		/// same look; a tile's seat and the round of paving on it share a place and are two things). The boxes it reaches
		/// are added to changed
		public void Add(WayReach reach, HashSet<Vector3Int> changed)
		{
			reach.middle = (reach.a + reach.b) / 2;
			if (!waysSeen.Add((Vector3Int.RoundToInt(reach.middle * 2), reach.unseen ? -1 : reach.look)))
			{
				return;
			}
			float reaching = Mathf.Max(reach.halfA, reach.halfB) + WayPast + WaySides;
			float ball = Vector3.Distance(reach.a, reach.b) / 2 + reaching;
			reach.reach2 = ball * ball;
			Vector3 min = Vector3.Min(reach.a, reach.b) - Vector3.one * reaching, max = Vector3.Max(reach.a, reach.b) + Vector3.one * reaching;
			Index(waysByBox, ways.Count, min, max);
			ways.Add(reach);
			Vector3Int low = Box(min), high = Box(max);
			for (int z = low.z; z <= high.z; z++)
			{
				for (int y = low.y; y <= high.y; y++)
				{
					for (int x = low.x; x <= high.x; x++)
					{
						changed.Add(new Vector3Int(x, y, z));
					}
				}
			}
		}

		/// The railways' portals (the ground edits' own, two lines side by side sharing one): the hill is shaped to each
		public IReadOnlyList<PadEdit> Portals => portals;

		/// The railways as this ground has them (GroundShapes.Railways), and who shares a deck with whom, for what carries
		/// the lines over it (GroundShapes.Viaducts)
		public List<RailCourse> Courses;
		public SharedDecks Shared;

		/// A portal: the hill behind its wall is the layout's own shape for it (WorldTunnels.Ground)
		public void Add(PadEdit portal)
		{
			Vector3 at = Frame.At(Frame.FromSurface(portal.centre), BaseRadius + portal.height);
			// (as far as its ground reaches, and as high as the hill is cut back over it)
			float reaching = portal.radius + 45;
			Index(portalsByBox, portals.Count, at - Vector3.one * reaching, at + Vector3.one * reaching);
			portals.Add(portal);
		}

		public void Add(RailReach reach)
		{
			float reaching = reach.bore ? CoverHalf + CoverOver * CoverFall + 4 : Mathf.Max(reach.halfA, reach.halfB) + CutReaches;
			reach.middle = (reach.a + reach.b) / 2;
			float ball = Vector3.Distance(reach.a, reach.b) / 2 + reaching;
			reach.reach2 = ball * ball;
			Index(railsByBox, rails.Count, Vector3.Min(reach.a, reach.b) - Vector3.one * reaching, Vector3.Max(reach.a, reach.b) + Vector3.one * reaching);
			rails.Add(reach);
		}

		public void Add(ChannelReach reach)
		{
			// As far as its banks can matter: the bed's half width and the banks' run up a deep cut
			float reaching = Mathf.Max(reach.halfA, reach.halfB) + ChannelReaches;
			reach.middle = (reach.a + reach.b) / 2;
			float ball = Vector3.Distance(reach.a, reach.b) / 2 + reaching;
			reach.reach2 = ball * ball;
			Index(channelsByBox, channels.Count, Vector3.Min(reach.a, reach.b) - Vector3.one * reaching, Vector3.Max(reach.a, reach.b) + Vector3.one * reaching);
			channels.Add(reach);
		}

		/// The lakes whose beds the ground is drawn as: every triangle of the height grid a lake's water lies over
		public void Beds(WorldLakes lakes)
		{
			lakeFacets = new Dictionary<(int, int, int), float>();
			foreach (Lake lake in lakes.Lakes)
			{
				if (lake.pointCorners == null || lake.triangles == null)
				{
					continue;
				}
				for (int t = 0; t + 2 < lake.triangles.Length; t += 3)
				{
					lakeFacets[Sorted(lake.pointCorners[lake.triangles[t]], lake.pointCorners[lake.triangles[t + 1]], lake.pointCorners[lake.triangles[t + 2]])] = lake.surface;
				}
			}
		}

		private static (int, int, int) Sorted(int a, int b, int c)
		{
			int low = Mathf.Min(a, Mathf.Min(b, c)), high = Mathf.Max(a, Mathf.Max(b, c));
			return (low, a + b + c - low - high, high);
		}

		public void Add(BuildingPlot plot)
		{
			float reaching = new Vector2(plot.halfX, plot.halfZ).magnitude + plot.margin + 4;
			Index(plotsByBox, plots.Count, plot.centre - Vector3.one * reaching, plot.centre + Vector3.one * reaching);
			plots.Add(plot);
		}

		/// A culvert's face, once; the boxes it reaches are added to changed
		public void Add(FaceCut cut, HashSet<Vector3Int> changed)
		{
			if (!faceCutsSeen.Add(Vector3Int.RoundToInt(cut.centre)))
			{
				return;
			}
			float reaching = Mathf.Sqrt((cut.reach + FaceEase) * (cut.reach + FaceEase) + cut.far * cut.far) + 4;
			Vector3 min = cut.centre - Vector3.one * reaching, max = cut.centre + Vector3.one * reaching;
			Index(faceCutsByBox, faceCuts.Count, min, max);
			faceCuts.Add(cut);
			Vector3Int low = Box(min), high = Box(max);
			for (int z = low.z; z <= high.z; z++)
			{
				for (int y = low.y; y <= high.y; y++)
				{
					for (int x = low.x; x <= high.x; x++)
					{
						changed.Add(new Vector3Int(x, y, z));
					}
				}
			}
		}

		/// A farmed cell's fields, for the ground's look (Field): every lattice box its parcels can reach, into changed
		public void AddFields(Layout.CellPlan plan, Layout.FarmPlan farm, HashSet<Vector3Int> changed)
		{
			float reach = 0;
			foreach (Layout.FieldParcel parcel in farm.parcels)
			{
				foreach (Vector2 corner in parcel.corners)
				{
					reach = Mathf.Max(reach, corner.magnitude);
				}
			}
			Vector3 foot = plan.ToWorld(Vector2.zero);
			Vector3 centre = Frame.At(Frame.FromSurface(foot), BaseRadius + Heights.HeightAt(foot));
			reach += 8;
			Index(fieldsByBox, fields.Count, centre - Vector3.one * reach, centre + Vector3.one * reach);
			fields.Add((plan, farm));
			Vector3Int low = Box(centre - Vector3.one * reach), high = Box(centre + Vector3.one * reach);
			for (int z = low.z; z <= high.z; z++)
			{
				for (int y = low.y; y <= high.y; y++)
				{
					for (int x = low.x; x <= high.x; x++)
					{
						changed.Add(new Vector3Int(x, y, z));
					}
				}
			}
		}

		/// How near the ground's surface a lattice point must be to be told its field (m): the corners of the cells the
		/// surface passes through, and no more, since the field is asked of every one
		private const float FieldBand = 7;

		/// A way's look is carried in the field's number in steps of this (DualContouring.compute takes it off again)
		private const float WayStep = 1024;

		/// The field at a point of a box whose farms are in the scratch, as FarmPlan.TintAt gives it: packed (nought for
		/// none; else one more than the crop times 32 plus how far in from the field's edge, moved up by 16, so the mesher
		/// can take it apart corner by corner), and the place across the field's rows. Of two farms' fields the one the
		/// point is further inside
		private void Field(Vector3 point, Scratch scratch, out float packed, out float rows)
		{
			packed = 0;
			rows = 0;
			float best = float.NegativeInfinity;
			foreach (int f in scratch.fields)
			{
				Vector4 tint = fields[f].farm.TintAt(fields[f].plan.ToLocal(Frame.ToSurface(point)));
				if (tint.z > 0 && tint.y > best)
				{
					best = tint.y;
					packed = 1 + Mathf.Round(tint.x) * 32 + tint.y + 16;
					rows = tint.w;
				}
			}
		}

		private void Index(Dictionary<Vector3Int, List<int>> byBox, int index, Vector3 min, Vector3 max)
		{
			Vector3Int low = Box(min), high = Box(max);
			for (int z = low.z; z <= high.z; z++)
			{
				for (int y = low.y; y <= high.y; y++)
				{
					for (int x = low.x; x <= high.x; x++)
					{
						Vector3Int box = new Vector3Int(x, y, z);
						if (!byBox.TryGetValue(box, out List<int> list))
						{
							byBox[box] = list = new List<int>();
						}
						list.Add(index);
					}
				}
			}
		}

		/// What else may have a say in the ground at a point (for the dry run): how many plots, railway reaches and channel
		/// reaches are listed for its box, and the level of the plot whose middle is nearest (NaN: none)
		public void Saying(Vector3 point, out int plotCount, out float plotLevel, out int railCount, out int channelCount)
		{
			Vector3Int box = Box(point);
			plotsByBox.TryGetValue(box, out List<int> near);
			railsByBox.TryGetValue(box, out List<int> railing);
			channelsByBox.TryGetValue(box, out List<int> carving);
			plotCount = near?.Count ?? 0;
			railCount = railing?.Count ?? 0;
			channelCount = carving?.Count ?? 0;
			plotLevel = float.NaN;
			float nearest = float.PositiveInfinity;
			if (near != null)
			{
				foreach (int index in near)
				{
					float away = (plots[index].centre - point).sqrMagnitude;
					if (away < nearest)
					{
						nearest = away;
						plotLevel = Frame.Level(plots[index].centre) - BaseRadius;
					}
				}
			}
		}

		/// The lattice box a point is in
		public Vector3Int Box(Vector3 point)
		{
			return new Vector3Int(Mathf.FloorToInt(point.x / BoxSize), Mathf.FloorToInt(point.y / BoxSize), Mathf.FloorToInt(point.z / BoxSize));
		}

		/// Readies a thread's scratch for one box: the shapes that reach it
		public void Begin(Scratch scratch, Vector3Int box)
		{
			scratch.facets.Clear();
			scratch.met.Clear();
			scratch.any = false;
			channelsByBox.TryGetValue(box, out scratch.channels);
			scratch.rowChannels = scratch.channels;
			plotsByBox.TryGetValue(box, out scratch.plots);
			railsByBox.TryGetValue(box, out scratch.rails);
			portalsByBox.TryGetValue(box, out scratch.portals);
			waysByBox.TryGetValue(box, out scratch.ways);
			fieldsByBox.TryGetValue(box, out scratch.fields);
			faceCutsByBox.TryGetValue(box, out scratch.faceCuts);
		}

		/// The shaped ground's density at any one point (Density, for a thread that isn't working through a box)
		public float At(Vector3 point, Scratch scratch)
		{
			Begin(scratch, Box(point));
			return Density(point, scratch);
		}

		/// The natural ground's density at a point: how far the point stands above the facet of the height map its up
		/// line passes through (m), below it negative. The facet is the near mesh's own, so untouched ground is the
		/// planet's ground exactly.
		public float Natural(Vector3 point, Scratch scratch)
		{
			if (!scratch.any || !Inside(scratch.last, point))
			{
				// One of the facets met in this box already, most likely: a box holds a few dozen
				bool found = false;
				for (int i = scratch.met.Count - 1; i >= 0 && !found; i--)
				{
					if (Inside(scratch.met[i], point))
					{
						scratch.last = scratch.met[i];
						found = true;
					}
				}
				if (!found)
				{
					int triangle = Heights.Grid.Locate(Frame.ToSurface(point), out Vector3 _);
					if (!scratch.facets.TryGetValue(triangle, out scratch.last))
					{
						scratch.last = Make(triangle);
						scratch.facets[triangle] = scratch.last;
						scratch.met.Add(scratch.last);
					}
				}
				scratch.any = true;
			}
			Facet f = scratch.last;
			double px = point.x, py = point.y, pz = point.z;
			if (Frame.Flat)
			{
				// (the strip's up line is upright: the facet's plane solved for its height there)
				return (float)(py - (f.k - f.nx * px - f.nz * pz) / f.ny);
			}
			double length = System.Math.Sqrt(px * px + py * py + pz * pz);
			double along = f.nx * px + f.ny * py + f.nz * pz;
			// Where the up line meets the facet's plane, from the middle: k over the plane's normal along the line
			double ground = f.k * length / along;
			return (float)(length - ground);
		}

		private static bool Inside(Facet facet, Vector3 point)
		{
			return Vector3.Dot(facet.e0, point) >= facet.o0 && Vector3.Dot(facet.e1, point) >= facet.o1 && Vector3.Dot(facet.e2, point) >= facet.o2;
		}

		private Facet Make(int triangle)
		{
			Heights.Grid.Corners(triangle, out int a, out int b, out int c);
			Vector3 pa = Frame.FromSurface(Heights.Position(a)), pb = Frame.FromSurface(Heights.Position(b)), pc = Frame.FromSurface(Heights.Position(c));
			double ux = (double)pb.x - pa.x, uy = (double)pb.y - pa.y, uz = (double)pb.z - pa.z;
			double vx = (double)pc.x - pa.x, vy = (double)pc.y - pa.y, vz = (double)pc.z - pa.z;
			double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
			double size = System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
			nx /= size;
			ny /= size;
			nz /= size;
			Facet facet = new Facet
			{
				triangle = triangle,
				nx = nx,
				ny = ny,
				nz = nz,
				k = nx * pa.x + ny * pa.y + nz * pa.z,
				e0 = Vector3.Cross(pa, pb).normalized,
				e1 = Vector3.Cross(pb, pc).normalized,
				e2 = Vector3.Cross(pc, pa).normalized,
				lake = lakeFacets != null && lakeFacets.TryGetValue(Sorted(a, b, c), out float surface) ? surface : float.NaN,
			};
			if (Frame.Flat)
			{
				// On the strip the bounding planes stand upright through the edges, each through its first corner
				facet.e0 = Vector3.Cross(Vector3.up, pb - pa).normalized;
				facet.e1 = Vector3.Cross(Vector3.up, pc - pb).normalized;
				facet.e2 = Vector3.Cross(Vector3.up, pa - pc).normalized;
				facet.o0 = Vector3.Dot(facet.e0, pa);
				facet.o1 = Vector3.Dot(facet.e1, pb);
				facet.o2 = Vector3.Dot(facet.e2, pc);
				Vector3 centroid = (pa + pb + pc) / 3;
				if (Vector3.Dot(facet.e0, centroid) < facet.o0)
				{
					facet.e0 = -facet.e0;
					facet.e1 = -facet.e1;
					facet.e2 = -facet.e2;
					facet.o0 = -facet.o0;
					facet.o1 = -facet.o1;
					facet.o2 = -facet.o2;
				}
				return facet;
			}
			// The corners go round one way or the other: the bounding planes face the triangle's middle
			Vector3 middle = pa + pb + pc;
			if (Vector3.Dot(facet.e0, middle) < 0)
			{
				facet.e0 = -facet.e0;
				facet.e1 = -facet.e1;
				facet.e2 = -facet.e2;
			}
			return facet;
		}

		/// How far under the ring's floor its ground goes: a little below the deepest lake's bed (8 m under the water)
		public const float RingFloorDepth = 12;

		/// The shaped ground's density at a point, for a thread working through the box its scratch was begun for. How
		/// far the point is inside a bed is left in scratch.bed. On the ring the ground is a slab that ends a voxel short
		/// of each end wall and RingFloorDepth under the floor, so its edges stand inside the walls and no box past them holds any
		public float Density(Vector3 point, Scratch scratch)
		{
			float density = Shaped(point, scratch);
			if (Frame is StripFrame strip)
			{
				float edge = Mathf.Abs(point.z) - (strip.Space.HalfWidth + DualContourWorld.Voxel);
				float floor = -RingFloorDepth - point.y;
				density = Mathf.Max(density, Mathf.Max(edge, floor));
			}
			return density;
		}

		/// The shaped ground's density at a point before the ring's slab is cut from it
		private float Shaped(Vector3 point, Scratch scratch)
		{
			float natural = Natural(point, scratch);
			float density = natural;
			scratch.bed = -BedFar;
			scratch.way = -BedFar;
			scratch.wayLook = 0;
			// Well over the ground or deep under it no shape changes which side a point is on: a bank raises the ground
			// by BankMost at most, a plot holds near the ground it stands on, and no cut is deeper than its reach
			if (density > ShapesOver || density < -ChannelReaches)
			{
				// (but a railway's bore runs as deep as its hill is high)
				return Railways(point, natural, density, scratch);
			}
			if (!float.IsNaN(scratch.last.lake))
			{
				// A lake's bed: the ground under its water and a little over it, which is a height and nothing else
				scratch.bed = Mathf.Clamp(scratch.last.lake + BedOver - (Frame.Level(point) - BaseRadius), -BedFar, BedFar);
			}
			// (the ways first: a building's plot, a river's channel and a railway's earthworks each overrule a way)
			if (scratch.ways != null)
			{
				density = Seated(point, density, scratch.ways, scratch);
			}
			if (scratch.plots != null)
			{
				density = Eased(point, density, scratch.plots);
			}
			if (scratch.rowChannels != null && scratch.rowChannels.Count > 0)
			{
				density = Carved(point, density, scratch.rowChannels, scratch);
			}
			return Railways(point, natural, density, scratch);
		}

		/// The railways' part of the ground, in the order that lets each meet the next: the cuttings cut, then the hill
		/// behind each portal's wall put to the layout's own shape for it, whatever the cuttings' ends made of it, then
		/// the bores bored through
		private float Railways(Vector3 point, float natural, float density, Scratch scratch)
		{
			scratch.banked = false;
			float before = density;
			if (scratch.rails != null)
			{
				density = Railed(point, density, scratch.rails, scratch, false);
			}
			float banked = density;
			// (a river an embankment has filled goes through it again, in its culvert or its open channel)
			if (scratch.banked && scratch.rowChannels != null && scratch.rowChannels.Count > 0)
			{
				density = Culverted(point, density, scratch.rowChannels);
			}
			// (but where a culvert's stone face stands the bank stops square behind its headwalls, and is whole between them)
			if (scratch.banked && scratch.faceCuts != null)
			{
				density = Faced(point, density, before, banked, scratch.faceCuts);
			}
			if (scratch.portals != null)
			{
				float radius = Frame.Level(point);
				float height = radius - BaseRadius;
				// (a portal's own rule is the layout's, in the surface's space)
				Vector3 onBase = Frame.ToSurface(Frame.Base(point, radius));
				foreach (int index in scratch.portals)
				{
					// (NaN comes back where the portal's ground doesn't reach)
					float shaped = WorldTunnels.Ground(onBase, height - natural, float.NaN, portals[index]);
					if (float.IsNaN(shaped))
					{
						continue;
					}
					// (but only by the mouth: the rule's sides rise and fall a metre a metre for as far as the portal's sides
					// reach, 100 m, and on a hillside steeper than that across the line it cut a trench up the whole hill and
					// raised a ridge down it. Majeric, 2026-11-29: "a cut in the entire mountain? That's a bit extreme")
					Vector3 from = onBase - portals[index].centre;
					float aside = Mathf.Abs(Vector3.Dot(from, Vector3.Cross(portals[index].centre.normalized, portals[index].forward)));
					float most = PortalMost - Mathf.Max(0, aside - WorldTunnels.HoleHalfOf(portals[index]));
					if (most <= 0)
					{
						continue;
					}
					float ground = height - natural;
					shaped = Mathf.Clamp(shaped, ground - most, ground + most);
					density = Mathf.Lerp(density, height - shaped, Mathf.Clamp01(most / PortalFade));
				}
			}
			if (scratch.rails != null)
			{
				density = Railed(point, density, scratch.rails, scratch, true);
			}
			return density;
		}

		/// The ground under the ways that reach a point: level across each, at the height its middle line has there, and
		/// eased back to the ground round it past its edges. Where stretches overlap (one way's next stretch, or ways at
		/// a junction) each has its say by how fully it holds the point, so the order they come in has no part. How far
		/// the point is inside a way is left in scratch.way
		private float Seated(Vector3 point, float density, List<int> reaching, Scratch scratch)
		{
			float radius = Frame.Level(point);
			float free = 1, weights = 0, levels = 0, way = scratch.way;
			int look = 0;
			float lookInside = float.NegativeInfinity;
			foreach (int index in reaching)
			{
				WayReach reach = ways[index];
				if ((point - reach.middle).sqrMagnitude > reach.reach2)
				{
					continue;
				}
				Vector3 along = reach.b - reach.a;
				float length2 = along.sqrMagnitude;
				float t = length2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - reach.a, along) / length2) : 0;
				Vector3 on = Vector3.LerpUnclamped(reach.a, reach.b, t);
				float level = Frame.Level(on);
				Vector3 from = point - on;
				Vector3 up = Frame.Up(on);
				float aside = (from - up * Vector3.Dot(from, up)).magnitude;
				float half = Mathf.LerpUnclamped(reach.halfA, reach.halfB, t);
				float above = radius - level;
				// (steep in height, so that between lattice points over and under the ground it reads as well inside: a
				// street's kerb is drawn by how far in from the edge this says)
				float inside = reach.unseen ? float.NegativeInfinity : Mathf.Abs(above) < WayThick ? half - aside : float.NegativeInfinity;
				way = Mathf.Max(way, inside);
				// (where ways meet, the leading kind's look, as a junction's patch takes it: PathStyle.Rank; but only where
				// the point lies in that way itself, so a street's kerb isn't drawn over the lane that runs up to it. Outside
				// every way, the nearest's)
				bool within = inside > 0, led = lookInside > 0;
				// (and of one kind, a junction's paving over the way's own strip, so a street's kerb stops at the junction)
				int rank = (reach.look & 7) * 2 + (reach.look >= GroundShapes.NoKerb ? 1 : 0), leading = (look & 7) * 2 + (look >= GroundShapes.NoKerb ? 1 : 0);
				if (inside > -BedFar && (within && !led || within == led && (rank > leading && within || (rank == leading || !within) && inside > lookInside)))
				{
					look = reach.look;
					lookInside = inside;
				}
				float over = aside - half - WayPast;
				if (over >= WaySides)
				{
					continue;
				}
				float hold = over <= 0 ? 1 : 1 - Mathf.SmoothStep(0, 1, over / WaySides);
				free *= 1 - hold;
				float say = hold / (1.001f - hold);
				weights += say;
				levels += say * above;
			}
			scratch.way = Mathf.Clamp(way, -BedFar, BedFar);
			scratch.wayLook = look;
			return weights > 0 ? Mathf.Lerp(density, levels / weights, 1 - free) : density;
		}

		/// What the ground's vertices carry for its look, from what Density left in the scratch: how far inside a bed a
		/// point is (m, negative outside, down to -BedFar), or, clear of any bed, a way under that: 2 BedFar under
		/// nought at a way's edge, and further under the further inside. A way's say fades out over the last BedFar to a
		/// bed's edge, so the number has no jump for the mesher to carry across a cell as a stripe
		public static float Look(Scratch scratch)
		{
			if (scratch.bed >= 0 || scratch.way <= -BedFar)
			{
				return scratch.bed;
			}
			return scratch.bed - (scratch.way + BedFar) * Mathf.Clamp01(-scratch.bed / BedFar);
		}

		/// The ground eased toward the plots that reach a point. On a plot's held ground the plot has the whole say, and
		/// where two plots' held ground overlaps (joined buildings) each keeps the side it is deeper in, with a step
		/// between their levels. Off it, a plot's say grows without limit toward its edge, so the ground comes up to the
		/// held level with no jump, and the order the plots come in has no part.
		private float Eased(Vector3 point, float density, List<int> reaching)
		{
			float free = 1, weights = 0, levels = 0;
			float deepest = 0, held = 0;
			bool inside = false;
			foreach (int index in reaching)
			{
				BuildingPlot plot = plots[index];
				Vector3 from = point - plot.centre;
				float overX = Mathf.Abs(Vector3.Dot(from, plot.right)) - plot.halfX;
				float overZ = Mathf.Abs(Vector3.Dot(from, plot.forward)) - plot.halfZ;
				if (overX <= 0 && overZ <= 0)
				{
					float depth = Mathf.Min(-overX, -overZ);
					if (!inside || depth > deepest)
					{
						inside = true;
						deepest = depth;
						held = Vector3.Dot(from, plot.up);
					}
					continue;
				}
				float dx = Mathf.Max(overX, 0), dz = Mathf.Max(overZ, 0);
				float away = Mathf.Sqrt(dx * dx + dz * dz);
				if (away >= plot.margin)
				{
					continue;
				}
				float weight = 1 - Mathf.SmoothStep(0, 1, away / plot.margin);
				free *= 1 - weight;
				float say = weight / (away * away + 0.01f);
				weights += say;
				levels += say * Vector3.Dot(from, plot.up);
			}
			if (inside)
			{
				return held;
			}
			return weights > 0 ? Mathf.Lerp(density, levels / weights, 1 - free) : density;
		}

		/// The ground with the channels that reach a point cut out of it: first the banks made up where the ground
		/// beside a river lies lower than its water, then every channel cut through, so where two meet the cut wins
		private float Carved(Vector3 point, float density, List<int> reaching, Scratch scratch)
		{
			float radius = Frame.Level(point);
			Vector3 up = Frame.Up(point);
			float slant = 1 / Mathf.Sqrt(1 + BankRun * BankRun);
			float crest = LayoutRivers.WaterDepth + Freeboard;
			float cut = float.NegativeInfinity, bank = float.PositiveInfinity;
			// A river's bed: its channel's floor and its banks up to a little over the water, and no wider than that
			float bedTop = LayoutRivers.WaterDepth + BedOver, bed = scratch.bed;
			foreach (int index in reaching)
			{
				ChannelReach reach = channels[index];
				if ((point - reach.middle).sqrMagnitude > reach.reach2)
				{
					continue;
				}
				Vector3 along = reach.b - reach.a;
				float t = Mathf.Clamp01(Vector3.Dot(point - reach.a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
				Vector3 nearest = reach.a + along * t;
				float above = radius - Frame.Level(nearest);
				Vector3 from = point - nearest;
				float aside = (from - up * Vector3.Dot(from, up)).magnitude;
				float half = Mathf.Lerp(reach.halfA, reach.halfB, t);
				bed = Mathf.Max(bed, Mathf.Min(bedTop - above, half + bedTop * BankRun + 0.5f - aside));
				if (reach.banked)
				{
					// The bank's top: level from the cut's edge at the crest's height, then falling away outward
					float top = crest - Mathf.Max(0, aside - (half + crest * BankRun + BankTop)) / BankFall;
					bank = Mathf.Min(bank, above - top);
				}
				if (above > 0)
				{
					// Inside the cut this is how far to its nearest face, the bed or a bank; outside, negative
					cut = Mathf.Max(cut, Mathf.Min(above, (half + above * BankRun - aside) * slant));
				}
			}
			// (the bank raises the ground by no more than BankMost: lower ground than that the river can't be held over)
			scratch.bed = Mathf.Clamp(bed, -BedFar, BedFar);
			density = Mathf.Min(density, Mathf.Max(bank, density - BankMost));
			return Mathf.Max(density, cut);
		}

		/// The ground at a culvert's stone face: past where the bank stops, over the face's reach from the stream, as it
		/// was before the bank was made up (the river's channel and its banks, and any cutting's cut); before it, the
		/// bank whole, with no barrel of the ground's own, since the face brings its own. The step between the two stands
		/// inside the headwall's thickness, where the wall is what is seen
		private float Faced(Vector3 point, float density, float before, float banked, List<int> reaching)
		{
			foreach (int index in reaching)
			{
				FaceCut cut = faceCuts[index];
				Vector3 from = point - cut.centre;
				float fromStream = Mathf.Abs(Vector3.Dot(from, cut.across)), fromLine = Mathf.Abs(Vector3.Dot(from, cut.side));
				if (fromStream > cut.reach + FaceEase || fromLine > cut.far)
				{
					continue;
				}
				float open = fromLine > cut.inner ? Mathf.Max(density, before) : banked;
				// (past the face's ends the bank comes back over FaceEase, a slope the wing walls stand in, not a cliff)
				return fromStream <= cut.reach ? open : Mathf.Lerp(open, density, Mathf.SmoothStep(0, 1, (fromStream - cut.reach) / FaceEase));
			}
			return density;
		}

		/// How far past a culvert face's ends the bank comes back to its own shape (m)
		public const float FaceEase = 5;

		/// The river nearest a point, of those that reach its box: the nearest point of its middle line, and how far from
		/// that line its water's edge lies (the channel's half width and the bank's run up to the water). False with none
		public bool WaterEdge(Vector3 point, Scratch scratch, out Vector3 middle, out float edge)
		{
			Begin(scratch, Box(point));
			middle = Vector3.zero;
			edge = 0;
			if (scratch.channels == null)
			{
				return false;
			}
			Vector3 up = Frame.Up(point);
			float best = float.PositiveInfinity;
			foreach (int index in scratch.channels)
			{
				ChannelReach reach = channels[index];
				Vector3 along = reach.b - reach.a;
				float t = Mathf.Clamp01(Vector3.Dot(point - reach.a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
				Vector3 nearest = reach.a + along * t;
				Vector3 from = point - nearest;
				float aside = (from - up * Vector3.Dot(from, up)).magnitude;
				float water = Mathf.Lerp(reach.halfA, reach.halfB, t) + LayoutRivers.WaterDepth * BankRun;
				if (aside - water < best)
				{
					best = aside - water;
					middle = nearest;
					edge = water;
				}
			}
			return best < float.PositiveInfinity;
		}

		/// A river's way through an embankment that has been made over it: a narrow one's barrel, a wide one's channel
		private float Culverted(Vector3 point, float density, List<int> reaching)
		{
			float radius = Frame.Level(point);
			Vector3 up = Frame.Up(point);
			float slant = 1 / Mathf.Sqrt(1 + BankRun * BankRun);
			float cut = float.NegativeInfinity;
			foreach (int index in reaching)
			{
				ChannelReach reach = channels[index];
				if ((point - reach.middle).sqrMagnitude > reach.reach2)
				{
					continue;
				}
				Vector3 along = reach.b - reach.a;
				float t = Mathf.Clamp01(Vector3.Dot(point - reach.a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f));
				Vector3 nearest = reach.a + along * t;
				float above = radius - Frame.Level(nearest);
				if (above <= 0)
				{
					continue;
				}
				Vector3 from = point - nearest;
				float aside = (from - up * Vector3.Dot(from, up)).magnitude;
				float half = Mathf.Lerp(reach.halfA, reach.halfB, t);
				cut = Mathf.Max(cut, half > CulvertMost
					? Mathf.Min(above, (half + above * BankRun - aside) * slant)
					: Mathf.Min(above, Mathf.Min(half - aside, BarrelHigh - above)));
			}
			return Mathf.Max(density, cut);
		}

		/// The ground with the railways that reach a point brought to them: in the open, an embankment made up under
		/// the bed and a cutting cut over it; or the bores, whose cover is made up first where the ground over one lies
		/// too low to close over the lining
		private float Railed(Vector3 point, float density, List<int> reaching, Scratch scratch, bool bores)
		{
			float radius = Frame.Level(point);
			Vector3 up = Frame.Up(point);
			float slant = 1 / Mathf.Sqrt(1 + CutRun * CutRun);
			float spring = BoreCrown - BoreHalf;
			float fillSlant = FillRun / Mathf.Sqrt(1 + FillRun * FillRun);
			float cut = float.NegativeInfinity, cover = float.PositiveInfinity, fill = float.PositiveInfinity, bed = scratch.bed;
			foreach (int index in reaching)
			{
				RailReach reach = rails[index];
				if (reach.bore != bores || (point - reach.middle).sqrMagnitude > reach.reach2)
				{
					continue;
				}
				Vector3 along = reach.b - reach.a;
				float raw = Vector3.Dot(point - reach.a, along) / Mathf.Max(along.sqrMagnitude, 1e-6f);
				float t = Mathf.Clamp01(raw);
				Vector3 nearest = reach.a + along * t;
				float above = radius - Frame.Level(nearest);
				Vector3 from = point - nearest;
				Vector3 level = from - up * Vector3.Dot(from, up);
				float aside = level.magnitude;
				if (reach.bore)
				{
					// (the cover along the bore's own length only: past its end is the cutting, in the open; and not in a
					// portal's wall, whose ground behind is the portal's own to shape. Begun at the face, it came through it)
					float length = along.magnitude, clear = WorldTunnels.WallDepth + 1;
					bool inWall = (reach.headA && raw * length < clear) || (reach.headB && (1 - raw) * length < clear);
					if (raw >= 0 && raw <= 1 && !inWall)
					{
						cover = Mathf.Min(cover, above - (CoverOver - Mathf.Max(0, aside - CoverHalf) / CoverFall));
					}
					// Inside the cut this is how far to its nearest face: the floor, a wall, or the arch over the spring
					float over = Mathf.Max(above - spring, 0);
					cut = Mathf.Max(cut, Mathf.Min(above + BoreUnder, BoreHalf + BoreClear - Mathf.Sqrt(aside * aside + over * over)));
					bed = Mathf.Max(bed, Mathf.Min(BallastOver - above, BoreHalf - aside));
					continue;
				}
				float half = Mathf.Lerp(reach.halfA, reach.halfB, t);
				if ((raw > 1 && reach.headB) || (raw < 0 && reach.headA))
				{
					// Past a cutting's end at a mouth: square on to the back of the portal's wall, between the cutting's own sides
					float past = Mathf.Abs(Vector3.Dot(level, along.normalized));
					float beside = Mathf.Sqrt(Mathf.Max(aside * aside - past * past, 0));
					if (above > 0)
					{
						float deepest = density + Mathf.Max(0, CutMost - Mathf.Max(0, beside - half) / CutRun);
						cut = Mathf.Max(cut, Mathf.Min(deepest, Mathf.Min(above, Mathf.Min((half + above * CutRun - beside) * slant, WorldTunnels.WallDepth - past))));
					}
					continue;
				}
				// (under the floor too: there it is how far under, about a metre a metre. Left as the hill's own depth, tens of
				// metres, the mesher put the floor well up between its lattice points, over the track: Majeric, 2026-11-24,
				// "The train track is clipping the path")
				float deep = density + Mathf.Max(0, CutMost - Mathf.Max(0, aside - half) / CutRun);
				cut = Mathf.Max(cut, Mathf.Min(deep, Mathf.Min(above, (half + above * CutRun - aside) * slant)));
				// The embankment: level under the bed, falling away either side of it
				float banked = aside <= half ? above : (above + (aside - half) / FillRun) * fillSlant;
				float most = Mathf.Max(0, Mathf.Min(FillMost - Mathf.Max(0, aside - half) / FillRun, FillDeep - (density - above)));
				fill = Mathf.Min(fill, Mathf.Max(banked, density - most));
				bed = Mathf.Max(bed, Mathf.Min(BallastOver - above, half - aside));
			}
			scratch.bed = Mathf.Clamp(bed, -BedFar, BedFar);
			scratch.banked |= fill < density;
			return Mathf.Max(Mathf.Min(Mathf.Min(density, cover), fill), cut);
		}

		/// A chunk's densities: points -2 to cells + 1 each way from the box's low corner, x fastest, two numbers a
		/// point, its density and how far it is inside a bed (GroundMesher.DensityLength). Returns whether the surface passes through, and through which of the box's
		/// six faces (bits: -x, +x, -y, +y, -z, +z), so the neighbours that hold more of it can be found.
		public bool Fill(Vector3Int box, int cells, float voxel, float[] into, Scratch scratch, out int faces)
		{
			Begin(scratch, box);
			int side = cells + 4;
			Vector3 origin = new Vector3(box.x, box.y, box.z) * BoxSize;
			bool solid = false, air = false;
			faces = 0;
			int next = 0;
			for (int z = 0; z < side; z++)
			{
				for (int y = 0; y < side; y++)
				{
					Row(scratch, origin + new Vector3(-2, y - 2, z - 2) * voxel, (side - 1) * voxel);
					for (int x = 0; x < side; x++)
					{
						Vector3 point = origin + new Vector3(x - 2, y - 2, z - 2) * voxel;
						float density = Density(point, scratch);
						into[next++] = density;
						into[next++] = Look(scratch);
						float field = 0, rows = 0;
						if (scratch.fields != null && density > -FieldBand && density < FieldBand)
						{
							Field(point, scratch, out field, out rows);
						}
						// (a way's look rides above the field's number, in steps of WayStep, for the mesher to take off)
						if (scratch.wayLook > 0 && density > -FieldBand && density < FieldBand)
						{
							field += scratch.wayLook * WayStep;
						}
						into[next++] = field;
						into[next++] = rows;
						if (density < 0)
						{
							solid = true;
						}
						else
						{
							air = true;
						}
					}
				}
			}
			if (!solid || !air)
			{
				return false;
			}

			// A face has the surface through it where its own layer of points, and the layer either side, hold both
			for (int axis = 0; axis < 3; axis++)
			{
				if (Mixed(into, side, axis, 1, 3))
				{
					faces |= 1 << (axis * 2);
				}
				if (Mixed(into, side, axis, side - 3, side - 1))
				{
					faces |= 1 << (axis * 2 + 1);
				}
			}
			return true;
		}

		/// The box's channels that reach a row of samples running along x from a point: the few a sample need ask
		private void Row(Scratch scratch, Vector3 from, float length)
		{
			if (scratch.channels == null)
			{
				return;
			}
			scratch.row.Clear();
			foreach (int index in scratch.channels)
			{
				ChannelReach reach = channels[index];
				float x = Mathf.Clamp(reach.middle.x - from.x, 0, length);
				float dx = reach.middle.x - from.x - x, dy = reach.middle.y - from.y, dz = reach.middle.z - from.z;
				if (dx * dx + dy * dy + dz * dz <= reach.reach2)
				{
					scratch.row.Add(index);
				}
			}
			scratch.rowChannels = scratch.row;
		}

		private static bool Mixed(float[] density, int side, int axis, int from, int to)
		{
			bool solid = false, air = false;
			for (int layer = from; layer <= to; layer++)
			{
				for (int v = 0; v < side; v++)
				{
					for (int u = 0; u < side; u++)
					{
						int x = axis == 0 ? layer : u;
						int y = axis == 1 ? layer : axis == 0 ? u : v;
						int z = axis == 2 ? layer : v;
						if (density[((z * side + y) * side + x) * GroundMesher.PointFloats] < 0)
						{
							solid = true;
						}
						else
						{
							air = true;
						}
						if (solid && air)
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		/// The shaped ground's level on a point's up line (the planet's radius, or the height over the ring's floor): the
		/// highest ground within reach of the natural ground there
		public float RadiusAt(Vector3 point, Scratch scratch)
		{
			Vector3 up = Frame.Foot(point);
			// (the sphere's own sum, kept to the bit: a unit foot's length is one, near enough)
			float natural = Frame.Flat ? HeightAt(point) : up.magnitude * (BaseRadius + Heights.HeightAt(point));
			Begin(scratch, Box(Frame.Lift(up, natural)));
			float high = natural + 30, low = natural - 60;
			// Down from above until the ground is met, then halved to a millimetre
			float above = high;
			for (float r = high; r >= low; r -= 0.5f)
			{
				if (Density(Frame.Lift(up, r), scratch) < 0)
				{
					low = r;
					break;
				}
				above = r;
			}
			for (int i = 0; i < 12; i++)
			{
				float mid = (above + low) / 2;
				if (Density(Frame.Lift(up, mid), scratch) < 0)
				{
					low = mid;
				}
				else
				{
					above = mid;
				}
			}
			return (above + low) / 2;
		}
	}
}
