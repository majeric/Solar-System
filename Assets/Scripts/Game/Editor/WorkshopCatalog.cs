using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// Lists the solar systems (scenes) in the project and the bodies in each, for the Planet Workshop. Scenes are read
/// as text so nothing has to be opened: a body is a CelestialBody whose child BodyPlaceholder names its settings.
/// Every body with settings is listed, a sun included if it has them (the large system's sun is a plain material
/// sphere, so it does not appear). Fair Weather never appears either: it is a ring habitat rather than a celestial
/// body, so there is nothing to put on the workshop's sphere.
public static class WorkshopCatalog
{
	private const string SceneFolder = "Assets/Scenes";
	private const string WorkshopFolder = "Assets/Celestial Body/Workshop";
	private const string WorkshopSystemName = "Workshop";
	// Scenes that aren't solar systems worth editing (LargerSolarSystem is an abandoned earlier attempt)
	private static readonly string[] Excluded = { "PlanetWorkshop", "LargerSolarSystem" };

	private class Doc
	{
		public string type;
		public string text;
	}

	public static List<PlanetWorkshop.SystemEntry> Scan()
	{
		List<PlanetWorkshop.SystemEntry> systems = new List<PlanetWorkshop.SystemEntry>();
		string bodyGuid = ScriptGuid<CelestialBody>();
		string placeholderGuid = ScriptGuid<BodyPlaceholder>();
		string ringsGuid = ScriptGuid<PlanetRings>();

		foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { SceneFolder }))
		{
			string path = AssetDatabase.GUIDToAssetPath(guid);
			string name = Path.GetFileNameWithoutExtension(path);
			if (System.Array.IndexOf(Excluded, name) >= 0)
			{
				continue;
			}

			PlanetWorkshop.SystemEntry system = new PlanetWorkshop.SystemEntry { name = name, scenePath = path };
			Dictionary<string, Doc> docs = Parse(File.ReadAllText(path));
			system.detail = SpawnerDetail(docs);

			// Transform relationships: game object -> transform, transform -> parent transform / game object
			Dictionary<string, string> transformOf = new Dictionary<string, string>();
			Dictionary<string, string> parentOf = new Dictionary<string, string>();
			Dictionary<string, string> objectOf = new Dictionary<string, string>();
			Dictionary<string, Vector3> positionOf = new Dictionary<string, Vector3>();
			foreach (KeyValuePair<string, Doc> pair in docs)
			{
				if (pair.Value.type == "4")
				{
					string go = Ref(pair.Value.text, "m_GameObject") ?? "";
					transformOf[go] = pair.Key;
					objectOf[pair.Key] = go;
					parentOf[pair.Key] = Ref(pair.Value.text, "m_Father") ?? "";
					positionOf[go] = Vec3(pair.Value.text, "m_LocalPosition");
				}
			}

			Dictionary<string, (string text, Vector3 position)> bodies = new Dictionary<string, (string text, Vector3 position)>();
			Dictionary<string, string> rings = new Dictionary<string, string>();
			List<string> placeholders = new List<string>();
			foreach (Doc doc in docs.Values)
			{
				if (doc.type != "114")
				{
					continue;
				}

				string script = Regex.Match(doc.text, @"m_Script: \{fileID: \d+, guid: (\w+)").Groups[1].Value;
				string go = Ref(doc.text, "m_GameObject") ?? "";
				if (script == bodyGuid)
				{
					bodies[go] = (doc.text, positionOf.TryGetValue(go, out Vector3 p) ? p : Vector3.zero);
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

			Vector3 sunPosition = Vector3.zero;
			foreach ((string text, Vector3 position) body in bodies.Values)
			{
				if (Field(body.text, "bodyType") == "2")
				{
					sunPosition = body.position;
				}
			}

			List<(PlanetWorkshop.BodyEntry entry, Vector3 position)> found = new List<(PlanetWorkshop.BodyEntry entry, Vector3 position)>();
			foreach (string placeholder in placeholders)
			{
				CelestialBodySettings settings = LoadRef<CelestialBodySettings>(placeholder, "bodySettings");
				string holderObject = Ref(placeholder, "m_GameObject") ?? "";
				string bodyObject = null;
				if (transformOf.TryGetValue(holderObject, out string holderTransform) && parentOf.TryGetValue(holderTransform, out string parent) && parent != null)
				{
					objectOf.TryGetValue(parent, out bodyObject);
				}

				if (!settings || bodyObject == null || !bodies.TryGetValue(bodyObject, out (string text, Vector3 position) bodyInfo))
				{
					continue;
				}

				PlanetWorkshop.BodyEntry entry = new PlanetWorkshop.BodyEntry
				{
					name = Field(bodyInfo.text, "bodyName"),
					settings = settings,
					radius = Float(Field(bodyInfo.text, "radius")),
					type = (CelestialBody.BodyType)int.Parse(Field(bodyInfo.text, "bodyType") ?? "0")
				};

				if (rings.TryGetValue(bodyObject, out string ringText))
				{
					entry.hasRings = true;
					entry.ringMaterial = LoadRef<Material>(ringText, "ringMaterial");
					Match minMax = Regex.Match(ringText, @"radiusMinMax: \{x: ([-\d.eE]+), y: ([-\d.eE]+)\}");
					entry.ringRadius = minMax.Success ? new Vector2(Float(minMax.Groups[1].Value), Float(minMax.Groups[2].Value)) : new Vector2(1.25f, 2.3f);
					entry.ringTilt = Float(Field(ringText, "tilt") ?? "27");
				}

				found.Add((entry, bodyInfo.position));
			}

			// Planets in order out from the sun, each followed by its moons (the moon's nearest planet). A sun with
			// settings sorts first, being the point the distances are measured from.
			List<(PlanetWorkshop.BodyEntry entry, Vector3 position)> planets = found.Where(f => f.entry.type != CelestialBody.BodyType.Moon).OrderBy(f => (f.position - sunPosition).sqrMagnitude).ToList();
			List<(PlanetWorkshop.BodyEntry entry, Vector3 position)> moons = found.Where(f => f.entry.type == CelestialBody.BodyType.Moon).ToList();
			foreach ((PlanetWorkshop.BodyEntry entry, Vector3 position) planet in planets)
			{
				system.bodies.Add(planet.entry);
				IEnumerable<(PlanetWorkshop.BodyEntry entry, Vector3 position)> own = moons.Where(m => planets.OrderBy(p => (p.position - m.position).sqrMagnitude).First().entry == planet.entry);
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

		AddWorkshopSystem(systems);
		return systems;
	}

	/// Settings made for the workshop itself (copies being tried out) belong to no scene, so the scan would never
	/// find them. They are listed as a system of their own, each after the scene body it was copied from (found by
	/// name) so the two can be compared, and they take that body's radius.
	private static void AddWorkshopSystem(List<PlanetWorkshop.SystemEntry> systems)
	{
		if (!AssetDatabase.IsValidFolder(WorkshopFolder))
		{
			return;
		}

		PlanetWorkshop.SystemEntry workshop = new PlanetWorkshop.SystemEntry { name = WorkshopSystemName, scenePath = "" };
		foreach (string guid in AssetDatabase.FindAssets("t:CelestialBodySettings", new[] { WorkshopFolder }))
		{
			CelestialBodySettings settings = AssetDatabase.LoadAssetAtPath<CelestialBodySettings>(AssetDatabase.GUIDToAssetPath(guid));
			if (!settings)
			{
				continue;
			}

			PlanetWorkshop.BodyEntry original = null;
			foreach (PlanetWorkshop.SystemEntry system in systems)
			{
				foreach (PlanetWorkshop.BodyEntry body in system.bodies)
				{
					if (settings.name.StartsWith(body.name) && (original == null || body.name.Length > original.name.Length))
					{
						original = body;
					}
				}
			}

			if (original != null && original.name != settings.name && !workshop.bodies.Any(b => b.settings == original.settings))
			{
				workshop.bodies.Add(original);
			}

			workshop.bodies.Add(new PlanetWorkshop.BodyEntry
			{
				name = settings.name,
				settings = settings,
				radius = original != null ? original.radius : 1000,
				type = original != null ? original.type : CelestialBody.BodyType.Planet
			});
		}

		if (workshop.bodies.Count > 0)
		{
			systems.Add(workshop);
		}
	}

	/// Names of the other bodies (in any system) that share this body's settings, shape, or shading assets
	public static List<string> SharedWith(List<PlanetWorkshop.SystemEntry> systems, PlanetWorkshop.BodyEntry entry)
	{
		List<string> result = new List<string>();
		foreach (PlanetWorkshop.SystemEntry system in systems)
		{
			foreach (PlanetWorkshop.BodyEntry other in system.bodies)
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

	private static readonly Dictionary<string, (System.DateTime written, SolarSystemSpawner.Detail detail)> details = new Dictionary<string, (System.DateTime, SolarSystemSpawner.Detail)>();

	[InitializeOnLoadMethod]
	private static void OfferDetail()
	{
		PlanetWorkshop.DetailOf = DetailOf;
	}

	/// How a scene builds its bodies' terrain, read from its file as it stands now (and kept until the file changes), so the
	/// workshop builds a body as its solar system does without a rescan
	public static SolarSystemSpawner.Detail DetailOf(string scenePath)
	{
		if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
		{
			return null;
		}
		System.DateTime written = File.GetLastWriteTimeUtc(scenePath);
		if (!details.TryGetValue(scenePath, out (System.DateTime written, SolarSystemSpawner.Detail detail) kept) || kept.written != written)
		{
			kept = (written, SpawnerDetail(Parse(File.ReadAllText(scenePath))));
			details[scenePath] = kept;
		}
		return kept.detail;
	}

	/// A scene's SolarSystemSpawner's settings from its text; not known where the scene has none. A field the scene's file
	/// leaves out takes the spawner's own default, as it does when the scene loads
	private static SolarSystemSpawner.Detail SpawnerDetail(Dictionary<string, Doc> docs)
	{
		SolarSystemSpawner.Detail detail = new SolarSystemSpawner.Detail();
		string spawnerGuid = ScriptGuid<SolarSystemSpawner>();
		foreach (Doc doc in docs.Values)
		{
			if (doc.type != "114" || spawnerGuid == null || !doc.text.Contains("guid: " + spawnerGuid))
			{
				continue;
			}
			string text = doc.text;
			detail.known = true;
			detail.resolution.lod0 = Int(Field(text, "lod0"), detail.resolution.lod0);
			detail.resolution.lod1 = Int(Field(text, "lod1"), detail.resolution.lod1);
			detail.resolution.lod2 = Int(Field(text, "lod2"), detail.resolution.lod2);
			detail.resolution.collider = Int(Field(text, "collider"), detail.resolution.collider);
			detail.scaleWithRadius = Int(Field(text, "scaleResolutionWithRadius"), 0) != 0;
			detail.referenceRadius = Field(text, "referenceRadius") != null ? Float(Field(text, "referenceRadius")) : detail.referenceRadius;
			detail.maxResolution = Int(Field(text, "maxResolution"), detail.maxResolution);
			detail.maxColliderResolution = Int(Field(text, "maxColliderResolution"), detail.maxColliderResolution);
			Match list = Regex.Match(text, @"^\s*colliderIsNearMesh:[ \t]*(\[\])?[ \t]*\r?\n((?:[ \t]*- [^\r\n]*\r?\n?)*)", RegexOptions.Multiline);
			if (list.Success)
			{
				List<string> names = new List<string>();
				foreach (Match item in Regex.Matches(list.Groups[2].Value, @"^[ \t]*- ([^\r\n]*)", RegexOptions.Multiline))
				{
					names.Add(item.Groups[1].Value.Trim());
				}
				detail.colliderIsNearMesh = names.ToArray();
			}
			break;
		}
		return detail;
	}

	private static int Int(string value, int otherwise)
	{
		return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : otherwise;
	}

	private static Dictionary<string, Doc> Parse(string text)
	{
		Dictionary<string, Doc> docs = new Dictionary<string, Doc>();
		MatchCollection matches = Regex.Matches(text, @"^--- !u!(\d+) &(-?\d+)[^\n]*\n", RegexOptions.Multiline);
		for (int i = 0; i < matches.Count; i++)
		{
			int start = matches[i].Index + matches[i].Length;
			int end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
			docs[matches[i].Groups[2].Value] = new Doc { type = matches[i].Groups[1].Value, text = text.Substring(start, end - start) };
		}

		return docs;
	}

	private static string Field(string text, string name)
	{
		Match match = Regex.Match(text, @"^\s*" + name + @": ([^\r\n]*)", RegexOptions.Multiline);
		return match.Success ? match.Groups[1].Value.Trim() : null;
	}

	private static string Ref(string text, string name)
	{
		Match match = Regex.Match(text, name + @": \{fileID: (-?\d+)");
		return match.Success ? match.Groups[1].Value : null;
	}

	private static T LoadRef<T>(string text, string name) where T : Object
	{
		Match match = Regex.Match(text, name + @": \{fileID: -?\d+, guid: (\w+)");
		return match.Success ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(match.Groups[1].Value)) : null;
	}

	private static Vector3 Vec3(string text, string name)
	{
		Match match = Regex.Match(text, name + @": \{x: ([-\d.eE]+), y: ([-\d.eE]+), z: ([-\d.eE]+)\}");
		return match.Success ? new Vector3(Float(match.Groups[1].Value), Float(match.Groups[2].Value), Float(match.Groups[3].Value)) : Vector3.zero;
	}

	private static float Float(string value)
	{
		return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float result) ? result : 0;
	}

	private static string ScriptGuid<T>() where T : MonoBehaviour
	{
		foreach (string guid in AssetDatabase.FindAssets(typeof(T).Name + " t:MonoScript"))
		{
			MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
			if (script && script.GetClass() == typeof(T))
			{
				return guid;
			}
		}

		return null;
	}
}
