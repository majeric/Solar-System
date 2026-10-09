using System.Collections.Generic;
using UnityEngine;

/// What a big thing (the space elevator, a spaceport) needs of the ground it stands on. The site search (Heliopause &gt;
/// Sites &gt; Bake sites) scores candidates over the shape's raw heights against these.
[System.Serializable]
public class SiteNeeds
{
	[Tooltip("Latitude band the centre may lie in (degrees, south negative); 0 to 0 is the equator")]
	public Vector2 latitude = Vector2.zero;
	[Tooltip("Radius of the flat terrace (m): the thing's footprint plus a margin")]
	public float radius = 125;
	[Tooltip("Width of the smooth shoulder from the terrace's edge to the untouched land round it (m)")]
	public float shoulder = 100;
	[Tooltip("Least height of the terrace above the sea (m)")]
	public float aboveSea = 20;
	[Tooltip("Steepest the raw ground may lean across the footprint, as a plane fitted to it (degrees)")]
	public float maxSlope = 10;
	[Tooltip("Steepest the shoulder may come out, from how far the land at its outer edge lies above or below the terrace (degrees)")]
	public float maxShoulder = 20;
	[Tooltip("Relief across the raw footprint (highest less lowest, m) that halves a candidate's score: smaller favours flat ground over high ground")]
	public float reliefScale = 10;
	[Tooltip("Least distance from the centre to the sea (m); the terrace and its shoulder are always kept dry")]
	public float fromCoast = 400;
	[Tooltip("Least distance from this site's centre to any other site's (m)")]
	public float fromOthers = 2000;
	[Tooltip("Spacing of the candidate centres (m)")]
	public float step = 25;
}

/// One site: what it needs, and where the bake put it
[System.Serializable]
public class PlanetSite
{
	public string name = "Site";
	public SiteNeeds needs = new();

	[Header("Baked (Heliopause > Sites > Bake sites)")]
	public bool found;
	[Tooltip("The terrace's centre: a unit direction in the planet's own frame")]
	public Vector3 direction;
	[Tooltip("The terrace's height as a multiple of the planet's radius, as the shape's heights are")]
	public float height;
	[Tooltip("The terrace's height above the sea (m), for reading")]
	public float aboveSea;
	[Tooltip("Latitude and longitude of the centre (degrees), for reading")]
	public Vector2 latLong;
	[Tooltip("The raw ground's lean across the footprint before the terrace (degrees), and its relief (m)")]
	public Vector2 slopeAndRelief;
}

/// A planet's sites: flat terraces built into its terrain for big things, found once by the site search and baked here.
/// The shape's height pass (CelestialBodyShape.CalculateHeights) blends each found site to its terrace after the
/// shape's own heights, so the drawn mesh, the collider, the colouring and every bake see the same ground.
[CreateAssetMenu(menuName = "Celestial Body/Planet Sites")]
public class PlanetSites : ScriptableObject
{
	private static readonly int NumVerticesId = Shader.PropertyToID("numVertices");
	private static readonly int NumSitesId = Shader.PropertyToID("numSites");
	private static readonly int VerticesId = Shader.PropertyToID("vertices");
	private static readonly int HeightsId = Shader.PropertyToID("heights");
	private static readonly int SitesId = Shader.PropertyToID("sites");

	[Tooltip("The pad pass (SitePads.compute)")]
	public ComputeShader padCompute;
	[Tooltip("Draw the sites' terraces and shoulders on the planet in the Scene view")]
	public bool showGizmos = true;
	public List<PlanetSite> sites = new();

	[Header("Baked")]
	[Tooltip("The planet's radius the sites were baked for (m): the terraces' sizes are turned into angles with it")]
	public float bodyRadius;
	[Tooltip("The sea's radius at the bake (m)")]
	public float seaRadius;
	[Tooltip("The shape's seed at the bake: a different seed means the sites need baking again")]
	public int shapeSeed;

	private ComputeBuffer _siteBuffer;

	/// A found site by name
	public bool TryGet(string siteName, out PlanetSite site)
	{
		foreach (PlanetSite s in sites)
		{
			if (s.found && s.name == siteName)
			{
				site = s;
				return true;
			}
		}

		site = null;
		return false;
	}

	/// Blend the heights (multiples of the radius, one per vertex direction) to each found site's terrace, on the GPU
	public void Apply(ComputeBuffer vertices, ComputeBuffer heights)
	{
		if (!padCompute || bodyRadius <= 0 || vertices == null || heights == null)
		{
			return;
		}

		List<Vector4> data = new List<Vector4>();
		foreach (PlanetSite site in sites)
		{
			if (!site.found)
			{
				continue;
			}
			data.Add(new Vector4(site.direction.x, site.direction.y, site.direction.z, site.height));
			data.Add(new Vector4(site.needs.radius / bodyRadius, Mathf.Max(1, site.needs.shoulder) / bodyRadius, 0, 0));
		}
		if (data.Count == 0)
		{
			return;
		}

		ComputeHelper.CreateStructuredBuffer(ref _siteBuffer, data.ToArray());
		padCompute.SetBuffer(0, VerticesId, vertices);
		padCompute.SetBuffer(0, HeightsId, heights);
		padCompute.SetBuffer(0, SitesId, _siteBuffer);
		padCompute.SetInt(NumVerticesId, vertices.count);
		padCompute.SetInt(NumSitesId, data.Count / 2);
		ComputeHelper.Run(padCompute, vertices.count);
	}

	public void ReleaseBuffers()
	{
		ComputeHelper.Release(_siteBuffer);
		_siteBuffer = null;
	}

	private void OnDisable()
	{
		ReleaseBuffers();
	}

#if UNITY_EDITOR
	/// A new asset finds the pad pass by itself
	private void Reset()
	{
		string[] found = UnityEditor.AssetDatabase.FindAssets("SitePads t:ComputeShader");
		if (found.Length > 0)
		{
			padCompute = UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(UnityEditor.AssetDatabase.GUIDToAssetPath(found[0]));
		}
	}
#endif
}
