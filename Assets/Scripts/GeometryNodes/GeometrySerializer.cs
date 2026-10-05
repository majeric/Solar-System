using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GeometryNodes
{
	/// Geometry to bytes and back, for keeping a group's result between builds (GroupResultCache). Everything a
	/// graph makes is kept: meshes, points, curves and their attributes, instances (shapes shared between them stay
	/// shared, so they still draw as one batch), colliders, lights, anchors, named objects, parts and levels of detail.
	/// Unity objects it refers to (meshes, prefabs, graphs) are written as tokens the caller gives (asset ids in the
	/// editor). What it can't keep (moving pieces being baked, a collider kind it doesn't know, an object with no
	/// token) throws NotSupportedException, and the caller doesn't cache.
	public static class GeometrySerializer
	{
		private const int Version = 2;

		public static void Write(BinaryWriter w, Geometry g, Func<UnityEngine.Object, string> token)
		{
			w.Write(Version);
			new Writer(w, token).Geometry(g);
		}

		public static Geometry Read(BinaryReader r, Func<string, UnityEngine.Object> resolve)
		{
			if (r.ReadInt32() != Version)
			{
				throw new NotSupportedException("an older cache format");
			}

			return new Reader(r, resolve).Geometry();
		}

		private sealed class Writer
		{
			private readonly BinaryWriter _w;
			private readonly Func<UnityEngine.Object, string> _token;
			private readonly Dictionary<Geometry, int> _shapes = new();

			public Writer(BinaryWriter w, Func<UnityEngine.Object, string> token)
			{
				_w = w;
				_token = token;
			}

			public void Geometry(Geometry g)
			{
				if (g.Pieces != null && g.Pieces.Count > 0)
				{
					throw new NotSupportedException("moving pieces");
				}

				_w.Write(g.Mesh != null);
				if (g.Mesh != null)
				{
					Mesh(g.Mesh);
				}

				_w.Write(g.Points != null);
				if (g.Points != null)
				{
					Vectors(g.Points.Positions);
					Attrs(g.Points.Attrs);
				}

				_w.Write(g.Curves != null);
				if (g.Curves != null)
				{
					Curves(g.Curves);
				}

				_w.Write(g.Instances != null);
				if (g.Instances != null)
				{
					Instances(g.Instances);
				}

				_w.Write(g.Colliders.Count);
				foreach (var c in g.Colliders)
				{
					Collider(c);
				}

				_w.Write(g.Lights.Count);
				foreach (var l in g.Lights)
				{
					Vector(l.Position);
					Colour(l.Color);
					_w.Write(l.Range);
					_w.Write(l.Intensity);
					_w.Write(l.Shadows);
					Text(l.Group);
				}

				_w.Write(g.Anchors.Count);
				foreach (var a in g.Anchors)
				{
					Text(a.Name);
					Matrix(a.Matrix);
					_w.Write(a.Piece);
				}

				_w.Write(g.ObjectNames?.Count ?? -1);
				if (g.ObjectNames != null)
				{
					foreach (var kv in g.ObjectNames)
					{
						_w.Write(kv.Key);
						Text(kv.Value);
					}
				}

				_w.Write(g.ObjectSources?.Count ?? -1);
				if (g.ObjectSources != null)
				{
					foreach (var kv in g.ObjectSources)
					{
						_w.Write(kv.Key);
						Object(kv.Value);
					}
				}

				_w.Write(g.LodSets?.Count ?? -1);
				if (g.LodSets != null)
				{
					foreach (var kv in g.LodSets)
					{
						_w.Write(kv.Key);
						_w.Write(kv.Value.middle);
						_w.Write(kv.Value.far);
						_w.Write(kv.Value.cull);
					}
				}

				_w.Write(g.PartNames?.Count ?? -1);
				if (g.PartNames != null)
				{
					foreach (var kv in g.PartNames)
					{
						_w.Write(kv.Key);
						Text(kv.Value);
					}
				}

				_w.Write(g.PieceConflict);
			}

			private void Mesh(MeshData m)
			{
				Vectors(m.Positions);
				Ints(m.Corners);
				Ints(m.FaceStart);
				Ints(m.FaceSize);
				Attrs(m.PointAttrs);
				Attrs(m.FaceAttrs);
				Attrs(m.CornerAttrs);
			}

			private void Curves(CurveData c)
			{
				Vectors(c.Positions);
				Ints(c.SplineStart);
				Ints(c.SplineSize);
				_w.Write(c.Cyclic.Count);
				foreach (var b in c.Cyclic)
				{
					_w.Write(b);
				}

				Attrs(c.PointAttrs);
				Attrs(c.SplineAttrs);
			}

			private void Instances(InstanceData d)
			{
				_w.Write(d.Transforms.Count);
				foreach (var m in d.Transforms)
				{
					Matrix(m);
				}

				Ints(d.RefIndex);
				_w.Write(d.Refs.Count);
				foreach (var r in d.Refs)
				{
					// A shape shared by several references (or instance sets) is written once and pointed at after
					if (r.Geometry == null)
					{
						_w.Write(-1);
					}
					else if (_shapes.TryGetValue(r.Geometry, out var id))
					{
						_w.Write(id);
					}
					else
					{
						_w.Write(_shapes.Count);
						_shapes[r.Geometry] = _shapes.Count;
						Geometry(r.Geometry);
					}

					Object(r.Mesh);
					Object(r.Prefab);
					Text(r.Name);
					Object(r.Source);
				}

				Attrs(d.Attrs);
			}

			private void Collider(IColliderData c) => ColliderIO.Write(_w, c, Mesh);

			private void Attrs(AttributeSet set)
			{
				var names = new List<string>(set.Names);
				names.Sort(StringComparer.Ordinal);
				_w.Write(set.Count);
				_w.Write(names.Count);
				foreach (var name in names)
				{
					var a = set.Get(name);
					Text(name);
					_w.Write((int)a.Kind);
					switch (a.Kind)
					{
						case ValueKind.Float:
							foreach (var v in (float[])a.Data)
							{
								_w.Write(v);
							}

							break;
						case ValueKind.Int:
							foreach (var v in (int[])a.Data)
							{
								_w.Write(v);
							}

							break;
						case ValueKind.Bool:
							foreach (var v in (bool[])a.Data)
							{
								_w.Write(v);
							}

							break;
						case ValueKind.Vector:
							foreach (var v in (Vector3[])a.Data)
							{
								Vector(v);
							}

							break;
						case ValueKind.Color:
							foreach (var v in (Color[])a.Data)
							{
								Colour(v);
							}

							break;
						default:
							throw new NotSupportedException("a " + a.Kind + " attribute");
					}
				}
			}

			private void Object(UnityEngine.Object o)
			{
				if (o == null)
				{
					Text(null);
					return;
				}

				var t = _token(o);
				if (t == null)
				{
					throw new NotSupportedException(o.GetType().Name + " " + o.name + " isn't an asset");
				}

				Text(t);
			}

			private void Vectors(List<Vector3> list)
			{
				_w.Write(list.Count);
				foreach (var v in list)
				{
					Vector(v);
				}
			}

			private void Ints(List<int> list)
			{
				_w.Write(list.Count);
				foreach (var v in list)
				{
					_w.Write(v);
				}
			}

			private void Text(string s)
			{
				_w.Write(s != null);
				if (s != null)
				{
					_w.Write(s);
				}
			}

			private void Vector(Vector3 v)
			{
				_w.Write(v.x);
				_w.Write(v.y);
				_w.Write(v.z);
			}

			private void Colour(Color c)
			{
				_w.Write(c.r);
				_w.Write(c.g);
				_w.Write(c.b);
				_w.Write(c.a);
			}

			private void Matrix(Matrix4x4 m)
			{
				for (var i = 0; i < 16; i++)
				{
					_w.Write(m[i]);
				}
			}
		}

		private sealed class Reader
		{
			private readonly BinaryReader _r;
			private readonly Func<string, UnityEngine.Object> _resolve;
			private readonly List<Geometry> _shapes = new();

			public Reader(BinaryReader r, Func<string, UnityEngine.Object> resolve)
			{
				_r = r;
				_resolve = resolve;
			}

			public Geometry Geometry()
			{
				var g = new Geometry();
				if (_r.ReadBoolean())
				{
					g.Mesh = Mesh();
				}

				if (_r.ReadBoolean())
				{
					g.Points = new PointCloud();
					g.Points.Positions.AddRange(Vectors());
					Attrs(g.Points.Attrs);
				}

				if (_r.ReadBoolean())
				{
					g.Curves = Curves();
				}

				if (_r.ReadBoolean())
				{
					g.Instances = Instances();
				}

				for (int i = 0, n = _r.ReadInt32(); i < n; i++)
				{
					g.Colliders.Add(Collider());
				}

				for (int i = 0, n = _r.ReadInt32(); i < n; i++)
				{
					g.Lights.Add(new PointLightData(Vector(), Colour(), _r.ReadSingle(), _r.ReadSingle(), _r.ReadBoolean(), Text()));
				}

				for (int i = 0, n = _r.ReadInt32(); i < n; i++)
				{
					g.Anchors.Add(new AnchorData(Text(), Matrix(), _r.ReadInt32()));
				}

				var names = _r.ReadInt32();
				if (names >= 0)
				{
					g.ObjectNames = new Dictionary<int, string>();
					for (var i = 0; i < names; i++)
					{
						g.ObjectNames[_r.ReadInt32()] = Text();
					}
				}

				var sources = _r.ReadInt32();
				if (sources >= 0)
				{
					g.ObjectSources = new Dictionary<int, GeometryGraph>();
					for (var i = 0; i < sources; i++)
					{
						g.ObjectSources[_r.ReadInt32()] = Object() as GeometryGraph;
					}
				}

				var lods = _r.ReadInt32();
				if (lods >= 0)
				{
					g.LodSets = new Dictionary<int, LodDistances>();
					for (var i = 0; i < lods; i++)
					{
						g.LodSets[_r.ReadInt32()] = new LodDistances(_r.ReadSingle(), _r.ReadSingle(), _r.ReadSingle());
					}
				}

				var parts = _r.ReadInt32();
				if (parts >= 0)
				{
					g.PartNames = new Dictionary<int, string>();
					for (var i = 0; i < parts; i++)
					{
						g.PartNames[_r.ReadInt32()] = Text();
					}
				}

				g.PieceConflict = _r.ReadBoolean();
				return g;
			}

			private MeshData Mesh()
			{
				var m = new MeshData();
				m.Positions.AddRange(Vectors());
				m.Corners.AddRange(Ints());
				m.FaceStart.AddRange(Ints());
				m.FaceSize.AddRange(Ints());
				Attrs(m.PointAttrs);
				Attrs(m.FaceAttrs);
				Attrs(m.CornerAttrs);
				return m;
			}

			private CurveData Curves()
			{
				var c = new CurveData();
				c.Positions.AddRange(Vectors());
				c.SplineStart.AddRange(Ints());
				c.SplineSize.AddRange(Ints());
				for (int i = 0, n = _r.ReadInt32(); i < n; i++)
				{
					c.Cyclic.Add(_r.ReadBoolean());
				}

				Attrs(c.PointAttrs);
				Attrs(c.SplineAttrs);
				return c;
			}

			private InstanceData Instances()
			{
				var d = new InstanceData();
				for (int i = 0, n = _r.ReadInt32(); i < n; i++)
				{
					d.Transforms.Add(Matrix());
				}

				d.RefIndex.AddRange(Ints());
				for (int i = 0, n = _r.ReadInt32(); i < n; i++)
				{
					Geometry shape = null;
					var id = _r.ReadInt32();
					if (id >= 0 && id < _shapes.Count)
					{
						shape = _shapes[id];
					}
					else if (id >= 0)
					{
						// Its number is taken before its contents are read: shapes inside it come after it
						var at = _shapes.Count;
						_shapes.Add(null);
						shape = _shapes[at] = Geometry();
					}

					d.Refs.Add(new InstanceRef { Geometry = shape, Mesh = Object() as Mesh, Prefab = Object() as GameObject, Name = Text(), Source = Object() as GeometryGraph });
				}

				Attrs(d.Attrs);
				return d;
			}

			private IColliderData Collider() => ColliderIO.Read(_r, Mesh);

			private void Attrs(AttributeSet set)
			{
				var count = _r.ReadInt32();
				set.Grow(count - set.Count);
				for (int a = 0, n = _r.ReadInt32(); a < n; a++)
				{
					var name = Text();
					switch ((ValueKind)_r.ReadInt32())
					{
						case ValueKind.Float:
						{
							var v = new float[count];
							for (var i = 0; i < count; i++)
							{
								v[i] = _r.ReadSingle();
							}

							set.Set(name, v);
							break;
						}
						case ValueKind.Int:
						{
							var v = new int[count];
							for (var i = 0; i < count; i++)
							{
								v[i] = _r.ReadInt32();
							}

							set.Set(name, v);
							break;
						}
						case ValueKind.Bool:
						{
							var v = new bool[count];
							for (var i = 0; i < count; i++)
							{
								v[i] = _r.ReadBoolean();
							}

							set.Set(name, v);
							break;
						}
						case ValueKind.Vector:
						{
							var v = new Vector3[count];
							for (var i = 0; i < count; i++)
							{
								v[i] = Vector();
							}

							set.Set(name, v);
							break;
						}
						case ValueKind.Color:
						{
							var v = new Color[count];
							for (var i = 0; i < count; i++)
							{
								v[i] = Colour();
							}

							set.Set(name, v);
							break;
						}
						default:
							throw new NotSupportedException("an unknown attribute kind");
					}
				}
			}

			private UnityEngine.Object Object()
			{
				var t = Text();
				if (t == null)
				{
					return null;
				}

				var o = _resolve(t);
				if (o == null)
				{
					throw new NotSupportedException("an asset that's gone (" + t + ")");
				}

				return o;
			}

			private List<Vector3> Vectors()
			{
				var n = _r.ReadInt32();
				var list = new List<Vector3>(n);
				for (var i = 0; i < n; i++)
				{
					list.Add(Vector());
				}

				return list;
			}

			private List<int> Ints()
			{
				var n = _r.ReadInt32();
				var list = new List<int>(n);
				for (var i = 0; i < n; i++)
				{
					list.Add(_r.ReadInt32());
				}

				return list;
			}

			private string Text() => _r.ReadBoolean() ? _r.ReadString() : null;
			private Vector3 Vector() => new(_r.ReadSingle(), _r.ReadSingle(), _r.ReadSingle());
			private Color Colour() => new(_r.ReadSingle(), _r.ReadSingle(), _r.ReadSingle(), _r.ReadSingle());

			private Matrix4x4 Matrix()
			{
				var m = new Matrix4x4();
				for (var i = 0; i < 16; i++)
				{
					m[i] = _r.ReadSingle();
				}

				return m;
			}
		}
	}

	/// The colliders' part of GeometrySerializer, apart so that reading or writing geometry without colliders never
	/// loads Unity's physics module (the harness, which runs node code outside Unity, has none)
	internal static class ColliderIO
	{
		public static void Write(BinaryWriter w, IColliderData c, Action<MeshData> mesh)
		{
			switch (c)
			{
				case BoxColliderData b:
					w.Write(0);
					Common(w, b);
					Vector(w, b.Centre);
					Vector(w, b.Size);
					w.Write(b.Rotation.x);
					w.Write(b.Rotation.y);
					w.Write(b.Rotation.z);
					w.Write(b.Rotation.w);
					break;
				case MeshColliderData m:
					w.Write(1);
					Common(w, m);
					mesh(m.Mesh);
					w.Write(m.Convex);
					break;
				case SphereColliderData s:
					w.Write(2);
					Common(w, s);
					Vector(w, s.Centre);
					w.Write(s.Radius);
					break;
				case CapsuleColliderData k:
					w.Write(3);
					Common(w, k);
					Vector(w, k.Centre);
					w.Write(k.Radius);
					w.Write(k.Height);
					w.Write(k.Direction);
					break;
				default:
					throw new NotSupportedException("a " + c.GetType().Name);
			}
		}

		public static IColliderData Read(BinaryReader r, Func<MeshData> mesh)
		{
			switch (r.ReadInt32())
			{
				case 0:
				{
					var b = new BoxColliderData();
					Common(r, b);
					b.Centre = Vector(r);
					b.Size = Vector(r);
					b.Rotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
					return b;
				}
				case 1:
				{
					var m = new MeshColliderData();
					Common(r, m);
					m.Mesh = mesh();
					m.Convex = r.ReadBoolean();
					return m;
				}
				case 2:
				{
					var s = new SphereColliderData();
					Common(r, s);
					s.Centre = Vector(r);
					s.Radius = r.ReadSingle();
					return s;
				}
				case 3:
				{
					var k = new CapsuleColliderData();
					Common(r, k);
					k.Centre = Vector(r);
					k.Radius = r.ReadSingle();
					k.Height = r.ReadSingle();
					k.Direction = r.ReadInt32();
					return k;
				}
				default:
					throw new NotSupportedException("an unknown collider");
			}
		}

		private static void Common<T>(BinaryWriter w, ColliderData<T> c) where T : Collider
		{
			for (var i = 0; i < 16; i++)
			{
				w.Write(c.Transform[i]);
			}

			w.Write(c.Name ?? "");
			w.Write(c.Trigger);
			w.Write(c.Piece);
		}

		private static void Common<T>(BinaryReader r, ColliderData<T> c) where T : Collider
		{
			var m = new Matrix4x4();
			for (var i = 0; i < 16; i++)
			{
				m[i] = r.ReadSingle();
			}

			c.Transform = m;
			c.Name = r.ReadString();
			c.Trigger = r.ReadBoolean();
			c.Piece = r.ReadInt32();
		}

		private static void Vector(BinaryWriter w, Vector3 v)
		{
			w.Write(v.x);
			w.Write(v.y);
			w.Write(v.z);
		}

		private static Vector3 Vector(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
	}
}
