using System.Diagnostics;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// Keeps TrajectoryPredictor.Current fresh: a few times a second while someone sits at the navigation station or
/// something has read Current in the last couple of seconds, and not at all otherwise. The scene is copied on the
/// main thread (a fraction of a millisecond); the maths runs on a worker thread, so the game never waits for it
public class TrajectoryPredictorRunner : MonoBehaviour
{
	/// Current stays fresh this long after its last read
	public const float KeepFreshFor = 2;

	/// Diagnostics, readable from an eval: refreshes made, and the last and average cost (ms) of the main thread's
	/// copy and of the worker's maths
	public int Refreshes;
	public double LastCaptureMs, LastSolveMs, AverageSolveMs;
	public int LastPoints, LastSteps;

	private Ship _ship;
	private NBodySimulation _simulation;
	private float _lookAgain;
	private float _next;
	private Task<Trajectory> _job;
	private bool _warned;
	private int _planVersion = -1;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Create()
	{
		if (FindFirstObjectByType<TrajectoryPredictorRunner>())
		{
			return;
		}
		TrajectoryPredictorRunner runner = new GameObject("Trajectory Predictor").AddComponent<TrajectoryPredictorRunner>();
		DontDestroyOnLoad(runner.gameObject);
	}

	/// The latest prediction, without counting as a read
	public Trajectory Latest => TrajectoryPredictor.Latest;

	private void Update()
	{
		if (_job != null)
		{
			if (!_job.IsCompleted)
			{
				return;
			}
			if (_job.Status == TaskStatus.RanToCompletion)
			{
				Trajectory t = _job.Result;
				TrajectoryPredictor.Publish(t);
				Refreshes++;
				LastSolveMs = t.Milliseconds;
				AverageSolveMs = Refreshes == 1 ? t.Milliseconds : AverageSolveMs * 0.9 + t.Milliseconds * 0.1;
				LastPoints = t.Points.Count;
				LastSteps = t.Steps;
			}
			else if (!_warned)
			{
				_warned = true;
				Debug.LogWarning("Trajectory prediction failed: " + _job.Exception);
			}

			_job = null;
		}

		// Paused, nothing moves. A change to the plan (a burn being dragged) is predicted at once, so its path follows
		if (Time.timeScale == 0 || (Time.unscaledTime < _next && NavPlan.Version == _planVersion))
		{
			return;
		}
		// The path of the craft being flown (the shuttle, flying it), else the crew's ship's
		_ship = Ship.Flown;
		if (!_simulation && Time.unscaledTime >= _lookAgain)
		{
			_simulation = FindFirstObjectByType<NBodySimulation>();
			_lookAgain = Time.unscaledTime + 1;
		}

		if (!_ship || !_simulation || NBodySimulation.Bodies == null)
		{
			return;
		}
		bool seated = _ship.SeatedAt && _ship.SeatedAt.kind == ShipStation.Kind.Navigation;
		if (!seated && TrajectoryPredictor.SinceRead > KeepFreshFor)
		{
			return;
		}

		_planVersion = NavPlan.Version;
		NavPlan.FillRelative(TrajectoryPredictor.PlannedBurns, GameClock.Now);
		// The plan is the crew's ship's (its navigation station's): another craft's path has no burns in it
		if (_ship != Ship.Main)
		{
			TrajectoryPredictor.PlannedBurns.Clear();
		}

		// A long plan (to another planet: hours) costs more to predict, so it's predicted less often: the worker busy
		// at most a third of the time
		_next = Time.unscaledTime + Mathf.Max(TrajectoryPredictor.RefreshInterval, (float)AverageSolveMs * 0.003f);
		Stopwatch watch = Stopwatch.StartNew();
		double horizon = System.Math.Max(TrajectoryPredictor.Horizon, NavPlan.Until - GameClock.Now);
		TrajectoryPredictor.Snapshot snapshot = TrajectoryPredictor.Capture(_ship, horizon, TrajectoryPredictor.PlannedBurns);
		LastCaptureMs = watch.Elapsed.TotalMilliseconds;
		_job = Task.Run(() => TrajectoryPredictor.Solve(snapshot));
	}
}
