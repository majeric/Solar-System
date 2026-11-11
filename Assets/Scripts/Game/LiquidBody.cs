using System.Collections.Generic;
using UnityEngine;

/// A celestial body with liquid in it: a gas giant's liquid core, or the ocean of a terrestrial planet. Objects below
/// the liquid's surface are pushed back up and slowed down. The surface is the body's ocean radius, so on a planet
/// with land it only acts in the sea (land is above the surface).
/// Gas giants have this component set up in their scenes; every planet with an ocean also gets one with water
/// settings automatically when a scene loads.
[RequireComponent(typeof(CelestialBody))]
public class LiquidBody : MonoBehaviour
{
	[Tooltip("Upward push relative to the body's gravity when fully submerged. Above 1 floats, below 1 sinks slowly.")]
	public float buoyancy = 1.4f;

	[Tooltip("How quickly velocity relative to the liquid is damped, per second")]
	public float drag = 1.5f;

	[Tooltip("Depth over which buoyancy and drag ramp up from nothing to full, so objects bob at the surface")]
	public float immersionDepth = 4;

	[Tooltip("Only act where the body has an ocean (set on the ones added automatically to terrestrial planets)")]
	public bool oceanOnly;

	private static readonly List<LiquidBody> liquidBodies = new();

	private CelestialBody body;
	private CelestialBodyGenerator generator;

	// Water settings: the astronaut floats gently with their head out, and water feels thicker than a gas giant's
	private const float WaterBuoyancy = 1.2f;
	private const float WaterDrag = 3f;
	private const float WaterImmersionDepth = 1.5f;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void AddToOceanPlanets()
	{
		UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
		UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
		AddToOceanPlanetsInScene();
	}

	private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
	{
		AddToOceanPlanetsInScene();
	}

	// Whether a body has an ocean isn't known until its generator exists, so add to every body without a liquid, marked
	// ocean-only: it does nothing on bodies that turn out to have no ocean
	private static void AddToOceanPlanetsInScene()
	{
		foreach (CelestialBody celestialBody in NBodySimulation.BodiesOrScene())
		{
			if (celestialBody.bodyType != CelestialBody.BodyType.Sun && celestialBody.bodyType != CelestialBody.BodyType.Station && celestialBody.bodyType != CelestialBody.BodyType.Star && !celestialBody.GetComponent<LiquidBody>())
			{
				LiquidBody liquid = celestialBody.gameObject.AddComponent<LiquidBody>();
				liquid.buoyancy = WaterBuoyancy;
				liquid.drag = WaterDrag;
				liquid.immersionDepth = WaterImmersionDepth;
				liquid.oceanOnly = true;
			}
		}
	}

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

			if (generator)
			{
				// No ocean gives 0, so nothing is ever below the surface
				return generator.GetOceanRadius();
			}

			return oceanOnly ? 0 : body.radius;
		}
	}

	/// How far below the surface of any liquid the position is (0 when not in liquid), and the body it's in
	public static float DepthAt(Vector3 position, out CelestialBody liquidBody)
	{
		float deepest = 0f;
		liquidBody = null;
		foreach (LiquidBody liquid in liquidBodies)
		{
			float depth = liquid.SurfaceRadius - (position - liquid.body.Position).magnitude;
			if (depth > deepest)
			{
				deepest = depth;
				liquidBody = liquid.body;
			}
		}

		return deepest;
	}

	/// Buoyancy and drag acceleration for an object at the given position moving at the given velocity
	public static Vector3 CalculateAcceleration(Vector3 position, Vector3 velocity)
	{
		Vector3 acceleration = Vector3.zero;
		foreach (LiquidBody liquid in liquidBodies)
		{
			Vector3 offset = position - liquid.body.Position;
			float distance = offset.magnitude;
			float depth = liquid.SurfaceRadius - distance;
			if (depth <= 0)
			{
				continue;
			}

			float immersion = Mathf.Clamp01(depth / liquid.immersionDepth);
			// (a craft's weight, so what floats still floats: Gravity.CraftScale)
			float gravity = Gravity.Acceleration(liquid.body.Mass, distance * distance) * Gravity.CraftScale;
			acceleration += offset / distance * (gravity * liquid.buoyancy * immersion);
			acceleration -= (velocity - liquid.body.VelocityAt(position)) * (liquid.drag * immersion);
		}

		return acceleration;
	}
}
