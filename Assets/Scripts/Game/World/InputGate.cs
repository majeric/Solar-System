using System.Collections.Generic;

/// Whether something takes the player's input. Anything can block it (a menu, a cutscene) and names itself, so one
/// opening it doesn't reopen it for the others, and the HUD can say why
public sealed class InputGate
{
	private readonly List<string> _blockers = new List<string>();

	public bool Open => _blockers.Count == 0;

	/// The first blocker's name, or empty when open
	public string Why => Open ? "" : _blockers[0];

	public void Block(string who)
	{
		if (!_blockers.Contains(who))
		{
			_blockers.Add(who);
		}
	}

	public void Release(string who)
	{
		_blockers.Remove(who);
	}
}
