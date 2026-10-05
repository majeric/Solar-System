#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEngine;

/// Editor-only helpers for looking at the ship in play mode from the command line: a render from a viewpoint given
/// in the ship's own space, and a one-line report of the door, the ladder and the seats.
public static class ShipSnapshots
{
	/// Renders the scene from a point in the ship's space looking at another, to a PNG (no post-processing: the
	/// raw scene, which is enough to check geometry and placement)
	public static string Capture(string path, Vector3 localPosition, Vector3 localTarget, float fov = 60, int width = 1600, int height = 900)
	{
		var ship = Object.FindFirstObjectByType<Ship>();
		if (!ship)
		{
			return "no ship";
		}
		var go = new GameObject("Snapshot Camera");
		var camera = go.AddComponent<Camera>();
		var main = Camera.main;
		if (main)
		{
			camera.CopyFrom(main);
		}
		camera.fieldOfView = fov;
		camera.nearClipPlane = 0.1f;
		var position = ship.transform.TransformPoint(localPosition);
		var target = ship.transform.TransformPoint(localTarget);
		go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, ship.transform.up));
		var texture = new RenderTexture(width, height, 24);
		camera.targetTexture = texture;
		camera.Render();
		var previous = RenderTexture.active;
		RenderTexture.active = texture;
		var image = new Texture2D(width, height, TextureFormat.RGB24, false);
		image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
		image.Apply();
		RenderTexture.active = previous;
		Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
		File.WriteAllBytes(path, image.EncodeToPNG());
		Object.Destroy(image);
		Object.Destroy(texture);
		Object.Destroy(go);
		return path;
	}

	public static string State()
	{
		var ship = Object.FindFirstObjectByType<Ship>();
		if (!ship)
		{
			return "no ship";
		}
		var ladder = ship.GetComponentInChildren<Ladder>();
		var player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		var local = player ? ship.transform.InverseTransformPoint(player.Rigidbody.position) : Vector3.zero;
		var foot = ladder ? ship.transform.InverseTransformPoint(ladder.Foot) : Vector3.zero;
		var cats = ship.GetComponentsInChildren<CatVoice>().Count(cat => cat.asleep);
		return $"parked {ship.IsParked}, piloted {ship.IsPiloted}, door open {ship.HatchOpen} fraction {(ship.door ? ship.door.Fraction : -1):F2}, " +
		       $"ladder deployed {(ladder && ladder.Deployed)} stowed {(ladder && ladder.Stowed)} {(ladder ? ladder.Length : 0):F1} m foot {foot:F2}, " +
		       $"astronaut {(player && player.gameObject.activeInHierarchy ? "active" : "off")} at {local:F2} {(player ? player.debugMode : "")}, cats aboard {cats}, " +
		       $"seated at {(ship.SeatedAt ? ship.SeatedAt.Name : "none")}";
	}
}
#endif
