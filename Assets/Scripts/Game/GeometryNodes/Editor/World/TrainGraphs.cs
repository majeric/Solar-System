using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// A passenger train you can board (Majeric, 2026-10-24: "build a train model that you can actually get inside"):
	/// a driving car with a cab at each end of the train and a middle car, each 20 m long, joined by walk-through
	/// gangways. Same length, width and floor height as the closed train in RailGraphs, so it fits the track, the
	/// station platform (floor and platform are both 0.95 m up) and the tunnels.
	///
	/// Built in the train's frame: centred on the origin, nose to +z, track centre on x = 0, rail top at y = 0. Each car
	/// is built in its own frame (x across, y up, z along, the cab end at +z) and placed, so the rear car is the front
	/// car turned about. The pieces the game needs are named: sliding doors ("Front Car Door Right 1"), seat anchors
	/// ("Middle Car Seat 3"), cab anchors ("Front Cab Control", "Front Cab Seat"), box colliders by what they are, and
	/// two real cabin lights a car. Materials by slot as in RailGraphs: 0 plain, 1 dappled plants, 3 glass, 4 lamp,
	/// 5 cyan strip.
	public static class TrainGraphs
	{
		public const string GraphName = "Rail Train Walk-in";

		public const float CarLength = 20f, CarPitch = 21f, NoseEnd = 12.6f;
		public const float FloorTop = 0.95f, OuterX = 1.45f, InnerX = 1.30f, CeilingY = 3.10f, DoorHalf = 0.70f, DoorTop = 3.05f, DoorTravel = 1.55f;

		private const float SlabBottom = 0.62f, SlabTop = 0.93f, SillTop = 1.30f, WindowTop = 2.80f, WallTop = 3.30f, CabFront = 10.6f;
		private static readonly Color Underframe = new(0.40f, 0.42f, 0.45f);
		private static readonly Color Deck = new(0.66f, 0.54f, 0.40f);
		private static readonly Color SeatCloth = new(0.27f, 0.52f, 0.50f);
		private static readonly Color RoofPlants = new(0.36f, 0.58f, 0.26f);
		private static readonly Color WindowGlass = new(0.25f, 0.52f, 0.78f, 0.30f);
		private static readonly Color LeafGlass = new(0.20f, 0.45f, 0.70f, 0.38f);
		private static readonly int[] Sides = { 1, -1 };

		[MenuItem("Tools/Geometry Nodes/Create Walk-in Train")]
		private static void Menu() => Debug.Log($"Made {Create().name} in {RailGraphs.Folder}");

		/// Makes (or remakes, keeping its asset id) the walk-in train; save false builds it in memory only
		public static GeometryGraph Create(bool save = true)
		{
			if (save)
			{
				EnsureFolder(RailGraphs.Folder);
			}
			GeometryGraph graph = Make(RailGraphs.Folder, GraphName, TrainGraph, save);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return graph;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Boxes as data

		private enum Shape
		{
			Box,
			Pole,
			Blob,
		}

		/// A box (or a pole standing in one, or a blob filling one) by its extents, with a colour; what the colliders
		/// use too. Tilt turns it about x.
		private readonly struct Bx
		{
			public readonly float X0, X1, Y0, Y1, Z0, Z1, Tilt;
			public readonly Color Colour;
			public readonly string Name;
			public readonly Shape Kind;

			public Bx(float x0, float x1, float y0, float y1, float z0, float z1, Color colour, string name = null, float tilt = 0f, Shape kind = Shape.Box)
			{
				X0 = Mathf.Min(x0, x1);
				X1 = Mathf.Max(x0, x1);
				Y0 = Mathf.Min(y0, y1);
				Y1 = Mathf.Max(y0, y1);
				Z0 = Mathf.Min(z0, z1);
				Z1 = Mathf.Max(z0, z1);
				Colour = colour;
				Name = name;
				Tilt = tilt;
				Kind = kind;
			}

			public Vector3 Size => new(X1 - X0, Y1 - Y0, Z1 - Z0);
			public Vector3 Centre => new((X0 + X1) / 2, (Y0 + Y1) / 2, (Z0 + Z1) / 2);
		}

		/// A box on one side of the car: s is 1 (right) or -1, xa to xb measured outwards from the centre line
		private static Bx Sd(int s, float xa, float xb, float y0, float y1, float z0, float z1, Color colour, string name = null, float tilt = 0f, Shape kind = Shape.Box) =>
			new(s * xa, s * xb, y0, y1, z0, z1, colour, name, tilt, kind);

		/// How much a drawn box grows each way (m): boxes laid edge to edge (sill to pier to header) shared edges with four
		/// faces, which isn't a solid; grown a hair they overlap instead (Majeric, 2026-11-03: manifold models)
		private const float Grow = 0.001f;

		private static GraphBuilder.NodeRef Solid(GraphBuilder p, Bx s)
		{
			GraphBuilder.NodeRef shape = s.Kind switch
			{
				Shape.Pole => Cyl(p, 6, (s.X1 - s.X0) / 2f, s.Y1 - s.Y0),
				Shape.Blob => Ico(p, 1f, 1),
				_ => Box(p, s.Size + 2 * Grow * Vector3.one),
			};
			Vector3? scale = s.Kind == Shape.Blob ? s.Size / 2f : null;
			Vector3? turn = Mathf.Abs(s.Tilt) > 0.001f ? new Vector3(s.Tilt, 0, 0) : null;
			return Paint(p, Move(p, shape, s.Centre, scale, turn), s.Colour);
		}

		private static GraphBuilder.NodeRef Collider(GraphBuilder p, Bx s)
		{
			GraphBuilder.NodeRef box = Move(p, Box(p, s.Size), s.Centre);
			return p.Node("Geometry/Box Collider").Set("Name", s.Name ?? "Train Collider").From(box, Out(box), "Geometry");
		}

		/// Boxes that share a material slot, as a named group; more than a screenful is split into named groups inside
		private static GraphBuilder.NodeRef Cluster(GraphBuilder b, string name, List<Bx> specs, int slot = 0) => Chunks(b, name, Separated(specs, slot), slot, false);

		/// The boxes drawn so far in each frame being built (a car, a door's leaf, a gangway: each has its own measures),
		/// innermost last, with how each is drawn
		private static readonly Stack<(List<Bx> Boxes, List<int> Looks)> Frames = new Stack<(List<Bx>, List<int>)>();

		/// Builds something whose boxes share one frame, so that none of them is drawn with a face in another's
		private static T InFrame<T>(System.Func<T> build)
		{
			Frames.Push((new List<Bx>(), new List<int>()));
			try
			{
				return build();
			}
			finally
			{
				Frames.Pop();
			}
		}

		/// A cluster's boxes after BoxSeparation against one another and every box already drawn in the frame: where a
		/// face of one lies in a face of an earlier one of another colour, facing the same way, it is pulled inside.
		/// Poles, blobs and tilted boxes are left as they are and yielded to by nothing. Outside a frame, nothing is changed
		private static List<Bx> Separated(List<Bx> specs, int slot)
		{
			if (Frames.Count == 0)
			{
				return specs;
			}

			(List<Bx> drawn, List<int> looks) = Frames.Peek();
			List<int> plain = new List<int>();
			for (int i = 0; i < specs.Count; i++)
			{
				if (specs[i].Kind == Shape.Box && specs[i].Tilt == 0)
				{
					plain.Add(i);
				}
			}

			int settled = drawn.Count, count = settled + plain.Count;
			Vector3[] min = new Vector3[count], max = new Vector3[count];
			int[] look = new int[count];
			for (int i = 0; i < count; i++)
			{
				Bx box = i < settled ? drawn[i] : specs[plain[i - settled]];
				min[i] = new Vector3(box.X0, box.Y0, box.Z0);
				max[i] = new Vector3(box.X1, box.Y1, box.Z1);
				look[i] = i < settled ? looks[i] : (box.Colour, slot).GetHashCode() | 1;
			}

			bool[] moved = global::GeometryNodes.BoxSeparation.Apply(min, max, look, global::GeometryNodes.BoxSeparation.Inset, null, settled);
			List<Bx> result = new List<Bx>(specs);
			for (int i = settled; i < count; i++)
			{
				int at = plain[i - settled];
				if (moved[i])
				{
					result[at] = new Bx(min[i].x, max[i].x, min[i].y, max[i].y, min[i].z, max[i].z, specs[at].Colour, specs[at].Name);
				}

				drawn.Add(result[at]);
				looks.Add(look[i]);
			}

			return result;
		}

		/// Box colliders for the boxes, not drawn
		private static GraphBuilder.NodeRef Colliders(GraphBuilder b, string name, List<Bx> specs) => Chunks(b, name, specs, 0, true);

		private static GraphBuilder.NodeRef Chunks(GraphBuilder b, string name, List<Bx> specs, int slot, bool colliders)
		{
			int leaf = colliders ? 6 : 6;
			if (specs.Count <= leaf)
			{
				return Part(b, name, p =>
				{
					GraphBuilder.NodeRef joined = Join(p, specs.Select(s => colliders ? Collider(p, s) : Solid(p, s)).ToArray());
					if (colliders)
					{
						return p.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true).From(joined, "Geometry", "Geometry").Label("Collider only");
					}
					return slot != 0 ? Slot(p, joined, slot) : joined;
				});
			}

			int groups = Mathf.Min(6, Mathf.CeilToInt(specs.Count / (float)leaf));
			int per = Mathf.CeilToInt(specs.Count / (float)groups);
			return Part(b, name, p =>
			{
				List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
				for (int i = 0; i * per < specs.Count; i++)
				{
					parts.Add(Chunks(p, $"{name} {(char)('A' + i)}", specs.Skip(i * per).Take(per).ToList(), slot, colliders));
				}
				return Join(p, parts.ToArray());
			});
		}

		/// Named anchors, chained on an empty geometry: (name, position, turn about y)
		private static GraphBuilder.NodeRef Anchors(GraphBuilder b, string name, List<(string Name, Vector3 At, float Yaw)> anchors)
		{
			if (anchors.Count > 18)
			{
				return Part(b, name, p => Join(p, Enumerable.Range(0, (anchors.Count + 17) / 18).Select(i => Anchors(p, $"{name} {(char)('A' + i)}", anchors.Skip(i * 18).Take(18).ToList())).ToArray()));
			}

			return Part(b, name, p =>
			{
				GraphBuilder.NodeRef chain = p.Node("Geometry/Join Geometry").Label("Nothing yet");
				foreach ((string anchor, Vector3 at, float yaw) in anchors)
				{
					chain = p.Node("Geometry/Anchor").Set("Name", anchor).Set("Translation", at).Set("Rotation", new Vector3(0, yaw, 0)).From(chain, Out(chain), "Geometry").Label(anchor);
				}
				return chain;
			});
		}

		// ------------------------------------------------------------------------------------------------------------
		// The cars

		/// What differs between the driving car and the middle car; z along the car, the cab at +z
		private sealed class CarPlan
		{
			public string Name;
			public bool Cab;
			public bool Rear;
			public float[] Doors;
			public (float From, float To)[] Windows;
			public float[] Bays;
			public float[] Ends;
			public float[] Lights;

			public float FloorEnd => Cab ? CabFront : 10f;
			public float RoofEnd => Cab ? 10.35f : 10f;

			/// The span of wall between the door openings, door by door
			public List<(float From, float To)> Solids()
			{
				List<(float, float)> solids = new List<(float, float)>();
				float cursor = -10f;
				foreach (float d in Doors.OrderBy(d => d))
				{
					solids.Add((cursor, d - DoorHalf));
					cursor = d + DoorHalf;
				}
				solids.Add((cursor, 10f));
				return solids;
			}

			/// "Right" and "Left" as seen along the whole train, whichever way the car is turned
			public string SideName(int s) => (s > 0) != Rear ? "Right" : "Left";
		}

		private static CarPlan DrivingPlan(string name, bool rear) => new()
		{
			Name = name, Cab = true, Rear = rear,
			Doors = new[] { -4.6f, 2.4f },
			Windows = new[] { (-8.55f, -6.65f), (-2.05f, -0.15f), (3.6f, 5.5f), (6.7f, 9.95f) },
			Bays = new[] { -7.6f, -1.1f },
			Ends = new[] { -10f },
			Lights = new[] { -4.6f, 3.2f },
		};

		private static CarPlan MiddlePlan() => new()
		{
			Name = "Middle Car", Cab = false, Rear = false,
			Doors = new[] { -4.2f, 4.2f },
			Windows = new[] { (-8.35f, -6.45f), (-2.55f, -0.65f), (0.65f, 2.55f), (6.45f, 8.35f) },
			Bays = new[] { -7.4f, -1.6f, 1.6f, 7.4f },
			Ends = new[] { -10f, 10f },
			Lights = new[] { -4.2f, 4.2f },
		};

		private static void TrainGraph(GraphBuilder b)
		{
			Param(b, "Doors Open", ValueKind.Float, 0f, "0 shuts the sliding doors, 1 slides them fully open (1.55 m along the car)", 0, 1, true);
			GraphBuilder.NodeRef front = Car(b, DrivingPlan("Front Car", false), new Vector3(0, 0, CarPitch), 0);
			GraphBuilder.NodeRef middle = Car(b, MiddlePlan(), Vector3.zero, 0);
			GraphBuilder.NodeRef rear = Car(b, DrivingPlan("Rear Car", true), new Vector3(0, 0, -CarPitch), 180);
			GraphBuilder.NodeRef gangways = Part(b, "Gangways", p =>
			{
				GraphBuilder.NodeRef one = Gangway(p);
				return Join(p, Move(p, one, new Vector3(0, 0, CarPitch / 2)), Move(p, one, new Vector3(0, 0, -CarPitch / 2)));
			});
			GraphBuilder.NodeRef pantograph = Part(b, "Pantograph", Pantograph);
			b.Output(Join(b, front, middle, rear, gangways, pantograph), "Geometry");
		}

		/// One whole car placed on the track: its body and its fittings (the named doors, anchors and lights)
		private static GraphBuilder.NodeRef Car(GraphBuilder b, CarPlan plan, Vector3 at, float turn)
		{
			GraphBuilder.NodeRef car = InFrame(() => Part(b, plan.Name, p => Join(p, Body(p, plan), Fittings(p, plan))));
			return Move(b, car, at, null, new Vector3(0, turn, 0)).Label(plan.Name + " in place");
		}

		private static GraphBuilder.NodeRef Body(GraphBuilder b, CarPlan plan) => Part(b, "Body", p =>
			Join(p, Part(p, "Shell", q => Shell(q, plan)), Part(p, "Interior", q => Interior(q, plan)), plan.Cab ? Part(p, "Cab", q => Cab(q, plan)) : p.Node("Geometry/Join Geometry").Label("No cab"),
				Part(p, "Running Gear", RunningGear), Part(p, "Colliders", q => CarColliders(q, plan))));

		// ------------------------------------------------------------------------------------------------------------
		// Shell

		private static GraphBuilder.NodeRef Shell(GraphBuilder b, CarPlan plan) =>
			Join(b, Part(b, "Floor", p => Join(p, Cluster(p, "Slab", FloorSlab(plan)), Cluster(p, "Deck", FloorDeck(plan)))),
				Part(b, "Side Walls", p => Join(p, Cluster(p, "Sills", WallSills(plan)), Cluster(p, "Headers", WallHeaders(plan)), Cluster(p, "Piers", WallPiers(plan)),
					Cluster(p, "Dado", WallDado(plan)), Cluster(p, "Cyan Stripe", WallStripe(plan), RailGraphs.CyanSlot), Cluster(p, "Window Glass", WallGlass(plan), RailGraphs.GlassSlot))),
				Part(b, "Roof", p => Join(p, Cluster(p, "Ceiling and Eaves", RoofBody(plan)), Cluster(p, "Solar Panels", RoofSolar(plan)), Cluster(p, "Planted Strips", RoofGreen(plan), 1))),
				Part(b, "End Walls", p => Cluster(p, "Doorways", EndWalls(plan))));

		/// The slab stops 12 mm inside the car's skin and above its foot: run out to them, its sides lay in the white sills'
		/// outer faces along the whole car and its underside in theirs and the cab front's, dark against white, and fought
		private const float SlabInset = 0.012f;

		private static List<Bx> FloorSlab(CarPlan plan) =>
			new() { new Bx(-OuterX + SlabInset, OuterX - SlabInset, SlabBottom + SlabInset, SlabTop, -10f + SlabInset, plan.FloorEnd - SlabInset, Underframe, "Floor") };

		private static List<Bx> FloorDeck(CarPlan plan)
		{
			List<Bx> deck = new List<Bx> { new(-InnerX, InnerX, SlabTop, FloorTop, -10f, plan.Cab ? CabFront - 0.15f : 10f, Deck, "Floor Deck") };
			foreach (float d in plan.Doors)
			{
				foreach (int s in Sides)
				{
					deck.Add(Sd(s, InnerX, OuterX, SlabTop, FloorTop, d - DoorHalf, d + DoorHalf, Metal, "Door Sill"));
				}
			}
			return deck;
		}

		private static List<Bx> WallSills(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Solids())
				{
					list.Add(Sd(s, InnerX, OuterX, SlabBottom, SillTop, from, to, White, "Side Wall"));
				}
				if (plan.Cab)
				{
					// Up to the cab front's back face, which closes the corner: run on to its front, the two shared their outer faces there
					list.Add(Sd(s, InnerX, OuterX, SlabBottom, 1.90f, 10f, CabFront - 0.2f, White, "Cab Side"));
				}
			}
			return list;
		}

		private static List<Bx> WallHeaders(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Solids())
				{
					list.Add(Sd(s, InnerX, OuterX, WindowTop, WallTop, from, to, White, "Side Wall"));
				}
				foreach (float d in plan.Doors)
				{
					list.Add(Sd(s, InnerX, OuterX, DoorTop, WallTop, d - DoorHalf, d + DoorHalf, White, "Door Header"));
				}
			}
			return list;
		}

		/// The wall between windows, from sill to header
		private static List<Bx> WallPiers(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Solids())
				{
					float cursor = from;
					foreach ((float wFrom, float wTo) in plan.Windows.Where(w => w.From >= from - 0.001f && w.To <= to + 0.001f).OrderBy(w => w.From))
					{
						if (wFrom - cursor > 0.01f)
						{
							list.Add(Sd(s, InnerX, OuterX, SillTop, WindowTop, cursor, wFrom, White, "Side Wall"));
						}
						cursor = wTo;
					}
					if (to - cursor > 0.01f)
					{
						list.Add(Sd(s, InnerX, OuterX, SillTop, WindowTop, cursor, to, White, "Side Wall"));
					}
				}
			}
			return list;
		}

		/// Timber panelling inside, up to the sill
		private static List<Bx> WallDado(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Solids())
				{
					// (5 mm off the sill behind it: against it, its back lay in the end walls' backs)
					list.Add(Sd(s, InnerX - 0.03f, InnerX - 0.005f, FloorTop, SillTop - 0.03f, from + 0.05f, to - 0.05f, CutWood));
				}
			}
			return list;
		}

		private static List<Bx> WallStripe(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Solids())
				{
					list.Add(Sd(s, OuterX, OuterX + 0.02f, 1.08f, 1.26f, from, to, RailGraphs.Concrete));
				}
			}
			return list;
		}

		private static List<Bx> WallGlass(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Windows)
				{
					list.Add(Sd(s, 1.36f, 1.39f, SillTop, WindowTop, from, to, WindowGlass));
				}
			}
			return list;
		}

		private static List<Bx> RoofBody(CarPlan plan) => new()
		{
			new Bx(-InnerX, InnerX, CeilingY, WallTop, -10f, plan.RoofEnd, White, "Ceiling"),
			new Bx(-OuterX, OuterX, WallTop, 3.45f, -10f, plan.RoofEnd, White, "Roof"),
			new Bx(-1.20f, 1.20f, 3.45f, 3.57f, -10f, plan.RoofEnd - 0.1f, White, "Roof Terrace"),
		};

		private static List<Bx> RoofSolar(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			float end = plan.RoofEnd - 0.7f;
			for (float z = -9.4f; z + 3.0f <= end; z += 3.25f)
			{
				list.Add(new Bx(-0.55f, 0.55f, 3.57f, 3.60f, z, z + 3.0f, RailGraphs.Steel * 0.55f + Solar * 0.45f));
			}
			return list;
		}

		private static List<Bx> RoofGreen(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				list.Add(Sd(s, 0.64f, 1.14f, 3.57f, 3.68f, -9.5f, plan.RoofEnd - 0.6f, RoofPlants));
			}
			return list;
		}

		private static List<Bx> EndWalls(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (float e in plan.Ends)
			{
				float z0 = e > 0 ? e - 0.15f : e;
				foreach (int s in Sides)
				{
					// The end walls and the bulkhead stand a centimetre into the floor's deck, not on the slab beside it: on the slab,
					// their feet lay in the deck's underside and the bellows' feet
					list.Add(Sd(s, 0.60f, InnerX, FloorTop - 0.01f, CeilingY, z0, z0 + 0.15f, White, "End Wall"));
				}
				list.Add(new Bx(-0.60f, 0.60f, 3.00f, CeilingY, z0, z0 + 0.15f, White, "End Wall Lintel"));
			}
			if (plan.Cab)
			{
				list.Add(new Bx(-0.35f, InnerX, FloorTop - 0.01f, CeilingY, 5.90f, 6.05f, White, "Cab Bulkhead"));
				list.Add(new Bx(-InnerX, -0.35f, 3.00f, CeilingY, 5.90f, 6.05f, White, "Cab Bulkhead Lintel"));
			}
			return list;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Interior

		private static GraphBuilder.NodeRef Interior(GraphBuilder b, CarPlan plan) =>
			Join(b, Part(b, "Seats", p => Join(p, Cluster(p, "Bench Frames", Benches(plan, 0)), Cluster(p, "Cushions", Benches(plan, 1)))),
				Part(b, "Tables", p => Cluster(p, "Tables", Tables(plan))),
				Part(b, "Luggage Racks", p => Cluster(p, "Racks", Racks(plan))),
				Part(b, "Grab Poles", p => Cluster(p, "Poles and Rails", Poles(plan))),
				Part(b, "Ceiling Lights", p => Cluster(p, "Light Panels", LightPanels(plan), RailGraphs.LampSlot)),
				Part(b, "Planters", p => Join(p, Cluster(p, "Planter Boxes", PlanterBoxes(plan)), Cluster(p, "Shrubs", Shrubs(plan), 1))));

		/// Which z a bench's seat is centred on, and which way it faces (+1 towards +z)
		private static IEnumerable<(int Side, float Zc, int Facing, float Front, float Rear)> BenchPlaces(CarPlan plan)
		{
			foreach (float zc in plan.Bays)
			{
				foreach (int s in Sides)
				{
					foreach (int k in new[] { -1, 1 })
					{
						// The bench at zc-0.62 faces +z (towards the table); its seat runs back from there
						float front = zc + k * 0.62f, back = front + k * 0.50f;
						yield return (s, zc, -k, front, back);
					}
				}
			}
		}

		/// part 0: frames (base and back rail), part 1: cloth (cushion and back)
		private static List<Bx> Benches(CarPlan plan, int part)
		{
			List<Bx> list = new List<Bx>();
			foreach ((int s, float _, int facing, float front, float rear) in BenchPlaces(plan))
			{
				float behind = rear - facing * 0.10f;
				if (part == 0)
				{
					list.Add(Sd(s, 0.46f, 1.24f, FloorTop, 1.35f, front - facing * 0.03f, rear + facing * 0.0f, Wood));
					list.Add(Sd(s, 0.44f, 1.26f, 1.95f, 1.99f, rear, behind, Wood));
				}
				else
				{
					list.Add(Sd(s, 0.44f, 1.26f, 1.35f, 1.45f, front, rear, SeatCloth));
					list.Add(Sd(s, 0.44f, 1.26f, 1.45f, 1.95f, rear, behind, SeatCloth));
				}
			}
			return list;
		}

		private static List<Bx> Tables(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (float zc in plan.Bays)
			{
				foreach (int s in Sides)
				{
					list.Add(Sd(s, 0.80f, 1.26f, 1.62f, 1.66f, zc - 0.34f, zc + 0.34f, CutWood));
					list.Add(Sd(s, 1.20f, 1.26f, FloorTop, 1.62f, zc - 0.04f, zc + 0.04f, Metal));
				}
			}
			return list;
		}

		/// A rack over every saloon window, resting just above it
		private static List<Bx> Racks(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Windows.Where(w => w.To < 10f - 0.1f && w.To - w.From < 3f))
				{
					float a = from - 0.15f, c = to + 0.15f;
					list.Add(Sd(s, 0.80f, 1.28f, 2.82f, 2.85f, a, c, Metal));
					list.Add(Sd(s, 0.78f, 0.82f, 2.85f, 2.95f, a, c, Metal));
					list.Add(Sd(s, 0.80f, 1.28f, 2.75f, 2.82f, a, a + 0.04f, Metal));
					list.Add(Sd(s, 0.80f, 1.28f, 2.75f, 2.82f, c - 0.04f, c, Metal));
				}
			}
			return list;
		}

		private static List<Bx> Poles(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach (float zc in plan.Bays)
				{
					list.Add(Sd(s, 0.38f, 0.43f, FloorTop, CeilingY, zc - 0.025f, zc + 0.025f, Metal, null, 0f, Shape.Pole));
				}
				foreach (float d in plan.Doors)
				{
					foreach (int e in Sides)
					{
						list.Add(Sd(s, 1.04f, 1.09f, FloorTop, CeilingY, d + e * 0.95f - 0.025f, d + e * 0.95f + 0.025f, Metal, null, 0f, Shape.Pole));
					}
				}
				list.Add(Sd(s, 0.38f, 0.43f, 2.92f, 2.97f, -8.8f, plan.Cab ? 5.6f : 8.8f, Metal));
			}
			return list;
		}

		private static List<Bx> LightPanels(CarPlan plan)
		{
			List<Bx> list = plan.Windows.Where(w => w.To - w.From < 3f).Select(w => new Bx(-0.28f, 0.28f, CeilingY - 0.015f, CeilingY, (w.From + w.To) / 2 - 0.8f, (w.From + w.To) / 2 + 0.8f, RailGraphs.LampWhite)).ToList();
			if (plan.Cab)
			{
				list.Add(new Bx(-0.28f, 0.28f, CeilingY - 0.015f, CeilingY, 7.6f, 9.0f, RailGraphs.LampWhite));
			}
			return list;
		}

		private static IEnumerable<(int Side, float Z)> PlanterSpots(CarPlan plan)
		{
			foreach (float e in plan.Ends)
			{
				foreach (int s in Sides)
				{
					yield return (s, e > 0 ? 9.5f : -9.5f);
				}
			}
		}

		private static List<Bx> PlanterBoxes(CarPlan plan) =>
			PlanterSpots(plan).Select(t => Sd(t.Side, 0.75f, InnerX - 0.02f, FloorTop, 1.35f, t.Z - 0.30f, t.Z + 0.30f, White, "Planter")).ToList();

		private static List<Bx> Shrubs(CarPlan plan) =>
			PlanterSpots(plan).Select(t => Sd(t.Side, 0.80f, 1.26f, 1.30f, 1.95f, t.Z - 0.27f, t.Z + 0.27f, Hedge, null, 0f, Shape.Blob)).ToList();

		// ------------------------------------------------------------------------------------------------------------
		// Cab

		private static GraphBuilder.NodeRef Cab(GraphBuilder b, CarPlan plan)
		{
			GraphBuilder.NodeRef cone = Frustum(b, 8, 1f, 0.45f, 2.0f);
			GraphBuilder.NodeRef nose = Paint(b, Move(b, cone, new Vector3(0, 1.25f, CabFront + 1.0f), new Vector3(1.42f, 1f, 0.5f), new Vector3(90, 0, 0)), White).Label("Nose");
			return Join(b, Slot(b, nose, 0), Cluster(b, "Console", CabConsole()), Cluster(b, "Driver's Seat", CabSeat()), Cluster(b, "Cab Front", CabFrontFrame()),
				Cluster(b, "Windscreen", CabWindscreen(), RailGraphs.GlassSlot), Cluster(b, "Control Lights", CabIndicators(), RailGraphs.LampSlot),
				Cluster(b, "Cyan Lever", new List<Bx> { new(0.75f, 0.80f, 1.56f, 1.78f, 9.95f, 10.0f, Accent), new(0.72f, 0.83f, 1.78f, 1.84f, 9.93f, 10.02f, Accent) }, RailGraphs.CyanSlot),
				Cluster(b, "Headlights", new List<Bx> { new(0.95f, 1.30f, 1.80f, 1.88f, CabFront - 0.02f, CabFront + 0.03f, RailGraphs.LampWhite), new(-1.30f, -0.95f, 1.80f, 1.88f, CabFront - 0.02f, CabFront + 0.03f, RailGraphs.LampWhite) }, RailGraphs.LampSlot));
		}

		private static List<Bx> CabConsole() => new()
		{
			new Bx(-1.15f, 1.15f, FloorTop, 1.50f, 9.80f, 10.40f, White, "Cab Console"),
			new Bx(-1.15f, 1.15f, 1.50f, 1.56f, 9.75f, 10.40f, Dark),
			new Bx(-0.90f, -0.30f, 1.56f, 1.60f, 9.95f, 10.30f, RailGraphs.Steel * 0.6f),
		};

		private static List<Bx> CabIndicators() => new()
		{
			new Bx(0.15f, 0.25f, 1.56f, 1.60f, 10.15f, 10.25f, RailGraphs.LampWhite),
			new Bx(0.30f, 0.40f, 1.56f, 1.60f, 10.15f, 10.25f, RailGraphs.LampWhite),
			new Bx(0.45f, 0.55f, 1.56f, 1.60f, 10.15f, 10.25f, RailGraphs.LampWhite),
		};

		private static List<Bx> CabSeat() => new()
		{
			new Bx(0.10f, 0.60f, FloorTop, 1.30f, 8.55f, 9.05f, Dark, "Driver's Seat"),
			new Bx(0.08f, 0.62f, 1.30f, 1.40f, 8.55f, 9.05f, SeatCloth),
			new Bx(0.08f, 0.62f, 1.40f, 1.95f, 8.45f, 8.55f, SeatCloth),
		};

		/// The dash across the front, and the pillars either side of the windscreen
		private static List<Bx> CabFrontFrame() => new()
		{
			// (2 mm past the floor and the cab's sides, whose front corners it otherwise shared, grown or not)
			new Bx(-OuterX, OuterX, SlabBottom, 1.90f, CabFront - 0.2f, CabFront + 2 * Grow, White, "Cab Front"),
			new Bx(1.20f, 1.40f, 2.65f - 0.78f, 2.65f + 0.78f, 10.33f, 10.47f, White, "Windscreen Pillar", -15f),
			new Bx(-1.40f, -1.20f, 2.65f - 0.78f, 2.65f + 0.78f, 10.33f, 10.47f, White, "Windscreen Pillar", -15f),
		};

		/// Raked back 15 degrees: its foot at the dash, its head under the roof's edge
		private static List<Bx> CabWindscreen() => new()
		{
			new Bx(-1.20f, 1.20f, 2.65f - 0.78f, 2.65f + 0.78f, 10.38f, 10.42f, WindowGlass, null, -15f),
		};

		// ------------------------------------------------------------------------------------------------------------
		// Running gear

		private static GraphBuilder.NodeRef RunningGear(GraphBuilder b) =>
			Join(b, Part(b, "Bogies", p =>
			{
				GraphBuilder.NodeRef bogie = Join(p, BoxAt(p, new Vector3(2.2f, 0.4f, 3f), new Vector3(0, 0.50f, 0), Dark).Label("Frame"),
					Pair(p, new Vector3(0.12f, 0.64f, 1.9f), new Vector3(0.72f, 0.65f, 0), Metal).Label("Wheels"));
				return Slot(p, Row(p, bogie, 2, new Vector3(0, 0, -6.5f), new Vector3(0, 0, 6.5f), "Bogies"), 0);
			}), Part(b, "Underfloor Equipment", p =>
				Slot(p, Row(p, BoxAt(p, new Vector3(1.8f, 0.28f, 2.2f), new Vector3(0, 0.48f, 0), Underframe).Label("Equipment box"), 2, new Vector3(0, 0, -2.4f), new Vector3(0, 0, 2.4f), "Equipment"), 0)));

		// ------------------------------------------------------------------------------------------------------------
		// Gangway and pantograph

		/// The bellows between two cars, centred on the gap: dark walls and roof round a walkable plate
		private static GraphBuilder.NodeRef Gangway(GraphBuilder b)
		{
			List<Bx> bellows = new List<Bx>();
			List<Bx> ribs = new List<Bx>();
			// (from 3.01: at 3.00 its underside lay in the end doorways' lintels' undersides)
			bellows.Add(new Bx(-0.80f, 0.80f, 3.01f, 3.12f, -0.55f, 0.55f, Dark));
			foreach (int s in Sides)
			{
				bellows.Add(Sd(s, 0.62f, 0.76f, SlabTop - 0.02f, 3.06f, -0.60f, 0.60f, Dark));
			}
			for (int i = -1; i <= 1; i++)
			{
				float z = i * 0.34f;
				// The bar starts a centimetre under the bellows' roof and the side ribs a centimetre under its walls, and the side
				// ribs stop at the bar's underside: level with the bellows, their undersides lay in its, and run up into the
				// bar, their faces lay in the bar's
				ribs.Add(new Bx(-0.82f, 0.82f, 2.99f, 3.14f, z - 0.05f, z + 0.05f, Metal));
				foreach (int s in Sides)
				{
					ribs.Add(Sd(s, 0.60f, 0.82f, SlabTop - 0.04f, 2.99f, z - 0.05f, z + 0.05f, Metal));
				}
			}
			List<Bx> plate = new List<Bx> { new(-0.72f, 0.72f, 0.88f, 0.945f, -0.65f, 0.65f, Metal) };
			List<Bx> solid = new List<Bx>
			{
				new(-0.72f, 0.72f, 0.80f, FloorTop, -0.65f, 0.65f, Metal, "Gangway Floor"),
				new(-0.78f, -0.60f, FloorTop, 3.0f, -0.60f, 0.60f, Metal, "Gangway Wall"),
				new(0.60f, 0.78f, FloorTop, 3.0f, -0.60f, 0.60f, Metal, "Gangway Wall"),
			};
			return InFrame(() => Join(b, Cluster(b, "Bellows", bellows), Cluster(b, "Ribs", ribs), Cluster(b, "Plate", plate), Colliders(b, "Gangway Colliders", solid)));
		}

		private static GraphBuilder.NodeRef Pantograph(GraphBuilder b)
		{
			GraphBuilder.NodeRef parts = Join(b, BoxAt(b, new Vector3(1.0f, 0.12f, 0.9f), new Vector3(0, 3.66f, 0), Dark).Label("Base"),
				Paint(b, Move(b, Box(b, new Vector3(0.08f, 0.08f, 1.9f)), new Vector3(0, 4.35f, 0), null, new Vector3(-45f, 0, 0)), Dark).Label("Arm"),
				BoxAt(b, new Vector3(1.9f, 0.05f, 0.14f), new Vector3(0, 5.0f, 0), Dark).Label("Collector"));
			return Slot(b, parts, 0);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Colliders

		private static GraphBuilder.NodeRef CarColliders(GraphBuilder b, CarPlan plan) =>
			Join(b, Colliders(b, "Floor and Roof", FloorRoofColliders(plan)), Colliders(b, "Walls", WallColliders(plan)), Colliders(b, "Ends", EndColliders(plan)),
				Colliders(b, "Seats", SeatColliders(plan)), plan.Cab ? Colliders(b, "Cab", CabColliders()) : b.Node("Geometry/Join Geometry").Label("No cab"));

		private static List<Bx> FloorRoofColliders(CarPlan plan) => new()
		{
			new Bx(-OuterX, OuterX, 0.55f, FloorTop, -10f, plan.FloorEnd, Dark, "Car Floor"),
			new Bx(-OuterX, OuterX, CeilingY, 3.50f, -10f, plan.RoofEnd, Dark, "Car Roof"),
		};

		/// The wall is solid across its windows; only the door openings are left clear
		private static List<Bx> WallColliders(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (int s in Sides)
			{
				foreach ((float from, float to) in plan.Solids())
				{
					list.Add(Sd(s, InnerX, OuterX, FloorTop, WallTop, from, to, Dark, "Car Wall"));
				}
				foreach (float d in plan.Doors)
				{
					list.Add(Sd(s, InnerX, OuterX, DoorTop, WallTop, d - DoorHalf, d + DoorHalf, Dark, "Door Header"));
				}
				if (plan.Cab)
				{
					list.Add(Sd(s, InnerX, OuterX, FloorTop, WallTop, 10f, CabFront, Dark, "Cab Wall"));
				}
			}
			return list;
		}

		private static List<Bx> EndColliders(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach (float e in plan.Ends)
			{
				float z0 = e > 0 ? e - 0.15f : e;
				foreach (int s in Sides)
				{
					list.Add(Sd(s, 0.60f, InnerX, FloorTop, CeilingY, z0, z0 + 0.15f, Dark, "End Wall"));
				}
			}
			if (plan.Cab)
			{
				list.Add(new Bx(-0.35f, InnerX, FloorTop, CeilingY, 5.90f, 6.05f, Dark, "Cab Bulkhead"));
			}
			return list;
		}

		private static List<Bx> SeatColliders(CarPlan plan)
		{
			List<Bx> list = new List<Bx>();
			foreach ((int s, float _, int facing, float front, float rear) in BenchPlaces(plan))
			{
				list.Add(Sd(s, 0.44f, 1.26f, FloorTop, 1.45f, front, rear, Dark, "Seat"));
				list.Add(Sd(s, 0.44f, 1.26f, 1.45f, 1.99f, rear, rear - facing * 0.10f, Dark, "Seat Back"));
			}
			foreach (float zc in plan.Bays)
			{
				foreach (int s in Sides)
				{
					list.Add(Sd(s, 0.80f, 1.26f, FloorTop, 1.66f, zc - 0.34f, zc + 0.34f, Dark, "Table"));
				}
			}
			foreach ((int s, float z) in PlanterSpots(plan))
			{
				list.Add(Sd(s, 0.75f, InnerX, FloorTop, 1.35f, z - 0.30f, z + 0.30f, Dark, "Planter"));
			}
			return list;
		}

		private static List<Bx> CabColliders() => new()
		{
			new Bx(-1.15f, 1.15f, FloorTop, 1.56f, 9.75f, 10.40f, Dark, "Cab Console"),
			new Bx(-OuterX, OuterX, FloorTop, WallTop, 10.30f, CabFront, Dark, "Cab Front"),
			new Bx(0.10f, 0.60f, FloorTop, 1.40f, 8.55f, 9.05f, Dark, "Driver's Seat"),
			new Bx(0.08f, 0.62f, 1.40f, 1.95f, 8.45f, 8.55f, Dark, "Driver's Seat Back"),
		};

		// ------------------------------------------------------------------------------------------------------------
		// Fittings: what the game finds by name

		private static GraphBuilder.NodeRef Fittings(GraphBuilder b, CarPlan plan) =>
			Join(b, Part(b, "Doors", p => Doors(p, plan)), Anchors(b, "Seat Anchors", SeatAnchors(plan)), plan.Cab ? Anchors(b, "Cab Anchors", CabAnchors(plan)) : b.Node("Geometry/Join Geometry").Label("No cab"),
				Part(b, "Cabin Lights", p => CabinLights(p, plan)));

		private static List<(string Name, Vector3 At, float Yaw)> SeatAnchors(CarPlan plan)
		{
			List<(string, Vector3, float)> list = new List<(string, Vector3, float)>();
			int n = 0;
			foreach ((int s, float _, int facing, float front, float rear) in BenchPlaces(plan))
			{
				n++;
				// The seat's sitting point: the middle of the cushion; yaw 0 faces +z in the car
				list.Add(($"{plan.Name} Seat {n}", new Vector3(s * 0.85f, 1.45f, (front + rear) / 2), facing > 0 ? 0f : 180f));
			}
			return list;
		}

		private static List<(string Name, Vector3 At, float Yaw)> CabAnchors(CarPlan plan)
		{
			string end = plan.Rear ? "Rear" : "Front";
			return new List<(string, Vector3, float)>
			{
				($"{end} Cab Control", new Vector3(0.45f, 1.58f, 10.0f), 0f),
				($"{end} Cab Seat", new Vector3(0.35f, 1.40f, 8.8f), 0f),
			};
		}

		/// Four sliding doors a car, each a named object (frame and glass) that slides along the car by Doors Open
		private static GraphBuilder.NodeRef Doors(GraphBuilder b, CarPlan plan)
		{
			List<GraphBuilder.NodeRef> doors = new List<GraphBuilder.NodeRef>();
			foreach (int s in Sides)
			{
				int n = 0;
				foreach (float d in plan.Doors.OrderBy(d => d))
				{
					n++;
					string name = $"{plan.Name} Door {plan.SideName(s)} {n}";
					doors.Add(Door(b, name, s, d));
				}
			}
			return Join(b, doors.ToArray());
		}

		private static GraphBuilder.NodeRef Door(GraphBuilder b, string name, int s, float centre)
		{
			float x0 = 1.47f, x1 = 1.53f, z0 = centre - DoorHalf - 0.05f, z1 = centre + DoorHalf + 0.05f;
			List<Bx> frame = new List<Bx>
			{
				Sd(s, x0, x1, 0.95f, 3.07f, z0, z0 + 0.09f, White),
				Sd(s, x0, x1, 0.95f, 3.07f, z1 - 0.09f, z1, White),
				// The rails between the stiles: run past them, they shared the stiles' corners
				Sd(s, x0, x1, 2.87f, 3.07f, z0 + 0.09f, z1 - 0.09f, White),
				Sd(s, x0, x1, 0.95f, 1.15f, z0 + 0.09f, z1 - 0.09f, White),
			};
			List<Bx> glass = new List<Bx> { Sd(s, 1.49f, 1.51f, 1.15f, 2.87f, z0 + 0.09f, z1 - 0.09f, LeafGlass) };
			return Part(b, name, p =>
			{
				GraphBuilder.NodeRef leaf = InFrame(() => Join(p, Cluster(p, "Frame", frame), Cluster(p, "Glass", glass, RailGraphs.GlassSlot)));
				GraphBuilder.NodeRef named = p.Node("Geometry/Named Object").Set("Name", name).From(leaf, Out(leaf), "Geometry");
				return Place(p, named, Vec(p, null, null, Math(p, "Multiply", "Doors Open", DoorTravel)));
			});
		}

		/// Two real lights a car, warm and dim; the game switches them off when the train is far from the player
		private static GraphBuilder.NodeRef CabinLights(GraphBuilder b, CarPlan plan)
		{
			GraphBuilder.NodeRef chain = b.Node("Geometry/Join Geometry").Label("Nothing yet");
			foreach (float z in plan.Lights)
			{
				chain = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 2.85f, z)).Set("Range", 7f).Set("Intensity", 1.2f).From(chain, Out(chain), "Geometry").Label("Cabin Light");
			}
			return chain;
		}
	}
}
