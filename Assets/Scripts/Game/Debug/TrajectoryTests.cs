#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// Tests of the trajectory predictor (TrajectoryPredictor), run in play mode in the real scene: from a standard site
/// the flight is predicted, then the real ship coasts (nobody flying it, physics alone) and its position is compared
/// with the prediction's at the same moments. Run them with TrajectoryTests.Run() from the editor (or
/// tools/trajectory-tests.sh), then read Status and Report
public class TrajectoryTests : MonoBehaviour
{
	public static string Status = "idle";   // idle, running <test>, passed, failed
	public static string Report = "";

	/// The coasts run this many times faster than real time (the physics steps are the same 0.01 s)
	private const float Speed = 4;

	private readonly StringBuilder _report = new();
	private bool _failed;
	private string _failure;

	private static readonly (string name, Func<TrajectoryTests, IEnumerator> test)[] Tests =
	{
		("A low orbit round Humble Abode matches the prediction", t => t.OrbitCoast()),
		("A planned burn matches the same burn on the real ship", t => t.BurnMatches()),
		("A coast in deep space matches the prediction", t => t.DeepSpaceCoast()),
		("The navigation station keeps the prediction fresh, cheaply", t => t.Refresh()),
		("The autopilot flies a planned prograde burn onto the planned orbit", t => t.FlyPlannedBurn(new Vector3(0, 0, 12))),
		("The autopilot flies a planned retrograde and normal burn onto the planned orbit", t => t.FlyPlannedBurn(new Vector3(0, 15, -3))),
		("The autopilot flies a planned capture by Constant Companion", t => t.FlyCapture()),
		("A transfer from Humble Abode to Cyclops is planned, and its departure flown", t => t.CyclopsTransfer()),
		("Time warp on rails keeps the ship on its predicted orbit", t => t.WarpCoast()),
		("The autopilot flies a planned burn after a time warp", t => t.FlyPlannedBurn(new Vector3(0, 0, 12), 1200, 100)),
		("The time warp drops for each burn and goes back up between them", t => t.WarpBetweenBurns()),
	};

	/// Runs the tests whose names contain filter (all of them if it's empty; several joined by |)
	public static string Run(string filter = "")
	{
		if (!Application.isPlaying)
		{
			return "Enter play mode first";
		}
		TrajectoryTests existing = FindFirstObjectByType<TrajectoryTests>();
		if (existing)
		{
			Destroy(existing.gameObject);
		}
		TrajectoryTests runner = new GameObject("Trajectory Tests").AddComponent<TrajectoryTests>();
		runner.StartCoroutine(runner.RunAll(filter ?? ""));
		return "started";
	}

	private IEnumerator RunAll(string filter)
	{
		Status = "running";
		Report = "";
		int passed = 0;
		int failed = 0;
		while (Time.time < 4)
		{
			if (Time.timeScale == 0)
			{
				Time.timeScale = 1;
			}
			yield return null;
		}

		string[] wanted = filter.Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
		bool Picked(string name) => wanted.Length == 0 || wanted.Any(w => name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
		foreach ((string name, Func<TrajectoryTests, IEnumerator> test) in Tests.Where(t => Picked(t.name)))
		{
			Status = "running " + name;
			_failed = false;
			_failure = null;
			IEnumerator routine = test(this);
			float t0 = Time.realtimeSinceStartup;
			while (true)
			{
				object current;
				try
				{
					if (!routine.MoveNext())
					{
						break;
					}
					current = routine.Current;
				}
				catch (Exception e)
				{
					Fail("threw " + e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace);
					break;
				}

				if (_failed)
				{
					break;
				}
				yield return current;
			}

			Time.timeScale = 1;
			string line = (_failed ? "FAIL " : "PASS ") + name + $" ({Time.realtimeSinceStartup - t0:F0} s)" + (_failed ? ": " + _failure : "");
			_report.AppendLine(line);
			Debug.Log("TRAJTEST " + line);
			if (_failed)
			{
				failed++;
			}
			else
			{
				passed++;
			}
			Report = _report.ToString();
		}

		Status = failed == 0 ? $"passed {passed}" : $"failed {failed} of {passed + failed}";
		Report = _report.ToString();
		Debug.Log("TRAJTEST " + Status + "\n" + Report);
	}

	private void Fail(string message)
	{
		if (_failed)
		{
			return;
		}
		_failed = true;
		_failure = message;
	}

	private void Check(bool condition, string message)
	{
		if (!condition)
		{
			Fail(message);
		}
	}

	private void Note(string text) => _report.AppendLine("    " + text);

	private static Ship Ship => FindFirstObjectByType<Ship>();
	private static CelestialBody Sun => FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).First(b => b.bodyType == CelestialBody.BodyType.Sun);
	private static CelestialBody Body(string name) => FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == name);

	/// The ship at a standard site with the astronaut seated at its navigation station (switched off, so nothing
	/// inside pushes on the hull, and the camera, which the floating origin follows, rides with the ship), then a
	/// second of coasting for the placement to settle
	private IEnumerator AtSite(string site)
	{
		Check(TestSites.Place(site, ship: true, player: false), "couldn't place the ship: " + TestSites.Report);
		yield return null;
		yield return null;
		Ship ship = Ship;
		ShipStation station = ship.GetComponentsInChildren<ShipStation>(true).FirstOrDefault(s => s.kind == ShipStation.Kind.Navigation);
		Check(station, "the ship has no navigation station");
		if (station)
		{
			ship.SitAt(station);
		}
		yield return null;
		Check(ship.SeatedAt == station, "couldn't sit at the navigation station");
		for (int i = 0; i < 100; i++)
		{
			yield return new WaitForFixedUpdate();
		}
	}

	/// Where the real ship is now, relative to the sun, as the prediction gives it
	private static Vector3d ShipFromSun(Ship ship, CelestialBody sun) => new Vector3d(ship.Rigidbody.position) - sun.SimPosition;

	/// Lets the ship coast for the seconds given (game time), comparing its position with the prediction's every
	/// sampleEvery seconds; eachStep runs after every physics step with the seconds since the prediction's start
	private IEnumerator Coast(Trajectory predicted, double seconds, double sampleEvery, List<(double time, double error)> errors, Action<double> eachStep = null)
	{
		Ship ship = Ship;
		CelestialBody sun = Sun;
		double start = predicted.StartTime;
		double next = sampleEvery;
		Time.timeScale = Speed;
		while (true)
		{
			yield return new WaitForFixedUpdate();
			double t = GameClock.Now - start;
			eachStep?.Invoke(t);
			if (t >= next - 1e-6)
			{
				if (predicted.SampleAt(t, out Vector3d p, out _, out _))
				{
					errors.Add((t, Math.Sqrt((ShipFromSun(ship, sun) - p).SqrMagnitude)));
				}
				else
				{
					Fail($"the prediction doesn't reach {t:F1} s");
					break;
				}

				next += sampleEvery;
			}

			if (t >= seconds - 1e-6)
			{
				break;
			}
		}

		Time.timeScale = 1;
	}

	private static string Errors(List<(double time, double error)> errors) =>
		string.Join(", ", errors.Select(e => $"{e.time:F0} s {e.error:F2} m"));

	private static string Describe(Trajectory t)
	{
		string body = t.Points.Count > 0 ? t.Bodies[t.Points[0].Dominant].bodyName : "?";
		return $"{t.Points.Count} points, {t.Steps} steps, {t.Milliseconds:F1} ms; round {body}; periapsis {Height(t, t.PeriapsisIndex)}, apoapsis {Height(t, t.ApoapsisIndex)}"
			+ (t.ImpactIndex >= 0 ? $", hits {t.Bodies[t.ImpactBody].bodyName} at {t.Points[t.ImpactIndex].Time:F0} s" : ", no impact");
	}

	private static string Height(Trajectory t, int index)
	{
		if (index < 0)
		{
			return "none";
		}
		TrajectoryPoint p = t.Points[index];
		double r = Math.Sqrt((p.Position - t.BodyAt(index, p.Dominant)).SqrMagnitude);
		return $"{r - t.Bodies[p.Dominant].radius:F0} m up at {p.Time:F0} s";
	}

	/// In the standard low orbit, half an hour predicted, two minutes flown: the real ship stays within a metre
	/// of the prediction (it goes 200 m/s, so a timing slip of a few hundredths of a second would show); and slowed, it
	/// is predicted to fall into the sea
	private IEnumerator OrbitCoast()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Trajectory predicted = TrajectoryPredictor.Predict(Ship, 1800);
		Note(Describe(predicted));
		int home = Array.IndexOf(predicted.Bodies, Body("Humble Abode"));
		Check(predicted.Points[0].Dominant == home, "Humble Abode isn't the dominant body in its own low orbit");
		Check(predicted.ImpactIndex < 0, "a low orbit was predicted to hit something");
		Check(predicted.PeriapsisIndex >= 0 && predicted.ApoapsisIndex >= 0, "no periapsis or apoapsis found in half an hour of orbits");
		List<(double, double)> errors = new List<(double, double)>();
		yield return Coast(predicted, 120, 10, errors);
		Note("error: " + Errors(errors));
		Check(errors.Count > 0 && errors.Max(e => e.Item2) < 1, $"the ship strayed {errors.Max(e => e.Item2):F1} m from the prediction");

		// Slowed by 150 m/s it falls: the prediction ends at Humble Abode's sea
		Trajectory fall = TrajectoryPredictor.Predict(Ship, 1800, new[] { new Burn { Time = 0, DeltaV = new Vector3(0, 0, -150) } });
		Note("slowed 150 m/s: " + Describe(fall));
		Check(fall.ImpactIndex >= 0 && fall.ImpactBody == home, "slowed to fall, no impact on Humble Abode was predicted");
		if (fall.ImpactIndex >= 0)
		{
			TrajectoryPoint p = fall.Points[fall.ImpactIndex];
			double r = Math.Sqrt((p.Position - fall.BodyAt(fall.ImpactIndex, home)).SqrMagnitude);
			Check(Math.Abs(r - fall.SurfaceRadius[home]) < 1, $"the impact point is {r - fall.SurfaceRadius[home]:F1} m off the surface");
		}
	}

	/// In the low orbit, a 100 m/s prograde burn planned 5 s ahead (enough to escape Humble Abode) is predicted, then
	/// the same burn is given to the real ship at that moment: the velocity change agrees, and so does the flight
	/// after it, outward towards the sun's orbit
	private IEnumerator BurnMatches()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Ship ship = Ship;
		CelestialBody home = Body("Humble Abode");
		Burn burn = new Burn { Time = 5, DeltaV = new Vector3(0, 0, 100) };
		Trajectory predicted = TrajectoryPredictor.Predict(ship, 1800, new[] { burn });
		Note(Describe(predicted));
		Check(predicted.BurnIndices.Count == 1, "the burn wasn't applied in the prediction");
		if (_failed)
		{
			yield break;
		}
		TrajectoryPoint after = predicted.Points[predicted.BurnIndices[0]];
		TrajectoryPoint before = predicted.Points[predicted.BurnIndices[0] - 1];
		Vector3d predictedChange = after.Velocity - before.Velocity;
		Check(Math.Abs(Math.Sqrt(predictedChange.SqrMagnitude) - 100) < 0.01, $"the predicted burn changed the speed by {Math.Sqrt(predictedChange.SqrMagnitude):F2} m/s, not 100");

		bool burnt = false;
		Vector3d realChange = new Vector3d();
		List<(double, double)> errors = new List<(double, double)>();
		yield return Coast(predicted, 120, 10, errors, t =>
		{
			// The game's clock adds up float steps, so the step at 5 s may read a hair under it: within half a step
			if (burnt || t < burn.Time - 0.005)
			{
				return;
			}
			burnt = true;
			// The same burn from the real ship's state: prograde round Humble Abode, now. Velocities in the game trail
			// positions by half a physics step (velocity is stepped first), so both are brought to the same moment, as
			// the predictor does; uncorrected, the burn pointed 0.006 degrees off and the flights parted 1.5 m in 2 minutes
			float half = 0.5f * Time.fixedDeltaTime;
			Vector3d rel = new Vector3d(ship.Rigidbody.position) - home.SimPosition;
			Vector3d relV = new Vector3d(ship.Velocity + NBodySimulation.CalculateAcceleration(ship.Rigidbody.position) * half)
			                - (home.SimVelocity + new Vector3d(NBodySimulation.CalculateAcceleration(home.Position, home) * half));
			realChange = TrajectoryPredictor.BurnVector(rel, relV, burn.DeltaV);
			ship.SetVelocity(ship.Velocity + realChange.ToVector3());
			Check(Math.Abs(t - burn.Time) < 0.006, $"the real burn came at {t:F3} s");
		});
		double angle = Math.Acos(Math.Clamp(TrajectoryPredictor.Dot(realChange, predictedChange) / Math.Sqrt(realChange.SqrMagnitude * predictedChange.SqrMagnitude), -1, 1)) * 180 / Math.PI;
		Note($"burn: predicted {Math.Sqrt(predictedChange.SqrMagnitude):F3} m/s, real {Math.Sqrt(realChange.SqrMagnitude):F3} m/s, {angle:F4} degrees apart");
		Note("error: " + Errors(errors));
		Check(angle < 0.001, $"the real burn pointed {angle:F3} degrees off the predicted one");
		Check(errors.Count > 0 && errors.Max(e => e.Item2) < 1, $"after the burn the ship strayed {errors.Max(e => e.Item2):F1} m from the prediction");
	}

	/// 200 km above Humble Abode's orbital plane, moving with it: the sun rules there, and two minutes of coasting
	/// match the prediction
	private IEnumerator DeepSpaceCoast()
	{
		yield return AtSite("deep-space");
		if (_failed)
		{
			yield break;
		}
		Trajectory predicted = TrajectoryPredictor.Predict(Ship, 1800);
		Note(Describe(predicted));
		List<(double, double)> errors = new List<(double, double)>();
		yield return Coast(predicted, 120, 20, errors);
		Note("error: " + Errors(errors));
		Check(errors.Count > 0 && errors.Max(e => e.Item2) < 2, $"the ship strayed {errors.Max(e => e.Item2):F1} m from the prediction");
	}

	/// Seated at the navigation station, Current refreshes a few times a second on a worker thread; the main thread's
	/// share (copying the scene) stays well under a millisecond
	private IEnumerator Refresh()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		TrajectoryPredictorRunner runner = FindFirstObjectByType<TrajectoryPredictorRunner>();
		Check(runner, "no trajectory predictor runner in the scene");
		if (!runner)
		{
			yield break;
		}
		int before = runner.Refreshes;
		float end = Time.realtimeSinceStartup + 3;
		double capture = 0.0;
		while (Time.realtimeSinceStartup < end)
		{
			capture = Math.Max(capture, runner.LastCaptureMs);
			yield return null;
		}

		int made = runner.Refreshes - before;
		Note($"{made} refreshes in 3 s; worker {runner.AverageSolveMs:F1} ms a refresh (last {runner.LastSolveMs:F1} ms, {runner.LastPoints} points, {runner.LastSteps} steps); main thread at most {capture:F2} ms");
		Check(made >= 6, $"only {made} refreshes in 3 s");
		Check(runner.Latest != null && runner.Latest.Points.Count > 1, "no prediction published");
		Check(capture < 1, $"copying the scene took {capture:F2} ms on the main thread");

		// The same prediction on the main thread, a few times, for its cost
		Stopwatch watch = Stopwatch.StartNew();
		for (int i = 0; i < 5; i++)
		{
			TrajectoryPredictor.Predict(Ship, 1800);
		}
		Note($"Predict on the main thread: {watch.Elapsed.TotalMilliseconds / 5:F1} ms for 30 minutes");

		// Away from the station and unread, it stops. The hologram reads Current while it's in view (from anywhere in
		// the cabin), so it is switched off for this
		Ship.LeaveSeat();
		NavHologram[] holograms = FindObjectsByType<NavHologram>(FindObjectsSortMode.None).Where(h => h.enabled).ToArray();
		foreach (NavHologram h in holograms)
		{
			h.enabled = false;
		}
		yield return null;
		float wait = Time.realtimeSinceStartup + TrajectoryPredictorRunner.KeepFreshFor + 1;
		while (Time.realtimeSinceStartup < wait)
		{
			yield return null;
		}
		int idle = runner.Refreshes;
		wait = Time.realtimeSinceStartup + 1.5f;
		while (Time.realtimeSinceStartup < wait)
		{
			yield return null;
		}
		foreach (NavHologram h in holograms)
		{
			h.enabled = true;
		}
		Check(runner.Refreshes - idle <= 1, $"it kept refreshing with nobody at the station ({runner.Refreshes - idle} in 1.5 s)");
	}

	// ================================================================ the autopilot flying the plan
	/// In the standard low orbit, a burn planned 20 s ahead (NavPlan) and flown by the autopilot (NavAutopilot, the
	/// ship's own thrust, turning first): it delivers the planned change of velocity, centred on the burn's moment,
	/// and the flight after it keeps to the planned one (the prediction with the burn made instantly): the position
	/// over two minutes, and the next periapsis and apoapsis
	/// In the low orbit round Humble Abode, twenty minutes of game time passed at 100x on rails (TimeWarp: the n-body
	/// and the ship stepped many times a physics step, the physics engine off) leave the ship where the prediction made
	/// beforehand says, as a coast at normal speed does
	private IEnumerator WarpCoast()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Trajectory predicted = TrajectoryPredictor.Predict(Ship, 1800);
		double start = predicted.StartTime;
		bool railed = false;
		float most = 1f;
		TimeWarp.Force(100);
		for (float real = Time.unscaledTime + 90; GameClock.Now - start < 1200 && Time.unscaledTime < real;)
		{
			yield return new WaitForFixedUpdate();
			railed |= TimeWarp.OnRails;
			most = Mathf.Max(most, TimeWarp.Achieved);
		}

		TimeWarp.Force(0);
		yield return new WaitForFixedUpdate();
		yield return new WaitForFixedUpdate();
		double t = GameClock.Now - start;
		Check(railed, "the warp never went on rails: " + TimeWarp.Blocked);
		Check(t >= 1200, $"only {t:F0} s of game time passed in 90 s");
		if (_failed)
		{
			yield break;
		}
		Check(!TimeWarp.OnRails && !Physics.simulationMode.Equals(SimulationMode.Script), "still on rails after the warp was stopped");
		predicted.SampleAt(t, out Vector3d p, out _, out _);
		double error = Math.Sqrt((ShipFromSun(Ship, Sun) - p).SqrMagnitude);
		Note($"{t:F0} s passed (up to x{most:F0} a step); {error:F2} m from the prediction; skipped {GameClock.Skipped:F0} s on rails");
		Check(error < 20, $"the warped ship is {error:F1} m from the prediction after {t:F0} s");
	}

	/// Two small burns ten minutes apart, warped at 100x: the warp drops to normal speed before each, the autopilot
	/// flies it, and the warp goes back up to 100x by itself in between (and stays off after the last)
	private IEnumerator WarpBetweenBurns()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Ship ship = Ship;
		NavAutopilot autopilot = ship.GetComponent<NavAutopilot>();
		NavPlan.Clear();
		double first = GameClock.Now + 300;
		double second = first + 600;
		NavPlan.Add(first, new Vector3(0, 0, 2));
		NavPlan.Add(second, new Vector3(0, 0, -2));
		NavPlan.Engage(true);
		TimeWarp.Force(100);
		int flown0 = autopilot.BurnsFlown;   // (it counts every burn this play session)
		bool railedBefore = false;
		bool railedBetween = false;
		bool flownAtSpeed = true;
		for (float real = Time.unscaledTime + 120; (NavPlan.Burns.Count > 0 || autopilot.Now != NavAutopilot.Phase.Off && autopilot.Now != NavAutopilot.Phase.Waiting) && Time.unscaledTime < real;)
		{
			yield return new WaitForFixedUpdate();
			if (TimeWarp.OnRails && autopilot.BurnsFlown - flown0 == 0)
			{
				railedBefore = true;
			}
			if (TimeWarp.OnRails && autopilot.BurnsFlown - flown0 == 1)
			{
				railedBetween = true;
			}
			if (TimeWarp.OnRails && autopilot.Now != NavAutopilot.Phase.Waiting)
			{
				flownAtSpeed = false;
			}
		}

		for (int i = 0; i < 20; i++)
		{
			yield return new WaitForFixedUpdate();
		}
		bool after = TimeWarp.OnRails;
		TimeWarp.Force(0);
		Note($"burns flown {autopilot.BurnsFlown - flown0}; on rails before the first {railedBefore}, between {railedBetween}; skipped {GameClock.Skipped:F0} s");
		Check(autopilot.BurnsFlown - flown0 >= 2, $"only {autopilot.BurnsFlown - flown0} of the 2 burns were flown");
		Check(railedBefore && railedBetween, "the warp didn't go back up between the burns");
		Check(flownAtSpeed, "the warp was on while the autopilot turned or fired");
		Check(!after, "the warp stayed on after the last burn");
	}

	private IEnumerator FlyPlannedBurn(Vector3 deltaV, double ahead = 20, int warp = 1)
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Ship ship = Ship;
		NavAutopilot autopilot = ship.GetComponent<NavAutopilot>();
		Check(autopilot, "the ship has no NavAutopilot");
		if (_failed)
		{
			yield break;
		}
		NavPlan.Clear();
		double at = GameClock.Now + ahead;
		NavPlan.Add(at, deltaV);
		Trajectory planned = TrajectoryPredictor.Predict(ship, ahead + 900, Relative());
		NavPlanOutcome plannedOutcome = NavPlanOutcome.Of(planned);
		Note("planned: " + Describe(planned) + "; " + Outcome(plannedOutcome, planned));
		NavPlan.Engage(true);
		if (warp > 1)
		{
			// Warped to the burn: on rails until 40 s before the turn, then the burn flown at normal speed
			TimeWarp.Force(warp);
			bool railed = false;
			for (float real = Time.unscaledTime + 60; GameClock.Now < at - 60 && Time.unscaledTime < real;)
			{
				yield return new WaitForFixedUpdate();
				railed |= TimeWarp.OnRails;
			}

			Check(railed, "the warp never went on rails: " + TimeWarp.Blocked);
			for (float real = Time.unscaledTime + 20; TimeWarp.OnRails && Time.unscaledTime < real;)
			{
				yield return new WaitForFixedUpdate();
			}
			double left = at - GameClock.Now;
			Note($"warp off {left:F0} s before the burn's moment (skipped {GameClock.Skipped:F0} s on rails)");
			Check(!TimeWarp.OnRails && autopilot.Now != NavAutopilot.Phase.Firing, "the warp ran into the burn");
			TimeWarp.Force(0);
			if (_failed)
			{
				yield break;
			}
		}

		yield return Fly(autopilot, 1, at + 30);
		if (_failed)
		{
			yield break;
		}
		NoteBurn(autopilot, at);

		Trajectory fresh = TrajectoryPredictor.Predict(ship, 900);
		NavPlanOutcome outcome = NavPlanOutcome.Of(fresh);
		Note("flown: " + Outcome(outcome, fresh));
		int home = Array.IndexOf(planned.Bodies, Body("Humble Abode"));
		double peError = ApsisError(planned, planned.Periapses, fresh, fresh.PeriapsisIndex, home);
		double apError = ApsisError(planned, planned.Apoapses, fresh, fresh.ApoapsisIndex, home);
		Note($"next periapsis {peError:F2} m from the plan's, apoapsis {apError:F2} m");
		// (kept low: a high apoapsis meets Constant Companion, whose pull then depends on where it happens to be)
		Check(plannedOutcome.What == NavPlanOutcome.Kind.Orbit && outcome.What == plannedOutcome.What && outcome.Body == home, "after the burn the ship isn't in the planned orbit round Humble Abode");
		Check(peError < 5 && apError < 5, $"the flown orbit's apsides are {peError:F1} m and {apError:F1} m from the plan's");

		List<(double, double)> errors = new List<(double, double)>();
		yield return Follow(planned, 120, 20, errors);
		Note("position against the plan after the burn: " + Errors(errors));
		Check(errors.Count > 0 && errors.Max(e => e.Item2) < 5, $"the ship strayed {errors.Max(e => e.Item2):F1} m from the planned flight");
	}

	/// From the standard low orbit round Humble Abode to an orbit round its moon Constant Companion, 25 km out: the
	/// transfer helper finds the burn that passes the moon 900 m up, a circularising burn goes at the periapsis round
	/// it (the planner's "Capture"), and the autopilot flies both. The ship ends in orbit round the moon, close to
	/// the planned orbit
	private IEnumerator FlyCapture()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Ship ship = Ship;
		NavAutopilot autopilot = ship.GetComponent<NavAutopilot>();
		CelestialBody moon = Body("Constant Companion");
		Check(autopilot && moon, "no NavAutopilot or no Constant Companion");
		if (_failed)
		{
			yield break;
		}
		NavPlan.Clear();
		TrajectoryPredictor.Snapshot snapshot = TrajectoryPredictor.Capture(ship, 10, null);
		Stopwatch watch = Stopwatch.StartNew();
		Task<NavPlanSearch.Result> search = Task.Run(() => NavPlanSearch.Transfer(snapshot, moon, moon.radius * 1.6, 25));
		while (!search.IsCompleted)
		{
			yield return null;
		}
		Check(search.Status == TaskStatus.RanToCompletion, "the transfer search threw: " + search.Exception);
		if (_failed)
		{
			yield break;
		}
		NavPlanSearch.Result transfer = search.Result;
		Note($"transfer search: {transfer.Tries} plans in {watch.Elapsed.TotalSeconds:F1} s; burn {transfer.DeltaV.z:F2} m/s prograde at {transfer.Time:F0} s, passing {transfer.Closest - moon.radius:F0} m up {transfer.Why}");
		Check(transfer.Found, "no transfer found: " + transfer.Why);
		if (_failed)
		{
			yield break;
		}
		double transferAt = snapshot.StartTime + transfer.Time;
		NavPlan.Add(transferAt, transfer.DeltaV);

		Trajectory first = TrajectoryPredictor.Predict(ship, transferAt - GameClock.Now + 900, Relative());
		int pe = NavPlanSearch.EncounterPeriapsis(first);
		int moonIndex = Array.IndexOf(first.Bodies, moon);
		Check(pe >= 0 && first.Points[pe].Dominant == moonIndex, "the planned transfer has no periapsis round Constant Companion");
		if (_failed)
		{
			yield break;
		}
		double captureAt = first.StartTime + first.Points[pe].Time;
		NavPlan.Add(captureAt, NavPlanOutcome.CircularisingBurn(first, pe), PlannedBurn.CirculariseAtPeriapsis);
		Trajectory planned = TrajectoryPredictor.Predict(ship, captureAt - GameClock.Now + 600, Relative());
		NavPlanOutcome plannedOutcome = NavPlanOutcome.Of(planned);
		Note($"capture burn {NavPlan.Burns[1].DeltaV.magnitude:F2} m/s at {captureAt - transferAt:F0} s after the transfer; planned: " + Outcome(plannedOutcome, planned));
		Check(plannedOutcome.What == NavPlanOutcome.Kind.Captured && plannedOutcome.Body == moonIndex, "the plan doesn't end captured by Constant Companion");
		if (_failed)
		{
			yield break;
		}

		NavPlan.Engage(true);
		yield return Fly(autopilot, 1, transferAt + 30);
		if (_failed)
		{
			yield break;
		}
		NoteBurn(autopilot, transferAt);
		// The capture is aimed again before it, at the periapsis of the flight as flown
		yield return Fly(autopilot, 1, captureAt + 60);
		if (_failed)
		{
			yield break;
		}
		Note($"capture burn aimed again {autopilot.Reaimed} time(s): moved {autopilot.LastReaimShift:+0.00;-0.00} s, changed by {autopilot.LastReaimChange:F3} m/s");
		NoteBurn(autopilot, captureAt + autopilot.LastReaimShift);

		// The orbit the capture made (two-body, round the moon, just after the burn) against the planned one's: a
		// near circle's apsides wander along it as the planet pulls, so they're compared here, not later on
		double mu = planned.Mu[moonIndex];
		NavPlanOutcome.RelativeState(planned, planned.BurnIndices[1], moonIndex, out Vector3d pr, out Vector3d pv);
		TrajectoryPredictor.Apsides(pr, pv, mu, out double plannedPe, out double plannedAp);
		float half = 0.5f * Time.fixedDeltaTime;
		Vector3d rr = new Vector3d(ship.Rigidbody.position) - moon.SimPosition;
		Vector3d rv = new Vector3d(ship.Velocity + NBodySimulation.CalculateAcceleration(ship.Rigidbody.position) * half)
		              - (moon.SimVelocity + new Vector3d(NBodySimulation.CalculateAcceleration(moon.Position, moon) * half));
		bool closed = TrajectoryPredictor.Apsides(rr, rv, mu, out double realPe, out double realAp);
		Note($"orbit made round the moon: Pe {realPe - moon.radius:F0} m, Ap {realAp - moon.radius:F0} m up; planned Pe {plannedPe - moon.radius:F0} m, Ap {plannedAp - moon.radius:F0} m: {Math.Abs(realPe - plannedPe):F1} m and {Math.Abs(realAp - plannedAp):F1} m apart");
		Check(closed && Math.Abs(realPe - plannedPe) < 50 && Math.Abs(realAp - plannedAp) < 50, $"the orbit made is {Math.Abs(realPe - plannedPe):F0} m and {Math.Abs(realAp - plannedAp):F0} m from the planned one");
		Check(autopilot.Reaimed > 0, "the capture burn wasn't aimed again");

		Trajectory fresh = TrajectoryPredictor.Predict(ship, 600);
		NavPlanOutcome outcome = NavPlanOutcome.Of(fresh);
		Note("flown, the next ten minutes: " + Outcome(outcome, fresh));
		Check(outcome.What == NavPlanOutcome.Kind.Orbit && outcome.Body == moonIndex, "after the capture the ship doesn't stay in orbit round Constant Companion");

		List<(double, double)> errors = new List<(double, double)>();
		yield return Follow(planned, 60, 20, errors);
		Note("position against the plan after the capture: " + Errors(errors));
	}

	/// From the standard low orbit round Humble Abode to Cyclops, the next planet out (twice as far from the sun): the
	/// transfer helper finds a departure burn whose planned flight meets Cyclops (an encounter in the prediction, hours
	/// ahead: the plan asks the predictor to reach past it), and the autopilot flies the departure; a fresh prediction
	/// from the real ship afterwards still meets Cyclops, and how far its pass is from the planned one is stated
	private IEnumerator CyclopsTransfer()
	{
		yield return AtSite("humble-abode-orbit");
		if (_failed)
		{
			yield break;
		}
		Ship ship = Ship;
		NavAutopilot autopilot = ship.GetComponent<NavAutopilot>();
		CelestialBody cyclops = Body("Cyclops");
		Check(autopilot && cyclops, "no NavAutopilot or no Cyclops");
		if (_failed)
		{
			yield break;
		}
		NavPlan.Clear();
		TrajectoryPredictor.Snapshot snapshot = TrajectoryPredictor.Capture(ship, 10, null);
		Stopwatch watch = Stopwatch.StartNew();
		Task<NavPlanSearch.Result> search = Task.Run(() => NavPlanSearch.Transfer(snapshot, cyclops, cyclops.radius * 1.6, 25));
		while (!search.IsCompleted)
		{
			yield return null;
		}
		Check(search.Status == TaskStatus.RanToCompletion, "the transfer search threw: " + search.Exception);
		if (_failed)
		{
			yield break;
		}
		NavPlanSearch.Result transfer = search.Result;
		Note($"transfer search: {transfer.Tries} plans of {transfer.Horizon / 3600:F1} h in {watch.Elapsed.TotalSeconds:F1} s; burn {transfer.DeltaV.z:F2} m/s prograde, {transfer.DeltaV.y:F2} normal at {transfer.Time:F0} s; passes {transfer.Closest - cyclops.radius:F0} m up at {NavHologram.FormatTime(transfer.Arrival)} {transfer.Why}");
		Check(transfer.Found, "no transfer found: " + transfer.Why);
		if (_failed)
		{
			yield break;
		}
		double departAt = snapshot.StartTime + transfer.Time;
		NavPlan.Add(departAt, transfer.DeltaV);
		NavPlan.Reach(snapshot.StartTime + transfer.Arrival + 3600);
		double horizon = NavPlan.Until - GameClock.Now;
		watch.Restart();
		Trajectory planned = TrajectoryPredictor.Predict(ship, horizon, Relative());
		NavPlanOutcome plannedOutcome = NavPlanOutcome.Of(planned);
		int index = Array.IndexOf(planned.Bodies, cyclops);
		Note($"planned ({horizon / 3600:F1} h, {planned.Points.Count} points, {watch.Elapsed.TotalMilliseconds:F0} ms on the main thread): {plannedOutcome.Describe(planned)}; {plannedOutcome.DescribeEncounter(planned)}");
		Check(plannedOutcome.Encounter == index, "the planned flight doesn't meet Cyclops");
		if (_failed)
		{
			yield break;
		}

		NavPlan.Engage(true);
		yield return Fly(autopilot, 1, departAt + 40);
		if (_failed)
		{
			yield break;
		}
		NoteBurn(autopilot, departAt);
		Trajectory fresh = TrajectoryPredictor.Predict(ship, horizon - (GameClock.Now - planned.StartTime));
		NavPlanOutcome outcome = NavPlanOutcome.Of(fresh);
		double miss = outcome.Encounter == index ? Math.Abs(outcome.EncounterHeight - plannedOutcome.EncounterHeight) : double.PositiveInfinity;
		double late = outcome.Encounter == index ? fresh.StartTime + outcome.EncounterTime - (planned.StartTime + plannedOutcome.EncounterTime) : double.NaN;
		Note($"flown: {outcome.DescribeEncounter(fresh)}; the pass {miss / 1000:F2} km from the planned one's height, {late:+0;-0} s from its moment");
		Check(outcome.Encounter == index, "after the departure burn the flight no longer meets Cyclops");
	}

	/// The plan as the predictor takes it, from now
	private static Burn[] Relative()
	{
		List<Burn> burns = new List<Burn>();
		NavPlan.FillRelative(burns, GameClock.Now);
		return burns.ToArray();
	}

	/// Lets the autopilot fly the plan (time sped up) until it has flown this many more burns
	private IEnumerator Fly(NavAutopilot autopilot, int burns, double deadline)
	{
		int target = autopilot.BurnsFlown + burns;
		Time.timeScale = Speed;
		while (autopilot.BurnsFlown < target)
		{
			yield return new WaitForFixedUpdate();
			if (autopilot.BurnsFlown >= target)
			{
				break;
			}
			if (GameClock.Now > deadline)
			{
				Fail($"the burn wasn't flown in time ({autopilot.Now}: {autopilot.Status})");
				break;
			}

			if (!NavPlan.Engaged)
			{
				Fail("the autopilot disengaged: " + autopilot.Status);
				break;
			}
		}

		Time.timeScale = 1;
	}

	private void NoteBurn(NavAutopilot autopilot, double at)
	{
		double centre = (autopilot.LastStarted + autopilot.LastEnded) / 2 - at;
		Note($"burn flown: planned {autopilot.LastPlanned:F3} m/s, delivered {autopilot.LastDelivered:F3} m/s, firing {autopilot.LastStarted - at:+0.00;-0.00} s to {autopilot.LastEnded - at:+0.00;-0.00} s from its moment");
		Check(Math.Abs(autopilot.LastDelivered - autopilot.LastPlanned) < 0.01, $"delivered {autopilot.LastDelivered:F3} m/s of a planned {autopilot.LastPlanned:F3}");
		Check(Math.Abs(centre) < 0.02, $"the firing was centred {centre:F3} s off the burn's moment");
	}

	/// Compares the real ship with a prediction every few seconds from now (time sped up)
	private IEnumerator Follow(Trajectory predicted, double seconds, double every, List<(double time, double error)> errors)
	{
		Ship ship = Ship;
		CelestialBody sun = Sun;
		double start = GameClock.Now;
		double next = start + every;
		Time.timeScale = Speed;
		while (true)
		{
			yield return new WaitForFixedUpdate();
			double now = GameClock.Now;
			if (now >= next - 1e-6)
			{
				if (predicted.SampleAt(now - predicted.StartTime, out Vector3d p, out _, out _))
				{
					errors.Add((now - start, Math.Sqrt((ShipFromSun(ship, sun) - p).SqrMagnitude)));
				}
				next += every;
			}

			if (now - start >= seconds - 1e-6)
			{
				break;
			}
		}

		Time.timeScale = 1;
	}

	/// How far an apsis of a fresh prediction is from the planned one nearest its moment, round the same body (m)
	private static double ApsisError(Trajectory planned, List<int> plannedApsides, Trajectory fresh, int freshIndex, int body)
	{
		if (freshIndex < 0 || fresh.Points[freshIndex].Dominant != body)
		{
			return double.PositiveInfinity;
		}
		double at = fresh.StartTime + fresh.Points[freshIndex].Time;
		int best = -1;
		double gap = double.MaxValue;
		foreach (int i in plannedApsides)
		{
			if (planned.Points[i].Dominant != body)
			{
				continue;
			}
			double d = Math.Abs(planned.StartTime + planned.Points[i].Time - at);
			if (d >= gap)
			{
				continue;
			}
			gap = d;
			best = i;
		}

		return best < 0 ? double.PositiveInfinity : Math.Abs(NavPlanOutcome.Height(fresh, freshIndex, body) - NavPlanOutcome.Height(planned, best, body));
	}

	private static string Outcome(NavPlanOutcome o, Trajectory t) =>
		$"{o.Describe(t)}, Pe {o.Periapsis:F0} m, Ap {o.Apoapsis:F0} m";
}
#endif
