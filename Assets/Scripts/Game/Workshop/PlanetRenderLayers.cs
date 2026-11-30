using UnityEngine;

/// Switches individual parts of a planet's rendering on and off (for inspecting them one at a time in the Planet
/// Workshop). Lives on the planet object, not in its settings assets, so nothing changes for the planet elsewhere.
/// Planets without this component render everything.
[ExecuteAlways]
public class PlanetRenderLayers : MonoBehaviour
{
	[Tooltip("The planet's mesh: terrain, or a gas giant's core")]
	public bool surface = true;
	[Tooltip("Ocean, or a gas giant's liquid")]
	public bool liquid = true;
	[Tooltip("A gas giant's gas envelope")]
	public bool gas = true;
	[Tooltip("All cloud layers")]
	public bool clouds = true;
	[Tooltip("Individual cloud layers, in the order of the shading's first cloud layer then its extra layers")]
	public bool[] cloudLayers = { true, true, true, true };
	public bool atmosphere = true;
	public bool rings = true;

	/// Whether the ground's renderers are as this component last left them: all on. While the surface is on and they
	/// are, there is nothing to search for, and a renderer made since is on by itself
	private bool surfaceShown = true;

	private void OnEnable()
	{
		CameraEvents.PreCull -= Apply;
		CameraEvents.PreCull += Apply;
	}

	// Right before any camera renders, so the switches hold even when Update doesn't run (edit mode, after a
	// recompile, or when the generator rebuilds its mesh)
	private void Apply(Camera cam)
	{
		if (this)
		{
			Update();
		}
	}

	private void Update()
	{
		// The mesh and rings are ordinary renderers, so they are switched here; the post-processing effects read the
		// flags in PlanetEffects. The search goes through every renderer under the planet, all the cells' land among
		// them (3 ms a time, measured 2026-11-29), so it is made only while the surface is off, when a tile built since
		// must be hidden too, and once more when it comes back on
		if (!surface || !surfaceShown)
		{
			foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>(true))
			{
				if (meshRenderer.gameObject.name == "Terrain Mesh" || meshRenderer.gameObject.name.StartsWith("Terrain Tile"))
				{
					meshRenderer.enabled = surface;
				}
			}
			surfaceShown = surface;
		}

		PlanetRings planetRings = GetComponent<PlanetRings>();
		if (planetRings && planetRings.enabled != rings)
		{
			planetRings.enabled = rings;
		}
	}

	public bool CloudLayerVisible(int index)
	{
		return clouds && (cloudLayers == null || index >= cloudLayers.Length || cloudLayers[index]);
	}

	private void OnDisable()
	{
		CameraEvents.PreCull -= Apply;
		// Leave the planet fully visible when the component is switched off or removed
		foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>(true))
		{
			if (meshRenderer.gameObject.name == "Terrain Mesh" || meshRenderer.gameObject.name.StartsWith("Terrain Tile"))
			{
				meshRenderer.enabled = true;
			}
		}
		surfaceShown = true;
	}
}
