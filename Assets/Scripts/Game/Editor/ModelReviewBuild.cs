using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Ada3D.Features.GeometryNodes;
using UnityEngine;

/// Builds a model for the Model Review from its document, with the values Majeric or an agent has given its
/// properties (the graph's own inputs: a width, a seed, a colour), and says what properties it has. One place, so the
/// window, the checks an agent runs and a comment's copy all build a model the same way. A value is kept as words
/// (ModelReviewInput), so the state's file reads plainly and an agent can write one: "3.5", "4", "true", "#rrggbbaa",
/// "x,y,z"
public static class ModelReviewBuild
{
	/// One property of a model: its kind (Float, Int, Bool, Color or Vector), the value its author left and its range
	public sealed class Input
	{
		public string Name, Type, Description;
		public object Default;
		public float? Min, Max;
	}

	public sealed class Result
	{
		public readonly List<(string Name, Ada3DBake.Baked Baked)> Built = new List<(string, Ada3DBake.Baked)>();
		public readonly List<Input> Inputs = new List<Input>();
		/// The curves, regions and paths the game hands the model as it builds a place, which nothing here can give it
		public readonly List<string> Geometry = new List<string>();
		public string Report = "", Problems = "";
		/// Whether the model was given the state's curve to follow, and its plot to stand on
		public bool FollowsCurve, OnPlot;
	}

	/// The geometry inputs a curve and a plot can be given to
	private const string CurveInput = "Curve", RegionInput = "Region";

	/// Every object of the document that carries a graph, built with the state's values where it has a property of that
	/// name, and following the state's curve where it takes one
	public static Result Build(string documentPath, ModelReviewState state)
	{
		List<ModelReviewInput> given = state.inputs;
		string json = File.ReadAllText(documentPath);
		Result result = new Result();
		StringBuilder report = new StringBuilder(), problems = new StringBuilder();
		foreach (string name in Ada3DBake.ObjectsWithGraphs(json))
		{
			string asset = Ada3DDocumentGraph.ToGraphAsset(json, name, out string why);
			if (asset == null)
			{
				problems.AppendLine($"{name}: {why}");
				continue;
			}

			List<(string, object)> values = new List<(string, object)>();
			foreach (GraphInput input in GraphAsset.Read(asset).Runner().Inputs)
			{
				if (!result.Inputs.Exists(i => i.Name == input.Name))
				{
					result.Inputs.Add(new Input { Name = input.Name, Type = input.Type, Default = FromEngine(input.Value), Min = input.Min, Max = input.Max, Description = input.Description });
				}

				ModelReviewInput set = given?.Find(g => g.name == input.Name);
				object value = set == null ? null : Parse(input.Type, set.value);
				if (value != null)
				{
					values.Add((input.Name, value));
				}
				else if (set != null)
				{
					problems.AppendLine($"{name}: '{set.value}' is no value for {input.Name} ({input.Type}); built with its own");
				}
			}

			foreach (string geometry in GeometryInputs(asset))
			{
				if (geometry == CurveInput && state.curve)
				{
					asset = GiveCurve(asset, CurveInput, ModelReviewTerrain.Curve(state), false);
					result.FollowsCurve = true;
				}
				else if (geometry == RegionInput && state.plot)
				{
					asset = GiveCurve(asset, RegionInput, ModelReviewTerrain.Plot(state), true);
					result.OnPlot = true;
				}
				else if (!result.Geometry.Contains(geometry))
				{
					result.Geometry.Add(geometry);
				}
			}

			Ada3DBake.Baked baked = Ada3DBake.Run(asset, values);
			if (baked.Triangles == 0)
			{
				problems.AppendLine($"{name}: {baked.Problem ?? "the graph made no mesh"}");
				continue;
			}

			result.Built.Add((name, baked));
			report.AppendLine($"{name}: {Ada3DBake.Describe(baked)}");
			if (baked.Problem != null)
			{
				problems.AppendLine($"{name}: the graph reported: {baked.Problem}");
			}
		}

		result.Report = report.ToString().TrimEnd();
		result.Problems = problems.ToString().TrimEnd();
		return result;
	}

	/// The engine's value in Unity's types: a colour and a vector come from it as System.Numerics'
	private static object FromEngine(object value)
	{
		switch (value)
		{
			case System.Numerics.Vector4 c:
				return new Color(c.X, c.Y, c.Z, c.W);
			case System.Numerics.Vector3 v:
				return new Vector3(v.X, v.Y, v.Z);
			default:
				return value;
		}
	}

	/// A copy of the graph asset with a curve through the points in place of what its geometry input of that name is
	/// given: the Ada3D runner takes no geometry from outside, so a Curve From Points node is added to the copy and
	/// every link from the Group Input's port is moved to it (as Ada3DDocumentGraph cuts a copy into parts). The points
	/// are in Unity's frame, as the graph's own numbers are
	private static string GiveCurve(string assetJson, string input, List<Vector3> points, bool closed)
	{
		JsonNode asset = JsonNode.Parse(assetJson);
		if (asset?["settings"]?["graph"] is not JsonObject graph || graph["nodes"] is not JsonArray nodes || graph["links"] is not JsonArray links)
		{
			return assetJson;
		}

		HashSet<string> groupInputs = new HashSet<string>();
		int highest = 0;
		foreach (JsonNode node in nodes)
		{
			string id = (string)node?["id"] ?? "";
			if ((string)node?["kind"] == "Group/Group Input")
			{
				groupInputs.Add(id);
			}

			if (id.Length > 1 && int.TryParse(id.Substring(1), out int number))
			{
				highest = Mathf.Max(highest, number);
			}
		}

		int next = Mathf.Max(highest + 1, graph["nextId"]?.GetValue<int>() ?? 0);
		string curve = "n" + next;
		JsonArray list = new JsonArray();
		foreach (Vector3 point in points)
		{
			list.Add(new JsonObject { ["X"] = point.x, ["Y"] = point.y, ["Z"] = point.z });
		}

		bool any = false;
		foreach (JsonNode link in links)
		{
			if ((string)link?["from"]?["port"] == input && groupInputs.Contains((string)link["from"]["node"] ?? ""))
			{
				link["from"] = new JsonObject { ["node"] = curve, ["port"] = "Curve" };
				any = true;
			}
		}

		if (!any)
		{
			return assetJson;
		}

		nodes.Add(new JsonObject
		{
			["id"] = curve,
			["kind"] = "Curve/Curve From Points",
			["x"] = -300,
			["y"] = 0,
			["values"] = new JsonObject { ["Cyclic"] = closed, ["Points"] = list }
		});
		graph["nextId"] = next + 1;
		return asset.ToJsonString();
	}

	/// The names of the graph's inputs that are geometry, bar the object's own mesh
	private static List<string> GeometryInputs(string assetJson)
	{
		List<string> names = new List<string>();
		if (JsonNode.Parse(assetJson)?["settings"]?["graph"]?["nodes"] is not JsonArray nodes)
		{
			return names;
		}

		foreach (JsonNode node in nodes)
		{
			if ((string)node?["kind"] != "Group/Group Input" || node["values"]?["Interface"]?["Parameters"] is not JsonArray parameters)
			{
				continue;
			}

			foreach (JsonNode parameter in parameters)
			{
				string name = (string)parameter?["Name"];
				if ((string)parameter?["Type"] == "Geometry" && !string.IsNullOrEmpty(name) && name != "Geometry")
				{
					names.Add(name);
				}
			}
		}

		return names;
	}

	/// A value as the words the state's file keeps
	public static string Text(object value)
	{
		switch (value)
		{
			case float f:
				return f.ToString("R", CultureInfo.InvariantCulture);
			case int i:
				return i.ToString(CultureInfo.InvariantCulture);
			case bool b:
				return b ? "true" : "false";
			case Color c:
				return "#" + ColorUtility.ToHtmlStringRGBA(c);
			case Vector3 v:
				return string.Format(CultureInfo.InvariantCulture, "{0:R},{1:R},{2:R}", v.x, v.y, v.z);
			default:
				return "";
		}
	}

	/// The words back as a value of the property's kind; null when they are none, or the kind is one not changed here
	public static object Parse(string type, string text)
	{
		text = (text ?? "").Trim();
		switch (type)
		{
			case "Float":
				if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
				{
					return f;
				}

				return null;
			case "Int":
				if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float whole))
				{
					return Mathf.RoundToInt(whole);
				}

				return null;
			case "Bool":
				if (text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}

				if (text == "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}

				return null;
			case "Color":
				if (ColorUtility.TryParseHtmlString(text, out Color c))
				{
					return c;
				}

				return null;
			case "Vector":
				string[] parts = text.Split(',');
				if (parts.Length == 3 && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
					&& float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
					&& float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
				{
					return new Vector3(x, y, z);
				}

				return null;
			default:
				return null;
		}
	}
}
