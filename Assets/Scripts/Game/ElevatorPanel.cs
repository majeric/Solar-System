using UnityEngine;

/// A space elevator car's panel: the ride panel inside the car (stop -1: F sends the car to the other end) or a call
/// panel beside a car's platform door at a station (F calls the car there)
public class ElevatorPanel : Interactable
{
	public ElevatorCar car;
	[Tooltip("The station this panel stands at (0 the base, 1 the top), or -1 for the ride panel inside the car")]
	public int stop = -1;

	protected override void ShowInteractMessage()
	{
		if (car)
		{
			GameUI.DisplayInteractionInfo(car.PanelMessage(stop));
		}
	}

	protected override void Interact()
	{
		base.Interact();
		if (!car)
		{
			return;
		}

		if (stop < 0)
		{
			car.Send();
		}
		else
		{
			car.Call(stop);
		}

		GameUI.DisplayInteractionInfo(car.PanelMessage(stop, true));
	}

	private void OnValidate()
	{
		interactMessage = "#set from script#";
	}
}
