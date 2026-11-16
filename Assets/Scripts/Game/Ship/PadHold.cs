using UnityEngine;

/// Holds a craft over its pad while the astronaut is far from it, and lets it down when they come near. A craft set on
/// Fair Weather's pad with the astronaut on Humble Abode stood 1,500 km from the origin, where a position is only good
/// to about 12 cm: its contacts jittered, it never read as quiet, never parked, and slid and tumbled across the pad for
/// minutes, costing some 9 ms a frame of physics after loading (measured 2026-11-15). Held, it is kinematic in the pad's
/// frame, as an airlock's collar holds it; let go near the astronaut, it drops and parks as it does at any start
public class PadHold : MonoBehaviour
{
	/// How near the astronaut comes before the craft is let down (m), and how often that is asked (s)
	private const float Near = 2000, Ask = 0.5f;

	private Ship _craft;
	private IRotatingFrame _frame;
	private bool _letGo, _doorOpen;
	private float _next;

	/// Holds the craft where it is, in this frame, if the astronaut is far from it
	public static void IfFar(Ship craft, IRotatingFrame frame)
	{
		if (!craft || frame == null || !Far(craft) || craft.GetComponent<PadHold>())
		{
			return;
		}

		PadHold hold = craft.gameObject.AddComponent<PadHold>();
		hold._craft = craft;
		hold._frame = frame;
		hold._doorOpen = craft.HatchOpen;
		craft.Anchor(frame);
	}

	private static bool Far(Ship craft)
	{
		PlayerController player = GameWorld.CurrentOrScene.Player;
		return player && (player.Rigidbody.position - craft.Rigidbody.position).sqrMagnitude > Near * Near;
	}

	private void FixedUpdate()
	{
		if (Time.fixedTime < _next)
		{
			return;
		}
		_next = Time.fixedTime + Ask;

		if (_letGo)
		{
			// Down and parked: its door as it was held (letting go shuts it, as a take-off does)
			if (_craft.IsParked)
			{
				if (_doorOpen && !_craft.HatchOpen)
				{
					_craft.ToggleHatch();
				}
				Destroy(this);
			}
			return;
		}

		// Let go by something else (thrust, a teleport, a collar): no longer this hold's craft
		if (!_craft.IsAnchored || _craft.ParkedOn != _frame)
		{
			Destroy(this);
			return;
		}

		if (!Far(_craft))
		{
			_craft.Release();
			_letGo = true;
		}
	}
}
