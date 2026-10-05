using System.Collections.Generic;
using UnityEngine;

/// A planned change of the ship's velocity at a moment, for the navigation station's plans (the autopilot flies them).
/// DeltaV is in the frame of the body the ship is orbiting at that moment: x radial (out from the body), y normal
/// (along the orbit's angular momentum), z prograde (along the velocity relative to the body)
public struct Burn
{
	/// Seconds from now
	public double Time;
	/// m/s: radial, normal, prograde
	public Vector3 DeltaV;
}

/// One sample of a predicted flight
public struct TrajectoryPoint
{
	/// Seconds from now
	public double Time;
	/// Relative to the sun (m, m/s), as NBodySimulation holds its bodies (SimPosition)
	public Vector3d Position;
	public Vector3d Velocity;
	/// The body whose gravity rules here (an index into Trajectory.Bodies)
	public int Dominant;
}

/// The ship's predicted flight, and the bodies' own paths over the same moments, for the navigation hologram
public class Trajectory
{
	public readonly List<TrajectoryPoint> Points = new();
	/// In NBodySimulation's order
	public CelestialBody[] Bodies;
	/// Each body's position relative to the sun at each point's moment: Bodies.Length entries per point
	public readonly List<Vector3d> BodyPositions = new();
	/// The first point inside a body's surface (-1: none), and that body
	public int ImpactIndex = -1, ImpactBody = -1;
	/// The lowest and highest points of the orbit round the dominant body (after the last burn, if any; -1: none)
	public int PeriapsisIndex = -1, ApoapsisIndex = -1;

	/// The game clock (GameClock.Now) of the physics step the prediction starts from: a point's moment is
	/// StartTime + its Time
	public double StartTime;
	/// The seconds asked for (the points stop sooner at an impact)
	public double Seconds;
	/// Per body: its gravitational parameter G·M (m³/s²), the radius a flight hits it at (the sea where there is one;
	/// 0 for Fair Weather, which has no solid sphere), its sphere of influence (m from its centre, the region where
	/// it is the dominant body; infinite for the root, the sun) and the body it orbits (-1 for the root)
	public double[] Mu, SurfaceRadius, SphereOfInfluence;
	public int[] Primary;
	/// Every periapsis and apoapsis found round each point's dominant body, in time order (point indices).
	/// PeriapsisIndex and ApoapsisIndex are the first of each in the last stretch under one dominant body
	public readonly List<int> Periapses = new(), Apoapses = new();
	/// The point just after each burn (the point before it is the same moment, before the burn)
	public readonly List<int> BurnIndices = new();
	/// How long the prediction took to work out (ms) and how many integration steps it took
	public double Milliseconds;
	public int Steps;

	public Vector3d BodyAt(int point, int body) => BodyPositions[point * Bodies.Length + body];

	/// The ship's state at any moment of the prediction (seconds from its start), relative to the sun, smoothly
	/// between the points (cubic, from their positions and velocities). False outside the prediction
	public bool SampleAt(double time, out Vector3d position, out Vector3d velocity, out int dominant)
	{
		position = velocity = default;
		dominant = -1;
		if (Points.Count == 0 || time < Points[0].Time || time > Points[Points.Count - 1].Time)
		{
			return false;
		}
		// The last point at or before the time (a burn's two points share a moment: the later one is taken)
		int lo = 0, hi = Points.Count - 1;
		while (lo < hi)
		{
			int mid = (lo + hi + 1) / 2;
			if (Points[mid].Time <= time)
			{
				lo = mid;
			}
			else
			{
				hi = mid - 1;
			}
		}

		TrajectoryPoint a = Points[lo];
		dominant = a.Dominant;
		if (lo == Points.Count - 1 || Points[lo + 1].Time <= a.Time)
		{
			position = a.Position;
			velocity = a.Velocity;
			return true;
		}

		TrajectoryPoint b = Points[lo + 1];
		double h = b.Time - a.Time;
		double s = (time - a.Time) / h;
		double s2 = s * s;
		double s3 = s2 * s;
		position = a.Position * (2 * s3 - 3 * s2 + 1) + a.Velocity * (h * (s3 - 2 * s2 + s)) + b.Position * (3 * s2 - 2 * s3) + b.Velocity * (h * (s3 - s2));
		// The derivative of the same cubic
		velocity = (a.Position - b.Position) * ((6 * s2 - 6 * s) / h) + a.Velocity * (3 * s2 - 4 * s + 1) + b.Velocity * (3 * s2 - 2 * s);
		return true;
	}
}

/// Predicts the ship's flight by stepping the solar system forward (it's deterministic): the shared interface between
/// the predictor (this class's implementation) and the navigation hologram that draws it
public static partial class TrajectoryPredictor
{
	private static Trajectory _current;
	private static long _lastRead;

	/// The latest prediction for the ship the player is in, refreshed a few times a second while the navigation
	/// station is in use (null before the first)
	public static Trajectory Current
	{
		get
		{
			// Reading it keeps it fresh for a while, whoever reads it (TrajectoryPredictorRunner)
			_lastRead = System.Diagnostics.Stopwatch.GetTimestamp();
			return _current;
		}
		private set => _current = value;
	}

	/// The burns planned at the navigation station, which Current takes into account (the autopilot flies them): NavPlan's,
	/// copied in as seconds from now by the runner before each prediction
	public static readonly List<Burn> PlannedBurns = new();

	/// How far ahead Current looks (s), and how often it is refreshed while wanted (real seconds)
	public static double Horizon = 1800;
	public static float RefreshInterval = 0.25f;

	/// Predicts the ship's flight from its present state for seconds ahead, with no thrust but the burns given.
	/// Runs on the calling thread (main thread only: it reads the scene); a 30 minute prediction takes a few ms
	public static Trajectory Predict(Ship ship, double seconds, IReadOnlyList<Burn> burns = null)
	{
		return Solve(Capture(ship, seconds, burns));
	}

	/// Seconds since Current was last read (from any caller)
	internal static double SinceRead => (System.Diagnostics.Stopwatch.GetTimestamp() - _lastRead) / (double)System.Diagnostics.Stopwatch.Frequency;

	/// The latest prediction without counting as a read (for the runner and tests)
	internal static Trajectory Latest => _current;

	internal static void Publish(Trajectory trajectory) => Current = trajectory;
}
