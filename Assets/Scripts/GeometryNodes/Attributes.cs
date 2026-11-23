using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The kinds of value a port or attribute can carry
	public enum ValueKind { Float, Int, Bool, Vector, Color, String, Geometry, Object }

	/// A named per-element array on a domain. Stored as whichever typed array it was made with; reads convert.
	public sealed class Attribute
	{
		public ValueKind Kind;
		public Array Data;

		public int Count => Data.Length;

		public static Attribute Of(float[] a) => new() { Kind = ValueKind.Float, Data = a };
		public static Attribute Of(int[] a) => new() { Kind = ValueKind.Int, Data = a };
		public static Attribute Of(bool[] a) => new() { Kind = ValueKind.Bool, Data = a };
		public static Attribute Of(Vector3[] a) => new() { Kind = ValueKind.Vector, Data = a };
		public static Attribute Of(Color[] a) => new() { Kind = ValueKind.Color, Data = a };

		public static Attribute Blank(ValueKind kind, int count)
		{
			switch (kind)
			{
				case ValueKind.Int: return Of(new int[count]);
				case ValueKind.Bool: return Of(new bool[count]);
				case ValueKind.Vector: return Of(new Vector3[count]);
				case ValueKind.Color:
				{
					Color[] c = new Color[count];
					for (int i = 0; i < count; i++)
					{
						c[i] = Color.white;
					}
					return Of(c);
				}
				default: return Of(new float[count]);
			}
		}

		public float[] Floats() => Conv.Floats(Data);
		public int[] Ints() => Conv.Ints(Data);
		public bool[] Bools() => Conv.Bools(Data);
		public Vector3[] Vectors() => Conv.Vectors(Data);
		public Color[] Colors() => Conv.Colors(Data);

		public Attribute Resized(int count)
		{
			Attribute a = Blank(Kind, count);
			Array.Copy(Data, a.Data, Math.Min(count, Data.Length));
			return a;
		}

		public Attribute Clone() => new() { Kind = Kind, Data = (Array)Data.Clone() };
	}

	/// The attributes of one domain. Every attribute has the domain's element count; Grow and Append keep them
	/// in step as elements are added (new elements get zeros, or white for colours).
	public sealed class AttributeSet
	{
		private readonly Dictionary<string, Attribute> _attrs = new();
		public int Count { get; private set; }

		public IEnumerable<string> Names => _attrs.Keys;
		public bool Has(string name) => _attrs.ContainsKey(name);
		public Attribute Get(string name) => _attrs.TryGetValue(name, out Attribute a) ? a : null;
		public void Remove(string name) => _attrs.Remove(name);

		public void Set(string name, Attribute a)
		{
			if (a.Count != Count)
			{
				a = a.Resized(Count);
			}
			_attrs[name] = a;
		}

		public void Set(string name, float[] a) => Set(name, Attribute.Of(a));
		public void Set(string name, int[] a) => Set(name, Attribute.Of(a));
		public void Set(string name, bool[] a) => Set(name, Attribute.Of(a));
		public void Set(string name, Vector3[] a) => Set(name, Attribute.Of(a));
		public void Set(string name, Color[] a) => Set(name, Attribute.Of(a));

		public void Grow(int by)
		{
			Count += by;
			foreach (string k in new List<string>(_attrs.Keys))
			{
				_attrs[k] = _attrs[k].Resized(Count);
			}
		}

		/// Appends other's elements: attributes only one side has are padded with zeros
		public void Append(AttributeSet other, int otherCount)
		{
			int oldCount = Count;
			Count += otherCount;
			HashSet<string> names = new HashSet<string>(_attrs.Keys);
			names.UnionWith(other._attrs.Keys);
			foreach (string name in names)
			{
				Attribute mine = _attrs.TryGetValue(name, out Attribute a) ? a : null;
				Attribute theirs = other._attrs.TryGetValue(name, out Attribute b) ? b : null;
				ValueKind kind = mine?.Kind ?? theirs.Kind;
				Attribute result = Attribute.Blank(kind, Count);
				if (mine != null)
				{
					Array.Copy(mine.Data, result.Data, Math.Min(oldCount, mine.Count));
				}
				if (theirs != null)
				{
					Array src = theirs.Kind == kind ? theirs.Data : Conv.To(kind, theirs.Data);
					Array.Copy(src, 0, result.Data, oldCount, Math.Min(otherCount, src.Length));
				}

				_attrs[name] = result;
			}
		}

		/// Many sets' elements one after another, in one pass (each attribute's array made once at its full size). Append
		/// is fine for two, but joining hundreds one by one re-copied everything gathered so far each time: the
		/// Kerr Forest's 1,400 trees took 2.4 s to realise. Attributes only some parts have are padded as Append pads.
		public void Concat(IList<(AttributeSet Set, int Count)> parts)
		{
			_attrs.Clear();
			Count = 0;
			foreach ((AttributeSet _, int count) in parts)
			{
				Count += count;
			}
			Dictionary<string, ValueKind> kinds = new Dictionary<string, ValueKind>();
			List<string> order = new List<string>();
			foreach ((AttributeSet set, int _) in parts)
			{
				foreach (KeyValuePair<string, Attribute> kv in set._attrs)
				{
					if (kinds.ContainsKey(kv.Key))
					{
						continue;
					}
					kinds[kv.Key] = kv.Value.Kind;
					order.Add(kv.Key);
				}
			}

			foreach (string name in order)
			{
				ValueKind kind = kinds[name];
				Attribute result = Attribute.Blank(kind, Count);
				int offset = 0;
				foreach ((AttributeSet set, int count) in parts)
				{
					if (set._attrs.TryGetValue(name, out Attribute theirs))
					{
						Array src = theirs.Kind == kind ? theirs.Data : Conv.To(kind, theirs.Data);
						Array.Copy(src, 0, result.Data, offset, Math.Min(count, src.Length));
					}

					offset += count;
				}

				_attrs[name] = result;
			}
		}

		/// Replaces the contents with other's elements at the given indices (in that order)
		public void CopyFrom(AttributeSet other, IList<int> indices)
		{
			_attrs.Clear();
			Count = indices.Count;
			foreach (KeyValuePair<string, Attribute> kv in other._attrs)
			{
				Attribute a = Attribute.Blank(kv.Value.Kind, Count);
				Gather(kv.Value.Data, a.Data, indices, Count);
				_attrs[kv.Key] = a;
			}
		}

		/// to[i] = from[indices[i]], by the arrays' own type where it is one of the five an attribute is made with:
		/// Array.GetValue and SetValue box every element (docs/gc-recycling-study.md, option D)
		private static void Gather(Array from, Array to, IList<int> indices, int count)
		{
			switch (from)
			{
				case float[] f when to is float[] t:
					for (int i = 0; i < count; i++)
					{
						t[i] = f[indices[i]];
					}
					return;
				case int[] f when to is int[] t:
					for (int i = 0; i < count; i++)
					{
						t[i] = f[indices[i]];
					}
					return;
				case bool[] f when to is bool[] t:
					for (int i = 0; i < count; i++)
					{
						t[i] = f[indices[i]];
					}
					return;
				case Vector3[] f when to is Vector3[] t:
					for (int i = 0; i < count; i++)
					{
						t[i] = f[indices[i]];
					}
					return;
				case Color[] f when to is Color[] t:
					for (int i = 0; i < count; i++)
					{
						t[i] = f[indices[i]];
					}
					return;
			}
			for (int i = 0; i < count; i++)
			{
				to.SetValue(from.GetValue(indices[i]), i);
			}
		}

		public void CopyAll(AttributeSet other)
		{
			_attrs.Clear();
			Count = other.Count;
			foreach (KeyValuePair<string, Attribute> kv in other._attrs)
			{
				_attrs[kv.Key] = kv.Value.Clone();
			}
		}
	}

	/// Conversions between the value kinds, Blender's way: a vector to a float is the mean of its parts, a float to
	/// a vector fills all three, a colour to a float is the mean of red, green and blue.
	public static class Conv
	{
		public static float ToFloat(object v)
		{
			switch (v)
			{
				case float f: return f;
				case int i: return i;
				case bool b: return b ? 1 : 0;
				case Vector3 x: return (x.x + x.y + x.z) / 3f;
				case Color c: return (c.r + c.g + c.b) / 3f;
				case string s: return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float r) ? r : 0;
				default: return 0;
			}
		}

		public static int ToInt(object v) => v is int i ? i : Mathf.RoundToInt(ToFloat(v));
		public static bool ToBool(object v) => v is bool b ? b : v is Vector3 x ? x != Vector3.zero : ToFloat(v) > 0;

		public static Vector3 ToVector(object v)
		{
			switch (v)
			{
				case Vector3 x: return x;
				case Color c: return new Vector3(c.r, c.g, c.b);
				default:
				{
					float f = ToFloat(v);
					return new Vector3(f, f, f);
				}
			}
		}

		public static Color ToColor(object v)
		{
			switch (v)
			{
				case Color c: return c;
				case Vector3 x: return new Color(x.x, x.y, x.z, 1);
				default:
				{
					float f = ToFloat(v);
					return new Color(f, f, f, 1);
				}
			}
		}

		public static object To(ValueKind kind, object v)
		{
			switch (kind)
			{
				case ValueKind.Int: return ToInt(v);
				case ValueKind.Bool: return ToBool(v);
				case ValueKind.Vector: return ToVector(v);
				case ValueKind.Color: return ToColor(v);
				case ValueKind.String: return v?.ToString() ?? "";
				case ValueKind.Float: return ToFloat(v);
				default: return v;
			}
		}

		public static Array To(ValueKind kind, Array a)
		{
			switch (kind)
			{
				case ValueKind.Int: return Ints(a);
				case ValueKind.Bool: return Bools(a);
				case ValueKind.Vector: return Vectors(a);
				case ValueKind.Color: return Colors(a);
				default: return Floats(a);
			}
		}

		public static float[] Floats(Array a)
		{
			if (a is float[] f)
			{
				return f;
			}
			float[] r = new float[a.Length];
			switch (a)
			{
				case int[] x: for (int i = 0; i < r.Length; i++)
				{
					r[i] = x[i];
				} break;
				case bool[] x: for (int i = 0; i < r.Length; i++)
				{
					r[i] = x[i] ? 1 : 0;
				} break;
				case Vector3[] x: for (int i = 0; i < r.Length; i++)
				{
					r[i] = (x[i].x + x[i].y + x[i].z) / 3f;
				} break;
				case Color[] x: for (int i = 0; i < r.Length; i++)
				{
					r[i] = (x[i].r + x[i].g + x[i].b) / 3f;
				} break;
				default: for (int i = 0; i < r.Length; i++)
				{
					r[i] = ToFloat(a.GetValue(i));
				} break;
			}

			return r;
		}

		public static int[] Ints(Array a)
		{
			if (a is int[] x)
			{
				return x;
			}
			float[] f = Floats(a);
			int[] r = new int[f.Length];
			for (int i = 0; i < r.Length; i++)
			{
				r[i] = Mathf.RoundToInt(f[i]);
			}
			return r;
		}

		public static bool[] Bools(Array a)
		{
			if (a is bool[] x)
			{
				return x;
			}
			bool[] r = new bool[a.Length];
			if (a is Vector3[] v)
			{
				for (int i = 0; i < r.Length; i++)
				{
					r[i] = v[i] != Vector3.zero;
				}
				return r;
			}

			float[] f = Floats(a);
			for (int i = 0; i < r.Length; i++)
			{
				r[i] = f[i] > 0;
			}
			return r;
		}

		public static Vector3[] Vectors(Array a)
		{
			if (a is Vector3[] x)
			{
				return x;
			}
			Vector3[] r = new Vector3[a.Length];
			if (a is Color[] c)
			{
				for (int i = 0; i < r.Length; i++)
				{
					r[i] = new Vector3(c[i].r, c[i].g, c[i].b);
				}
				return r;
			}

			float[] f = Floats(a);
			for (int i = 0; i < r.Length; i++)
			{
				r[i] = new Vector3(f[i], f[i], f[i]);
			}
			return r;
		}

		public static Color[] Colors(Array a)
		{
			if (a is Color[] x)
			{
				return x;
			}
			Color[] r = new Color[a.Length];
			if (a is Vector3[] v)
			{
				for (int i = 0; i < r.Length; i++)
				{
					r[i] = new Color(v[i].x, v[i].y, v[i].z, 1);
				}
				return r;
			}

			float[] f = Floats(a);
			for (int i = 0; i < r.Length; i++)
			{
				r[i] = new Color(f[i], f[i], f[i], 1);
			}
			return r;
		}
	}
}
