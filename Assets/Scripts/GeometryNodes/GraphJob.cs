using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace GeometryNodes
{
	/// How far an evaluation has got: the graph's own nodes done out of those it runs, the share of the running one
	/// a long node reports (For Each Region's regions, Repeat's runs), and what it's doing now. Written by the
	/// worker, read by the editor's progress bars.
	public sealed class GraphProgress
	{
		public volatile int Done;
		public volatile int Total;
		/// The running node's own progress, 0 to 1
		public volatile float Current;
		/// What it's doing: "Evaluating", "Realising", "Building meshes"
		public volatile string Stage = "Evaluating";
		/// The running node's name
		public volatile string Node = "";

		public float Fraction => Total <= 0 ? 0 : Mathf.Clamp01((Done + Mathf.Clamp01(Current)) / Total);

		public override string ToString() => Stage == "Evaluating" && !string.IsNullOrEmpty(Node)
			? $"Evaluating {Done}/{Total}: {Node}" + (Current > 0 ? $" {Current * 100:0}%" : "")
			: Stage;
	}

	/// A graph evaluated on a worker thread, so a big graph doesn't stop the editor or the game. Start it on the main
	/// thread; nodes that call Unity run on the main thread when they need to (MainThread); Completed is raised on
	/// the main thread with the result, never for a cancelled job. A newer job for the same thing cancels the old one
	/// (Cancel); the evaluation's time budget still applies. Meshes are made from the result on the main thread.
	public sealed class GraphJob
	{
		public readonly GeometryGraph Graph;
		public readonly GraphProgress Progress = new();
		public GraphResult Result { get; private set; }
		/// What stopped the job outside any node (an exception in the evaluator itself), else null
		public Exception Failure { get; private set; }
		public bool IsDone => _done;
		public bool IsCancelled => _cancel.IsCancellationRequested;
		/// Raised on the main thread when the job finishes (not when cancelled)
		public event Action<GraphJob> Completed;

		private readonly CancellationTokenSource _cancel = new();
		private Task _task;
		private volatile bool _done;
		private static readonly List<GraphJob> Running = new();

		private GraphJob(GeometryGraph graph)
		{
			Graph = graph;
		}

		/// Starts evaluating graph on a worker (on the main thread). realise also merges instances there, which is
		/// the slow part of making meshes; cache keeps what a parameter change doesn't reach (may be null); context is
		/// what the evaluation starts in (GraphContext.With: an evaluation-wide value such as a streamed place's ground).
		public static GraphJob Start(GeometryGraph graph, IDictionary<string, object> parameters, Matrix4x4 localToWorld, GraphCache cache = null, bool realise = false,
			Action<GraphJob> completed = null, GraphContext context = null)
		{
			MainThread.Capture();
			GeometryGraph.Prepare(graph, parameters);
			var job = new GraphJob(graph);
			if (completed != null)
			{
				job.Completed += completed;
			}
			var values = parameters != null ? new Dictionary<string, object>(parameters) : new Dictionary<string, object>();
			var evaluator = new GraphEvaluator { LocalToWorld = localToWorld, Cancel = job._cancel.Token, Progress = job.Progress, Cache = cache, Context = context };
			lock (Running)
			{
				Running.Add(job);
			}
			job._task = Task.Run(() => job.Work(evaluator, values, realise));
			return job;
		}

		private void Work(GraphEvaluator evaluator, Dictionary<string, object> values, bool realise)
		{
			try
			{
				var result = evaluator.Run(Graph, values);
				if (realise && !IsCancelled && result.Geometry.Instances != null && result.Geometry.Instances.Count > 0)
				{
					Progress.Stage = "Realising instances";
					try
					{
						result.Geometry = RealizeInstancesNode.Realize(result.Geometry, 0);
					}
					catch (Exception e) when (MainThread.IsMainThreadOnly(e))
					{
						// Instances of Unity meshes are read on the main thread: GeometryOutput realises them there
					}
				}

				Result = result;
			}
			catch (Exception e)
			{
				Failure = e;
			}

			Progress.Stage = "Building meshes";
			lock (Running)
			{
				Running.Remove(this);
			}
			// Queued before IsDone, so Complete's last pump raises it
			if (!IsCancelled)
			{
				MainThread.Post(() => { if (!IsCancelled)
				{
					Completed?.Invoke(this);
				} });
			}
			_done = true;
		}

		/// Stops the job at the next node (or the next budget check inside a long one); Completed isn't raised
		public void Cancel()
		{
			if (!_cancel.IsCancellationRequested)
			{
				_cancel.Cancel();
			}
		}

		/// Waits for the job on the main thread, running what it hands back meanwhile (tests, and code that must have
		/// the result now). Completed is raised before this returns.
		public GraphResult Complete(double timeoutSeconds = 120)
		{
			var watch = System.Diagnostics.Stopwatch.StartNew();
			while (!IsDone && watch.Elapsed.TotalSeconds < timeoutSeconds)
			{
				MainThread.Pump();
				_task.Wait(5);
			}

			MainThread.Pump();
			return Result;
		}

		/// Cancels every job (before a domain reload: a worker waiting on the main thread would hang it), then gives
		/// them a moment to stop
		public static void CancelAll()
		{
			List<GraphJob> jobs;
			lock (Running)
			{
				jobs = new List<GraphJob>(Running);
			}
			foreach (var j in jobs)
			{
				j.Cancel();
			}
			foreach (var j in jobs)
			{
				try
				{
					j._task?.Wait(2000);
				}
				catch (Exception)
				{
					// Cancelled or failed: either way it has stopped
				}
			}
		}
	}
}
