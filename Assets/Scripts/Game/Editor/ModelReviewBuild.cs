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
	}

	/// Every object of the document that carries a graph, built with the values given where it has a property of that name
	public static Result Build(string documentPath, List<ModelReviewInput> given)
	{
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
				if (!result.Geometry.Contains(geometry))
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
