using GeometryNodes;
using UnityEngine;

/// The shuttle's boarding stair: out only while the shuttle is parked on the ground, folded away otherwise, as the
/// jalopy's ladder is. Docked at a port it hung inside the airlock's collar and the astronaut walking back to the cabin
/// stuck on its steps (2026-10-06). It turns the graph's live Stair Out input (the steps fold up to the iris's sill)
/// and its colliders come and go with it. With the stair away the port's floor stops 0.32 m short of the threshold, a
/// gap the astronaut's feet dropped into and stuck at, so the dock's sill fills it while the shuttle is held at a port.
public class ShuttleStair : MonoBehaviour
{
	[Tooltip("The shuttle's graph renderer, whose live Stair Out input this turns")]
	public GeometryGraphRenderer model;
	[Tooltip("The graph input the stair's opening turns")]
	public string input = "Stair Out";
	[Tooltip("Or the stair baked as frames (the Solarpunk Shuttle's), shown at the stair's opening")]
	public ModelFrames frames;
	[Tooltip("The steps' colliders")]
	public Collider[] steps;
	[Tooltip("The floor from the threshold to a port's tongue, there only while docked")]
	public Collider dockSill;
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
		if (dockSill)
		{
			dockSill.enabled = _ship && _ship.IsAnchored;
		}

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
			model.SetLive(input, Mathf.SmoothStep(0, 1, _amount));
		}
		if (frames)
		{
			frames.Show(Mathf.SmoothStep(0, 1, _amount));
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
