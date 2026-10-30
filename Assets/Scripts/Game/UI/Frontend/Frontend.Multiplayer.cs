using System.Collections.Generic;
using Steamworks;
using UnityEngine;
using UnityEngine.UIElements;

/// The Multiplayer screen, pushed over the main menu like Settings: Host or Join, then the lobby. An accepted Steam
/// invite comes straight to the lobby (at once on the main menu; otherwise the next time it shows)
public partial class Frontend
{
	private enum MultiplayerView { Choice, Join, Lobby }

	private VisualElement _multiplayer;
	private MultiplayerView _multiplayerView;
	private string _joinListShown;   // what the join lists show, so they're rebuilt only when it changes (keeping the focus)
	private string _disconnectedWhy;   // lost the host while loading: warned once the world shows

	private bool MultiplayerOpen => _multiplayer != null;

	private void ListenToLobby(bool listen)
	{
		Lobby.Changed -= RefreshMultiplayer;
		Lobby.InviteAccepted -= OnInviteAccepted;
		Lobby.Launched -= OnLaunched;
		Lobby.Disconnected -= OnDisconnected;
		Lobby.Note -= OnNote;
		if (!listen)
		{
			return;
		}
		Lobby.Disconnected += OnDisconnected;
		Lobby.Note += OnNote;
		Lobby.Changed += RefreshMultiplayer;
		Lobby.InviteAccepted += OnInviteAccepted;
		Lobby.Launched += OnLaunched;
	}

	private void OpenMultiplayer(MultiplayerView view)
	{
		if (_screens == null)
		{
			return;
		}
		if (_multiplayer == null)
		{
			_multiplayer = Open("Multiplayer", _screens);
			if (_multiplayer == null)
			{
				return;
			}
			if (_base != null)
			{
				_base.style.display = DisplayStyle.None;
			}

			VisualElement m = _multiplayer;
			m.Q<Button>("mp-host").clicked += () =>
			{
				Lobby.Instance.Host();
				ShowMultiplayer(MultiplayerView.Lobby);
			};
			m.Q<Button>("mp-join").clicked += () => ShowMultiplayer(MultiplayerView.Join);
			m.Q<Button>("mp-join-address").clicked += () =>
			{
				Lobby.Instance.JoinByAddress(m.Q<TextField>("mp-address").value);
				ShowMultiplayer(MultiplayerView.Lobby);
			};
			m.Q<Button>("mp-invite").clicked += () => Lobby.Instance.Invite();
			m.Q<Button>("mp-ready").clicked += () => Lobby.Instance.SetReady(!Lobby.Instance.MeReady);
			m.Q<Button>("mp-launch").clicked += () => Lobby.Instance.Launch();
			// A swatch per suit colour
			VisualElement colours = m.Q("mp-colours");
			for (int i = 0; i < SuitPalette.Count; i++)
			{
				int colour = i;
				Button swatch = new Button(() => Lobby.Instance.ChooseColour(colour)) { name = "mp-colour-" + i, tooltip = SuitPalette.Names[i] };
				swatch.AddToClassList("fe-mp__swatch");
				swatch.style.backgroundColor = SuitPalette.Swatch(i);
				colours.Add(swatch);
			}

			// A button per role: who holds it, or free to take
			VisualElement roles = m.Q("mp-roles");
			for (int i = 0; i < Lobby.Roles.Length; i++)
			{
				int role = i;
				Button button = new Button(() => Lobby.Instance.ChooseRole(role)) { name = "mp-role-" + i };
				button.AddToClassList("fe-button");
				button.AddToClassList("fe-button--compact");
				button.AddToClassList("fe-mp__role");
				roles.Add(button);
			}
			// Enter sends the line and keeps the field for the next one
			TextField say = m.Q<TextField>("mp-say");
			say.RegisterCallback<KeyDownEvent>(e =>
			{
				if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter)
				{
					return;
				}
				Lobby.Instance.Say(say.value);
				say.SetValueWithoutNotify("");
				e.StopPropagation();
				FocusSoon(say);
			}, TrickleDown.TrickleDown);
			m.Q<Button>("mp-back").clicked += MultiplayerBack;
			// Games come and go on the network: the join lists look again every second
			m.schedule.Execute(() => { if (_multiplayerView == MultiplayerView.Join)
			{
				RefreshMultiplayer();
			} }).Every(1000);
			m.Query(className: "fe-row").ForEach(row =>
			{
				row.RegisterCallback<FocusInEvent>(_ => row.AddToClassList("fe-row--focused"));
				row.RegisterCallback<FocusOutEvent>(_ => row.RemoveFromClassList("fe-row--focused"));
			});
		}

		ShowMultiplayer(view);
	}

	private void ShowMultiplayer(MultiplayerView view)
	{
		if (_multiplayer == null)
		{
			return;
		}
		_multiplayerView = view;
		_multiplayer.EnableInClassList("fe-mp--choice", view == MultiplayerView.Choice);
		_joinListShown = null;
		VisualElement m = _multiplayer;
		m.Q("mp-choice").style.display = view == MultiplayerView.Choice ? DisplayStyle.Flex : DisplayStyle.None;
		m.Q("mp-join-view").style.display = view == MultiplayerView.Join ? DisplayStyle.Flex : DisplayStyle.None;
		m.Q("mp-lobby-view").style.display = view == MultiplayerView.Lobby ? DisplayStyle.Flex : DisplayStyle.None;
		m.Q<Button>("mp-back").text = view == MultiplayerView.Lobby ? "Leave" : "Back";
		RefreshMultiplayer();
		FocusSoon(view == MultiplayerView.Choice ? m.Q("mp-host") : view == MultiplayerView.Join ? FirstFocusable(m.Q("mp-join-view")) : m.Q("mp-back"));
	}

	/// The lobby's state on screen: the title, the status line, the friends' lobbies or the players
	private void RefreshMultiplayer()
	{
		if (_multiplayer == null)
		{
			return;
		}
		Lobby lobby = Lobby.Instance;
		VisualElement m = _multiplayer;
		bool inLobby = lobby.Now != Lobby.State.None;
		if (_multiplayerView == MultiplayerView.Lobby && !inLobby && lobby.Status == "")
		{
			ShowMultiplayer(MultiplayerView.Choice);
			return;
		}

		SetText(m, "mp-title", _multiplayerView == MultiplayerView.Lobby ? "LOBBY" : _multiplayerView == MultiplayerView.Join ? "JOIN" : "MULTIPLAYER");
		string status = lobby.Status;
		if (_multiplayerView == MultiplayerView.Choice && !SteamSession.Ready)
		{
			status = $"Steam isn't available ({SteamSession.Problem}): hosting and joining work by IP address only";
		}
		SetText(m, "mp-status", status);

		if (_multiplayerView == MultiplayerView.Join)
		{
			List<(string name, CSteamID lobby)> lobbies = lobby.FriendLobbies();
			List<LobbyBeacon.Heard> games = lobby.Beacon ? lobby.Beacon.Games() : new List<LobbyBeacon.Heard>();
			string shown = SteamSession.Ready + ";";
			foreach ((string name, CSteamID id) in lobbies)
			{
				shown += name + id + ";";
			}
			foreach (LobbyBeacon.Heard g in games)
			{
				shown += $"{g.Name}{g.Address}{g.Players}{g.InGame};";
			}
			if (shown == _joinListShown)
			{
				return;
			}
			_joinListShown = shown;

			VisualElement lan = m.Q("mp-lan");
			lan.Clear();
			if (games.Count == 0)
			{
				Label none = new Label("No games hosted on this network right now") { pickingMode = PickingMode.Ignore };
				none.AddToClassList("fe-hint");
				lan.Add(none);
			}

			foreach (LobbyBeacon.Heard game in games)
			{
				string address = game.Address;
				Button join = new Button(() =>
				{
					Lobby.Instance.JoinByAddress(address);
					ShowMultiplayer(MultiplayerView.Lobby);
				}) { text = $"{game.Name}'s game    {game.Players}/{game.MaxPlayers} players{(game.InGame ? "    in progress" : "")}" };
				join.AddToClassList("fe-button");
				join.AddToClassList("fe-button--compact");
				join.SetEnabled(!game.InGame && game.Players < game.MaxPlayers);
				lan.Add(join);
			}

			UiSounds.Hook(lan);

			VisualElement friends = m.Q("mp-friends");
			friends.Clear();
			if (lobbies.Count == 0)
			{
				friends.Add(new Label(SteamSession.Ready ? "No friends are hosting right now" : "Steam isn't running") { pickingMode = PickingMode.Ignore });
				friends[0].AddToClassList("fe-hint");
			}

			foreach ((string name, CSteamID id) in lobbies)
			{
				Button join = new Button(() =>
				{
					Lobby.Instance.Join(id);
					ShowMultiplayer(MultiplayerView.Lobby);
				}) { text = $"{name}'s lobby" };
				join.AddToClassList("fe-button");
				join.AddToClassList("fe-button--compact");
				friends.Add(join);
			}

			UiSounds.Hook(friends);
		}

		if (_multiplayerView == MultiplayerView.Lobby)
		{
			VisualElement members = m.Q("mp-members");
			members.Clear();
			foreach (LobbyPlayer player in lobby.Players)
			{
				string role = player.Role >= 0 && player.Role < Lobby.Roles.Length ? Lobby.Roles[player.Role] : "no role yet";
				Label row = new Label($"{player.Name}{(player.Host ? "  (host)" : "")}    {role}    {(player.Ready ? "READY" : "not ready")}") { pickingMode = PickingMode.Ignore };
				row.AddToClassList("fe-mp__member");
				row.EnableInClassList("fe-mp__member--ready", player.Ready);
				if (player.Colour >= 0)
				{
					row.style.borderLeftColor = SuitPalette.Swatch(player.Colour);
				}
				members.Add(row);
			}

			bool connected = lobby.Now == Lobby.State.InLobby && lobby.Players.Count > 0;
			int myColour = lobby.MyColour;
			for (int i = 0; i < SuitPalette.Count; i++)
			{
				VisualElement swatch = m.Q("mp-colour-" + i);
				swatch.EnableInClassList("fe-mp__swatch--mine", i == myColour);
				swatch.SetEnabled(connected);
			}

			int mine = lobby.MyRole;
			for (int i = 0; i < Lobby.Roles.Length; i++)
			{
				Button button = m.Q<Button>("mp-role-" + i);
				string holder = lobby.RoleHolder(i);
				button.text = holder == "" ? $"{Lobby.Roles[i]}  (free)" : $"{Lobby.Roles[i]}  {holder}";
				button.EnableInClassList("fe-mp__role--mine", i == mine);
				button.SetEnabled(connected && (holder == "" || i == mine));
			}

			Button ready = m.Q<Button>("mp-ready");
			ready.SetEnabled(connected && mine >= 0);
			ready.text = lobby.MeReady ? "Not ready" : "Ready";
			m.Q("mp-say").SetEnabled(connected);
			// Launch: the host's, once everyone's ready
			Button launch = m.Q<Button>("mp-launch");
			launch.style.display = lobby.IsHost ? DisplayStyle.Flex : DisplayStyle.None;
			launch.SetEnabled(connected && lobby.AllReady);
			if (lobby.AllReady)
			{
				SetText(m, "mp-status", lobby.IsHost ? "Everyone's ready: launch when you like" : "Everyone's ready: waiting for the host to launch");
			}

			// The board, newest at the bottom, kept scrolled to it
			ScrollView board = m.Q<ScrollView>("mp-board");
			board.Clear();
			foreach (LobbyLine line in lobby.Board)
			{
				Label text = new Label(line.Name == "" ? line.Text : $"{line.Name}:  {line.Text}") { pickingMode = PickingMode.Ignore };
				text.AddToClassList("fe-mp__line");
				text.EnableInClassList("fe-mp__line--note", line.Name == "");
				board.Add(text);
			}

			board.schedule.Execute(() => board.scrollOffset = new Vector2(0, float.MaxValue)).StartingIn(20);

			Button invite = m.Q<Button>("mp-invite");
			invite.style.display = lobby.OverSteam ? DisplayStyle.Flex : DisplayStyle.None;
			m.Q("mp-invite-note").style.display = lobby.OverSteam && Application.isEditor ? DisplayStyle.Flex : DisplayStyle.None;
		}
	}

	/// Back a step: the lobby is left, the join list goes back to the choice, the choice closes the screen
	private void MultiplayerBack()
	{
		// Esc while typing a message only stops typing
		VisualElement say = _multiplayer?.Q("mp-say");
		if (say != null && FocusedElement() is { } focused && say.Contains(focused))
		{
			say.Blur();
			FocusSoon(_multiplayer.Q("mp-ready"));
			return;
		}

		if (_multiplayerView == MultiplayerView.Lobby)
		{
			Lobby.Instance.Leave();
			ShowMultiplayer(MultiplayerView.Choice);
		}
		else if (_multiplayerView == MultiplayerView.Join)
		{
			ShowMultiplayer(MultiplayerView.Choice);
		}
		else
		{
			CloseMultiplayer();
		}
	}

	private void CloseMultiplayer()
	{
		if (_multiplayer == null)
		{
			return;
		}
		_multiplayer.RemoveFromHierarchy();
		_multiplayer = null;
		if (_base != null)
		{
			_base.style.display = DisplayStyle.Flex;
			FocusSoon(_base.Q("multiplayer") ?? FirstFocusable(_base));
		}
	}

	/// The host launched: into the multiplayer scene, still connected (a new game; no save is loaded)
	private void OnLaunched()
	{
		if (_page != Page.Home)
		{
			return;
		}
		CloseMultiplayer();
		_pendingSave = null;
		LoadGame(NetworkScene, NetworkScenePath);   // GameSetUp seats this player at Lobby.LaunchedRole's console
	}

	/// Lost the host in the game: pause, warn, and back to the main menu (in the lobby, its status line says so)
	private void OnDisconnected(string why)
	{
		if (_page == Page.Loading)
		{
			_disconnectedWhy = why;
			return;
		}

		_disconnectedWhy = null;
		if (_page != Page.Playing && _page != Page.Paused)
		{
			return;
		}
		if (_page == Page.Playing)
		{
			Raise(PauseEvent);
		}
		UiSounds.Click();
		Alert("Disconnected", $"{why}.\nReturning to the main menu.", "Main menu", LoadMenu);
	}

	/// Someone joining or leaving, shown over the game (the lobby's board has it already)
	private void OnNote(string text)
	{
		if (_page == Page.Playing || _page == Page.Paused)
		{
			Notice(text);
		}
	}

	private void OnInviteAccepted()
	{
		if (_page == Page.Home && !DialogOpen)
		{
			JoinPendingInvite();
		}
		else if (_page != Page.Splash)
		{
			Notice("Steam invite accepted: you'll join the lobby back at the main menu");
		}
	}

	/// Straight to the lobby of the invite accepted last (called on the main menu)
	private void JoinPendingInvite()
	{
		Lobby lobby = Lobby.Instance;
		if (!lobby || !lobby.HasPendingInvite)
		{
			return;
		}
		if (SettingsOpen)
		{
			CloseSettings();
		}
		OpenMultiplayer(MultiplayerView.Lobby);
		lobby.JoinPendingInvite();
	}
}
