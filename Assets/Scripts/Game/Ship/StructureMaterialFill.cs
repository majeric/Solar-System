using UnityEngine;

/// Gives every renderer under it the Structure material (the vertex-colour look every code-built model is drawn with)
/// wherever its slot is empty. That material is made at run time and is not an asset, so a prefab cannot hold it: a
/// builder that set it on a prefab's renderers saved an empty slot, and the Solarpunk Shuttle's hull drew bright pink
/// (seen 2026-11-12). The builder leaves the slot empty on purpose and this fills it when the model wakes.
[ExecuteAlways]
[DisallowMultipleComponent]
public class StructureMaterialFill : MonoBehaviour
{
	private void OnEnable()
	{
		Material structure = GeometryNodes.GeometryOutput.DefaultMaterial;
		if (!structure)
		{
			return;
		}
		foreach (Renderer drawn in GetComponentsInChildren<Renderer>(true))
		{
			Material[] slots = drawn.sharedMaterials;
			bool changed = false;
			for (int i = 0; i < slots.Length; i++)
			{
				if (!slots[i])
				{
					slots[i] = structure;
					changed = true;
				}
			}
			if (changed)
			{
				drawn.sharedMaterials = slots;
			}
		}
	}
}
