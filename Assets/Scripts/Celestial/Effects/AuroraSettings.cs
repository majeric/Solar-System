using UnityEngine;

/// Aurora (northern and southern lights) around a planet's magnetic poles, drawn by Aurora.shader. Unlike the
/// atmosphere, which scatters sunlight, the aurora emits its own light: charged particles guided down the magnetic
/// field lines excite the air in an oval around each magnetic pole. Needs the planet's atmosphere (it glows in it).
[CreateAssetMenu(menuName = "Celestial Body/Aurora")]
public class AuroraSettings : ScriptableObject
{
	public bool enabled = true;
	public Shader shader;

	[Header("Magnetic field")]
	[Tooltip("Angle between the magnetic axis and the planet's spin axis, in degrees")]
	[Range(0, 45)] public float magneticTilt = 11;
	[Tooltip("Which way the magnetic axis leans, in degrees around the spin axis")]
	[Range(0, 360)] public float magneticTiltDirection = 30;

	[Header("Auroral oval")]
	[Tooltip("Magnetic latitude of the oval, in degrees (the midnight side sits a little lower)")]
	[Range(40, 85)] public float ovalLatitude = 68;
	[Tooltip("How far the curtains wander either side of the oval, in degrees")]
	[Range(0.5f, 15)] public float ovalWidth = 4;
	[Tooltip("Thickness of a single curtain, in degrees of latitude")]
	[Range(0.05f, 3)] public float curtainThickness = 0.35f;
	[Tooltip("Bottom and top of the glowing layer, as fractions of the atmosphere's thickness")]
	public Vector2 altitudeRange = new(0.12f, 0.95f);

	[Header("Light")]
	[ColorUsage(false, true)] public Color green = new(0.25f, 1.0f, 0.45f);    // atomic oxygen, 557.7 nm
	[ColorUsage(false, true)] public Color red = new(1.0f, 0.15f, 0.2f);       // atomic oxygen, 630 nm, high up
	[ColorUsage(false, true)] public Color violet = new(0.55f, 0.25f, 1.0f);   // molecular nitrogen, lower edge
	public float intensity = 2.5f;
	[Tooltip("How much dimmer the aurora is on the day side than at midnight (it is driven from the night side)")]
	[Range(0, 1)] public float daySideDimming = 0.7f;

	[Header("Motion")]
	[Tooltip("How fast the curtains fold and ripple")]
	public float speed = 1;
	[Range(8, 128)] public int steps = 56;
}
