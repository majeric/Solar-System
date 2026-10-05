using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// A saved game, written as JSON to Application.persistentDataPath/save.json.
/// The world is moving in every sense: the floating origin shifts everything now and then, the bodies orbit, and the
/// planets and Fair Weather turn. So the bodies are saved as the n-body simulation holds them (double precision,
/// with each turning body's rotation and spin angle), and the ship and astronaut relative to the body they're on or
/// near, in that body's own turning frame. Restored in that order, the ship lands back on the same spot of the same
/// ground, moving with it, whatever the floating origin was doing.
[Serializable]
public class SaveData
{
	public int version = 1;
	public string savedAt;       // local time, ISO 8601
	public string scene;
	public string place;         // the body the astronaut (or the ship, when piloting) was at, for the menus
	public List<SavedBody> bodies = new();
	public bool piloting;
	public bool hatchOpen;
	public SavedPose ship = new();
	public SavedPose player = new();
	// Progress kept in PlayerPrefs (CatRescue and Charts), as it was when saved
	public string catsRescued = "";
	public string chartedBodies = "";
}

[Serializable]
public class SavedBody
{
	public string name;
	public string position;          // simulation position and velocity, doubles as "x y z" (JsonUtility's floats aren't enough)
	public string velocity;
	public Quaternion rotation;
	public bool turns;               // a PlanetRotation or SpinHabitat: angle and angular velocity below
	public string angle;
	public Vector3 angularVelocity;
}

[Serializable]
public class SavedPose
{
	public string body;              // the reference body, by name (empty: world space)
	public Vector3 position;         // in the body's turning frame (or its non-turning axes)
	public Quaternion rotation;
	public Vector3 velocity;         // relative to the body's ground at that point
	public Vector3 angularVelocity;  // relative to the body's turning
}

public static class GameSave
{
	public const string CatsKey = "CatsRescued";     // CatRescue's key
	public const string ChartsKey = "ChartedBodies"; // Charts's key

	private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	public static string FilePath => Path.Combine(Application.persistentDataPath, "save.json");

	public static bool Exists => File.Exists(FilePath);

	public static SaveData Read(out string error)
	{
		try
		{
			SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
			if (data == null || data.bodies == null || data.bodies.Count == 0)
			{
				error = "The saved game is empty or damaged";
				return null;
			}

			error = null;
			return data;
		}
		catch (Exception e)
		{
			error = "Couldn't read the saved game: " + e.Message;
			return null;
		}
	}

	public static bool Write(SaveData data, out string error)
	{
		try
		{
			// Written beside the old save and swapped in, so a failed write never loses it
			string temporary = FilePath + ".tmp";
			File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
			if (File.Exists(FilePath))
			{
				File.Delete(FilePath);
			}

			File.Move(temporary, FilePath);
			error = null;
			return true;
		}
		catch (Exception e)
		{
			error = "Couldn't save the game: " + e.Message;
			return false;
		}
	}

	public static void Delete()
	{
		try
		{
			if (File.Exists(FilePath))
			{
				File.Delete(FilePath);
			}
		}
		catch (Exception e)
		{
			Debug.LogWarning("Couldn't delete the saved game: " + e.Message);
		}
	}

	/// When and where a save was made, for the menus
	public static string Describe(SaveData data)
	{
		string when = DateTime.TryParse(data.savedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime time)
			? time.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture)
			: "";
		return string.IsNullOrEmpty(data.place) ? when : $"{when}  -  {data.place}";
	}

	// =================================================================== capture
	public static SaveData Capture(Ship ship, PlayerController player)
	{
		SaveData data = new SaveData
		{
			savedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
			scene = SceneManager.GetActiveScene().name,
			catsRescued = PlayerPrefs.GetString(CatsKey, ""),
			chartedBodies = PlayerPrefs.GetString(ChartsKey, "")
		};

		foreach (CelestialBody body in NBodySimulation.Bodies)
		{
			if (!body)
			{
				continue;
			}

			SavedBody saved = new SavedBody
			{
				name = body.bodyName,
				position = Format(body.SimPosition),
				velocity = Format(body.SimVelocity),
				rotation = body.Rigidbody.rotation
			};

			MonoBehaviour turning = TurningComponent(body);
			if (turning != null && TryGetField(turning, "_angle", out double angle))
			{
				saved.turns = true;
				saved.angle = angle.ToString("R", CultureInfo.InvariantCulture);
				saved.angularVelocity = ((IRotatingFrame)turning).AngularVelocity;
			}

			data.bodies.Add(saved);
		}

		data.piloting = ship.IsPiloted;
		data.hatchOpen = ship.HatchOpen;

		// A parked ship is kinematic and reports no spin of its own: it turns with the ground
		Rigidbody rb = ship.Rigidbody;
		CelestialBody shipBody = ReferenceBody(rb.position);
		Vector3 shipSpin = rb.isKinematic ? FrameSpin(shipBody) : rb.angularVelocity;
		data.ship = CapturePose(shipBody, rb.position, rb.rotation, ship.Velocity, shipSpin);

		if (!ship.IsPiloted && player && player.gameObject.activeInHierarchy)
		{
			CelestialBody playerBody = ReferenceBody(player.Rigidbody.position);
			data.player = CapturePose(playerBody, player.Rigidbody.position, player.transform.rotation, player.Rigidbody.linearVelocity, Vector3.zero);
			data.place = data.player.body;
		}
		else
		{
			data.place = data.ship.body;
		}

		return data;
	}

	/// The body something is on or near: a spinning habitat whose ring it's in, else the body with the nearest surface
	private static CelestialBody ReferenceBody(Vector3 position)
	{
		SpinHabitat habitat = SpinHabitat.Containing(position, out _, out _);
		return habitat ? habitat.Body : Ship.NearestSurface(position, out _);
	}

	private static SavedPose CapturePose(CelestialBody body, Vector3 position, Quaternion rotation, Vector3 velocity, Vector3 angularVelocity)
	{
		if (!body)
		{
			return new SavedPose { body = "", position = position, rotation = rotation, velocity = velocity, angularVelocity = angularVelocity };
		}

		IRotatingFrame frame = RotatingFrame.Of(body);
		Quaternion inverse = Quaternion.Inverse(frame != null ? frame.PhysicsRotation : Quaternion.identity);
		return new SavedPose
		{
			body = body.bodyName,
			position = inverse * (position - body.Position),
			rotation = inverse * rotation,
			velocity = inverse * (velocity - body.VelocityAt(position)),
			angularVelocity = inverse * (angularVelocity - FrameSpin(body))
		};
	}

	// =================================================================== restore
	/// Puts the world back as saved: the bodies first, then the ship and the astronaut through their bodies' frames.
	/// Returns a warning for anything that couldn't be restored, or null.
	public static string Apply(SaveData data, Ship ship, PlayerController player)
	{
		string warning = null;
		StopWhatWasHappening(ship, player);

		// ---- the bodies, matched by name (in order, should two share one)
		CelestialBody[] bodies = NBodySimulation.Bodies;
		HashSet<CelestialBody> used = new HashSet<CelestialBody>();
		foreach (SavedBody saved in data.bodies)
		{
			CelestialBody body = null;
			foreach (CelestialBody candidate in bodies)
			{
				if (candidate && candidate.bodyName == saved.name && !used.Contains(candidate))
				{
					body = candidate;
					break;
				}
			}

			if (!body)
			{
				warning = $"{saved.name} is no longer in the solar system";
				continue;
			}

			used.Add(body);
			Vector3d position = Parse(saved.position);
			Vector3d velocity = Parse(saved.velocity);
			body.Launch(position.ToVector3(), velocity.ToVector3());
			// Launch goes through floats; put the simulation's own double-precision state back exactly
			SetProperty(body, nameof(CelestialBody.SimPosition), position);
			SetProperty(body, nameof(CelestialBody.SimVelocity), velocity);

			Quaternion rotation = Valid(saved.rotation);
			body.transform.rotation = rotation;
			body.Rigidbody.rotation = rotation;

			MonoBehaviour turning = TurningComponent(body);
			if (turning != null && saved.turns && double.TryParse(saved.angle, NumberStyles.Float, CultureInfo.InvariantCulture, out double angle))
			{
				SetField(turning, "_angle", angle);
				if (turning is SpinHabitat)
				{
					// Its axis and angular velocity are worked out each physics step; until the next one, what was saved
					SetField(turning, "_axis", rotation * Vector3.up);
					SetField(turning, "_angularVelocity", saved.angularVelocity);
					SetProperty(turning, nameof(SpinHabitat.TargetRotation), rotation);
				}
			}
		}

		Physics.SyncTransforms();

		// ---- the ship
		RestorePose(data.ship, out Vector3 shipPosition, out Quaternion shipRotation, out Vector3 shipVelocity, out Vector3 shipSpin);
		ship.TeleportTo(shipPosition, shipVelocity, shipRotation);
		ship.Rigidbody.angularVelocity = shipSpin;

		// ---- in the pilot's seat, or on foot
		if (data.piloting)
		{
			if (!ship.IsPiloted)
			{
				ship.PilotShip();
				if (ship.flightControls)
				{
					ship.flightControls.ForcePlayerInInteractionZone();
				}
			}
		}
		else
		{
			if (ship.IsPiloted)
			{
				ship.TogglePiloting();   // stands the astronaut up out of the seat; moved to the saved spot below
			}

			RestorePose(data.player, out Vector3 position, out Quaternion rotation, out Vector3 velocity, out _);
			player.transform.SetPositionAndRotation(position, rotation);
			player.Rigidbody.position = position;
			player.Rigidbody.rotation = rotation;
			player.Camera.transform.localRotation = Quaternion.identity;   // look level
			player.ExitFromSpaceship();                                     // resets the view and forgets any vehicle
			player.SetVelocity(velocity);                                   // and forgets the ground it was on
		}

		if (ship.HatchOpen != data.hatchOpen)
		{
			ship.ToggleHatch();
		}

		Physics.SyncTransforms();
		return warning;
	}

	private static void RestorePose(SavedPose pose, out Vector3 position, out Quaternion rotation, out Vector3 velocity, out Vector3 angularVelocity)
	{
		CelestialBody body = FindBody(pose.body);
		if (!body)
		{
			position = pose.position;
			rotation = Valid(pose.rotation);
			velocity = pose.velocity;
			angularVelocity = pose.angularVelocity;
			return;
		}

		IRotatingFrame frame = RotatingFrame.Of(body);
		Quaternion turn = frame != null ? frame.PhysicsRotation : Quaternion.identity;
		position = body.Position + turn * pose.position;
		rotation = turn * Valid(pose.rotation);
		velocity = turn * pose.velocity + body.VelocityAt(position);
		angularVelocity = turn * pose.angularVelocity + FrameSpin(body);
	}

	/// Anything in progress that a jump in space would confuse: the autopilot flying the plan, station-keeping at a Lagrange
	/// point, the grappling hook's line
	private static void StopWhatWasHappening(Ship ship, PlayerController player)
	{
		NavPlan.Engage(false);

		if (ship.TryGetComponent(out OrbitTeleport orbitTeleport))
		{
			SetField(orbitTeleport, "stationGroup", null);
		}

		ship.DisengageCruise();

		if (player && player.TryGetComponent(out GrapplingHook hook))
		{
			MethodInfo release = typeof(GrapplingHook).GetMethod("Release", Members);
			if (release != null && release.GetParameters().Length == 0)
			{
				release.Invoke(hook, null);
			}
		}
	}

	// =================================================================== helpers
	private static CelestialBody FindBody(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}

		foreach (CelestialBody body in NBodySimulation.Bodies)
		{
			if (body && body.bodyName == name)
			{
				return body;
			}
		}

		return null;
	}

	private static MonoBehaviour TurningComponent(CelestialBody body)
	{
		if (body.TryGetComponent(out SpinHabitat habitat))
		{
			return habitat;
		}

		return body.TryGetComponent(out PlanetRotation rotation) ? rotation : null;
	}

	private static Vector3 FrameSpin(CelestialBody body)
	{
		IRotatingFrame frame = RotatingFrame.Of(body);
		return frame != null ? frame.AngularVelocity : Vector3.zero;
	}

	private static Quaternion Valid(Quaternion q)
	{
		float length = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
		return length < 1e-6f ? Quaternion.identity : q.normalized;
	}

	private static string Format(Vector3d v)
	{
		return string.Join(" ",
			v.x.ToString("R", CultureInfo.InvariantCulture),
			v.y.ToString("R", CultureInfo.InvariantCulture),
			v.z.ToString("R", CultureInfo.InvariantCulture));
	}

	private static Vector3d Parse(string text)
	{
		string[] parts = (text ?? "").Split(' ');
		if (parts.Length != 3)
		{
			return new Vector3d();
		}

		double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double x);
		double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double y);
		double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double z);
		return new Vector3d(x, y, z);
	}

	// The turning bodies keep their spin angle, and CelestialBody its double-precision state, to themselves; they're
	// reached by reflection so the physics classes don't change for the save system. A missing member is reported.
	private static bool TryGetField<T>(object target, string field, out T value)
	{
		FieldInfo info = target.GetType().GetField(field, Members);
		if (info != null && info.GetValue(target) is T v)
		{
			value = v;
			return true;
		}

		Debug.LogWarning($"GameSave: {target.GetType().Name}.{field} not found");
		value = default;
		return false;
	}

	private static void SetField(object target, string field, object value)
	{
		FieldInfo info = target.GetType().GetField(field, Members);
		if (info == null)
		{
			Debug.LogWarning($"GameSave: {target.GetType().Name}.{field} not found");
			return;
		}

		info.SetValue(target, value);
	}

	private static void SetProperty(object target, string property, object value)
	{
		PropertyInfo info = target.GetType().GetProperty(property, Members);
		MethodInfo setter = info != null ? info.GetSetMethod(true) : null;
		if (setter == null)
		{
			Debug.LogWarning($"GameSave: {target.GetType().Name}.{property} can't be set");
			return;
		}

		setter.Invoke(target, new[] { value });
	}
}
