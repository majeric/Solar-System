using UnityEngine;

// Shading for a gas giant: the liquid surface is drawn by the ocean effect and the swirling gas envelope by
// the gas giant effect (see GasGiantSettings), so the core only needs a plain material.
[CreateAssetMenu(menuName = "Celestial Body/Gas Giant/Gas Giant Shading")]
public class GasGiantShading : CelestialBodyShading
{
	public GasGiantSettings gasSettings;
}
