using UnityEngine;

public class Interactable : MonoBehaviour
{
	public string interactMessage = "Press F to interact";
	protected bool playerInInteractionZone;
	public UnityEngine.Events.UnityEvent interactEvent;

	protected virtual void Interact()
	{
		if (interactEvent != null)
		{
			interactEvent.Invoke();
		}
	}

	protected virtual void Update()
	{
		if (playerInInteractionZone && Input.GetKeyDown(KeyCode.F)) Press();
	}

	/// What pressing F in the zone does (the tests press it this way)
	public void Press()
	{
		GameUI.CancelInteractionDisplay();
		Interact();
	}

	public bool PlayerInZone => playerInInteractionZone;

	protected virtual void OnTriggerEnter(Collider c)
	{
		if (c.tag == "Player")
		{
			playerInInteractionZone = true;
			ShowInteractMessage();
		}
	}

	protected virtual void OnTriggerExit(Collider c)
	{
		if (c.tag == "Player")
		{
			GameUI.CancelInteractionDisplay();
			playerInInteractionZone = false;
		}
	}

	protected virtual void ShowInteractMessage()
	{
		GameUI.DisplayInteractionInfo(interactMessage);
	}

	public void ForcePlayerInInteractionZone()
	{
		playerInInteractionZone = true;
	}

	/// Forgets the astronaut was in the zone. A zone isn't told when the astronaut is switched off (to sit at a seat), so
	/// its flag would stay set; switched back on inside a zone, the physics engine tells it again
	public void ForgetPlayer()
	{
		playerInInteractionZone = false;
	}
}