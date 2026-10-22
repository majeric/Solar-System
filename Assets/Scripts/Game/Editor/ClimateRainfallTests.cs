using HumbleAbode;
using NUnit.Framework;

/// The rainfall curve's shape, pinned. Climate.Rainfall and Rainfall() in
/// Assets/Scripts/Celestial/Shaders/Surface/Earth.shader are the same curve written twice, once for the plants and
/// once for the ground they stand on, because CPU and GPU cannot share the code. These numbers are what stops the
/// two drifting apart unnoticed: change the curve and this test says so, and the shader must be changed to match.
/// In the game's editor assembly, since the Geometry Nodes assembly cannot see HumbleAbode
public class ClimateRainfallTests
{
	private const float Tolerance = 0.01f;

	private static ClimateSettings Defaults()
	{
		return new ClimateSettings();
	}

	/// Air rises and rains at the equator and again at the polar front, and sinks dry between them and over the poles
	[Test]
	public void RainfallIsWetAtTheEquatorAndThePolarFrontAndDryBetween()
	{
		ClimateSettings settings = Defaults();
		Assert.AreEqual(1f, Climate.Rainfall(0, settings), Tolerance, "the equator is as wet as it gets");
		Assert.AreEqual(0.137f, Climate.Rainfall(30, settings), Tolerance, "the dry belt where the air sinks");
		Assert.AreEqual(1f, Climate.Rainfall(58, settings), Tolerance, "the polar front, where warm and polar air meet");
		Assert.AreEqual(0.097f, Climate.Rainfall(90, settings), Tolerance, "the pole, dry again");
	}

	/// The dry belt is a trough, not a step: rain falls away from the equator to about 30 degrees and climbs again
	[Test]
	public void RainfallFallsToTheDryBeltAndClimbsBackToTheFront()
	{
		ClimateSettings settings = Defaults();
		float equator = Climate.Rainfall(0, settings);
		float fifteen = Climate.Rainfall(15, settings);
		float belt = Climate.Rainfall(30, settings);
		float forty = Climate.Rainfall(45, settings);
		float front = Climate.Rainfall(58, settings);
		Assert.Greater(equator, fifteen);
		Assert.Greater(fifteen, belt);
		Assert.Greater(forty, belt);
		Assert.Greater(front, forty);
	}

	/// Nothing is ever drier than the floor or wetter than soaking, whatever the latitude
	[Test]
	public void RainfallStaysWithinItsFloorAndOne()
	{
		ClimateSettings settings = Defaults();
		for (float latitude = 0; latitude <= 90; latitude += 1)
		{
			float rain = Climate.Rainfall(latitude, settings);
			Assert.GreaterOrEqual(rain, settings.rainFloor - Tolerance, $"at {latitude} degrees");
			Assert.LessOrEqual(rain, 1f, $"at {latitude} degrees");
		}
	}

	/// The defaults the shader's own properties carry, so a change to one side shows up as a failure on the other
	[Test]
	public void RainfallDefaultsMatchTheShadersOwn()
	{
		ClimateSettings settings = Defaults();
		Assert.AreEqual(0.08f, settings.rainFloor, 0.0001f, "_RainBase");
		Assert.AreEqual(18f, settings.rainEquatorWidth, 0.0001f, "_RainEquatorWidth");
		Assert.AreEqual(58f, settings.rainFrontLatitude, 0.0001f, "_RainFrontLatitude");
		Assert.AreEqual(16f, settings.rainFrontWidth, 0.0001f, "_RainFrontWidth");
	}
}
