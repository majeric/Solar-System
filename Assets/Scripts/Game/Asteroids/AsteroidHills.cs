using System.Collections.Generic;
using UnityEngine;

namespace Asteroids
{
	/// The belt's hills made as proper small bodies, the way Tumbling Bean is: each has a CelestialBodyGenerator that
	/// builds its terrain from a copy of Tumbling Bean's shape and shading settings, given its own seed so no two hills
	/// are alike (the noise offsets and the craters all come from the seed). The generator is only used to build the
	/// meshes, the level-of-detail swaps and the collider; the hill itself isn't a CelestialBody, because every
	/// CelestialBody is in the n-body simulation, and Cyclops would pull the hills off their orbits and scatter them.
	/// So a hill is a kinematic body carried along its fixed Kepler orbit on the belt's clock, relative to the sun, as
	/// the rocks near the ship are (AsteroidProxies): moved every physics step to where its orbit puts it at the end of
	/// the step, in double precision, never kept in world space. It carries an AsteroidProxy, so the astronaut and the
	/// grappling hook read its surface's velocity (AsteroidProxy.VelocityAt) as they do a small rock's, and the belt's
	/// GPU drawing leaves it out, so it isn't drawn twice.
	///
	/// A hill is still the first few rocks of the belt's orbits (a family's heart), so the charts, the lock and the
	/// autopilot find it as before (RockTarget). Its radius there is set to the generated terrain's actual reach once
	/// it has been built, so the autopilot holds off its highest ground rather than off a guess.
	public class AsteroidHills
	{
		private class Hill
		{
			public int index;
			public AsteroidProxy body;
			public CelestialBodyGenerator generator;
			public bool measured;
		}

		private readonly AsteroidBelt _belt;
		private readonly Hill[] _hills;
		private readonly List<Object> _copies = new();   // the settings copied for each hill, freed with the belt

		/// How many hills were made as bodies. They're the belt's first rocks (indices 0 to Count - 1); none if the
		/// template body couldn't be found, and the hills are then the GPU's and the proxies' like any other rock
		public int Count => _hills.Length;

		public AsteroidHills(AsteroidBelt belt)
		{
			_belt = belt;
			AsteroidBeltSettings settings = belt.settings;
			int count = Mathf.Min(settings.hills, belt.Orbits.Length);
			if (count <= 0 || !FindTemplate(settings.hillTemplate, out CelestialBodySettings template, out int layer))
			{
				if (count > 0)
				{
					Debug.LogWarning($"Asteroid belt: no body called '{settings.hillTemplate}' with generator settings to build the hills from; they stay ordinary rocks");
				}
				_hills = new Hill[0];
				return;
			}

			EndlessManager endless = Object.FindFirstObjectByType<EndlessManager>();
			double time = AsteroidBelt.SimTime;
			CelestialBody sun = belt.Sun;
			_hills = new Hill[count];
			for (int i = 0; i < count; i++)
			{
				ref AsteroidOrbit orbit = ref belt.Orbits[i];

				// Its own copy of the template's settings, with its own seed: the shape's seed moves its noise and lays out
				// its craters, the shading's moves its colour patches, so each hill is a different lump. Copies, so
				// nothing is ever written back into Tumbling Bean's assets (making the craters rewrites the shape's list)
				int seed = settings.seed * 131 + i * 7919 + 17;
				CelestialBodyShape shape = Object.Instantiate(template.shape);
				shape.name = $"Belt hill {i + 1} shape";
				shape.seed = seed;
				shape.hideFlags = HideFlags.DontSave;
				CelestialBodyShading shading = Object.Instantiate(template.shading);
				shading.name = $"Belt hill {i + 1} shading";
				shading.seed = seed;
				shading.hideFlags = HideFlags.DontSave;
				CelestialBodySettings bodySettings = ScriptableObject.CreateInstance<CelestialBodySettings>();
				bodySettings.name = $"Belt hill {i + 1}";
				bodySettings.shape = shape;
				bodySettings.shading = shading;
				bodySettings.hideFlags = HideFlags.DontSave;
				_copies.Add(shape);
				_copies.Add(shading);
				_copies.Add(bodySettings);

				// Built inactive, so nothing starts (the generator included) until it's where its orbit puts it
				GameObject go = new GameObject($"Belt hill {i + 1}");
				go.SetActive(false);
				go.layer = layer;
				go.transform.SetParent(belt.transform, false);
				Rigidbody rigidbody = go.AddComponent<Rigidbody>();
				rigidbody.isKinematic = true;
				rigidbody.useGravity = false;
				rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
				rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
				AsteroidProxy body = go.AddComponent<AsteroidProxy>();
				body.Index = i;
				body.Rigidbody = rigidbody;
				body.MeanRadius = orbit.radius;

				// As SolarSystemSpawner sets up a body's generator: a child scaled to the radius, whose meshes are
				// about unit radius. It builds its meshes and its collider (a concave MeshCollider, which a kinematic
				// body may carry) when it starts
				GameObject holder = new GameObject("Body Generator");
				holder.layer = layer;
				holder.transform.SetParent(go.transform, false);
				holder.transform.localScale = Vector3.one * orbit.radius;
				CelestialBodyGenerator generator = holder.AddComponent<CelestialBodyGenerator>();
				generator.resolutionSettings = settings.hillResolution;
				generator.body = bodySettings;

				orbit.State(time, out Vector3d position, out Vector3d velocity);
				go.transform.SetPositionAndRotation((sun.SimPosition + position).ToVector3(), orbit.Rotation(time));
				body.Velocity = (sun.SimVelocity + velocity).ToVector3();
				body.AngularVelocity = orbit.AngularVelocity;
				go.SetActive(true);

				// Moved with the floating origin like every other body
				if (endless)
				{
					endless.AddPhysicsObject(go.transform);
				}
				belt.SetHidden(i, true);
				_hills[i] = new Hill { index = i, body = body, generator = generator };
			}
		}

		/// The body whose generator settings the hills copy (Tumbling Bean). Its generator is set up at Awake
		/// (SolarSystemSpawner), before anything is generated; in a scene without the spawner the settings are still on
		/// the body's placeholder
		private static bool FindTemplate(string name, out CelestialBodySettings template, out int layer)
		{
			template = null;
			layer = 0;
			CelestialBody found = null;
			foreach (CelestialBody body in NBodySimulation.Bodies)
			{
				if (body && body.bodyName == name)
				{
					found = body;
				}
			}

			if (!found)
			{
				return false;
			}
			CelestialBodyGenerator generator = found.GetComponentInChildren<CelestialBodyGenerator>(true);
			if (generator && generator.body)
			{
				template = generator.body;
			}
			else
			{
				BodyPlaceholder placeholder = found.GetComponentInChildren<BodyPlaceholder>(true);
				if (placeholder)
				{
					template = placeholder.bodySettings;
				}
			}

			layer = found.gameObject.layer;
			return template && template.shape && template.shading && template.shape.heightMapCompute;
		}

		/// One physics step, after the n-body simulation has moved the sun to where it is at the end of this step (and
		/// after the proxies, which find the ship and the astronaut for the hills' pull)
		public void Step(double time, Vector3d sunPosition, Vector3d sunVelocity)
		{
			AsteroidOrbit[] orbits = _belt.Orbits;
			foreach (Hill hill in _hills)
			{
				if (!hill.body)
				{
					continue;
				}
				ref AsteroidOrbit orbit = ref orbits[hill.index];
				orbit.State(time, out Vector3d position, out Vector3d velocity);
				Vector3 world = (sunPosition + position).ToVector3();
				Rigidbody rigidbody = hill.body.Rigidbody;
				rigidbody.MovePosition(world);
				rigidbody.MoveRotation(orbit.Rotation(time));
				hill.body.Velocity = (sunVelocity + velocity).ToVector3();
				hill.body.AngularVelocity = orbit.AngularVelocity;
				if (!hill.measured)
				{
					Measure(hill);
				}
				_belt.Proxies.Pull(world, hill.body.MeanRadius);
			}
		}

		/// Once the generator has built the hill, its real size from the collider's corners: the furthest one is the
		/// hill's radius as the belt sees it (the charts' brackets, the autopilot's hold, the debug teleport), the
		/// average its radius for its pull
		private void Measure(Hill hill)
		{
			MeshCollider collider = hill.generator ? hill.generator.GetComponentInChildren<MeshCollider>() : null;
			Mesh mesh = collider ? collider.sharedMesh : null;
			if (!mesh || mesh.vertexCount == 0)
			{
				return;
			}

			Vector3[] vertices = mesh.vertices;
			float furthest = 0f;
			double sum = 0.0;
			foreach (Vector3 v in vertices)
			{
				float length = v.magnitude;
				furthest = Mathf.Max(furthest, length);
				sum += length;
			}

			float scale = hill.generator.BodyScale;
			_belt.Orbits[hill.index].radius = furthest * scale;
			hill.body.MeanRadius = (float)(sum / vertices.Length) * scale;
			hill.measured = true;
		}

		/// Each hill's level of detail from how much of the screen it fills, with the thresholds LODHandler uses for the
		/// bodies (it only looks after CelestialBodies)
		public void UpdateDetail(Camera cam)
		{
			if (!cam)
			{
				return;
			}
			Vector3 camPosition = cam.transform.position;
			float screen = 2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
			foreach (Hill hill in _hills)
			{
				if (!hill.generator)
				{
					continue;
				}
				float radius = _belt.Orbits[hill.index].radius;
				float distance = (hill.body.transform.position - camPosition).magnitude;
				float height = distance <= radius ? 1 : 2 * radius / (distance * screen);
				hill.generator.SetLOD(height > 0.5f ? 0 : height > 0.2f ? 1 : 2);
			}
		}

		/// Frees the settings copied for the hills (their GameObjects go with the belt's). The generators free their
		/// meshes and buffers as they're destroyed, but may be destroyed after these, so the buffers are let go here too
		public void Dispose()
		{
			foreach (Object copy in _copies)
			{
				if (copy is CelestialBodyShape shape)
				{
					shape.ReleaseBuffers();
				}
				else if (copy is CelestialBodyShading shading)
				{
					shading.ReleaseBuffers();
				}
				if (copy)
				{
					Object.Destroy(copy);
				}
			}

			_copies.Clear();
		}
	}
}
