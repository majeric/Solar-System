using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HumbleAbode
{
	/// Plans every settlement on Humble Abode from the planet's own heights (read on the GPU, in edit mode) into
	/// Assets/Resources/HumbleAbode/Settlements.json (SettlementPlans): each village's, town's and city's patches and the
	/// landing pad built into it. Needs the land use; the wild map reads it, so bake that afterwards. Bake surface runs
	/// the whole chain in its one order: sites, land use, settlements, the landing pad, the ruins, the wild map.
	public static class SettlementPlanBaker
	{
		public const string Output = "Assets/Resources/" + SettlementPlans.ResourcePath + ".json";

		[MenuItem("Heliopause/Humble Abode/Plan settlements")]
		private static void BakeMenu()
		{
			if (EditorApplication.isPlaying)
			{
				Debug.LogWarning("Settlements: not while playing");
				return;
			}
			Debug.Log(Bake());
		}

		[MenuItem("Heliopause/Humble Abode/Bake surface (sites, land use, settlements, pad, ruins, wild map)")]
		private static void BakeSurfaceMenu()
		{
			if (EditorApplication.isPlaying)
			{
				Debug.LogWarning("Humble Abode: not while playing");
				return;
			}
			Debug.Log(BakeSurface("Temp/WildMap.png"));
		}

		/// Everything on Humble Abode's surface that's baked, in the order each needs the one before: the sites
		/// (terraces in the heights), the coast field (how far each place is from the sea, from the heights alone), the
		/// land use (reads the elevator's site), the settlements (on the land use), the landing pad's kit, the ruins
		/// (clear of the settlements), and the wild map (reads the coast field, keeps off the settlements and the
		/// ruins). Returns the logs.
		public static string BakeSurface(string wildPicture)
		{
			StringBuilder log = new StringBuilder();
			log.AppendLine(SiteBaker.BakeAll());
			log.AppendLine(CoastMapBaker.Bake(null));
			log.AppendLine(LandUseBaker.Bake(null));
			log.AppendLine(Bake());
			log.AppendLine(LandingPadBaker.Bake());
			log.AppendLine(RuinPlanBaker.Bake());
			log.AppendLine(WildMapBaker.Bake(wildPicture));
			return log.ToString();
		}

		/// Plans the settlements; returns the log
		public static string Bake()
		{
			if (!LandUseBaker.FindPlanet(out CelestialBodyShape shape, out _, out float radius))
			{
				return "Settlements: no " + LandUseBaker.BodyName + " with a shape";
			}
			LandUseMap.Forget();
			LandUseMap map = LandUseMap.Load();
			if (map == null)
			{
				return "Settlements: bake the land use first";
			}

			Stopwatch watch = Stopwatch.StartNew();
			float sea = radius;
			float[] Heights(Vector3[] directions) => LandUseBaker.ReadHeights(shape, directions, radius);

			// Room already taken: the elevator's terrace and its shoulder
			List<(PatchFrame frame, Rect outer)> claims = new List<(PatchFrame frame, Rect outer)>();
			if (shape.sites && shape.sites.TryGet(SpaceElevator.SiteName, out PlanetSite site))
			{
				SiteBaker.Tangents(site.direction.normalized, out Vector3 east, out _);
				float reach = site.needs.radius + site.needs.shoulder;
				claims.Add((new PatchFrame(site.direction, east, radius), new Rect(-reach, -reach, 2 * reach, 2 * reach)));
			}

			map.RegionAt(Vector3.up);
			SettlementPlans plans = SettlementPlans.Plan(map, sea, radius, Heights, claims);
			Directory.CreateDirectory(Path.GetDirectoryName(Output));
			File.WriteAllText(Output, JsonUtility.ToJson(plans, true));
			AssetDatabase.ImportAsset(Output);
			SettlementPlans.Reload();

			int pads = 0, patches = 0;
			foreach (PlannedPlace place in plans.places)
			{
				pads += place.hasPad ? 1 : 0;
				patches += place.patches.Count;
			}
			return $"Settlements: {plans.places.Count} planned ({patches} patches, {pads} pads) in {watch.ElapsedMilliseconds} ms -> {Output}\n  " +
			       string.Join("\n  ", plans.log);
		}
	}
}
