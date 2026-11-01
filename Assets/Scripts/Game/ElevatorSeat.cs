using UnityEngine;

/// A seat in a space elevator car. As at the ship's stations: F in its zone sits the astronaut down (the camera goes to
/// the seat's eye point, facing out through the glass, and the astronaut is switched off); F again stands them up in
/// front of the seat. Seated, the mouse looks around, for the view. Only one seat change per frame, and a seat's zone
/// clears the others' belief that the astronaut is in them (a zone isn't told when the astronaut is switched off).
public class ElevatorSeat : Interactable
{
	public ElevatorCar car;
	[Tooltip("The seated camera's position and facing, in the car")]
	public Transform eye;
	[Tooltip("Where the astronaut stands up, in the car's own space (a capsule centre)")]
	public Vector3 standLocal;

	/// The seat the astronaut is sitting in, if any
	public static ElevatorSeat Occupied { get; private set; }

	private static int _changedFrame = -1;
	private PlayerController _rider;
	private float _yaw, _pitch;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Occupied = null;
		_changedFrame = -1;
	}

	protected override bool Holds => Occupied == this;

	/// Looked at like every seat (Interactable.SeatPoint): the eye is the seat's, whichever way it was last turned
	protected override Transform SeatPoint => eye;

	protected override void ShowInteractMessage()
	{
		GameUI.DisplayInteractionInfo(Occupied == this ? "Press F to stand up" : "Press F to sit");
	}

	protected override void Interact()
	{
		base.Interact();
		if (_changedFrame == Time.frameCount)
		{
			return;
		}
		if (Occupied == this)
		{
			StandUp();
		}
		else if (!Occupied)
		{
			Sit();
		}
	}

	private void Sit()
	{
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
		if (!player || !player.gameObject.activeInHierarchy || !eye)
		{
			return;
		}
		_changedFrame = Time.frameCount;
		Occupied = this;
		_rider = player;
		_yaw = 0;
		_pitch = 0;
		eye.localRotation = Quaternion.identity;
		Transform cam = player.Camera.transform;
		cam.parent = eye;
		cam.localPosition = Vector3.zero;
		cam.localRotation = Quaternion.identity;
		player.gameObject.SetActive(false);
		// Only this seat's zone (which stands the astronaut up) still hears F
		ForgetZones(this);
		ForcePlayerInInteractionZone();
		GameUI.DisplayInteractionInfo("Press F to stand up. Look around with the mouse");
	}

	/// Stands the astronaut up in front of the seat, placed from the car's physics pose (its transform is interpolated
	/// and trails it by up to a step, which at the car's speed is metres), moving with the car
	public void StandUp()
	{
		if (Occupied != this || !_rider)
		{
			return;
		}
		_changedFrame = Time.frameCount;
		Occupied = null;
		Rigidbody rb = car.Body;
		Vector3 up = rb.rotation * Vector3.up;
		Vector3 forward = rb.rotation * Vector3.forward;
		CapsuleCollider capsule = _rider.GetComponent<CapsuleCollider>();
		float halfLine = Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
		Vector3 spot = rb.position + rb.rotation * standLocal;
		// The first spot the capsule fits, stepping out from the seat (checked before the astronaut is switched on, so
		// their own collider isn't in the way)
		for (float step = 0f; step <= 1.5f; step += 0.1f)
		{
			Vector3 centre = spot + forward * step;
			if (!Physics.CheckCapsule(centre + up * halfLine, centre - up * halfLine, capsule.radius, ~0, QueryTriggerInteraction.Ignore))
			{
				spot = centre;
				break;
			}
		}

		Quaternion rotation = Quaternion.LookRotation(forward, up);
		_rider.transform.SetPositionAndRotation(spot, rotation);
		ForgetZones(null);
		_rider.gameObject.SetActive(true);
		_rider.Rigidbody.position = spot;
		_rider.Rigidbody.rotation = rotation;
		_rider.Rigidbody.linearVelocity = car.VelocityAt(spot);
		_rider.ExitFromSpaceship(car.Body);
		_rider = null;
	}

	/// Clears every zone's belief that the astronaut is in it, but one
	private static void ForgetZones(Interactable except)
	{
		foreach (Interactable zone in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
		{
			if (zone != except)
			{
				zone.ForgetPlayer();
			}
		}
	}

	protected override void Update()
	{
		base.Update();
		if (Occupied != this || !_rider || !eye || Time.timeScale == 0)
		{
			return;
		}
		// Look around from the seat (no smoothing: the seat's view is steady)
		float sensitivity = (_rider.inputSettings ? _rider.inputSettings.mouseSensitivity : 100) / 10 * _rider.mouseSensitivityMultiplier;
		_yaw = Mathf.Clamp(_yaw + Input.GetAxisRaw("Mouse X") * sensitivity, -160, 160);
		_pitch = Mathf.Clamp(_pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -85, 85);
		eye.localRotation = Quaternion.Euler(_pitch, _yaw, 0);
	}

	private void OnDestroy()
	{
		if (Occupied == this)
		{
			Occupied = null;
		}
	}

	private void OnValidate()
	{
		interactMessage = "#set from script#";
	}
}
