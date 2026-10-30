using UnityEngine;

/// The running game's parts, in one place with one lifetime, instead of a singleton or a scene search in each system
/// (docs/architecture/no-singletons.md). Made when the solar system's simulation wakes and cleared when it goes.
/// Main thread only: worker threads get copies, as the trajectory predictor's Capture does.
public sealed class GameWorld
{
	/// The world being played: null in the menus and in edit mode, and before the simulation has woken
	public static GameWorld Current { get; private set; }

	public NBodySimulation Simulation { get; private set; }

	/// The bodies of the solar system, in the simulation's order (it keeps this up to date as bodies are added)
	public CelestialBody[] Bodies { get; internal set; }

	/// Every craft that has woken in the world (the crew's ship, the shuttle, crewmates' copies), enabled or not
	public Registry<Ship> Ships
	{
		get
		{
			JoinScene();
			return _ships;
		}
	}

	/// This machine's astronaut, even while inactive (it is switched off while seated in a ship or a car)
	public PlayerController Player
	{
		get
		{
			JoinScene();
			return _player;
		}
		internal set => _player = value;
	}

	/// The astronaut while on foot (active), else null, as the old search for an active player gave
	public PlayerController ActivePlayer => Player && Player.gameObject.activeInHierarchy ? Player : null;

	/// The crew's ship (see Ship.crewShip): the first in the world whose object is active
	public Ship CrewShip => Ships.Find(s => s.crewShip && s.gameObject.activeInHierarchy);

	/// The craft this player last took the pilot's seat of (none yet: null)
	public Ship LastFlown { get; internal set; }

	/// Whether the ship takes the pilot's input (closed by the menus in a multiplayer game)
	public InputGate ShipInput { get; } = new InputGate();

	/// True unless a world is running with its ship input blocked, so readers that wake before the world see it open
	public static bool ShipInputOpen => Current == null || Current.ShipInput.Open;

	private readonly Registry<Ship> _ships = new Registry<Ship>();
	private PlayerController _player;
	private bool _joined;

	private GameWorld(NBodySimulation simulation, CelestialBody[] bodies)
	{
		Simulation = simulation;
		Bodies = bodies;
	}

	/// The world being played, or one built from the open scene (edit mode, the menus, editor tools and anything that
	/// wakes before the simulation)
	public static GameWorld CurrentOrScene => Current ?? FromScene();

	/// A world built from the open scene by searching it, for editor tools and tests outside play. It is not made
	/// current, and nothing registers with it
	public static GameWorld FromScene()
	{
		return new GameWorld(Object.FindFirstObjectByType<NBodySimulation>(),
			Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None));
	}

	/// Starts the world for a simulation that has just woken and listed its bodies
	internal static GameWorld Begin(NBodySimulation simulation, CelestialBody[] bodies)
	{
		Current = new GameWorld(simulation, bodies);
		Current.JoinScene();
		return Current;
	}

	/// Collects the ships and the player already in the scene, once: for the running world when it begins (things
	/// that woke before the simulation; anything made later joins itself as it wakes), and for a world built from the
	/// scene only when asked, so a look-up of the bodies alone doesn't search for them
	private void JoinScene()
	{
		if (_joined)
		{
			return;
		}
		_joined = true;
		foreach (Ship ship in Object.FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			_ships.Add(ship);
		}
		if (!_player)
		{
			_player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		}
	}

	/// Ends the world if it belongs to this simulation (a newer one may have begun already)
	internal static void End(NBodySimulation simulation)
	{
		if (Current != null && Current.Simulation == simulation)
		{
			Current = null;
		}
	}

	/// The one reset for fast play mode (domain reload off), so no world is left over from the last play
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		Current = null;
	}
}
