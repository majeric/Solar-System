using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

/// Builds Fair Weather's settlements from the KayKit Space Base Bits (CC0): one small hand-drawn map per terrace
/// ("Site_<name>_r<radius>" markers from the Blender build), laid onto the terrace facing the canal. Everything goes
/// under "Settlements" in the Fair Weather prefab and is rebuilt from scratch each run; the maps below are the place to
/// change them. Seeded, so the same maps give the same settlements (roofs, module styles, clutter).
///
/// Map legend, one character per 12 m cell (KayKit's 2-unit grid at 6x). The top row is the side away from the canal.
///   M module     G garage       E domed hall    H cargo depot   S tall tower    s low tower     D drill rig
///   W tall wind turbine   w low wind turbine   P solar field   C cargo stacks  K container piles
///   V trucks     L landing pad with a lander   l floodlight mast
///   - tunnel along the ring   | tunnel across it   . or space: open ground
public static class FairWeatherBuildings
{
	private const string PrefabPath = "Assets/Prefabs/Fair Weather.prefab";
	private const string KitFolder = "Assets/CC0Assets/KayKit_Space_Base_Bits_1.0_FREE/Assets/fbx (unity)/";
	private const string MaterialPath = "Assets/Graphics/Materials/Gardens/KayKit_SpaceBits.mat";
	private const float Scale = 6;
	private const float Cell = 2 * Scale;

	private static readonly Dictionary<string, string[]> Maps = new()
	{
		// The station's arrival point, beside the big landing pad: garages, depots and a busy yard
		["PortVillage"] = new[]
		{
			"L.V.V.L",
			".l...l.",
			"H-G-G-H",
			"|.|.|.|",
			"M-M-E-M",
			"|.....|",
			"M.C.K.M",
		},
		// A farm hamlet with its own wind and sun
		["Fernside"] = new[]
		{
			"W.P.P.W",
			".......",
			"M-E-M-G",
			"..|...|",
			"C.M-M.M",
			"...K.V.",
		},
		["OrchardFarm"] = new[]
		{
			"P.P.W",
			".....",
			"M-M-G",
			"|....",
			"M.K.C",
		},
		["Millbrook"] = new[]
		{
			"w.M-M.w",
			"..|....",
			"S.M-E-M",
			"..|..l.",
			"C.M.K.V",
		},
		// Modules round a domed hall, on the green
		["CircleGreen"] = new[]
		{
			".KM.l",
			"..|..",
			"M-E-M",
			"..|..",
			"C.M.V",
		},
		// The station's meeting hall: two domes between depots, with towers either side
		["RidgeHall"] = new[]
		{
			"S.P.P.S",
			".......",
			"H-E-E-H",
			"|.|...|",
			"M.M.C.M",
		},
		["Hollowmere"] = new[]
		{
			"W.P.P.W",
			".......",
			"M-M-E.K",
			"|...|..",
			"M.C.M.V",
		},
		// A windy rise lined with turbines
		["Highfield"] = new[]
		{
			"W.W.W.W",
			".......",
			".M-M-G.",
			".|...|.",
			".M.C.M.",
			"..V.K..",
		},
		["Windhill"] = new[]
		{
			"w.W.W.w",
			".......",
			"M-E-M.P",
			"|...|..",
			"M.C.M.K",
		},
		["Bankside"] = new[]
		{
			"V.C.K.D",
			".......",
			"G-M-M-M",
			"....|..",
			"l.W.M.C",
		},
		["LongmeadowFarm"] = new[]
		{
			"P.P.P.W",
			".......",
			"M-M.H.W",
			"|......",
			"M.C.V.K",
		},
		["Seaview"] = new[]
		{
			"w.P.P.w",
			".......",
			"M-E-M.l",
			"..|....",
			"V.M.C.K",
		},
	};

	[MenuItem("Tools/Fair Weather/Build Settlements")]
	public static void Build()
	{
		var material = PrepareMaterial();
		var root = PrefabUtility.LoadPrefabContents(PrefabPath);
		using var measuring = new FairWeatherGardens.TerrainProbe();
		try
		{
			var old = root.transform.Find("Settlements");
			if (old)
			{
				Object.DestroyImmediate(old.gameObject);
			}

			var settlements = new GameObject("Settlements").transform;
			settlements.SetParent(root.transform, false);
			var rng = new Random(5);
			var count = 0;
			foreach (var (name, theta, axial, radius) in FairWeatherGardens.SiteList(root.transform))
			{
				if (!Maps.TryGetValue(name, out var map))
				{
					Debug.LogWarning($"Fair Weather settlements: no map for site {name}");
					continue;
				}

				var group = new GameObject(Spaced(name)).transform;
				group.SetParent(settlements, false);
				count += new Settlement(group, rng, theta, axial).Lay(map);
			}

			PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
			Debug.Log($"Fair Weather settlements: {count} pieces in {settlements.childCount} settlements");
		}
		finally
		{
			PrefabUtility.UnloadPrefabContents(root);
		}
	}

	private static string Spaced(string name) => System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");

	private class Settlement
	{
		private readonly Transform _group;
		private readonly Random _rng;
		private readonly float _theta, _axial;
		private int _count;

		public Settlement(Transform group, Random rng, float theta, float axial)
		{
			_group = group;
			_rng = rng;
			_theta = theta;
			_axial = axial;
		}

		private float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
		private T Pick<T>(params T[] options) => options[_rng.Next(options.Length)];

		public int Lay(string[] map)
		{
			var rows = map.Length;
			var cols = 0;
			foreach (var row in map) cols = Mathf.Max(cols, row.Length);

			// The top row is away from the canal: rows run towards the canal, columns along the ring
			var towardsCanal = -Mathf.Sign(_axial);
			for (var r = 0; r < rows; r++)
			{
				for (var c = 0; c < map[r].Length; c++)
				{
					var along = (c - (cols - 1) * 0.5f) * Cell;
					var across = _axial + (r - (rows - 1) * 0.5f) * Cell * towardsCanal;
					Cell_(map[r][c], along, across, towardsCanal);
				}
			}

			return _count;
		}

		private void Cell_(char kind, float along, float across, float towardsCanal)
		{
			var yaw90 = towardsCanal > 0 ? 180 : 0;   // doors and fronts towards the canal
			switch (kind)
			{
				case 'M':
					Module(Pick("basemodule_A", "basemodule_B", "basemodule_C", "basemodule_D"), along, across, yaw90 + 90 * _rng.Next(4));
					break;
				case 'G':
					Module("basemodule_garage", along, across, yaw90);
					break;
				case 'E':
					Clutter(along, across);
					Piece("basemodule_E", along, across, yaw90 + 45 * _rng.Next(8));
					break;
				case 'H':
					Piece(Pick("cargodepot_A", "cargodepot_B", "cargodepot_C"), along, across, yaw90 + 90 * _rng.Next(4));
					break;
				case 'S':
					Piece("structure_tall", along, across, 45 * _rng.Next(8));
					break;
				case 's':
					Piece("structure_low", along, across, 45 * _rng.Next(8));
					break;
				case 'D':
					Piece("drill_structure", along, across, 45 * _rng.Next(8));
					break;
				case 'W':
					Piece("windturbine_tall", along, across, R(0, 360));
					break;
				case 'w':
					Piece("windturbine_low", along, across, R(0, 360));
					break;
				case 'l':
					Piece("lights", along, across, R(0, 360));
					break;
				case 'P':
					// A little solar field: two rows of panels
					for (var i = 0; i < 2; i++)
					for (var j = 0; j < 2; j++)
						Piece("solarpanel", along + (i - 0.5f) * Cell * 0.5f, across + (j - 0.5f) * Cell * 0.5f, yaw90);
					break;
				case 'C':
					Piece(Pick("cargo_A_stacked", "cargo_B_stacked"), along, across, 90 * _rng.Next(4));
					for (var i = _rng.Next(2, 5); i > 0; i--)
						Piece(Pick("cargo_A", "cargo_B", "cargo_A_packed", "cargo_B_packed"), along + R(-5, 5), across + R(-5, 5), R(0, 360));
					break;
				case 'K':
					for (var i = _rng.Next(3, 6); i > 0; i--)
					{
						var x = along + R(-4, 4);
						var z = across + R(-4, 4);
						var yaw = 90 * _rng.Next(4) + R(-8, 8);
						for (var level = _rng.Next(1, 4); level > 0; level--)
							Piece(Pick("containers_A", "containers_B", "containers_C", "containers_D"), x, z, yaw, lift: (level - 1) * 0.2f * Scale);
					}
					break;
				case 'V':
					if (_rng.NextDouble() < 0.5)
					{
						Piece("spacetruck_large", along - 2, across, yaw90 + 90);
						Piece("spacetruck_trailer", along + 5, across, yaw90 + 90);
					}
					else
					{
						Piece("spacetruck", along - 3, across + R(-2, 2), yaw90 + 90 + R(-20, 20));
						Piece("spacetruck", along + 3, across + R(-2, 2), yaw90 + 90 + R(-20, 20));
					}
					break;
				case 'L':
					Piece("landingpad_small", along, across, 0);
					if (_rng.NextDouble() < 0.7)
						Piece(Pick("lander_A", "lander_B"), along, across, R(0, 360), lift: 0.5f * Scale);
					break;
				case '-':
					Piece(Pick("tunnel_straight_A", "tunnel_straight_B"), along, across, 0, colliders: true);
					break;
				case '|':
					Piece(Pick("tunnel_straight_A", "tunnel_straight_B"), along, across, 90, colliders: true);
					break;
			}
		}

		/// Odds and ends set down beside a building: a few crates, a container or two, a spare solar panel
		private void Clutter(float along, float across)
		{
			if (_rng.NextDouble() > 0.55)
			{
				return;
			}

			// On a diagonal, clear of the tunnels (which run straight out of the sides)
			var corner = 45 + 90 * _rng.Next(4);
			var dx = Mathf.Cos(corner * Mathf.Deg2Rad) * R(7.5f, 9.5f);
			var dz = Mathf.Sin(corner * Mathf.Deg2Rad) * R(7.5f, 9.5f);
			switch (_rng.Next(3))
			{
				case 0:
					for (var i = _rng.Next(1, 4); i > 0; i--)
						Piece(Pick("cargo_A", "cargo_B", "cargo_A_packed", "cargo_B_packed"), along + dx + R(-2, 2), across + dz + R(-2, 2), R(0, 360));
					break;
				case 1:
					var yaw = R(0, 360);
					for (var level = _rng.Next(1, 3); level > 0; level--)
						Piece(Pick("containers_A", "containers_B", "containers_C", "containers_D"), along + dx, across + dz, yaw, lift: (level - 1) * 0.2f * Scale);
					break;
				default:
					Piece("solarpanel", along + dx, across + dz, R(0, 360));
					break;
			}
		}

		/// A base module, often with something on its roof
		private void Module(string model, float along, float across, float yaw)
		{
			Clutter(along, across);
			var module = Piece(model, along, across, yaw);
			if (module && _rng.NextDouble() < 0.6)
			{
				var roof = Pick("roofmodule_solarpanels", "roofmodule_cargo_A", "roofmodule_cargo_B", "roofmodule_cargo_C", "roofmodule_base");
				Piece(roof, along, across, yaw + 90 * _rng.Next(4), lift: 1.0f * Scale);
			}
		}

		/// One kit piece: at a point on the terrace (arc metres along the ring from the site, axial metres), turned by
		/// yaw about the local up, lifted off the ground if stacked
		private Transform Piece(string model, float along, float axial, float yaw, float lift = 0, bool colliders = true)
		{
			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + model + ".fbx");
			if (!prefab)
			{
				Debug.LogWarning($"Fair Weather settlements: missing {model}");
				return null;
			}

			var theta = _theta + along / 1500f;
			var radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
			var up = -radial;
			var ground = FairWeatherGardens.FloorPoint(theta, axial);

			var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _group);
			instance.name = model;
			var t = instance.transform;
			t.localPosition = ground + up * lift;
			// Model x along the ring, z across it (towards +axis), y up
			t.localRotation = Quaternion.AngleAxis(yaw, up) * Quaternion.LookRotation(Vector3.up, up);
			t.localScale = Vector3.one * Scale;

			if (colliders)
			{
				foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
				{
					var collider = filter.gameObject.AddComponent<MeshCollider>();
					collider.sharedMesh = filter.sharedMesh;
				}
			}

			var lod = instance.AddComponent<LODGroup>();
			lod.SetLODs(new[] { new LOD(0.004f, instance.GetComponentsInChildren<Renderer>()) });
			lod.RecalculateBounds();
			_count++;
			return t;
		}
	}

	/// All the kit shares one texture atlas; point every model's embedded material at one shared material with GPU
	/// instancing on, so each settlement draws in a few batches
	private static Material PrepareMaterial()
	{
		var shared = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
		var folderGuids = AssetDatabase.FindAssets("t:Model", new[] { KitFolder.TrimEnd('/') });
		foreach (var guid in folderGuids)
		{
			var path = AssetDatabase.GUIDToAssetPath(guid);
			var importer = (ModelImporter)AssetImporter.GetAtPath(path);
			var changed = false;
			foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
			{
				if (asset is not Material embedded)
				{
					continue;
				}

				if (!shared)
				{
					shared = new Material(embedded) { name = "KayKit_SpaceBits", enableInstancing = true };
					shared.SetFloat("_Glossiness", 0.25f);
					AssetDatabase.CreateAsset(shared, MaterialPath);
				}

				var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
				if (!importer.GetExternalObjectMap().ContainsKey(id))
				{
					importer.AddRemap(id, shared);
					changed = true;
				}
			}

			if (changed)
			{
				importer.SaveAndReimport();
			}
		}

		return shared;
	}
}
