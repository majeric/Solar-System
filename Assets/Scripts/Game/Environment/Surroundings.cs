using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// What a point is immersed in
public enum Medium
{
	Vacuum,
	/// A planet's atmosphere, a habitat's air, or a sealed cabin's
	Air,
	/// A sea: water, lava, brine, or a gas giant's liquid layer
	Liquid,
	/// A gas giant's deep envelope of gas, below its cloud tops
	Envelope,
	/// Inside a star
	Plasma
}

/// What surrounds any point in the world: the medium, its pressure, temperature and make-up, and how warm a suit or
/// a hull at that point gets. Everything that needs to know "what's out there" asks here: the HUD's readouts, the
/// cabin's air (ShipCabin), and sound, which travels only through a medium (see Hear).
///
/// The model is simple and explainable rather than a simulation:
/// - Warmth comes from starlight. The home body (Humble Abode) sits at the distance where sunshine alone would give
///   Earth's 255 K; anywhere else scales from that with the inverse square of distance. The red dwarf Ember adds its
///   own, far fainter light.
/// - A planet's air adds its greenhouse warming, swings between day and night (less under thick air, less over sea),
///   and cools with height, a third colder at the top of the atmosphere than at the ground.
/// - In vacuum there is no air temperature; a surface there is heated only by the light falling on it: about +120 °C
///   in full sunshine at the home distance (a dark plate facing the sun), and -150 °C in shadow, where it keeps only a
///   little of its own heat.
/// - Seas take the average warmth of the air above them, never below freezing at the top, settling to 4 °C deep down;
///   their pressure grows with depth from the weight of the liquid.
/// - A gas giant's envelope grows denser and hotter towards its liquid layer; a star's plasma, towards its core.
public static class Surroundings
{
	public struct Conditions
	{
		public Medium medium;
		/// The medium's name for the HUD: "Vacuum", "Air", "Water", "Liquid hydrogen", "Plasma"...
		public string name;
		/// Atmospheres (Earth's sea level is 1)
		public float pressure;
		/// Kelvin, of the medium itself (NaN in vacuum, which has none)
		public float temperature;
		/// Kelvin a suit's or hull's outer surface settles at here
		public float surfaceTemperature;
		/// The gases, by volume (null in vacuum and in a liquid)
		public Gas[] gases;
		public bool breathable;
		/// Whether the sun reaches this point (not eclipsed by a body, not on its night side)
		public bool sunlit;
		/// The body whose air, sea or plasma it is (the nearest one in vacuum)
		public CelestialBody body;
		/// Metres below the surface of a liquid (0 elsewhere)
		public float depth;
		/// These are the ship's cabin's conditions, and whether its hatch (later, its airlock) is shut
		public bool inCabin;
		public bool cabinSealed;

		/// Sound travels through anything but vacuum
		public bool CarriesSound => medium != Medium.Vacuum;

		/// A medium that pours into an open cabin and fills it, so the view inside is thick with it
		public bool Fills => medium == Medium.Liquid || medium == Medium.Envelope || medium == Medium.Plasma;
	}

	// ---- the numbers behind the model
	private const float PascalsPerAtmosphere = 101325;
	/// Sunshine alone, at the home distance, averaged over a spinning planet (Earth's, with its albedo)
	private const float HomeEquilibrium = 255;
	/// A dark plate facing the sun at the home distance, (1361 W/m² / σ)^¼
	private const float SunlitPlate = 394;
	/// A surface in shadow in vacuum, keeping a little of its own heat
	private const float ShadowPlate = 123;
	/// The ship's life support keeps its cabin at 21 °C
	public const float CabinTemperature = 294;
	/// Below a tenth of an atmosphere, sunshine and shadow matter more to a surface than the air touching it
	private const float ThinAir = 0.1f;
	private const float Freezing = 271;
	private const float DeepWater = 277;
	/// Metres over which a sea settles to its deep temperature
	private const float Thermocline = 200;
	/// Air thinner than this reads as vacuum (the top of an atmosphere fades to nothing)
	private const float VacuumPressure = 0.0005f;
	/// A gas giant's envelope: pressure at the cloud tops, and how many tenfold rises down to the liquid
	private const float CloudTopPressure = 0.1f;
	private const float EnvelopeDecades = 4;
	private const float EnvelopeHeating = 2000;
	/// A star: pressure at the visible surface, tenfold rises to the core, surface and core temperatures
	private const float PhotospherePressure = 0.1f;
	private const float StarDecades = 12;
	private const float SunSurface = 5800, SunCore = 15e6f;
	private const float DwarfSurface = 3100, DwarfCore = 5e6f;
	/// The red dwarf's light relative to the sun's. Its scene light is brighter than this (it's there to be seen), but
	/// a real red dwarf of its mass gives out about a hundredth of the sun's light
	private const float DwarfLuminosity = 0.01f;
	/// Without a home body to measure from, the home distance in sun radii (Humble Abode's, 980 km from a 45 km sun)
	private const float HomeDistanceInSunRadii = 22;

	// ---- data
	private static SurroundingsTable _table;
	private static readonly Dictionary<CelestialBody, CelestialBodyGenerator> Generators = new();
	private static float _homeDistance;
	private static CelestialBody _homeSun;
	private static readonly CelestialBody[] NoBodies = new CelestialBody[0];

	/// The make-up of every body's air and seas: Resources/Surroundings if there is one, else the built-in defaults
	public static SurroundingsTable Table
	{
		get
		{
			if (!_table)
			{
				_table = Resources.Load<SurroundingsTable>("Surroundings");
				if (!_table)
				{
					_table = ScriptableObject.CreateInstance<SurroundingsTable>();
					_table.hideFlags = HideFlags.DontSave;
				}
			}

			return _table;
		}
	}

	/// What's around a point, taking the ships' cabins into account: inside it, the cabin's own air (or whatever came
	/// in through the open hatch). Points are physics positions (a rigidbody's position), like the rest of the game's
	/// queries.
	public static Conditions At(Vector3 point)
	{
		ShipCabin cabin = ShipCabin.Containing(point);
		if (cabin)
		{
			return cabin.Conditions;
		}

		return Outside(point);
	}

	/// What's around a point in the world, ignoring the ship: what its hull touches, or what waits past the hatch
	public static Conditions Outside(Vector3 point)
	{
		CelestialBody[] bodies = Bodies;
		// light: what falls on this very point (nothing in shadow), for bare surfaces. warmth: the same without
		// shadows, for air and seas, which hold their heat through a night or an eclipse (the day/night swing is added
		// separately)
		float light = Starlight(point, bodies, out bool sunlit, out CelestialBody sun, out float warmth);
		Conditions c = new Conditions { sunlit = sunlit, temperature = float.NaN };

		// A station's rooms, or an airlock's collar: their own air, whatever is outside the walls
		if (PressurisedVolumes.Contains(point))
		{
			FillStationAir(ref c, NearestSurface(point, bodies));
			return c;
		}

		// Inside a star
		foreach (CelestialBody body in bodies)
		{
			if (!body || (body.bodyType != CelestialBody.BodyType.Sun && body.bodyType != CelestialBody.BodyType.Star))
			{
				continue;
			}
			float r = (point - body.Position).magnitude;
			if (r >= body.radius)
			{
				continue;
			}

			bool dwarf = body.bodyType == CelestialBody.BodyType.Star;
			float depth01 = 1 - r / body.radius;
			float surface = dwarf ? DwarfSurface : SunSurface;
			float core = dwarf ? DwarfCore : SunCore;
			c.medium = Medium.Plasma;
			c.name = "Plasma";
			c.body = body;
			c.depth = body.radius - r;
			c.pressure = PhotospherePressure * Mathf.Pow(10, StarDecades * depth01);
			c.temperature = surface + (core - surface) * depth01 * depth01;
			c.surfaceTemperature = c.temperature;
			c.gases = Entry(body).gases;
			return c;
		}

		// A spinning habitat's lakes and air
		if (HabitatConditions(point, sun, ref c))
		{
			return c;
		}

		// A sea, or a gas giant's liquid layer
		float liquidDepth = LiquidBody.DepthAt(point, out CelestialBody liquidBody);
		if (liquidDepth > 0 && liquidBody)
		{
			LiquidConditions(point, liquidBody, liquidDepth, warmth, sun, ref c);
			return c;
		}

		// A gas giant's envelope, or a planet's air
		foreach (CelestialBody body in bodies)
		{
			if (!body || body.bodyType == CelestialBody.BodyType.Sun || body.bodyType == CelestialBody.BodyType.Star)
			{
				continue;
			}
			if (EnvelopeConditions(point, body, warmth, ref c))
			{
				return c;
			}
			if (AirConditions(point, body, light, warmth, sun, ref c))
			{
				return c;
			}
		}

		// Vacuum
		c.medium = Medium.Vacuum;
		c.name = "Vacuum";
		c.body = NearestSurface(point, bodies);
		c.surfaceTemperature = BareSurface(light, sunlit);
		return c;
	}

	/// The air's pressure at a point (atm), cheaply, for the ship's air drag (Ship): a spinning habitat's air, or a
	/// planet's, thinning with height as its look does (faster than the air breathed: BreathedShare); 0 in space. ground: the velocity of the ground
	/// the air turns with (still air, no wind), which the drag is measured against
	public static float AirPressure(Vector3 point, out Vector3 ground)
	{
		ground = Vector3.zero;
		SpinHabitat ring = SpinHabitat.Containing(point, out _, out _);
		if (ring && ring.Body && ring.InAir(point))
		{
			ground = ring.VelocityAt(point);
			return Entry(ring.Body).surfacePressure;
		}

		foreach (CelestialBody body in Bodies)
		{
			if (!body || body.bodyType == CelestialBody.BodyType.Sun || body.bodyType == CelestialBody.BodyType.Star)
			{
				continue;
			}
			CelestialBodyGenerator generator = GeneratorOf(body);
			if (!HasAtmosphere(generator))
			{
				continue;
			}
			AtmosphereSettings atmosphere = generator.body.shading.atmosphereSettings;
			float bottom = atmosphere.baseRadius * generator.BodyScale;
			float top = atmosphere.AtmosphereRadius01 * generator.BodyScale;
			float r = (point - body.Position).magnitude;
			if (r >= top || top <= bottom)
			{
				continue;
			}
			float h01 = Mathf.Clamp01((r - bottom) / (top - bottom));
			ground = body.VelocityAt(point);
			return Entry(body).surfacePressure * Mathf.Exp(-h01 * atmosphere.densityFalloff) * (1 - h01);
		}

		return 0;
	}

	/// The air of a sealed cabin: the ship's life support keeps it breathable and at room temperature
	public static Conditions SealedCabin(Vector3 point)
	{
		return SealedCabin(Outside(point));
	}

	/// A sealed cabin's air, given what's outside it (only its sunlight and body are taken from that)
	public static Conditions SealedCabin(Conditions outside)
	{
		return new Conditions
		{
			medium = Medium.Air,
			name = "Cabin air",
			pressure = 1,
			temperature = CabinTemperature,
			surfaceTemperature = CabinTemperature,
			gases = Table.cabinAir,
			breathable = true,
			sunlit = outside.sunlit,
			body = outside.body,
			inCabin = true,
			cabinSealed = true
		};
	}

	/// The air of a pressurised station (its rooms, an airlock's collar): kept like the ship's cabin, breathable and at
	/// room temperature. Not the cabin's own: inCabin stays false
	public static Conditions StationAir(Vector3 point)
	{
		CelestialBody[] bodies = Bodies;
		Starlight(point, bodies, out bool sunlit, out _, out _);
		Conditions c = new Conditions { sunlit = sunlit, temperature = float.NaN };
		FillStationAir(ref c, NearestSurface(point, bodies));
		return c;
	}

	private static void FillStationAir(ref Conditions c, CelestialBody nearest)
	{
		c.medium = Medium.Air;
		c.name = "Station air";
		c.pressure = 1;
		c.temperature = CabinTemperature;
		c.surfaceTemperature = CabinTemperature;
		c.gases = Table.cabinAir;
		c.breathable = true;
		c.body = nearest;
	}

	// =================================================================== the media
	private static bool HabitatConditions(Vector3 point, CelestialBody sun, ref Conditions c)
	{
		// The ring's lakes: one water level everywhere, a cylinder just below the floor (HabitatWater)
		foreach (HabitatWater water in HabitatWater.All)
		{
			if (!water)
			{
				continue;
			}
			SpinHabitat habitat = water.GetComponent<SpinHabitat>();
			if (!habitat || !habitat.Body)
			{
				continue;
			}
			Vector3 local = point - habitat.Body.Position;
			float axial = Vector3.Dot(local, habitat.Axis);
			float r = (local - habitat.Axis * axial).magnitude;
			// Down to a hundred metres below the surface: anything deeper is the ring's own ground
			float depth = r - water.SurfaceRadius;
			if (Mathf.Abs(axial) < habitat.halfWidth && depth > 0 && depth < 100)
			{
				BodyAir entry = Entry(habitat.Body);
				c.medium = Medium.Liquid;
				c.name = "Water";
				c.body = habitat.Body;
				c.depth = depth;
				c.pressure = entry.surfacePressure + 1000 * habitat.spinGravity * depth / PascalsPerAtmosphere;
				c.temperature = Mathf.Lerp(HabitatAir(habitat, point, sun) - 3, DeepWater, 1 - Mathf.Exp(-depth / 20));
				c.surfaceTemperature = c.temperature;
				return true;
			}
		}

		// The ring's air, held between its walls by the spin
		SpinHabitat ring = SpinHabitat.Containing(point, out _, out _);
		if (ring && ring.InAir(point))
		{
			BodyAir entry = Entry(ring.Body);
			c.medium = Medium.Air;
			c.name = "Air";
			c.body = ring.Body;
			c.pressure = entry.surfacePressure;
			c.gases = entry.gases;
			c.temperature = HabitatAir(ring, point, sun);
			c.surfaceTemperature = c.temperature;
			c.breathable = Breathable(c.gases, c.pressure);
			return true;
		}

		return false;
	}

	/// The habitat keeps its air mild: 20 °C, a few degrees warmer by day
	private static float HabitatAir(SpinHabitat habitat, Vector3 point, CelestialBody sun)
	{
		if (!sun || !habitat.TryGetUp(point, out Vector3 up, out _))
		{
			return 293;
		}
		return 293 + 3 * Vector3.Dot(up, (sun.Position - point).normalized);
	}

	private static void LiquidConditions(Vector3 point, CelestialBody body, float depth, float warmth, CelestialBody sun, ref Conditions c)
	{
		BodyAir entry = Entry(body);
		CelestialBodyGenerator generator = GeneratorOf(body);
		GasGiantSettings gasGiant = GasOf(generator);
		float r = (point - body.Position).magnitude;
		float gravity = Gravity.Acceleration(body.Mass, r * r);
		float weight = entry.liquidDensity * gravity * depth / PascalsPerAtmosphere;

		c.medium = Medium.Liquid;
		c.name = string.IsNullOrEmpty(entry.liquid) ? "Liquid" : entry.liquid;
		c.body = body;
		c.depth = depth;
		if (gasGiant)
		{
			// Under the whole envelope: its pressure and heat at the bottom, and more with depth
			c.pressure = CloudTopPressure * Mathf.Pow(10, EnvelopeDecades) + weight;
			c.temperature = CloudTop(warmth) + EnvelopeHeating + depth * 0.01f;
		}
		else
		{
			bool hasAir = HasAtmosphere(generator);
			c.pressure = (hasAir ? entry.surfacePressure : 0) + weight;
			if (entry.liquidTemperature > 0)
			{
				c.temperature = entry.liquidTemperature;
			}
			else
			{
				// The sea keeps the air's average, with a little of its day and night, and settles to 4 °C deep down
				float mean = MeanGround(warmth, hasAir ? entry.greenhouse : 0);
				float top = Mathf.Max(Freezing, mean + 0.3f * DaySwing(entry, hasAir, true) * SunHeight(point, body, sun));
				c.temperature = Mathf.Lerp(top, DeepWater, 1 - Mathf.Exp(-depth / Thermocline));
			}
		}

		c.surfaceTemperature = c.temperature;
	}

	private static bool EnvelopeConditions(Vector3 point, CelestialBody body, float warmth, ref Conditions c)
	{
		CelestialBodyGenerator generator = GeneratorOf(body);
		GasGiantSettings gas = GasOf(generator);
		if (!gas)
		{
			return false;
		}

		float scale = generator.BodyScale;
		float top = (1 + gas.gasScale) * scale;
		float bottom = generator.GetOceanRadius();
		if (bottom <= 0)
		{
			bottom = scale * 0.8f;
		}
		float r = (point - body.Position).magnitude;
		if (r >= top || top <= bottom)
		{
			return false;
		}

		float depth01 = Mathf.Clamp01((top - r) / (top - bottom));
		c.medium = Medium.Envelope;
		c.name = "Gas";
		c.body = body;
		c.depth = top - r;
		c.pressure = CloudTopPressure * Mathf.Pow(10, EnvelopeDecades * depth01);
		c.temperature = CloudTop(warmth) + EnvelopeHeating * depth01 * depth01;
		c.surfaceTemperature = c.temperature;
		c.gases = Entry(body).gases;
		return true;
	}

	private static bool AirConditions(Vector3 point, CelestialBody body, float light, float warmth, CelestialBody sun, ref Conditions c)
	{
		CelestialBodyGenerator generator = GeneratorOf(body);
		if (!HasAtmosphere(generator))
		{
			return false;
		}

		AtmosphereSettings atmosphere = generator.body.shading.atmosphereSettings;
		float bottom = atmosphere.baseRadius * generator.BodyScale;
		float top = atmosphere.AtmosphereRadius01 * generator.BodyScale;
		float r = (point - body.Position).magnitude;
		if (r >= top || top <= bottom)
		{
			return false;
		}

		// What is breathed and read on the HUD thins more gently than the sky's haze and the ship's drag (AirPressure)
		float h01 = Mathf.Clamp01((r - bottom) / (top - bottom));
		BodyAir entry = Entry(body);
		float pressure = entry.surfacePressure * BreathedShare(h01);
		if (pressure < VacuumPressure)
		{
			return false;
		}

		float ground = MeanGround(warmth, entry.greenhouse) + DaySwing(entry, true, HasOcean(generator)) * SunHeight(point, body, sun);
		c.medium = Medium.Air;
		c.name = "Air";
		c.body = body;
		c.pressure = pressure;
		c.gases = entry.gases;
		c.temperature = ground * (1 - 0.35f * h01);
		// In thin air the sunshine or shadow on a surface outweighs the air touching it
		c.surfaceTemperature = Mathf.Lerp(BareSurface(light, c.sunlit), c.temperature, Mathf.Clamp01(pressure / ThinAir));
		c.breathable = Breathable(c.gases, pressure);
		return true;
	}

	// =================================================================== warmth
	/// Starlight at a point relative to the home body's sunshine (1 there), and whether the sun itself is in view.
	/// warmth is the same ignoring shadows: the sunshine the surroundings are warmed by on average
	private static float Starlight(Vector3 point, CelestialBody[] bodies, out bool sunlit, out CelestialBody sun, out float warmth)
	{
		sunlit = false;
		sun = null;
		warmth = 0;
		float home = HomeDistance(bodies);
		float light = 0f;
		foreach (CelestialBody star in bodies)
		{
			if (!star || (star.bodyType != CelestialBody.BodyType.Sun && star.bodyType != CelestialBody.BodyType.Star))
			{
				continue;
			}
			bool isSun = star.bodyType == CelestialBody.BodyType.Sun;
			if (isSun)
			{
				sun = star;
			}
			float d = Mathf.Max((star.Position - point).magnitude, star.radius);
			float share = (isSun ? 1 : DwarfLuminosity) * (home / d) * (home / d);
			warmth += share;
			// Sunlit while more than half the sun's disc shows
			float visible = Visible(point, star, bodies);
			light += share * visible;
			if (isSun && visible > 0.5f)
			{
				sunlit = true;
			}
		}

		return light;
	}

	/// How much of a star's disc is in view from a point, 0..1. The star is a disc, not a point: a body only blocks
	/// it all when it looks bigger than the star. Humble Abode's neighbour Icey Twin, for one, lies close to its line
	/// to the sun, but at 480 km it looks less than half the sun's size, so it only dims the sun a little as it passes
	/// in front (a transit); the moon, 25 km off, looks bigger than the sun and hides it completely (an eclipse)
	private static float Visible(Vector3 point, CelestialBody star, CelestialBody[] bodies)
	{
		Vector3 toStar = star.Position - point;
		float distance = toStar.magnitude;
		if (distance <= star.radius)
		{
			return 1;
		}
		Vector3 dir = toStar / distance;
		float starSize = Mathf.Asin(star.radius / distance);
		float visible = 1f;
		foreach (CelestialBody body in bodies)
		{
			// Stars don't shade each other's light here, and a habitat's ring isn't a sphere
			if (!body || body == star || body.bodyType == CelestialBody.BodyType.Sun || body.bodyType == CelestialBody.BodyType.Star ||
				body.bodyType == CelestialBody.BodyType.Station)
			{
				continue;
			}

			// A little inside the nominal radius, so standing on low ground isn't read as being inside the body
			float radius = body.radius * 0.98f;
			Vector3 offset = body.Position - point;
			float bodyDistance = offset.magnitude;
			if (bodyDistance < radius)
			{
				// Inside the body's sphere (low ground): its night side is dark
				if (Vector3.Dot(-offset, dir) < 0)
				{
					return 0;
				}
				continue;
			}

			// Only bodies nearer than the star can cover it
			if (bodyDistance >= distance)
			{
				continue;
			}

			// The angle between the body's and the star's centres, and how much of the star's disc the body covers:
			// none when they're apart, all (or the body's share) when the smaller is wholly within the larger, and in
			// between as the edges pass
			Vector3 towards = offset / bodyDistance;
			float apart = Mathf.Atan2(Vector3.Cross(towards, dir).magnitude, Vector3.Dot(towards, dir));
			float bodySize = Mathf.Asin(radius / bodyDistance);
			if (apart >= starSize + bodySize)
			{
				continue;
			}

			float ratio = bodySize / starSize;
			float fullCover = Mathf.Min(1, ratio * ratio);
			float inner = Mathf.Abs(starSize - bodySize);
			float covered = apart <= inner ? fullCover : fullCover * (starSize + bodySize - apart) / (starSize + bodySize - inner);
			visible *= 1 - covered;
			if (visible <= 0)
			{
				return 0;
			}
		}

		return visible;
	}

	/// A surface in vacuum, warmed only by the light on it
	private static float BareSurface(float light, bool sunlit)
	{
		return sunlit ? Mathf.Max(ShadowPlate, SunlitPlate * Mathf.Pow(light, 0.25f)) : ShadowPlate;
	}

	/// Average ground temperature: sunshine's share, plus the air's greenhouse warming
	private static float MeanGround(float light, float greenhouse)
	{
		return HomeEquilibrium * Mathf.Pow(Mathf.Max(light, 1e-6f), 0.25f) + greenhouse;
	}

	/// How far the ground warms by day and cools by night: less under thick air, and less again over a sea
	private static float DaySwing(BodyAir entry, bool hasAir, bool hasSea)
	{
		float swing = hasAir ? Mathf.Min(60, 12 / Mathf.Sqrt(Mathf.Max(entry.surfacePressure, 0.01f))) : 60;
		return hasSea ? swing * 0.6f : swing;
	}

	/// The sun's height in the local sky, -1 (midnight) to 1 (overhead)
	private static float SunHeight(Vector3 point, CelestialBody body, CelestialBody sun)
	{
		if (!sun)
		{
			return 0;
		}
		Vector3 up = (point - body.Position).normalized;
		return Vector3.Dot(up, (sun.Position - point).normalized);
	}

	/// A gas giant's cloud tops: a little warmer than sunshine alone, from the planet's own inner heat
	private static float CloudTop(float light)
	{
		return MeanGround(light, 20);
	}

	/// Distance from the sun at which sunshine counts as the home body's: measured once from the scene
	private static float HomeDistance(CelestialBody[] bodies)
	{
		// Measured again when the sun changes (a new scene)
		if (_homeDistance > 0 && _homeSun)
		{
			return _homeDistance;
		}

		CelestialBody sun = null, home = null, fallback = null;
		foreach (CelestialBody body in bodies)
		{
			if (!body)
			{
				continue;
			}
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
			}
			if (body.bodyName == Table.homeBody)
			{
				home = body;
			}
			if (body.bodyName == Table.fallbackHomeBody)
			{
				fallback = body;
			}
		}

		if (!sun)
		{
			return 1;
		}
		_homeSun = sun;
		if (!home)
		{
			home = fallback;
		}
		_homeDistance = home ? (home.Position - sun.Position).magnitude : sun.radius * HomeDistanceInSunRadii;
		return _homeDistance;
	}

	// =================================================================== breathing
	/// The share of the surface's pressure left at a height, 0 (the bottom of the air) to 1 (its top), for breathing
	/// and the HUD's readout. Gentler than the curve the sky is drawn with and the ship is slowed by, which on Humble
	/// Abode left a third of an atmosphere 400 m up, in a city (Majeric, 2026-11-20: "The atmosphere is unbreathable at
	/// this location"; his choice, a gentler curve for breathing alone). This one keeps 0.78 there and 0.58 on the
	/// planet's highest ground (748 m), stays breathable to about 900 m, and still reaches nothing at the top
	public static float BreathedShare(float height01)
	{
		return Mathf.Exp(-height01) * (1 - height01 * height01);
	}

	/// Breathable: enough oxygen, not too much, little carbon dioxide, at a pressure a body can stand. The lower
	/// limits are those of a high mountain (0.4 atm, a tenth of an atmosphere of oxygen, which in Earth's mix is
	/// 0.48 atm), so a hill doesn't take your breath away
	public static bool Breathable(Gas[] gases, float pressure)
	{
		if (gases == null || pressure < 0.4f || pressure > 3)
		{
			return false;
		}
		float oxygen = 0f;
		float carbonDioxide = 0f;
		foreach (Gas gas in gases)
		{
			if (gas.formula == "O2")
			{
				oxygen += gas.Fraction * pressure;
			}
			if (gas.formula == "CO2")
			{
				carbonDioxide += gas.Fraction * pressure;
			}
		}

		return oxygen >= 0.1f && oxygen <= 0.5f && carbonDioxide < 0.01f;
	}

	// =================================================================== sound
	/// How a sound reaches a listener: how loud (0..1 of what it would be in open air) and how muffled (the cut-off
	/// of a low-pass filter, in hertz)
	public struct Hearing
	{
		public float gain;
		public float cutoff;
		public bool Audible => gain > 0.001f;
	}

	private const float OpenCutoff = 22000;

	/// How a sound made at source reaches a listener at listener, both physics positions. Nothing crosses vacuum: in
	/// vacuum only sounds carried through something solid are heard, a hull or the suit itself; name the solid each
	/// is touching (the ship's rigidbody for its engines and the astronaut standing in it; the astronaut's own for the
	/// suit's sounds) and a shared one carries the sound, dull and quieter. Through air everything is heard, thinner
	/// air quieter; through liquid, muffled. A helmet muffles all of it a little; a sealed hull, a lot.
	public static Hearing Hear(Vector3 source, Vector3 listener, bool helmet = true, Rigidbody sourceSolid = null, Rigidbody listenerSolid = null)
	{
		Conditions there = At(source);
		Conditions here = At(listener);
		Hearing hearing = new Hearing();

		if (here.CarriesSound && there.CarriesSound)
		{
			float gain = here.medium == Medium.Air ? Mathf.Clamp(Mathf.Sqrt(here.pressure), 0.1f, 1) : 1;
			float cutoff = here.medium == Medium.Liquid ? 2000 : OpenCutoff;

			// One in the cabin and one outside: an open hatch lets the sound through, a shut one muffles it
			if (here.inCabin != there.inCabin)
			{
				Conditions cabin = here.inCabin ? here : there;
				if (cabin.cabinSealed)
				{
					gain *= 0.25f;
					cutoff = Mathf.Min(cutoff, 400);
				}
				else
				{
					gain *= 0.7f;
				}
			}

			hearing.gain = gain;
			hearing.cutoff = cutoff;
		}

		// Through something solid both touch: the hull, or the suit itself
		if (sourceSolid && sourceSolid == listenerSolid && hearing.gain < 0.5f)
		{
			hearing.gain = 0.5f;
			hearing.cutoff = Mathf.Max(hearing.cutoff, 600);
		}

		if (helmet && hearing.Audible)
		{
			hearing.gain *= 0.8f;
			hearing.cutoff = Mathf.Min(hearing.cutoff, 5000);
		}

		return hearing;
	}

	// =================================================================== the HUD's words
	/// One line: "Air  1.00 atm  breathable", "Vacuum", "Water  3.2 atm", "Cabin sealed  1.00 atm", "Cabin open: vacuum"
	public static string Headline(Conditions c)
	{
		if (c.inCabin && c.cabinSealed && c.medium == Medium.Air)
		{
			return $"Cabin sealed  {FormatPressure(c.pressure)}";
		}

		string prefix = !c.inCabin ? "" : c.cabinSealed ? "Flooded: " : "Cabin open: ";
		if (c.medium == Medium.Vacuum)
		{
			return prefix + (prefix.Length > 0 ? "vacuum" : "Vacuum");
		}

		string line = $"{prefix}{c.name}  {FormatPressure(c.pressure)}";
		// The breathability fits only on the shorter lines; in an open cabin the line's colour says it
		if (c.medium == Medium.Air && prefix.Length == 0)
		{
			line += c.breathable ? "  breathable" : "  unbreathable";
		}
		return line;
	}

	/// "N2 78%  O2 21%  Ar 1%" (the four largest shares, as listed)
	public static string FormatGases(Gas[] gases, int most = 4)
	{
		if (gases == null || gases.Length == 0)
		{
			return "";
		}
		StringBuilder text = new StringBuilder();
		for (int i = 0; i < Mathf.Min(most, gases.Length); i++)
		{
			if (i > 0)
			{
				text.Append("  ");
			}
			text.Append(gases[i].formula).Append(' ').Append(gases[i].percent.ToString("0.#")).Append('%');
		}

		return text.ToString();
	}

	public static string FormatPressure(float atmospheres)
	{
		if (atmospheres >= 1e4f)
		{
			return $"{atmospheres:0.0e0} atm";
		}
		if (atmospheres >= 100)
		{
			return $"{atmospheres:F0} atm";
		}
		if (atmospheres >= 10)
		{
			return $"{atmospheres:F1} atm";
		}
		return atmospheres >= 0.1f ? $"{atmospheres:F2} atm" : $"{atmospheres:F3} atm";
	}

	/// "+21 °C", "-150 °C", "5,800 °C", "15 million °C"
	public static string FormatTemperature(float kelvin)
	{
		if (float.IsNaN(kelvin))
		{
			return "--";
		}
		float celsius = kelvin - 273.15f;
		if (celsius >= 1e6f)
		{
			return $"{celsius / 1e6f:0.#} million °C";
		}
		return celsius >= 10000 ? $"{celsius:N0} °C" : $"{celsius:+0;-0} °C";
	}

	// =================================================================== helpers
	private static CelestialBody[] Bodies
	{
		get
		{
			// No world in the menus or the workshop
			return GameWorld.Current != null ? GameWorld.Current.Bodies : NoBodies;
		}
	}

	/// The body whose surface is nearest (as Ship.NearestSurface, without needing the simulation)
	private static CelestialBody NearestSurface(Vector3 point, CelestialBody[] bodies)
	{
		CelestialBody nearest = null;
		float best = float.MaxValue;
		foreach (CelestialBody body in bodies)
		{
			if (!body)
			{
				continue;
			}
			float distance = (body.Position - point).magnitude - body.radius;
			if (distance < best)
			{
				best = distance;
				nearest = body;
			}
		}

		return nearest;
	}

	/// The body's entry in the table, or a stand-in for its kind
	private static BodyAir Entry(CelestialBody body)
	{
		BodyAir entry = body ? Table.Find(body.bodyName) : null;
		if (entry != null)
		{
			return entry;
		}
		if (body && body.bodyType == CelestialBody.BodyType.Sun)
		{
			return SurroundingsTable.Defaults.UnknownSun;
		}
		if (body && body.bodyType == CelestialBody.BodyType.Star)
		{
			return SurroundingsTable.Defaults.UnknownStar;
		}
		return GasOf(GeneratorOf(body)) ? SurroundingsTable.Defaults.UnknownGasGiant : SurroundingsTable.Defaults.UnknownAir;
	}

	/// The body's generator, found lazily: it's spawned at runtime
	private static CelestialBodyGenerator GeneratorOf(CelestialBody body)
	{
		if (!body)
		{
			return null;
		}
		if (Generators.TryGetValue(body, out CelestialBodyGenerator generator) && generator)
		{
			return generator;
		}
		generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		if (generator)
		{
			Generators[body] = generator;
		}
		return generator;
	}

	private static bool HasAtmosphere(CelestialBodyGenerator generator)
	{
		return generator && generator.body && generator.body.shading && generator.body.shading.hasAtmosphere && generator.body.shading.atmosphereSettings;
	}

	private static bool HasOcean(CelestialBodyGenerator generator)
	{
		return generator && generator.body && generator.body.shading && generator.body.shading.hasOcean;
	}

	/// A gas giant's envelope settings, if the body is one with its envelope switched on
	private static GasGiantSettings GasOf(CelestialBodyGenerator generator)
	{
		if (!generator || !generator.body || !(generator.body.shading is GasGiantShading shading))
		{
			return null;
		}
		return shading.gasSettings && shading.gasSettings.enabled ? shading.gasSettings : null;
	}
}
