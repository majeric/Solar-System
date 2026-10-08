using GeometryNodes;
using UnityEngine;

/// The shuttle's boarding stair: out only while the shuttle is parked on the ground, folded away otherwise, as the
/// jalopy's ladder is. Docked at a port it hung inside the airlock's collar and the astronaut walking back to the cabin
/// stuck on its steps (2026-10-06). It turns the graph's live Stair Out input (the steps fold up to the iris's sill)
/// and its colliders come and go with it.
public class ShuttleStair : MonoBehaviour
{
	[Tooltip("The shuttle's graph renderer, whose live Stair Out input this turns")]
	public GeometryGraphRenderer model;
	[Tooltip("The steps' colliders")]
	public Collider[] steps;
	[Tooltip("How long the stair takes to come out or fold away (s)")]
	public float seconds = 0.8f;

	private Ship _ship;
	private float _amount = -1;

	private void Awake()
	{
		_ship = GetComponentInParent<Ship>();
	}

	private void Update()
	{
		float target = _ship && _ship.IsParked && !_ship.IsAnchored ? 1 : 0;
		if (_amount < 0)
		{
			_amount = target;
		}
		else if (Mathf.Approximately(_amount, target))
		{
			return;
		}
		else
		{
			_amount = Mathf.MoveTowards(_amount, target, Time.deltaTime / seconds);
		}
		if (model)
		{
			model.SetLive("Stair Out", Mathf.SmoothStep(0, 1, _amount));
		}
		foreach (Collider step in steps)
		{
			if (step)
			{
				step.enabled = _amount > 0.5f;
			}
		}
	}
}
