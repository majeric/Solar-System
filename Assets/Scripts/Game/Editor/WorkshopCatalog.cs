using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// Lists the solar systems (scenes) in the project and the bodies in each, for the Planet Workshop. Scenes are read
/// as text so nothing has to be opened: a body is a CelestialBody whose child BodyPlaceholder names its settings.
public static class WorkshopCatalog
{
	private const string SceneFolder = "Assets/Scenes";
	// Scenes that aren't solar systems worth editing (LargerSolarSystem is an abandoned earlier attempt)
	private static readonly string[] Excluded = { "PlanetWorkshop", "LargerSolarSystem" };

	private class Doc
	{
		public string type;
		public string text;
	}

	public static List<PlanetWorkshop.SystemEntry> Scan()
	{
		var systems = new List<PlanetWorkshop.SystemEntry>();
		var bodyGuid = ScriptGuid<CelestialBody>();
		var placeholderGuid = ScriptGuid<BodyPlaceholder>();
		var ringsGuid = ScriptGuid<PlanetRings>();

		foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { SceneFolder }))
		{
			var path = AssetDatabase.GUIDToAssetPath(guid);
			var name = Path.GetFileNameWithoutExtension(path);
			if (System.Array.IndexOf(Excluded, name) >= 0)
			{
				continue;
			}

			var system = new PlanetWorkshop.SystemEntry { name = name, scenePath = path };
			var docs = Parse(File.ReadAllText(path));

			// Transform relationships: game object -> transform, transform -> parent transform / game object
			var transformOf = new Dictionary<string, string>();
			var parentOf = new Dictionary<string, string>();
			var objectOf = new Dictionary<string, string>();
			var positionOf = new Dictionary<string, Vector3>();
			foreach (var pair in docs)
			{
				if (pair.Value.type == "4")
				{
					var go = Ref(pair.Value.text, "m_GameObject") ?? "";
					transformOf[go] = pair.Key;
					objectOf[pair.Key] = go;
					parentOf[pair.Key] = Ref(pair.Value.text, "m_Father") ?? "";
					positionOf[go] = Vec3(pair.Value.text, "m_LocalPosition");
				}
			}

			var bodies = new Dictionary<string, (string text, Vector3 position)>();
			var rings = new Dictionary<string, string>();
			var placeholders = new List<string>();
			foreach (var doc in docs.Values)
			{
				if (doc.type != "114")
				{
					continue;
				}

				var script = Regex.Match(doc.text, @"m_Script: \{fileID: \d+, guid: (\w+)").Groups[1].Value;
				var go = Ref(doc.text, "m_GameObject") ?? "";
				if (script == bodyGuid)
				{
					bodies[go] = (doc.text, positionOf.TryGetValue(go, out var p) ? p : Vector3.zero);
				}
				else if (script == ringsGuid)
				{
					rings[go] = doc.text;
				}
				else if (script == placeholderGuid)
				{
					placeholders.Add(doc.text);
				}
			}

			var sunPosition = Vector3.zero;
			foreach (var body in bodies.Values)
			{
				if (Field(body.text, "bodyType") == "2")
				{
					sunPosition = body.position;
				}
			}

			var found = new List<(PlanetWorkshop.BodyEntry entry, Vector3 position)>();
			foreach (var placeholder in placeholders)
			{
				var settings = LoadRef<CelestialBodySettings>(placeholder, "bodySettings");
				var holderObject = Ref(placeholder, "m_GameObject") ?? "";
				string bodyObject = null;
				if (transformOf.TryGetValue(holderObject, out var holderTransform) && parentOf.TryGetValue(holderTransform, out var parent) && parent != null)
				{
					objectOf.TryGetValue(parent, out bodyObject);
				}

				if (!settings || bodyObject == null || !bodies.TryGetValue(bodyObject, out var bodyInfo))
				{
					continue;
				}

				var entry = new PlanetWorkshop.BodyEntry
				{
					name = Field(bodyInfo.text, "bodyName"),
					settings = settings,
					radius = Float(Field(bodyInfo.text, "radius")),
					type = (CelestialBody.BodyType)int.Parse(Field(bodyInfo.text, "bodyType") ?? "0")
				};
				if (entry.type == CelestialBody.BodyType.Sun)
				{
					continue;
				}

				if (rings.TryGetValue(bodyObject, out var ringText))
				{
					entry.hasRings = true;
					entry.ringMaterial = LoadRef<Material>(ringText, "ringMaterial");
					var minMax = Regex.Match(ringText, @"radiusMinMax: \{x: ([-\d.eE]+), y: ([-\d.eE]+)\}");
					entry.ringRadius = minMax.Success ? new Vector2(Float(minMax.Groups[1].Value), Float(minMax.Groups[2].Value)) : new Vector2(1.25f, 2.3f);
					entry.ringTilt = Float(Field(ringText, "tilt") ?? "27");
				}

				found.Add((entry, bodyInfo.position));
			}

			// Planets in order out from the sun, each followed by its moons (the moon's nearest planet)
			var planets = found.Where(f => f.entry.type != CelestialBody.BodyType.Moon).OrderBy(f => (f.position - sunPosition).sqrMagnitude).ToList();
			var moons = found.Where(f => f.entry.type == CelestialBody.BodyType.Moon).ToList();
			foreach (var planet in planets)
			{
				system.bodies.Add(planet.entry);
				var own = moons.Where(m => planets.OrderBy(p => (p.position - m.position).sqrMagnitude).First().entry == planet.entry);
				system.bodies.AddRange(own.OrderBy(m => (m.position - planet.position).sqrMagnitude).Select(m => m.entry));
			}

			if (planets.Count == 0)
			{
				system.bodies.AddRange(moons.Select(m => m.entry));
			}

			if (system.bodies.Count > 0)
			{
				systems.Add(system);
			}
		}

		return systems;
	}

	/// Names of the other bodies (in any system) that share this body's settings, shape, or shading assets
	public static List<string> SharedWith(List<PlanetWorkshop.SystemEntry> systems, PlanetWorkshop.BodyEntry entry)
	{
		var result = new List<string>();
		foreach (var system in systems)
		{
			foreach (var other in system.bodies)
			{
				if (other == entry || !other.settings || !entry.settings)
				{
					continue;
				}

				if (other.settings == entry.settings || other.settings.shape == entry.settings.shape || other.settings.shading == entry.settings.shading)
				{
					result.Add($"{other.name} ({system.name})");
				}
			}
		}

		return result;
	}

	private static Dictionary<string, Doc> Parse(string text)
	{
		var docs = new Dictionary<string, Doc>();
		var matches = Regex.Matches(text, @"^--- !u!(\d+) &(-?\d+)[^\n]*\n", RegexOptions.Multiline);
		for (var i = 0; i < matches.Count; i++)
		{
			var start = matches[i].Index + matches[i].Length;
			var end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
			docs[matches[i].Groups[2].Value] = new Doc { type = matches[i].Groups[1].Value, text = text.Substring(start, end - start) };
		}

		return docs;
	}

	private static string Field(string text, string name)
	{
		var match = Regex.Match(text, @"^\s*" + name + @": ([^\r\n]*)", RegexOptions.Multiline);
		return match.Success ? match.Groups[1].Value.Trim() : null;
	}

	private static string Ref(string text, string name)
	{
		var match = Regex.Match(text, name + @": \{fileID: (-?\d+)");
		return match.Success ? match.Groups[1].Value : null;
	}

	private static T LoadRef<T>(string text, string name) where T : Object
	{
		var match = Regex.Match(text, name + @": \{fileID: -?\d+, guid: (\w+)");
		return match.Success ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(match.Groups[1].Value)) : null;
	}

	private static Vector3 Vec3(string text, string name)
	{
		var match = Regex.Match(text, name + @": \{x: ([-\d.eE]+), y: ([-\d.eE]+), z: ([-\d.eE]+)\}");
		return match.Success ? new Vector3(Float(match.Groups[1].Value), Float(match.Groups[2].Value), Float(match.Groups[3].Value)) : Vector3.zero;
	}

	private static float Float(string value)
	{
		return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : 0;
	}

	private static string ScriptGuid<T>() where T : MonoBehaviour
	{
		foreach (var guid in AssetDatabase.FindAssets(typeof(T).Name + " t:MonoScript"))
		{
			var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
			if (script && script.GetClass() == typeof(T))
			{
				return guid;
			}
		}

		return null;
	}
}
