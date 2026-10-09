using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// The site search: finds each planet's sites (PlanetSites, on the shape) once, on purpose, by scoring candidate
/// centres over the shape's raw heights against each site's needs, and bakes them into the asset, so nothing searches
/// at load. Deterministic: the same shape and seed give the same sites. Also draws the baked sites on the planets in
/// the Scene view.
public static class SiteBaker
{
	/// More candidates than this for one site and the spacing is widened to fit
	private const int MaxCandidates = 40000;

	[MenuItem("Heliopause/Sites/Bake sites")]
	private static void BakeMenu()
	{
		Debug.Log(BakeAll());
	}

	/// Bake the sites of every planet in the open scenes whose shape has a sites asset; returns the log
	public static string BakeAll()
	{
		StringBuilder log = new StringBuilder();
		HashSet<PlanetSites> done = new HashSet<PlanetSites>();
		foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			CelestialBodySettings settings = SettingsOf(body);
			if (!settings || !settings.shape || !settings.shape.sites || !done.Add(settings.shape.sites))
			{
				continue;
			}
			log.AppendLine(body.bodyName + ": " + Bake(settings.shape, settings.shading, body.radius));
		}

		return log.Length > 0 ? log.ToString() : "Sites: no planet in the open scenes has a sites asset on its shape";
	}

	/// A body's settings: its generator's in play, its placeholder's in edit mode
	public static CelestialBodySettings SettingsOf(CelestialBody body)
	{
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>(true);
		if (generator && generator.body)
		{
			return generator.body;
		}
		BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
		return placeholder ? placeholder.bodySettings : null;
	}

	/// Bake one shape's sites for a planet of this radius (m); returns the log
	public static string Bake(CelestialBodyShape shape, CelestialBodyShading shading, float bodyRadius)
	{
		PlanetSites asset = shape.sites;
		if (!asset)
		{
			return "no sites asset on the shape";
		}

		StringBuilder log = new StringBuilder();
		float sea = SeaRadius(shape, shading, bodyRadius);
		log.AppendLine($"sea {sea:F1} m, radius {bodyRadius:F0} m, seed {shape.seed}");
		List<Vector3> taken = new List<Vector3>();
		List<float> takenReach = new List<float>();
		foreach (PlanetSite site in asset.sites)
		{
			site.found = false;
			Find(shape, site, bodyRadius, sea, taken, takenReach, log);
			if (site.found)
			{
				taken.Add(site.direction);
				takenReach.Add(site.needs.fromOthers);
			}
		}

		asset.bodyRadius = bodyRadius;
		asset.seaRadius = sea;
		asset.shapeSeed = shape.seed;
		EditorUtility.SetDirty(asset);
		AssetDatabase.SaveAssetIfDirty(asset);
		return log.ToString();
	}

	/// The sea's radius as the generator has it (the ocean level between the lowest ground and the radius); 0 with no sea
	private static float SeaRadius(CelestialBodyShape shape, CelestialBodyShading shading, float bodyRadius)
	{
		if (!shading || !shading.hasOcean)
		{
			return 0;
		}
		if (shading.oceanLevel >= 1)
		{
			return bodyRadius;
		}

		// The lowest ground from a spread of directions (the generator takes its mesh's lowest vertex)
		const int count = 200000;
		Vector3[] dirs = new Vector3[count];
		float golden = Mathf.PI * (3 - Mathf.Sqrt(5));
		for (int i = 0; i < count; i++)
		{
			float y = 1 - 2 * (i + 0.5f) / count;
			float r = Mathf.Sqrt(1 - y * y);
			dirs[i] = new Vector3(Mathf.Cos(golden * i) * r, y, Mathf.Sin(golden * i) * r);
		}
		float lowest = float.MaxValue;
		foreach (float h in RawHeights(shape, dirs))
		{
			lowest = Mathf.Min(lowest, h);
		}

		return Mathf.Lerp(lowest, 1, shading.oceanLevel) * bodyRadius;
	}

	/// The shape's own heights (multiples of the radius, no terraces) for the directions, in batches
	public static float[] RawHeights(CelestialBodyShape shape, Vector3[] directions)
	{
		const int batch = 1 << 20;
		float[] result = new float[directions.Length];
		ComputeBuffer buffer = null;
		try
		{
			// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
			ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
			shape.CalculateRawHeights(buffer);
			for (int start = 0; start < directions.Length; start += batch)
			{
				int count = Mathf.Min(batch, directions.Length - start);
				Vector3[] slice = new Vector3[count];
				System.Array.Copy(directions, start, slice, 0, count);
				ComputeHelper.CreateStructuredBuffer(ref buffer, slice);
				float[] heights = shape.CalculateRawHeights(buffer);
				System.Array.Copy(heights, 0, result, start, count);
			}
		}
		finally
		{
			ComputeHelper.Release(buffer);
			shape.ReleaseBuffers();
		}

		return result;
	}

	/// East and north at a direction (the spin axis is the planet's local y)
	public static void Tangents(Vector3 up, out Vector3 east, out Vector3 north)
	{
		east = Vector3.Cross(Vector3.up, up);
		if (east.sqrMagnitude < 1e-8f)
		{
			east = Vector3.Cross(Vector3.forward, up);
		}
		east.Normalize();
		north = Vector3.Cross(up, east);
	}

	/// The direction x metres east and y north of a centre, along the sphere
	private static Vector3 Offset(Vector3 centre, Vector3 east, Vector3 north, float x, float y, float radius)
	{
		float d = Mathf.Sqrt(x * x + y * y);
		if (d <= 0)
		{
			return centre;
		}
		float a = d / radius;
		return (centre * Mathf.Cos(a) + (east * x + north * y) / d * Mathf.Sin(a)).normalized;
	}

	/// Candidate centres: rows of latitude across the band, each row spaced by the step, all turned by an offset drawn
	/// from the seed
	private static List<Vector3> Candidates(SiteNeeds needs, float radius, int seed)
	{
		float lat0 = Mathf.Min(needs.latitude.x, needs.latitude.y) * Mathf.Deg2Rad;
		float lat1 = Mathf.Max(needs.latitude.x, needs.latitude.y) * Mathf.Deg2Rad;
		float step = Mathf.Max(1, needs.step) / radius;
		for (int attempt = 0; attempt < 8; attempt++)
		{
			int rows = Mathf.Max(1, Mathf.RoundToInt((lat1 - lat0) / step) + 1);
			float total = 0;
			for (int r = 0; r < rows; r++)
			{
				float lat = rows == 1 ? lat0 : Mathf.Lerp(lat0, lat1, r / (rows - 1f));
				total += Mathf.Max(1, Mathf.Floor(2 * Mathf.PI * Mathf.Cos(lat) / step));
			}
			if (total <= MaxCandidates)
			{
				break;
			}
			step *= Mathf.Sqrt(total / MaxCandidates) * 1.01f;
		}

		float turn = new System.Random(seed).Next(0, 1 << 20) / (float)(1 << 20);
		List<Vector3> result = new List<Vector3>();
		int rowCount = Mathf.Max(1, Mathf.RoundToInt((lat1 - lat0) / step) + 1);
		for (int r = 0; r < rowCount; r++)
		{
			float lat = rowCount == 1 ? lat0 : Mathf.Lerp(lat0, lat1, r / (rowCount - 1f));
			int n = Mathf.Max(1, Mathf.FloorToInt(2 * Mathf.PI * Mathf.Cos(lat) / step));
			for (int k = 0; k < n; k++)
			{
				float lon = (k + turn) / n * 2 * Mathf.PI;
				result.Add(new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon)));
			}
		}

		return result;
	}

	/// Sample offsets (m east, m north) in rings: a centre, then rings at each radius with points spaced about evenly
	private static void Rings(List<Vector2> into, float[] radii, int pointsPerRing0)
	{
		for (int i = 0; i < radii.Length; i++)
		{
			int n = pointsPerRing0 * (i + 1);
			for (int k = 0; k < n; k++)
			{
				float a = (k + 0.5f * (i % 2)) / n * 2 * Mathf.PI;
				into.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radii[i]);
			}
		}
	}

	/// The search for one site: every candidate scored over its footprint (a plane fitted to the raw ground for its
	/// lean, the highest less the lowest for its relief, the mean for its terrace), kept dry out to the coast distance
	private static void Find(CelestialBodyShape shape, PlanetSite site, float radius, float sea, List<Vector3> taken, List<float> takenReach, StringBuilder log)
	{
		SiteNeeds needs = site.needs;
		List<Vector3> centres = Candidates(needs, radius, shape.seed);

		List<Vector2> foot = new List<Vector2> { Vector2.zero };
		float r0 = needs.radius;
		Rings(foot, new[] { r0 * 0.25f, r0 * 0.5f, r0 * 0.75f, r0 }, 6);
		// Rings that must be dry: half way across the shoulder, the shoulder's outer edge (which also sets how steep
		// the shoulder is), and the coast distance
		List<Vector2> dry = new List<Vector2>();
		List<bool> edge = new List<bool>();
		float shoulderEnd = r0 + needs.shoulder;
		List<float> dryRings = new List<float> { r0 + needs.shoulder * 0.5f, shoulderEnd };
		if (needs.fromCoast > shoulderEnd)
		{
			dryRings.Add(needs.fromCoast);
		}
		for (int ringIndex = 0; ringIndex < dryRings.Count; ringIndex++)
		{
			float ring = dryRings[ringIndex];
			int n = Mathf.Clamp(Mathf.CeilToInt(2 * Mathf.PI * ring / 30), 16, 64);
			for (int k = 0; k < n; k++)
			{
				float a = k / (float)n * 2 * Mathf.PI;
				dry.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring);
				edge.Add(ringIndex == 1);
			}
		}

		int per = foot.Count + dry.Count;
		Vector3[] dirs = new Vector3[centres.Count * per];
		for (int c = 0; c < centres.Count; c++)
		{
			Tangents(centres[c], out Vector3 east, out Vector3 north);
			for (int i = 0; i < foot.Count; i++)
			{
				dirs[c * per + i] = Offset(centres[c], east, north, foot[i].x, foot[i].y, radius);
			}
			for (int i = 0; i < dry.Count; i++)
			{
				dirs[c * per + foot.Count + i] = Offset(centres[c], east, north, dry[i].x, dry[i].y, radius);
			}
		}
		float[] raw = RawHeights(shape, dirs);

		float sxx = 0, syy = 0;
		foreach (Vector2 p in foot)
		{
			sxx += p.x * p.x;
			syy += p.y * p.y;
		}

		int best = -1, passed = 0;
		float bestScore = float.MinValue, bestMean = 0, bestSlope = 0, bestRelief = 0, bestShoulder = 0;
		float maxTan = Mathf.Tan(needs.maxSlope * Mathf.Deg2Rad);
		for (int c = 0; c < centres.Count; c++)
		{
			bool clear = true;
			for (int t = 0; t < taken.Count && clear; t++)
			{
				float apart = Mathf.Max(needs.fromOthers, takenReach[t]) / radius;
				clear = Vector3.Dot(centres[c], taken[t]) < Mathf.Cos(apart);
			}
			if (!clear)
			{
				continue;
			}

			float sum = 0, lo = float.MaxValue, hi = float.MinValue, gx = 0, gy = 0;
			for (int i = 0; i < foot.Count; i++)
			{
				float h = raw[c * per + i] * radius - sea;
				sum += h;
				lo = Mathf.Min(lo, h);
				hi = Mathf.Max(hi, h);
				gx += h * foot[i].x;
				gy += h * foot[i].y;
			}
			float mean = sum / foot.Count;
			float lean = Mathf.Sqrt(gx / sxx * (gx / sxx) + gy / syy * (gy / syy));
			if (lo <= 0 || mean < needs.aboveSea || lean > maxTan)
			{
				continue;
			}

			float terrace = Mathf.Max(mean, needs.aboveSea);
			// The land at the shoulder's outer edge against the terrace: the shoulder's steepest is about 15/8 of the
			// average slope across it (smootherstep's)
			float worstOuter = 0;
			for (int i = 0; i < dry.Count && clear; i++)
			{
				float h = raw[c * per + foot.Count + i] * radius - sea;
				clear = h > 0;
				if (edge[i])
				{
					worstOuter = Mathf.Max(worstOuter, Mathf.Abs(h - terrace));
				}
			}
			float shoulderSlope = Mathf.Atan(1.875f * worstOuter / Mathf.Max(1, needs.shoulder)) * Mathf.Rad2Deg;
			if (!clear || shoulderSlope > needs.maxShoulder)
			{
				continue;
			}

			passed++;
			float relief = hi - lo;
			float score = mean / (1 + relief / Mathf.Max(0.1f, needs.reliefScale));
			if (score > bestScore)
			{
				bestScore = score;
				best = c;
				bestMean = terrace;
				bestSlope = Mathf.Atan(lean) * Mathf.Rad2Deg;
				bestRelief = relief;
				bestShoulder = shoulderSlope;
			}
		}

		if (best < 0)
		{
			log.AppendLine($"  {site.name}: none of {centres.Count} candidates meets its needs");
			return;
		}

		Vector3 d = centres[best];
		site.found = true;
		site.direction = d;
		site.height = (sea + bestMean) / radius;
		site.aboveSea = bestMean;
		site.latLong = new Vector2(Mathf.Asin(d.y) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
		site.slopeAndRelief = new Vector2(bestSlope, bestRelief);
		log.AppendLine($"  {site.name}: lat {site.latLong.x:F3} long {site.latLong.y:F2} ({d.x:F5}, {d.y:F5}, {d.z:F5}), terrace {bestMean:F1} m above the sea; " +
			$"raw ground leaned {bestSlope:F1} deg with {bestRelief:F1} m relief over the footprint, shoulder at most {bestShoulder:F1} deg; " +
			$"{passed} of {centres.Count} candidates met its needs");
	}

	/// The baked sites on the planet in the Scene view: the terrace's edge (green; red if the shape's seed has changed
	/// since the bake), the shoulder's (yellow), and a mast with the site's name
	[DrawGizmo(GizmoType.NonSelected | GizmoType.Selected)]
	private static void DrawSites(CelestialBody body, GizmoType type)
	{
		CelestialBodySettings settings = SettingsOf(body);
		PlanetSites asset = settings && settings.shape ? settings.shape.sites : null;
		if (!asset || !asset.showGizmos || asset.bodyRadius <= 0)
		{
			return;
		}

		Transform t = body.transform;
		bool stale = asset.shapeSeed != settings.shape.seed;
		foreach (PlanetSite site in asset.sites)
		{
			if (!site.found)
			{
				continue;
			}
			float scale = body.radius / asset.bodyRadius;
			Vector3 up = t.TransformDirection(site.direction);
			Vector3 centre = t.TransformPoint(site.direction * site.height * body.radius);
			Handles.color = stale ? Color.red : Color.green;
			Handles.DrawWireDisc(centre, up, site.needs.radius * scale, 2);
			Handles.color = Color.yellow;
			Handles.DrawWireDisc(centre, up, (site.needs.radius + site.needs.shoulder) * scale, 1);
			Handles.DrawLine(centre, centre + up * 300 * scale, 2);
			Handles.Label(centre + up * 300 * scale, site.name + (stale ? " (stale: bake sites)" : ""));
		}
	}
}
