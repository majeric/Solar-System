using UnityEngine;

/// Selfie mode (F5): the camera swings round to look back at the astronaut from in front of their face, for checking
/// where they stand and how they look (feet on the ground, a pose, the suit's colours). Only the view moves: the
/// camera is put back as soon as the frame is drawn, so aiming, interacting and the physics still work from first
/// person. Lives on the player's camera (PlayerController adds it).
[DefaultExecutionOrder(10000)]
public class SelfieCamera : MonoBehaviour
{
	private const float Distance = 3f, Nearest = 0.5f, Clearance = 0.25f;

	public static bool On { get; private set; }

	private bool _moved;
	private Vector3 _localPosition;
	private Quaternion _localRotation;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		On = false;
	}

	private void Update()
	{
		if (GameInput.Selfie.WasPressedThisFrame())
		{
			On = !On;
		}
	}

	/// Last thing before drawing: out along the view, short of any wall in the way, turned round to face back
	private void LateUpdate()
	{
		if (!On)
		{
			return;
		}
		var t = transform;
		_localPosition = t.localPosition;
		_localRotation = t.localRotation;
		_moved = true;
		var eye = t.position;
		var forward = t.forward;
		var distance = Distance;
		if (Physics.SphereCast(eye, Clearance, forward, out var hit, Distance, ~0, QueryTriggerInteraction.Ignore))
		{
			distance = Mathf.Max(Nearest, hit.distance);
		}
		t.SetPositionAndRotation(eye + forward * distance, Quaternion.LookRotation(-forward, t.up));
	}

	private void OnEnable()
	{
		CameraEvents.PostRender += PutBack;
	}

	private void OnDisable()
	{
		CameraEvents.PostRender -= PutBack;
	}

	private void PutBack(Camera drawn)
	{
		if (!_moved || drawn.gameObject != gameObject)
		{
			return;
		}
		transform.localPosition = _localPosition;
		transform.localRotation = _localRotation;
		_moved = false;
	}
}
