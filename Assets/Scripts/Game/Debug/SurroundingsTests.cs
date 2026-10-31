#if UNITY_EDITOR
using System.Text;
using UnityEngine;

/// Checks of Surroundings at points whose answer is known: deep space, inside the sun, a planet's air and sea, a gas
/// giant's envelope, the habitat's air, the day and night sides of a planet, and the ship's cabin. Run in play mode
/// in the game's scene: SurroundingsTests.Run() returns the report (every line starts "ok" or "FAIL"). Nothing moves,
/// so it answers straight away; bodies missing from the scene are skipped.
public static class SurroundingsTests
{
	private static StringBuilder _report;
	private static int _failures;

	public static string Run()
	{
		if (!Application.isPlaying)
		{
			return "Enter play mode first";
		}
		_report = new StringBuilder();
		_failures = 0;

		CelestialBody sun = null, home = null, gasGiant = null;
		foreach (var body in GameWorld.Current.Bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = body;
			}
			if (body.bodyName == "Humble Abode" || (!home && body.bodyName == "Earth"))
			{
				home = body;
			}
			if (body.bodyName == "Sleeping Giant" || (!gasGiant && body.bodyName == "Jupiter"))
			{
				gasGiant = body;
			}
		}

		if (sun)
		{
			// Far beyond everything: vacuum, and a sunlit surface much colder than at home
			var far = sun.Position + Vector3.Cross(Vector3.up, Vector3.right).normalized * 5e7f;
			var deep = Surroundings.Outside(far);
			Check(deep.medium == Medium.Vacuum, "deep space is vacuum", deep);

			var core = Surroundings.Outside(sun.Position + Vector3.up * sun.radius * 0.5f);
			Check(core.medium == Medium.Plasma && core.temperature > 1e6f, "half way into the sun: plasma over a million kelvin", core);
		}

		if (home && sun)
		{
			var generator = home.GetComponentInChildren<CelestialBodyGenerator>();
			var toSun = (sun.Position - home.Position).normalized;
			var sea = generator ? generator.GetOceanRadius() : 0;

			// The scene starts with the moon, Constant Companion, exactly on the line from Humble Abode to the sun, so the
			// point right under the sun is in a total eclipse. Test 45 degrees away from that line, out of the moon's shadow
			var side = Vector3.Cross(toSun, home.transform.up);
			if (side.sqrMagnitude < 1e-4f)
			{
				side = Vector3.Cross(toSun, Vector3.forward);
			}
			var dayward = (toSun + side.normalized).normalized;
			var nightward = (-toSun + side.normalized).normalized;

			// 20 m above sea level (or the nominal radius), mid-morning: breathable, sunlit and mild (0 to 40 °C)
			var low = Mathf.Max(sea, home.radius) + 20;
			var day = Surroundings.Outside(home.Position + dayward * low);
			Check(day.medium == Medium.Air && day.breathable && day.sunlit && day.temperature > 273 && day.temperature < 313,
				"the home planet's day side: sunlit, breathable air between 0 and 40 °C", day);

			// The same height at night: in the planet's shadow, colder, but the air keeps it above -20 °C
			var night = Surroundings.Outside(home.Position + nightward * low);
			Check(night.medium == Medium.Air && !night.sunlit && night.temperature < day.temperature && night.temperature > 253,
				"its night side: shaded, colder than the day side, above -20 °C", night);

			// High above it: vacuum, a hull hot in the sun and cold in the planet's shadow
			var lit = Surroundings.Outside(home.Position + dayward * home.radius * 5);
			var shade = Surroundings.Outside(home.Position - toSun * home.radius * 5);
			Check(lit.medium == Medium.Vacuum && lit.sunlit && lit.surfaceTemperature > 350, "in orbit, sunlit: vacuum and a hot hull", lit);
			Check(shade.medium == Medium.Vacuum && !shade.sunlit && shade.surfaceTemperature < 150, "in orbit, in its shadow: a cold hull", shade);

			// Where the moon's shadow falls (if it's still between them): shaded, yet the air stays mild, as it holds
			// its heat through an eclipse
			var underSun = Surroundings.Outside(home.Position + toSun * low);
			Check(underSun.medium == Medium.Air && underSun.temperature > 273, "under the sun (eclipsed or not): the air stays above 0 °C", underSun);

			// Under its sea
			if (sea > 0)
			{
				var under = Surroundings.Outside(home.Position + toSun * (sea - 30));
				Check(under.medium == Medium.Liquid && under.pressure > 2, "30 m under the sea: liquid, above two atmospheres", under);
			}
		}

		if (gasGiant)
		{
			var generator = gasGiant.GetComponentInChildren<CelestialBodyGenerator>();
			var gas = generator && generator.body && generator.body.shading is GasGiantShading shading ? shading.gasSettings : null;
			if (gas)
			{
				var top = (1 + gas.gasScale) * generator.BodyScale;
				var floor = generator.GetOceanRadius();
				var middle = Surroundings.Outside(gasGiant.Position + Vector3.up * (top + floor) * 0.5f);
				Check(middle.medium == Medium.Envelope && middle.pressure > 0.1f, "half way down a gas giant's envelope: gas above cloud-top pressure", middle);
			}
		}

		var habitat = Object.FindFirstObjectByType<SpinHabitat>();
		if (habitat)
		{
			var across = Vector3.Cross(habitat.Axis, Mathf.Abs(habitat.Axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			var air = Surroundings.Outside(habitat.Body.Position + across * (habitat.floorRadius - 50));
			Check(air.medium == Medium.Air && air.breathable, "50 m above the habitat's floor: breathable air", air);
		}

		var cabin = ShipCabin.Instance;
		if (cabin && cabin.Ship && cabin.Ship.pilotSeatPoint)
		{
			var ship = cabin.Ship;
			var seat = ship.Rigidbody.position + ship.Rigidbody.rotation * (Quaternion.Inverse(ship.transform.rotation) * (ship.pilotSeatPoint.position - ship.transform.position));
			var up = ship.Rigidbody.rotation * Vector3.up;
			Check(cabin.Contains(seat + up * 0.5f), "just above the pilot's seat is inside the cabin", Surroundings.At(seat + up * 0.5f));
			Check(!cabin.Contains(seat + up * 60), "60 m above the ship is outside it", Surroundings.At(seat + up * 60));
			var inside = Surroundings.At(seat + up * 0.5f);
			if (cabin.Sealed)
			{
				Check(inside.breathable && inside.cabinSealed, "the sealed cabin is breathable", inside);
			}
		}

		_report.Insert(0, _failures == 0 ? "passed\n" : $"failed: {_failures}\n");
		return _report.ToString();
	}

	private static void Check(bool condition, string name, Surroundings.Conditions c)
	{
		if (!condition)
		{
			_failures++;
		}
		_report.Append(condition ? "ok    " : "FAIL  ").Append(name).Append("  [")
			.Append(c.medium).Append(", ").Append(Surroundings.FormatPressure(c.pressure)).Append(", ")
			.Append(Surroundings.FormatTemperature(c.temperature)).Append(", surface ")
			.Append(Surroundings.FormatTemperature(c.surfaceTemperature)).Append(c.sunlit ? ", sunlit" : ", shaded")
			.Append(c.body ? ", " + c.body.bodyName : "").Append("]\n");
	}
}
#endif
