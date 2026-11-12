using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

/// Reads an object's Geometry Nodes graph straight out of an Ada3D document (.ada3d) as the graph asset (.ada3dgraph) the
/// Ada3D engine runs, so a model Majeric saves in Ada3D can be rebuilt in the game without exporting it by hand. The
/// asset carries what Ada3D's own export would: the modifier's settings untouched, the object's own mesh, its material
/// slots and the document's materials. It also cuts copies of a graph down to some of its parts (the pieces joined at
/// the end of the graph, or inside one node group), so a builder can bake the parts that move apart from the rest.
/// No Unity types here: it is plain JSON work, run from the builders.
public static class Ada3DDocumentGraph
{
	/// The graph asset for the named object of a document; null, with the reason, when it has no graph to give
	public static string ToGraphAsset(string documentJson, string objectName, out string problem)
	{
		problem = null;
		JsonNode document = JsonNode.Parse(documentJson);
		JsonObject found = Find(document?["scene"]?["rootNodes"] as JsonArray, objectName);
		if (found == null)
		{
			problem = $"no object called '{objectName}' in the document";
			return null;
		}

		JsonArray modifiers = found["modifiers"] as JsonArray;
		if (modifiers == null || modifiers.Count != 1 || (string)modifiers[0]?["kind"] != "nodes")
		{
			problem = $"'{objectName}' must carry exactly one Geometry Nodes modifier, as Ada3D's export asks";
			return null;
		}

		JsonObject asset = new JsonObject
		{
			["kind"] = "ada3d-graph",
			["format"] = 1,
			["name"] = objectName,
			["objectId"] = (string)found["id"] ?? "",
			["settings"] = modifiers[0]["settings"]?.DeepClone()
		};

		// The object's own mesh (what Group Input's Geometry gives) and its slots, in slot order
		string meshId = (string)found["meshId"];
		JsonNode mesh = meshId == null ? null : document["meshes"]?[meshId];
		asset["input"] = mesh?["topology"]?.DeepClone();
		asset["materialSlots"] = mesh?["materialSlots"]?.DeepClone() ?? new JsonArray();

		// Every material of the document, as GraphAssetMaterial carries it (Set Material by Name finds its own)
		JsonArray materials = new JsonArray();
		if (document["materials"] is JsonObject all)
		{
			foreach (KeyValuePair<string, JsonNode> pair in all)
			{
				JsonNode m = pair.Value;
				materials.Add(new JsonObject
				{
					["id"] = (string)m["id"],
					["name"] = (string)m["name"],
					["color"] = new JsonArray(F(m["baseColor"]?["x"]), F(m["baseColor"]?["y"]), F(m["baseColor"]?["z"]), F(m["opacity"], 1)),
					["metallic"] = F(m["metallic"]),
					["roughness"] = F(m["roughness"], 0.5f),
					["emissive"] = new JsonArray(F(m["emissiveColor"]?["x"]), F(m["emissiveColor"]?["y"]), F(m["emissiveColor"]?["z"]))
				});
			}
		}
		asset["materials"] = materials;
		asset["meshes"] = new JsonObject();
		asset["objects"] = new JsonArray();
		return asset.ToJsonString();
	}

	/// The labels of the parts joined at the end of the graph (Body, Wings, Engines...), in the graph's order
	public static List<string> TopParts(string assetJson)
	{
		JsonObject graph = Graph(JsonNode.Parse(assetJson));
		List<string> parts = new List<string>();
		string join = FinalJoin(graph);
		foreach (JsonNode link in Links(graph))
		{
			if ((string)link["to"]["node"] == join)
			{
				parts.Add(LabelOf(graph, (string)link["from"]["node"]));
			}
		}
		return parts;
	}

	/// The label of the part at the end of the graph that takes the named graph input (the Rear Hatch, for Ramp Open)
	public static string PartTaking(string assetJson, string input)
	{
		JsonObject graph = Graph(JsonNode.Parse(assetJson));
		string node = Taking(graph, input);
		return node == null ? null : LabelOf(graph, node);
	}

	/// A copy of the graph keeping, of the parts joined at its end, only those labelled in keep (null keeps them all);
	/// and inside the part that takes the graph input groupInput, of the pieces joined at that group's end, only those
	/// that keepPiece passes, told which of the group's inputs each piece reads (null keeps them all)
	public static string Cut(string assetJson, ICollection<string> keep, string groupInput, System.Func<HashSet<string>, bool> keepPiece)
	{
		JsonNode asset = JsonNode.Parse(assetJson);
		JsonObject graph = Graph(asset);
		if (keep != null)
		{
			string join = FinalJoin(graph);
			Drop(graph, link => (string)link["to"]["node"] == join && !keep.Contains(LabelOf(graph, (string)link["from"]["node"])));
		}

		if (groupInput != null && keepPiece != null)
		{
			string groupNode = Taking(graph, groupInput);
			string key = groupNode == null ? null : (string)NodeById(graph, groupNode)?["values"]?["Graph"]?["Group"];
			JsonObject inner = key == null ? null : asset["settings"]?["groups"]?[key]?["graph"] as JsonObject;
			if (inner == null)
			{
				throw new System.InvalidOperationException($"no node group takes the input '{groupInput}'");
			}

			string join = FinalJoin(inner);
			Drop(inner, link => (string)link["to"]["node"] == join && !keepPiece(InputsRead(inner, (string)link["from"]["node"])));
		}
		return asset.ToJsonString();
	}

	private static JsonObject Find(JsonArray nodes, string name)
	{
		if (nodes == null)
		{
			return null;
		}
		foreach (JsonNode node in nodes)
		{
			if (node is JsonObject o)
			{
				if ((string)o["name"] == name)
				{
					return o;
				}
				JsonObject child = Find(o["children"] as JsonArray, name);
				if (child != null)
				{
					return child;
				}
			}
		}
		return null;
	}

	private static float F(JsonNode value, float fallback = 0)
	{
		return value == null ? fallback : value.GetValue<float>();
	}

	private static JsonObject Graph(JsonNode asset)
	{
		return asset?["settings"]?["graph"] as JsonObject ?? throw new System.InvalidOperationException("the asset has no graph");
	}

	private static IEnumerable<JsonNode> Links(JsonObject graph)
	{
		return graph["links"] as JsonArray ?? new JsonArray();
	}

	private static JsonObject NodeById(JsonObject graph, string id)
	{
		foreach (JsonNode node in graph["nodes"] as JsonArray ?? new JsonArray())
		{
			if ((string)node["id"] == id)
			{
				return node as JsonObject;
			}
		}
		return null;
	}

	private static string LabelOf(JsonObject graph, string id)
	{
		JsonObject node = NodeById(graph, id);
		return (string)node?["label"] ?? id;
	}

	private static string KindOf(JsonObject graph, string id)
	{
		return (string)NodeById(graph, id)?["kind"];
	}

	/// The Join Geometry nearest the Group Output, followed back along the geometry it is given
	private static string FinalJoin(JsonObject graph)
	{
		string at = null;
		foreach (JsonNode node in graph["nodes"] as JsonArray ?? new JsonArray())
		{
			if ((string)node["kind"] == "Group/Group Output")
			{
				at = (string)node["id"];
			}
		}

		for (int step = 0; at != null && step < 64; step++)
		{
			if (KindOf(graph, at) == "Geometry/Join Geometry")
			{
				return at;
			}
			string next = null;
			foreach (JsonNode link in Links(graph))
			{
				if ((string)link["to"]["node"] == at && (string)link["to"]["port"] == "Geometry")
				{
					next = (string)link["from"]["node"];
				}
			}
			at = next;
		}
		throw new System.InvalidOperationException("no Join Geometry feeds the graph's output");
	}

	/// The node fed straight from the Group Input's port of that name
	private static string Taking(JsonObject graph, string input)
	{
		foreach (JsonNode link in Links(graph))
		{
			if ((string)link["from"]["port"] == input && KindOf(graph, (string)link["from"]["node"]) == "Group/Group Input")
			{
				return (string)link["to"]["node"];
			}
		}
		return null;
	}

	/// The Group Input ports a node reads, however far back
	private static HashSet<string> InputsRead(JsonObject graph, string from)
	{
		HashSet<string> ports = new HashSet<string>();
		HashSet<string> seen = new HashSet<string>();
		Stack<string> open = new Stack<string>();
		open.Push(from);
		while (open.Count > 0)
		{
			string at = open.Pop();
			if (!seen.Add(at))
			{
				continue;
			}
			foreach (JsonNode link in Links(graph))
			{
				if ((string)link["to"]["node"] != at)
				{
					continue;
				}
				string source = (string)link["from"]["node"];
				if (KindOf(graph, source) == "Group/Group Input")
				{
					ports.Add((string)link["from"]["port"]);
				}
				else
				{
					open.Push(source);
				}
			}
		}
		return ports;
	}

	private static void Drop(JsonObject graph, System.Func<JsonNode, bool> drop)
	{
		JsonArray links = graph["links"] as JsonArray;
		for (int i = links.Count - 1; i >= 0; i--)
		{
			if (drop(links[i]))
			{
				links.RemoveAt(i);
			}
		}
	}
}
