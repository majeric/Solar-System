using HFSMOpus.Context;
using HFSMOpus.Core;
using HFSMOpus.Data;
using HFSMOpus.Machine;
using HFSMOpus.Registry;
using HFSMOpus.States;
using UnityEngine;

/// The app's flow as a state machine (chart: Resources/StateCharts/App.json): which page shows, which scene loads, and
/// each stage of building the world behind the loading screen are states; Frontend.cs keeps the work they call. The
/// states are nested here so they can reach the frontend's own fields.
public partial class Frontend
{
	private static readonly ContextKey<Frontend> FrontendKey = new("frontend");
	private static readonly ContextKey<bool> InGameSceneKey = new("inGameScene");
	private static readonly ContextKey<bool> PendingSaveKey = new("pendingSave");
	private static readonly ContextKey<bool> LoadFromMenuKey = new("loadFromMenu");

	private static readonly HFSMEvent BackEvent = new("Back");
	private static readonly HFSMEvent PauseEvent = new("Pause");
	private static readonly HFSMEvent ResumeEvent = new("Resume");
	private static readonly HFSMEvent LoadGameEvent = new("LoadGame");
	private static readonly HFSMEvent LoadMenuEvent = new("LoadMenu");
	private static readonly HFSMEvent WorldLoadedEvent = new("WorldLoaded");
	private static readonly HFSMEvent MenuLoadedEvent = new("MenuLoaded");
	private static readonly HFSMEvent LoadFailedEvent = new("LoadFailed");

	private StateMachine _flow;
	private ulong _flowTick;

	// The scene a LoadGame event loads, and the loading screen's progress (0 to 1), which the stages set
	private string _loadScene = GameScene, _loadScenePath = GameScenePath;
	private float _loadProgress;

	/// Builds and starts the flow, and takes its first step at once: started in the game scene, the world is held
	/// back (Generating) before any of the scene's Start calls
	private void StartFlow(bool inGameScene)
	{
		StateMachineBuilder builder = StateMachineBuilder.FromTextAsset(Resources.Load<TextAsset>("StateCharts/App"));
		_flow = builder.Build();
		if (_flow == null)
		{
			foreach (string error in builder.Errors)
			{
				Debug.LogError("App chart: " + error);
			}
			return;
		}
		_flow.Context.Set(FrontendKey, this);
		_flow.Context.Set(InGameSceneKey, inGameScene);
		_flow.Start();
		TickFlow();
	}

	private void TickFlow()
	{
		_flow?.Update(new UpdateTick(++_flowTick, Time.unscaledDeltaTime, Time.unscaledDeltaTime, Time.unscaledTimeAsDouble));
	}

	private void Raise(HFSMEvent evt)
	{
		_flow?.DispatchEvent(evt);
	}

	private bool InState(string id)
	{
		IState state = _flow?.FindState(id);
		return state != null && state.Status == StateStatus.Active;
	}

	/// Loads a game scene behind the loading screen: from the menu at once, from the pause menu once the curtain has
	/// closed (a save, if one is pending, is applied once the world has settled)
	private void LoadGame(string scene = GameScene, string scenePath = GameScenePath)
	{
		_loadScene = scene;
		_loadScenePath = scenePath;
		_flow.Context.Set(LoadFromMenuKey, _page is Page.Home or Page.Splash);
		_flow.Context.Set(PendingSaveKey, _pendingSave != null);
		Raise(LoadGameEvent);
	}

	/// Back to the menu scene (out of a multiplayer game too: as the host, this sends the others home)
	private void LoadMenu()
	{
		if (Lobby.Instance && Lobby.Instance.Now != Lobby.State.None)
		{
			Lobby.Instance.Leave();
		}
		Raise(LoadMenuEvent);
	}

	// =================================================================== states
	[HFSMState("Frontend.Splash")]
	public sealed class SplashState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			ctx.Get(FrontendKey).EnterSplash();
		}

		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			if (ctx.TimeInState > SplashSeconds || ctx.TimeInState > 0.3f && Input.anyKeyDown)
			{
				ctx.DispatchEvent(new HFSMEvent("SplashDone"));
			}
		}
	}

	[HFSMState("Frontend.Home")]
	public sealed class HomeState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			Time.timeScale = 1;
			frontend.EnterHome();
		}

		/// Back on the main menu asks whether to quit
		public override bool OnEvent(IStateContext ctx, HFSMEvent evt)
		{
			if (evt.Name != BackEvent.Name)
			{
				return false;
			}
			UiSounds.Click();
			ctx.Get(FrontendKey).ConfirmQuitGame();
			return true;
		}
	}

	[HFSMState("Frontend.Covering")]
	public sealed class CoveringState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			ctx.Get(FrontendKey).EnterLoading("Loading the solar system");
		}

		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			if (ctx.TimeInState >= CurtainSeconds)
			{
				ctx.DispatchEvent(new HFSMEvent("Covered"));
			}
		}
	}

	[HFSMState("Frontend.LoadingScene")]
	public sealed class LoadingSceneState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			if (frontend._page != Page.Loading)
			{
				frontend.EnterLoading("Loading the solar system");
			}
			frontend._loadProgress = 0;
			frontend.LeaveWorld();
			frontend._sceneLoad = LoadScene(frontend._loadScene, frontend._loadScenePath);
			if (frontend._sceneLoad != null)
			{
				return;
			}
			Debug.LogError($"Frontend: the {frontend._loadScene} scene is missing ({frontend._loadScenePath})");
			frontend._pendingSave = null;
			if (ctx.Get(LoadFromMenuKey))
			{
				frontend.Notice("The game scene isn't in the build settings", true);
			}
			ctx.DispatchEvent(LoadFailedEvent);
		}

		/// The scene's own load is the first quarter; OnSceneLoaded raises WorldLoaded when it arrives
		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			frontend._loadProgress = frontend._sceneLoad != null ? 0.25f * Mathf.Clamp01(frontend._sceneLoad.progress / 0.9f) : 0;
		}
	}

	[HFSMState("Frontend.Generating")]
	public sealed class GeneratingState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			frontend._sceneLoad = null;
			frontend.PrepareWorld();
			if (frontend._page != Page.Loading)
			{
				frontend.EnterLoading("Charting the solar system");
			}
			frontend._status = "Charting the solar system";
		}

		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			int count = frontend._generatorCount;
			frontend._loadProgress = count == 0 ? 0.75f : 0.25f + 0.5f * (count - frontend._toGenerate.Count) / count;
			// Let the loading screen draw before the first planet (a planet takes a moment or two)
			if (Time.frameCount < frontend._prepareFrame + 2)
			{
				return;
			}
			frontend._toGenerate.RemoveAll(g => !g);
			if (frontend._toGenerate.Count == 0)
			{
				ctx.DispatchEvent(new HFSMEvent("Generated"));
				return;
			}
			// One planet a frame: it builds in its Start at the next frame, under the label drawn in this one
			CelestialBodyGenerator generator = frontend._toGenerate[0];
			frontend._toGenerate.RemoveAt(0);
			generator.enabled = true;
			CelestialBody body = generator.GetComponentInParent<CelestialBody>();
			frontend._status = "Building " + (body ? body.bodyName : generator.name);
		}
	}

	[HFSMState("Frontend.Settling")]
	public sealed class SettlingState : State
	{
		private int _frames;
		private bool _reportedLoaded;

		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			_frames = 3;
			_reportedLoaded = false;
			frontend._status = "Setting the planets in motion";
			frontend._loadProgress = 0.76f;
		}

		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			if (--_frames > 0)
			{
				return;
			}
			Frontend frontend = ctx.Get(FrontendKey);
			// A multiplayer game: every world starts together, when the host says go (Lobby.Session)
			if (Lobby.Instance && Lobby.Instance.InGame && !Lobby.Instance.WorldReleased)
			{
				if (!_reportedLoaded)
				{
					_reportedLoaded = true;
					Lobby.Instance.ReportLoaded();
				}
				frontend._status = "Waiting for the crew";
				_frames = 1;
				return;
			}
			foreach (Behaviour behaviour in frontend._heldBack)
			{
				if (behaviour)
				{
					behaviour.enabled = true;
				}
			}
			frontend._heldBack.Clear();
			ctx.DispatchEvent(new HFSMEvent("Settled"));
		}
	}

	/// The world runs for a while behind the loading screen (seconds of game time), and the shaders are prepared
	[HFSMState("Frontend.WarmUp")]
	public sealed class WarmUpState : State
	{
		[HFSMParam("seconds")] private float _seconds = 1;
		private float _from, _until;

		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			Time.timeScale = 1;
			frontend._status = "Letting the world run";
			_from = frontend._loadProgress;
			_until = Time.time + _seconds;
		}

		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			bool prepared = ShaderWarmUp.Step();
			float ran = 1 - Mathf.Clamp01((_until - Time.time) / Mathf.Max(_seconds, 0.01f));
			frontend._loadProgress = Mathf.Lerp(_from, 1, Mathf.Min(ran, ShaderWarmUp.Progress));
			if (!prepared)
			{
				frontend._status = "Preparing the shaders";
			}
			else if (Time.time >= _until)
			{
				ctx.DispatchEvent(new HFSMEvent("WarmedUp"));
			}
		}
	}

	[HFSMState("Frontend.Applying")]
	public sealed class ApplyingState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			frontend._status = "Restoring your save";
			frontend._loadProgress = 0.9f;
			frontend.FindWorld();
			string warning = frontend._ship && frontend._player ? GameSave.Apply(frontend._pendingSave, frontend._ship, frontend._player) : "The ship or the astronaut is missing";
			frontend._pendingSave = null;
			ctx.Set(PendingSaveKey, false);
			if (warning != null)
			{
				Debug.LogWarning("Loading the save: " + warning);
				frontend.Notice(warning, true);
			}
			ctx.DispatchEvent(new HFSMEvent("Applied"));
		}
	}

	[HFSMState("Frontend.Playing")]
	public sealed class PlayingState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			ctx.Get(FrontendKey).EnterPlaying();
		}

		/// Back pauses (the chart's transition); this only clicks
		public override bool OnEvent(IStateContext ctx, HFSMEvent evt)
		{
			if (evt.Name == BackEvent.Name)
			{
				UiSounds.Click();
			}
			return false;
		}
	}

	[HFSMState("Frontend.Paused")]
	public sealed class PausedState : State
	{
		public override void OnEnter(IStateContext ctx)
		{
			ctx.Get(FrontendKey).EnterPaused();
		}

		/// Back resumes (the chart's transition); this only plays the sound
		public override bool OnEvent(IStateContext ctx, HFSMEvent evt)
		{
			if (evt.Name == BackEvent.Name)
			{
				UiSounds.Back();
			}
			return false;
		}
	}

	[HFSMState("Frontend.Leaving")]
	public sealed class LeavingState : State
	{
		private bool _loading;

		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			_loading = false;
			frontend.EnterLoading("Returning home");
			frontend._pendingSave = null;
		}

		/// Once the curtain has closed: the menu scene (OnSceneLoaded raises MenuLoaded when it arrives)
		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			if (_loading || ctx.TimeInState < CurtainSeconds)
			{
				return;
			}
			_loading = true;
			Frontend frontend = ctx.Get(FrontendKey);
			frontend.LeaveWorld();
			if (LoadScene(MenuScene, MenuScenePath) == null)
			{
				Debug.LogError($"Frontend: the {MenuScene} scene is missing ({MenuScenePath}); staying in the game");
				ctx.DispatchEvent(LoadFailedEvent);
			}
		}
	}
}
