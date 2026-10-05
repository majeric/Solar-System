using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace GeometryNodes
{
	/// Keeps own-object groups' results between builds, on disk (Majeric, 2026-10-02: "only update that which needs
	/// updating"). A Node Group set to Own Object (a place or a biome in the landscape) is read back instead of
	/// evaluated when nothing it depends on has changed:
	/// - its graph's content and every graph inside it (by content, so a changed building graph counts);
	/// - the values given to its inputs;
	/// - the context values it read (Set Context), each by the property its Set Context says readers depend on
	///   (Dependency: the full geometry, its footprint in plan, or its bounds), so a keep-clear zone whose shape in
	///   plan is the same doesn't re-run the forests;
	/// - the world it may cast onto (WorldKey: the builder's terrain), where it sits, and the code (the assembly).
	/// Off unless the editor has given it Folder and the hooks and the build has set WorldKey; a group with errors,
	/// moving pieces, Live inputs or anything it can't write is simply evaluated.
	public static class GroupResultCache
	{
		/// Where results are kept (one folder per group's place); null: off
		public static string Folder;

		/// The world the graphs read (raycasts onto terrain): set by a build for its evaluation; null: off
		public static string WorldKey;

		/// A graph's content, the graphs inside it included (the editor's; null: off)
		public static Func<GeometryGraph, string> GraphPrint;

		/// A Unity object as a lasting token (an asset id) and back; null when it has none
		public static Func<UnityEngine.Object, string> ObjectToken;
		public static Func<string, UnityEngine.Object> TokenObject;

		public static int Hits, Misses, Stores;

		public static void ResetCounts() => Hits = Misses = Stores = 0;

		public static bool On => Folder != null && WorldKey != null && GraphPrint != null && ObjectToken != null && TokenObject != null;

		/// The dependency properties a Set Context can declare for its readers
		public const string Full = "Full", Footprint = "Footprint", Bounds = "Bounds";

		private static string Code => NodeRegistry.Code;

		/// The part of a group's key known before running it (null: not cacheable): its graph, inputs, place, the
		/// world and the code
		public static string BaseKey(GeometryGraph graph, IDictionary<string, object> parameters, string place, Matrix4x4 localToWorld)
		{
			if (!On || graph == null)
			{
				return null;
			}

			var key = new StringBuilder();
			key.Append(Code).Append('|').Append(WorldKey).Append('|').Append(place).Append('|');
			for (var i = 0; i < 16; i++)
			{
				key.Append(localToWorld[i].ToString("R")).Append(',');
			}

			var print = OnMain(() => GraphPrint(graph));
			if (print == null)
			{
				return null;
			}

			key.Append('|').Append(print);
			var names = new List<string>(parameters.Keys);
			names.Sort(StringComparer.Ordinal);
			foreach (var name in names)
			{
				var value = Print(parameters[name], Full);
				if (value == null)
				{
					return null;
				}

				key.Append('|').Append(name).Append('=').Append(value);
			}

			return Hash(key.ToString());
		}

		/// A kept result: the group's geometry and outputs, and the context it read (name to binding now)
		public sealed class Kept
		{
			public Geometry Geometry;
			public readonly Dictionary<string, object> Outputs = new();
			public Dictionary<string, GraphContext> Reads;
		}

		/// The result kept for this key, if the context it read then reads the same now
		public static Kept Load(string baseKey, string place, GraphContext scope)
		{
			var folder = PlaceFolder(place);
			if (!Directory.Exists(folder))
			{
				return Miss();
			}

			foreach (var file in Directory.GetFiles(folder, baseKey + "*.bin"))
			{
				try
				{
					using var stream = File.OpenRead(file);
					using var r = new BinaryReader(stream);
					var reads = new Dictionary<string, GraphContext>();
					var matches = true;
					for (int i = 0, n = r.ReadInt32(); i < n; i++)
					{
						var name = r.ReadString();
						var dependency = r.ReadString();
						var print = r.ReadString();
						var binding = GraphContext.Find(scope, name);
						reads[name] = binding;
						if (ContextPrint(binding, dependency) != print)
						{
							matches = false;
						}
					}

					if (!matches)
					{
						continue;
					}

					// ReSharper disable once AccessToDisposedClosure
					var kept = new Kept { Reads = reads, Geometry = OnMain(() => GeometrySerializer.Read(r, TokenObject)) };
					for (int i = 0, n = r.ReadInt32(); i < n; i++)
					{
						var name = r.ReadString();
						// ReSharper disable once AccessToDisposedClosure
						kept.Outputs[name] = r.ReadBoolean() ? OnMain(() => GeometrySerializer.Read(r, TokenObject)) : ReadValue(r);
					}

					Hits++;
					return kept;
				}
				catch (Exception e) when (e is IOException || e is NotSupportedException || e is EndOfStreamException || e is InvalidCastException)
				{
					// An unreadable or out-of-date file: evaluate instead (and it's replaced when stored)
				}
			}

			return Miss();
		}

		private static Kept Miss()
		{
			Misses++;
			return null;
		}

		/// Keeps a group's result (the geometry before naming, its outputs, the context it read from scope, the one it
		/// runs in); false when it can't be kept. Other results kept for the place are removed: one per place.
		public static bool Store(string baseKey, string place, Geometry geometry, IDictionary<string, object> outputs, Dictionary<string, GraphContext> reads,
			GraphContext scope)
		{
			try
			{
				using var stream = new MemoryStream();
				using (var w = new BinaryWriter(stream, Encoding.UTF8, true))
				{
					// Only what it read from outside: a value it sets itself (the city's own keep-clear for its parks) is
					// part of its graph, and would never be set the same way around it
					var names = new List<string>();
					if (reads != null)
					{
						foreach (var kv in reads)
						{
							if (GraphContext.Encloses(scope, kv.Value))
							{
								names.Add(kv.Key);
							}
						}
					}

					names.Sort(StringComparer.Ordinal);
					w.Write(names.Count);
					var context = new StringBuilder();
					foreach (var name in names)
					{
						var binding = reads[name];
						var dependency = binding?.Dependency ?? Full;
						var print = ContextPrint(binding, dependency);
						if (print == null)
						{
							return false;
						}

						w.Write(name);
						w.Write(dependency);
						w.Write(print);
						context.Append(name).Append(print);
					}

					OnMain(() =>
					{
						// ReSharper disable once AccessToDisposedClosure
						GeometrySerializer.Write(w, geometry, ObjectToken);
						return 0;
					});
					w.Write(outputs.Count);
					foreach (var kv in outputs)
					{
						w.Write(kv.Key);
						w.Write(kv.Value is Geometry);
						if (kv.Value is Geometry g)
						{
							OnMain(() =>
							{
								// ReSharper disable once AccessToDisposedClosure
								GeometrySerializer.Write(w, g, ObjectToken);
								return 0;
							});
						}
						else if (!WriteValue(w, kv.Value))
						{
							return false;
						}
					}

					var folder = PlaceFolder(place);
					Directory.CreateDirectory(folder);
					var file = Path.Combine(folder, baseKey + "-" + Hash(context.ToString()).Substring(0, 12) + ".bin");
					foreach (var old in Directory.GetFiles(folder, "*.bin"))
					{
						if (old != file)
						{
							File.Delete(old);
						}
					}

					w.Flush();
					File.WriteAllBytes(file, stream.ToArray());
				}

				Stores++;
				return true;
			}
			catch (Exception e) when (e is IOException || e is NotSupportedException || e is UnauthorizedAccessException)
			{
				return false;
			}
		}

		// ---- fingerprints

		private static readonly ConditionalWeakTable<object, Dictionary<string, string>> Prints = new();

		/// A context binding's value by a dependency property ("unset" when nothing above sets it)
		private static string ContextPrint(GraphContext binding, string dependency)
		{
			if (binding == null)
			{
				return "unset";
			}

			return Print(binding.Value, dependency);
		}

		/// A value's fingerprint by a dependency property (null: it can't be fingerprinted, so not cacheable).
		/// Geometry's are remembered per object: the keep-clear zone every biome reads is printed once.
		public static string Print(object value, string dependency)
		{
			switch (value)
			{
				case null:
					return "null";
				case Field f:
					return f.IsConstant ? Print(f.Constant, dependency) : null;
				case Geometry g:
					lock (Prints)
					{
						if (!Prints.TryGetValue(g, out var byDependency))
						{
							Prints.Add(g, byDependency = new Dictionary<string, string>());
						}

						if (!byDependency.TryGetValue(dependency, out var print))
						{
							byDependency[dependency] = print = GeometryPrint(g, dependency);
						}

						return print;
					}
				case GeometryGraph graph:
					return OnMain(() => GraphPrint(graph));
				case UnityEngine.Object o:
					return OnMain(() => ObjectToken(o));
				case float v:
					return "f" + v.ToString("R");
				case Vector3 v:
					return $"v{v.x:R},{v.y:R},{v.z:R}";
				case Color c:
					return $"c{c.r:R},{c.g:R},{c.b:R},{c.a:R}";
				case int or bool or string:
					return value.GetType().Name + value;
				default:
					return null;
			}
		}

		/// A geometry's fingerprint: Full, everything (as written to the cache); Footprint, only its shape in plan (faces'
		/// and curves' corners and points to the centimetre, curves' attributes such as a way's width, instances'
		/// places), so heights, colours and details don't count; Bounds, its box to the centimetre
		public static string GeometryPrint(Geometry g, string dependency)
		{
			try
			{
				using var stream = new MemoryStream();
				using (var w = new BinaryWriter(stream, Encoding.UTF8, true))
				{
					if (dependency == Bounds)
					{
						var b = g.Bounds();
						foreach (var v in new[] { b.min, b.max })
						{
							Plan(w, v, true);
						}
					}
					else if (dependency == Footprint)
					{
						if (g.Mesh != null)
						{
							var m = g.Mesh;
							w.Write(m.FaceCount);
							for (var f = 0; f < m.FaceCount; f++)
							{
								w.Write(m.FaceSize[f]);
								for (var i = 0; i < m.FaceSize[f]; i++)
								{
									Plan(w, m.Positions[m.Corner(f, i)], false);
								}
							}
						}

						if (g.Curves != null)
						{
							var c = g.Curves;
							w.Write(c.SplineCount);
							for (var s = 0; s < c.SplineCount; s++)
							{
								w.Write(c.SplineSize[s]);
								w.Write(c.Cyclic[s]);
								for (var i = 0; i < c.SplineSize[s]; i++)
								{
									Plan(w, c.Point(s, i), false);
								}
							}

							var names = new List<string>(c.SplineAttrs.Names);
							names.Sort(StringComparer.Ordinal);
							foreach (var name in names)
							{
								w.Write(name);
								foreach (var v in c.SplineAttrs.Get(name).Floats())
								{
									w.Write(Mathf.Round(v * 100));
								}
							}
						}

						if (g.Points != null)
						{
							foreach (var p in g.Points.Positions)
							{
								Plan(w, p, false);
							}
						}

						if (g.Instances != null)
						{
							foreach (var m in g.Instances.Transforms)
							{
								Plan(w, m.GetColumn(3), false);
							}
						}
					}
					else
					{
						var token = ObjectToken;
						OnMain(() =>
						{
							// ReSharper disable once AccessToDisposedClosure
							GeometrySerializer.Write(w, g, token);
							return 0;
						});
					}
				}

				return dependency + ":" + Hash(stream.ToArray());
			}
			catch (NotSupportedException)
			{
				return null;
			}
		}

		private static void Plan(BinaryWriter w, Vector3 v, bool withHeight)
		{
			w.Write(Mathf.RoundToInt(v.x * 100));
			if (withHeight)
			{
				w.Write(Mathf.RoundToInt(v.y * 100));
			}

			w.Write(Mathf.RoundToInt(v.z * 100));
		}

		// ---- values and helpers

		private static bool WriteValue(BinaryWriter w, object value)
		{
			switch (value)
			{
				case float v:
					w.Write(0);
					w.Write(v);
					return true;
				case int v:
					w.Write(1);
					w.Write(v);
					return true;
				case bool v:
					w.Write(2);
					w.Write(v);
					return true;
				case Vector3 v:
					w.Write(3);
					w.Write(v.x);
					w.Write(v.y);
					w.Write(v.z);
					return true;
				case Color v:
					w.Write(4);
					w.Write(v.r);
					w.Write(v.g);
					w.Write(v.b);
					w.Write(v.a);
					return true;
				case string v:
					w.Write(5);
					w.Write(v);
					return true;
				case null:
					w.Write(6);
					return true;
				default:
					return false;
			}
		}

		private static object ReadValue(BinaryReader r) => r.ReadInt32() switch
		{
			0 => r.ReadSingle(),
			1 => r.ReadInt32(),
			2 => r.ReadBoolean(),
			3 => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
			4 => new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()),
			5 => r.ReadString(),
			6 => null,
			_ => throw new NotSupportedException("an unknown value"),
		};

		private static string PlaceFolder(string place)
		{
			var safe = new StringBuilder();
			foreach (var ch in place ?? "")
			{
				safe.Append(char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' ? ch : '_');
			}

			return Path.Combine(Folder, safe.Length > 0 ? safe.ToString() : "_");
		}

		/// Unity's objects and the asset database belong to the main thread: hand the work there when off it
		private static T OnMain<T>(Func<T> work)
		{
			if (MainThread.IsMain)
			{
				return work();
			}

			var result = default(T);
			MainThread.Run(() => result = work());
			return result;
		}

		private static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));

		private static string Hash(byte[] bytes)
		{
			using var md5 = MD5.Create();
			var sb = new StringBuilder();
			foreach (var b in md5.ComputeHash(bytes))
			{
				sb.Append(b.ToString("x2"));
			}

			return sb.ToString();
		}
	}
}
