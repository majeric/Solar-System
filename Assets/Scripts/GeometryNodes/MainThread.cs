using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using UnityEngine;

namespace GeometryNodes
{
	/// Thrown off the main thread by code about to call Unity (MainThread.Require): the evaluator catches it and runs
	/// the node again on the main thread
	public sealed class MainThreadRequiredException : Exception
	{
		public MainThreadRequiredException() : base("Needs the main thread (it calls Unity)")
		{
		}
	}

	/// Unity's objects, scenes and physics may only be used on the main thread, so graphs evaluated on a worker
	/// (GraphJob) hand that work back: code about to call Unity calls Require(), and the evaluator runs a node that
	/// needed it again on the main thread, which picks it up through Pump (every editor update and player frame, and
	/// while it waits for a job). Evaluated on the main thread, as baking and game code do, nothing changes.
	public static class MainThread
	{
		private sealed class Item
		{
			public Action Action;
			public Exception Error;
			public ManualResetEventSlim Done;
			public bool Started, Abandoned;
		}

		private static int _id = -1;
		private static SynchronizationContext _context;
		private static readonly Queue<Item> Queue = new();
		private static bool _hooked;

		/// Node types that call Unity and so always run on the main thread, found when one fails off it (or known)
		private static readonly HashSet<string> MainOnly = new() { "Input/Object Info" };

		/// Whether this is Unity's main thread (true until a job has captured it: nothing runs elsewhere before that)
		public static bool IsMain => _id < 0 || Thread.CurrentThread.ManagedThreadId == _id;

		/// Remembers the main thread and how to wake it; called on it before a job starts
		public static void Capture()
		{
			if (_id >= 0 && !IsMain)
			{
				return;
			}

			_id = Thread.CurrentThread.ManagedThreadId;
			_context = SynchronizationContext.Current;
			if (_hooked)
			{
				return;
			}

			_hooked = true;
#if UNITY_EDITOR
			UnityEditor.EditorApplication.update += Pump;
			// A worker left waiting on the main thread across a domain reload would hang the reload
			UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += GraphJob.CancelAll;
#endif
		}

		/// Call before using Unity from code a graph runs: marks the running node as reading the world (so it isn't
		/// cached) and, off the main thread, throws so the evaluator runs the node again on the main thread
		public static void Require()
		{
			NodeContext.Current?.TouchWorld();
			if (!IsMain)
			{
				throw new MainThreadRequiredException();
			}
		}

		/// Whether nodes of this type always run on the main thread
		public static bool NeedsMain(string type)
		{
			lock (MainOnly)
			{
				return MainOnly.Contains(type);
			}
		}

		/// Notes that nodes of this type call Unity, so later evaluations run them on the main thread at once
		public static void Learn(string type)
		{
			lock (MainOnly)
			{
				MainOnly.Add(type);
			}
		}

		/// Unity's refusal to look at a destroyed or reloaded object off the main thread (after an Undo, say): run there this
		/// once, but don't mark the node's type as needing the main thread for good, as a real refusal does
		public static bool IsStaleObject(Exception e)
		{
			for (; e != null; e = e.InnerException)
			{
				if (e is InvalidOperationException && e.Message.Contains("main thread"))
				{
					return true;
				}
			}

			return false;
		}

		/// Whether an exception means "this must run on the main thread": Require's, or Unity's own check
		public static bool IsMainThreadOnly(Exception e)
		{
			for (; e != null; e = e.InnerException)
			{
				if (e is MainThreadRequiredException)
				{
					return true;
				}

				if (e is UnityException && e.Message.Contains("main thread"))
				{
					return true;
				}

				// Comparing a destroyed or reloaded Unity object with null off the main thread (after an Undo, a node's
				// mesh or prefab is one for a moment) throws this instead: "EnsureRunningOnMainThread can only be called
				// from the main thread". Missed here, it showed on the node as an error (Majeric, 2026-10-04)
				if (e is InvalidOperationException && e.Message.Contains("main thread"))
				{
					return true;
				}
			}

			return false;
		}

		/// Runs action on the main thread and waits for it (at once, on the main thread itself). A cancelled wait gives
		/// up only if the main thread hasn't started the action yet.
		public static void Run(Action action, CancellationToken cancel = default)
		{
			if (IsMain)
			{
				action();
				return;
			}

			var item = new Item { Action = action, Done = new ManualResetEventSlim() };
			lock (Queue)
			{
				Queue.Enqueue(item);
			}

			Wake();
			while (!item.Done.Wait(20))
			{
				if (!cancel.IsCancellationRequested)
				{
					continue;
				}

				lock (Queue)
				{
					if (item.Started)
					{
						continue;
					}

					item.Abandoned = true;
				}

				throw new OperationCanceledException(cancel);
			}

			if (item.Error != null)
			{
				ExceptionDispatchInfo.Capture(item.Error).Throw();
			}
		}

		/// Queues action for the main thread without waiting
		public static void Post(Action action)
		{
			if (action == null)
			{
				return;
			}

			lock (Queue)
			{
				Queue.Enqueue(new Item { Action = action });
			}

			Wake();
		}

		private static void Wake()
		{
			try
			{
				_context?.Post(_ => Pump(), null);
			}
			catch (Exception)
			{
				// No context (or it's gone): the editor's update still pumps
			}
		}

		/// Runs what workers have queued for the main thread; anywhere else it does nothing
		public static void Pump()
		{
			if (_id < 0 || !IsMain)
			{
				return;
			}

			while (true)
			{
				Item item;
				lock (Queue)
				{
					if (Queue.Count == 0)
					{
						return;
					}

					item = Queue.Dequeue();
					if (item.Abandoned)
					{
						continue;
					}

					item.Started = true;
				}

				try
				{
					item.Action();
				}
				catch (Exception e)
				{
					item.Error = e;
					if (item.Done == null)
					{
						Debug.LogException(e);
					}
				}

				item.Done?.Set();
			}
		}
	}
}
