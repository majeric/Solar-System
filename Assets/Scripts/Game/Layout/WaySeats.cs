using System.Collections.Generic;
using System.IO;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// One stretch of ground a way sits on: from a to b, level across, its height running from levelA to levelB, held
	/// half either side and blending back to the ground over sides; endA and endB say how fast it lets go past its ends
	/// (short at a crossing's end, where it is an abutment under the deck). a and b the same point: a round pad
	public struct WaySeat
	{
		public Vector3 a, b;
		public float half, sides, levelA, levelB, endA, endB;

		/// A crossing's approach, whose level the crossing itself sets: over any stretch of way overlapping it
		public bool firm;

		/// A tile's middle where the seat lies on a flat tile's plane rather than the planet's curve; zero: it follows the curve
		public Vector3 flatOn;

		/// A bridge's span between its abutments: no seat holds the ground here, so the river's bed, banks and water pass under it
		/// as the river made them (Majeric, 2026-11-05: "Why is there green grass under the bridge where the water should be?")
		public bool open;
	}

	/// The ground the ways sit on (Majeric, 2026-10-30: "this bridge doesn't join seamlessly to the path"): a way's
	/// approach to a crossing is level across and rises to the deck or the rails, as a road's formation does, and a way
	/// by a river stands clear of the water on its own bank instead of following the channel down. So the seam isn't
	/// matched in the meshes: the ground under the joint is laid out to be right, and every strip laid on it meets the
	/// deck by itself. Worked out from the cell plans, and made on the planet's height pass last, over every other edit
	public class WaySeats
	{
		private const int Magic = 0x53575049; // "IPWS"
		private const int Version = 4;

		/// How far a bridge's open span blends back to the seats past it, past its abutments' faces and its sides (m)
		private const float OpenEdge = 0.5f;

		/// How many bridges' spans the ways' seats had been filling, before they were opened (Work; not saved)
		public int Filled;

		/// How far a seat runs past the way's edges before it starts to blend back (m), and how far it blends
		private const float Shoulder = 1, Blend = 3;

		/// A way's top stands at least this far over a river's water (m)
		public const float Freeboard = 0.5f;

		/// An approach's shortest length (m), and its steepest grade (1 in this)
		private const float Approach = 6, Grade = 6;

		/// How far a seat runs past the stretch of way it is under (m)
		private const float PastEnds = 2;

		/// How sharply a seat stops under a crossing's end (m)
		private const float Abutment = 1;

		/// A tile's ground blends back over at least this, at most that (m), in these steps: as short as keeps the blend's
		/// lean off the ground's own under BankLean (1 in 5). A short blend read as a crop circle from above and, on a
		/// crossing's narrow seats, as a black bank and a bright one (Majeric's step 2 renders, 2026-10-31)
		private const float ShortestBlend = 10, LongestBlend = 48, BlendStep = 4, BankLean = 0.2f;

		/// How much a metre of another edit (a railway's bank, a river's channel, a terrace) makes a tile's blend give way to
		/// it, so a long blend doesn't lift what those built. Never its full hold: a tile's own ground stays level
		private const float GiveWay = 8;

		/// A chunk of a way by a river, in the way's own 2 m steps
		private const int ChunkSteps = 3;

		public readonly WaySeat[] Seats;

		public WaySeats(WaySeat[] seats)
		{
			Seats = seats;
		}

		/// How far a seat holds a point on the base surface (0 to 1), and its level there
		public static float Hold(in WaySeat seat, Vector3 point, out float level)
		{
			Vector3 ab = seat.b - seat.a;
			float length = ab.magnitude;
			Vector3 ap = point - seat.a;
			if (length < 0.01f)
			{
				level = seat.levelA + Rise(seat, point);
				return Mathf.SmoothStep(0, 1, 1 - Mathf.Clamp01((ap.magnitude - seat.half) / Mathf.Max(0.01f, seat.sides)));
			}
			float along = Vector3.Dot(ap, ab) / length;
			float across = Mathf.Sqrt(Mathf.Max(0, ap.sqrMagnitude - along * along));
			float past = along < 0 ? -along / Mathf.Max(0.01f, seat.endA) : along > length ? (along - length) / Mathf.Max(0.01f, seat.endB) : 0;
			float side = 1 - Mathf.Clamp01((across - seat.half) / Mathf.Max(0.01f, seat.sides));
			level = Mathf.Lerp(seat.levelA, seat.levelB, along / length) + Rise(seat, point);
			return Mathf.SmoothStep(0, 1, side * (1 - Mathf.Clamp01(past)));
		}

		/// How far a tile's flat plane stands over the planet's curve at a point: 3 cm at 20 m, which would show at a socket
		private static float Rise(in WaySeat seat, Vector3 point) => seat.flatOn == Vector3.zero ? 0 : (point - seat.flatOn).sqrMagnitude / (2 * point.magnitude);

		/// A point's height with the seats reaching it, over what the other edits made of the ground (natural: the ground
		/// before them). Where seats overlap they blend by how far each holds, a crossing's approach over the rest and the
		/// highest of those over the lower (each was worked out from one cell's plan, which may not hold the river next
		/// door), smoothly, so no step shows. Tiles' seats then pull on the result, each by hold / (1 - hold) against the ground's
		/// one: alone that is plain Lerp by its hold; together any order gives the same, with no ring where two long blends
		/// overlap, and a tile's own ground, holding fully, wins outright
		public static float Apply(Vector3 point, float height, float natural, List<WaySeat> seats)
		{
			float most = 0, weight = 0, sum = 0, first = float.NaN, tilePull = 0, tileSum = 0, open = 0;
			float moved = Mathf.Min(1, Mathf.Abs(height - natural));
			float edited = height;
			foreach (WaySeat seat in seats)
			{
				float hold = Hold(seat, point, out float level);
				if (seat.open)
				{
					open = Mathf.Max(open, hold);
				}
				else if (hold > 0 && seat.flatOn != Vector3.zero)
				{
					hold = Mathf.Pow(hold, 1 + GiveWay * moved);
					float tile = hold / Mathf.Max(FullHold, 1 - hold);
					tilePull += tile;
					tileSum += tile * level;
				}
				else if (hold > 0)
				{
					first = float.IsNaN(first) ? level : first;
					float pull = hold * Mathf.Exp(Mathf.Clamp(level - first, -6, 6) * 2) * (seat.firm ? Firm : 1);
					most = Mathf.Max(most, hold);
					weight += pull;
					sum += pull * level;
				}
			}
			height = most > 0 ? Mathf.Lerp(height, sum / weight, most) : height;
			height = tilePull > 0 ? (height + tileSum) / (1 + tilePull) : height;
			// (under a bridge's span the ground is the river's, whatever reached it)
			return Mathf.Lerp(height, edited, open);
		}

		/// How much more a crossing's approach counts than a stretch of way
		private const float Firm = 1e8f;

		/// As near to holding fully as a tile's pull counts
		private const float FullHold = 1e-6f;

		/// The seats reaching each cell
		private const int RoundSamples = 24;

		public List<WaySeat>[] ByCell(WorldCells cells)
		{
			List<WaySeat>[] byCell = new List<WaySeat>[cells.Count];
			foreach (WaySeat seat in Seats)
			{
				float reach = seat.half + seat.sides + Mathf.Max(seat.endA, seat.endB);
				HashSet<int> reached = WorldGroundEdits.Reached(cells, seat.a, seat.b, reach);
				if (seat.a == seat.b)
				{
					// A round seat: a corner of a cell can poke in between the few points Reached tries
					Vector3 up = cells.Surface.Up(seat.a), right = Vector3.Cross(up, Vector3.up).normalized, forward = Vector3.Cross(right, up);
					for (int i = 0; i < RoundSamples; i++)
					{
						float angle = i * 2 * Mathf.PI / RoundSamples;
						Vector3 outward = right * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
						reached.Add(cells.CellAt(seat.a + outward * seat.half));
						reached.Add(cells.CellAt(seat.a + outward * reach));
					}
				}
				foreach (int c in reached)
				{
					(byCell[c] ??= new List<WaySeat>()).Add(seat);
				}
			}
			return byCell;
		}

		/// The seats of every way in the plans: each crossing's two approaches, and whatever stretches of way and junction
		/// patches lie on a river's banks
		public static WaySeats Work(CellPack.Reader reader, WorldHeights heights)
		{
			List<WaySeat> seats = new List<WaySeat>();
			// (kept apart by kind: a stretch of way whose middle fell on a bridge's middle took the bridge's key, and the bridge was
			// left without its approaches or its open span)
			HashSet<Vector3Int> done = new HashSet<Vector3Int>(), crossed = new HashSet<Vector3Int>();
			Dictionary<int, CellPlan> read = new Dictionary<int, CellPlan>();
			bool Fresh(Vector3 a, Vector3 b) => done.Add(Vector3Int.RoundToInt((a + b) * 2));
			bool FreshCrossing(Vector3 a, Vector3 b) => crossed.Add(Vector3Int.RoundToInt((a + b) * 2));
			for (int c = 0; c < reader.Count; c++)
			{
				LayoutEdges.Prepared prepared = LayoutEdges.Prepare(reader, c);
				CellPlan plan = prepared.plan;
				ISurface surface = plan.surface;
				float radius = surface.Level(plan.seed);
				List<Vector3> d = prepared.directions;
				foreach (CellTile tile in plan.tiles)
				{
					if (tile.own)
					{
						TileSeats(surface, tile, seats, heights);
					}
				}

				// Whether a river reaches a point, and its highest water there. The neighbours' plans are asked too: a way on a
				// cell's edge can be in one plan and the river beside it only in the next, and it was laid down in the channel
				bool RiverBy(Vector3 p, float beyond, out float water)
				{
					water = float.NaN;
					if (WayCrossings.RiverAt(plan, plan.ToLocal(p), beyond, out float level))
					{
						water = level;
					}
					foreach (int n in plan.neighbours)
					{
						if (n < 0)
						{
							continue;
						}
						if (!read.TryGetValue(n, out CellPlan next))
						{
							read[n] = next = reader.Read(n);
						}
						if (WayCrossings.RiverAt(next, next.ToLocal(p), beyond, out level) && !(level <= water))
						{
							water = level;
						}
					}
					return !float.IsNaN(water);
				}

				// The ground a point of a way wants: its own, or clear of the river's water
				float Level(Vector3 p, float beyond = Shoulder + Blend + Approach)
				{
					float natural = heights.HeightAt(p);
					return RiverBy(p, beyond, out float water) ? Mathf.Max(natural, water + Freeboard) : natural;
				}

				for (int i = 0; i < prepared.crossings.Count; i++)
				{
					(string _, LaneCrossing kind, int from, int count, float width, float track) = prepared.crossings[i];
					(Vector3 start, Vector3 end, float _) = prepared.crossingWays[i];
					// (an approach stands clear of the water all round it, a bend of the river beside it too)
					float clear = width / 2 + Shoulder + Blend + Approach;
					Vector3 first = surface.At(d[from], radius), last = surface.At(d[from + count - 1], radius);
					float half = width / 2 + Shoulder;
					if (!FreshCrossing(first, last))
					{
						continue;
					}
					foreach ((Vector3 at, Vector3 toward) in new[] { (first, start), (last, end) })
					{
						// A level crossing's approach comes up to the top of its panels, flush with the rails; a bridge's to
						// its deck, over the bank
						float level = kind == LaneCrossing.LevelCrossing && !float.IsNaN(track) ? track + LayoutEdges.PanelHeight - LayoutEdges.GroundToTop : Level(at, clear);
						Vector3 outward = toward - at;
						float room = outward.magnitude;
						Vector3 along = room > 0.01f ? outward / room : Vector3.zero;
						float length = Mathf.Min(room, Mathf.Max(Approach, Mathf.Abs(level - Level(at)) * Grade));
						Vector3 tail = at + along * length;
						float tailLevel = Level(tail, clear);
						float sides = Mathf.Max(Blend, Mathf.Abs(level - tailLevel) * 2);
						seats.Add(new WaySeat { a = at, b = tail, half = half, sides = sides, levelA = level, levelB = tailLevel, endA = Abutment, endB = sides, firm = true });
					}
					// A bridge's span between its abutments' faces open, as wide as any seat beside it reaches, so the river passes
					// under it as a viaduct's does
					if (kind == LaneCrossing.LaneBridge || kind == LaneCrossing.Ford)
					{
						Vector3 span = last - first;
						float length = span.magnitude;
						if (length > 2 * BridgeKit.AbutmentLength + 1)
						{
							Vector3 along = span / length;
							seats.Add(new WaySeat
							{
								a = first + along * BridgeKit.AbutmentLength, b = last - along * BridgeKit.AbutmentLength, half = half + Blend, sides = OpenEdge,
								endA = OpenEdge, endB = OpenEdge, open = true,
							});
						}
					}
				}

				for (int p = 0; p < prepared.pieces.Count; p++)
				{
					(string what, EdgeKind kind, int from, int n, float _) = prepared.pieces[p];
					if (kind != EdgeKind.Lane || what == "" || what.StartsWith("Verge"))
					{
						continue;
					}
					if (what.Contains("unction"))
					{
						Vector3 hub = surface.At(d[from], radius);
						if (!RiverBy(hub, Shoulder + Blend + 6, out float _) || !Fresh(hub, hub))
						{
							continue;
						}
						float reach = 0;
						for (int i = 1; i < n; i++)
						{
							reach = Mathf.Max(reach, (surface.At(d[from + i], radius) - hub).magnitude);
						}
						seats.Add(new WaySeat { a = hub, b = hub, half = reach + Shoulder, sides = Blend, levelA = Level(hub), levelB = Level(hub), endA = Blend, endB = Blend });
						continue;
					}
					// The middle line is the second of a way's three; its half the first's distance from that
					int middle = prepared.pieces[p + 1].from;
					float half = (d[from] - d[middle]).magnitude * surface.FootScale(radius) + LayoutEdges.VergeWidth + Shoulder;
					for (int i = 0; i < n - 1; i += ChunkSteps)
					{
						int j = Mathf.Min(i + ChunkSteps, n - 1);
						Vector3 a = surface.At(d[middle + i], radius), b = surface.At(d[middle + j], radius);
						Vector3 along = (b - a).normalized;
						if (RiverBy((a + b) / 2, half + Blend + (a - b).magnitude / 2, out float _) && Fresh(a, b))
						{
							// (the stretch's own ends a little further: its edges run past its middle where it meets a patch on the slant)
							float levelA = Level(a), levelB = Level(b);
							seats.Add(new WaySeat
							{
								a = i == 0 ? a - along * PastEnds : a, b = j == n - 1 ? b + along * PastEnds : b, half = half, sides = Blend, levelA = levelA, levelB = levelB, endA = Blend, endB = Blend,
							});
						}
					}
				}
			}
			OnApproaches(seats);
			return new WaySeats(seats.ToArray()) { Filled = CountFilled(seats) };
		}

		/// How many bridges' spans other seats hold somewhere along their middles (more than half): the channels they were filling
		private static int CountFilled(List<WaySeat> seats)
		{
			int filled = 0;
			foreach (WaySeat span in seats)
			{
				if (!span.open)
				{
					continue;
				}
				bool held = false;
				for (int i = 0; i <= 8 && !held; i++)
				{
					Vector3 p = Vector3.Lerp(span.a, span.b, i / 8f);
					foreach (WaySeat seat in seats)
					{
						if (!seat.open && (seat.a - p).sqrMagnitude < 2500 && Hold(seat, p, out float _) > 0.5f)
						{
							held = true;
							break;
						}
					}
				}
				filled += held ? 1 : 0;
			}
			return filled;
		}

		/// A way's seat or a junction's lying on a crossing's approach takes the approach's level there, so a walk on its raised
		/// bank and the junction where it meets the street come up or down the approach's ramp with it, rather than the ground
		/// stepping between their two levels
		private static void OnApproaches(List<WaySeat> seats)
		{
			List<WaySeat> approaches = new List<WaySeat>();
			foreach (WaySeat seat in seats)
			{
				if (seat.firm && seat.flatOn == Vector3.zero && seat.a != seat.b)
				{
					approaches.Add(seat);
				}
			}
			float On(Vector3 p, float level)
			{
				float nearest = float.MaxValue;
				foreach (WaySeat approach in approaches)
				{
					Vector3 ab = approach.b - approach.a;
					float t = Mathf.Clamp01(Vector3.Dot(p - approach.a, ab) / ab.sqrMagnitude);
					float distance = (approach.a + ab * t - p).magnitude;
					if (distance <= approach.half + Blend && distance < nearest)
					{
						nearest = distance;
						level = Mathf.Lerp(approach.levelA, approach.levelB, t);
					}
				}
				return level;
			}
			for (int i = 0; i < seats.Count; i++)
			{
				WaySeat seat = seats[i];
				if (seat.firm || seat.open)
				{
					continue;
				}
				seat.levelA = On(seat.a, seat.levelA);
				seat.levelB = On(seat.b, seat.levelB);
				seats[i] = seat;
			}
		}

		/// The ground a join tile stands on (docs/world-plan.md, "Paths and where they meet"), level on its plane, blending outward, over everything else
		/// there: all of it for a tile on open ground; a crossing's two approaches, whatever it crosses left alone
		private static void TileSeats(ISurface surface, CellTile tile, List<WaySeat> seats, WorldHeights heights)
		{
			TileDefinition kind = TileKit.All[tile.kind];
			TileShape shape = kind.Shape;
			float radius = shape.Radius;
			if (kind == TileKit.Ford)
			{
				FordSeats(surface, tile, seats, heights);
				return;
			}
			if (kind.Channel == null)
			{
				List<(Vector3 from, Vector3 outward)> rim = new List<(Vector3, Vector3)>();
				Vector3 right = Vector3.Cross(surface.Up(tile.at), tile.forward);
				for (int i = 0; i < 16; i++)
				{
					float angle = i * 22.5f * Mathf.Deg2Rad;
					Vector3 outward = tile.forward * Mathf.Cos(angle) + right * Mathf.Sin(angle);
					rim.Add((tile.at + outward * (radius + Shoulder), outward));
				}
				float sides = BlendFor(tile.level, rim, heights);
				seats.Add(new WaySeat { a = tile.at, b = tile.at, half = radius + Shoulder, sides = sides, levelA = tile.level, levelB = tile.level, endA = sides, endB = sides, firm = true, flatOn = tile.at });
				return;
			}
			float from = kind == TileKit.LaneBridge ? TileKit.BridgeDeck / 2 : TileKit.CrossingPanels / 2;
			foreach (float way in new[] { 1f, -1f })
			{
				Vector3 a = surface.At(surface.Foot(tile.at + tile.forward * (way * from)), surface.Level(tile.at)), b = surface.At(surface.Foot(tile.at + tile.forward * (way * shape.Apothem)), surface.Level(tile.at));
				Vector3 across = Vector3.Cross(surface.Up(tile.at), tile.forward), past = tile.forward * way;
				float half = Socket.Lane.HalfWidth + Shoulder;
				float sides = BlendFor(tile.level, new List<(Vector3, Vector3)> { (a + across * half, across), (a - across * half, -across), (b + across * half, across), (b - across * half, -across), (b, past) }, heights);
				seats.Add(new WaySeat { a = a, b = b, half = Socket.Lane.HalfWidth + Shoulder, sides = sides, levelA = tile.level, levelB = tile.level, endA = Abutment, endB = sides, firm = true, flatOn = tile.at });
			}
		}

		/// A ford's ground: level from each socket to the top of its ramp, down the ramp to the causeway's level, and level across
		/// the stream's bed, which it raises to the causeway (TileKit.Causeway); the channel's sides blend down to its bed beside it
		private static void FordSeats(ISurface surface, CellTile tile, List<WaySeat> seats, WorldHeights heights)
		{
			float half = Socket.Lane.HalfWidth + Shoulder, low = tile.level - tile.depth;
			Vector3 Along(float s) => surface.At(surface.Foot(tile.at + tile.forward * s), surface.Level(tile.at));
			seats.Add(new WaySeat { a = Along(-TileKit.Causeway), b = Along(TileKit.Causeway), half = half, sides = Blend, levelA = low, levelB = low, endA = Abutment, endB = Abutment, firm = true, flatOn = tile.at });
			Vector3 across = Vector3.Cross(surface.Up(tile.at), tile.forward);
			foreach (float way in new[] { 1f, -1f })
			{
				Vector3 foot = Along(way * TileKit.Causeway), top = Along(way * TileKit.FordRampTop), end = Along(way * TileKit.Ford.Shape.Apothem);
				seats.Add(new WaySeat { a = foot, b = top, half = half, sides = Blend, levelA = low, levelB = tile.level, endA = Abutment, endB = Abutment, firm = true, flatOn = tile.at });
				float sides = BlendFor(tile.level, new List<(Vector3, Vector3)> { (top + across * half, across), (top - across * half, -across), (end + across * half, across), (end - across * half, -across), (end, tile.forward * way) }, heights);
				seats.Add(new WaySeat { a = top, b = end, half = half, sides = sides, levelA = tile.level, levelB = tile.level, endA = Abutment, endB = sides, firm = true, flatOn = tile.at });
			}
		}

		/// The shortest blend from a level out to the ground along these lines that leans no more than BankLean off the
		/// ground's own lean anywhere, as Hold's smooth step shapes it; the longest there is if none does
		private static float BlendFor(float level, List<(Vector3 from, Vector3 outward)> lines, WorldHeights heights)
		{
			for (float blend = ShortestBlend; blend < LongestBlend; blend += BlendStep)
			{
				if (LeansWithin(level, lines, blend, heights))
				{
					return blend;
				}
			}
			return LongestBlend;
		}

		private static bool LeansWithin(float level, List<(Vector3 from, Vector3 outward)> lines, float blend, WorldHeights heights)
		{
			const int Samples = 12;
			float step = blend / Samples;
			foreach ((Vector3 from, Vector3 outward) in lines)
			{
				float was = 0;
				for (int i = 0; i <= Samples; i++)
				{
					float t = i / (float)Samples;
					// How far the blend stands off the ground here: its lean is how fast that changes
					float off = (level - heights.HeightAt(from + outward * (t * blend))) * (1 - Mathf.SmoothStep(0, 1, t));
					if (i > 0 && Mathf.Abs(off - was) > BankLean * step)
					{
						return false;
					}
					was = off;
				}
			}
			return true;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(Seats.Length);
			foreach (WaySeat seat in Seats)
			{
				foreach (Vector3 p in new[] { seat.a, seat.b })
				{
					writer.Write(p.x);
					writer.Write(p.y);
					writer.Write(p.z);
				}
				foreach (float f in new[] { seat.half, seat.sides, seat.levelA, seat.levelB, seat.endA, seat.endB })
				{
					writer.Write(f);
				}
				writer.Write(seat.firm);
				writer.Write(seat.flatOn.x);
				writer.Write(seat.flatOn.y);
				writer.Write(seat.flatOn.z);
				writer.Write(seat.open);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WaySeats FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			int version = reader.ReadInt32() == Magic ? reader.ReadInt32() : -1;
			if (version != Version && version != 3)
			{
				throw new InvalidDataException("not a way seats file of this version: bake the cell plans again");
			}
			WaySeat[] seats = new WaySeat[reader.ReadInt32()];
			for (int i = 0; i < seats.Length; i++)
			{
				seats[i] = new WaySeat
				{
					a = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), b = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
					half = reader.ReadSingle(), sides = reader.ReadSingle(), levelA = reader.ReadSingle(), levelB = reader.ReadSingle(), endA = reader.ReadSingle(), endB = reader.ReadSingle(),
					firm = reader.ReadBoolean(), flatOn = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
					open = version >= 4 && reader.ReadBoolean(),
				};
			}
			return new WaySeats(seats);
		}
	}
}
