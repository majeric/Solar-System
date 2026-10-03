using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Which part of the ring a run covers: a set of chunks (the ring's 96 slices), and optionally one item (a town,
	/// a parcel, a building) inside them. Nodes read and write only inside their scope, plus a margin where they need
	/// neighbours.
	public class GenScope
	{
		public readonly bool[] Chunks = new bool[RingSpace.Chunks];
		public string Item;

		public static GenScope All
		{
			get
			{
				var scope = new GenScope();
				for (var i = 0; i < RingSpace.Chunks; i++) scope.Chunks[i] = true;
				return scope;
			}
		}

		/// Chunks covering an arc of the ring, in degrees (wrapping)
		public static GenScope Degrees(float from, float to)
		{
			var scope = new GenScope();
			var s0 = RingSpace.SFromDegrees(from);
			var span = Mathf.Repeat(to - from, 360) * Mathf.Deg2Rad * RingSpace.Radius;
			if (Mathf.Approximately(span, 0)) span = RingSpace.Circumference;
			for (var d = 0f; d <= span; d += RingSpace.ChunkLength * 0.5f)
			{
				scope.Chunks[RingSpace.ChunkOf(s0 + d)] = true;
			}

			scope.Chunks[RingSpace.ChunkOf(s0 + span)] = true;
			return scope;
		}

		public static GenScope Around(float s, float radius)
		{
			var scope = new GenScope();
			for (var d = -radius; d <= radius; d += RingSpace.ChunkLength * 0.5f)
			{
				scope.Chunks[RingSpace.ChunkOf(s + d)] = true;
			}

			scope.Chunks[RingSpace.ChunkOf(s + radius)] = true;
			return scope;
		}

		/// The same scope grown by some chunks each way (for nodes that look at their neighbours)
		public GenScope Grown(int chunks)
		{
			var scope = new GenScope { Item = Item };
			for (var i = 0; i < RingSpace.Chunks; i++)
			{
				if (!Chunks[i]) continue;
				for (var k = -chunks; k <= chunks; k++)
				{
					var j = i + k;
					if (!StripSpace.Current.IsClosed && (j < 0 || j >= RingSpace.Chunks)) continue;
					scope.Chunks[(j + RingSpace.Chunks) % RingSpace.Chunks] = true;
				}
			}

			return scope;
		}

		public bool Has(int chunk) => Chunks[chunk];
		public bool Everything => Chunks.All(c => c);
		public IEnumerable<int> Each() => Enumerable.Range(0, RingSpace.Chunks).Where(i => Chunks[i]);
		public int Count => Chunks.Count(c => c);

		public override string ToString()
		{
			if (Everything) return "the whole ring" + (Item != null ? $", {Item}" : "");
			return $"{Count} chunks" + (Item != null ? $", {Item}" : "");
		}
	}

	/// One generator in the hierarchy: a pure function of its settings, its seed and its inputs, run over a scope.
	/// Nodes are found by reflection; declare what a node reads in Inputs and the graph works out what depends on it.
	public abstract class GenNode
	{
		public abstract string Id { get; }
		public abstract int Level { get; }
		public abstract string Description { get; }
		public virtual string[] Inputs => Array.Empty<string>();

		/// Anything that changes this node's output (settings, the plan): when it changes, the node's output is stale
		public abstract string Fingerprint(GenContext context);

		public abstract void Run(GenContext context, GenScope scope);
	}

	/// What a node runs with: the plan, the settings, and the store its outputs go in
	public class GenContext
	{
		public FairWeatherPlan Plan;
		public GenerationSettings Settings;
		public GenStore Store;
		public readonly List<string> Log = new();

		public static GenContext Load()
		{
			var context = new GenContext
			{
				Plan = GenStore.LoadOrCreate<FairWeatherPlan>(GenStore.PlanPath, p => p.FillDefault()),
				Settings = GenStore.LoadOrCreate<GenerationSettings>(GenStore.SettingsPath, null),
				Store = new GenStore(),
			};
			return context;
		}

		/// A seed for one item of one node: stable, so regenerating one building gives what a whole-ring run would
		public int Seed(string nodeId, string item = "") => unchecked(Plan.seed * 486187739 + Hash(nodeId) * 16777619 + Hash(item));

		public static int Hash(string text)
		{
			unchecked
			{
				var h = (int)2166136261;
				foreach (var c in text ?? "") h = (h ^ c) * 16777619;
				return h;
			}
		}
	}

	/// Where the generated data lives (Assets/Generated/FairWeather), plus the record of when each node last ran on
	/// each chunk and with what fingerprint, so staleness can be shown before anything is run
	public class GenStore
	{
		public const string Root = "Assets/Generated/FairWeather";
		public const string ConfigRoot = "Assets/FairWeather";
		public const string PlanPath = ConfigRoot + "/Fair Weather Plan.asset";
		public const string SettingsPath = ConfigRoot + "/Generation Settings.asset";
		private const string StatePath = Root + "/state.json";

		[Serializable]
		private class NodeState
		{
			public string id;
			public string fingerprint;
			public long[] stamps = new long[RingSpace.Chunks];
		}

		[Serializable]
		private class State
		{
			public long clock;
			public List<NodeState> nodes = new();
		}

		private State _state;
		private readonly Dictionary<string, RingGrid> _grids = new();

		public GenStore()
		{
			EnsureFolder(Root);
			_state = File.Exists(StatePath) ? JsonUtility.FromJson<State>(File.ReadAllText(StatePath)) : new State();
		}

		public static void EnsureFolder(string path)
		{
			if (AssetDatabase.IsValidFolder(path)) return;
			var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
		}

		public static T LoadOrCreate<T>(string path, Action<T> fill) where T : ScriptableObject
		{
			var asset = AssetDatabase.LoadAssetAtPath<T>(path);
			if (asset) return asset;
			EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
			asset = ScriptableObject.CreateInstance<T>();
			fill?.Invoke(asset);
			AssetDatabase.CreateAsset(asset, path);
			AssetDatabase.SaveAssets();
			return asset;
		}

		// ---- data grids (ring-space fields: height, slope, water depth, region)

		public RingGrid Grid(string name)
		{
			if (_grids.TryGetValue(name, out var grid)) return grid;
			grid = RingGrid.Load($"{Root}/{name}.bytes") ?? new RingGrid();
			return _grids[name] = grid;
		}

		public void SaveGrid(string name)
		{
			var path = $"{Root}/{name}.bytes";
			Grid(name).Save(path);
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
		}

		// ---- staleness

		private NodeState NodeRecord(string id)
		{
			var record = _state.nodes.Find(n => n.id == id);
			if (record == null)
			{
				record = new NodeState { id = id };
				_state.nodes.Add(record);
			}

			return record;
		}

		public void MarkRun(GenNode node, GenContext context, GenScope scope)
		{
			var record = NodeRecord(node.Id);
			_state.clock++;
			foreach (var chunk in scope.Each()) record.stamps[chunk] = _state.clock;
			if (scope.Everything) record.fingerprint = node.Fingerprint(context);
			File.WriteAllText(StatePath, JsonUtility.ToJson(_state, true));
		}

		/// Chunks where this node's output is out of date: never run, its settings changed since, or an input ran after
		public bool[] Stale(GenNode node, GenContext context)
		{
			var stale = new bool[RingSpace.Chunks];
			var record = NodeRecord(node.Id);
			var fingerprintChanged = record.fingerprint != node.Fingerprint(context);
			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				stale[c] = fingerprintChanged || record.stamps[c] == 0;
				foreach (var input in node.Inputs)
				{
					if (GenGraph.Get(input) != null && NodeRecord(input).stamps[c] > record.stamps[c]) stale[c] = true;
				}
			}

			return stale;
		}
	}

	/// The node graph: every GenNode in the project, in dependency order
	public static class GenGraph
	{
		private static List<GenNode> _nodes;

		public static IReadOnlyList<GenNode> Nodes
		{
			get
			{
				if (_nodes != null) return _nodes;
				var found = TypeCache.GetTypesDerivedFrom<GenNode>()
					.Where(t => !t.IsAbstract)
					.Select(t => (GenNode)Activator.CreateInstance(t))
					.ToList();
				_nodes = Sort(found);
				return _nodes;
			}
		}

		public static GenNode Get(string id) => Nodes.FirstOrDefault(n => n.Id == id);

		private static List<GenNode> Sort(List<GenNode> nodes)
		{
			var sorted = new List<GenNode>();
			var visiting = new HashSet<string>();
			void Visit(GenNode node)
			{
				if (sorted.Contains(node)) return;
				if (!visiting.Add(node.Id)) throw new InvalidOperationException($"Generation graph has a cycle at {node.Id}");
				foreach (var input in node.Inputs)
				{
					var dependency = nodes.FirstOrDefault(n => n.Id == input);
					if (dependency != null) Visit(dependency);
				}

				sorted.Add(node);
			}

			foreach (var node in nodes.OrderBy(n => n.Level).ThenBy(n => n.Id)) Visit(node);
			return sorted;
		}

		/// The node and everything that depends on it, directly or not, in the order to run them
		public static List<GenNode> Downstream(GenNode start)
		{
			var result = new List<GenNode> { start };
			foreach (var node in Nodes)
			{
				if (node != start && node.Inputs.Any(i => result.Any(r => r.Id == i)))
				{
					result.Add(node);
				}
			}

			return result;
		}

		/// Run one node, or it and everything downstream of it, over a scope
		public static void Run(GenNode start, GenScope scope, bool downstream, GenContext context = null)
		{
			context ??= GenContext.Load();
			var chain = downstream ? Downstream(start) : new List<GenNode> { start };
			var started = DateTime.Now;
			try
			{
				for (var k = 0; k < chain.Count; k++)
				{
					var node = chain[k];
					EditorUtility.DisplayProgressBar("Fair Weather", $"{node.Id} over {scope}", (float)k / chain.Count);
					var t0 = DateTime.Now;
					node.Run(context, scope);
					context.Store.MarkRun(node, context, scope);
					context.Log.Add($"{node.Id}: {(DateTime.Now - t0).TotalSeconds:F1} s");
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
				AssetDatabase.SaveAssets();
			}

			Debug.Log($"Fair Weather generation over {scope}: {string.Join(", ", context.Log)} (total {(DateTime.Now - started).TotalSeconds:F1} s)");
		}
	}
}
