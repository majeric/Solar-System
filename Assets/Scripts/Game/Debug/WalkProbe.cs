using System.Collections.Generic;
using UnityEngine;

// Temporary debug tool: records the astronaut's movement state every physics step (the last minute or so), and saves
// it to walk_log.txt in the temp folder when play stops.
[DefaultExecutionOrder(10000)]
public class WalkProbe : MonoBehaviour
{
	public static bool DisablePlayerAnchor;
	public static bool DisableShipParking;
	public static Vector3 FakeInput;   // local walking direction (x right, z forward), overriding the keyboard

	public static string Dump()
	{
		var probe = FindAnyObjectByType<WalkProbe>();
		return probe ? string.Join("\n", probe._lines) : "";
	}

	private const int MaxLines = 3000;
	private readonly Queue<string> _lines = new();
	private PlayerController _player;
	private Ship _ship;

	private void Update()
	{
		if (FakeInput == Vector3.zero || !_player)
		{
			return;
		}

		var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
		var v = _player.transform.TransformDirection(FakeInput.normalized) * _player.walkSpeed;
		typeof(PlayerController).GetField("_targetVelocity", flags).SetValue(_player, v);
		typeof(PlayerController).GetField("_smoothVelocity", flags).SetValue(_player, v);
	}

	private void FixedUpdate()
	{
		_player ??= FindAnyObjectByType<PlayerController>();
		_ship ??= FindAnyObjectByType<Ship>();
		if (!_player || !_player.gameObject.activeInHierarchy)
		{
			return;
		}

		var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
		T Get<T>(object o, string name) => (T)o.GetType().GetField(name, flags).GetValue(o);
		var rb = _player.Rigidbody;
		var up = _player.transform.up;
		var body = Get<CelestialBody>(_player, "_referenceBody");
		var rel = rb.linearVelocity - (body ? body.VelocityAt(rb.position) : Vector3.zero);
		var horizontal = rel - up * Vector3.Dot(rel, up);
		var local = body ? body.transform.InverseTransformPoint(rb.position) : rb.position;
		var shipLocal = _ship ? Quaternion.Inverse(_ship.Rigidbody.rotation) * (rb.position - _ship.Rigidbody.position) : Vector3.zero;
		var groundNormal = Get<Vector3>(_player, "_groundNormal");
		var line = $"{Time.fixedTime:F2} {_player.debugMode} body={(body ? body.bodyName : "-")} local=({local.x:F1},{local.y:F1},{local.z:F1}) " +
		           $"shipLocal=({shipLocal.x:F2},{shipLocal.y:F2},{shipLocal.z:F2}) input={Get<Vector3>(_player, "_targetVelocity").magnitude:F1} " +
		           $"smooth={Get<Vector3>(_player, "_smoothVelocity").magnitude:F1} relH={horizontal.magnitude:F2} relUp={Vector3.Dot(rel, up):F2} " +
		           $"grounded={Get<bool>(_player, "_isGrounded")} groundUp={Vector3.Dot(groundNormal, up):F2} walls={_player.debugWalls} " +
		           $"step={_player.debugStepping} anchored={Get<bool>(_player, "_anchored")} pre={_player.debugPreRelative.magnitude:F2} [{_player.debugWallInfo}]";
		_lines.Enqueue(line);
		while (_lines.Count > MaxLines)
		{
			_lines.Dequeue();
		}
	}

	private void OnApplicationQuit()
	{
		var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "walk_log.txt");
		System.IO.File.WriteAllLines(path, _lines);
		Debug.Log($"WalkProbe: saved {_lines.Count} steps to {path}");
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void CreateRecorder()
	{
		new GameObject("WalkProbe (recorder)").AddComponent<WalkProbe>();
	}
}
