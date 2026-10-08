using UnityEngine;

/// The pilot's side of docking at an airlock port (see AirlockPort). While piloting, V switches to the docking view:
/// the camera at the tail looking aft through the iris door, the controls turned round to match and gentle, the
/// thrusters keeping station against the port's station (see Ship), the ship's held heading turning with the station,
/// and the HUD's alignment overlay. A piloted ship in range of a port arms it: once the ship is roughly in line, close
/// and slow with the thrusters off, the port captures it and draws it in. K lets go (thrust does too). Added to every
/// ship when a scene loads (the shuttle docks as the jalopy does).
[RequireComponent(typeof(Ship))]
public class ShipDocking : MonoBehaviour
{
	/// The docking of the craft being flown (Ship.Flown: the shuttle, flying it), else the crew's ship's: the one the
	/// HUD shows and the ports line up with
	public static ShipDocking Instance => Ship.Flown ? Ship.Flown.GetComponent<ShipDocking>() : null;

	public KeyCode viewKey = KeyCode.V;
	public KeyCode undockKey = KeyCode.K;

	private Ship _ship;

	/// The nearest port the ship is in range of (or the one that has hold of it), and the ship's reading against it
	public AirlockPort Nearby { get; private set; }
	public AirlockPort.Readout Reading { get; private set; }

	public Ship Ship => _ship;

	/// The port the pilot is lining up with: the nearby one, while piloting (in the docking view or not: a ship brought
	/// tail-first onto a port slowly is docking, whichever way the pilot is looking)
	public AirlockPort Armed => _ship && _ship.IsPiloted ? Nearby : null;

	/// The port that has hold of the ship (its collar extending or latched)
	public AirlockPort Holding => _ship ? AirlockPort.Holding(_ship) : null;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
		UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
		AddToShip();
	}

	private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
	{
		AddToShip();
	}

	private static void AddToShip()
	{
		// On every ship: the crew's and any other craft (the shuttle)
		foreach (Ship ship in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			if (!ship.GetComponent<ShipDocking>())
			{
				ship.gameObject.AddComponent<ShipDocking>();
			}
		}
	}

	private void Awake()
	{
		_ship = GetComponent<Ship>();
	}

	private void Update()
	{
		if (!_ship)
		{
			return;
		}
		Refresh();

		if (_ship.IsPiloted && Time.timeScale > 0)
		{
			if (Input.GetKeyDown(viewKey))
			{
				SetView(!_ship.AftView);
			}
			if (Input.GetKeyDown(undockKey))
			{
				AirlockPort holding = Holding;
				if (holding)
				{
					holding.Undock();
				}
			}
		}

		// In the docking view by a port, the ship's heading turns with the station
		_ship.SteerFrame = _ship.IsPiloted && _ship.AftView && Nearby ? Nearby.Frame : null;
	}

	/// Which port is near, and the reading against it
	private void Refresh()
	{
		AirlockPort holding = Holding;
		if (holding && holding.Measure(_ship, out AirlockPort.Readout held))
		{
			Nearby = holding;
			Reading = held;
			return;
		}

		Nearby = AirlockPort.Nearest(_ship, out AirlockPort.Readout reading);
		Reading = reading;
	}

	/// Into or out of the docking view (only while piloting)
	public void SetView(bool on)
	{
		_ship.SetAftView(on);
		Refresh();
		_ship.SteerFrame = _ship.IsPiloted && _ship.AftView && Nearby ? Nearby.Frame : null;
	}
}
