using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// One planned patch of a settlement, as stored: its region, kind, frame, hole, grid step and seed
	[System.Serializable]
	public class PlannedPatch
	{
		public int region;
		public SettlementKind kind;
		public Vector3 centre;
		public Vector3 east;
		/// The hole in the patch's map: x min, y min, width, height (m)
		public Vector4 hole;
		public float step = 2;
		public int seed;

		public static PlannedPatch From(SettlementPatch p) => new()
		{
			region = p.region, kind = p.kind, centre = p.frame.Centre, east = p.frame.East,
			hole = new Vector4(p.hole.x, p.hole.y, p.hole.width, p.hole.height), step = p.step, seed = p.seed,
		};

		/// The patch, ready to be laid out and built (its ground still to be read)
		public SettlementPatch ToPatch(float radius)
		{
			PatchFrame frame = new PatchFrame(centre, east, radius);
			Rect rect = new Rect(hole.x, hole.y, hole.z, hole.w);
			return new SettlementPatch
			{
				region = region, kind = kind, frame = frame, hole = rect, step = step, seed = seed,
				ground = new PatchGround(frame, rect, SettlementPatch.Edge, SettlementPatch.Blend, step),
			};
		}
	}

	/// A planned settlement's landing pad, as stored
	[System.Serializable]
	public class PlannedPad
	{
		public string name;
		public string site;
		public int patch;
		public Vector2 at;
		public Vector2 facing;
		public float level;
	}

	/// One planned settlement: the land-use place, its patches (the centre or core first) and its pad
	[System.Serializable]
	public class PlannedPlace
	{
		public string name;
		public string kind;
		public int place;
		public List<PlannedPatch> patches = new();
		public bool hasPad;
		public PlannedPad pad = new();
	}

	/// Every settlement on Humble Abode planned once, in the editor, from the planet's own heights (Heliopause &gt;
	/// Humble Abode &gt; Plan settlements), after the sites and the land use and before the wild map, which reads the
	/// settlements' footprints from it: Assets/Resources/HumbleAbode/Settlements.json. The game builds what's planned
	/// here (SettlementStreamer), so a settlement is the same every visit and costs no planning in play.
	[System.Serializable]
	public class SettlementPlans
	{
		public const string ResourcePath = "HumbleAbode/Settlements";

		/// The land-use map's seed and region count it was planned on (a different map: plan again)
		public int landUseSeed;
		public int landUseRegions;
		/// A fingerprint of where that map put its places. The seed and the count are not enough on their own:
		/// anything the land use reads can move the towns while leaving both unchanged, and on 2026-10-22 the new
		/// rainfall curve did exactly that - every settlement went on building its streets over ground that was no
		/// longer its own and laid no buildings at all, because a lot must fall in one of its place's regions
		public int placeFingerprint;
		public float radius;
		public List<PlannedPlace> places = new();
		public List<string> log = new();

		private static SettlementPlans _loaded;
		private static bool _tried;

		/// The baked plans, read once (null if there are none)
		public static SettlementPlans Load()
		{
			if (_tried)
			{
				return _loaded;
			}
			_tried = true;
			TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
			_loaded = asset ? JsonUtility.FromJson<SettlementPlans>(asset.text) : null;
			return _loaded;
		}

		/// Read afresh (a new bake, or a new play session with domain reload off)
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Reload()
		{
			_tried = false;
			_loaded = null;
		}

		/// Whether these plans were made on this land-use map
		public bool Matches(LandUseMap map) => map != null && map.seed == landUseSeed
		                                       && map.regions.Length == landUseRegions
		                                       && Fingerprint(map) == placeFingerprint;

		/// Where the map's places are, boiled down to one number: their names, kinds and centre regions, in order.
		/// Any of those moving means the plans were made for a different planet
		public static int Fingerprint(LandUseMap map)
		{
			if (map?.places == null)
			{
				return 0;
			}

			unchecked
			{
				int hash = 17;
				foreach (LandUsePlace place in map.places)
				{
					hash = hash * 31 + (place.name?.GetHashCode() ?? 0);
					hash = hash * 31 + (place.kind?.GetHashCode() ?? 0);
					hash = hash * 31 + place.centre;
					hash = hash * 31 + (place.regions?.Length ?? 0);
				}

				return hash;
			}
		}

		/// Plans every village, town and city on the map, in the map's order: each place's patches (clear of the room
		/// already taken: the elevator's terrace and the places planned before it) and its pad inside them. Heights
		/// come from the reader (planet radius in metres for each direction, in the planet's frame).
		public static SettlementPlans Plan(LandUseMap map, float sea, float radius, PlanetLandUse.HeightReader heights,
			List<(PatchFrame frame, Rect outer)> claims)
		{
			SettlementPlans plans = new SettlementPlans
			{
				landUseSeed = map.seed,
				landUseRegions = map.regions.Length,
				placeFingerprint = Fingerprint(map),
				radius = radius,
			};
			for (int i = 0; i < map.places.Length; i++)
			{
				LandUsePlace place = map.places[i];
				if (place.kind is not ("village" or "town" or "city"))
				{
					continue;
				}
				List<string> skipped = new List<string>();
				List<SettlementPatch> patches = Settlement.PlanPatches(map, place, heights, sea, radius, claims, skipped);
				PlannedPlace planned = new PlannedPlace { name = place.name, kind = place.kind, place = i };
				foreach (SettlementPatch patch in patches)
				{
					planned.patches.Add(PlannedPatch.From(patch));
				}
				PadPlan pad = LandingPads.Plan(map, i, patches, heights, sea, skipped);
				if (pad != null)
				{
					planned.hasPad = true;
					planned.pad = new PlannedPad { name = pad.name, site = pad.site, patch = pad.patch, at = pad.at, facing = pad.facing, level = pad.level };
				}
				plans.places.Add(planned);
				plans.log.Add($"{place.name} ({place.kind}): {patches.Count} patches" + (pad != null ? $", {pad.name} in patch {pad.patch} at {pad.at}" : ", no pad") +
				              (skipped.Count > 0 ? "; " + string.Join("; ", skipped) : ""));
			}

			return plans;
		}

		/// A planned place's pad as the game uses it, or null
		public static PadPlan PadOf(PlannedPlace planned, LandUseMap map, float radius)
		{
			if (!planned.hasPad || planned.pad.patch < 0 || planned.pad.patch >= planned.patches.Count)
			{
				return null;
			}
			PlannedPatch patch = planned.patches[planned.pad.patch];
			PatchFrame frame = new PatchFrame(patch.centre, patch.east, radius);
			Vector2 at = planned.pad.at, facing = planned.pad.facing;
			Vector3 up = frame.Direction(at.x, at.y);
			return new PadPlan
			{
				place = planned.place, name = planned.pad.name, site = planned.pad.site, patch = planned.pad.patch, at = at, facing = facing,
				level = planned.pad.level, up = up, north = Vector3.ProjectOnPlane(frame.East * facing.x + frame.North * facing.y, up).normalized,
				serves = map.places[planned.place],
			};
		}

		/// The planned patches of a place, laid afresh, with its pad marked on the patch it stands in
		public static List<SettlementPatch> Patches(PlannedPlace planned, float radius)
		{
			List<SettlementPatch> patches = new List<SettlementPatch>();
			for (int k = 0; k < planned.patches.Count; k++)
			{
				SettlementPatch patch = planned.patches[k].ToPatch(radius);
				if (planned.hasPad && planned.pad.patch == k)
				{
					patch.hasPad = true;
					patch.padAt = planned.pad.at;
					patch.padFacing = planned.pad.facing;
					patch.padName = planned.pad.name;
				}
				patches.Add(patch);
			}

			return patches;
		}

		/// Every planned patch's footprint (its frame and hole), for the wild map and anything else that keeps clear
		public IEnumerable<(PatchFrame frame, Rect hole)> Footprints()
		{
			foreach (PlannedPlace place in places)
			{
				foreach (PlannedPatch patch in place.patches)
				{
					yield return (new PatchFrame(patch.centre, patch.east, radius), new Rect(patch.hole.x, patch.hole.y, patch.hole.z, patch.hole.w));
				}
			}
		}
	}
}
