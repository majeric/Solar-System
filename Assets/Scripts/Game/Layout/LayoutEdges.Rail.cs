using System.Collections;
using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// The railway's loading (docs/cell-loading-plan.md, section 4 and stage 5). The unit is a stretch: a cell's runs of
	/// one kind that carry on from one another (track on its bed, a viaduct's deck and piers, a bore), and each portal
	/// and turnout by itself. A stretch is cut at its cell's edge because everything it is built from is its cell's: the
	/// plan's piece, the ground under its points, the meetings its cell owns (the river bridges its runs leave their
	/// deck off, the piers moved off ways). Each is its own work on the loader's Rail lane.
	///
	/// Off the line a viaduct follows the window of view as a cell's entries do, by how high the whole structure stands
	/// over its ground, so it comes first and from far. Track, bores, portals and turnouts are ways: built wherever their
	/// cell's ground is fine and kept as long as it is, as the lanes are (Majeric gave track a lower priority than
	/// viaducts, not a shorter reach: at the bed's own range the line across a valley was gone while the lanes stayed),
	/// after the viaducts in the order by their size. Riding, the cells under the train and ahead of it along its line's
	/// own curve, and along every line it may yet take, are guaranteed: their ground, their opening parts and every
	/// stretch in them come before everything else, and nothing of theirs is taken away
	public partial class LayoutEdges
	{
		private enum RailKind
		{
			Track,
			Viaduct,
			Bore,
			Portal,
			Turnout,
		}

		/// One run as the plan cuts it: its points on the line, the ground and directions under them, and what its cell's
		/// meetings take out of it
		private class RailRun
		{
			public string what;
			public Vector3[] rail, ground, directions;
			public bool structure, bored, bridged;
			public bool[] onBridge;
			public List<(int at, int point)> piers;
		}

		/// A stretch that stands, is being built, or waits to be: its own object under its cell's, its piers' tiles, its
		/// merged meshes (a bore's a run at a time: each run is drawn or not by the camera)
		private class RailStretch : Standing
		{
			public RailKind kind;
			public string what;
			public readonly List<RailRun> runs = new List<RailRun>();
			public CellPortal portal;
			public CellTurnout turnout;
			public float height, range;
			public bool built;
			public readonly List<Mesh> bores = new List<Mesh>();
		}

		/// The stretches asked of the loader and not yet finished or taken back
		private readonly HashSet<long> railAsking = new HashSet<long>();

		/// The cells under a train and ahead of it along its line, as last worked out, and where the train was then
		private readonly HashSet<int> riding = new HashSet<int>();
		private float ridingAt = float.NaN;
		private World.RailLine ridingLine;
		private int ridingWay;

		/// Whether someone rides: the train is moving, or the camera is aboard. Only then is the ground asked for along
		/// the line (a train standing empty at its station far from the player asks for nothing)
		private bool someoneRides;

		/// How tall each viaduct stands over its ground at its tallest (m), by where its line's samples are (the planet's
		/// own space, in squares ViaductSquare across): made once from the lines, so that every cell's stretch of one
		/// viaduct takes the whole structure's height and the viaduct is built whole, its low ends with its middle
		private Dictionary<Vector3Int, float> viaductTallest;
		private const float ViaductSquare = 20, RaisedFrom = 1;
		private const int RaisedMargin = 4;

		/// How long a stretch has taken to build, from its first step to its last (s, a running mean), for how far ahead of
		/// a train to build
		private float stretchSeconds = StretchFloor;

		/// A stretch is taken to need this long to build at the least (s); a train's stretches are asked for this many
		/// build times ahead of it, and this far ahead and behind at the least (m)
		private const float StretchFloor = 4, StretchesAhead = 3, RideLeast = 150;

		/// A train that has moved this far along its line since its cells were worked out has them worked out again (m)
		private const float RideStep = 25;

		/// A stretch's key on the Rail lane: its cell and its number there
		private const long RailKeys = 4096;

		private static long RailKey(int cell, int stretch) => cell * RailKeys + stretch;

		/// How high the bed stands (m): the ballast, sleepers and rails, as the turnout's bake measures them (the track's
		/// own bake is as tall as its masts, which are too thin to read from far). A bore's, a portal's and a turnout's
		/// are their own bakes'
		private static float BedHeight => HeightTable.Top("World/Rail/Rail Turnout 190 Left", "World/Rail/Rail Turnout 190 Left");

		private static float BakeHeight(string graph) => HeightTable.Top(graph, graph);

		/// Whether every viaduct of a cell stands (true for an opened cell with none): what a viaduct's stand-in past the
		/// fine ground waits for. False while the cell is not opened, is hidden, or a deck is still being built
		public bool ViaductBuilt(int cell)
		{
			if (!built.TryGetValue(cell, out CellState state) || !state.opened || state.hidden)
			{
				return false;
			}
			foreach (RailStretch stretch in state.rail)
			{
				if (stretch.kind == RailKind.Viaduct && !stretch.built)
				{
					return false;
				}
			}
			return true;
		}

		/// Whether every stretch of a cell's railway stands: track, viaducts, bores, portals and turnouts
		public bool RailBuilt(int cell)
		{
			if (!built.TryGetValue(cell, out CellState state) || !state.opened || state.hidden)
			{
				return false;
			}
			foreach (RailStretch stretch in state.rail)
			{
				if (!stretch.built)
				{
					return false;
				}
			}
			return true;
		}

		/// A cell's railway laid out as stretches, nothing built: each run's points at the plan's height, what the cell's
		/// river bridges take from it (noted for RailBridges, which the opening part builds), and each stretch's height
		/// over its ground. Sums only, in the cell's opening part
		private List<RailStretch> SurveyRail(Prepared prepared, Vector3[] directionArray, Vector3[] points, Dictionary<CellSpot, RailBridgeParts> railBridges,
			Dictionary<(CellPiece, int), (Vector3 rail, Vector3 ground)> railSeen, float bodyRadius, float bodyScale)
		{
			List<RailStretch> stretches = new List<RailStretch>();
			RailStretch last = null;
			foreach ((string what, int from, int count, float[] railHeights, bool structure, bool bored, List<(int at, int point)> piers) in prepared.rails)
			{
				RailRun run = new RailRun { what = what, structure = structure, bored = bored, piers = piers, rail = new Vector3[count], ground = new Vector3[count], directions = new Vector3[count] };
				for (int i = 0; i < count; i++)
				{
					run.rail[i] = directionArray[from + i] * ((1 + railHeights[i] / bodyRadius) * bodyScale);
				}
				run.onBridge = OnRailBridges(prepared.plan, run.rail, points, directionArray, from, count, railBridges, railSeen);
				run.bridged = structure && System.Array.IndexOf(run.onBridge, true) >= 0;
				System.Array.Copy(points, from, run.ground, 0, count);
				System.Array.Copy(directionArray, from, run.directions, 0, count);
				RailKind kind = bored ? RailKind.Bore : structure ? RailKind.Viaduct : RailKind.Track;
				// (carrying on from the run before: the plan's runs of a piece share their end points)
				bool carriesOn = last != null && last.kind == kind && (last.runs[last.runs.Count - 1].directions[^1] - run.directions[0]).sqrMagnitude < NearlyTheSame;
				if (!carriesOn)
				{
					last = new RailStretch { kind = kind, what = what };
					stretches.Add(last);
				}
				last.runs.Add(run);
				if (kind == RailKind.Viaduct)
				{
					for (int i = 0; i < count; i++)
					{
						last.height = Mathf.Max(last.height, host.Surface.Level(run.rail[i]) - host.Surface.Level(run.ground[i]));
					}
				}
			}
			foreach (CellPortal portal in prepared.plan.portals)
			{
				if (portal.own && portalGraph)
				{
					stretches.Add(new RailStretch { kind = RailKind.Portal, what = $"Portal {stretches.Count + 1}", portal = portal });
				}
			}
			foreach (CellTurnout turnout in prepared.plan.turnouts)
			{
				stretches.Add(new RailStretch { kind = RailKind.Turnout, what = $"Turnout {stretches.Count + 1}", turnout = turnout });
			}
			float bed = BedHeight;
			foreach (RailStretch stretch in stretches)
			{
				if (stretch.kind == RailKind.Viaduct)
				{
					stretch.height = Mathf.Max(stretch.height, WholeViaduct(stretch));
				}
				stretch.height = stretch.kind switch
				{
					// (a deck on the ground still reads as the track it carries)
					RailKind.Viaduct => Mathf.Max(stretch.height, bed),
					RailKind.Bore => BakeHeight("World/Rail/Rail Bore"),
					RailKind.Portal => BakeHeight("World/Rail/Rail Hill Portal"),
					RailKind.Turnout => BakeHeight($"World/Rail/{TurnoutName(stretch.turnout.radius, stretch.turnout.side)}"),
					_ => bed,
				};
				stretch.range = LayoutTiles.RangeOf(stretch.height);
			}
			return stretches;
		}

		/// The tallest the whole viaduct a stretch is part of stands over its ground (m), from its line; 0 where no line is
		/// known there (another body, the railways not yet read)
		private float WholeViaduct(RailStretch stretch)
		{
			World.RailNetwork network = World.RailNetwork.Instance;
			if (!network || !network.Ready || network.Body != body)
			{
				return 0;
			}
			float radius = network.Radius;
			if (viaductTallest == null)
			{
				viaductTallest = new Dictionary<Vector3Int, float>();
				foreach (World.RailLine line in network.Lines)
				{
					int count = line.Count;
					for (int i = 0; i < count; i++)
					{
						if (line.Level[i] - line.Ground[i] <= RaisedFrom)
						{
							continue;
						}
						// One structure: the samples standing clear of the ground one after another, and a few either side
						int last = i;
						float tallest = 0;
						while (last < count && line.Level[last] - line.Ground[last] > RaisedFrom)
						{
							tallest = Mathf.Max(tallest, line.Level[last] - line.Ground[last]);
							last++;
						}
						for (int k = Mathf.Max(0, i - RaisedMargin); k < Mathf.Min(count, last + RaisedMargin); k++)
						{
							Vector3Int square = Vector3Int.RoundToInt(line.Up[k] * (radius / ViaductSquare));
							viaductTallest[square] = viaductTallest.TryGetValue(square, out float known) ? Mathf.Max(known, tallest) : tallest;
						}
						i = last;
					}
				}
			}
			float whole = 0;
			foreach (RailRun run in stretch.runs)
			{
				foreach (Vector3 direction in run.directions)
				{
					Vector3Int at = Vector3Int.RoundToInt(direction.normalized * (radius / ViaductSquare));
					for (int x = -1; x <= 1; x++)
					{
						for (int y = -1; y <= 1; y++)
						{
							for (int z = -1; z <= 1; z++)
							{
								if (viaductTallest.TryGetValue(at + new Vector3Int(x, y, z), out float tallest))
								{
									whole = Mathf.Max(whole, tallest);
								}
							}
						}
					}
				}
			}
			return whole;
		}

		/// The cells under a train and ahead of it, by its line's own curve (a point every RailLine.Spacing): behind it its
		/// own length, ahead as far as it goes in the time a few stretches take to build, and never less than RideLeast.
		/// Standing, both ways, and along every line it might go on: the line to each station either cab offers (the lines
		/// RailTrain would make for those trips, through their turnouts). The line a moving train is on is its route
		/// (made for the trip when it sets off), so past a turnout no branch is left unfixed. Any train counts for what is
		/// kept, ridden or not: there is one, and it moves only when the player has started it
		private void Riding()
		{
			// On a world the camera has left a train asks for nothing: its cells' ground never comes there, and they waited
			// for ever (worked out afresh when the camera is back: RidingMoved)
			if (loader != null && loader.Away)
			{
				riding.Clear();
				ridingAt = float.NaN;
				ridingLine = null;
				someoneRides = false;
				return;
			}
			// (the train where it was: its cells stand as worked out, a trip to each choice not laid out again every round;
			// only whether someone rides is looked at afresh)
			if (ridingLine != null && !RidingMoved())
			{
				World.RailTrain same = World.RailNetwork.Instance.Train;
				Camera eye = Camera.main;
				someoneRides = same.Direction != 0 || eye && same.Aboard(eye.transform.position);
				return;
			}
			riding.Clear();
			ridingAt = float.NaN;
			ridingLine = null;
			someoneRides = false;
			World.RailNetwork network = World.RailNetwork.Instance;
			World.RailTrain train = network && network.Ready && network.Body == body ? network.Train : null;
			if (!train || train.Line == null)
			{
				return;
			}
			ridingAt = train.S;
			ridingLine = train.Line;
			ridingWay = train.Direction;
			Camera cam = Camera.main;
			someoneRides = train.Direction != 0 || cam && train.Aboard(cam.transform.position);
			float ahead = World.LayoutRailway.TrainReach + Mathf.Max(RideLeast, Mathf.Abs(train.Speed) * Mathf.Max(StretchFloor, stretchSeconds) * StretchesAhead);
			float behind = World.LayoutRailway.TrainReach + RideLeast;
			float from = train.S - (train.Direction < 0 ? ahead : train.Direction > 0 ? behind : ahead);
			float to = train.S + (train.Direction > 0 ? ahead : train.Direction < 0 ? behind : ahead);
			Along(train.Line, from, to, network.Radius);
			if (train.Direction != 0 || network.Routes == null)
			{
				return;
			}
			// Standing with its route not chosen: every line it may be sent along, as far as a train is kept ahead of
			try
			{
				foreach (int cab in new[] { 1, -1 })
				{
					foreach (World.LayoutRailway.Destination to2 in train.Choices(cab))
					{
						World.RailLine trip = network.Routes.Journey(train.Line, train.S, cab, to2, out float along, out World.RailStop _);
						if (trip != null)
						{
							Along(trip, along - behind, along + behind, network.Radius);
						}
					}
				}
			}
			catch (System.Exception problem)
			{
				// (a trip that can't be laid out is the train's to report when it is chosen; the train's own line is kept)
				if (!tripWarned)
				{
					tripWarned = true;
					Debug.LogWarning($"Layout edges: a train's possible trip couldn't be laid out ({problem.Message})");
				}
			}
		}

		private bool tripWarned;

		/// The cells a line passes through from one distance along it to another (m), a point every RailLine.Spacing
		private void Along(World.RailLine line, float from, float to, float radius)
		{
			float level = host.Surface.Level(cells.Seeds[0]);
			int lastCell = -1;
			for (float s = Mathf.Max(0, from); s <= Mathf.Min(line.Length, to); s += World.RailLine.Spacing)
			{
				line.PointAt(s, radius, out Vector3 up);
				int cell = cells.CellAt(host.Surface.At(host.Surface.Foot(up), level));
				if (cell >= 0 && cell != lastCell)
				{
					riding.Add(cell);
					lastCell = cell;
				}
			}
		}

		/// Whether the train has moved on enough, or onto another line, for its cells to be worked out again
		private bool RidingMoved()
		{
			if (loader != null && loader.Away)
			{
				return false;
			}
			World.RailNetwork network = World.RailNetwork.Instance;
			World.RailTrain train = network && network.Ready && network.Body == body ? network.Train : null;
			if (!train || train.Line == null)
			{
				return ridingLine != null;
			}
			return train.Line != ridingLine || train.Direction != ridingWay || float.IsNaN(ridingAt) || Mathf.Abs(train.S - ridingAt) > RideStep;
		}

		/// An opened, showing cell's stretches set against the loader's round. A viaduct that stands and is out of view
		/// past the grace comes down, unless a train is on its cell or coming, and one in view by its height is asked for.
		/// Everything else (track, bores, portals, turnouts) is asked for wherever the cell is opened and stays with it.
		/// Viaducts come first by themselves: of what enters view together the bigger on screen is built first
		private void SortRail(int cell, CellState state)
		{
			bool ridden = riding.Contains(cell);
			float least = loader.LeastRange(cell), keep = loader.KeepRange(cell);
			for (int i = 0; i < state.rail.Count; i++)
			{
				RailStretch stretch = state.rail[i];
				long key = RailKey(cell, i);
				bool way = stretch.kind != RailKind.Viaduct;
				if (stretch.built)
				{
					if (!ridden && !way && stretch.range < keep)
					{
						RemoveStretch(cell, state, stretch);
					}
					continue;
				}
				bool wanted = ridden || way || stretch.range >= least;
				if (!wanted)
				{
					if (railAsking.Contains(key) && !loader.Running(FrameBudget.Builder.Rail, key))
					{
						railAsking.Remove(key);
						loader.Cancel(FrameBudget.Builder.Rail, key);
					}
					continue;
				}
				if (loader.Failed(FrameBudget.Builder.Rail, key))
				{
					continue;
				}
				LoadClass rank = ridden || loader.Guaranteed(cell) ? LoadClass.Guarantee : LoadClass.View;
				float enters = ridden ? 0 : way ? loader.Enters(cell) : loader.Enters(cell, stretch.range);
				float size = Mathf.Min(stretch.height, LayoutTiles.FarReach) / Mathf.Max(1, loader.Distance(cell)) * Mathf.Max(loader.Weight(cell), ridden ? 1 : 0);
				if (!loader.Reorder(FrameBudget.Builder.Rail, key, rank, enters, size))
				{
					int number = i;
					railAsking.Add(key);
					loader.Ask(FrameBudget.Builder.Rail, key, rank, enters, size, () => LoadStretch(cell, number), () => AbandonStretch(cell, number), cell);
				}
			}
		}

		/// A cell's stretches' work taken back from the loader (its ground has gone, or the cell is coming down)
		private void TakeBackRail(int cell, CellState state)
		{
			for (int i = 0; state.rail != null && i < state.rail.Count; i++)
			{
				if (railAsking.Remove(RailKey(cell, i)))
				{
					loader.Cancel(FrameBudget.Builder.Rail, RailKey(cell, i));
				}
			}
		}

		/// One stretch's work, stepped by the loader on the Rail lane
		private IEnumerator LoadStretch(int cell, int number)
		{
			if (!built.TryGetValue(cell, out CellState state) || !state.opened || number >= state.rail.Count || state.rail[number].built)
			{
				railAsking.Remove(RailKey(cell, number));
				yield break;
			}
			RailStretch stretch = state.rail[number];
			float began = Time.unscaledTime;
			stretch.holder = new GameObject(stretch.what) { layer = gameObject.layer };
			stretch.holder.transform.SetParent(state.holder.transform, false);
			entryHolders.Add(stretch.holder.transform);
			IEnumerator building = BuildStretch(cell, state, stretch);
			while (building.MoveNext())
			{
				yield return building.Current;
			}
			stretch.built = true;
			if (stretch.kind != RailKind.Bore)
			{
				toMerge.Add((stretch, Time.time + MergeAfter));
			}
			SetColliders(stretch.holder.transform, state.colliding);
			stretchSeconds = Mathf.Lerp(stretchSeconds, Mathf.Max(StretchFloor, Time.unscaledTime - began), 0.2f);
			railAsking.Remove(RailKey(cell, number));
		}

		/// A stretch's work was taken back, or threw, while under way: what it had half made comes down
		private void AbandonStretch(int cell, int number)
		{
			Abandoned++;
			if (closing)
			{
				return;
			}
			railAsking.Remove(RailKey(cell, number));
			if (built.TryGetValue(cell, out CellState state) && state.rail != null && number < state.rail.Count)
			{
				RemoveStretch(cell, state, state.rail[number]);
			}
		}

		/// A stretch built under its own object: its runs one after another (the track's approaches, the deck or the bore,
		/// a viaduct's piers), or its portal, or its turnout
		private IEnumerator BuildStretch(int cell, CellState state, RailStretch stretch)
		{
			GameObject holder = stretch.holder;
			float bodyRadius = body.radius, bodyScale = host.Scale;
			if (stretch.kind == RailKind.Portal)
			{
				lastStep = $"cell {cell}, portal";
				(string portalName, Dictionary<string, object> portalInputs) = PortalInputs(state.plan, stretch.portal);
				IEnumerator making = PortalTemplate(holder, portalName, portalInputs);
				while (making.MoveNext())
				{
					yield return making.Current;
				}
				if (holder)
				{
					Portal(holder.transform, state.plan, stretch.portal, portalName, bodyRadius, bodyScale);
				}
				yield return null;
				yield break;
			}
			if (stretch.kind == RailKind.Turnout)
			{
				// (the switch rails, frog and timbers where a line leaves another: the two tracks are stretches of their own)
				string turnoutName = TurnoutName(stretch.turnout.radius, stretch.turnout.side);
				lastStep = $"cell {cell}, turnout";
				IEnumerator making = TurnoutTemplate(holder, turnoutName);
				while (making.MoveNext())
				{
					yield return making.Current;
				}
				if (holder)
				{
					Turnout(holder.transform, state.plan, stretch.turnout, turnoutName, bodyRadius, bodyScale);
				}
				yield return null;
				yield break;
			}
			foreach (RailRun run in stretch.runs)
			{
				GeometryGraph graph = run.bored ? bore : run.structure ? viaductDeck : track;
				if (!graph || !holder)
				{
					continue;
				}
				lastStep = $"cell {cell}, {run.what}";
				int count = run.rail.Length;
				// A deck is drawn only where the ground has dropped clear of its depth: where the line is still on the ground the
				// ordinary track carries on (a deck's parapets would stand up out of the grass and its open end show as a bar)
				Vector3[] deckPoints = run.rail;
				int deckFirst = 0, deckLast = count - 1;
				List<Vector3[]> approaches = new List<Vector3[]>();
				if (run.structure && track && !run.bridged)
				{
					DeckEnds(run.rail, run.ground, 0, out deckPoints, out deckFirst, out deckLast, approaches);
				}
				// On a river bridge the deck is drawn only where the run carries on past it, the bridge's own girder and track over
				// the rest (the bridge is its cell's meeting, built with the cell's opening part)
				List<Vector3[]> decks = run.bridged ? OffBridge(run.rail, run.onBridge) : new List<Vector3[]> { deckPoints };
				foreach (Vector3[] approach in approaches)
				{
					IEnumerator laying = Run(holder.transform, track, EdgeKind.None, approach, 0, approach.Length, $"{run.what} Approach");
					while (laying.MoveNext())
					{
						yield return laying.Current;
					}
				}
				// A deck is laid in pieces, each without its parapet and kerb on a side where another line shares it (a turnout's
				// two tracks: DeckSides)
				bool deck = run.structure && !run.bored;
				List<(Vector3[] points, bool left, bool right)> pieces = new List<(Vector3[], bool, bool)>();
				foreach (Vector3[] whole in decks)
				{
					if (deck)
					{
						pieces.AddRange(DeckSides(whole));
					}
					else
					{
						pieces.Add((whole, true, true));
					}
				}
				foreach ((Vector3[] laid, bool left, bool right) in pieces)
				{
					Dictionary<string, object> extra = null;
					if (deck)
					{
						extra = ViaductInputs(state.plan);
						extra["Left Side"] = left ? 1f : 0f;
						extra["Right Side"] = right ? 1f : 0f;
					}
					IEnumerator laying = Run(holder.transform, graph, EdgeKind.None, laid, 0, laid.Length, run.what, materials: run.bored ? boreMaterials : null, appear: !run.bored, extra: extra);
					while (laying.MoveNext())
					{
						yield return laying.Current;
					}
					// (the object this very run made: the edges' own runs, on their lane, make theirs between this one's steps)
					if (run.bored && holder && lastRun && lastRun.transform.parent == holder.transform && !boreLamps.Holds(lastRun.transform))
					{
						stretch.bores.AddRange(merger.Merge(lastRun.transform, null, lastRun.layer));
						boreLamps.Add(lastRun, true);
					}
				}
				if (run.structure && pier && holder)
				{
					IEnumerator making = PierTemplate(holder);
					while (making.MoveNext())
					{
						yield return making.Current;
					}
					// (moved off the ways, rivers and other railways: LayoutEdges.Piers; their tiles noted, to go with the stretch)
					if (holder)
					{
						railPlacing = stretch.tiles;
						Piers(holder.transform, state.plan, run.rail, run.directions, run.ground, 0, run.piers, deckFirst, deckLast, run.what, run.onBridge);
						railPlacing = null;
					}
				}
				yield return null;
			}
		}

		/// The tiles of the piers being stood are noted here (only while Piers runs, which is one step)
		private List<LayoutTiles.Placed> railPlacing;

		/// One stretch taken away: its piers' tiles, its pooled pieces handed back, its merged meshes kept for the next, its
		/// object. It stays in its cell's list, to be built again when it is wanted
		private void RemoveStretch(int cell, CellState state, RailStretch stretch, bool whole = false)
		{
			stretch.built = false;
			// (whole: its cell is coming down, and the cell's tiles all go at once)
			for (int i = stretch.tiles.Count - 1; i >= 0 && !whole; i--)
			{
				tiles.Remove(stretch.tiles[i]);
			}
			stretch.tiles.Clear();
			toMerge.RemoveAll(m => m.piece == stretch);
			if (stretch.holder)
			{
				entryHolders.Remove(stretch.holder.transform);
				pool?.TakeBack(stretch.holder.transform);
				if (stretch.merged != null)
				{
					merger.TakeBack(stretch.merged);
				}
				else
				{
					// (a bore's runs were merged as they were made: those meshes are handed back below, not destroyed)
					MergedMeshes.DestroyMeshes(stretch.holder.transform, t => boreLamps.Holds(t));
				}
				stretch.holder.transform.SetParent(null, false);
				Destroy(stretch.holder);
			}
			merger.TakeBack(stretch.bores);
			stretch.bores.Clear();
			stretch.merged = null;
			stretch.holder = null;
		}

		/// A cell's colliders follow its ground's (docs: colliders by nearness, never height): on only where something that
		/// can collide is near or coming, as LayoutCellGround finds it. Everything a cell builds keeps its colliders made
		/// and baked, switched off; switching them costs the physics step alone, in the frame the ground's own come on
		private void OnCollisionChanged()
		{
			foreach (KeyValuePair<int, CellState> entry in built)
			{
				CellState state = entry.Value;
				bool on = ground.CollidesNear(entry.Key);
				if (state.colliding != on && state.holder)
				{
					state.colliding = on;
					SetColliders(state.holder.transform, on);
				}
			}
		}

		private static readonly List<Collider> CollidersFound = new List<Collider>();

		/// Every collider under something built, switched on or off (a pooled copy may come back either way, so both are set)
		private static void SetColliders(Transform root, bool on)
		{
			root.GetComponentsInChildren(true, CollidersFound);
			foreach (Collider collider in CollidersFound)
			{
				collider.enabled = on;
			}
			CollidersFound.Clear();
		}
	}
}
