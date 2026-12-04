using UnityEngine;

namespace Asteroids
{
	/// Everything about the belt that can be tuned, with defaults that look right in the game's solar system. It lives
	/// on the belt's component (made at load), so it can be tweaked in the inspector during play; the belt's layout is
	/// made once at start, the drawing settings apply live.
	[System.Serializable]
	public class AsteroidBeltSettings
	{
		[Header("Where")]
		// Relative to the sun, Humble Abode swings between 1,600 and about 1,904 km (e 0.087), its Hill sphere 157 km, so it
		// reaches out to about 2,061 km; Cyclops between 3,300 and about 4,158 km (e 0.115), its Hill sphere 720 km, so it
		// reaches in to about 2,580 km. The belt sits between, every rock included (soft edges, eccentricities): its rocks
		// span about 2,112 to 2,553 km (worked out by scale when the orbits were spread on 2026-11-22). See the README; the belt checks this at the start and logs it (CheckClearance)
		[Tooltip("Inner edge of the belt, distance from the sun (m)")]
		public float innerRadius = 2_200_000;
		[Tooltip("Outer edge (m)")]
		public float outerRadius = 2_450_000;
		[Tooltip("How softly the density falls off at each edge (m)")]
		public float edgeWidth = 20_000;
		[Tooltip("Spread of the rocks' inclinations (radians, Rayleigh): sets the belt's thickness, about ±radius x this")]
		public float inclinationSpread = 0.008f;
		[Tooltip("Spread of the rocks' eccentricities (Rayleigh)")]
		public float eccentricitySpread = 0.008f;
		public float maxEccentricity = 0.025f;

		[Header("Gaps (Kirkwood gaps: resonances with the heavy planet outside the belt)")]
		[Tooltip("The planet whose resonances clear the gaps")]
		public string resonanceBody = "Cyclops";
		[Tooltip("Resonances, as the rock's orbits : the planet's orbits. With Cyclops's orbit (a = 3,729 km) 2:1 is at about 2,349 km, " +
		         "splitting the belt in two; 7:3 is at 2,120 km, just inside its inner edge")]
		public Vector2Int[] resonances = { new(2, 1), new(7, 3) };
		[Tooltip("Half-width of each gap (m)")]
		public float gapHalfWidth = 9_000;
		[Range(0, 1)] public float gapDepth = 0.93f;

		[Header("Rocks")]
		public int seed = 280926;
		[Tooltip("How many rocks orbit in the belt (each costs nothing on the CPU; the GPU places them all every frame)")]
		public int rockCount = 250_000;
		[Tooltip("Families of rocks sharing an orbit: they stay together for ever (same period), as clumps")]
		public int clumpCount = 300;
		[Range(0, 1)] public float clumpShare = 0.75f;
		[Tooltip("A clump's size (m): its rocks wander this far from its centre, radially and in height; twice as far along the orbit")]
		public Vector2 clumpRadius = new(1_500, 5_000);
		// The rocks are window dressing, nearly all smaller than the ship (about 19 m long): a rock's radius is its largest
		// extent, so the biggest ordinary rock is 18 m across. A few boulders are about twice the ship's size. The hills
		// are the only bodies in the belt
		[Tooltip("The smallest and largest ordinary rocks (radius, m: the largest extent from the centre). Keep the largest " +
		         "under half the ship's length")]
		public float minRadius = 1;
		public float maxRadius = 9;
		[Tooltip("Power-law slope of the sizes: lower means more big rocks (the real belt is about 2.5; stylised flatter). " +
		         "At 1.2 over 1-9 m, half the rocks are under 1.7 m and about one in eight over 4 m")]
		public float sizeSlope = 1.2f;
		[Tooltip("Share of the rocks that are boulders, about twice the ship's size")]
		[Range(0, 0.2f)] public float boulderShare = 0.02f;
		[Tooltip("The boulders' sizes (radius, m)")]
		public Vector2 boulderRadius = new(15, 20);
		[Tooltip("A few hills, each at the heart of a clump: proper small bodies, built like Tumbling Bean (AsteroidHills), " +
		         "that can be landed on and flown to (radius before the terrain is built, m)")]
		public int hills = 5;
		public Vector2 hillRadius = new(2_500, 4_500);
		[Tooltip("The body whose shape and shading the hills copy, each with its own seed")]
		public string hillTemplate = "Tumbling Bean";
		[Tooltip("The hills' mesh resolutions (as a body's generator has them): lower than Tumbling Bean's, since they're " +
		         "several and built at load")]
		public CelestialBodyGenerator.ResolutionSettings hillResolution = new() { lod0 = 300, lod1 = 100, lod2 = 50, collider = 150 };
		[Tooltip("How many different rock shapes (meshes)")]
		[Range(1, 8)] public int meshVariants = 5;
		[Tooltip("The rocks' colours (a clump shares one: a family is made of the same stuff)")]
		public Color[] palette =
		{
			new(0.46f, 0.44f, 0.42f),   // grey
			new(0.5f, 0.42f, 0.33f),    // warm brown
			new(0.31f, 0.3f, 0.29f),    // dark carbon
			new(0.55f, 0.36f, 0.26f),   // rust
			new(0.63f, 0.61f, 0.57f),   // pale stone
			new(0.41f, 0.44f, 0.5f),    // blue-grey
		};
		public float[] paletteWeights = { 3, 2.5f, 2.5f, 1, 1, 0.6f };

		[Header("Drawing")]
		[Tooltip("A rock this many pixels across (radius) or more gets the detailed mesh")]
		public float detailPixels = 14;
		[Tooltip("Below this (radius, pixels) a rock is drawn as a dot (a lit disc) instead of a mesh")]
		public float impostorPixels = 2.5f;
		[Tooltip("The smallest a dot is drawn (radius, pixels): smaller rocks fade instead of shrinking, so they don't flicker")]
		public float impostorMinPixels = 1.1f;
		[Tooltip("Dots fainter than this (their share of a full dot) aren't drawn")]
		[Range(0, 1)] public float minCoverage = 0.001f;
		[Tooltip("Brightness of the dots relative to the lit meshes")]
		public float impostorBrightness = 2f;
		[Tooltip("How much bigger a bright, near dot is drawn (a dot about to become a mesh, fully lit, is this much wider again); " +
		         "far, faint dots stay their size")]
		public float dotGrowth = 0.8f;
		[Tooltip("A soft halo of light round the bright dots, for the bloom to pick up (0: none)")]
		[Range(0, 2)] public float dotHalo = 0.3f;
		[Tooltip("How soft a dot's edge is: 0 a hard disc, 1 a soft cone")]
		[Range(0, 1)] public float dotSoftness = 0.6f;
		[Tooltip("Rocks further than this aren't drawn (m)")]
		public float maxDrawDistance = 12_000_000;
		[Tooltip("Skip rocks outside the view of the camera being drawn (each camera places the rocks for itself)")]
		public bool frustumCulling = true;

		[Header("Glow (the belt as a band across the sky)")]
		[Tooltip("The belt's dust and unresolved rocks as a faint sunlit band: a ray-march through the belt's volume")]
		public bool glow = true;
		[Tooltip("How bright the band is looking straight through the belt's thickness at its densest, sunlit from the side " +
		         "(edge-on it's several times brighter, looking towards the sun brighter still)")]
		public float glowStrength = 0.05f;
		[Tooltip("How thick the glow's dust is, against the rocks' own thickness (inclinationSpread)")]
		public float glowThickness = 1.5f;
		[Tooltip("How strongly the dust scatters forwards (Henyey-Greenstein g): higher glows more looking towards the sun")]
		[Range(0, 0.95f)] public float glowForward = 0.6f;
		[Tooltip("The backward lobe (g, as a positive number): the rocks' own brightening with the sun behind the viewer")]
		[Range(0, 0.95f)] public float glowBack = 0.3f;
		[Tooltip("The forward lobe's share of the light (the rest is the backward lobe)")]
		[Range(0, 1)] public float glowForwardShare = 0.5f;
		[Tooltip("The glow ignores the belt closer than this to the camera (m; fading in from a quarter of it), so it never " +
		         "fogs the view where the rocks and gravel are drawn")]
		public float glowNearFade = 150_000;
		[Tooltip("How much of the glow is left with the camera in the thick of the belt (0: none, 1: all)")]
		[Range(0, 1)] public float glowInside = 0.3f;
		[Tooltip("Dusty streaks in the band: how much the noise varies its density")]
		[Range(0, 1)] public float glowNoise = 0.35f;
		[Tooltip("Size of the dusty streaks (m)")]
		public float glowNoiseScale = 25_000;
		[Tooltip("Samples along each ray through the belt: fewer is cheaper, more is smoother")]
		[Range(8, 64)] public int glowSteps = 28;

		[Header("Gravel round the camera")]
		[Tooltip("Small stones drifting round the camera inside the belt, so flying through it feels like being in it")]
		public int gravelCount = 24_000;
		[Tooltip("Size of the cube they fill round the camera (m); they fade out towards its edge")]
		public float gravelCell = 1_600;
		public Vector2 gravelRadius = new(0.2f, 5);

		[Header("Near the ship (real rocks)")]
		[Tooltip("Rocks whose surface comes within this of the ship or the astronaut become real objects with colliders (m)")]
		public float proxyRange = 600;
		[Range(4, 128)] public int maxProxies = 40;
		[Tooltip("How often the belt looks for rocks coming near (s)")]
		public float scanInterval = 0.2f;
		[Tooltip("A rock's surface gravity per metre of its radius: Humble Abode's density (12 m/s² at 6 km) is 0.002")]
		public float gravityPerMetre = 0.002f;
		[Tooltip("How far a rock's pull reaches, in its radii")]
		public float pullReach = 6;
	}
}
