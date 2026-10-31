# An architecture without 30 singletons

Majeric (2026-10-29): "Create an architecture that doesn't require 30 singletons."

The inventory is in [singletons.md](singletons.md). In short: 24 public `Instance` singletons and 5 hidden ones, about
300 scene searches (87 of them for the planets), and flags like `Ship.InputBlocked` that one system writes and three
others read, with nobody owning them.

## What actually hurts

Singletons themselves aren't the problem; some things really are one of a kind (one solar system simulation, one
game clock, one Steam lobby). What hurts here is:

1. **Hidden wiring.** You can't tell from a class what it depends on. `CountrysideStreamer` reaches for
   `WorldStreamer.Instance`, `WildScatter.Instance` and a scene search for the sun; nothing says so up front.
2. **Searches everywhere.** Each system finds the planets, the player or the ship itself, often every time, and some
   get the wrong one (a second craft taken for the ship was a real bug; `Ship.Main` was the fix).
3. **Unowned flags.** `Ship.InputBlocked` is a bare bool. Two things blocking input would unblock each other.
4. **Stale statics between plays.** With Unity's fast "enter play mode" (domain reload off, which the to-do list shows
   we have run with), a static keeps its value from the last play. 75 reset hooks guard against this, one per file;
   miss one and the next play starts wrong (the network bots reconnecting on 4 October).
5. **"One" that isn't.** The world streamers, the elevator, the cabin and the nav hologram are one per planet or per
   ship. A second planet with a world builder, or a second ship, would break them.

## How others solve it

| Option | What it is | Who uses it | Cost here | Fit |
|---|---|---|---|---|
| **A. A world context with registries** | One object, `GameWorld`, that holds the running game's parts: the simulation, the bodies, the crew ship, the player, each planet's builders. Things register themselves in `OnEnable` and leave in `OnDisable`; others ask the world. Also called a *service locator* (Nystrom, *Game Programming Patterns*). | Very common in shipped Unity games; Unity's own Entities has the same idea (each `World` has its own systems and singletons) | Small: one class, then change callers a file at a time. No package | **Good.** Works in edit mode, in tests, with code-made components, and alongside the old statics while we move |
| **B. ScriptableObject architecture** | Shared assets hold state: "runtime sets" (lists of things), "variables" (a bool asset for InputBlocked), "event channels" (an asset you raise and listen to). From Ryan Hipple's Unite 2017 talk, and Unity's own e-book and Open Projects. | Popular with designer-led teams | Medium. Every user needs the asset dragged onto it in the Inspector | **Poor.** Most of our systems are made in code (`AddComponent` from installers), so there's no Inspector to wire. Asset state also survives play mode in the editor and can get saved by accident. Good idea to borrow: the event channel, for flags |
| **C. A dependency injection container** (VContainer; Zenject/Extenject) | A container builds objects and hands each one what it asks for (`[Inject]` or constructor arguments). Scenes get a `LifetimeScope`. | Larger teams, mobile studios. VContainer is the modern, fast one; Zenject is slower and barely maintained | Large: a package download (needs your yes), a scope in every scene, every code-made component created through the container, and editor tools outside play have no container at all | **Poor for now.** The cleanest result, but a big-bang change across files other agents are editing, and our editor tools and tests run outside play |
| **D. Entities (ECS) worlds** | Data in a `World`, systems iterate over it | Unity DOTS games | A rewrite | No |

Two rules every option shares, which we should adopt whichever we pick:

- **Workers never touch the world.** The trajectory predictor already does this right: `Capture` copies what it needs
  on the main thread, `Solve` works on the copy on a worker. The layout and country builders should keep to it.
- **One reset point**, not 75, for fast play mode.

## Recommendation: A, a world context, with owned state for flags

It's the smallest change that fixes all five problems, it can be done in steps that each keep the game working, and
it needs nothing downloaded. If we later want a DI container, a `GameWorld` is what it would replace, so nothing is
wasted.

### The core

```csharp
/// The running game's parts: the solar system, the crew's ship, the player, each planet's builders. Systems
/// register themselves when they wake and leave when they go; everything else asks here instead of searching.
/// Main thread only: worker threads get copies (as the trajectory predictor's Capture does).
public sealed class GameWorld
{
	/// The world being played (null in the menus and in edit mode, where FromScene builds one)
	public static GameWorld Current { get; private set; }

	public NBodySimulation Simulation { get; internal set; }
	public Registry<CelestialBody> Bodies { get; } = new Registry<CelestialBody>();
	public Registry<Ship> Ships { get; } = new Registry<Ship>();
	public PlayerController Player { get; internal set; }
	public EndlessManager Origin { get; internal set; }
	public InputGate ShipInput { get; } = new InputGate();

	/// The crew's ship (see Ship.crewShip)
	public Ship CrewShip => Ships.Find(s => s.crewShip);

	internal static void Begin(GameWorld world) => Current = world;

	internal static void End(GameWorld world)
	{
		if (Current == world)
		{
			Current = null;
		}
	}

	/// The one reset for fast play mode, in place of a hook per file
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset() => Current = null;
}
```

It's still one static, `GameWorld.Current`. That's deliberate: one known door instead of thirty, with a clear
lifetime (made when the game scene wakes, cleared when it goes), and a test or editor tool can build its own.

**A registry** is a list that things join and leave:

```csharp
/// Things of one kind in the world, kept by the things themselves (OnEnable / OnDisable)
public sealed class Registry<T> where T : Object
{
	private readonly List<T> _items = new List<T>();

	public IReadOnlyList<T> All => _items;

	public void Add(T item)
	{
		if (!_items.Contains(item))
		{
			_items.Add(item);
		}
	}

	public void Remove(T item) => _items.Remove(item);

	public T Find(System.Predicate<T> match) => _items.Find(match);
}
```

**Per-planet things live on the planet**, not in statics. A `PlanetSystems` component on each body holds its world
streamer, countryside, rail, water and elevator; `WorldStreamer.Instance` becomes `body.Systems.World`. A second
planet with a builder then just works.

### Flags become owned: InputBlocked

A bare bool becomes a gate that anyone can close, and that stays closed until everyone who closed it has opened it:

```csharp
/// Whether the ship takes the pilot's input. Anything can block it (a menu, a cutscene) and names itself, so one
/// closing doesn't reopen it for the others, and the HUD can say why
public sealed class InputGate
{
	private readonly List<string> _blockers = new List<string>();

	public bool Open => _blockers.Count == 0;
	public string Why => Open ? "" : _blockers[0];

	public void Block(string who)
	{
		if (!_blockers.Contains(who))
		{
			_blockers.Add(who);
		}
	}

	public void Release(string who) => _blockers.Remove(who);
}
```

`Frontend` calls `world.ShipInput.Block("Menu")` and `Release("Menu")`; `Ship`, `NavHologram` and `TimeWarp` read
`world.ShipInput.Open`. The same shape fits `TimeWarp.Blocked`, the selfie camera and the seats. Where readers need
to react rather than poll, the gate gets a `Changed` event (the ScriptableObject "event channel" idea, without the
asset).

### What stays a singleton, said out loud

These really are one per running game, so they stay static, marked with a comment saying so and reset in one place:
`Lobby`, `SteamSession`, `CrewVoice`, `Frontend`, `GameSettings`, `GameAudio`, `GameConsole`, `DebugOverlay`. They
live across scene loads, above any world. `NBodySimulation`, `GameClock`, `TimeWarp`, `Hud` and `CameraSplit` are
also one of a kind, but per world, so they move into `GameWorld`.

Left alone on purpose: test and tool reports (`PhysicsTests.Status`: the CLI needs a fixed address), loaded data and
caches, the Geometry Nodes hooks (the package can't see the game; set them all in one installer), `[ThreadStatic]`
`NodeContext.Current`, and the debug switches and tuning numbers (later, one settings object per world, if wanted).

### Tests and editor tools

- **Play-mode tests** (`PhysicsTests`, `TrajectoryTests`, `TestSites`) read `GameWorld.Current`, which exists in play.
- **Editor tools** (WorldCheck, the bakers, the views) call `GameWorld.FromScene()`, which builds a world from the open
  scene, the same fallback `NBodySimulation.BodiesOrScene()` does today, in one place.
- **Pure maths** (the predictor's `Solve`, Geometry Nodes, the harness) takes what it needs as arguments and never
  sees the world, so it can run outside Unity as now.

### The seams

- **Multiplayer:** each player in Multiplayer Play Mode is its own process, so each has its own world. Crewmates'
  copies of the ship register like any ship; `CrewShip` picks by the `crewShip` flag, as `Ship.Main` does.
- **Floating origin:** the world holds references, not positions, so a shift changes nothing; `EndlessManager` joins
  the world (`world.Origin`) and its `PostFloatingOriginUpdate` event stays as it is.
- **Worker threads:** main thread only (see above). A debug check can complain if a worker asks.

## Migration, in small steps

**Start after the FindObject sweep lands.** That work turns "search the scene" into "ask a known static"
(`NBodySimulation.Bodies`, `Ship.Main`); this plan then turns "known static" into "ask the world". Doing it in that
order means each step here changes one accessor and its callers, not 300 searches at once. Until then, the sweep
should route through those accessors rather than add new private caches.

Each step keeps the game playable and has something you can try:

1. **The world and the input gate** (one sitting). Add `GameWorld` (made by `NBodySimulation` when it wakes) and
   `InputGate`; replace `Ship.InputBlocked` (one writer, `Frontend`; readers `Ship`, `NavHologram`, `TimeWarp`).
   *Try:* open the menu while flying; the ship, the nav hologram and time warp ignore keys; close it and they work.
2. **Bodies.** `GameWorld.Bodies` is filled by `NBodySimulation`; `NBodySimulation.Bodies` forwards to it, so callers
   move one file at a time. *Try:* fly, warp, look at the HUD's targets.
3. **Ships and the player.** `Ship` registers itself (it already keeps a list); `Ship.Main` and `Flown` forward to
   the world; `PlayerController` registers as `world.Player`, removing about 45 searches. *Try:* fly the ship and the
   shuttle; the HUD follows the right one.
4. **Per-planet systems.** `PlanetSystems` on Humble Abode; the world streamers register there; their `Instance`s
   forward, then go. *Try:* land, walk, `WorldCheck`.
5. **Per-world one-offs:** `TimeWarp`, `GameClock`, `NavPlan`, `Hud`, `CameraSplit`, `SpaceElevator`, `ShipCabin`.
6. **Tidy up:** delete the forwarding `Instance`s, fold the reset hooks into the world's one reset.
7. **Optional payoff:** with statics audited, turn domain reload off for faster play starts. Your call.

Old `Instance` properties stay as one-line forwards during the move, so other agents' code keeps building.

## Trade-offs, plainly

- It's still a global door (`GameWorld.Current`). We gain one place to look and one lifetime, not true independence.
  A DI container would go further, at a much higher price.
- `GameWorld` could grow into a dumping ground. Rule: it holds things that are one per world; anything per planet or
  per ship lives on that planet or ship.
- The move touches many files. Small steps and forwarding properties keep it safe alongside other work.
