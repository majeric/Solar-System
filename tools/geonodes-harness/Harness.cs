using System;
using System.Collections.Generic;
using System.Linq;
using GeometryNodes;
using UnityEngine;

/// Helpers for tools/geonodes-harness.py scripts: run one node by its menu path outside Unity, and measure meshes.
/// Nodes come from NodeRegistry as in Unity (the harness references all the engine's modules, so every node type loads).
public static class Harness
{
	/// The game's nodes too, as its module registers them in Unity
	static Harness() => Heliopause.GeometryNodes.HeliopauseNodes.Register();

	/// A node by its menu path, made by the registry as in Unity
	public static GeoNode Create(string path, Action<NodeData> setup = null)
	{
		var data = new NodeData { type = path };
		setup?.Invoke(data);
		return NodeRegistry.Create(path, data) ?? throw new ArgumentException($"No node type '{path}'");
	}

	/// Runs a node with inputs by port name (Geometry, Field, or a plain value made a constant field) and settings
	/// by name; returns its outputs by port name. Unset inputs take the port's default.
	public static Dictionary<string, object> Run(string path, Dictionary<string, object> inputs = null, Dictionary<string, string> settings = null)
	{
		var node = Create(path, d => { if (settings != null) foreach (var kv in settings) d.SetSetting(kv.Key, kv.Value); });
		var ctx = new NodeContext(node, new GraphEvaluator());
		foreach (var port in node.Inputs)
		{
			object v = null;
			if (inputs != null && inputs.TryGetValue(port.Name, out var given))
			{
				v = given is Geometry || given is Field ? given : Field.Const(port.Kind, given);
				ctx.Connected[port.Name] = true;
			}

			ctx.InputValues[port.Name] = v ?? (port.Kind == ValueKind.Geometry ? Geometry.Empty : Field.Const(port.Kind, port.Default));
		}

		node.Run(ctx);
		return ctx.OutputValues;
	}

	/// One geometry output of a node
	public static Geometry Geo(string path, Dictionary<string, object> inputs = null, Dictionary<string, string> settings = null, string output = null)
	{
		var outs = Run(path, inputs, settings);
		if (output != null) return (Geometry)outs[output];
		return outs.Values.OfType<Geometry>().First();
	}

	public static Geometry Mesh(MeshData m) => new Geometry { Mesh = m };

	/// A box mesh of the given size centred at at, with a face colour
	public static MeshData Box(Vector3 size, Vector3 at, Color? colour = null)
	{
		var m = CubeNode.Box(size);
		for (var i = 0; i < m.PointCount; i++) m.Positions[i] += at;
		if (colour != null) m.FaceAttrs.Set("color", Enumerable.Repeat(colour.Value, m.FaceCount).ToArray());
		return m;
	}

	/// Signed volume (positive for a closed, outward-facing mesh)
	public static double Volume(MeshData m)
	{
		double v = 0;
		for (var f = 0; f < m.FaceCount; f++)
		{
			var a = m.Positions[m.Corner(f, 0)];
			for (var i = 1; i + 1 < m.FaceSize[f]; i++)
				v += Vector3.Dot(a, Vector3.Cross(m.Positions[m.Corner(f, i)], m.Positions[m.Corner(f, i + 1)])) / 6.0;
		}

		return v;
	}

	public static double Area(MeshData m)
	{
		double s = 0;
		for (var f = 0; f < m.FaceCount; f++) s += m.FaceArea(f);
		return s;
	}

	/// How many edges aren't shared by exactly two faces (0 for a closed mesh)
	public static int OpenEdges(MeshData m) => m.Edges().Count(kv => kv.Value.Count != 2);

	public static void Print(string label, Geometry g)
	{
		var m = g.Mesh;
		Console.WriteLine($"{label}: {g.Count(Domain.Point)} points, {g.Count(Domain.Face)} faces, {g.Count(Domain.Curve)} curves, {g.Count(Domain.Instance)} instances"
			+ (m != null && m.FaceCount > 0 ? $", area {Area(m):0.###}, volume {Volume(m):0.###}, open edges {OpenEdges(m)}" : ""));
	}
}
