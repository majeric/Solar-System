using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace GeometryNodes
{
	/// An instance of the Instance geometry (or a project mesh or prefab) at every point. Rotation is Euler
	/// degrees; with Pick Instance the Instance geometry's own instances are picked by Instance Index.
	[GeoNode("Point/Instance on Points")]
	public class InstanceOnPointsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InSelection();
			InGeometry("Instance");
			InObject("Object");
			InBool("Pick Instance");
			InInt("Instance Index");
			InVector("Rotation");
			InVector("Scale", Vector3.one);
			OutGeometry("Instances");
		}

		public override void Run(NodeContext ctx)
		{
			var points = ctx.GeometryRead("Points");
			var instance = ctx.GeometryRead("Instance");
			var obj = ctx.Object("Object");
			var result = new InstanceData();
			var list = MeshOps.PointList(points);
			var fromInstances = list == null && points.Instances != null && points.Instances.Count > 0;
			var count = list?.Count ?? (fromInstances ? points.Instances.Count : 0);
			var domain = fromInstances ? Domain.Instance : Domain.Point;
			var fc = new FieldContext(points, domain, count);
			var sel = ctx.Field("Selection").Bools(fc);
			var rotConnected = ctx.IsConnected("Rotation");
			var rot = ctx.Field("Rotation").Vectors(fc);
			var scale = ctx.Field("Scale").Vectors(fc);
			var pick = ctx.Bool("Pick Instance") && instance.Instances != null && instance.Instances.Count > 0;
			var index = pick ? ctx.Field("Instance Index").Ints(fc) : null;
			var pointRotation = !rotConnected ? points.Attributes(domain)?.Get("rotation")?.Vectors() : null;
			var sourceAttrs = points.Attributes(domain);

			// What the copies are called and which graph makes them, for finding them in the built scene
			var (shape, source) = obj != null ? (NameOf(obj, ctx.Evaluator), ctx.Evaluator?.Graph) : ShapeOf(ctx.Evaluator, ctx.Node.Data?.id ?? -1, "Instance");
			var place = ctx.Evaluator?.Place;
			string Placed(string name) => string.IsNullOrEmpty(place) ? name : place + "/" + name;
			var refIndex = -1;
			if (!pick)
			{
				InstanceRef r = null;
				if (obj is Mesh mesh)
				{
					r = new InstanceRef { Mesh = mesh };
				}
				else if (obj is GameObject go)
				{
					r = new InstanceRef { Prefab = go };
				}
				else if (!instance.IsEmpty)
				{
					r = new InstanceRef { Geometry = instance };
				}
				if (r != null)
				{
					r.Name = Placed(shape);
					r.Source = source;
					refIndex = result.AddRef(r);
				}
			}

			// Picked things are named here, where they're placed: by their own name, else their mesh's or prefab's,
			// else the shape's with their number
			var picked = new Dictionary<int, int>();
			int PickedRef(int k)
			{
				var srcRef = instance.Instances.RefIndex[k];
				if (picked.TryGetValue(srcRef, out var done))
				{
					return done;
				}
				var r = instance.Instances.Refs[srcRef];
				var own = !string.IsNullOrEmpty(r.Name) ? Leaf(r.Name) : r.Mesh != null ? NameOf(r.Mesh, ctx.Evaluator) : r.Prefab != null ? NameOf(r.Prefab, ctx.Evaluator) : shape + " " + (srcRef + 1);
				return picked[srcRef] = result.AddRef(r.Named(Placed(own), r.Source != null ? r.Source : source));
			}

			var kept = new List<int>();
			for (var i = 0; i < count; i++)
			{
				if (!sel[i])
				{
					continue;
				}
				var position = fromInstances ? (Vector3)points.Instances.Transforms[i].GetColumn(3) : list[i];
				var euler = rot[i] + (pointRotation != null ? pointRotation[i] : Vector3.zero);
				var m = Matrix4x4.TRS(position, Quaternion.Euler(euler), scale[i]);
				if (pick)
				{
					var src = instance.Instances;
					var k = ((index[i] % src.Count) + src.Count) % src.Count;
					result.Add(PickedRef(k), m * src.Transforms[k]);
				}
				else if (refIndex >= 0)
				{
					result.Add(refIndex, m);
				}
				else
				{
					continue;
				}

				kept.Add(i);
			}

			if (sourceAttrs != null)
			{
				result.Attrs.CopyFrom(sourceAttrs, kept);
			}
			ctx.Set("Instances", new Geometry { Instances = result });
		}

		/// Names read on the main thread, for evaluations on a worker (Object.name throws there)
		private static readonly ConditionalWeakTable<Object, string> Names = new();

		/// An object's name from any thread: a graph's own Name; on the main thread read (and kept); off it the kept
		/// one, else fetched once from the main thread, so a worker doesn't hand the whole node back over a name
		private static string NameOf(Object o, GraphEvaluator evaluator)
		{
			if (o is GeometryGraph graph)
			{
				return graph.Name;
			}
			if (MainThread.IsMain)
			{
				var name = o.name;
				Names.AddOrUpdate(o, name);
				return name;
			}

			if (Names.TryGetValue(o, out var kept))
			{
				return kept;
			}
			string fetched = null;
			MainThread.Run(() => fetched = o.name, evaluator?.Cancel ?? default);
			Names.AddOrUpdate(o, fetched);
			return fetched;
		}

		private static string Leaf(string path)
		{
			var slash = path.LastIndexOf('/');
			return slash < 0 ? path : path.Substring(slash + 1);
		}

		/// The name and graph of the shape linked into a node's port, found by walking up its geometry links: the
		/// first label met names it, the first Node Group met gives its graph (and its name, if nothing was labelled on
		/// the way), so Node Group "Barn" -&gt; Set Material -&gt; Instance is "Barn", made by the barn's graph. With neither,
		/// the node's type names it ("Cube") and the graph placing it made it.
		public static (string Name, GeometryGraph Source) ShapeOf(GraphEvaluator evaluator, int nodeId, string port)
		{
			var graph = evaluator?.Graph;
			if (graph == null)
			{
				return ("Copy", null);
			}
			string name = null, fallback = null;
			var link = graph.LinkTo(nodeId, port);
			for (var step = 0; link != null && step < 32; step++)
			{
				var data = graph.Node(link.fromNode);
				if (data == null)
				{
					break;
				}
				if (data.type == GroupInputNode.Path)
				{
					return (name ?? link.fromPort, graph);
				}
				var group = data.type == NodeGroupNode.Path ? data.GetDefault("Graph")?.obj as GeometryGraph : null;
				if (name == null && !string.IsNullOrEmpty(data.label))
				{
					name = data.label;
				}
				if (group != null)
				{
					return (name ?? group.Name, group);
				}
				// Unlabelled all the way, the shape is named for where the chain starts (Cube, not Set Color)
				var slash = data.type.LastIndexOf('/');
				fallback = slash < 0 ? data.type : data.type.Substring(slash + 1);

				// On up the first linked geometry input (Transform's Geometry, Set Material's, Join's first)
				var node = NodeRegistry.Create(data);
				LinkData next = null;
				if (node != null)
				{
					foreach (var input in node.Inputs)
					{
						if (input.Kind != ValueKind.Geometry)
						{
							continue;
						}
						next = graph.LinkTo(data.id, input.Name);
						if (next != null)
						{
							break;
						}
					}
				}

				link = next;
			}

			return (name ?? fallback ?? "Copy", graph);
		}
	}
}
