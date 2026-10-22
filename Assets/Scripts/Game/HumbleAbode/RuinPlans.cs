using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// One of Humble Abode's older ruins as planned in the editor: which graph builds it (its kind), where (a frame on
	/// the planet: x along East, y up from the centre direction, z their cross), the graph's numbers, the ground under
	/// it read from the planet's heights in that frame, what of the ground the wild keeps off, and where to stand to
	/// see it
	[System.Serializable]
	public class PlannedRuin
	{
		public string name;
		/// The ruin graph that builds it (Resources/HumbleAbode/Ruins/&lt;kind&gt;): Viaduct, Sea Lighthouse, Launch
		/// Gantry, Arcology Frame
		public string kind;
		public int seed;
		/// The frame's origin direction (the planet's own frame), its x axis, and its radius (m from the centre)
		public Vector3 centre;
		public Vector3 east;
		public float level;
		/// The graph's own numbers by name (Length, Deck Level...)
		public List<string> keys = new();
		public List<float> values = new();
		/// The ground: a grid of points in the frame, nx by nz, row by row along x, three numbers a point
		public int nx, nz;
		/// The grid's spacing (m) and how far along x its middle is from the origin
		public float step = 4, offset;
		public float[] ground = new float[0];
		/// What the wild keeps clear in the frame (x min, z min, width, depth, m); the wild map keeps a mown margin
		/// round it too (WildMapBaker.TidyMargin)
		public List<Vector4> clear = new();
		/// The navigation target's point and where the astronaut stands to look at it, in the frame
		public Vector3 mark;
		public Vector3 visit;
		/// Why it's here (the planner's numbers), for reading
		public string why;

		/// The frame's up, its x and z axes in the planet's frame
		public Vector3 Up => centre.normalized;
		public Vector3 X => Vector3.ProjectOnPlane(east, Up).normalized;
		public Vector3 Z => Vector3.Cross(X, Up);

		/// The frame's turn in the planet's frame
		public Quaternion Rotation => Quaternion.LookRotation(Z, Up);

		/// A point in the frame, in the planet's frame
		public Vector3 ToPlanet(Vector3 local) => Up * level + X * local.x + Up * local.y + Z * local.z;

		/// A point in the planet's frame, in the ruin's
		public Vector3 ToLocal(Vector3 planet)
		{
			Vector3 d = planet - Up * level;
			return new Vector3(Vector3.Dot(d, X), Vector3.Dot(d, Up), Vector3.Dot(d, Z));
		}

		/// Whether a point in the planet's frame is on ground the wild keeps clear
		public bool Clears(Vector3 planet)
		{
			if (Vector3.Dot(planet.normalized, Up) < 0.99f)
			{
				return false;
			}
			Vector3 p = ToLocal(planet);
			foreach (Vector4 r in clear)
			{
				if (p.x >= r.x && p.x <= r.x + r.z && p.z >= r.y && p.z <= r.y + r.w)
				{
					return true;
				}
			}

			return false;
		}

		/// How far outside the cleared ground a point is (m; 0 or less inside), from the nearest rectangle
		public float Outside(Vector3 planet)
		{
			Vector3 p = ToLocal(planet);
			float nearest = float.MaxValue;
			foreach (Vector4 r in clear)
			{
				float dx = Mathf.Max(r.x - p.x, p.x - (r.x + r.z));
				float dz = Mathf.Max(r.y - p.z, p.z - (r.y + r.w));
				float d = dx <= 0 && dz <= 0 ? Mathf.Max(dx, dz) : new Vector2(Mathf.Max(dx, 0), Mathf.Max(dz, 0)).magnitude;
				nearest = Mathf.Min(nearest, d);
			}

			return nearest;
		}

		public void Set(string key, float value)
		{
			int i = keys.IndexOf(key);
			if (i >= 0)
			{
				values[i] = value;
				return;
			}
			keys.Add(key);
			values.Add(value);
		}

		/// The test site's name: ruin-harrowmere-viaduct
		public string Site => "ruin-" + name.ToLowerInvariant().Replace(' ', '-');
	}

	/// Humble Abode's older ruins (a collapsed viaduct, a sea lighthouse, a launch gantry, an arcology's frame), each
	/// placed once on purpose in the editor (Heliopause &gt; Humble Abode &gt; Plan ruins: the best valley, cliff, plain
	/// and hills, clear of the settlements and the elevator) into Assets/Resources/HumbleAbode/RuinPlans.json, after the
	/// settlements and before the wild map, which keeps their ground. The game builds each from its graph where it's
	/// planned (RuinStreamer).
	[System.Serializable]
	public class RuinPlans
	{
		public const string ResourcePath = "HumbleAbode/RuinPlans";

		public int landUseSeed;
		public int landUseRegions;
		public float radius;
		public List<PlannedRuin> ruins = new();
		public List<string> log = new();

		private static RuinPlans _loaded;
		private static bool _tried;

		/// The baked plans, read once (null if there are none)
		public static RuinPlans Load()
		{
			if (_tried)
			{
				return _loaded;
			}
			_tried = true;
			TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
			_loaded = asset ? JsonUtility.FromJson<RuinPlans>(asset.text) : null;
			return _loaded;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Reload()
		{
			_tried = false;
			_loaded = null;
		}

		public bool Matches(LandUseMap map) => map != null && map.seed == landUseSeed && map.regions.Length == landUseRegions;

		public PlannedRuin Find(string nameOrSite) => ruins.Find(r => r.name == nameOrSite || r.Site == nameOrSite);
	}
}
