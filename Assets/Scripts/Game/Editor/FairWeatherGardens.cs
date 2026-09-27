using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

/// Plants Fair Weather's trees from the CC0 nature packs: woods, copses, orchards, avenues, willow walks, tree circles,
/// pinewoods and a palm lido, laid out along the ring from a hand-written list (not scattered), with open lawns between.
/// Everything goes under a "Gardens" object in the Fair Weather prefab and is rebuilt from scratch each run, so the
/// list below is the place to change the layout. Seeded, so the same list gives the same gardens.
///
/// Positions are on the ring floor: an angle round the ring in degrees, and an axial offset in metres from the canal
/// (+ one bank, - the other). The floor is 1500 m from the spin axis, so one degree is about 26 m of lawn.
public static class FairWeatherGardens
{
	private const string PrefabPath = "Assets/Prefabs/Fair Weather.prefab";
	private const string MaterialFolder = "Assets/Graphics/Materials/Gardens";
	private const float FloorRadius = 1500;
	private const int Facets = 96;           // the floor is flat facets, like the Blender build (build_elysium.py)
	private const float LawnInner = 42;      // the paths end at 40 m from the canal's centre line
	private const float LawnOuter = 192;     // the walls stand at 200 m
	private const float LampOffset = 46;     // StreetLamps: one each 1.875 degrees, alternating banks
	private const int LampCount = 192;
	private const float PadAngle = 180, PadAxial = -100, PadClearance = 80;

	// ------------------------------------------------------------------------------------------------ species

	private class Species
	{
		public string Name;
		public string[] Models;
		public Vector2 Height;       // metres
		public float TrunkRadius;    // as a fraction of the height
		public float Spacing;        // closest another tree may stand, metres
		public List<GameObject> Prefabs;
	}

	private static readonly string Nature = "Assets/CC0Assets/FBX/";
	private static readonly string Crops = "Assets/CC0Assets/Nature Crops Pack - Jan 2020/FBX/";

	private static Species[] _species;

	private static Species[] AllSpecies => _species ??= new[]
	{
		S("Common", Nature, "CommonTree_{0}", 5, 10, 14, 0.035f, 8),
		S("CommonAutumn", Nature, "CommonTree_Autumn_{0}", 5, 10, 14, 0.035f, 8),
		S("Birch", Nature, "BirchTree_{0}", 5, 12, 17, 0.022f, 6),
		S("BirchAutumn", Nature, "BirchTree_Autumn_{0}", 5, 12, 17, 0.022f, 6),
		S("Pine", Nature, "PineTree_{0}", 5, 13, 20, 0.03f, 7),
		S("Willow", Nature, "Willow_{0}", 5, 9, 13, 0.045f, 10),
		S("Palm", Nature, "PalmTree_{0}", 4, 9, 14, 0.025f, 7),
		S("Apple", Crops, "Apple_4", 1, 5, 7, 0.04f, 5),
		S("Orange", Crops, "Orange_4", 1, 5, 7, 0.04f, 5),
	};

	private static Species S(string name, string folder, string pattern, int variants, float minH, float maxH, float trunk, float spacing)
	{
		var models = new string[variants];
		for (var i = 0; i < variants; i++)
		{
			models[i] = folder + string.Format(pattern, i + 1) + ".fbx";
		}

		return new Species { Name = name, Models = models, Height = new Vector2(minH, maxH), TrunkRadius = trunk, Spacing = spacing };
	}

	private static Species Sp(string name) => Array.Find(AllSpecies, s => s.Name == name);

	/// A species picked by weight, e.g. Mix("Common", 3, "Birch", 1)
	private static Func<Random, Species> Mix(params object[] weighted)
	{
		var list = new List<(Species, float)>();
		for (var i = 0; i < weighted.Length; i += 2)
		{
			list.Add((Sp((string)weighted[i]), Convert.ToSingle(weighted[i + 1])));
		}

		return rng =>
		{
			var total = 0f;
			foreach (var (_, w) in list) total += w;
			var pick = (float)rng.NextDouble() * total;
			foreach (var (s, w) in list)
			{
				if ((pick -= w) <= 0) return s;
			}

			return list[^1].Item1;
		};
	}

	// ------------------------------------------------------------------------------------------------ the layout

	private static void Layout(Planter p)
	{
		// 0-30: birch park
		p.Wood("Birch Park", 8, 110, 45, 40, 34, Mix("Birch", 4, "Common", 1));
		p.Copse("Two Birch Copse", 22, -80, 12, 7, Mix("Birch", 1));
		p.WillowWalk("Willow Walk (Birch Park)", 1, 16, -54);

		// 30-60: orchards
		p.Orchard("Apple Orchard", 40, 95, 6, 9, 9, Sp("Apple"));
		p.Orchard("Orange Grove", 52, -120, 5, 7, 9, Sp("Orange"));
		p.Copse("Pine Knot", 57, 165, 14, 8, Mix("Pine", 1));

		// 60-90: pinewood along both walls
		p.Wood("North Pinewood", 71, 168, 190, 22, 55, Mix("Pine", 5, "Birch", 1));
		p.Wood("South Pinewood", 76, -165, 150, 24, 40, Mix("Pine", 1));
		p.Copse("Lone Oaks", 84, 70, 10, 4, Mix("Common", 1));

		// 90-120: formal garden
		p.Circle("Birch Circle", 101, 105, 22, 12, Sp("Birch"), Sp("Willow"));
		p.Avenue("Canal Avenue (North)", 92, 118, 58, 16, Mix("Common", 1));
		p.Copse("Garden Copse", 110, -72, 14, 9, Mix("Common", 2, "CommonAutumn", 1));

		// 120-150: willow water
		p.WillowWalk("Willow Walk (North)", 122, 147, 54);
		p.WillowWalk("Willow Walk (South)", 124, 146, -54);
		p.Wood("Hollow Wood", 136, -130, 60, 45, 45, Mix("Common", 3, "Birch", 2, "CommonAutumn", 1));

		// 150-180: open lawns before the landing pad, with a palm lido
		p.Copse("Pad Copse", 157, 125, 13, 7, Mix("Common", 1, "Birch", 1));
		p.Copse("Palm Lido", 171, 66, 14, 8, Mix("Palm", 1));

		// 180-210: autumn copse and a birch wood past the pad
		p.Copse("Autumn Copse", 189, 140, 16, 11, Mix("CommonAutumn", 2, "BirchAutumn", 1));
		p.Wood("Silver Wood", 201, -135, 50, 40, 30, Mix("Birch", 3, "BirchAutumn", 1));

		// 210-240: the big wood
		p.Wood("The Big Wood", 223, 118, 150, 58, 95, Mix("Common", 4, "Birch", 2, "Pine", 1, "CommonAutumn", 1));
		p.Copse("Bankside Copse", 226, -62, 12, 6, Mix("Common", 1, "Willow", 1));
		p.Copse("Wall Pines", 236, -172, 14, 9, Mix("Pine", 1));

		// 240-270: second orchard, a birch avenue and a palm circle
		p.Orchard("Old Apple Orchard", 251, -100, 7, 8, 9, Sp("Apple"));
		p.Avenue("Canal Avenue (Birch)", 242, 266, 58, 14, Mix("Birch", 1));
		p.Circle("Palm Circle", 261, 132, 18, 9, Sp("Palm"), Sp("Palm"));

		// 270-300: south pinewood, a willow walk and an autumn birch copse
		p.Wood("Wall Pinewood (South)", 283, -170, 170, 20, 45, Mix("Pine", 1));
		p.WillowWalk("Willow Walk (Mill)", 271, 290, 54);
		p.Copse("Gold Birches", 296, 150, 14, 9, Mix("BirchAutumn", 1));

		// 300-330: mixed wood and a copse
		p.Wood("Longmeadow Wood", 311, -110, 70, 45, 50, Mix("Common", 3, "Birch", 1, "Pine", 1));
		p.Copse("Meadow Copse", 323, 90, 12, 7, Mix("Common", 1));

		// 330-360: orange grove, a birch copse by the wall and a palm lido by the canal
		p.Orchard("Orange Grove (North)", 336, 112, 5, 8, 9, Sp("Orange"));
		p.Copse("Wall Birches", 350, 168, 14, 8, Mix("Birch", 1));
		p.Copse("South Lido Palms", 341, -62, 13, 7, Mix("Palm", 1));
	}

	// ------------------------------------------------------------------------------------------------ planting

	[MenuItem("Tools/Fair Weather/Plant Gardens")]
	public static void Plant()
	{
		PrepareSpecies();
		var root = PrefabUtility.LoadPrefabContents(PrefabPath);
		using var measuring = new TerrainProbe();
		try
		{
			var old = root.transform.Find("Gardens");
			if (old)
			{
				UnityEngine.Object.DestroyImmediate(old.gameObject);
			}

			var gardens = new GameObject("Gardens").transform;
			gardens.SetParent(root.transform, false);
			var planter = new Planter(gardens, new Random(7), Sites(root.transform));
			Layout(planter);
			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			Debug.Log($"Fair Weather gardens: {planter.Count} trees in {gardens.childCount} gardens");
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(root);
		}
	}

	private class Planter
	{
		private readonly Transform _root;
		private readonly Random _rng;
		private readonly List<(Vector2 at, float spacing)> _placed = new();   // (arc metres, axial metres)
		private readonly List<(Vector2 at, float radius)> _sites;
		public int Count;

		public Planter(Transform root, Random rng, List<(Vector2, float)> sites)
		{
			_root = root;
			_rng = rng;
			_sites = sites;
		}

		private float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

		/// A wood: an ellipse of trees, dense in the middle and thinning out to the edge
		public void Wood(string name, float angle, float axial, float lengthMetres, float widthMetres, int count, Func<Random, Species> pick)
		{
			var group = Group(name);
			for (int tries = 0, n = 0; n < count && tries < count * 40; tries++)
			{
				var u = R(-1, 1);
				var v = R(-1, 1);
				var d2 = u * u + v * v;
				// Dense core, ragged edge: fewer trees accepted the further out
				if (d2 > 1 || R(0, 1) > 1.1f - d2 * 0.75f)
				{
					continue;
				}

				if (Tree(group, pick(_rng), angle, u * lengthMetres * 0.5f, axial + v * widthMetres * 0.5f))
				{
					n++;
				}
			}
		}

		/// A copse: a small, tight clump
		public void Copse(string name, float angle, float axial, float radius, int count, Func<Random, Species> pick)
		{
			var group = Group(name);
			for (int tries = 0, n = 0; n < count && tries < count * 60; tries++)
			{
				var r = radius * Mathf.Sqrt(R(0, 1));
				var t = R(0, Mathf.PI * 2);
				if (Tree(group, pick(_rng), angle, Mathf.Cos(t) * r, axial + Mathf.Sin(t) * r, tightness: 0.8f))
				{
					n++;
				}
			}
		}

		/// An orchard: rows along the ring, columns across it, planted by hand (a little out of line)
		public void Orchard(string name, float angle, float axial, int rows, int cols, float spacing, Species species)
		{
			var group = Group(name);
			for (var i = 0; i < rows; i++)
			{
				for (var j = 0; j < cols; j++)
				{
					var along = (j - (cols - 1) * 0.5f) * spacing + R(-0.6f, 0.6f);
					var across = (i - (rows - 1) * 0.5f) * spacing + R(-0.6f, 0.6f);
					Tree(group, species, angle, along, axial + across, tightness: 0.1f);
				}
			}
		}

		/// An avenue: one row of trees along the path, evenly spaced, stepping round the lamps
		public void Avenue(string name, float fromAngle, float toAngle, float axial, float spacing, Func<Random, Species> pick)
		{
			var group = Group(name);
			var length = (toAngle - fromAngle) * Mathf.Deg2Rad * FloorRadius;
			for (var s = 0f; s <= length; s += spacing)
			{
				Tree(group, pick(_rng), fromAngle, s, axial, tightness: 0.1f, jitter: false);
			}
		}

		/// Willows along a canal bank, irregularly spaced, just beyond the lamps
		public void WillowWalk(string name, float fromAngle, float toAngle, float axial)
		{
			var group = Group(name);
			var length = (toAngle - fromAngle) * Mathf.Deg2Rad * FloorRadius;
			for (var s = R(0, 8); s <= length; s += R(13, 24))
			{
				Tree(group, Sp("Willow"), fromAngle, s, axial + R(-2, 3) * Mathf.Sign(axial), tightness: 0.5f);
			}
		}

		/// A ring of trees round a small lawn, with one feature tree in the middle
		public void Circle(string name, float angle, float axial, float radius, int count, Species ring, Species centre)
		{
			var group = Group(name);
			for (var k = 0; k < count; k++)
			{
				var t = 2 * Mathf.PI * k / count;
				Tree(group, ring, angle, Mathf.Cos(t) * radius, axial + Mathf.Sin(t) * radius, tightness: 0.1f, jitter: false);
			}

			Tree(group, centre, angle, 0, axial, tightness: 0.1f, jitter: false, scale: 1.25f);
		}

		private Transform Group(string name)
		{
			var g = new GameObject(name).transform;
			g.SetParent(_root, false);
			return g;
		}

		/// One tree at angle (degrees) plus an arc offset along the ring (metres), and an axial offset. Skipped (false)
		/// if it would stand off the lawn, by a lamp, on the pad, or too close to another tree.
		private bool Tree(Transform group, Species species, float angle, float alongMetres, float axial,
			float tightness = 1, bool jitter = true, float scale = 1)
		{
			if (jitter)
			{
				alongMetres += R(-1, 1);
				axial += R(-1, 1);
			}

			var absAxial = Mathf.Abs(axial);
			if (absAxial < LawnInner || absAxial > LawnOuter)
			{
				return false;
			}

			var arc = Mathf.Repeat(angle * Mathf.Deg2Rad * FloorRadius + alongMetres, 2 * Mathf.PI * FloorRadius);
			var here = new Vector2(arc, axial);
			var circumference = 2 * Mathf.PI * FloorRadius;

			// The landing pad and its approach stay clear
			if (Distance(here, new Vector2(PadAngle * Mathf.Deg2Rad * FloorRadius, PadAxial), circumference) < PadClearance)
			{
				return false;
			}

			// Off the settlements' terraces (with a margin for their edges and gardens)
			foreach (var (at, radius) in _sites)
			{
				if (Distance(here, at, circumference) < radius + 12)
				{
					return false;
				}
			}

			// Not on top of a street lamp
			var lampStep = circumference / LampCount;
			var nearestLamp = Mathf.Round(arc / lampStep);
			for (var k = -1; k <= 1; k++)
			{
				var i = (int)nearestLamp + k;
				var lampAxial = (((i % 2) + 2) % 2 == 0 ? 1 : -1) * LampOffset;
				if (Distance(here, new Vector2(i * lampStep, lampAxial), circumference) < 5)
				{
					return false;
				}
			}

			// Room to grow: trees in the same clump may stand closer (tightness < 1)
			var spacing = species.Spacing * Mathf.Lerp(0.6f, 1, tightness);
			foreach (var (at, other) in _placed)
			{
				if (Distance(here, at, circumference) < Mathf.Min(spacing, other))
				{
					return false;
				}
			}

			_placed.Add((here, spacing));
			Spawn(group, species, arc / FloorRadius, axial, scale);
			Count++;
			return true;
		}

		private static float Distance(Vector2 a, Vector2 b, float circumference)
		{
			var dx = Mathf.Abs(a.x - b.x);
			dx = Mathf.Min(dx, circumference - dx);
			return new Vector2(dx, a.y - b.y).magnitude;
		}

		private void Spawn(Transform group, Species species, float theta, float axial, float scale)
		{
			// Ring frame (Fair Weather's local space: the spin axis is +Y, the floor lies round it in XZ)
			var radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
			var up = -radial;
			var tangent = new Vector3(-Mathf.Sin(theta), 0, Mathf.Cos(theta));
			var basePoint = FloorPoint(theta, axial) - up * 0.25f;   // roots a little into the turf

			var model = species.Prefabs[_rng.Next(species.Prefabs.Count)];
			var height = R(species.Height.x, species.Height.y) * scale;

			var tree = new GameObject(species.Name).transform;
			tree.SetParent(group, false);
			tree.localPosition = basePoint;
			tree.localRotation = Quaternion.AngleAxis(R(0, 360), up) * Quaternion.LookRotation(tangent, up);

			var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, tree);
			var modelHeight = ModelHeight(model);
			instance.transform.localScale *= height / modelHeight;
			// A slight lean: nothing in a garden grows perfectly straight
			tree.localRotation = Quaternion.AngleAxis(R(-3, 3), tangent) * tree.localRotation;

			// Trunk to bump into; the leaves are left to walk under
			var trunk = tree.gameObject.AddComponent<CapsuleCollider>();
			trunk.radius = Mathf.Max(0.25f, species.TrunkRadius * height);
			trunk.height = height * 0.5f;
			trunk.center = Vector3.up * height * 0.25f;

			// Out past a kilometre or so across the ring, a tree is a few pixels: cull it rather than draw it
			var lod = tree.gameObject.AddComponent<LODGroup>();
			lod.SetLODs(new[] { new LOD(0.006f, instance.GetComponentsInChildren<Renderer>()) });
			lod.RecalculateBounds();
		}
	}

	/// The settlement terraces, from the "Site_<name>_r<radius>" markers the Blender build puts in the model:
	/// (arc metres, axial metres) and radius
	private static List<(Vector2, float)> Sites(Transform root)
	{
		var sites = new List<(Vector2, float)>();
		foreach (var (_, theta, axial, radius) in SiteList(root))
		{
			sites.Add((new Vector2(theta * FloorRadius, axial), radius));
		}

		return sites;
	}

	/// The settlement terraces by name: ring angle (radians), axial offset (m) and terrace radius (m)
	public static List<(string name, float theta, float axial, float radius)> SiteList(Transform root)
	{
		var sites = new List<(string, float, float, float)>();
		foreach (var t in root.GetComponentsInChildren<Transform>())
		{
			var m = System.Text.RegularExpressions.Regex.Match(t.name, @"^Site_(\w+)_r(\d+)$");
			if (!m.Success)
			{
				continue;
			}

			var p = root.InverseTransformPoint(t.position);
			sites.Add((m.Groups[1].Value, Mathf.Repeat(Mathf.Atan2(p.z, p.x), 2 * Mathf.PI), p.y, float.Parse(m.Groups[2].Value)));
		}

		return sites;
	}

	/// While alive, holds the scene's Fair Weather at the world origin so the terrain can be measured: in edit mode the
	/// station sits hundreds of kilometres out, beyond the physics engine's world bounds, where nothing can be hit
	public sealed class TerrainProbe : IDisposable
	{
		private readonly Transform _station;
		private readonly Vector3 _position;

		public TerrainProbe()
		{
			var habitat = UnityEngine.Object.FindFirstObjectByType<SpinHabitat>();
			if (!habitat)
			{
				return;
			}

			_station = habitat.transform;
			_position = _station.position;
			_station.position = Vector3.zero;
			Physics.SyncTransforms();
		}

		public void Dispose()
		{
			if (_station)
			{
				_station.position = _position;
				Physics.SyncTransforms();
			}
		}
	}

	/// The lawn under a point on the ring, in Fair Weather's local space: the terrain rolls, so it is found by casting
	/// down (outwards) onto the ring's floor in the open scene's Fair Weather. Falls back to the flat floor.
	public static Vector3 FloorPoint(float theta, float axial)
	{
		var radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
		var habitat = UnityEngine.Object.FindFirstObjectByType<SpinHabitat>();
		if (habitat)
		{
			var t = habitat.transform;
			var from = t.TransformPoint(radial * (FloorRadius - 80) + Vector3.up * axial);
			var best = float.MaxValue;
			var found = Vector3.zero;
			// Cast against the ring's own colliders directly (a scene raycast in edit mode doesn't see them)
			var ray = new Ray(from, t.TransformDirection(radial));
			foreach (var collider in t.GetComponentsInChildren<MeshCollider>())
			{
				if (collider.name.StartsWith("Ring_") && collider.Raycast(ray, out var hit, 120) && hit.distance < best)
				{
					best = hit.distance;
					found = t.InverseTransformPoint(hit.point);
				}
			}

			if (best < float.MaxValue)
			{
				return found;
			}
		}

		return radial * FloorFacetRadius(theta) + Vector3.up * axial;
	}

	/// Distance from the axis to the flat floor facet under an angle (the floor is 96 flat facets, not a true cylinder)
	private static float FloorFacetRadius(float theta)
	{
		var step = 2 * Mathf.PI / Facets;
		var k = Mathf.Round(theta / step - 0.5f);
		var d = theta - (k + 0.5f) * step;
		return FloorRadius * Mathf.Cos(step / 2) / Mathf.Cos(d);
	}

	private static readonly Dictionary<GameObject, float> Heights = new();

	private static float ModelHeight(GameObject model)
	{
		if (Heights.TryGetValue(model, out var h))
		{
			return h;
		}

		// Height in the model's own scale (its root carries the FBX's x100 and Z-up turn)
		var temp = (GameObject)UnityEngine.Object.Instantiate(model);
		temp.transform.position = Vector3.zero;
		var rs = temp.GetComponentsInChildren<Renderer>();
		var b = rs[0].bounds;
		foreach (var r in rs) b.Encapsulate(r.bounds);
		UnityEngine.Object.DestroyImmediate(temp);
		return Heights[model] = b.size.y;
	}

	// ------------------------------------------------------------------------------------------------ materials

	/// Loads the models and points their embedded materials at shared ones in Materials/Gardens, one per colour, with
	/// GPU instancing on (hundreds of trees then draw in a handful of batches) and a matte finish
	private static void PrepareSpecies()
	{
		if (!AssetDatabase.IsValidFolder(MaterialFolder))
		{
			AssetDatabase.CreateFolder("Assets/Graphics/Materials", "Gardens");
		}

		foreach (var species in AllSpecies)
		{
			species.Prefabs = new List<GameObject>();
			foreach (var path in species.Models)
			{
				var importer = (ModelImporter)AssetImporter.GetAtPath(path);
				var changed = false;
				foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
				{
					if (asset is not Material embedded)
					{
						continue;
					}

					var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
					if (importer.GetExternalObjectMap().ContainsKey(id))
					{
						continue;
					}

					importer.AddRemap(id, SharedMaterial(embedded));
					changed = true;
				}

				if (changed)
				{
					importer.SaveAndReimport();
				}

				species.Prefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
			}
		}
	}

	/// A touch lighter and livelier than the source colours, which were picked for Blender's lighting and sit heavy
	/// against the station's bright lawns
	private static Color Lift(Color c)
	{
		Color.RGBToHSV(c, out var h, out var s, out var v);
		return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.1f), Mathf.Clamp01(v * 1.3f));
	}

	private static Material SharedMaterial(Material embedded)
	{
		var baseName = System.Text.RegularExpressions.Regex.Replace(embedded.name, @"\.\d+$", "");
		var path = $"{MaterialFolder}/{baseName}_{ColorUtility.ToHtmlStringRGB(embedded.color)}.mat";
		var shared = AssetDatabase.LoadAssetAtPath<Material>(path);
		if (!shared)
		{
			// The FBX colours are linear values that the importer reads as display colours, which makes every tree
			// several shades too dark; convert them back
			shared = new Material(Shader.Find("Standard")) { color = Lift(embedded.color.gamma), enableInstancing = true };
			shared.SetFloat("_Glossiness", 0.12f);
			shared.SetFloat("_Metallic", 0);
			AssetDatabase.CreateAsset(shared, path);
		}

		return shared;
	}
}
