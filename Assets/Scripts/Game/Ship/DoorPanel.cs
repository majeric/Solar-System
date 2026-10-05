using UnityEngine;

/// The door's control panel: a small plate with two round buttons (the door, the ladder), built from code in the
/// ship's materials, facing its own +z. One inside the cabin beside the door, one on the iris ring's face by the
/// porch, and one on the ladder's foot section. The presses are the DoorButton zones' (F and P) for now; the
/// panels give something to aim at when presses go by aiming.
public class DoorPanel : MonoBehaviour
{
	public Material plateMaterial, buttonMaterial;

	// Built in Start, not Awake: the ladder adds this component and sets its materials in the same call
	private void Start()
	{
		SpaceElevator.Kit plate = new SpaceElevator.Kit();
		plate.Box(new Vector3(0, 0, 0.01f), Vector3.right * 0.09f, Vector3.up * 0.13f, Vector3.forward * 0.01f);
		SpaceElevator.Kit buttons = new SpaceElevator.Kit();
		foreach (float y in new[] { 0.05f, -0.05f })
		{
			buttons.Frustum(new Vector3(0, y, 0.02f), new Vector3(0, y, 0.04f), 0.035f, 0.032f, 12, Vector3.up);
		}

		Part("Plate", plate, plateMaterial);
		Part("Buttons", buttons, buttonMaterial);
	}

	private void Part(string name, SpaceElevator.Kit kit, Material material)
	{
		GameObject go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(transform, false);
		go.AddComponent<MeshFilter>().sharedMesh = kit.Mesh("Door Panel " + name);
		go.AddComponent<MeshRenderer>().sharedMaterial = material;
	}
}
