using UnityEngine;

namespace HumbleAbode
{
	/// The climate table's numbers, with defaults for Humble Abode (radius 6,000 m, a 15° tilt, ice caps from 66°).
	/// Shared by everything that reads the bands, so a change here moves the forests, farms and houses together.
	[System.Serializable]
	public class ClimateSettings
	{
		[Header("Bands")]
		[Tooltip("Where the bands meet, in degrees of latitude: Tropical | Warm | Temperate | Boreal | Polar. The tropics " +
		         "reach 15° because the axis is tilted 15° (the sun stands overhead within them); the polar band starts " +
		         "at the ice caps' edge, 66°")]
		public Vector4 bandEdges = new(15, 35, 55, 66);
		[Tooltip("Half-width of the blend across each band edge (degrees): within it, neighbouring bands mingle")]
		public float edgeBlend = 3;
		[Tooltip("How far the band edges wander either way (degrees, about ±half this), so no edge follows a parallel")]
		public float edgeNoise = 10;
		[Tooltip("Size of the edges' wandering, as a distance over the ground (m)")]
		public float edgeNoiseScale = 1500;

		[Header("Height")]
		[Tooltip("Height makes a place colder: degrees of latitude added per 100 m above the sea. At 6, a 300 m hill in " +
		         "the temperate band grows boreal forest on top. (Earth's lapse rate is about 9° per km; the planet is " +
		         "small, so it's steeper here)")]
		public float lapse = 6;

		[Header("Wetness")]
		[Tooltip("How far inland the sea's damp reaches (m, the distance for it to fall to about a third)")]
		public float coastReach = 1500;
		[Tooltip("Wetness far from the sea (0 dry .. 1 wet); by the sea it's 1")]
		[Range(0, 1)] public float inlandWetness = 0.3f;
		[Tooltip("How much a noise moves the wetness up or down (about ±half this), so each band has damp and dry country")]
		public float wetNoise = 0.5f;

		[Header("Ice")]
		[Tooltip("Latitude where the polar ice cap begins (degrees). Match the planet's shading (CelestialBodyShading." +
		         "iceLatitude); the scatter reads it from there when it can")]
		public float iceLatitude = 66;
		[Tooltip("Nothing grows within this many degrees of the ice edge, fading in (the shader's edge has its own noise)")]
		public float iceMargin = 1.5f;
		[Tooltip("How far the ice edge used here wanders (degrees, about ±half this)")]
		public float iceNoise = 2;

		[Header("Planet")]
		[Tooltip("The planet's radius (m): turns the noise scales, given in metres, into directions")]
		public float planetRadius = 6000;
		public int seed = 290926;
	}
}
