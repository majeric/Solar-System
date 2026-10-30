using HFSMOpus.Context;
using HFSMOpus.Core;
using HFSMOpus.Data;
using HFSMOpus.Machine;
using HFSMOpus.Registry;
using HFSMOpus.States;
using UnityEngine;

/// The ship's state machine (chart: Resources/StateCharts/Ship.json): which mode the ship is in, owned in one place
/// so the nav ball, the HUD, the ladder and the tests all read the same answer. The states only say when; the work
/// (holding the hull in its frame, letting it go) stays in Ship, which the states call.
public static class ShipFlight
{
	public static readonly ContextKey<Ship> ShipKey = new("ship");

	/// Resting on the ground, quiet and level long enough to park (set by Ship each physics step, on change only)
	public static readonly ContextKey<bool> Settled = new("settled");

	/// The pilot's thrust keys are down: a held ship lets go
	public static readonly ContextKey<bool> Thrusting = new("thrusting");

	/// Rested on the ground from below within the last half second (Free: Resting rather than Flying)
	public static readonly ContextKey<bool> Resting = new("resting");

	public static readonly HFSMEvent Anchor = new("Anchor");
	public static readonly HFSMEvent Follow = new("Follow");
	public static readonly HFSMEvent Release = new("Release");

	private static TextAsset _chart;

	/// A started machine for this ship, or null (the errors logged) if the chart doesn't build
	public static StateMachine Build(Ship ship)
	{
		if (!_chart)
		{
			_chart = Resources.Load<TextAsset>("StateCharts/Ship");
		}
		StateMachineBuilder builder = StateMachineBuilder.FromTextAsset(_chart);
		StateMachine machine = builder.Build();
		if (machine == null)
		{
			foreach (string error in builder.Errors)
			{
				Debug.LogError($"Ship chart: {error}", ship);
			}
			return null;
		}
		machine.Context.Set(ShipKey, ship);
		machine.Start();
		return machine;
	}
}

/// Kinematic and carried round in a frame (ShipFlight); leaving it, a free body again moving with that frame
[HFSMState("Ship.Held")]
public sealed class ShipHeldState : State
{
	public override void OnEnter(IStateContext ctx)
	{
		ctx.Get(ShipFlight.ShipKey).OnHeld();
	}

	public override void OnExit(IStateContext ctx)
	{
		ctx.Get(ShipFlight.ShipKey).OnReleased();
	}
}

/// Taking off (Resting to Flying, or thrusting out of Held): the door shuts itself, so an open door means the ship is
/// parked or docked (Majeric, 2026-10-26). Held leaves to Flying, not through Resting, so its thrust shuts it too: the
/// game starts seated in the parked shuttle with its iris open
[HFSMAction("Ship.ShutDoor")]
public sealed class ShipShutDoorAction : ActionBase
{
	public override void Execute(IStateContext context, HFSMEvent currentEvent)
	{
		context.Get(ShipFlight.ShipKey).ShutDoorOnTakeOff();
	}
}

/// Parked where it settled on the ground, held in the ground's frame (ShipFlight)
[HFSMState("Ship.Landed")]
public sealed class ShipLandedState : State
{
	public override void OnEnter(IStateContext ctx)
	{
		ctx.Get(ShipFlight.ShipKey).OnLanded();
	}
}
