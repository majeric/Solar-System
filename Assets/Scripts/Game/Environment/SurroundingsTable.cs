using System;
using UnityEngine;

/// One gas in a mixture, by volume
[Serializable]
public struct Gas
{
	[Tooltip("Chemical formula as shown on the HUD, e.g. N2, O2, CO2")]
	public string formula;
	[Tooltip("Share of the mixture by volume, in percent")]
	public float percent;

	public Gas(string formula, float percent)
	{
		this.formula = formula;
		this.percent = percent;
	}

	/// Share of the mixture as a fraction (0..1)
	public float Fraction => percent * 0.01f;
}

/// What one body's air and seas are made of, and how warm its air keeps it. The rest (where the air ends, how deep
/// the sea is) comes from the body's own settings: the atmosphere and ocean it's drawn with.
[Serializable]
public class BodyAir
{
	[Tooltip("The body's name (CelestialBody.bodyName)")]
	public string body;
	[Tooltip("Air pressure at the surface, in atmospheres (Earth's is 1). For a gas giant, unused: its envelope has its own")]
	public float surfacePressure = 1;
	[Tooltip("The air's gases, by volume (a star's: its plasma's)")]
	public Gas[] gases;
	[Tooltip("Kelvin the air's greenhouse effect adds to the surface: Earth 33, Venus about 500, none without air")]
	public float greenhouse = 33;
	[Tooltip("What its sea is called on the HUD")]
	public string liquid = "Water";
	[Tooltip("Density of the sea, kg/m³: how fast the pressure rises as you sink")]
	public float liquidDensity = 1000;
	[Tooltip("A fixed temperature for the sea in kelvin (lava). 0: it follows the air above it")]
	public float liquidTemperature;

	public BodyAir()
	{
	}

	public BodyAir(string body, float surfacePressure, float greenhouse, params Gas[] gases)
	{
		this.body = body;
		this.surfacePressure = surfacePressure;
		this.greenhouse = greenhouse;
		this.gases = gases;
	}

	public BodyAir Sea(string name, float density, float temperature = 0)
	{
		liquid = name;
		liquidDensity = density;
		liquidTemperature = temperature;
		return this;
	}
}

/// The make-up of every body's air, sea and plasma, keyed by body name, for Surroundings. Put one at
/// Resources/Surroundings to edit them (Create &gt; Celestial Body/Surroundings Table starts it with the defaults below);
/// without one, the defaults are used as they are. A body not listed gets a generic unbreathable air, a generic gas
/// giant's hydrogen and helium, or a generic star's plasma, whichever its kind needs.
[CreateAssetMenu(menuName = "Celestial Body/Surroundings Table")]
public class SurroundingsTable : ScriptableObject
{
	[Tooltip("The body whose distance from the sun counts as temperate: its sunshine warms the ground to Earth's " +
		"average. Every other body's warmth is scaled from it by distance")]
	public string homeBody = "Humble Abode";
	[Tooltip("If the home body isn't in the scene, this one stands in (the Real Solar System scene)")]
	public string fallbackHomeBody = "Earth";
	[Tooltip("The air the ship's life support keeps in its cabin")]
	public Gas[] cabinAir = Defaults.EarthAir;
	public BodyAir[] bodies = Defaults.Bodies();

	private void Reset()
	{
		homeBody = "Humble Abode";
		fallbackHomeBody = "Earth";
		cabinAir = Defaults.EarthAir;
		bodies = Defaults.Bodies();
	}

	/// The entry for a body, or null if it isn't listed
	public BodyAir Find(string bodyName)
	{
		if (bodies == null || string.IsNullOrEmpty(bodyName))
		{
			return null;
		}
		foreach (BodyAir entry in bodies)
		{
			if (entry != null && string.Equals(entry.body, bodyName, StringComparison.OrdinalIgnoreCase))
			{
				return entry;
			}
		}

		return null;
	}

	/// Stylised stand-ins: real values for the real solar system's bodies, guesses from their looks for the game's own
	public static class Defaults
	{
		public static Gas[] EarthAir => new[] { new Gas("N2", 78), new Gas("O2", 21), new Gas("Ar", 1) };
		public static Gas[] GasGiant => new[] { new Gas("H2", 86), new Gas("He", 13), new Gas("CH4", 1) };
		public static Gas[] IceGiant => new[] { new Gas("H2", 80), new Gas("He", 15), new Gas("CH4", 5) };
		public static Gas[] SunPlasma => new[] { new Gas("H", 73), new Gas("He", 25), new Gas("O", 1), new Gas("C", 1) };
		public static Gas[] DwarfPlasma => new[] { new Gas("H", 72), new Gas("He", 27), new Gas("Fe", 1) };

		/// A body with air that nobody has described: something thin and unbreathable
		public static readonly BodyAir UnknownAir = new("", 1, 20, new Gas("N2", 90), new Gas("CO2", 8), new Gas("Ar", 2));
		public static readonly BodyAir UnknownGasGiant = new BodyAir("", 1, 0, GasGiant).Sea("Liquid hydrogen", 700);
		public static readonly BodyAir UnknownSun = new("", 0, 0, SunPlasma);
		public static readonly BodyAir UnknownStar = new("", 0, 0, DwarfPlasma);

		public static BodyAir[] Bodies() => new[]
		{
			// The game's own system
			new BodyAir("Sun", 0, 0, SunPlasma),
			new BodyAir("Ember", 0, 0, DwarfPlasma),
			new BodyAir("Humble Abode", 1, 33, EarthAir),
			// Engineered air: a touch more oxygen than Earth's, for the gardens and the people working in them
			new BodyAir("Fair Weather", 1, 0, new Gas("N2", 76), new Gas("O2", 23), new Gas("Ar", 1)),
			// A murky, warm world with a sea: a lighter Venus
			new BodyAir("Cyclops", 2.5f, 90, new Gas("CO2", 60), new Gas("N2", 38), new Gas("SO2", 2)),
			// Airless twins with seas: one of lava, one of icy brine
			new BodyAir("Fiery Twin", 0, 0).Sea("Lava", 2700, 1400),
			new BodyAir("Icey Twin", 0, 0).Sea("Brine", 1100),
			new BodyAir("Sleeping Giant", 1, 0, GasGiant).Sea("Liquid hydrogen", 700),

			// The real solar system scene
			new BodyAir("Earth", 1, 33, EarthAir),
			new BodyAir("Venus", 90, 500, new Gas("CO2", 96.5f), new Gas("N2", 3.5f)),
			new BodyAir("Mars", 0.006f, 5, new Gas("CO2", 95), new Gas("N2", 3), new Gas("Ar", 2)),
			// Titan is colder than its sunshine alone would make it: its haze shades the ground
			new BodyAir("Titan", 1.5f, -10, new Gas("N2", 95), new Gas("CH4", 5)).Sea("Liquid methane", 450),
			new BodyAir("Jupiter", 1, 0, GasGiant).Sea("Liquid hydrogen", 700),
			new BodyAir("Saturn", 1, 0, new Gas("H2", 96), new Gas("He", 3), new Gas("CH4", 1)).Sea("Liquid hydrogen", 700),
			new BodyAir("Uranus", 1, 0, IceGiant).Sea("Water-ammonia", 1100),
			new BodyAir("Neptune", 1, 0, IceGiant).Sea("Water-ammonia", 1100),
		};
	}
}
