using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// The ship's upgrade modules and the hardpoints they mount on (the HP_ empties in the model: HP_Dish, HP_Telescope,
/// HP_Pod_L, HP_Pod_R, HP_Tail, and the consoles). Upgrades are puzzle rewards (cruise drive tiers, autopilot,
/// communications, telescope, the animal detector); until the puzzles exist startWithAllModules keeps the game as it
/// is, with every capability present. A module's mesh is whatever the model shows at its hardpoint today (the
/// placeholder pods, turret and dish); unlocking later swaps those for the module's own prefab.
public class ShipModules : MonoBehaviour
{
	public enum Capability { CruiseDrive, Autopilot, Communications, Telescope, AnimalDetector }

	[System.Serializable]
	public class Module
	{
		public string id;
		public Capability grants;
		[Tooltip("Name of the hardpoint empty in the model, e.g. HP_Dish")]
		public string hardpoint;
		public GameObject prefab;
		[Tooltip("Cruise drive tiers: the top-speed multiplier this tier gives")]
		public float value = 1;
		public float mass;
	}

	[Tooltip("Every capability from the start, the game as it is before the puzzles hand modules out")]
	public bool startWithAllModules = true;
	public List<Module> modules = new();

	private readonly HashSet<string> _unlocked = new();
	private readonly Dictionary<string, GameObject> _fitted = new();

	/// Whether the ship has a capability
	public bool Has(Capability capability)
	{
		return startWithAllModules || modules.Any(m => m.grants == capability && _unlocked.Contains(m.id));
	}

	/// The hardpoint empty by name, or null
	public Transform Hardpoint(string name)
	{
		return GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
	}

	/// The ids unlocked so far (for the save)
	public IEnumerable<string> Unlocked => _unlocked;

	/// Fits a module: its prefab goes on its hardpoint, replacing whatever earlier tier sat there, and its mass joins
	/// the hull's (thrust is acceleration-mode, so mass only changes collisions; the centre of mass stays at the
	/// origin as Ship insists)
	public void Unlock(string id)
	{
		Module module = modules.FirstOrDefault(m => m.id == id);
		if (module == null || !_unlocked.Add(id))
		{
			return;
		}
		Transform hardpoint = Hardpoint(module.hardpoint);
		if (!hardpoint || !module.prefab)
		{
			return;
		}
		if (_fitted.TryGetValue(module.hardpoint, out GameObject old) && old)
		{
			Destroy(old);
		}
		GameObject fitted = Instantiate(module.prefab, hardpoint);
		fitted.transform.localPosition = Vector3.zero;
		fitted.transform.localRotation = Quaternion.identity;
		foreach (Transform t in fitted.GetComponentsInChildren<Transform>(true))
		{
			t.gameObject.layer = gameObject.layer;
		}
		_fitted[module.hardpoint] = fitted;
		Rigidbody rb = GetComponent<Rigidbody>();
		if (rb)
		{
			rb.mass += module.mass;
			rb.ResetInertiaTensor();
			rb.centerOfMass = Vector3.zero;
		}
	}
}
