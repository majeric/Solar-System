using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// How urgent a piece of loading is: the loader steps all of one before any of the next
	public enum LoadClass
	{
		/// The ground itself: everything else is laid on it
		Ground,

		/// What must stand whatever the speed: the camera's own cell and its neighbours, the track under a train
		Guarantee,

		/// The rest, by the window of view: what enters view soonest first, the bigger on screen first
		View,
	}

	/// The one judgement and the one queue of a body's cell loading (docs/cell-loading-plan.md, sections 1 and 6). One per
	/// body with a layout (CellLoader.For), for Humble Abode and Fair Weather alike.
	///
	/// THE JUDGEMENT. Each frame it follows the main camera in the body's own frame and smooths its velocity over the
	/// land (ViewWindow). On a round (the camera moved Recentre, its velocity changed enough, a builder asked with
	/// Rejudge, a jump, or a grace ran out) it floods out from the camera's cell over the neighbours, as far as anything
	/// is built and further along the camera's course, and holds for every cell reached: Distance, GroundDistance and
	/// GroundWanted (the ground's own rule, unchanged), LeastRange and LeastHeight (the least thing worth building
	/// there), Guaranteed, Enters, KeepRange and Keep (what already stands), Weight. Then it raises Judged. Nothing is
	/// judged per object or per frame.
	///
	/// THE QUEUE. Builders gather nothing and keep no queue. In their Judged handler they Ask for work and Cancel what is
	/// no longer wanted; the loader starts and steps the work inside FrameBudget.Milliseconds a frame, in this order: class
	/// Ground, then Guarantee, then View by enters-soonest and the bigger first. A lane runs one piece of work at a time
	/// unless its builder says otherwise (SetLane), as a builder's coroutines share its state.
	///
	/// THE GROUND SEAM. A builder whose work is laid on the fine ground asks ahead, for every cell that is GroundWanted,
	/// and passes that cell as groundCell: the loader holds the work until LayoutCellGround has the cell fine and starts
	/// it then. It does not wait to ask until the cell is fine. The loader listens to the ground's FineChanged and makes
	/// a round at once, so Settled is never true between the ground arriving and what stands on it being asked for.
	///
	/// A BUILDER'S COROUTINE is what it was: it yields null (or anything) between steps small enough for the budget,
	/// yields FrameBudget.Wait when it waits on a worker, a job or the GPU (it is then left until the next frame and the
	/// loader goes on to other work), asks FrameBudget.Has(its lane) inside a long step, and steps its own nested
	/// coroutines itself (the loader looks only at what the outer one yields). Work abandoned is simply never stepped
	/// again: nothing is disposed, so the builder tidies up in the abandoned callback.
	///
	/// It runs after everything else in the frame: the camera is followed in LateUpdate, once the game has moved it, and
	/// the round and the stepping are in Update, so Judged and every build step come in Update as the builders' always did
	[DefaultExecutionOrder(10000)]
	public class CellLoader : MonoBehaviour
	{
		/// Set false before play for no loaders at all
		public static bool Enabled = true;

		/// The camera has moved this far since the last round (m): a new round. Settable in play
		public static float Recentre = 40;

		/// The smoothed velocity has changed this much since the last round (m/s), or by this share of what it was if that
		/// is more (speed and heading alike): a new round. Settable in play
		public static float VelocityChange = 3, VelocityShare = 0.2f;

		/// The least time between rounds (s), but for a jump and Rejudge. Settable in play
		public static float Every = 0.25f;

		/// A step in one frame that changes the camera's velocity by more than this (m/s) and is longer than JumpStep (m)
		/// is a jump, not flight: the speed is reset, not smoothed. Settable in play
		public static float JumpSpeed = 1500, JumpStep = 20;

		/// The camera's own cell and its neighbours are guaranteed while the camera is within this of the own cell's
		/// nearest part (m): that is where the colliders are needed. High over the land nothing is. Settable in play
		public static float GuaranteeWithin = 150;

		/// Higher than this over the body's datum, and the furthest reach besides (m), nothing is judged: no ground stands
		/// higher, so nothing can be in range
		public static float Highest = 1500;

		/// The share of each frame's budget kept for the classes under the most urgent one that has work, between them
		/// and in their order: so the edges and woods still move, slowly, while the ground has a long round. Settable in play
		public static double Floor = 0.25;

		/// Entering view within this of each other (s) counts as together, the bigger then first. Settable in play
		public static float EntersStep = 0.25f;

		/// The body this loads on
		public ILayoutHost host;

		private static readonly List<CellLoader> Live = new();
		private static readonly HashSet<CelestialBody> Without = new();

		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		private CelestialBody body;
		private ISurface surface;
		private WorldCells cells;
		private float seedLevel;
		private LayoutCellGround ground;
		private float groundAskedAt, madeAt;
		private bool noGround;

		/// A body whose fine ground has not shown itself this long after the loader was made (s) has none: nothing waits
		/// for it
		private const float NoGroundAfter = 5;

		// ------------------------------------------------------------------ the camera

		private bool tracked;
		private bool jumped = true;
		private Vector3 last;
		private Vector3 lastWorld;
		private Vector3 lookNow;

		/// Frames still to pass over after the floating origin's shift, whether the last frame was passed over, and the
		/// time passed over (s)
		private int skip;
		private bool skipped;
		private float unsampled;

		/// The camera moving this far in the world in one frame (m) is the floating origin's shift (EndlessManager shifts
		/// at 1,000 m from the origin, in FixedUpdate, the rigidbodies' poses)
		private const float ShiftStep = 500;
		private Vector3 velocity;
		private float height;

		// ------------------------------------------------------------------ a round

		private int round;
		private bool rejudge;
		private bool empty = true;

		/// Whether the camera is too far from the body to be followed (LateUpdate)
		private bool away;

		/// Whether the camera has left for somewhere out of the body's reach: the builders take down what they hold
		public bool Away => away;
		private float nextRound;
		private Vector3 judgedAt;
		private Vector3 judgedVelocity;
		private bool judgedStanding;
		private float furthest;

		/// Each cell: the round it was last judged in, and what was found
		private int[] roundOf;
		private float[] distance;
		private float[] groundDistance;
		private float[] least;
		private float[] enters;
		private float[] weight;
		private bool[] guaranteed;

		/// Each cell's middle on its ground and its reach from it, worked out when first met (reach under 0: not yet)
		private Vector3[] middle;
		private float[] extent;

		/// The keep rule's clock: the least InViewRange each cell has had in this stretch of time and in the one before,
		/// each a grace long, so what stands is kept at least a grace and at most two after it leaves view
		private float[] keepNow;
		private float[] keepWas;
		private readonly List<int> kept = new();
		private float stretchEnds;
		private bool relaxing;

		private List<int> judged = new();
		private List<int> before = new();
		private readonly List<int> left = new();
		private int[] open;
		private readonly System.Diagnostics.Stopwatch roundClock = new();
		private double roundMs, worstRoundMs;

		// ------------------------------------------------------------------ making

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		private static void Reset()
		{
			Live.Clear();
			Without.Clear();
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.WithRing())
			{
				Make(host);
			}
		}

		/// A body's loader, made if the body has a layout and none yet; null for a body without a layout, out of play or
		/// with Enabled false. Safe from any builder's Start: the loader is ready to be asked as soon as it is returned
		/// (it has judged nothing until its first round: every cell answers "not in the round")
		public static CellLoader For(CelestialBody body)
		{
			if (!body)
			{
				return null;
			}
			foreach (CellLoader loader in Live)
			{
				if (loader.body == body)
				{
					return loader;
				}
			}
			if (!Enabled || !Application.isPlaying || Without.Contains(body))
			{
				return null;
			}
			foreach (ILayoutHost host in LayoutHosts.WithRing())
			{
				if (host.Body == body)
				{
					return Make(host);
				}
			}
			Without.Add(body);
			return null;
		}

		/// Every loader there is
		public static IReadOnlyList<CellLoader> All => Live;

		private static CellLoader Make(ILayoutHost host)
		{
			foreach (CellLoader loader in Live)
			{
				if (loader.body == host.Body)
				{
					return loader;
				}
			}
			CellLoader made = new GameObject("Cell Loader").AddComponent<CellLoader>();
			made.host = host;
			made.body = host.Body;
			made.transform.SetParent(host.Body.transform, false);
			Live.Add(made);
			made.Read();
			return made;
		}

		private void Read()
		{
			for (int i = 0; i < lanes.Length; i++)
			{
				lanes[i] = new LaneState();
			}
			surface = host.Surface;
			madeAt = Time.unscaledTime;
			string cellsPath = $"{Folder}/{body.bodyName} Cells.bytes";
			if (!System.IO.File.Exists(cellsPath))
			{
				note = "The world layout isn't built (the World Layout window makes it)";
				return;
			}
			cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(cellsPath));
			cells.Surface = surface;
			seedLevel = surface.Level(cells.Seeds[0]);
			// The seed index is made on first use: now, not in the first round
			cells.CellAt(cells.Seeds[0]);
			int count = cells.Count;
			roundOf = new int[count];
			distance = new float[count];
			groundDistance = new float[count];
			least = new float[count];
			enters = new float[count];
			weight = new float[count];
			guaranteed = new bool[count];
			middle = new Vector3[count];
			extent = new float[count];
			keepNow = new float[count];
			keepWas = new float[count];
			open = new int[count];
			for (int c = 0; c < count; c++)
			{
				extent[c] = -1;
				keepNow[c] = keepWas[c] = float.PositiveInfinity;
			}
		}

		private void OnDestroy()
		{
			Live.Remove(this);
			if (ground)
			{
				ground.FineChanged -= OnFineChanged;
			}
		}

		/// The body's fine ground, once it has started: looked for twice a second until found. Its changes start a round
		/// (the seam between an entry and its ground: a cell newly fine is judged, and asked for, at once), and Settled is
		/// false until that round is made
		private void FindGround()
		{
			if (ground || Time.unscaledTime < groundAskedAt || !LayoutCellGround.On(body))
			{
				return;
			}
			groundAskedAt = Time.unscaledTime + 0.5f;
			ground = LayoutCellGround.For(body);
			if (ground)
			{
				noGround = false;
				ground.FineChanged += OnFineChanged;
				OnFineChanged();
			}
			else if (!noGround && Time.unscaledTime - madeAt > NoGroundAfter)
			{
				noGround = true;
				OnFineChanged();
			}
		}

		private void OnFineChanged()
		{
			rejudge = true;
			foreach (LaneState lane in lanes)
			{
				lane.stale = true;
			}
		}

		// ------------------------------------------------------------------ what a builder reads

		/// The body's cells, as the loader read them (the builders hold their own copies of the same file)
		public WorldCells Cells => cells;

		/// Raised after every round, once every cell's answers are set. A builder's handler compares what it holds with
		/// the answers and calls Ask and Cancel; it must not call Rejudge. A builder that becomes ready later (its plan
		/// read, its graphs loaded) reads the present answers at once, or calls Rejudge for a round of its own
		public event Action Judged
		{
			add
			{
				if (value != null)
				{
					judgedHandlers.Add(value);
				}
			}
			remove => judgedHandlers.Remove(value);
		}

		/// Judged's handlers, called one by one so that one that throws does not silence the rest
		private readonly List<Action> judgedHandlers = new();
		private double handlersMs, worstHandlersMs;

		/// Raised when a cell is to be built again as its plan's tuning has changed (Rebuild): each builder takes down what
		/// it holds of the cell and asks for it again, and it goes back in at its place in the order
		public event Action<int> Rebuilt;

		/// The number of the last round; 0 before the first. A builder may keep it to tell whether it has seen a round
		public int Round => round;

		/// The window of the last round: where the camera was (the body's own frame) and how it moved
		public ViewWindow Window { get; private set; }

		/// The window as of this frame (the smoothed velocity now): for a railway's loader, which looks along its line
		/// between rounds
		public ViewWindow WindowNow => new(last, velocity, Window.Look);

		/// The cell under the camera in the last round, or -1 (too high, or off the layout)
		public int CameraCell { get; private set; } = -1;

		/// The point under the camera at the seeds' level in the last round (the body's own frame): what the fine ground
		/// measured its reach from, and still does (GroundDistance)
		public Vector3 Centre { get; private set; }

		/// The camera's height over the body's datum in the last round (m, by ISurface.Level)
		public float Height => height;

		/// The cells of the last round, the camera's own first, then outward in the flood's order. Not copied: read it in
		/// the Judged handler or straight after, never across a frame
		public IReadOnlyList<int> InRound => judged;

		/// The cells of the round before that are not in this one. They answer as cells never judged do, but for KeepRange
		public IReadOnlyList<int> LeftRound => left;

		/// Whether a cell was reached by the last round. One that was not answers: Distance, GroundDistance, LeastRange,
		/// LeastHeight and Enters infinity, Guaranteed and GroundWanted false, Weight 0
		public bool Reached(int cell) => roundOf != null && cell >= 0 && cell < roundOf.Length && round > 0 && roundOf[cell] == round;

		/// From the camera itself to the cell's middle on its ground (m)
		public float Distance(int cell) => Reached(cell) ? distance[cell] : float.PositiveInfinity;

		/// From the point under the camera to the cell's seed, both at the seeds' level (m): the fine ground's measure
		public float GroundDistance(int cell) => Reached(cell) ? groundDistance[cell] : float.PositiveInfinity;

		/// How far the fine ground reaches on this body now (m): LayoutCellGround.Reach, or the host's if that is less
		public float GroundReach => Mathf.Min(LayoutCellGround.Reach, host.GroundReach);

		/// Whether the camera is low enough for any fine ground (the old flat ceiling, kept for the ground)
		public bool GroundInReach => CameraCell >= 0 && Mathf.Abs(height) <= Highest;

		/// The ground's rule, unchanged (the ground is the exception to the window): whether a cell's seed is within the
		/// fine ground's reach of the point under the camera, speed and direction playing no part. The margin a cell
		/// already shown is given past the reach stays the ground's own: it adds it with GroundDistance
		/// Or it is one of the cells asked for with WantGround
		public bool GroundWanted(int cell) => Reached(cell) && (wantedGround.Contains(cell) || GroundInReach && groundDistance[cell] < GroundReach);

		private readonly HashSet<int> wantedGround = new();

		/// Ground asked for beyond the ground's own rule: the cells along a train's line ahead (the railway's loader, each
		/// round, as far as the train's speed times the time a cell takes to build), so the ground comes along the line's
		/// own curve. From the next round, and until called again with another set (an empty one, or null, clears it),
		/// each of these cells is in InRound and judged even past the flood, is GroundWanted, and is Guaranteed (so
		/// everything on it is built in full, in class Guarantee). A new set starts a round at once; the same set again
		/// costs nothing, so it may be called from a Judged handler every round. GroundWants counts the changes
		public void WantGround(IReadOnlyCollection<int> cells)
		{
			int count = cells?.Count ?? 0;
			bool same = count == wantedGround.Count;
			if (same && count > 0)
			{
				foreach (int cell in cells)
				{
					if (!wantedGround.Contains(cell))
					{
						same = false;
						break;
					}
				}
			}
			if (same)
			{
				return;
			}
			wantedGround.Clear();
			if (cells != null)
			{
				foreach (int cell in cells)
				{
					if (roundOf != null && cell >= 0 && cell < roundOf.Length)
					{
						wantedGround.Add(cell);
					}
				}
			}
			GroundWants++;
			rejudge = true;
		}

		/// How many times the set asked for with WantGround has changed: the fine ground plans a round when it has
		public int GroundWants { get; private set; }

		/// The least draw range worth building in a cell now (m): an entry drawn at least this far (LayoutTiles.RangeOf
		/// of its height, PaintedReach for crops and wild plants, a wood's own reach) is built, one drawn less far is not.
		/// 0 for a guaranteed cell: everything. Infinity: nothing (not reached, or behind with BehindDwell infinite)
		public float LeastRange(int cell) => Reached(cell) ? least[cell] : float.PositiveInfinity;

		/// The same as a height (m): build a cell's entries tallest first down to this. LeastRange over
		/// LayoutTiles.RangePerMetre; infinity when LeastRange is past LayoutTiles.FarReach, as nothing is drawn that far
		/// by its height. An entry whose range is not from its height (crops, a wood) compares with LeastRange instead
		public float LeastHeight(int cell)
		{
			float range = LeastRange(cell);
			return range > LayoutTiles.FarReach ? float.PositiveInfinity : range / LayoutTiles.RangePerMetre;
		}

		/// Whether a cell is the camera's own or one of its neighbours with the camera near the ground: built in full
		/// whatever the speed, in class Guarantee
		public bool Guaranteed(int cell) => Reached(cell) && guaranteed[cell];

		/// In how many seconds the tallest thing a cell could hold (one drawn to LayoutTiles.FarReach) enters view: 0 if in
		/// view now, infinity if never on this course
		public float Enters(int cell) => Reached(cell) ? enters[cell] : float.PositiveInfinity;

		/// The same for an entry of the cell drawn to a range (m), worked out now from the last round's window
		public float Enters(int cell, float range)
		{
			if (!Reached(cell))
			{
				return float.PositiveInfinity;
			}
			Window.Sees(middle[cell], extent[cell], range, out float seconds, out float _);
			return seconds;
		}

		/// The keep rule for what already stands in a cell (m): an entry drawn at least this far is kept, one drawn less
		/// far has been out of view for a grace (ViewWindow.Grace: longer on foot) and comes down. Never more than
		/// LeastRange, so nothing wanted is ever taken down; 0 for a guaranteed cell. Infinity: nothing is kept (never in
		/// view, or the grace is over). It goes on answering for a cell that has left the round. A jump forgets it all
		public float KeepRange(int cell)
		{
			if (keepNow == null || cell < 0 || cell >= keepNow.Length)
			{
				return float.PositiveInfinity;
			}
			float keep = Mathf.Min(keepNow[cell], keepWas[cell]);
			return Reached(cell) ? Mathf.Min(keep, least[cell]) : keep;
		}

		/// Whether an entry of a cell drawn to a range that already stands is kept
		public bool Keep(int cell, float range) => range >= KeepRange(cell);

		/// Whether anything at all that stands in a cell is kept (its tallest things): false, the whole cell comes down
		public bool Keep(int cell) => KeepRange(cell) <= furthest;

		/// How much a cell counts in the order for where the camera looks: 1 ahead of the look, 0.5 behind. A builder
		/// multiplies it into the size it gives Ask. For the order only, never whether
		public float Weight(int cell) => Reached(cell) ? weight[cell] : 0;

		/// A cell's middle on its ground (its seed lifted to the cell's mean height) and its reach from it (m), in the
		/// body's own frame: what the judgement measures to
		public Vector3 Middle(int cell)
		{
			Measure(cell);
			return middle[cell];
		}

		public float Extent(int cell)
		{
			Measure(cell);
			return extent[cell];
		}

		/// The furthest anything is judged from the camera (m): the woods' reach, the fine ground's with its margin, or the
		/// furthest a tile is drawn, whichever is most, and anything more a builder asked for (WantReach)
		public float Furthest => Mathf.Max(Mathf.Max(host.WoodReach, GroundReach + LayoutCellGround.Margin), Mathf.Max(LayoutTiles.FarReach, wantedReach));

		private float wantedReach;

		/// A builder that builds further than Furthest says how far (m), once (the stand-ins past the fine ground)
		public void WantReach(float metres)
		{
			if (metres > wantedReach)
			{
				wantedReach = metres;
				rejudge = true;
			}
		}

		/// A new round next frame, whatever the camera has done: for a builder that has just become ready, or whose own
		/// rule changed (a reach set in play). Not from a Judged handler
		public void Rejudge()
		{
			rejudge = true;
		}

		/// The camera has been put somewhere else (F7, a test site, boarding, a teleport): the speed is reset rather than
		/// smoothed across the gap, what was kept at the old place is forgotten, and a round follows at once. Call it
		/// just before or just after the move, in the same frame or the next. A step no flight could make is found
		/// without being told (JumpSpeed)
		public void Jumped()
		{
			jumped = true;
		}

		/// Jumped, on every body's loader
		public static void JumpedEverywhere()
		{
			foreach (CellLoader loader in Live)
			{
				loader.Jumped();
			}
		}

		/// How many jumps there have been, told or found, for reports
		public int Jumps { get; private set; }

		/// A cell is to be built again (LiveTuning): raises Rebuilt for every builder, and a round follows. LiveTuning also
		/// calls the builders' own entry points (LayoutEdges.Rebuild, LayoutWoods.Replan) first: a builder with one of
		/// those takes the cell down there and does not listen to Rebuilt as well
		public void Rebuild(int cell)
		{
			ForgiveAll();
			Rebuilt?.Invoke(cell);
			// A round at once, so whatever a builder took down is asked for again at its place in the order
			rejudge = true;
		}

		/// The same by the body's name, as LiveTuning has it
		public static void Rebuild(string bodyName, int cell)
		{
			foreach (CellLoader loader in Live)
			{
				if (loader.body.bodyName == bodyName)
				{
					loader.Rebuild(cell);
				}
			}
		}

		// ------------------------------------------------------------------ following the camera

		private void LateUpdate()
		{
			Camera cam = Camera.main;
			if (!cam || cells == null)
			{
				return;
			}
			// After the game has moved the camera for the frame, so the body and the camera are as they will be drawn
			Vector3 world = cam.transform.position;
			Vector3 local = body.transform.InverseTransformPoint(world);
			lookNow = body.transform.InverseTransformDirection(cam.transform.forward);
			// Far from the body (on the other world, or in space) the camera is not followed: in a far body's turning frame it
			// moves kilometres a second, which read as a jump every frame, and a round for nothing after each. It is taken up
			// again, as from a jump, when it comes back within reach
			float over = surface.Level(local) - host.BaseLevel;
			if (Mathf.Abs(over) > Highest + Furthest)
			{
				if (!away)
				{
					// (as a jump, which keeps nothing, and one round more from where it is now: what was built round the place
					// it left is let go)
					away = true;
					Jump();
				}
				lastWorld = world;
				last = local;
				height = over;
				return;
			}
			if (away)
			{
				away = false;
				jumped = true;
			}
			float seconds = Time.unscaledDeltaTime;
			// The floating origin's shift moves the body and the camera alike, but as rigidbodies' poses in a physics step:
			// their transforms may show it a drawn frame apart. So the frame of a shift and the one after are passed over
			// (the camera's place and speed stay as they were) rather than read as a jump, which would stop the speed in
			// mid-flight and forget everything kept. Never more than two frames running
			bool shifted = tracked && (world - lastWorld).sqrMagnitude > ShiftStep * ShiftStep;
			lastWorld = world;
			if (shifted && skip == 0 && !skipped && !jumped)
			{
				skip = 2;
			}
			if (!tracked || jumped)
			{
				Jump();
			}
			else if (skip > 0)
			{
				skip--;
				skipped = true;
				unsampled += seconds;
				return;
			}
			else if (seconds > 0 && Time.timeScale > 0)
			{
				// (with the clock stopped the camera's speed stays what it was, so a pause loads nothing new)
				seconds += unsampled;
				Vector3 step = local - last;
				Vector3 instant = step / seconds;
				if ((instant - velocity).sqrMagnitude > JumpSpeed * JumpSpeed && step.sqrMagnitude > JumpStep * JumpStep)
				{
					Jump();
				}
				else
				{
					velocity = ViewWindow.Smooth(velocity, instant, seconds);
				}
			}
			skipped = false;
			unsampled = 0;
			last = local;
			height = surface.Level(local) - host.BaseLevel;
		}

		private void Jump()
		{
			if (tracked)
			{
				Jumps++;
			}
			tracked = true;
			jumped = false;
			velocity = Vector3.zero;
			rejudge = true;
			skip = 0;
			unsampled = 0;
			ForgiveAll();
			foreach (int c in kept)
			{
				keepNow[c] = keepWas[c] = float.PositiveInfinity;
			}
			kept.Clear();
			relaxing = false;
		}

		/// Whether a round is due
		private bool Due(Vector3 local)
		{
			bool far = Mathf.Abs(height) > Highest + Furthest;
			if (far && empty && round > 0)
			{
				// Nothing was in reach and nothing is: no round, so a body the camera is nowhere near costs nothing
				rejudge = false;
				return false;
			}
			if (rejudge || round == 0)
			{
				return true;
			}
			float now = Time.unscaledTime;
			if (now < nextRound)
			{
				return false;
			}
			if ((local - judgedAt).sqrMagnitude > Recentre * Recentre)
			{
				return true;
			}
			float allowed = Mathf.Max(VelocityChange, VelocityShare * judgedVelocity.magnitude);
			if ((velocity - judgedVelocity).sqrMagnitude > allowed * allowed || (velocity.magnitude < ViewWindow.StandSpeed) != judgedStanding)
			{
				return true;
			}
			return relaxing && now >= stretchEnds;
		}

		// ------------------------------------------------------------------ the round

		/// One round: the flood and every cell's answers. On the main thread, a fraction of a millisecond (a few hundred
		/// cells on the planet, every cell of the ring: some tens of sums each), and nothing allocated once its lists
		/// have grown. A cost per round, not per frame: Report says what the last one took
		private void Judge(Vector3 local, Vector3 look)
		{
			roundClock.Restart();
			round++;
			rejudge = false;
			nextRound = Time.unscaledTime + Every;
			judgedAt = local;
			judgedVelocity = velocity;
			ViewWindow window = new(local, velocity, look);
			Window = window;
			judgedStanding = window.Standing;
			furthest = Furthest;
			(judged, before) = (before, judged);
			judged.Clear();
			left.Clear();
			Centre = surface.At(surface.Foot(local), seedLevel);
			CameraCell = Mathf.Abs(height) > Highest + furthest ? -1 : cells.CellAt(Centre);
			if (CameraCell >= 0)
			{
				Flood(window);
				// The ground asked for along a train's line: judged wherever it is, and guaranteed
				foreach (int c in wantedGround)
				{
					if (roundOf[c] != round)
					{
						roundOf[c] = round;
						judged.Add(c);
						Answer(c, window);
					}
					Guarantee(c, true);
				}
			}
			empty = judged.Count == 0;
			foreach (int c in before)
			{
				if (roundOf[c] != round)
				{
					left.Add(c);
				}
			}
			Relax(window);
			roundMs = roundClock.Elapsed.TotalMilliseconds;
			worstRoundMs = Math.Max(worstRoundMs, roundMs);
			// The builders' handlers are outside the frame's budget (they only compare and ask): timed for the report
			for (int i = 0; i < judgedHandlers.Count; i++)
			{
				try
				{
					judgedHandlers[i]();
				}
				catch (Exception problem)
				{
					Debug.LogException(problem, this);
				}
			}
			handlersMs = roundClock.Elapsed.TotalMilliseconds - roundMs;
			worstHandlersMs = Math.Max(worstHandlersMs, handlersMs);
		}

		/// Out from the camera's cell over the neighbours: every cell whose seed is within reach of the camera's course
		/// over the next Lead seconds (so the flood reaches along the path, not round a circle), each one judged
		private void Flood(ViewWindow window)
		{
			float reach = furthest + cells.Settings.Size * 2;
			// The course over the land: from under the camera to where it will be under it in Lead seconds
			Vector3 up = surface.Up(window.Camera);
			Vector3 over = window.Standing ? Vector3.zero : (window.Velocity - up * Vector3.Dot(window.Velocity, up)) * ViewWindow.Lead;
			float length = over.sqrMagnitude;
			int head = 0, tail = 0;
			open[tail++] = CameraCell;
			roundOf[CameraCell] = round;
			bool near = false;
			while (head < tail)
			{
				int c = open[head++];
				judged.Add(c);
				Answer(c, window);
				if (c == CameraCell)
				{
					near = window.InViewRange(middle[c], extent[c]) <= GuaranteeWithin;
					Guarantee(c, near);
				}
				int corners = cells.CornerCount(c);
				for (int k = 0; k < corners; k++)
				{
					int n = cells.Neighbour(c, k);
					if (n < 0 || roundOf[n] == round)
					{
						continue;
					}
					Vector3 to = cells.Seeds[n] - Centre;
					float along = length > 0 ? Mathf.Clamp01(Vector3.Dot(to, over) / length) : 0;
					if ((to - over * along).sqrMagnitude < reach * reach)
					{
						roundOf[n] = round;
						open[tail++] = n;
					}
				}
			}
			// The neighbours of the camera's cell, now they are judged
			int around = cells.CornerCount(CameraCell);
			for (int k = 0; k < around; k++)
			{
				int n = cells.Neighbour(CameraCell, k);
				if (n >= 0 && roundOf[n] == round)
				{
					Guarantee(n, near);
				}
			}
		}

		private void Answer(int c, ViewWindow window)
		{
			Measure(c);
			Vector3 at = middle[c];
			float radius = extent[c];
			distance[c] = window.Distance(at);
			groundDistance[c] = Vector3.Distance(cells.Seeds[c], Centre);
			least[c] = window.LeastRange(at, radius);
			window.Sees(at, radius, LayoutTiles.FarReach, out enters[c], out float _);
			weight[c] = window.Weight(at);
			guaranteed[c] = false;
			float inView = window.InViewRange(at, radius);
			if (float.IsPositiveInfinity(keepNow[c]) && float.IsPositiveInfinity(keepWas[c]))
			{
				kept.Add(c);
			}
			keepNow[c] = Mathf.Min(keepNow[c], inView);
		}

		private void Guarantee(int c, bool near)
		{
			if (!near)
			{
				return;
			}
			guaranteed[c] = true;
			least[c] = 0;
			enters[c] = 0;
			keepNow[c] = 0;
		}

		/// The keep rule's clock moved on: when a stretch (a grace long) ends, each cell's least for it becomes the one
		/// before's and a new one starts from where the cell is now. A cell kept for nothing any more is forgotten
		private void Relax(ViewWindow window)
		{
			float now = Time.unscaledTime;
			bool turn = now >= stretchEnds;
			if (turn)
			{
				stretchEnds = now + window.Grace;
			}
			relaxing = false;
			for (int i = kept.Count - 1; i >= 0; i--)
			{
				int c = kept[i];
				bool reached = roundOf[c] == round;
				float inView = reached ? window.InViewRange(middle[c], extent[c]) : float.PositiveInfinity;
				if (turn)
				{
					keepWas[c] = keepNow[c];
					keepNow[c] = guaranteed[c] && reached ? 0 : inView;
					if (float.IsPositiveInfinity(keepNow[c]) && float.IsPositiveInfinity(keepWas[c]))
					{
						kept[i] = kept[kept.Count - 1];
						kept.RemoveAt(kept.Count - 1);
						continue;
					}
				}
				// Something is held that is out of view now: a round when the stretch ends, even standing still
				relaxing |= Mathf.Min(keepNow[c], keepWas[c]) < inView - 1;
			}
		}

		private void Measure(int c)
		{
			if (extent[c] >= 0)
			{
				return;
			}
			Vector3 seed = cells.Seeds[c];
			float lift = cells.Mean != null ? cells.Mean[c] : 0;
			middle[c] = lift != 0 ? surface.At(surface.Foot(seed), surface.Level(seed) + lift) : seed;
			float across = 0;
			int corners = cells.CornerCount(c);
			for (int k = 0; k < corners; k++)
			{
				across = Mathf.Max(across, Vector3.Distance(cells.Corner(c, k), seed));
			}
			float tall = cells.High != null ? (cells.High[c] - cells.Low[c]) / 2 : 0;
			extent[c] = Mathf.Sqrt(across * across + tall * tall);
		}

		// ------------------------------------------------------------------ the queue

		private sealed class Work
		{
			public FrameBudget.Builder lane;
			public long key;
			public LoadClass rank;
			public float enters, size;
			public int groundCell;
			public Func<IEnumerator> start;
			public Action abandoned;
			public IEnumerator running;
			public long order;
			public int parked;
			public bool stepping, dead;
		}

		private sealed class LaneState
		{
			public readonly Dictionary<long, Work> all = new();
			public readonly List<Work> waiting = new();
			public readonly List<Work> running = new();
			public int atOnce = 1;
			public bool onceAFrame;

			/// The keys whose work threw, and until when (unscaled time) they are refused
			public readonly Dictionary<long, float> failed = new();

			/// The next waiting piece, found once and kept until the lane's work or the fine ground changes
			public Work next;
			public bool stale = true;

			/// What the lane's builder says it is doing, for the slow steps' log (null: nothing said)
			public Func<string> label;
		}

		/// A step of a builder's work longer than this (ms) is written to the refresh log, with what the builder was doing
		private const double SlowStep = 8;

		private readonly System.Diagnostics.Stopwatch slowClock = new();

		/// A builder's own word for what its work is doing now, read only when a step of it ran long
		public void Label(FrameBudget.Builder lane, Func<string> label)
		{
			lanes[(int)lane].label = label;
		}

		private readonly LaneState[] lanes = new LaneState[FrameBudget.Count];
		private readonly Stack<Work> spare = new();
		private readonly List<(Work work, Work standing)> candidates = new();
		private readonly System.Diagnostics.Stopwatch stepClock = new();
		private long asked;
		private int works;
		private string note = "";
		private string report;
		private float reportUntil;

		/// How a lane runs: how many pieces of its work may be under way at once (1 unless the builder's coroutines share
		/// nothing: the woods run several), and whether each is stepped at most once a frame (the woods' way) rather than
		/// again and again while the budget lasts
		public void SetLane(FrameBudget.Builder lane, int atOnce, bool onceAFrame = false)
		{
			lanes[(int)lane].atOnce = Mathf.Max(1, atOnce);
			lanes[(int)lane].onceAFrame = onceAFrame;
		}

		/// Asks for a piece of work, or moves one already asked for (the same lane and key) to a new place in the order.
		///
		/// key: the builder's own name for it within its lane (a cell's number; a cell and a part packed together).
		/// rank, enters, size: its place. Class first; within View, the sooner it enters view (s; Enters) first, and of
		/// those together the bigger size first (height over distance, times Weight). Within Ground and Guarantee the
		/// bigger size first (enters is not read), then the first asked.
		/// start: called once, when the loader is about to step it, for the build coroutine (null: nothing to do after
		/// all). Work under way is never started again: asking again only moves it, and start and abandoned are then kept
		/// as they were. abandoned: called if it is cancelled, or throws, once under way.
		/// groundCell: a cell whose fine ground the work is laid on or fitted to, or -1. The loader does not start it until
		/// LayoutCellGround has that cell fine (the seam between an entry and its ground); other work passes it meanwhile.
		///
		/// When the coroutine ends the work is forgotten: Asked and Running turn false, and the builder knows it is done
		/// from its own last step.
		///
		/// Work whose start or step throws is logged, abandoned (abandoned is called) and its key refused for FailBackOff
		/// seconds, or until a jump or Rebuild: asking for it meanwhile does nothing (Failed says so), so a cell that
		/// cannot be built is not tried, and taken down, every round
		public void Ask(FrameBudget.Builder lane, long key, LoadClass rank, float enters, float size, Func<IEnumerator> start, Action abandoned = null, int groundCell = -1)
		{
			LaneState state = lanes[(int)lane];
			if (state.failed.Count > 0 && state.failed.TryGetValue(key, out float until))
			{
				if (Time.unscaledTime < until)
				{
					return;
				}
				state.failed.Remove(key);
			}
			state.stale = true;
			if (!state.all.TryGetValue(key, out Work work))
			{
				work = spare.Count > 0 ? spare.Pop() : new Work();
				work.lane = lane;
				work.key = key;
				work.order = asked++;
				work.parked = -1;
				work.dead = false;
				state.all[key] = work;
				state.waiting.Add(work);
				works++;
			}
			work.rank = rank;
			work.enters = enters;
			work.size = size;
			work.groundCell = groundCell;
			if (work.running == null)
			{
				work.start = start;
				work.abandoned = abandoned;
			}
		}

		/// Whether a key's work threw and is refused for now
		public bool Failed(FrameBudget.Builder lane, long key) => lanes[(int)lane].failed.TryGetValue(key, out float until) && Time.unscaledTime < until;

		/// How long a key whose work threw is refused (s), and the same for the Ground lane, where a round that threw must
		/// be tried again soon or a player on foot walks off the fine ground. Settable in play. A failure is its key's
		/// alone: other keys of the lane are asked and built as ever
		public static float FailBackOff = 30, GroundFailBackOff = 3;

		private void Fail(Work work)
		{
			float wait = work.lane == FrameBudget.Builder.Ground ? GroundFailBackOff : FailBackOff;
			lanes[(int)work.lane].failed[work.key] = Time.unscaledTime + wait;
		}

		private void ForgiveAll()
		{
			foreach (LaneState lane in lanes)
			{
				lane?.failed.Clear();
			}
		}

		/// Moves work already asked for to a new place in the order, without a new start (so a round allocates nothing).
		/// False if it is not asked for: Ask for it
		public bool Reorder(FrameBudget.Builder lane, long key, LoadClass rank, float enters, float size)
		{
			if (!lanes[(int)lane].all.TryGetValue(key, out Work work))
			{
				return false;
			}
			lanes[(int)lane].stale = true;
			work.rank = rank;
			work.enters = enters;
			work.size = size;
			return true;
		}

		/// Takes work back. Waiting, it is forgotten. Under way, it is never stepped again and its abandoned is called
		/// (before this returns): the builder takes down what was half made. Safe from inside the work's own step
		public void Cancel(FrameBudget.Builder lane, long key)
		{
			if (!lanes[(int)lane].all.TryGetValue(key, out Work work))
			{
				return;
			}
			Action abandoned = work.running != null ? work.abandoned : null;
			Forget(work);
			abandoned?.Invoke();
		}

		/// Cancels everything a lane has asked for (a builder switched off or destroyed)
		public void CancelAll(FrameBudget.Builder lane)
		{
			LaneState state = lanes[(int)lane];
			while (state.running.Count > 0)
			{
				Cancel(lane, state.running[state.running.Count - 1].key);
			}
			while (state.waiting.Count > 0)
			{
				Cancel(lane, state.waiting[state.waiting.Count - 1].key);
			}
		}

		/// Whether a piece of work is asked for and not yet done (waiting or under way)
		public bool Asked(FrameBudget.Builder lane, long key) => lanes[(int)lane].all.ContainsKey(key);

		/// Whether a piece of work is under way (started, not finished)
		public bool Running(FrameBudget.Builder lane, long key) => lanes[(int)lane].all.TryGetValue(key, out Work work) && work.running != null;

		/// Whether a lane has anything waiting or under way
		public bool Busy(FrameBudget.Builder lane) => lanes[(int)lane].all.Count > 0;

		/// How many pieces of a lane's work are waiting, and how many under way
		public int Waiting(FrameBudget.Builder lane) => lanes[(int)lane].waiting.Count;

		public int UnderWay(FrameBudget.Builder lane) => lanes[(int)lane].running.Count;

		/// How many pieces of a lane's work are due now: of class Ground or Guarantee, or in view already (enters 0).
		/// Work waiting on the ground of a cell that is no longer GroundWanted does not count
		public int DueIn(FrameBudget.Builder lane)
		{
			int due = 0;
			foreach (KeyValuePair<long, Work> entry in lanes[(int)lane].all)
			{
				Work work = entry.Value;
				// Work waiting for a ground that is not coming (its cell has left the ground's reach, and its builder has
				// not cancelled it yet) is not due: it would hold the loading screen for ever
				bool stranded = work.running == null && work.groundCell >= 0 && !GroundWanted(work.groundCell) && !GroundFine(work.groundCell);
				due += !stranded && (work.rank != LoadClass.View || work.enters <= 0) ? 1 : 0;
			}
			return due;
		}

		/// Whether the land round the camera stands: a round has been made since the last jump, and nothing due is left
		/// in any lane (the own cell, its neighbours, and everything asked for that is in view by the rule). What only
		/// enters view later does not count. False until the builders have asked, so read it a frame or more after they
		/// are ready. For the loading screen and F7
		public bool Settled => SettledBut(null);

		/// The same, leaving one lane out: the loading screen leaves the woods out, which reach far past what the player
		/// first sees, and asks them itself how near they are planted
		public bool SettledBut(FrameBudget.Builder? but)
		{
			if (cells == null)
			{
				return true;
			}
			if (round == 0 || rejudge || jumped)
			{
				return false;
			}
			for (int i = 0; i < lanes.Length; i++)
			{
				if ((but == null || (int)but.Value != i) && DueIn((FrameBudget.Builder)i) > 0)
				{
					return false;
				}
			}
			return true;
		}

		/// Whether the loader's answers are up to date: a round has been made since the last jump, fine ground change,
		/// Rejudge or WantGround
		public bool Current => cells == null || round > 0 && !rejudge && !jumped;

		/// What the loading screen and F7 wait for: a round is current and nothing due is left of the ground, the lanes,
		/// walls and buildings, the rivers or the railway. The woods and the stand-ins are left out: both reach far past
		/// the fine ground, and the game does not wait for the horizon (the screen asks the woods itself for those near)
		public bool SettledForPlay => Current && (cells == null ||
			DueIn(FrameBudget.Builder.Ground) == 0 && DueIn(FrameBudget.Builder.Edges) == 0 &&
			DueIn(FrameBudget.Builder.Rivers) == 0 && DueIn(FrameBudget.Builder.Rail) == 0);

		/// What the loader is doing, for DebugOverlay and FeedbackSnapshot
		public string Report
		{
			get
			{
				if (cells == null)
				{
					return note;
				}
				// (made at most twice a second: the overlay reads it every frame)
				if (report != null && Time.unscaledTime < reportUntil)
				{
					return report;
				}
				reportUntil = Time.unscaledTime + 0.5f;
				System.Text.StringBuilder sb = new();
				sb.Append($"round {round}: {judged.Count} cells judged in {roundMs:F2} ms (the slowest {worstRoundMs:F2}), the builders' answers {handlersMs:F2} ms (the slowest {worstHandlersMs:F2}), camera cell {CameraCell}, {height:F0} m up, ");
				sb.Append($"{velocity.magnitude:F1} m/s{(Window.Standing ? " (standing)" : "")}, {kept.Count} cells kept, {Jumps} jumps; ");
				for (int i = 0; i < lanes.Length; i++)
				{
					if (lanes[i].all.Count > 0)
					{
						sb.Append($"{(FrameBudget.Builder)i} {lanes[i].running.Count} under way, {lanes[i].waiting.Count} waiting; ");
					}
				}
				sb.Append(works == 0 ? "nothing asked for" : SettledForPlay ? Settled ? "settled" : "settled for play, the far things building" : "building");
				return report = sb.ToString();
			}
		}

		/// The same in one short line, for the debug overlay's detail: where the camera is, what is kept, what judging
		/// costs and whether it has settled
		public string Brief
		{
			get
			{
				if (cells == null)
				{
					return note;
				}
				string state = works == 0 ? "idle" : SettledForPlay ? Settled ? "settled" : "far things building" : "building";
				return $"cell {CameraCell}, {height:F0} m up, {kept.Count} kept, judging {roundMs:F1} ms (worst {worstRoundMs:F1}), {state}";
			}
		}

		// ------------------------------------------------------------------ stepping

		private void Update()
		{
			FindGround();
			if (tracked && cells != null && Due(last))
			{
				Judge(last, lookNow);
			}
			if (works == 0)
			{
				return;
			}
			double budget = FrameBudget.LeftForLoader();
			if (budget <= 0)
			{
				return;
			}
			int frame = Time.frameCount;
			stepClock.Restart();
			// The floor: the most urgent class with work stops at its share while others wait (held: only the classes
			// under it are stepped); when those can take no more this frame, what is left goes back to it (released)
			int held = -1;
			bool released = false;
			while (true)
			{
				double spent = stepClock.Elapsed.TotalMilliseconds;
				if (spent >= budget)
				{
					break;
				}
				Gather(frame, released ? -1 : held);
				if (candidates.Count == 0)
				{
					if (held < 0 || released)
					{
						break;
					}
					released = true;
					continue;
				}
				int top = (int)LoadClass.View;
				foreach ((Work _, Work standing) in candidates)
				{
					top = Mathf.Min(top, (int)standing.rank);
				}
				bool under = false;
				Work pick = null, pickAs = null;
				foreach ((Work work, Work standing) in candidates)
				{
					under |= (int)standing.rank > top;
					if (pick == null || Before(standing, pickAs))
					{
						pick = work;
						pickAs = standing;
					}
				}
				double allowance = budget - spent;
				if (under && held < 0)
				{
					double share = budget * (1 - Floor) - spent;
					if (share <= 0)
					{
						held = top;
						continue;
					}
					allowance = share;
				}
				Step(pick, allowance, frame);
			}
		}

		/// What could be stepped now: each lane's work under way that has not stopped for the frame, and its next waiting
		/// piece if it has room. Work under way that blocks something more urgent in its lane stands in the order as that
		/// (or the urgent piece would wait behind a far cell's)
		private void Gather(int frame, int held)
		{
			candidates.Clear();
			foreach (LaneState lane in lanes)
			{
				if (lane.all.Count == 0)
				{
					continue;
				}
				Work next = Next(lane);
				bool room = lane.running.Count < lane.atOnce;
				foreach (Work work in lane.running)
				{
					if (work.parked == frame)
					{
						continue;
					}
					Work standing = !room && next != null && Before(next, work) ? next : work;
					if ((int)standing.rank > held)
					{
						candidates.Add((work, standing));
					}
				}
				if (room && next != null && (int)next.rank > held)
				{
					candidates.Add((next, next));
				}
			}
		}

		/// A lane's next waiting piece: the first in the order whose ground is there. Looked for only when the lane's work
		/// has changed (asked, moved, started, ended) or the fine ground has, not before every step
		private Work Next(LaneState lane)
		{
			if (!lane.stale)
			{
				return lane.next;
			}
			Work next = null;
			foreach (Work work in lane.waiting)
			{
				if ((next == null || Before(work, next)) && GroundFine(work.groundCell))
				{
					next = work;
				}
			}
			lane.stale = false;
			return lane.next = next;
		}

		/// The order: class, then enters-soonest (to within EntersStep), then the bigger, then first asked
		private static bool Before(Work a, Work b)
		{
			if (a.rank != b.rank)
			{
				return a.rank < b.rank;
			}
			if (a.rank == LoadClass.View)
			{
				float step = Mathf.Max(EntersStep, 0.001f);
				float soonA = Mathf.Floor(Mathf.Min(a.enters, 1e6f) / step), soonB = Mathf.Floor(Mathf.Min(b.enters, 1e6f) / step);
				if (soonA != soonB)
				{
					return soonA < soonB;
				}
			}
			if (a.size != b.size)
			{
				return a.size > b.size;
			}
			return a.order < b.order;
		}

		/// Whether a cell's fine ground is there to lay things on (-1: no ground needed). With the fine ground switched
		/// off, or on a body that has none, nothing waits for it
		private bool GroundFine(int cell)
		{
			if (cell < 0 || !LayoutCellGround.On(body))
			{
				return true;
			}
			return ground ? ground.IsFine(cell) : noGround;
		}

		private void Step(Work work, double allowance, int frame)
		{
			LaneState lane = lanes[(int)work.lane];
			if (work.running == null)
			{
				IEnumerator made = null;
				try
				{
					made = work.start?.Invoke();
				}
				catch (Exception problem)
				{
					Debug.LogException(problem, this);
					Fail(work);
				}
				if (made == null)
				{
					Forget(work);
					return;
				}
				lane.waiting.Remove(work);
				lane.running.Add(work);
				lane.stale = true;
				work.running = made;
			}
			bool more = false, failed = false;
			work.stepping = true;
			FrameBudget.Lend(work.lane, allowance);
			slowClock.Restart();
			try
			{
				more = work.running.MoveNext();
			}
			catch (Exception problem)
			{
				failed = true;
				Debug.LogException(problem, this);
			}
			FrameBudget.End(work.lane);
			double took = slowClock.Elapsed.TotalMilliseconds;
			if (took > SlowStep)
			{
				RefreshLog.Write("loader", $"slow step: {work.lane} {work.key}, {took:F1} ms ({lane.label?.Invoke() ?? "no word"})");
			}
			work.stepping = false;
			if (work.dead)
			{
				// Cancelled from inside its own step
				Release(work);
			}
			else if (failed)
			{
				Fail(work);
				Cancel(work.lane, work.key);
			}
			else if (!more)
			{
				Forget(work);
			}
			else if (ReferenceEquals(work.running.Current, FrameBudget.Wait) || lane.onceAFrame)
			{
				work.parked = frame;
			}
		}

		private void Forget(Work work)
		{
			LaneState lane = lanes[(int)work.lane];
			lane.stale = true;
			lane.all.Remove(work.key);
			if (!lane.running.Remove(work))
			{
				lane.waiting.Remove(work);
			}
			works--;
			work.running = null;
			if (work.stepping)
			{
				work.dead = true;
			}
			else
			{
				Release(work);
			}
		}

		private void Release(Work work)
		{
			work.start = null;
			work.abandoned = null;
			work.running = null;
			work.dead = false;
			spare.Push(work);
		}
	}
}
