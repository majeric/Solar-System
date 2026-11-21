using System.Collections.Generic;
using UnityEngine;

// Runs before NBodySimulation and the controllers, so the shift lands before this step's gravity and MovePosition calls
[DefaultExecutionOrder(-1000)]
public class EndlessManager : MonoBehaviour
{
	public float distanceThreshold = 1000;
	private List<Transform> physicsObjects;
	private Ship ship;
	private PlayerController player;
	private Camera playerCamera;
	private bool shiftedThisFrame;

	public event System.Action PostFloatingOriginUpdate;

	private void Awake()
	{
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
		CelestialBody[] bodies = GameWorld.CurrentOrScene.Bodies;

		// Every ship, the crew's and any other craft (the shuttle)
		physicsObjects = new List<Transform>();
		foreach (Ship craft in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			physicsObjects.Add(craft.transform);
		}
		physicsObjects.Add(player.transform);
		foreach (CelestialBody c in bodies)
		{
			physicsObjects.Add(c.transform);
		}

		playerCamera = Camera.main;
	}

	// The shift happens here rather than in LateUpdate: interpolated rigidbodies blend between their previous and
	// current physics poses, so moving only the transform mid-interpolation made nearby bodies jump for a few frames.
	// Shifting the rigidbody poses before the physics step keeps both poses in the same frame of reference.
	private void FixedUpdate()
	{
		// The camera transform only reflects a shift after the next render-frame interpolation,
		// so a second physics step in the same frame would shift again
		if (!shiftedThisFrame)
		{
			shiftedThisFrame = UpdateFloatingOrigin();
		}
	}

	private void LateUpdate()
	{
		shiftedThisFrame = false;
		if (PostFloatingOriginUpdate != null)
		{
			PostFloatingOriginUpdate();
		}
	}

	/// Something created at runtime that must move with the floating origin (a monorail car)
	public void AddPhysicsObject(Transform t)
	{
		if (physicsObjects != null && !physicsObjects.Contains(t))
		{
			physicsObjects.Add(t);
		}
	}

	private bool UpdateFloatingOrigin()
	{
		Vector3 originOffset = playerCamera.transform.position;
		float dstFromOrigin = originOffset.magnitude;

		if (dstFromOrigin > distanceThreshold)
		{
			// Apply any transform moves made since the last physics step (spawning the player on a planet, leaving
			// the ship) to the rigidbodies first; otherwise the shift below would land on their old positions
			Physics.SyncTransforms();
			NBodySimulation.ShiftOrigin(originOffset);
			// What has been destroyed since it was added (a debug flatbed taken away, a rock's proxy) goes from the list: one
			// dead entry threw here at every shift, and everything listed after it was left behind (the next flatbed stayed
			// 1000 m back each time and put itself right by a teleport: it flickered, and threw whoever stood on it)
			physicsObjects.RemoveAll(t => !t);
			foreach (Transform t in physicsObjects)
			{
				// Inactive objects (e.g. the player while piloting) aren't simulated, so move their transform instead
				if (t.gameObject.activeInHierarchy && t.TryGetComponent(out Rigidbody rb))
				{
					rb.position -= originOffset;
				}
				else
				{
					t.position -= originOffset;
				}
			}

			return true;
		}

		return false;
	}
}
