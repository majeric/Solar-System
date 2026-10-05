using System;
using UnityEngine;

namespace GeometryNodes
{
	/// Where a field is being evaluated: which geometry, which domain, how many elements. Nodes that take a field
	/// input (Set Position's Offset, a selection) make one of these for the geometry they work on.
	public sealed class FieldContext
	{
		public readonly Geometry Geometry;
		public readonly Domain Domain;
		public readonly int Count;

		public FieldContext(Geometry geometry, Domain domain)
		{
			Geometry = geometry;
			Domain = domain;
			Count = geometry?.Count(domain) ?? 0;
		}

		public FieldContext(Geometry geometry, Domain domain, int count)
		{
			Geometry = geometry;
			Domain = domain;
			Count = count;
		}

		/// A context with no geometry, for reading a field as a single value
		public static readonly FieldContext Single = new(null, Domain.Point, 1);
	}

	/// A value that may differ per element, as Blender's fields do: either a constant, or a function of the
	/// context that yields an array of the domain's size. Every value on a non-geometry link is a Field; nodes
	/// like Math build new fields from their inputs without evaluating anything until a geometry node asks.
	public sealed class Field
	{
		public readonly ValueKind Kind;
		private readonly object _constant;
		private readonly Func<FieldContext, Array> _eval;

		private Field(ValueKind kind, object constant)
		{
			Kind = kind;
			_constant = constant;
		}

		private Field(ValueKind kind, Func<FieldContext, Array> eval)
		{
			Kind = kind;
			_eval = eval;
		}

		public bool IsConstant => _eval == null;
		public object Constant => _constant;

		public static Field Const(float v) => new(ValueKind.Float, v);
		public static Field Const(int v) => new(ValueKind.Int, v);
		public static Field Const(bool v) => new(ValueKind.Bool, v);
		public static Field Const(Vector3 v) => new(ValueKind.Vector, v);
		public static Field Const(Color v) => new(ValueKind.Color, v);
		public static Field Const(string v) => new(ValueKind.String, v ?? "");
		public static Field Const(UnityEngine.Object v) => new(ValueKind.Object, v);

		public static Field Const(ValueKind kind, object v)
		{
			switch (kind)
			{
				case ValueKind.Float: return Const(Conv.ToFloat(v));
				case ValueKind.Int: return Const(Conv.ToInt(v));
				case ValueKind.Bool: return Const(Conv.ToBool(v));
				case ValueKind.Vector: return Const(Conv.ToVector(v));
				case ValueKind.Color: return Const(Conv.ToColor(v));
				case ValueKind.String: return Const(v?.ToString());
				default: return new Field(kind, v);
			}
		}

		public static Field Of(Func<FieldContext, float[]> f) => new(ValueKind.Float, c => f(c));
		public static Field Of(Func<FieldContext, int[]> f) => new(ValueKind.Int, c => f(c));
		public static Field Of(Func<FieldContext, bool[]> f) => new(ValueKind.Bool, c => f(c));
		public static Field Of(Func<FieldContext, Vector3[]> f) => new(ValueKind.Vector, c => f(c));
		public static Field Of(Func<FieldContext, Color[]> f) => new(ValueKind.Color, c => f(c));

		/// The raw evaluation in the field's own kind
		public Array Eval(FieldContext ctx)
		{
			if (_eval != null)
			{
				return _eval(ctx);
			}

			var a = Array.CreateInstance(TypeOf(Kind), ctx.Count);
			for (var i = 0; i < ctx.Count; i++)
			{
				a.SetValue(_constant, i);
			}

			return a;
		}

		public float[] Floats(FieldContext ctx) => Conv.Floats(Eval(ctx));
		public int[] Ints(FieldContext ctx) => Conv.Ints(Eval(ctx));
		public bool[] Bools(FieldContext ctx) => Conv.Bools(Eval(ctx));
		public Vector3[] Vectors(FieldContext ctx) => Conv.Vectors(Eval(ctx));
		public Color[] Colors(FieldContext ctx) => Conv.Colors(Eval(ctx));

		/// The field as one value: its constant, or the first element of a single-element evaluation
		public object Single()
		{
			if (_eval == null)
			{
				return _constant;
			}

			var a = _eval(FieldContext.Single);
			return a.Length > 0 ? a.GetValue(0) : Activator.CreateInstance(TypeOf(Kind));
		}

		public float Float() => Conv.ToFloat(Single());
		public int Int() => Conv.ToInt(Single());
		public bool Bool() => Conv.ToBool(Single());
		public Vector3 Vector() => Conv.ToVector(Single());
		public Color Color() => Conv.ToColor(Single());
		public string String() => Single()?.ToString() ?? "";
		public UnityEngine.Object Object() => Single() as UnityEngine.Object;

		public Attribute ToAttribute(FieldContext ctx, ValueKind kind)
		{
			return new Attribute { Kind = kind, Data = Conv.To(kind, Eval(ctx)) };
		}

		public static Type TypeOf(ValueKind kind)
		{
			switch (kind)
			{
				case ValueKind.Int: return typeof(int);
				case ValueKind.Bool: return typeof(bool);
				case ValueKind.Vector: return typeof(Vector3);
				case ValueKind.Color: return typeof(Color);
				case ValueKind.String: return typeof(string);
				case ValueKind.Object: return typeof(UnityEngine.Object);
				case ValueKind.Geometry: return typeof(Geometry);
				default: return typeof(float);
			}
		}

		public static Field Default(ValueKind kind)
		{
			switch (kind)
			{
				case ValueKind.Int: return Const(0);
				case ValueKind.Bool: return Const(false);
				case ValueKind.Vector: return Const(Vector3.zero);
				case ValueKind.Color: return Const(UnityEngine.Color.white);
				case ValueKind.String: return Const("");
				case ValueKind.Object: return Const((UnityEngine.Object)null);
				default: return Const(0f);
			}
		}

		/// A field that maps another element by element, keeping constants constant so scalar maths stays cheap
		public static Field Map(Field a, Func<float, float> f)
		{
			if (a.IsConstant)
			{
				return Const(f(a.Float()));
			}

			return Of(c =>
			{
				var x = a.Floats(c);
				var r = new float[x.Length];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = f(x[i]);
				}

				return r;
			});
		}

		public static Field Map(Field a, Field b, Func<float, float, float> f)
		{
			if (a.IsConstant && b.IsConstant)
			{
				return Const(f(a.Float(), b.Float()));
			}

			return Of(c =>
			{
				var x = a.Floats(c);
				var y = b.Floats(c);
				var r = new float[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = f(x[i], y[i]);
				}

				return r;
			});
		}

		public static Field Map(Field a, Field b, Field d, Func<float, float, float, float> f)
		{
			if (a.IsConstant && b.IsConstant && d.IsConstant)
			{
				return Const(f(a.Float(), b.Float(), d.Float()));
			}

			return Of(c =>
			{
				var x = a.Floats(c);
				var y = b.Floats(c);
				var z = d.Floats(c);
				var r = new float[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = f(x[i], y[i], z[i]);
				}

				return r;
			});
		}

		public static Field MapVec(Field a, Func<Vector3, Vector3> f)
		{
			if (a.IsConstant)
			{
				return Const(f(a.Vector()));
			}

			return Of(c =>
			{
				var x = a.Vectors(c);
				var r = new Vector3[x.Length];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = f(x[i]);
				}

				return r;
			});
		}

		public static Field MapVec(Field a, Field b, Func<Vector3, Vector3, Vector3> f)
		{
			if (a.IsConstant && b.IsConstant)
			{
				return Const(f(a.Vector(), b.Vector()));
			}

			return Of(c =>
			{
				var x = a.Vectors(c);
				var y = b.Vectors(c);
				var r = new Vector3[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = f(x[i], y[i]);
				}

				return r;
			});
		}

		public static Field MapVecToFloat(Field a, Field b, Func<Vector3, Vector3, float> f)
		{
			if (a.IsConstant && b.IsConstant)
			{
				return Const(f(a.Vector(), b.Vector()));
			}

			return Of(c =>
			{
				var x = a.Vectors(c);
				var y = b.Vectors(c);
				var r = new float[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = f(x[i], y[i]);
				}

				return r;
			});
		}
	}
}
