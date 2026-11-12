using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// The ground edits layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct GroundEditSettings
	{
		[Tooltip("Soil's sides: a railway's embankments, and benches and banks: metres out for each metre down or up (2 is 1 in 2). A railway's cuttings have their own rock faces (WorldGroundEdits.RailFace)")]
		[Range(0.5f, 4)] public float SideSlope;

		[Tooltip("Whether settlements are terraced at all: off, every settlement keeps its natural ground (the railways' stations keep their level benches). Off for now (Majeric, 2026-10-26: \"revert the terracing for now... an added complication that doesn't really work\")")]
		public bool Terraces;

		[Tooltip("The highest a settlement's bench steps (m): no cut or fill more than half of it")]
		[Range(1, 12)] public float TerraceStep;

		[Tooltip("How deep each bench is, front to back (m): a settlement's step is its slope times this, so gentle ground gets low steps, not wide plates")]
		[Range(5, 80)] public float BenchDepth;

		[Tooltip("A step lower than this (m) isn't worth terracing: the settlement keeps its natural ground")]
		[Range(0, 2)] public float LeastStep;

		[Tooltip("The terraces fade back into the natural ground over this distance inside the settlement's outline (m)")]
		[Range(0, 60)] public float EdgeBlend;

		[Tooltip("A bench's bank (m): inside its edge the bench eases from the natural ground to its level over this, so the step between benches is a bank, not a sheer drop (at least two of the fine ground's grid squares, or it draws as a zigzag)")]
		[Range(0, 8)] public float BankWidth;

		[Tooltip("How far a river's bed lies below the lowest ground upstream (m)")]
		[Range(0.5f, 6)] public float ChannelDepth;

		[Tooltip("A junction's pad is level out to this share of its radius, then blends to the ground")]
		[Range(0, 1)] public float PadFlat;

		public static GroundEditSettings Default => new GroundEditSettings { Terraces = false, SideSlope = 2, TerraceStep = 4, BenchDepth = 25, LeastStep = 0.5f, EdgeBlend = 20, BankWidth = 4, ChannelDepth = 2, PadFlat = 0.6f };
	}

	/// One line's edit, in whatever frame the caller uses: points along it, the half width of its bed or channel, its
	/// sides beyond that (a railway's earthworks, a river's banks), and the height it sets (a railway's track, a
	/// river's bed). NaN height: no edit at that point (a tunnel, a viaduct)
	public class LineEdit
	{
		public bool railway;
		public Vector3[] points;
		public float[] half;
		public float[] sides;
		public float[] height;

		/// A railway's earthworks on each side of it, along Across and against it (m): sides is the further of them, and
		/// the claims take these, since a cutting on a hillside reaches far uphill and hardly at all down. Null on a river
		public float[] right;
		public float[] left;

		/// How high the ground may stand under a structure (NaN: no limit; null on a river): a river's bridge in a cutting
		/// takes no bed, which would fill the channel, but the banks are cut down clear of its deck
		public float[] ceiling;

		/// A railway's points in a bore (WorldTunnels); null on a river
		public bool[] bore;
	}

	/// A level pad round a point
	public class PadEdit
	{
		/// How far out it's flat (m), for a pad made as the game loads (FarmPlanner); 0: the settings' share of its radius
		public float flat;

		public Vector3 centre;
		public float radius;
		public float height;

		/// A railway portal's ground, not a pad (WorldTunnels.Ground): the height is the bed at the portal, the radius how
		/// far it reaches, and it is made after every other edit
		public bool portal;
		public Vector3 forward;
		public float sides;
	}

	/// Ground edits: what the ground must become under what has been planned, each bounded by its claim (Majeric,
	/// 2026-10-25: "the claim regions in a voronoi cell is going to better define the bounds of a ground edit than
	/// mapping it on a texture"). Railway beds at their fitted track height, measured now against the true ground: a
	/// cutting or embankment gets sloping sides out to where they meet the ground, and its claim widens to hold them; a
	/// tunnel or viaduct leaves the ground alone. Settlements are terraced in benches that follow the hill. River
	/// channels run a little below the lowest ground upstream, never rising downstream, the banks blending back. Junctions
	/// get a level pad. Shapes, not a texture: the edited height of any point is worked out from them
	public class WorldGroundEdits
	{
		private const int Magic = 0x45475049; // "IPGE"
		private const int Version = 5;

		/// The version that added a railway's two sides (LineEdit.right), and the last before it: Fair Weather's edits can stand
		/// at that one until its own next bake
		private const int TwoSidedFrom = 5, LastOneSided = 4;

		/// A railway cutting's faces, metres out for each metre up, and how far they reach past the bed (m): rock, which stands
		/// where soil's 1 in 2 won't. At 1 in 2, stopped at 30 m, a cut on steep ground ended in a sheer wall, 80 m high at the
		/// worst (Majeric, 2026-11-01). 1 in 1 is a stylised rock face, not a standard: real rock cuttings stand steeper still
		public const float RailFace = 1, RailFaceReach = 100;

		/// How far an embankment's foot reaches past the bed (m): past this a hillside falling faster than the bank is left be
		public const float RailBankReach = 30;

		/// How often the ground is looked at, working out from the bed for where a face meets it (m)
		private const float ReachStep = 5;

		/// Points along a line a side's reach is held for: it can jump from one point to the next, and the ground shouldn't
		private const int ReachHeld = 2;

		public readonly GroundEditSettings Settings;

		/// One per corridor, in WorldCorridors' order
		public readonly LineEdit[] Lines;

		public readonly PadEdit[] Pads;

		/// Each settlement's bench step (m), 0 where it keeps its natural ground
		public readonly float[] Steps;

		/// Each settlement's outline, as the cell edges it shares with ground outside it: pairs of points
		public readonly Vector3[][] Outlines;

		public WorldGroundEdits(GroundEditSettings settings, LineEdit[] lines, PadEdit[] pads, float[] steps, Vector3[][] outlines)
		{
			Settings = settings;
			Lines = lines;
			Pads = pads;
			Steps = steps;
			Outlines = outlines;
		}

		/// The ground over a bore stands at least this far over the ballast, the lining's crown and a little (m), and the
		/// half width and slopes of what carries it there
		private const float CoverOver = 6.5f, CoverHalf = 5, CoverSides = 12;

		/// Where a lane passes under the railway (a bank), the bank is left open this far each side of the lane's middle
		/// (m) and the track crosses on a short deck, as a farm underpass does
		private const float UnderpassReach = 12;

		/// Under a river bridge the ground is cut this far below the line (m): the deck's depth and a little over, as
		/// LayoutEdges.DeckClear asks of a deck that stands clear
		private const float BridgeClear = 1.6f;

		public static WorldGroundEdits Work(WorldHeights heights, WorldCells cells, WorldSettlements settlements, WorldCorridors corridors, RouteSettings routeSettings,
			ClaimSettings claimSettings, GroundEditSettings settings, WorldLanes lanes = null, WorldLakes lakes = null, float seaLevel = float.NaN)
		{
			List<Vector3> underpasses = new List<Vector3>();
			if (lanes != null)
			{
				foreach (LaneNode node in lanes.Nodes)
				{
					if (node.kind == LaneCrossing.UnderBridge)
					{
						underpasses.Add(node.centre);
					}
				}
			}
			// Where a line crosses a river it is a bridge: the bed isn't levelled across the channel, the river keeps its
			// channel and water, and the track crosses on a deck over its spot (the corridors' bridge, its radius)
			List<Node> bridges = new List<Node>();
			List<Node> culverts = new List<Node>();
			foreach (Node node in corridors.Nodes)
			{
				if (node.kind == NodeKind.Bridge)
				{
					bridges.Add(node);
				}
				else if (node.kind == NodeKind.Culvert)
				{
					culverts.Add(node);
				}
			}
			List<PadEdit> pads = new List<PadEdit>();
			List<int> mouths = new List<int>();
			// (each line's portals, paired once every line has given its own: WorldTunnels.Paired)
			List<TunnelPortal> portals = new List<TunnelPortal>();
			LineEdit[] lines = new LineEdit[corridors.Corridors.Length];
			for (int k = 0; k < lines.Length; k++)
			{
				Corridor corridor = corridors.Corridors[k];
				int n = corridor.points.Length;
				LineEdit line = new LineEdit
				{
					railway = WorldCorridors.IsRailway(corridor.kind), points = corridor.points, half = new float[n], sides = new float[n], height = new float[n],
				};
				if (line.railway)
				{
					line.right = new float[n];
					line.left = new float[n];
					line.ceiling = new float[n];
					line.bore = corridor.track != null ? WorldTunnels.BorePoints(k, corridors, heights, routeSettings) : new bool[n];
					for (int i = 0; i < n; i++)
					{
						float ground = heights.HeightAt(corridor.points[i]);
						float offset = corridor.track[i] - ground;
						line.half[i] = corridor.widths[i] / 2 + claimSettings.RailwayMargin;
						bool tunnel = line.bore[i];
						Vector3 at = corridor.points[i];
						bool bridge = bridges.Exists(b => (b.centre - at).sqrMagnitude < b.radius * b.radius);
						bool structure = tunnel || offset >= routeSettings.ViaductFrom || (offset > 0 && underpasses.Exists(u => (u - at).sqrMagnitude < UnderpassReach * UnderpassReach)) || bridge;
						line.height[i] = structure ? float.NaN : corridor.track[i];
						bool carried = structure && !tunnel;
						line.ceiling[i] = carried ? corridor.track[i] - BridgeClear : float.NaN;
						if (carried && offset < BridgeClear)
						{
							line.right[i] = line.left[i] = Mathf.Min((BridgeClear - offset) * RailFace, RailFaceReach);
						}
						if (!structure && n > 1)
						{
							Vector3 side = Across(corridor.points, i);
							line.right[i] = Reach(corridor.points[i], side, line.half[i], corridor.track[i], settings.SideSlope, heights);
							line.left[i] = Reach(corridor.points[i], -side, line.half[i], corridor.track[i], settings.SideSlope, heights);
						}
						// A tunnel takes no ground on the surface, unless its cover is thin (a bore carried under a dip): there the
						// ground comes up over the lining
						if (tunnel)
						{
							line.half[i] = 0;
							if (offset > -CoverOver)
							{
								line.height[i] = corridor.track[i] + CoverOver;
								line.half[i] = CoverHalf;
								line.right[i] = line.left[i] = CoverSides;
							}
						}
					}
					Held(line.right, line.height);
					Held(line.left, line.height);
					for (int i = 0; i < n; i++)
					{
						line.sides[i] = Mathf.Max(line.right[i], line.left[i]);
					}
					Culverts(line, k, corridors, culverts);
					// The cutting runs on square past a portal's face, full width, for the portal's ground to take over; one
					// point on, so it stops at the portal's own step and tapers to nothing behind it
					foreach (TunnelPortal portal in WorldTunnels.Portals(k, line.bore, corridor, i => line.sides[i]))
					{
						int i = portal.point;
						int outside = i > 0 && !line.bore[i - 1] ? i - 1 : i + 1;
						int inside = 2 * i - outside;
						line.height[i] = corridor.track[i];
						line.half[i] = line.half[outside];
						line.sides[i] = line.sides[outside];
						line.right[i] = line.right[outside];
						line.left[i] = line.left[outside];
						if (inside >= 0 && inside < n)
						{
							line.half[inside] = line.half[outside];
							line.sides[inside] = line.sides[outside];
							line.right[inside] = line.right[outside];
							line.left[inside] = line.left[outside];
						}
						portals.Add(portal);
					}
				}
				else
				{
					// The bed: the lowest ground so far down the course, less the depth, so it never rises downstream
					float lowest = float.PositiveInfinity;
					for (int i = 0; i < n; i++)
					{
						lowest = Mathf.Min(lowest, heights.HeightAt(corridor.points[i]));
						line.half[i] = corridor.widths[i] / 2;
						line.sides[i] = claimSettings.RiverBank;
						line.height[i] = lowest - settings.ChannelDepth;
					}
					MeetLakes(line, corridor.points, lakes);
					if (MeetSea(line, heights, seaLevel))
					{
						mouths.Add(k);
					}
				}
				lines[k] = line;
			}

			pads.AddRange(WorldTunnels.Paired(portals).ConvertAll(WorldTunnels.Edit));
			foreach (int mouth in mouths)
			{
				ShortMouth(lines, corridors, mouth);
			}

			foreach (Node node in corridors.Nodes)
			{
				if (node.kind == NodeKind.Junction)
				{
					pads.Add(new PadEdit { centre = node.centre, radius = node.radius, height = heights.HeightAt(node.centre) });
				}
			}
			// Each settlement's step from its slope (the steepest climb from each cell's seed to its corners, averaged), so
			// a bench is about as deep as asked whatever the hill; and its outline
			int places = settlements.Places.Length;
			float[] steps = new float[places];
			Vector3[][] outlines = new Vector3[places][];
			for (int s = 0; s < places; s++)
			{
				float slope = 0;
				List<Vector3> outline = new List<Vector3>();
				foreach (int c in settlements.Places[s].cells)
				{
					float seedHeight = heights.HeightAt(cells.Seeds[c]);
					float steepest = 0;
					int corners = cells.CornerCount(c);
					for (int k = 0; k < corners; k++)
					{
						Vector3 corner = cells.Corner(c, k);
						steepest = Mathf.Max(steepest, Mathf.Abs(heights.HeightAt(corner) - seedHeight) / Mathf.Max(1, Vector3.Distance(corner, cells.Seeds[c])));
						if (settlements.SettlementOf[cells.Neighbour(c, k)] != s)
						{
							outline.Add(corner);
							outline.Add(cells.Corner(c, (k + 1) % corners));
						}
					}
					slope += steepest / settlements.Places[s].cells.Length;
				}
				float step = Mathf.Min(slope * settings.BenchDepth, settings.TerraceStep);
				steps[s] = !settings.Terraces || step < settings.LeastStep ? 0 : step;
				outlines[s] = outline.ToArray();
			}
			return new WorldGroundEdits(settings, lines, pads.ToArray(), steps, outlines);
		}

		/// How far a culvert's bank reaches past the bed's edge (m): its headwalls stand there, the faces of its wing walls
		/// splaying back from them to the bank's full slope at the next points along
		public const float CulvertFace = 0.5f;

		/// How far along a line either side of a culvert its bank may meet the stream's channel (m): a stream crossing at a
		/// slant runs beside the bank's foot well past the crossing
		private const float CulvertStretch = 40;

		/// A culvert's bank stops square at its headwalls, in the stream's channel and its banks: the channel runs up to the
		/// walls and through, rather than the bank burying it (Majeric, 2026-11-04: "the river needs some sort of diversion
		/// pipe or something"). Marked by sides of CulvertFace along the culvert's stretch, right and left keeping the bank's
		/// reach for the ground out of the channel (Edited)
		private static void Culverts(LineEdit line, int k, WorldCorridors corridors, List<Node> culverts)
		{
			foreach (Node culvert in culverts)
			{
				if (culvert.first != k && culvert.second != k)
				{
					continue;
				}
				// (the node's radius is the stream's half width and the bridge approach)
				float reach = culvert.radius - corridors.Settings.BridgeApproach + CulvertStretch;
				for (int i = 0; i < line.points.Length; i++)
				{
					if (Vector3.Distance(line.points[i], culvert.centre) <= reach)
					{
						line.sides[i] = CulvertFace;
					}
				}
			}
		}

		/// The nearest point of a line's middle to a point
		private static Vector3 ClosestOn(LineEdit line, Vector3 point)
		{
			Vector3 best = line.points[0];
			float nearest = float.PositiveInfinity;
			for (int s = 0; s + 1 < line.points.Length; s++)
			{
				Vector3 a = line.points[s], ab = line.points[s + 1] - a;
				Vector3 on = a + ab * Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				float d = (on - point).sqrMagnitude;
				if (d < nearest)
				{
					nearest = d;
					best = on;
				}
			}
			return best;
		}

		/// The bed of the river nearest a point (within 60 m; otherwise the given one)
		private static float BedNearest(Vector3 point, IEnumerable<LineEdit> lines, float otherwise)
		{
			float bed = otherwise, nearest = 60;
			foreach (LineEdit line in lines)
			{
				if (!line.railway && Nearest(line, point, out float d, out float _, out float _, out float height, out float _, out bool _, out float _) && d < nearest && !float.IsNaN(height))
				{
					nearest = d;
					bed = height;
				}
			}
			return bed;
		}

		/// Whether a point lies in a river's channel or on its banks, or this much further out, and that river's bed and width
		/// there, and how far past its banks the point is (0 on them)
		private static bool ChannelAt(Vector3 point, IEnumerable<LineEdit> lines, float band, out float bed, out float width, out float past)
		{
			bed = 0;
			width = 0;
			past = 0;
			foreach (LineEdit line in lines)
			{
				if (!line.railway && Nearest(line, point, out float d, out float half, out float sides, out float height, out float _, out bool _, out float _) && d <= half + sides + band)
				{
					bed = height;
					width = 2 * half;
					past = Mathf.Max(0, d - half - sides);
					return true;
				}
			}
			return false;
		}

		/// A railway's furthest earthworks at a point: its sides, or its reach either way where that's further (a culvert's)
		private static float Full(LineEdit line, int i) => Mathf.Max(line.sides[i], line.right != null ? Mathf.Max(line.right[i], line.left[i]) : 0);

		/// Square across a line at one of its points, on the ground
		public static Vector3 Across(Vector3[] points, int i)
		{
			Vector3 along = points[Mathf.Min(i + 1, points.Length - 1)] - points[Mathf.Max(i - 1, 0)];
			return Vector3.Cross(points[i].normalized, along).normalized;
		}

		/// How far a railway's earthworks reach to one side of a point, past its bed (m): out from the bed's edge to where a
		/// cutting's face or a bank's foot first meets the ground, and a metre to spare. The first meeting, so a hill beyond a
		/// dip isn't cut away with it. Where it hasn't met by the limit, it stops there, as a wall
		private static float Reach(Vector3 at, Vector3 side, float half, float track, float bankSlope, WorldHeights heights)
		{
			float radius = at.magnitude;
			float Ground(float beyond) => heights.HeightAt((at + side * (half + beyond)).normalized * radius);
			bool cutting = Ground(0) >= track;
			float limit = cutting ? RailFaceReach : RailBankReach;
			for (float past = 0; past < limit; past += ReachStep)
			{
				float ground = Ground(past);
				if (cutting ? ground <= track + past / RailFace : ground >= track - past / bankSlope)
				{
					return Mathf.Min(past + 1, limit);
				}
			}
			return limit;
		}

		/// A side's reach held out to its neighbours along the line, on open track: each point's own, where the hill next to it
		/// needed more, ended its face in a notch
		private static void Held(float[] reach, float[] height)
		{
			float[] own = (float[])reach.Clone();
			for (int i = 0; i < reach.Length; i++)
			{
				for (int k = Mathf.Max(0, i - ReachHeld); k <= Mathf.Min(reach.Length - 1, i + ReachHeld) && !float.IsNaN(height[i]); k++)
				{
					reach[i] = Mathf.Max(reach[i], own[k]);
				}
			}
		}

		/// How far the terraces hold at a point, from 0 on the settlement's outline to 1 once the fade is passed: the
		/// outline given as pairs of points (all of it, or the pairs near the point)
		public static float TerraceWeight(Vector3 point, IReadOnlyList<Vector3> outline, float edgeBlend)
		{
			if (edgeBlend <= 0)
			{
				return 1;
			}
			float nearest = float.PositiveInfinity;
			for (int i = 0; i + 1 < outline.Count; i += 2)
			{
				Vector3 a = outline[i];
				Vector3 ab = outline[i + 1] - a;
				float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				nearest = Mathf.Min(nearest, Vector3.Distance(a + ab * t, point));
			}
			return Mathf.SmoothStep(0, 1, Mathf.Clamp01(nearest / edgeBlend));
		}

		/// A river's bed where it reaches a lake, so its water stands level with the lake's and runs into it (Majeric,
		/// 2026-10-30: "you can see that the river doesn't join the lake"): a bed cut the usual depth under the ground
		/// leaves the water under the lake's surface, and short of it. Coming in, the bed is held up to the surface's
		/// depth; going out, it starts there and eases down
		private static void MeetLakes(LineEdit line, Vector3[] points, WorldLakes lakes)
		{
			if (lakes == null)
			{
				return;
			}
			int n = points.Length;
			float into = lakes.SurfaceAt(points[n - 1], LakeReach);
			if (!float.IsNaN(into))
			{
				for (int i = 0; i < n; i++)
				{
					line.height[i] = Mathf.Max(line.height[i], into - LayoutRivers.WaterDepth);
				}
			}
			float outOf = lakes.SurfaceAt(points[0], LakeReach);
			if (!float.IsNaN(outOf))
			{
				float along = 0;
				for (int i = 0; i < n && along < LakeEase; i++)
				{
					line.height[i] = Mathf.Max(line.height[i], Mathf.Lerp(outOf - LayoutRivers.WaterDepth, line.height[i], along / LakeEase));
					along += i + 1 < n ? Vector3.Distance(points[i], points[i + 1]) : 0;
				}
			}
		}

		/// A river's end this near a lake's water is at the lake (m); how far an outlet's bed takes to ease down (m)
		private const float LakeReach = 22, LakeEase = 30;

		/// A river's end at the sea (Majeric, 2026-10-31: "It looks terrible"): a course runs on to the first grid corner
		/// under the sea, and a bed cut below the ground took the water down the sea bed with it, 21 m under the surface at
		/// the worst one looked at. So the edit stops at the waterline, a copy of the course's points cut short there, and
		/// the bed is held up to the sea's depth, so the water comes down to the sea and meets it. Over its last MouthReach
		/// metres the channel opens out, which is also how the builder knows to thin the water and bed away (MouthShare).
		/// True when the river ends at the sea
		private static bool MeetSea(LineEdit line, WorldHeights heights, float seaLevel)
		{
			int n = line.points.Length;
			if (float.IsNaN(seaLevel) || n < 2 || heights.HeightAt(line.points[n - 1]) > seaLevel + SeaReach)
			{
				return false;
			}
			int end = n - 1;
			for (int i = 1; i < n; i++)
			{
				if (heights.HeightAt(line.points[i]) <= seaLevel)
				{
					end = i;
					break;
				}
			}
			Vector3 land = line.points[end - 1];
			Vector3 sea = line.points[end];
			for (int i = 0; i < WaterlineSteps; i++)
			{
				Vector3 middle = (land + sea) / 2;
				if (heights.HeightAt(middle) > seaLevel)
				{
					land = middle;
				}
				else
				{
					sea = middle;
				}
			}
			int count = end + 1;
			Vector3[] points = new Vector3[count];
			System.Array.Copy(line.points, points, count);
			points[end] = sea;
			line.points = points;
			System.Array.Resize(ref line.half, count);
			System.Array.Resize(ref line.sides, count);
			System.Array.Resize(ref line.height, count);
			float bed = seaLevel - LayoutRivers.WaterDepth;
			line.height[end] = bed;
			for (int i = end; i >= 0; i--)
			{
				line.height[i] = Mathf.Max(line.height[i], bed);
			}
			OpenMouth(line);
			return true;
		}

		/// A river's channel opening out over its last MouthReach metres
		private static void OpenMouth(LineEdit line)
		{
			float along = 0;
			for (int i = line.points.Length - 1; i >= 0 && along < MouthReach; i--)
			{
				float share = 1 - along / MouthReach;
				line.half[i] += MouthExtra(line.half[i]) * share * share;
				along += i > 0 ? Vector3.Distance(line.points[i], line.points[i - 1]) : 0;
			}
		}

		/// Rivers joining just short of the sea leave a stub of a river too short to have a mouth of its own, whose wide
		/// water lay over both of theirs in a dark box (Majeric, 2026-11-01). So the stub is all mouth, its water and bed
		/// thinned right away, and the rivers flowing into it open out to where they meet it instead
		private static void ShortMouth(LineEdit[] lines, WorldCorridors corridors, int mouth)
		{
			LineEdit stub = lines[mouth];
			float length = 0;
			for (int i = 0; i + 1 < stub.points.Length; i++)
			{
				length += Vector3.Distance(stub.points[i], stub.points[i + 1]);
			}
			if (length >= MouthStub)
			{
				return;
			}
			bool joined = false;
			foreach (LineEdit line in lines)
			{
				if (line != stub && !line.railway && Vector3.Distance(line.points[line.points.Length - 1], stub.points[0]) < StubReach)
				{
					OpenMouth(line);
					joined = true;
				}
			}
			if (joined)
			{
				for (int i = 0; i < stub.points.Length; i++)
				{
					float natural = corridors.Corridors[mouth].widths[i] / 2;
					stub.half[i] = natural + MouthExtra(natural);
				}
			}
		}

		/// How far along its opening mouth a river's point lies, 0 upstream of it to 1 at the waterline, from how much
		/// wider its channel is than the river there
		public static float MouthShare(float half, float width)
		{
			float natural = width / 2;
			return Mathf.Clamp01((half - natural) / Mathf.Max(0.01f, MouthExtra(natural)));
		}

		/// How much a channel of this half width opens out by the waterline (m)
		private static float MouthExtra(float natural)
		{
			return Mathf.Min(natural * MouthWiden, MouthWidest);
		}

		/// A river ending this near the sea is at the sea (m: rounding its corners can stop its last point just short);
		/// halvings to find the waterline between two points; how far the mouth reaches back (m), how much it widens as a
		/// share of the river, and the most it widens either side (m)
		private const float SeaReach = 0.5f, MouthReach = 30, MouthWiden = 1.5f, MouthWidest = 6;

		/// A river shorter than this that others flow into is all mouth (m), and a river ending this near its start flows
		/// into it (m)
		private const float MouthStub = 25, StubReach = 25;
		private const int WaterlineSteps = 8;

		/// How far a bench holds a point a given distance inside its edge: none at the edge, all of it a bank's width in
		public static float Bank(float fromEdge, float bankWidth)
		{
			return bankWidth <= 0 ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp01(fromEdge / bankWidth));
		}

		/// The pairs of a settlement's outline near each of its cells (within the fade of the cell): all a cell needs to
		/// weigh its terraces the same as the whole outline does
		public List<Vector3>[] OutlineByCell(WorldCells cells, WorldSettlements settlements)
		{
			List<Vector3>[] byCell = new List<Vector3>[cells.Count];
			for (int s = 0; s < Outlines.Length; s++)
			{
				Vector3[] outline = Outlines[s];
				for (int i = 0; i + 1 < outline.Length; i += 2)
				{
					foreach (int c in Reached(cells, outline[i], outline[i + 1], Settings.EdgeBlend + 1))
					{
						if (settlements.SettlementOf[c] == s)
						{
							(byCell[c] ??= new List<Vector3>()).AddRange(new[] { outline[i], outline[i + 1] });
						}
					}
				}
			}
			return byCell;
		}

		/// A point's height once the edits are made, from the natural ground there: the settlement's terraces first (the
		/// level of the bench it is on, NaN off every bench, held as far as the weight says), then a junction's pad, a
		/// river's channel (the lowest) and a railway's bed over them (the nearest decides). The lines are given as
		/// candidates near the point (all of them will do, slowly)
		public static float Edited(Vector3 point, float ground, float benchLevel, float terraceWeight, IEnumerable<LineEdit> lines, IEnumerable<PadEdit> pads, float padFlat,
			float sideSlope)
		{
			float height = ground;
			if (!float.IsNaN(benchLevel))
			{
				height = Mathf.Lerp(ground, benchLevel, terraceWeight);
			}
			foreach (PadEdit pad in pads)
			{
				if (pad.portal)
				{
					continue;
				}
				float d = Vector3.Distance(pad.centre, point);
				if (d < pad.radius)
				{
					float flat = pad.flat > 0 ? pad.flat : pad.radius * padFlat;
					float blend = d <= flat ? 1 : 1 - (d - flat) / Mathf.Max(0.01f, pad.radius - flat);
					height = Mathf.Lerp(height, pad.height, blend);
				}
			}
			// (a pad planned as the game reads its cell, a farmyard, a greenhouse's bed, keeps its flat whatever another's blend did
			// there: what stands on it is built at that level)
			foreach (PadEdit pad in pads)
			{
				if (!pad.portal && pad.flat > 0 && Vector3.Distance(pad.centre, point) <= pad.flat)
				{
					height = pad.height;
				}
			}
			// Rivers cut their channels (the lowest wins); then the nearest railway reaching the point sets its bed or side
			float nearestRailway = float.PositiveInfinity;
			float railwayHeight = float.NaN;
			bool? inChannel = null;
			float channelBed = 0, channelWidth = 0, channelPast = 0, crossingBed = float.NaN;
			foreach (LineEdit line in lines)
			{
				if (!Nearest(line, point, out float d, out float half, out float sides, out float target, out float ceiling, out bool _, out float full))
				{
					continue;
				}
				// Along a culvert's stretch, in the stream's channel and banks, the bank keeps its own slope down to the Bank Face's
				// coping line and stops square under it, at the headwalls' inner faces, so the stone face is only as tall as its arches
				// need and the bank's turf runs down over it (docs/intersections-kit.md, piece 10; LayoutEdges.BankFaceAt stands the
				// headwalls there by the same rule); beside the banks too, over the riverside walks' band, where the line stands high
				// enough for a walk's Passage (BankFace.CutsWalkBand); elsewhere on the stretch the bank reaches as far as it would
				if (line.railway && sides <= CulvertFace + 0.01f && full > sides)
				{
					inChannel ??= ChannelAt(point, lines, Heliopause.GeometryNodes.BankFace.WalkBand, out channelBed, out channelWidth, out channelPast);
					// (the track's height over the stream's bed where the line crosses it, the same for every point of both faces, as
					// LayoutEdges.BankFaceAt sizes the face by: each point's own bed, falling downstream, cut one face at the bed's edge
					// and the other 18 m out at a 7 m bank)
					if (inChannel.Value && float.IsNaN(crossingBed))
					{
						crossingBed = BedNearest(ClosestOn(line, point), lines, channelBed);
					}
					float over = target - crossingBed;
					if (!inChannel.Value || channelPast > 0 && (float.IsNaN(target) || !Heliopause.GeometryNodes.BankFace.CutsWalkBand(over)))
					{
						sides = full;
					}
					else if (!float.IsNaN(target))
					{
						sides = Mathf.Min(full, Heliopause.GeometryNodes.BankFace.CutPast(channelWidth, over, sideSlope, CulvertFace));
					}
				}
				if (d > half + sides || float.IsNaN(target) && float.IsNaN(ceiling))
				{
					continue;
				}
				if (!line.railway)
				{
					// A river's banks blend back to the ground
					height = Mathf.Min(height, d <= half ? target : Mathf.Lerp(target, ground, (d - half) / Mathf.Max(0.01f, sides)));
					continue;
				}
				// A cutting's face rises from the bed's edge until it meets the ground (as terraced or channelled), an embankment
				// falls in soil's gentler slope and only so far; a face cut short by its furthest reach stands there as a wall
				float past = Mathf.Max(0, d - half);
				float rise = past / RailFace;
				float bank = past <= RailBankReach ? Mathf.Max(height, target - past / sideSlope) : height;
				// (under a bridge the ground is only ever cut, so the river keeps its channel)
				float edited = float.IsNaN(target) ? Mathf.Min(height, ceiling + rise) : height > target ? Mathf.Min(height, target + rise) : bank;
				if (d < nearestRailway)
				{
					nearestRailway = d;
					railwayHeight = edited;
				}
			}
			height = float.IsNaN(railwayHeight) ? height : railwayHeight;
			height = Mathf.Min(height, BedLimit(point, lines));
			foreach (PadEdit pad in pads)
			{
				if (pad.portal)
				{
					height = WorldTunnels.Ground(point, ground, height, pad);
				}
			}
			// (a portal's hill stands behind its wall, beside the line, but never on another stretch's open bed)
			return Mathf.Min(height, BedLimit(point, lines, false));
		}

		/// The highest the ground may stand at a point for the railways reaching it, whatever else raised it (a portal's hill
		/// behind a close neighbour, a junction's pad, a way's seat): a line's bed or the ceiling under its deck, and the
		/// cutting's face beyond; bores excepted. Infinite where no railway reaches
		public static float BedLimit(Vector3 point, IEnumerable<LineEdit> lines, bool faces = true)
		{
			float limit = float.PositiveInfinity;
			foreach (LineEdit line in lines)
			{
				if (!line.railway || !Nearest(line, point, out float d, out float half, out float sides, out float target, out float ceiling, out bool bored, out float _) || bored || d > half + (faces ? sides : 0))
				{
					continue;
				}
				float bed = float.IsNaN(target) ? ceiling : target;
				if (!float.IsNaN(bed))
				{
					limit = Mathf.Min(limit, bed + Mathf.Max(0, d - half) / RailFace);
				}
			}
			return limit;
		}

		/// The nearest point of a line to a point: its distance, and the half width, sides and height there
		private static bool Nearest(LineEdit line, Vector3 point, out float distance, out float half, out float sides, out float height, out float ceiling, out bool bored, out float full)
		{
			bored = false;
			distance = float.PositiveInfinity;
			half = 0;
			sides = 0;
			full = 0;
			height = float.NaN;
			ceiling = float.NaN;
			for (int s = 0; s < line.points.Length - 1; s++)
			{
				Vector3 a = line.points[s];
				Vector3 ab = line.points[s + 1] - a;
				float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				float d = Vector3.Distance(a + ab * t, point);
				if (d < distance)
				{
					distance = d;
					half = Mathf.Lerp(line.half[s], line.half[s + 1], t);
					sides = Mathf.Lerp(line.sides[s], line.sides[s + 1], t);
					full = Mathf.Lerp(Full(line, s), Full(line, s + 1), t);
					// A point on a structure's stretch takes no edit; between a structure and earth, the line's own level: the earth's
					// height carried on to the structure's end stood a climbing line's bank over the rails there, up to 0.9 m
					float h0 = line.height[s];
					float h1 = line.height[s + 1];
					if (float.IsNaN(h0) != float.IsNaN(h1) && line.ceiling != null)
					{
						h0 = float.IsNaN(h0) ? line.ceiling[s] + BridgeClear : h0;
						h1 = float.IsNaN(h1) ? line.ceiling[s + 1] + BridgeClear : h1;
					}

					height = float.IsNaN(h0) ? h1 : float.IsNaN(h1) ? h0 : Mathf.Lerp(h0, h1, t);
					if (float.IsNaN(h0) && float.IsNaN(h1))
					{
						height = float.NaN;
					}
					bored = line.bore != null && line.bore[t < 0.5f ? s : s + 1];
					if (line.ceiling != null)
					{
						float c0 = line.ceiling[s];
						float c1 = line.ceiling[s + 1];
						ceiling = float.IsNaN(c0) ? c1 : float.IsNaN(c1) ? c0 : Mathf.Lerp(c0, c1, t);
					}
				}
			}
			return !float.IsPositiveInfinity(distance);
		}

		/// Each cell's own pieces of the lines: for every line, the runs of its segments whose edit (with its sides)
		/// reaches the cell, as lines of their own; with each piece's line and first point, for the cell plans
		public List<(LineEdit piece, int line, int first)>[] ByCell(WorldCells cells)
		{
			List<(LineEdit, int, int)>[] byCell = new List<(LineEdit, int, int)>[cells.Count];
			for (int l = 0; l < Lines.Length; l++)
			{
				LineEdit line = Lines[l];
				Dictionary<int, List<int>> segmentsOf = new Dictionary<int, List<int>>();
				for (int s = 0; s < line.points.Length - 1; s++)
				{
					float reach = Mathf.Max(line.half[s] + Full(line, s), line.half[s + 1] + Full(line, s + 1));
					foreach (int c in Reached(cells, line.points[s], line.points[s + 1], reach))
					{
						(segmentsOf.TryGetValue(c, out List<int> list) ? list : segmentsOf[c] = new List<int>()).Add(s);
					}
				}
				foreach (KeyValuePair<int, List<int>> entry in segmentsOf)
				{
					List<int> segments = entry.Value;
					int run = 0;
					while (run < segments.Count)
					{
						int end = run;
						while (end + 1 < segments.Count && segments[end + 1] == segments[end] + 1)
						{
							end++;
						}
						int first = segments[run];
						int last = segments[end] + 1;
						(byCell[entry.Key] ??= new List<(LineEdit, int, int)>()).Add((Piece(line, first, last), l, first));
						run = end + 1;
					}
				}
			}
			return byCell;
		}

		/// A line's points from one to another, as a line of its own
		public static LineEdit Piece(LineEdit line, int first, int last)
		{
			int n = last - first + 1;
			LineEdit piece = new LineEdit { railway = line.railway, points = new Vector3[n], half = new float[n], sides = new float[n], height = new float[n] };
			System.Array.Copy(line.points, first, piece.points, 0, n);
			System.Array.Copy(line.half, first, piece.half, 0, n);
			System.Array.Copy(line.sides, first, piece.sides, 0, n);
			System.Array.Copy(line.height, first, piece.height, 0, n);
			if (line.ceiling != null)
			{
				piece.ceiling = new float[n];
				System.Array.Copy(line.ceiling, first, piece.ceiling, 0, n);
			}
			if (line.bore != null)
			{
				piece.bore = new bool[n];
				System.Array.Copy(line.bore, first, piece.bore, 0, n);
			}
			if (line.right != null)
			{
				piece.right = new float[n];
				piece.left = new float[n];
				System.Array.Copy(line.right, first, piece.right, 0, n);
				System.Array.Copy(line.left, first, piece.left, 0, n);
			}
			return piece;
		}

		/// The cells a segment, or its reach either side, touches: its ends and middle, moved out sideways too
		public static HashSet<int> Reached(WorldCells cells, Vector3 a, Vector3 b, float reach)
		{
			HashSet<int> found = new HashSet<int>();
			Vector3 along = b - a;
			Vector3 up = cells.Surface.Up((a + b) / 2);
			Vector3 side = along.sqrMagnitude > 1e-6f ? Vector3.Cross(up, along).normalized : Vector3.Cross(up, Vector3.right).normalized;
			Vector3 forward = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.Cross(side, up);
			foreach (Vector3 p in new[] { a, (a + b) / 2, b })
			{
				found.Add(cells.CellAt(p));
				found.Add(cells.CellAt(p + side * reach));
				found.Add(cells.CellAt(p - side * reach));
				// (a cutting can reach further than a cell is wide)
				found.Add(cells.CellAt(p + side * reach / 2));
				found.Add(cells.CellAt(p - side * reach / 2));
			}
			found.Add(cells.CellAt(a - forward * reach));
			found.Add(cells.CellAt(b + forward * reach));
			// Past a ring's wall there's no cell
			found.Remove(-1);
			return found;
		}

		/// The pads reaching each cell
		public List<PadEdit>[] PadsByCell(WorldCells cells)
		{
			List<PadEdit>[] byCell = new List<PadEdit>[cells.Count];
			foreach (PadEdit pad in Pads)
			{
				foreach (int c in Reached(cells, pad.centre, pad.centre, pad.radius))
				{
					(byCell[c] ??= new List<PadEdit>()).Add(pad);
				}
			}
			return byCell;
		}

		/// The most any edit cuts down or builds up, for reading: deepest cutting, highest bank (railways)
		public void Extremes(WorldHeights heights, out float deepest, out float highest, out float widestSides)
		{
			deepest = 0;
			highest = 0;
			widestSides = 0;
			foreach (LineEdit line in Lines)
			{
				if (!line.railway)
				{
					continue;
				}
				for (int i = 0; i < line.points.Length; i++)
				{
					if (float.IsNaN(line.height[i]))
					{
						continue;
					}
					float offset = line.height[i] - heights.HeightAt(line.points[i]);
					deepest = Mathf.Min(deepest, offset);
					highest = Mathf.Max(highest, offset);
					widestSides = Mathf.Max(widestSides, line.sides[i]);
				}
			}
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Lines.Length);
			foreach (LineEdit line in Lines)
			{
				writer.Write(line.railway);
				writer.Write(line.points.Length);
				writer.Write(line.bore != null);
				writer.Write(line.ceiling != null);
				writer.Write(line.right != null);
				for (int i = 0; i < line.points.Length; i++)
				{
					writer.Write(line.points[i].x);
					writer.Write(line.points[i].y);
					writer.Write(line.points[i].z);
					writer.Write(line.half[i]);
					writer.Write(line.sides[i]);
					writer.Write(line.height[i]);
					if (line.ceiling != null)
					{
						writer.Write(line.ceiling[i]);
					}
					if (line.bore != null)
					{
						writer.Write(line.bore[i]);
					}
					if (line.right != null)
					{
						writer.Write(line.right[i]);
						writer.Write(line.left[i]);
					}
				}
			}
			writer.Write(Pads.Length);
			foreach (PadEdit pad in Pads)
			{
				writer.Write(pad.centre.x);
				writer.Write(pad.centre.y);
				writer.Write(pad.centre.z);
				writer.Write(pad.radius);
				writer.Write(pad.height);
				writer.Write(pad.portal);
				writer.Write(pad.forward.x);
				writer.Write(pad.forward.y);
				writer.Write(pad.forward.z);
				writer.Write(pad.sides);
			}
			writer.Write(Steps.Length);
			for (int s = 0; s < Steps.Length; s++)
			{
				writer.Write(Steps[s]);
				writer.Write(Outlines[s].Length);
				foreach (Vector3 p in Outlines[s])
				{
					writer.Write(p.x);
					writer.Write(p.y);
					writer.Write(p.z);
				}
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldGroundEdits FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a ground edits file");
			}
			int version = reader.ReadInt32();
			if (version != Version && version != LastOneSided)
			{
				throw new InvalidDataException($"ground edits version {version}, expected {Version}: work them out again");
			}
			GroundEditSettings settings = JsonUtility.FromJson<GroundEditSettings>(reader.ReadString());
			LineEdit[] lines = new LineEdit[reader.ReadInt32()];
			for (int k = 0; k < lines.Length; k++)
			{
				LineEdit line = new LineEdit { railway = reader.ReadBoolean() };
				int n = reader.ReadInt32();
				line.points = new Vector3[n];
				line.half = new float[n];
				line.sides = new float[n];
				line.height = new float[n];
				line.bore = reader.ReadBoolean() ? new bool[n] : null;
				line.ceiling = reader.ReadBoolean() ? new float[n] : null;
				bool bySide = version >= TwoSidedFrom && reader.ReadBoolean();
				line.right = bySide ? new float[n] : null;
				line.left = bySide ? new float[n] : null;
				for (int i = 0; i < n; i++)
				{
					line.points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
					line.half[i] = reader.ReadSingle();
					line.sides[i] = reader.ReadSingle();
					line.height[i] = reader.ReadSingle();
					if (line.ceiling != null)
					{
						line.ceiling[i] = reader.ReadSingle();
					}
					if (line.bore != null)
					{
						line.bore[i] = reader.ReadBoolean();
					}
					if (bySide)
					{
						line.right[i] = reader.ReadSingle();
						line.left[i] = reader.ReadSingle();
					}
				}
				if (line.railway && !bySide)
				{
					line.right = line.sides;
					line.left = line.sides;
				}
				lines[k] = line;
			}
			PadEdit[] pads = new PadEdit[reader.ReadInt32()];
			for (int i = 0; i < pads.Length; i++)
			{
				pads[i] = new PadEdit
				{
					centre = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), radius = reader.ReadSingle(), height = reader.ReadSingle(), portal = reader.ReadBoolean(),
					forward = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), sides = reader.ReadSingle(),
				};
			}
			float[] steps = new float[reader.ReadInt32()];
			Vector3[][] outlines = new Vector3[steps.Length][];
			for (int s = 0; s < steps.Length; s++)
			{
				steps[s] = reader.ReadSingle();
				outlines[s] = new Vector3[reader.ReadInt32()];
				for (int i = 0; i < outlines[s].Length; i++)
				{
					outlines[s][i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
				}
			}
			return new WorldGroundEdits(settings, lines, pads, steps, outlines);
		}
	}
}
