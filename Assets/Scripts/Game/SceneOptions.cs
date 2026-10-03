using UnityEngine;

/// Per-scene switches for the systems that install themselves into any scene with a solar system, so a cut-down
/// test scene (the networking test: the sun, one planet, the ship and the player) can leave them out
public class SceneOptions : MonoBehaviour
{
	[Tooltip("Ember, the second star (BinaryStar)")]
	public bool binaryStar = true;
	[Tooltip("The asteroid belt and its hills")]
	public bool asteroidBelt = true;

	/// The scene's options, or null when it has none (everything on)
	public static SceneOptions Current => FindFirstObjectByType<SceneOptions>();
}
