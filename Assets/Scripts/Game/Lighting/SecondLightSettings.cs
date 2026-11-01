using UnityEngine;

/// The night's second light (SecondLight). Heliopause > Night Light selects the asset; changes show at once in play, and
/// stay, since it's an asset
[CreateAssetMenu(menuName = "Heliopause/Second Light Settings")]
public class SecondLightSettings : ScriptableObject
{
	[Tooltip("How far the eye opens up at night: the moon and Ember both, multiplied. True brightness is 1, nearly black on a " +
	         "screen, as real moonlight is; the real eye gains far more than this")]
	[Range(1, 20)] public float eyeAdaptation = 7;
	[Tooltip("Moonlight's colour: pale blue, as the eye sees it at night (the light itself is the sun's)")]
	public Color moonlightColour = new(0.72f, 0.83f, 1f);
	[Tooltip("Share of the sunlight a full moon or planet sends back (the real Moon 0.12; Constant Companion's pale ground about 0.3)")]
	[Range(0, 1)] public float albedo = 0.3f;
	[Tooltip("Ember's surface brightness as a share of the sun's (a 3,300 K red dwarf: about 0.05 in visible light)")]
	[Range(0, 1)] public float starSurfaceBrightness = 0.05f;
	[Tooltip("How fast the light fades when it comes, goes or changes bodies (intensity a second)")]
	public float fadeSpeed = 0.5f;

	/// The project's settings, or the defaults if the asset is missing
	public static SecondLightSettings Load()
	{
		SecondLightSettings settings = Resources.Load<SecondLightSettings>("Second Light");
		return settings ? settings : CreateInstance<SecondLightSettings>();
	}
}
