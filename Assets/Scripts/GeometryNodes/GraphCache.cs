using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace GeometryNodes
{
	/// Keeps a graph's node outputs between evaluations, so moving one slider re-runs only what depends on it. A
	/// node's outputs are reused when its own data (type, settings, inputs' values, label, the contents of any graph
	/// it runs) and every value linked into it are the same objects as last time; the group input hands out the same
	/// object for a parameter that hasn't changed, so what it doesn't reach keeps its outputs all the way down.
	/// Nodes that read the world (they call MainThread.Require, or are listed in NeverCached) are never kept, nor is
	/// anything below them. Only the graph's own nodes are kept (not the inside of groups, which would hold every
	/// run of every region): a group node is kept or run as a whole. Outputs must not be changed by what reads them,
	/// as within one evaluation.
	public sealed class GraphCache
	{
		private sealed class Entry
		{
			public string Key;
			public object[] Refs;
			public object[] Inputs;
			/// The context names it read, and the values they had (Unbound: not set)
			public string[] ContextNames;
			public object[] ContextValues;
			public Dictionary<string, object> Outputs;
			public int Generation;
		}

		private sealed class InputEntry
		{
			public object Value;
			public ulong Hash;
			public object Output;
		}

		/// Node types whose outputs depend on the scene or the renderer's place without calling Require while they
		/// run (their fields cast later), so they are never kept
		public static readonly HashSet<string> NeverCached = new() { "Sample/Physics Raycast", "Input/Object Info" };

		private readonly Dictionary<int, Entry> _entries = new();
		private readonly Dictionary<string, InputEntry> _inputs = new();
		private GeometryGraph _graph;
		private UnityEngine.Matrix4x4 _place;
		private int _generation;

		/// The last evaluation's counts: nodes whose outputs were reused, and nodes that ran
		public int Reused, Ran;

		public void Clear()
		{
			lock (_entries)
			{
				_entries.Clear();
				_inputs.Clear();
				_graph = null;
			}
		}

		public int Count
		{
			get
			{
				lock (_entries)
				{
					return _entries.Count;
				}
			}
		}

		/// Starts an evaluation of graph placed at place (another graph, or a move, clears what was kept: a field from
		/// the world may be read later, by a node that is kept); returns its generation
		internal int Begin(GeometryGraph graph, UnityEngine.Matrix4x4 place)
		{
			lock (_entries)
			{
				if (!ReferenceEquals(graph, _graph) || place != _place)
				{
					_entries.Clear();
					_inputs.Clear();
					_graph = graph;
					_place = place;
				}

				Reused = Ran = 0;
				return ++_generation;
			}
		}

		/// Ends an evaluation that ran to the end: drops nodes it didn't use (removed, or no longer reached)
		internal void End(int generation)
		{
			lock (_entries)
			{
				if (generation != _generation)
				{
					return;
				}
				var stale = new List<int>();
				foreach (var kv in _entries)
				{
					if (kv.Value.Generation != generation)
					{
						stale.Add(kv.Key);
					}
				}
				foreach (var id in stale)
				{
					_entries.Remove(id);
				}
			}
		}

		private static readonly object Unbound = new();

		/// Last time's outputs for a node, if its data, inputs and the context values it read are the same; reads are
		/// the context names it read, as set in context now
		internal bool TryGet(int nodeId, string key, object[] refs, object[] inputs, GraphContext context, int generation, out Dictionary<string, object> outputs, out Dictionary<string, GraphContext> reads)
		{
			lock (_entries)
			{
				outputs = null;
				reads = null;
				if (!_entries.TryGetValue(nodeId, out var e) || e.Key != key || !SameRefs(e.Refs, refs) || !SameRefs(e.Inputs, inputs))
				{
					return false;
				}
				if (e.ContextNames != null)
				{
					reads = new Dictionary<string, GraphContext>();
					for (var i = 0; i < e.ContextNames.Length; i++)
					{
						var binding = GraphContext.Find(context, e.ContextNames[i]);
						if (!SameContextValue(e.ContextValues[i], binding == null ? Unbound : binding.Value))
						{
							reads = null;
							return false;
						}

						reads[e.ContextNames[i]] = binding;
					}
				}

				e.Generation = generation;
				outputs = e.Outputs;
				Reused++;
				return true;
			}
		}

		internal void Store(int nodeId, string key, object[] refs, object[] inputs, Dictionary<string, GraphContext> reads, int generation, Dictionary<string, object> outputs)
		{
			var entry = new Entry { Key = key, Refs = refs, Inputs = inputs, Outputs = outputs, Generation = generation };
			if (reads != null && reads.Count > 0)
			{
				entry.ContextNames = new string[reads.Count];
				entry.ContextValues = new object[reads.Count];
				var i = 0;
				foreach (var kv in reads)
				{
					entry.ContextNames[i] = kv.Key;
					entry.ContextValues[i++] = kv.Value == null ? Unbound : kv.Value.Value;
				}
			}

			lock (_entries)
			{
				_entries[nodeId] = entry;
			}
		}

		/// The same context value: the same object, or equal constants (an unlinked Set Context makes its constant afresh)
		private static bool SameContextValue(object a, object b)
		{
			if (ReferenceEquals(a, b))
			{
				return true;
			}
			return a is Field fa && b is Field fb && fa.IsConstant && fb.IsConstant && fa.Kind == fb.Kind && Equals(fa.Constant, fb.Constant);
		}

		internal void CountRan()
		{
			lock (_entries)
			{
				Ran++;
			}
		}

		/// The group input's value for a parameter: last time's object when the parameter's value is the same (a graph
		/// counts as the same while its contents are), so links from it keep their identity
		internal object StableInput(string name, object value, ulong hash, object fresh)
		{
			lock (_entries)
			{
				if (_inputs.TryGetValue(name, out var e) && e.Hash == hash && SameValue(e.Value, value))
				{
					return e.Output;
				}
				_inputs[name] = new InputEntry { Value = value, Hash = hash, Output = fresh };
				return fresh;
			}
		}

		private static bool SameValue(object a, object b)
		{
			if (a is UnityEngine.Object || b is UnityEngine.Object || a is Geometry || b is Geometry || a is Field || b is Field)
			{
				return ReferenceEquals(a, b);
			}
			return Equals(a, b);
		}

		private static bool SameRefs(object[] a, object[] b)
		{
			if (a.Length != b.Length)
			{
				return false;
			}
			for (var i = 0; i < a.Length; i++)
			{
				if (!ReferenceEquals(a[i], b[i]))
				{
					return false;
				}
			}
			return true;
		}

		/// A node's own data as a key: everything that changes what it makes, but not where it sits in the window.
		/// Objects in its values go in refs (compared by identity); a graph's contents are hashed into the key.
		internal static string NodeKey(NodeData data, Func<GeometryGraph, ulong> hashGraph, out object[] refs)
		{
			var b = new StringBuilder(64);
			b.Append(data.type).Append('|').Append(data.label).Append('|');
			foreach (var s in data.settings)
			{
				b.Append(s.name).Append('=').Append(s.value).Append(';');
			}
			b.Append('|');
			List<object> objects = null;
			foreach (var d in data.defaults)
			{
				b.Append(d.port).Append(':').Append((int)d.kind).Append(':').Append(d.x).Append(',').Append(d.y).Append(',').Append(d.z).Append(',').Append(d.w).Append(',').Append(d.s);
				if (!ReferenceEquals(d.obj, null))
				{
					(objects ??= new List<object>()).Add(d.obj);
					if (d.obj is GeometryGraph g)
					{
						b.Append('#').Append(hashGraph(g));
					}
				}

				b.Append(';');
			}

			refs = objects != null ? objects.ToArray() : Array.Empty<object>();
			return b.ToString();
		}

		/// A hash of a graph's contents (nodes, settings, values, links, inputs, outputs, and any graph inside it), for
		/// telling a graph that was edited from the one that was kept. memo holds graphs already hashed this run.
		public static ulong ContentHash(GeometryGraph graph, Dictionary<GeometryGraph, ulong> memo)
		{
			if (ReferenceEquals(graph, null))
			{
				return 0;
			}
			if (memo.TryGetValue(graph, out var known))
			{
				return known;
			}
			memo[graph] = 0; // a graph inside itself
			var h = new Fnv();
			foreach (var n in graph.nodes)
			{
				h.Add(n.id).Add(n.type).Add(n.label);
				foreach (var s in n.settings)
				{
					h.Add(s.name).Add(s.value);
				}
				foreach (var d in n.defaults)
				{
					AddValue(h, d, memo);
				}
			}

			foreach (var l in graph.links)
			{
				h.Add(l.fromNode).Add(l.fromPort).Add(l.toNode).Add(l.toPort);
			}
			foreach (var p in graph.inputs)
			{
				h.Add(p.name).Add((int)p.kind).Add(p.live ? 1 : 0);
				AddValue(h, p.defaultValue, memo);
				h.Add(ContentHash(p.bodyInterface, memo));
			}

			foreach (var p in graph.outputs)
			{
				h.Add(p.name).Add((int)p.kind);
			}
			return memo[graph] = h.Value;
		}

		private static void AddValue(Fnv h, PortValue d, Dictionary<GeometryGraph, ulong> memo)
		{
			if (d == null)
			{
				return;
			}
			h.Add(d.port).Add((int)d.kind).Add(d.x).Add(d.y).Add(d.z).Add(d.w).Add(d.s);
			if (d.obj is GeometryGraph g)
			{
				h.Add(ContentHash(g, memo));
			}
			else if (!ReferenceEquals(d.obj, null))
			{
				h.Add(RuntimeHelpers.GetHashCode(d.obj));
			}
		}

		/// FNV-1a, 64 bits
		private sealed class Fnv
		{
			private ulong _h;
			public ulong Value => _h == 0 ? 14695981039346656037UL : _h;

			public Fnv Add(ulong v)
			{
				if (_h == 0)
				{
					_h = 14695981039346656037UL;
				}
				for (var i = 0; i < 8; i++)
				{
					_h ^= (v >> (i * 8)) & 0xff;
					_h *= 1099511628211UL;
				}

				return this;
			}

			public Fnv Add(int v) => Add((uint)v);
			public Fnv Add(float v) => Add((uint)BitConverter.SingleToInt32Bits(v));

			public Fnv Add(string s)
			{
				if (s == null)
				{
					return Add(0xFFFFFFFFUL);
				}
				foreach (var c in s)
				{
					Add((ulong)c);
				}
				return Add(s.Length);
			}
		}
	}
}
