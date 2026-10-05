using UnityEngine;

// Gas giants have no ground: the body's surface is liquid (the ocean, with oceanLevel = 1) and the terrain mesh
// is only a smooth core far below it, which also acts as a floor so nothing can fall through the centre.
[CreateAssetMenu(menuName = "Celestial Body/Gas Giant/Gas Giant Shape")]
public class GasGiantShape : CelestialBodyShape
{
	private static readonly int CoreHeightId = Shader.PropertyToID("coreHeight");

	[Range(0.1f, 0.95f)] public float coreHeight = 0.5f;

	protected override void SetShapeData()
	{
		heightMapCompute.SetFloat(CoreHeightId, coreHeight);
	}
}
