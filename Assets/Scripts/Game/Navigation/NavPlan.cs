using System;
using System.Collections.Generic;
using UnityEngine;

/// One burn of the navigation station's plan: when, by the game's clock (GameClock.Now, so a stored plan
/// doesn't go stale as "seconds from now" would), and the change of velocity (radial, normal, prograde round the body
/// the ship is orbiting then, as Burn)
public struct PlannedBurn
{
	public double At;
	public Vector3 DeltaV;
	/// Fixed, or a circularising burn at a periapsis or apoapsis, which the autopilot aims again shortly before it
	/// from the flight as flown so far (the burns before it never land exactly where planned)
	public byte Kind;

	public const byte Fixed = 0, CirculariseAtPeriapsis = 1, CirculariseAtApoapsis = 2;
}

/// The flight plan made at the navigation station (NavPlanner) and flown by the autopilot (NavAutopilot): the one
/// owner of the planned burns, in time order. TrajectoryPredictor.Current takes them into account (the runner copies
/// them into PlannedBurns as seconds from each prediction's start); in a multiplayer game CrewPlan keeps everyone's
/// the same, so the plan shows on every hologram and reaches whoever flies the ship
public static class NavPlan
{
	private static readonly List<PlannedBurn> List = new();

	public static IReadOnlyList<PlannedBurn> Burns => List;

	/// Bumped by every change (the predictor's runner predicts again at once, so a dragged burn's path follows)
	public static int Version { get; private set; }

	/// The autopilot is to fly the plan
	public static bool Engaged { get; private set; }

	/// How far ahead the plan's predictions should reach (the game's clock; 0: the predictor's own Horizon is
	/// enough). A transfer to another planet takes hours, and its encounter must be in the drawn path
	public static double Until { get; private set; }

	/// A change made on this machine (by the planner or the autopilot), for CrewPlan to send on; changes that came
	/// from the network don't raise it
	public static event Action Changed;

	/// While the first burn is being flown, the change of velocity still to come (radial, normal, prograde now):
	/// the predictions take it as a burn now in its place, so the path shows where the ship will end up
	public static bool InProgress { get; private set; }
	public static Vector3 Remaining { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		List.Clear();
		Engaged = false;
		InProgress = false;
		Until = 0;
		Version++;
	}

	/// Adds a burn; returns its index
	public static int Add(double at, Vector3 deltaV, byte kind = PlannedBurn.Fixed)
	{
		var index = Insert(new PlannedBurn { At = at, DeltaV = deltaV, Kind = kind });
		Touch(true);
		return index;
	}

	/// Changes a burn's moment and change of velocity; returns its index (the order is kept by time)
	public static int Set(int index, double at, Vector3 deltaV)
	{
		if (index < 0 || index >= List.Count)
		{
			return -1;
		}
		var old = List[index];
		if (old.At == at && old.DeltaV == deltaV)
		{
			return index;
		}
		List.RemoveAt(index);
		index = Insert(new PlannedBurn { At = at, DeltaV = deltaV, Kind = old.Kind });
		Touch(true);
		return index;
	}

	public static void Remove(int index)
	{
		if (index < 0 || index >= List.Count)
		{
			return;
		}
		List.RemoveAt(index);
		if (index == 0)
		{
			InProgress = false;
		}
		if (List.Count == 0)
		{
			Engaged = false;
			Until = 0;
		}

		Touch(true);
	}

	/// Removes a burn on this machine only (each machine drops a burn whose moment has passed unflown by itself)
	internal static void Drop(int index)
	{
		if (index < 0 || index >= List.Count)
		{
			return;
		}
		List.RemoveAt(index);
		if (index == 0)
		{
			InProgress = false;
		}
		if (List.Count == 0)
		{
			Engaged = false;
			Until = 0;
		}

		Touch(false);
	}

	public static void Clear()
	{
		List.Clear();
		Engaged = false;
		InProgress = false;
		Until = 0;
		Touch(true);
	}

	/// Asks the predictions to reach this moment (the game's clock), at least
	public static void Reach(double until)
	{
		if (until <= Until)
		{
			return;
		}
		Until = until;
		Touch(true);
	}

	public static void Engage(bool on)
	{
		on &= List.Count > 0;
		if (Engaged == on)
		{
			return;
		}
		Engaged = on;
		if (!on)
		{
			InProgress = false;
		}
		Touch(true);
	}

	/// The first burn is being flown: what's still to come (or false when it ends). Not sent on: the others' copies
	/// keep the burn as planned until it's done
	internal static void Flying(bool on, Vector3 remaining = default)
	{
		InProgress = on && List.Count > 0;
		Remaining = remaining;
	}

	/// The whole plan from the network (CrewPlan): replaces this machine's, without sending it back
	internal static void Replace(IList<PlannedBurn> burns, bool engaged, double until = 0)
	{
		Until = until;
		List.Clear();
		if (burns != null)
		{
			foreach (var b in burns)
			{
				Insert(b);
			}
		}

		Engaged = engaged && List.Count > 0;
		if (!Engaged)
		{
			InProgress = false;
		}
		Touch(false);
	}

	/// The plan as the predictor takes it: seconds from now (the clock of the prediction's start), the burn being
	/// flown as what's left of it, now
	public static void FillRelative(List<Burn> into, double now)
	{
		into.Clear();
		for (var i = 0; i < List.Count; i++)
		{
			if (i == 0 && InProgress)
			{
				into.Add(new Burn { Time = 0, DeltaV = Remaining });
				continue;
			}

			into.Add(new Burn { Time = Math.Max(0, List[i].At - now), DeltaV = List[i].DeltaV });
		}
	}

	private static int Insert(PlannedBurn burn)
	{
		var i = List.Count;
		while (i > 0 && List[i - 1].At > burn.At)
		{
			i--;
		}
		List.Insert(i, burn);
		return i;
	}

	private static void Touch(bool local)
	{
		Version++;
		if (local)
		{
			Changed?.Invoke();
		}
	}
}
