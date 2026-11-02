using System.Collections.Generic;
using FairWeather;
using UnityEngine;

/// Where a new game starts, chosen in Heliopause > Start Places (Majeric, 2026-11-01): the pad each craft stands on and where
/// the astronaut begins, so a craft is waiting wherever a jump leaves you. A jump out of a seat parks that craft back on its
/// pad (CellJump). Switched off, the scene's own start runs (GameSetUp)
public class StartPlaces : ScriptableObject
{
	public const string ElevatorPad = SpaceElevator.PadName;

	/// What the astronaut can be set to besides a pad
	public const string BesideShip = "Beside the ship", BesideShuttle = "Beside the shuttle", AtSite = "At a test site";

	/// Where the asset lives, and its name under Resources
	public const string AssetPath = "Assets/Resources/Start Places.asset";
	private const string ResourceName = "Start Places";

	[Tooltip("Off, the game starts as the scene says")]
	public bool on = true;
	public string ship = "Linford Spaceport";
	public string shuttle = ElevatorPad;
	public string astronaut = BesideShuttle;
	[Tooltip("A TestSites name or ring-cell-N, used when the astronaut is at a test site")]
	public string astronautSite = "";

	public static StartPlaces Current => Resources.Load<StartPlaces>(ResourceName);

	public string PadOf(Ship craft) => craft.crewShip ? ship : shuttle;

	/// The pad the astronaut starts on (meaningless at a test site)
	public string AstronautPad => astronaut == BesideShip ? ship : astronaut == BesideShuttle ? shuttle : astronaut;

	/// Every pad a craft can start on: the elevator's, and the ring's by their stations' names
	public static List<string> Pads(Networks networks)
	{
		List<string> pads = new List<string> { ElevatorPad };
		foreach (Networks.Route route in networks.routes)
		{
			if (route.kind == Networks.Kind.PadDeck)
			{
				pads.Add(route.name);
			}
		}
		return pads;
	}
}
