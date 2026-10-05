using System.Linq;
using UnityEngine;

/// Checks of the navigation hologram, called from the editor (eval) in play: seat the astronaut at the navigation
/// station, show a stand-in prediction (until the predictor's own arrives), centre and zoom, click a body, and
/// report what the display shows. The stand-in is a two-body orbit round one body from the ship's present state,
/// for the checks only; the game draws TrajectoryPredictor.Current.
/// Evals see a copy of the game's statics, so everything here goes through the hologram object itself.
public static class NavHologramChecks
{
	public static NavHologram Hologram => Object.FindFirstObjectByType<NavHologram>();

	/// Into the navigation seat, in two calls a frame or more apart: the first takes the pilot's seat (a seat can't
	/// change twice in a frame), the second moves to the navigation station
	public static string Seat()
	{
		var ship = Object.FindFirstObjectByType<Ship>();
		if (!ship)
		{
			return "no ship";
		}
		if (ship.SeatedAt && ship.SeatedAt.kind == ShipStation.Kind.Navigation)
		{
			return "seated at navigation";
		}
		if (!ship.IsPiloted && !ship.SeatedAt)
		{
			ship.PilotShip();
			return ship.IsPiloted ? "piloting: call again next frame" : "couldn't take the pilot's seat";
		}

		ship.MoveToSeat(2);
		return ship.SeatedAt ? "seated at " + ship.SeatedAt.kind : "not seated yet";
	}

	/// Shows a stand-in prediction: the ship's coast round the named body (two bodies only, the others moving
	/// straight on) for the given number of orbits, its speed scaled by speedFactor (below 1 it falls and hits)
	public static string FakeOrbit(string around = "Humble Abode", float speedFactor = 1, float orbits = 1.2f, int samples = 600)
	{
		var hologram = Hologram;
		var ship = Object.FindFirstObjectByType<Ship>();
		var bodies = NBodySimulation.Bodies;
		var index = System.Array.FindIndex(bodies, b => b && b.bodyName == around);
		if (!hologram || !ship || index < 0)
		{
			return "no hologram, ship or " + around;
		}
		var body = bodies[index];
		var mu = Universe.gravitationalConstant * (double)body.Mass;
		var r = new Vector3d(ship.Rigidbody.position) - body.SimPosition;
		var v = (new Vector3d(ship.Rigidbody.linearVelocity) - body.SimVelocity) * speedFactor;
		// The orbit's period from its energy (a circle's, if it's unbound)
		var distance = System.Math.Sqrt(r.SqrMagnitude);
		var energy = v.SqrMagnitude / 2 - mu / distance;
		var a = energy < 0 ? -mu / (2 * energy) : distance;
		var period = 2 * System.Math.PI * System.Math.Sqrt(a * a * a / mu);
		var seconds = period * orbits;
		var dt = seconds / samples;

		var t = new Trajectory { Bodies = bodies };
		const int substeps = 20;
		var time = 0.0;
		for (var i = 0; i <= samples; i++)
		{
			t.Points.Add(new TrajectoryPoint { Time = time, Position = body.SimPosition + body.SimVelocity * time + r, Velocity = body.SimVelocity + v, Dominant = index });
			foreach (var b in bodies)
			{
				t.BodyPositions.Add(b.SimPosition + b.SimVelocity * time);
			}
			if (System.Math.Sqrt(r.SqrMagnitude) < body.radius)
			{
				t.ImpactIndex = i;
				t.ImpactBody = index;
				break;
			}

			// Leapfrog in small steps between samples
			var h = dt / substeps;
			for (var k = 0; k < substeps; k++)
			{
				v += Gravity(r, mu) * (h / 2);
				r += v * h;
				v += Gravity(r, mu) * (h / 2);
			}

			time += dt;
		}

		// Lowest and highest round the body (after the start)
		var lo = double.MaxValue;
		var hi = double.MinValue;
		for (var i = 1; i < t.Points.Count; i++)
		{
			var d = System.Math.Sqrt((t.Points[i].Position - t.BodyAt(i, index)).SqrMagnitude);
			if (d < lo) { lo = d; t.PeriapsisIndex = i; }
			if (d > hi) { hi = d; t.ApoapsisIndex = i; }
		}

		if (t.ImpactIndex >= 0)
		{
			t.PeriapsisIndex = -1;
		}
		hologram.Source = () => t;
		return $"{t.Points.Count} points over {seconds:F0} s round {around}, impact {t.ImpactIndex}, Pe {t.PeriapsisIndex} Ap {t.ApoapsisIndex}";
	}

	private static Vector3d Gravity(Vector3d r, double mu)
	{
		var d2 = r.SqrMagnitude;
		return r * (-mu / (d2 * System.Math.Sqrt(d2)));
	}

	/// Back to the predictor's own prediction
	public static void RealPrediction()
	{
		var hologram = Hologram;
		if (hologram)
		{
			hologram.Source = () => TrajectoryPredictor.Current;
		}
	}

	/// Centres the display on a body by name (empty: back on the ship's) and optionally sets the range (m) and the
	/// view's turn
	public static string Centre(string body = "", double range = 0, float yaw = float.NaN, float tilt = float.NaN)
	{
		var hologram = Hologram;
		if (!hologram)
		{
			return "no hologram";
		}
		hologram.SetFocus(string.IsNullOrEmpty(body) ? null : NBodySimulation.Bodies.FirstOrDefault(b => b && b.bodyName == body));
		if (range > 0)
		{
			hologram.SetRange(range);
		}
		if (!float.IsNaN(yaw) || !float.IsNaN(tilt))
		{
			TurnTo(hologram, yaw, tilt);
		}
		return Report();
	}

	private static void TurnTo(NavHologram hologram, float yaw, float tilt)
	{
		// Turn takes steps: undo the present turn first (the display's own yaw and tilt aren't exposed as setters)
		hologram.Turn(float.IsNaN(yaw) ? 0 : yaw - YawOf(hologram), float.IsNaN(tilt) ? 0 : tilt - TiltOf(hologram));
	}

	private static float YawOf(NavHologram h) => (float)typeof(NavHologram).GetField("_yaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(h);

	private static float TiltOf(NavHologram h) => (float)typeof(NavHologram).GetField("_tilt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(h);

	/// Clicks a body as the player would: the pointer onto its sphere, then a click. Returns what's selected
	public static string ClickBody(string name)
	{
		var hologram = Hologram;
		var cam = Camera.main;
		if (!hologram || !cam)
		{
			return "no hologram or camera";
		}
		var sphere = hologram.Display.Find("Bodies/" + name);
		if (!sphere)
		{
			return "no sphere for " + name;
		}
		if (!sphere.GetComponent<MeshRenderer>().enabled)
		{
			return name + " isn't drawn (uncharted, or off the display)";
		}
		if (!hologram.DisplayToCanvas(cam, hologram.Display.InverseTransformPoint(sphere.position), out var at))
		{
			return name + " is behind the camera";
		}
		hologram.PointAt(at);
		hologram.Click();
		return hologram.SelectedBody ? hologram.SelectedBody.bodyName : "nothing selected";
	}

	public static string Report()
	{
		var h = Hologram;
		if (!h)
		{
			return "no hologram";
		}
		var bodies = h.Display ? h.Display.Find("Bodies") : null;
		var drawn = bodies ? bodies.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled) : 0;
		var path = h.Display ? h.Display.Find("Flight Path")?.GetComponent<MeshFilter>()?.sharedMesh : null;
		var plane = h.Display ? h.Display.Find("Solar Plane")?.GetComponent<MeshFilter>()?.sharedMesh : null;
		return $"in use {h.InUse}, centred on {(h.FocusBody ? h.FocusBody.bodyName : "none")} (following the ship {h.FollowsShip}), edge {h.Range / 1000:F0} km, " +
		       $"{drawn} bodies drawn, selected {(h.SelectedBody ? h.SelectedBody.bodyName : "none")}, path {(h.Shown != null ? h.Shown.Points.Count : 0)} points, " +
		       $"vertices path {(path ? path.vertexCount : 0)} plane {(plane ? plane.vertexCount : 0)}, rebuild {h.LastBuildMs:F2} ms";
	}

	/// The game view as the player sees it (bloom, HUD and labels included); written a frame or two later
	public static string Shoot(string path)
	{
		ScreenCapture.CaptureScreenshot(path);
		return "capturing " + path;
	}
}
