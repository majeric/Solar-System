using UnityEngine;

/// <summary>
/// Scales every body about the world origin and leaves the ship mesh the same size.
/// Linear sizes (radius, orbital distance, moon distance, point-light range) all use <see cref="scale"/>.
/// Gameplay keeps surface gravity the same, so mass grows with scale squared and orbital speed with its square root.
/// Orbits stay the same shape. Periods grow with the square root of the scale.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class SolarSystemScale : MonoBehaviour
{
	public enum MassModel
	{
		ConstantSurfaceGravity,
		ConstantDensity
	}

	[Min(0.01f)] public float scale = 4f;
	public MassModel massModel = MassModel.ConstantSurfaceGravity;

	private CelestialBody[] _bodies;
	private Vector3[] _scaledPositions;
	private bool _scaled;
	private float _velocityScale;

	public int positionLatchCount;

	private void Awake()
	{
		if (Mathf.Approximately(scale, 1f))
		{
			return;
		}

		// M = g R^2 / G. Radius × S and unchanged g means mass × S^2.
		// v' = sqrt(M' / r') / sqrt(M / r) = sqrt(S).
		// Constant density also multiplies g by S, so mass × S^3 and speed × S.
		float gravityScale = massModel == MassModel.ConstantDensity ? scale : 1f;
		_velocityScale = Mathf.Sqrt(scale * gravityScale);

		_bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		Vector3[] originalPositions = new Vector3[_bodies.Length];
		Vector3[] originalVelocities = new Vector3[_bodies.Length];
		float[] originalRadii = new float[_bodies.Length];
		_scaledPositions = new Vector3[_bodies.Length];

		for (int i = 0; i < _bodies.Length; i++)
		{
			CelestialBody body = _bodies[i];
			originalPositions[i] = body.transform.position;
			originalVelocities[i] = body.initialVelocity;
			originalRadii[i] = body.radius;
			_scaledPositions[i] = originalPositions[i] * scale;

			body.radius *= scale;
			body.surfaceGravity *= gravityScale;
			body.initialVelocity *= _velocityScale;

			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			if (generator)
			{
				generator.transform.localScale = Vector3.one * body.radius;
			}

			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>();
			if (placeholder)
			{
				placeholder.transform.localScale = Vector3.one * body.radius;
			}

			foreach (Light light in body.GetComponentsInChildren<Light>())
			{
				if (light.type == LightType.Point)
				{
					light.range *= scale;
				}
			}
		}

		_scaled = true;
		// Physics restores each rigidbody's saved pose after Awake, which would
		// leave the scaled masses and speeds on the original distances.
		ApplyScaledPositions();

		Ship ship = FindFirstObjectByType<Ship>();
		if (ship)
		{
			KeepCraftOnSurface(ship.transform, ship.GetComponent<Rigidbody>(), originalPositions, originalVelocities, originalRadii);
			ship.thrustStrength *= _velocityScale;
		}

		PlayerController player = FindFirstObjectByType<PlayerController>();
		if (player)
		{
			KeepCraftOnSurface(player.transform, player.GetComponent<Rigidbody>(), originalPositions, originalVelocities, originalRadii);
			player.jetpackForce *= gravityScale;
			if (gravityScale > 1f)
			{
				player.jumpForce *= Mathf.Sqrt(gravityScale);
			}
		}
	}

	private void Start()
	{
		ApplyScaledPositions();
	}

	private void LateUpdate()
	{
		// Kinematic rigidbodies copy the transform into the solver at the start of
		// the physics step, so a write during Awake is discarded. Latch after that.
		if (_scaled && positionLatchCount < 3)
		{
			ApplyScaledPositions();
			positionLatchCount++;
		}
	}

	private void ApplyScaledPositions()
	{
		if (!_scaled)
		{
			return;
		}

		for (int i = 0; i < _bodies.Length; i++)
		{
			CelestialBody body = _bodies[i];
			body.transform.position = _scaledPositions[i];
			Rigidbody rb = body.GetComponent<Rigidbody>();
			if (rb)
			{
				rb.position = _scaledPositions[i];
				if (rb.isKinematic)
				{
					rb.MovePosition(_scaledPositions[i]);
				}
			}
		}
	}

	private void KeepCraftOnSurface(Transform craft, Rigidbody rb, Vector3[] originalPositions, Vector3[] originalVelocities, float[] originalRadii)
	{
		int nearest = NearestBody(craft.position, originalPositions);
		if (nearest < 0)
		{
			return;
		}

		Vector3 offset = craft.position - originalPositions[nearest];
		float distance = offset.magnitude;
		Vector3 direction = distance > 0.001f ? offset / distance : Vector3.up;
		float altitude = distance - originalRadii[nearest];
		float scaledRadius = originalRadii[nearest] * scale;
		craft.position = originalPositions[nearest] * scale + direction * (scaledRadius + altitude);

		if (rb)
		{
			rb.position = craft.position;
			rb.linearVelocity = originalVelocities[nearest] * _velocityScale + rb.linearVelocity * _velocityScale;
		}
	}

	private static int NearestBody(Vector3 position, Vector3[] bodyPositions)
	{
		int nearest = -1;
		float nearestSqr = float.MaxValue;
		for (int i = 0; i < bodyPositions.Length; i++)
		{
			float sqr = (bodyPositions[i] - position).sqrMagnitude;
			if (sqr < nearestSqr)
			{
				nearestSqr = sqr;
				nearest = i;
			}
		}

		return nearest;
	}
}
