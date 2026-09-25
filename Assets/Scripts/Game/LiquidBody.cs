using System.Collections.Generic;
using UnityEngine;

/// A celestial body whose surface is liquid (e.g. a gas giant): objects below the surface are pushed back up
/// and slowed down instead of standing on ground. The surface is the body's ocean radius.
[RequireComponent(typeof(CelestialBody))]
public class LiquidBody : MonoBehaviour
{
	[Tooltip("Upward push relative to the body's gravity when fully submerged. Above 1 floats, below 1 sinks slowly.")]
	public float buoyancy = 1.4f;

	[Tooltip("How quickly velocity relative to the liquid is damped, per second")]
	public float drag = 1.5f;

	[Tooltip("Depth over which buoyancy and drag ramp up from nothing to full, so objects bob at the surface")]
	public float immersionDepth = 4;

	private static readonly List<LiquidBody> liquidBodies = new();

	private CelestialBody body;
	private CelestialBodyGenerator generator;

	private void OnEnable()
	{
		body = GetComponent<CelestialBody>();
		liquidBodies.Add(this);
	}

	private void OnDisable()
	{
		liquidBodies.Remove(this);
	}

	private float SurfaceRadius
	{
		get
		{
			// The generator is spawned at runtime, so find it lazily
			if (generator == null)
			{
				generator = GetComponentInChildren<CelestialBodyGenerator>();
			}

			return generator ? generator.GetOceanRadius() : body.radius;
		}
	}

	/// Buoyancy and drag acceleration for an object at the given position moving at the given velocity
	public static Vector3 CalculateAcceleration(Vector3 position, Vector3 velocity)
	{
		var acceleration = Vector3.zero;
		foreach (var liquid in liquidBodies)
		{
			var offset = position - liquid.body.Position;
			var distance = offset.magnitude;
			var depth = liquid.SurfaceRadius - distance;
			if (depth <= 0)
			{
				continue;
			}

			var immersion = Mathf.Clamp01(depth / liquid.immersionDepth);
			var gravity = Universe.gravitationalConstant * liquid.body.Mass / (distance * distance);
			acceleration += offset / distance * (gravity * liquid.buoyancy * immersion);
			acceleration -= (velocity - liquid.body.Velocity) * (liquid.drag * immersion);
		}

		return acceleration;
	}
}
