using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The edges on the body's one loader (docs/cell-loading-plan.md, stages 2 and 4): they gather nothing and keep no
	/// line of their own. After each of the loader's rounds, and whenever the fine ground's cells change, each cell is
	/// sorted out (Sort): its opening part (its plan read, its ways laid on its ground, its railway and meetings) is asked
	/// for wherever its ground is, and its height index is then built down to the least range the window finds worth
	/// building there, a cursor moving down the list as the player nears or slows and back up, by the loader's keep rule,
	/// as they leave. An entry comes down by itself: its tiles, its objects and colliders, its merged meshes
	public partial class LayoutEdges
	{
		/// Something built that is merged by itself once it has dissolved in: a cell's opening part, or one run of wall,
		/// hedge or fence (so adding or taking away an entry never merges a cell again)
		private class Piece
		{
			public GameObject holder;
			public List<Mesh> merged;
		}

		/// One entry of a cell's index that stands, or is being built: its own object under the cell's (its run, its
		/// colliders), its tiles, and its own group in the tiles where it has one (a solar flower, which SolarFlowers
		/// follows by its group)
		private class Standing : Piece
		{
			public int group;
			public readonly List<LayoutTiles.Placed> tiles = new List<LayoutTiles.Placed>();
		}

		/// A cell as built: its opening part's object, and once that is done (opened) what its entries are built from (its
		/// plan, its index, where each run's points and each feature stand on the fine ground), the entries that stand
		/// (the first cursor of the index, and one more while it is being built), and whether it is hidden with its ground
		private class CellState : Piece
		{
			public bool opened, hidden;

			/// Whether its colliders are on: its ground collides near (LayoutCellGround.CollidesNear)
			public bool colliding;

			/// Its railway's stretches, each built and taken away by itself (LayoutEdges.Rail); empty until it is opened
			public List<RailStretch> rail = new List<RailStretch>();
			public CellPlan plan;
			public List<Entry> entries;
			public int[] entryFeatures;
			public List<(string what, EdgeKind kind, int from, int count, float length)> pieces;
			public Vector3[] featurePoints;
			public Vector3[][] runPoints;
			public int cursor;
			public readonly List<Standing> standing = new List<Standing>();

			/// The last entry that holds a sky tower (-1: none), and each feature's entry, made when first asked
			public int lastTower = -1;
			public int[] entryOf;

			public int Count => entries?.Count ?? 0;
		}

		private readonly Dictionary<int, CellState> built = new Dictionary<int, CellState>();

		/// The cells whose towers stand, for the skyline's stand-ins (CitySkyline.Tick reads it as "built"): a cell is here
		/// once its opening part is done and every entry holding a sky tower is built, and leaves when one comes down
		private readonly Dictionary<int, GameObject> towersStand = new Dictionary<int, GameObject>();

		/// The cells asked of the loader and not yet finished or taken back, each with its work's key there. A cell's work
		/// ends after each entry while other work waits, having asked for its next under its other key (the cell's number
		/// doubled, and one more), so the loader chooses again across cells every time
		private readonly Dictionary<int, long> asked = new Dictionary<int, long>();

		/// The edges are being destroyed: work the loader hands back is not tidied (everything goes with them)
		private bool closing;

		/// Entries waiting to come down, furthest first, and the most tiles taken away in one sorting (the rest wait for
		/// the next, a frame later): a field's patches are thousands of tiles, and a grace ends for many cells at once
		private readonly List<(int cell, int kept, float distance)> removals = new List<(int, int, float)>();
		private readonly List<int> spare = new List<int>();
		private const int MostRemoved = 3000;

		/// The entries' own objects, which a cell's merge leaves alone
		private readonly HashSet<Transform> entryHolders = new HashSet<Transform>();

		/// The tiles of the entry being built are noted here, to be taken away with it
		private List<LayoutTiles.Placed> placing;

		/// Groups in the tiles for the entries that need their own (past the cells' numbers), handed back when one goes
		private int nextGroup;
		private readonly Stack<int> spareGroups = new Stack<int>();

		private CellLoader loader;
		private int sortedRound;
		private int cellsMade;
		private readonly List<int> scratch = new List<int>();
		private readonly List<(Piece piece, float at)> toMerge = new List<(Piece, float)>();

		/// The loader's key for the merging, which is no cell's
		private const long MergeKey = -1;

		/// A cell not yet opened has no index, so nothing says how tall its things are: it takes its place in the order as
		/// if it held something this tall (m; a tree, a house)
		private const float UnopenedHeight = 10;

		/// The most cells kept built but hidden (their ground no longer fine); the furthest go first
		private const int KeptHidden = 48;

		/// Whether every cell due is built: the loader has made a round, the edges have sorted it out, and nothing of
		/// theirs that is guaranteed or in view is waiting or under way. What only enters view later doesn't count
		public bool Settled => !enabled || loader == null || !LayoutCellGround.On(body) || loader.Round > 0 && sortedRound == loader.Round && !fineChanged
			&& loader.DueIn(FrameBudget.Builder.Edges) == 0 && loader.DueIn(FrameBudget.Builder.Rail) == 0 && (skyline == null || skyline.NearSettled);

		/// For the debug readout (DebugOverlay): the cells being built (0 or 1) and those waiting on the loader, and the
		/// builds taken back before they finished, on every body since the game loaded
		public int Building => loader != null ? loader.UnderWay(FrameBudget.Builder.Edges) : 0;
		public int Waiting => loader != null ? loader.Waiting(FrameBudget.Builder.Edges) : 0;
		public static int Abandoned { get; private set; }

		/// Whether a cell's opening part is built and showing: its ways, its railway and its meetings
		public bool Opened(int cell) => built.TryGetValue(cell, out CellState state) && state.opened && !state.hidden;

		/// Whether a cell is opened and showing and every entry of its index standing at least this high (m) is built: for
		/// a stand-in, which stays until the real thing stands. False while the entry is still being built
		public bool BuiltDownTo(int cell, float height)
		{
			if (!built.TryGetValue(cell, out CellState state) || !state.opened || state.hidden)
			{
				return false;
			}
			// (the list is by range before height, and an orchard's trees are drawn less far than they stand: all are looked at)
			for (int i = state.cursor; i < state.Count; i++)
			{
				if (state.entries[i].height >= height)
				{
					return false;
				}
			}
			return true;
		}

		/// Whether one of a cell's features, by its number in the plan as the game completes it (LayoutEdges.Prepare), is
		/// built and showing
		public bool FeatureBuilt(int cell, int feature)
		{
			if (!built.TryGetValue(cell, out CellState state) || !state.opened || state.hidden || state.entryFeatures == null)
			{
				return false;
			}
			if (state.entryOf == null)
			{
				state.entryOf = new int[state.plan.features.Count];
				for (int e = 0; e < state.Count; e++)
				{
					Entry entry = state.entries[e];
					for (int i = entry.first; entry.kind == EntryKind.Features && i < entry.first + entry.count; i++)
					{
						state.entryOf[state.entryFeatures[i]] = e;
					}
				}
			}
			return feature >= 0 && feature < state.entryOf.Length && state.entryOf[feature] < state.cursor;
		}

		/// Whether a cell's sky towers all stand (true for an opened cell with none): what the skyline's stand-ins wait for
		public bool TowersBuilt(int cell) => towersStand.TryGetValue(cell, out GameObject holder) && holder && holder.activeInHierarchy;

		private void OnJudged()
		{
			Sort();
		}

		/// Every cell set against the loader's last round and the fine ground as it is now: what stands and is out of view
		/// past the grace comes down, entry by entry from the shortest; a cell whose ground is no longer fine is hidden as
		/// it is; and whatever is wanted and not built is asked of the loader, at its place in the order. Per cell per
		/// round, a few sums each; nothing per object or per frame
		private void Sort()
		{
			if (loader == null || !enabled || cells == null || !host.Ready)
			{
				return;
			}
			if (!ground)
			{
				ground = LayoutCellGround.For(body);
				if (!ground)
				{
					return;
				}
				ground.FineChanged += () => fineChanged = true;
				ground.CollisionChanged += OnCollisionChanged;
			}
			fineChanged = false;
			sortedRound = loader.Round;
			Riding();
			// The ground comes along the line too, while someone rides (the same set again costs the loader nothing)
			loader.WantGround(someoneRides ? riding : null);

			// What stands
			scratch.Clear();
			scratch.AddRange(built.Keys);
			spare.Clear();
			removals.Clear();
			foreach (int cell in scratch)
			{
				CellState state = built[cell];
				if (!ground.IsFine(cell))
				{
					if (!state.opened)
					{
						// (half opened: what it lays it lays on the fine ground shown)
						TakeDown(cell);
						continue;
					}
					TakeBack(cell);
					TakeBackRail(cell, state);
					Show(cell, state, false);
					spare.Add(cell);
					continue;
				}
				Show(cell, state, true);
				if (!state.opened)
				{
					continue;
				}
				// Back up the list: an entry drawn less far than the cell's keep range has been out of view for the grace
				float keep = loader.KeepRange(cell);
				int kept = state.cursor;
				while (kept > 0 && state.entries[kept - 1].range < keep)
				{
					kept--;
				}
				if (kept < state.cursor)
				{
					removals.Add((cell, kept, loader.Distance(cell)));
				}
				SortRail(cell, state);
			}
			// Taken down furthest first, what is nearest to view last, and no more than so many tiles in one sorting
			if (removals.Count > 1)
			{
				removals.Sort((a, b) => b.distance.CompareTo(a.distance));
			}
			int removed = 0;
			foreach ((int cell, int kept, float _) in removals)
			{
				CellState state = built[cell];
				TakeBack(cell);
				for (int i = state.standing.Count - 1; i >= kept && removed < MostRemoved; i--)
				{
					removed += state.standing[i].tiles.Count + 1;
					RemoveEntry(cell, state, i);
				}
				Towers(cell, state);
				if (removed >= MostRemoved)
				{
					// (the rest when the cells are next sorted out: next frame)
					fineChanged = true;
					break;
				}
			}
			// The furthest hidden go, beyond the most kept: none kept on a world the camera has left (Majeric, 2026-11-20:
			// "Yes, edges too"), as the ground keeps none there
			int most = loader.Away ? 0 : KeptHidden;
			if (spare.Count > most)
			{
				Vector3 at = loader.Centre;
				spare.Sort((a, b) => Vector3.Distance(cells.Seeds[b], at).CompareTo(Vector3.Distance(cells.Seeds[a], at)));
				for (int i = 0; i < spare.Count - most; i++)
				{
					TakeDown(spare[i]);
				}
			}

			// What was asked for and is wanted no more (its ground neither there nor coming): it would wait for ever
			scratch.Clear();
			scratch.AddRange(asked.Keys);
			foreach (int cell in scratch)
			{
				if (!ground.IsFine(cell) && !loader.GroundWanted(cell) && !riding.Contains(cell))
				{
					TakeBack(cell);
					if (built.TryGetValue(cell, out CellState state) && !state.opened)
					{
						TakeDown(cell);
					}
				}
			}

			// What is wanted: the round's cells whose ground is there or coming, and any other fine cell
			IReadOnlyList<int> round = loader.InRound;
			for (int i = 0; i < round.Count; i++)
			{
				if (ground.IsFine(round[i]) || loader.GroundWanted(round[i]))
				{
					Want(round[i]);
				}
			}
			foreach (int cell in ground.FineCells)
			{
				if (!loader.Reached(cell) && ground.IsFine(cell))
				{
					Want(cell);
				}
			}
			// (and the cells a train is on or coming to, whose ground the loader may not have asked for yet: the work waits
			// for that ground, and does not hold the loading screen while it is not wanted)
			foreach (int cell in riding)
			{
				if (!ground.IsFine(cell) && !loader.GroundWanted(cell))
				{
					Want(cell);
				}
			}
		}

		/// One cell asked of the loader if it has anything left to build now: its opening part, or the next entries of its
		/// index down to the least range worth building there. Guaranteed cells (the camera's own and its neighbours) in
		/// the guarantee's class, in full; the rest by when they enter view and how big they stand
		private void Want(int cell, bool handingOn = false)
		{
			built.TryGetValue(cell, out CellState state);
			if (state != null && state.hidden)
			{
				return;
			}
			bool open = state == null || !state.opened;
			bool more = !open && state.cursor < state.Count && state.entries[state.cursor].range >= loader.LeastRange(cell);
			bool has = asked.TryGetValue(cell, out long key);
			if (!open && !more)
			{
				// (work under way stops by itself at the first entry that no longer passes; work only waiting is taken back)
				if (has && !loader.Running(FrameBudget.Builder.Edges, key))
				{
					TakeBack(cell);
				}
				return;
			}
			// (a cell a train is on or coming to has its opening part, where its railway is laid out, before everything else)
			bool ridden = open && riding.Contains(cell);
			LoadClass rank = ridden || loader.Guaranteed(cell) ? LoadClass.Guarantee : LoadClass.View;
			float enters = ridden ? 0 : open ? loader.Enters(cell) : loader.Enters(cell, state.entries[state.cursor].range);
			float tallest = open ? UnopenedHeight : Mathf.Min(state.entries[state.cursor].height, LayoutTiles.FarReach);
			float size = tallest / Mathf.Max(1, loader.Distance(cell)) * loader.Weight(cell);
			if (has && !handingOn && loader.Reorder(FrameBudget.Builder.Edges, key, rank, enters, size))
			{
				return;
			}
			// (handing on: the work under way is ending, and its next is asked under the cell's other key)
			long next = has && handingOn ? key ^ 1 : cell * 2L;
			// (work that threw is refused for a while: it is asked for again then, not at once and not every round)
			if (loader.Failed(FrameBudget.Builder.Edges, next))
			{
				asked.Remove(cell);
				return;
			}
			asked[cell] = next;
			loader.Ask(FrameBudget.Builder.Edges, next, rank, enters, size, () => Load(cell), () => Abandon(cell), cell);
		}

		/// A cell's work taken back from the loader: waiting, it is forgotten; under way, what it had half made comes down (Abandon)
		private void TakeBack(int cell)
		{
			if (asked.Remove(cell, out long key))
			{
				loader.Cancel(FrameBudget.Builder.Edges, key);
			}
		}

		/// One cell's work, stepped by the loader: its opening part if that isn't built, or the next entry of its index if
		/// that is worth building where the camera is now. With other work waiting on the lane it then ends, having asked
		/// for its own next at that entry's place in the order (Want): so the loader chooses across cells after every
		/// entry, a far town's hundredth house never built before the next cell's tower, and the camera's own cell never
		/// waiting behind another's index. With nothing else waiting it carries straight on
		private IEnumerator Load(int cell)
		{
			if (!built.TryGetValue(cell, out CellState state))
			{
				state = new CellState { holder = new GameObject($"Cell {cell}") { layer = gameObject.layer } };
				state.holder.transform.SetParent(group, false);
				built[cell] = state;
			}
			if (!state.opened)
			{
				IEnumerator opening = Open(cell, state);
				while (opening.MoveNext())
				{
					yield return opening.Current;
				}
				state.opened = true;
				cellsMade++;
				toMerge.Add((state, Time.time + MergeAfter));
				Towers(cell, state);
				state.colliding = ground && ground.CollidesNear(cell);
				SetColliders(state.holder.transform, state.colliding);
				// (its railway's stretches are asked for when the cells are next sorted out: next frame)
				fineChanged |= state.rail.Count > 0;
				RefreshLog.Write("edges", $"cell {cell} opened, {state.Count} entries in its index");
				if (HandOn(cell))
				{
					yield break;
				}
				yield return null;
			}
			while (state.cursor < state.Count && state.entries[state.cursor].range >= loader.LeastRange(cell))
			{
				int index = state.cursor;
				Entry entry = state.entries[index];
				Standing standing = new Standing { holder = new GameObject(entry.what) { layer = gameObject.layer }, group = cell };
				standing.holder.transform.SetParent(state.holder.transform, false);
				entryHolders.Add(standing.holder.transform);
				if (entry.ownGroup)
				{
					standing.group = spareGroups.Count > 0 ? spareGroups.Pop() : cells.Count + nextGroup++;
				}
				state.standing.Add(standing);
				lastStep = $"cell {cell}, {entry.what}";
				placing = standing.tiles;
				IEnumerator building = BuildEntry(cell, state, index, standing);
				while (building.MoveNext())
				{
					yield return building.Current;
				}
				placing = null;
				state.cursor = index + 1;
				SetColliders(standing.holder.transform, state.colliding);
				if (entry.kind == EntryKind.Run)
				{
					toMerge.Add((standing, Time.time + MergeAfter));
				}
				Towers(cell, state);
				if (HandOn(cell))
				{
					yield break;
				}
			}
			asked.Remove(cell);
		}

		/// Whether a cell's work should end here for the loader to choose again: other work waits on the lane, and the
		/// cell has asked for its own next (if it has any) at its place in the order
		private bool HandOn(int cell)
		{
			if (loader.Waiting(FrameBudget.Builder.Edges) == 0)
			{
				return false;
			}
			Want(cell, true);
			// (nothing more wanted of it now: its key is let go with the work that is ending)
			if (asked.TryGetValue(cell, out long key) && loader.Running(FrameBudget.Builder.Edges, key))
			{
				asked.Remove(cell);
			}
			return true;
		}

		/// A cell's work was taken back, or threw, while under way: a cell half opened comes down whole (what it lays it
		/// lays together); an opened one loses only the entry it was building
		private void Abandon(int cell)
		{
			Abandoned++;
			placing = null;
			if (closing)
			{
				return;
			}
			asked.Remove(cell);
			if (!built.TryGetValue(cell, out CellState state))
			{
				return;
			}
			if (!state.opened)
			{
				TakeDown(cell);
			}
			else if (state.standing.Count > state.cursor)
			{
				RemoveEntry(cell, state, state.standing.Count - 1);
			}
		}

		/// One entry of a cell's index built: a run of wall, hedge or fence, or its features one after another in the plan's
		/// order, under its own object and with its tiles noted, so it can be taken away by itself
		private IEnumerator BuildEntry(int cell, CellState state, int index, Standing standing)
		{
			Entry entry = state.entries[index];
			if (entry.kind == EntryKind.Run)
			{
				(string what, EdgeKind kind, int _, int _, float _) = state.pieces[entry.first];
				IEnumerator run = BuildRun(cell, standing.holder, what, kind, state.runPoints[index]);
				while (run.MoveNext())
				{
					yield return run.Current;
				}
				yield break;
			}
			for (int i = entry.first; i < entry.first + entry.count; i++)
			{
				int f = state.entryFeatures[i];
				IEnumerator feature = BuildFeature(cell, standing.group, standing.holder, state.plan, f, state.featurePoints[f]);
				while (feature.MoveNext())
				{
					yield return feature.Current;
				}
			}
		}

		/// What a cell's entries are built from, kept once its opening part is done: the plan and its index, and of the
		/// points on the ground only the features' and each run's own (the ways' and the railway's, most of them, are let go)
		private static void KeepForEntries(CellState state, Prepared prepared, Vector3[] points)
		{
			state.plan = prepared.plan;
			state.entries = prepared.entries;
			state.entryFeatures = prepared.entryFeatures;
			state.pieces = prepared.pieces;
			state.featurePoints = new Vector3[prepared.plan.features.Count];
			System.Array.Copy(points, prepared.featureStart, state.featurePoints, 0, state.featurePoints.Length);
			state.runPoints = new Vector3[state.entries.Count][];
			for (int e = 0; e < state.entries.Count; e++)
			{
				Entry entry = state.entries[e];
				if (entry.tower)
				{
					state.lastTower = e;
				}
				if (entry.kind != EntryKind.Run)
				{
					continue;
				}
				(string _, EdgeKind _, int from, int count, float _) = prepared.pieces[entry.first];
				state.runPoints[e] = new Vector3[count];
				System.Array.Copy(points, from, state.runPoints[e], 0, count);
			}
			prepared.directions = null;
			prepared.rails = null;
		}

		/// A tile of the entry being built, noted so the entry can take it away again
		private LayoutTiles.Placed Place(int group, int kit, Matrix4x4 local)
		{
			LayoutTiles.Placed tile = tiles.Add(group, kit, local);
			if (tile != null)
			{
				placing?.Add(tile);
			}
			return tile;
		}

		/// One entry taken away, the last that stands in its cell: its tiles, its flowers, its pooled colliders handed back,
		/// its merged meshes kept for the next, its object
		private void RemoveEntry(int cell, CellState state, int index, bool whole = false)
		{
			Standing standing = state.standing[index];
			state.standing.RemoveAt(index);
			state.cursor = Mathf.Min(state.cursor, index);
			// (whole: its cell is coming down, and the cell's tiles all go at once)
			for (int i = standing.tiles.Count - 1; i >= 0 && !(whole && standing.group == cell); i--)
			{
				tiles.Remove(standing.tiles[i]);
			}
			if (standing.group != cell)
			{
				tiles.Remove(standing.group);
				flowers.Remove(standing.group);
				windRotors.Remove(standing.group);
				spareGroups.Push(standing.group);
			}
			toMerge.RemoveAll(m => m.piece == standing);
			if (standing.holder)
			{
				entryHolders.Remove(standing.holder.transform);
				pool?.TakeBack(standing.holder.transform);
				if (standing.merged != null)
				{
					merger.TakeBack(standing.merged);
				}
				else
				{
					MergedMeshes.DestroyMeshes(standing.holder.transform, null);
				}
				// (out from under its cell at once: the cell's own taking down must not find its meshes again)
				standing.holder.transform.SetParent(null, false);
				Destroy(standing.holder);
			}
		}

		/// A cell's edges taken down whole: its entries, then its opening part
		private void TakeDown(int cell)
		{
			if (!built.Remove(cell, out CellState state))
			{
				TakeBack(cell);
				return;
			}
			TakeBack(cell);
			TakeBackRail(cell, state);
			for (int i = state.standing.Count - 1; i >= 0; i--)
			{
				RemoveEntry(cell, state, i, true);
			}
			foreach (RailStretch stretch in state.rail)
			{
				RemoveStretch(cell, state, stretch, true);
			}
			if (state.holder)
			{
				pool?.TakeBack(state.holder.transform);
				if (state.merged != null)
				{
					merger.TakeBack(state.merged);
				}
				else
				{
					MergedMeshes.DestroyMeshes(state.holder.transform, null);
				}
				Destroy(state.holder);
			}
			tiles?.Remove(cell);
			flowers.Remove(cell);
			windRotors.Remove(cell);
			towersStand.Remove(cell);
			toMerge.RemoveAll(m => m.piece == state);
		}

		/// A cell shown or hidden with its ground, as it is: back in a moment (the player turning round), it shows again
		/// rather than being built and faded in again
		private void Show(int cell, CellState state, bool shown)
		{
			if (state.hidden != shown)
			{
				return;
			}
			state.hidden = !shown;
			if (state.holder)
			{
				state.holder.SetActive(shown);
			}
			tiles?.Shown(cell, shown);
			foreach (Standing standing in state.standing)
			{
				if (standing.group != cell)
				{
					tiles?.Shown(standing.group, shown);
				}
			}
		}

		/// Whether a cell's towers stand, noted for the skyline
		private void Towers(int cell, CellState state)
		{
			if (state.opened && state.cursor > state.lastTower && state.holder)
			{
				towersStand[cell] = state.holder;
			}
			else
			{
				towersStand.Remove(cell);
			}
		}

		/// The merging asked of the loader, when something has dissolved in: on the edges' lane, so it
		/// never runs under a build, and inside the shared budget. Not due for the loading screen (it enters "soon")
		private void AskMerge()
		{
			if (loader != null && !loader.Asked(FrameBudget.Builder.Edges, MergeKey))
			{
				loader.Ask(FrameBudget.Builder.Edges, MergeKey, LoadClass.View, 0.01f, 1, Merging);
			}
		}

		/// What has dissolved in merged, a piece a step: a cell's opening part into a mesh per material (its entries' own
		/// objects left alone), a run of wall, hedge or fence by itself
		private IEnumerator Merging()
		{
			while (toMerge.Count > 0 && toMerge[0].at <= Time.time)
			{
				Piece piece = toMerge[0].piece;
				toMerge.RemoveAt(0);
				if (piece.holder && piece.merged == null)
				{
					using (MergeMarker.Auto())
					{
						piece.merged = piece is Standing
							? merger.Merge(piece.holder.transform, t => pool != null && pool.Holds(t) || boreLamps.Holds(t), ReachLayers.Landscape)
							: merger.Merge(piece.holder.transform, t => pool != null && pool.Holds(t) || boreLamps.Holds(t) || entryHolders.Contains(t), ReachLayers.Landscape);
					}
					yield return null;
				}
			}
		}
	}
}
