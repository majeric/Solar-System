using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Bakes a larger solar system into the open scene (undoable), and validates orbit stability.
///
/// Scaling rule (dynamical similarity): if every mass is multiplied by the same factor μ,
/// every distance by D, and every velocity by sqrt(μ / D), the N-body trajectories keep exactly
/// the same shape and only run slower by T = sqrt(D³ / μ). The hand-tuned orbits of the original
/// scene therefore stay just as stable after scaling.
///
/// Mass is derived from radius and surface gravity (M = g R² / G), so μ = gravityScale · radiusScale².
public class SolarSystemScalerWindow : EditorWindow
{
	public float radiusScale = 3;
	public float distanceScale = 4;
	public float gravityScale = 1.5f;
	public bool autoShipThrust = true;
	public float shipThrustScale = 1.5f;
	public bool scaleCraft = true;
	public bool scaleCameraAndLights = true;
	public bool enableDetailScaling = true;

	private float validationTime = 20000;
	private string report = "";
	private Vector2 scroll;

	[MenuItem("Tools/Solar System Scaler")]
	private static void Open()
	{
		GetWindow<SolarSystemScalerWindow>("Solar System Scaler");
	}

	private float MassScale => gravityScale * radiusScale * radiusScale;
	private float VelocityScale => Mathf.Sqrt(MassScale / distanceScale);
	private float TimeScale => distanceScale / VelocityScale;

	private void OnGUI()
	{
		EditorGUILayout.LabelField("Scale", EditorStyles.boldLabel);
		radiusScale = Mathf.Max(0.01f, EditorGUILayout.FloatField("Radius scale", radiusScale));
		distanceScale = Mathf.Max(0.01f, EditorGUILayout.FloatField("Distance scale", distanceScale));
		gravityScale = Mathf.Max(0.01f, EditorGUILayout.FloatField("Surface gravity scale", gravityScale));

		using (new EditorGUI.DisabledScope(true))
		{
			EditorGUILayout.FloatField("→ Mass scale", MassScale);
			EditorGUILayout.FloatField("→ Orbital velocity scale", VelocityScale);
			EditorGUILayout.FloatField("→ Orbital period scale", TimeScale);
		}

		EditorGUILayout.Space();
		EditorGUILayout.LabelField("Also scale", EditorStyles.boldLabel);
		scaleCraft = EditorGUILayout.Toggle("Ship & player", scaleCraft);
		autoShipThrust = EditorGUILayout.Toggle("Ship thrust = gravity scale", autoShipThrust);
		if (autoShipThrust)
		{
			shipThrustScale = gravityScale;
		}

		using (new EditorGUI.DisabledScope(autoShipThrust))
		{
			shipThrustScale = EditorGUILayout.FloatField("Ship thrust scale", shipThrustScale);
		}

		scaleCameraAndLights = EditorGUILayout.Toggle("Camera, lights, orbit display", scaleCameraAndLights);
		enableDetailScaling = EditorGUILayout.Toggle("Mesh detail with radius", enableDetailScaling);

		EditorGUILayout.Space();
		if (GUILayout.Button("Apply scale to open scene"))
		{
			if (EditorUtility.DisplayDialog("Scale solar system",
				    $"Scale '{SceneManager.GetActiveScene().name}' by radius ×{radiusScale}, distance ×{distanceScale}, gravity ×{gravityScale}?\n\nThis can be undone.",
				    "Apply", "Cancel"))
			{
				ApplyScale();
			}
		}

		EditorGUILayout.Space();
		EditorGUILayout.LabelField("Orbits", EditorStyles.boldLabel);
		if (GUILayout.Button("Circularize orbits (set initial velocities)"))
		{
			report = CircularizeOrbits();
			Debug.Log(report);
		}

		validationTime = EditorGUILayout.FloatField("Simulated seconds", validationTime);
		if (GUILayout.Button("Validate orbits"))
		{
			report = ValidateOrbits(validationTime);
			Debug.Log(report);
		}

		scroll = EditorGUILayout.BeginScrollView(scroll);
		EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
		EditorGUILayout.EndScrollView();
	}

	public void ApplyScale()
	{
		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		Vector3[] originalPositions = bodies.Select(b => b.transform.position).ToArray();
		float[] originalRadii = bodies.Select(b => b.radius).ToArray();

		Undo.SetCurrentGroupName("Scale Solar System");
		int undoGroup = Undo.GetCurrentGroup();

		foreach (CelestialBody body in bodies)
		{
			Undo.RecordObject(body, "Scale body");
			Undo.RecordObject(body.transform, "Scale body");
			Rigidbody rb = body.GetComponent<Rigidbody>();
			if (rb)
			{
				Undo.RecordObject(rb, "Scale body");
			}

			body.transform.position *= distanceScale;
			body.radius *= radiusScale;
			body.surfaceGravity *= gravityScale;
			body.initialVelocity *= VelocityScale;
			body.RecalculateMass();

			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
			if (placeholder)
			{
				Undo.RecordObject(placeholder.transform, "Scale body");
				placeholder.transform.localScale = Vector3.one * body.radius;
			}

			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>(true);
			if (generator)
			{
				Undo.RecordObject(generator.transform, "Scale body");
				generator.transform.localScale = Vector3.one * body.radius;
			}

			if (scaleCameraAndLights)
			{
				foreach (Light light in body.GetComponentsInChildren<Light>(true))
				{
					if (light.type == LightType.Point)
					{
						Undo.RecordObject(light, "Scale body");
						light.range *= distanceScale;
					}
				}
			}

			EditorUtility.SetDirty(body);
		}

		if (scaleCraft)
		{
			Ship ship = FindFirstObjectByType<Ship>();
			if (ship)
			{
				Undo.RecordObject(ship, "Scale ship");
				Undo.RecordObject(ship.transform, "Scale ship");
				ship.transform.position = ScaleCraftPosition(ship.transform.position, originalPositions, originalRadii);
				ship.thrustStrength *= shipThrustScale;
			}

			PlayerController player = FindFirstObjectByType<PlayerController>();
			if (player)
			{
				Undo.RecordObject(player, "Scale player");
				Undo.RecordObject(player.transform, "Scale player");
				player.transform.position = ScaleCraftPosition(player.transform.position, originalPositions, originalRadii);
				// Jump height stays the same when launch speed grows with sqrt(g)
				player.jumpForce *= Mathf.Sqrt(gravityScale);
				player.jetpackForce *= gravityScale;
			}
		}

		if (scaleCameraAndLights)
		{
			foreach (Camera cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
			{
				Undo.RecordObject(cam, "Scale camera");
				cam.farClipPlane *= distanceScale;
			}

			OrbitDebugDisplay orbitDisplay = FindFirstObjectByType<OrbitDebugDisplay>();
			if (orbitDisplay)
			{
				Undo.RecordObject(orbitDisplay, "Scale orbit display");
				// Same number of steps covers the same fraction of each (now longer) orbit
				orbitDisplay.timeStep *= TimeScale;
				orbitDisplay.width *= distanceScale;
			}
		}

		if (enableDetailScaling)
		{
			SolarSystemSpawner spawner = FindFirstObjectByType<SolarSystemSpawner>();
			if (spawner)
			{
				Undo.RecordObject(spawner, "Scale detail");
				spawner.scaleResolutionWithRadius = true;
			}
		}

		Undo.CollapseUndoOperations(undoGroup);
		EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
		Debug.Log($"Solar system scaled: radius ×{radiusScale}, distance ×{distanceScale}, gravity ×{gravityScale}, mass ×{MassScale}, velocity ×{VelocityScale:F3}, period ×{TimeScale:F3}");
	}

	// Craft resting near a body keep their altitude above its (scaled) surface; others scale with distance.
	private Vector3 ScaleCraftPosition(Vector3 position, Vector3[] bodyPositions, float[] bodyRadii)
	{
		for (int i = 0; i < bodyPositions.Length; i++)
		{
			Vector3 offset = position - bodyPositions[i];
			float distance = offset.magnitude;
			if (distance < bodyRadii[i] * 1.5f)
			{
				float altitude = distance - bodyRadii[i];
				Vector3 direction = distance > 0.001f ? offset / distance : Vector3.up;
				return bodyPositions[i] * distanceScale + direction * (bodyRadii[i] * radiusScale + altitude);
			}
		}

		return position * distanceScale;
	}

	public class OrbitSnapshot
	{
		public string[] names;
		public float[] radii;
		public float[] masses;
		public Vector3[] positions;
		public Vector3[] velocities;
	}

	// Latest result of a validation started with StartBackgroundValidation (null while running)
	public static volatile string backgroundReport;

	public static OrbitSnapshot TakeSnapshot()
	{
		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		foreach (CelestialBody body in bodies)
		{
			body.RecalculateMass();
		}

		return new OrbitSnapshot
		{
			names = bodies.Select(b => b.name).ToArray(),
			radii = bodies.Select(b => b.radius).ToArray(),
			masses = bodies.Select(b => b.Mass).ToArray(),
			positions = bodies.Select(b => b.transform.position).ToArray(),
			velocities = bodies.Select(b => b.initialVelocity).ToArray()
		};
	}

	public static void StartBackgroundValidation(float duration)
	{
		OrbitSnapshot snapshot = TakeSnapshot();
		backgroundReport = null;
		System.Threading.Tasks.Task.Run(() => backgroundReport = ValidateOrbits(snapshot, duration, null));
	}

	// Sets every body's initial velocity for circular orbits, keeping positions. Works bottom-up through the
	// primary hierarchy in Jacobi fashion: each satellite subsystem (a body plus its own satellites) is put on a
	// circular two-body orbit around the barycentre of everything inside it, and the recoil is shared so each
	// subsystem has zero net momentum. The whole system ends up with zero momentum, so it doesn't drift.
	public static string CircularizeOrbits()
	{
		CelestialBody[] bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		int n = bodies.Length;
		foreach (CelestialBody body in bodies)
		{
			body.RecalculateMass();
		}

		float[] masses = bodies.Select(b => b.Mass).ToArray();
		Vector3[] pos = bodies.Select(b => b.transform.position).ToArray();
		int[] primary = OrbitHierarchy.FindPrimaries(masses, pos);

		// Orbital plane normal from the existing angular momentum, so the direction of travel is preserved
		Vector3 angularMomentum = Vector3.zero;
		for (int i = 0; i < n; i++)
		{
			angularMomentum += masses[i] * Vector3.Cross(pos[i], bodies[i].initialVelocity);
		}

		Vector3 normal = angularMomentum.sqrMagnitude > 0 ? angularMomentum.normalized : Vector3.back;

		List<int>[] children = new List<int>[n];
		for (int i = 0; i < n; i++)
		{
			children[i] = new List<int>();
		}

		for (int i = 0; i < n; i++)
		{
			if (primary[i] >= 0)
			{
				children[primary[i]].Add(i);
			}
		}

		Vector3[] vel = new Vector3[n];
		StringBuilder sb = new StringBuilder();
		sb.AppendLine("Circularized orbits:");

		List<int> Build(int node)
		{
			List<int> group = new List<int> { node };
			foreach (int child in children[node].OrderBy(c => (pos[c] - pos[node]).sqrMagnitude))
			{
				List<int> sub = Build(child);
				(float innerMass, Vector3 innerCentre) = Barycentre(group, masses, pos);
				(float subMass, Vector3 subCentre) = Barycentre(sub, masses, pos);
				Vector3 offset = subCentre - innerCentre;
				float distance = offset.magnitude;
				float speed = Mathf.Sqrt(Universe.gravitationalConstant * (innerMass + subMass) / distance);
				Vector3 dir = Vector3.Cross(normal, offset / distance).normalized;
				Vector3 relative = dir * speed;
				float total = innerMass + subMass;
				foreach (int i in group)
				{
					vel[i] -= relative * (subMass / total);
				}

				foreach (int i in sub)
				{
					vel[i] += relative * (innerMass / total);
				}

				sb.AppendLine($"  {bodies[child].name} around {bodies[node].name}: distance {distance:F0}, speed {speed:F2}");
				group.AddRange(sub);
			}

			return group;
		}

		for (int i = 0; i < n; i++)
		{
			if (primary[i] < 0)
			{
				Build(i);
			}
		}

		Undo.RecordObjects(bodies.ToArray<Object>(), "Circularize orbits");
		for (int i = 0; i < n; i++)
		{
			bodies[i].initialVelocity = vel[i];
			EditorUtility.SetDirty(bodies[i]);
		}

		EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
		return sb.ToString();
	}

	private static (float mass, Vector3 centre) Barycentre(List<int> group, float[] masses, Vector3[] pos)
	{
		float mass = 0f;
		Vector3 weighted = Vector3.zero;
		foreach (int i in group)
		{
			mass += masses[i];
			weighted += pos[i] * masses[i];
		}

		return (mass, weighted / mass);
	}

	private static string ValidateOrbits(float duration)
	{
		string report = ValidateOrbits(TakeSnapshot(), duration, (t, progress) =>
			EditorUtility.DisplayCancelableProgressBar("Validating orbits", $"t = {t:F0} / {duration:F0} s", progress));
		EditorUtility.ClearProgressBar();
		return report;
	}

	// Runs the same double-precision integration as NBodySimulation (velocities first, then positions, at the physics
	// time step) and reports, for each body, how its distance to its primary varies, plus closest approaches.
	// Thread safe: touches no Unity objects. Progress callback returns true to cancel.
	public static string ValidateOrbits(OrbitSnapshot snapshot, float duration, System.Func<float, float, bool> progress)
	{
		int n = snapshot.names.Length;
		float[] masses = snapshot.masses;
		Vector3d[] pos = snapshot.positions.Select(p => new Vector3d(p)).ToArray();
		Vector3d[] vel = snapshot.velocities.Select(v => new Vector3d(v)).ToArray();

		int[] primary = OrbitHierarchy.FindPrimaries(masses, snapshot.positions);

		float[] initialDst = new float[n];
		float[] minDst = new float[n];
		float[] maxDst = new float[n];
		for (int i = 0; i < n; i++)
		{
			if (primary[i] >= 0)
			{
				initialDst[i] = minDst[i] = maxDst[i] = (float)System.Math.Sqrt((pos[primary[i]] - pos[i]).SqrMagnitude);
			}
		}

		float[,] closest = new float[n, n];
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
		{
			closest[i, j] = float.MaxValue;
		}
		}

		float dt = Universe.physicsTimeStep;
		int steps = Mathf.CeilToInt(duration / dt);
		Vector3d[] acc = new Vector3d[n];
		bool cancelled = false;

		for (int step = 0; step < steps; step++)
		{
			if (progress != null && step % 20000 == 0 && progress(step * dt, step / (float)steps))
			{
				cancelled = true;
				break;
			}

			for (int i = 0; i < n; i++)
			{
				Vector3d a = new Vector3d();
				for (int j = 0; j < n; j++)
				{
					if (i == j)
					{
						continue;
					}

					Vector3d delta = pos[j] - pos[i];
					double sqrDst = delta.SqrMagnitude;
					a += delta * (Universe.gravitationalConstant * (double)masses[j] / (sqrDst * System.Math.Sqrt(sqrDst)));
					if (j > i)
					{
						closest[i, j] = Mathf.Min(closest[i, j], (float)System.Math.Sqrt(sqrDst));
					}
				}

				acc[i] = a;
			}

			for (int i = 0; i < n; i++)
			{
				vel[i] += acc[i] * dt;
			}

			for (int i = 0; i < n; i++)
			{
				pos[i] += vel[i] * dt;
			}

			for (int i = 0; i < n; i++)
			{
				if (primary[i] >= 0)
				{
					float d = (float)System.Math.Sqrt((pos[primary[i]] - pos[i]).SqrMagnitude);
					minDst[i] = Mathf.Min(minDst[i], d);
					maxDst[i] = Mathf.Max(maxDst[i], d);
				}
			}
		}

		StringBuilder sb = new StringBuilder();
		sb.AppendLine($"Orbit validation: {(cancelled ? "CANCELLED, partial " : "")}{duration:F0} s at dt {dt}");
		sb.AppendLine("Body → primary: initial dst, min/initial, max/initial");
		bool ok = true;
		for (int i = 0; i < n; i++)
		{
			if (primary[i] < 0)
			{
				continue;
			}

			float lo = minDst[i] / initialDst[i];
			float hi = maxDst[i] / initialDst[i];
			string flag = lo < 0.5f || hi > 2f ? "  ⚠ UNSTABLE" : "";
			ok &= flag.Length == 0;
			sb.AppendLine($"  {snapshot.names[i]} → {snapshot.names[primary[i]]}: {initialDst[i]:F0}, {lo:F3}, {hi:F3}{flag}");
		}

		sb.AppendLine("Collisions (closest approach < sum of radii):");
		bool anyCollision = false;
		for (int i = 0; i < n; i++)
		{
			for (int j = i + 1; j < n; j++)
		{
			if (closest[i, j] < snapshot.radii[i] + snapshot.radii[j])
			{
				anyCollision = true;
				sb.AppendLine($"  ⚠ {snapshot.names[i]} × {snapshot.names[j]}: {closest[i, j]:F0} < {snapshot.radii[i] + snapshot.radii[j]:F0}");
			}
		}
		}

		if (!anyCollision)
		{
			sb.AppendLine("  none");
		}

		sb.AppendLine(ok && !anyCollision ? "RESULT: stable" : "RESULT: problems found");
		return sb.ToString();
	}
}
