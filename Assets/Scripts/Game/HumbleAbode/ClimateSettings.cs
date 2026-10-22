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
		[Tooltip("Air rises and rains at the equator and again at the polar front, and sinks dry between them and " +
		         "over the poles: that belt of sinking air near 30 degrees is where Earth keeps its great deserts. " +
		         "How much rain the driest latitude still gets (0 bone dry .. 1 as wet as the equator)")]
		[Range(0, 1)] public float rainFloor = 0.08f;
		[Tooltip("How many degrees of latitude the equator's rain belt reaches either side")]
		public float rainEquatorWidth = 18;
		[Tooltip("Latitude of the second rain belt, where warm and polar air meet (degrees)")]
		public float rainFrontLatitude = 58;
		[Tooltip("How many degrees of latitude that second belt reaches either side")]
		public float rainFrontWidth = 16;
		[Tooltip("How far inland the sea's damp reaches (m, the distance for it to fall to about a third). Scaled to " +
		         "this planet and not to Earth: Humble Abode is 6 km in radius, its land lies 518 m from the sea on " +
		         "average and nowhere more than 1,870 m, so Earth's hundreds of kilometres of continentality would " +
		         "make every place a shore and leave the dry belt no desert at all")]
		public float coastReach = 200;
		[Tooltip("How wet the sea can make the shore whatever the latitude brings (0 none .. 1 soaking), so a coast " +
		         "stays green inside the dry belt while the interior goes to sand")]
		[Range(0, 1)] public float coastDamp = 0.6f;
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
