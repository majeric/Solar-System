using UnityEngine;

/// Moves the astronaut straight across the ground at a steady speed for a while, set down on whatever's below each
/// physics step and moving with the planet's ground: for measuring what streams in as the player travels (the wild's
/// cells), with PerfProbe running alongside. Debug only:
///
///     PlayerSweep.Begin(25, 20)    // 25 m/s for 20 s, the way the astronaut faces
public class PlayerSweep : MonoBehaviour
{
	private float _speed, _until;
	private PlayerController _player;
	private CelestialBody _body;
	private Vector3 _heading;

	/// Whether a sweep is still running
	public static bool Running { get; private set; }

	public static string Begin(float speed, float seconds)
	{
		PlayerController player = FindFirstObjectByType<PlayerController>();
		CelestialBody body = player ? Ship.NearestSurface(player.Rigidbody.position, out _) : null;
		if (!player || !body)
		{
			return "no astronaut, or no ground under them";
		}
		PlayerSweep sweep = new GameObject("Player sweep").AddComponent<PlayerSweep>();
		sweep._speed = speed;
		sweep._until = Time.time + seconds;
		sweep._player = player;
		sweep._body = body;
		Vector3 up = (player.Rigidbody.position - body.Position).normalized;
		sweep._heading = Vector3.ProjectOnPlane(player.transform.forward, up).normalized;
		Running = true;
		return "sweeping";
	}

	private void FixedUpdate()
	{
		if (!_player || !_body || Time.time >= _until)
		{
			Running = false;
			Destroy(gameObject);
			return;
		}
		Vector3 at = _player.Rigidbody.position;
		Vector3 up = (at - _body.Position).normalized;
		_heading = Vector3.ProjectOnPlane(_heading, up).normalized;
		Vector3 next = at + _heading * (_speed * Time.fixedDeltaTime);
		Vector3 down = (_body.Position - next).normalized;
		if (Physics.Raycast(next - down * 60, down, out RaycastHit hit, 120, ~0, QueryTriggerInteraction.Ignore))
		{
			next = hit.point - down * 1.1f;
		}
		IRotatingFrame frame = RotatingFrame.Of(_body);
		_player.Rigidbody.position = next;
		_player.Rigidbody.rotation = Quaternion.LookRotation(_heading, -down);
		_player.SetVelocity(frame != null ? frame.VelocityAt(next) : _body.VelocityAt(next));
	}

	private void OnDestroy()
	{
		Running = false;
	}
}
