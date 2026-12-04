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
			if (ctx.TimeInState > SplashSeconds || ctx.TimeInState > 0.3f && GameInput.AnyKeyDown)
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

	/// The world runs for a while behind the loading screen (seconds of game time), and the shaders are prepared. Then, before
	/// the game is shown, the land round the player is built (Majeric, 2026-11-03: hold the loading screen until the cells
	/// round the player are built): the streamers on the body they start on all settle, given far more of each frame than in
	/// play, but the screen waits SettleLimit at most. A save's place is reached after its own warm-up (Restoring), so the
	/// warm-up before it doesn't wait
	[HFSMState("Frontend.WarmUp")]
	public sealed class WarmUpState : State
	{
		/// The builders' share of a frame while the loading screen is up (ms), and the most it waits for the land (real seconds)
		private const double SettleBudget = 30;
		private const float SettleLimit = 45;

		/// Frames everything must stay settled, so that one streamer handing cells to the next isn't missed between frames
		private const int SettledFrames = 10;

		/// How much of the bar the warm-up fills before the land, when it waits for the land
		private const float WarmUpShare = 0.6f;

		[HFSMParam("seconds")] private float _seconds = 1;
		private float _from, _until, _settleFrom;
		private bool _settle, _settling;
		private int _settledFor;
		private double _budget;

		public override void OnEnter(IStateContext ctx)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			Time.timeScale = 1;
			frontend._status = "Letting the world run";
			_from = frontend._loadProgress;
			_until = Time.time + _seconds;
			_settle = !ctx.Get(PendingSaveKey);
			_settling = false;
			_settledFor = 0;
		}

		public override void OnUpdate(IStateContext ctx, UpdateTick tick)
		{
			Frontend frontend = ctx.Get(FrontendKey);
			float middle = _settle ? Mathf.Lerp(_from, 1, WarmUpShare) : 1;
			if (_settling)
			{
				Settle(ctx, frontend, middle);
				return;
			}
			bool prepared = ShaderWarmUp.Step();
			float ran = 1 - Mathf.Clamp01((_until - Time.time) / Mathf.Max(_seconds, 0.01f));
			frontend._loadProgress = Mathf.Lerp(_from, middle, Mathf.Min(ran, ShaderWarmUp.Progress));
			if (!prepared)
			{
				frontend._status = "Preparing the shaders";
			}
			else if (Time.time >= _until)
			{
				if (!_settle)
				{
					ctx.DispatchEvent(new HFSMEvent("WarmedUp"));
					return;
				}
				_settling = true;
				_settleFrom = Time.realtimeSinceStartup;
				_budget = Layout.FrameBudget.Milliseconds;
				Layout.FrameBudget.Milliseconds = System.Math.Max(_budget, SettleBudget);
			}
		}

		private void Settle(IStateContext ctx, Frontend frontend, float middle)
		{
			int settled = LandSettled(out int of, out string building);
			_settledFor = settled == of ? _settledFor + 1 : 0;
			float waited = Time.realtimeSinceStartup - _settleFrom;
			frontend._loadProgress = Mathf.Lerp(middle, 1, Mathf.Max(of == 0 ? 1 : (float)settled / of, waited / SettleLimit));
			frontend._status = building ?? "Laying out the land";
			if (_settledFor >= SettledFrames)
			{
				Debug.Log($"Loading: the land round the player was built in {waited:F1} s");
				ctx.DispatchEvent(new HFSMEvent("WarmedUp"));
			}
			else if (waited >= SettleLimit)
			{
				Debug.LogWarning($"Loading: gave up waiting for the land after {waited:F0} s, {settled} of {of} settled; still: {building}");
				ctx.DispatchEvent(new HFSMEvent("WarmedUp"));
			}
		}

		public override void OnExit(IStateContext ctx)
		{
			if (_settling)
			{
				_settling = false;
				Layout.FrameBudget.Milliseconds = _budget;
			}
			base.OnExit(ctx);
		}
	}

	/// How near the camera the woods must be planted before the game is shown (m): beyond, trees appear later as in play
	private const float WoodsSettleReach = 300;

	/// How much of the land round the camera stands, of how many things asked, and what the first still building is doing,
	/// for the loading screen. Settled is: the cells' loader has made a round since the last jump or change of ground, each
	/// builder has answered that round, nothing due is left of the ground, the lanes, walls and buildings, the rivers or the
	/// railway (due: the camera's own cell, its neighbours, and whatever is in view by the rule), and the woods within
	/// WoodsSettleReach are planted. The stand-ins and the far woods are not waited for (docs/cell-loading-plan.md)
	private static int LandSettled(out int of, out string building)
	{
		of = 0;
		building = null;
		Camera cam = Camera.main;
		CelestialBody body = cam ? NearestSurface(cam.transform.position) : null;
		if (!body)
		{
			return 0;
		}
		int settled = 0;
		// The loader holds what is due; each builder's own Settled adds only what the loader cannot know: that the builder
		// has answered the loader's latest round (the ground: that no batch of its round is left for the next)
		Layout.CellLoader loader = Layout.CellLoader.For(body);
		bool current = !loader || loader.Current;
		if (loader)
		{
			Tally(current, "Looking over the land", ref of, ref settled, ref building);
		}
		Layout.LayoutCellGround ground = Layout.LayoutCellGround.For(body);
		if (ground)
		{
			Tally(current && ground.Settled && Due(loader, Layout.FrameBudget.Builder.Ground) == 0, "Shaping the ground", ref of, ref settled, ref building);
		}
		foreach (Layout.LayoutEdges edges in Object.FindObjectsByType<Layout.LayoutEdges>(FindObjectsSortMode.None))
		{
			if (edges.GetComponentInParent<CelestialBody>() == body)
			{
				// (the edges' Settled counts their lane and the railway's)
				Tally(current && edges.Settled, "Laying the lanes, walls and buildings", ref of, ref settled, ref building);
			}
		}
		if (loader)
		{
			Tally(current && Due(loader, Layout.FrameBudget.Builder.Rivers) == 0, "Filling the rivers", ref of, ref settled, ref building);
		}
		Layout.LayoutWoods woods = Layout.LayoutWoods.For(body);
		if (woods)
		{
			Tally(woods.SettledWithin(WoodsSettleReach), "Planting the woods", ref of, ref settled, ref building);
		}
		// The dual contouring world's ground and what stands on it, where the scene is one of its own (Majeric, 2026-11-29:
		// "The Solar system level would pre-warm by loading the closest space before coming out of the loading screen. Can
		// we do that for the Dual Contouring version?")
		DualContour.DualContourWorld contoured = DualContour.DualContourWorld.Instance;
		if (contoured && contoured.IsOn(body))
		{
			Tally(contoured.GroundSettled, "Shaping the ground", ref of, ref settled, ref building);
			Tally(contoured.Settled, "Raising the buildings and the railway", ref of, ref settled, ref building);
		}
		return settled;
	}

	private static int Due(Layout.CellLoader loader, Layout.FrameBudget.Builder lane) => loader ? loader.DueIn(lane) : 0;

	private static void Tally(bool done, string doing, ref int of, ref int settled, ref string building)
	{
		of++;
		if (done)
		{
			settled++;
		}
		else
		{
			building ??= doing;
		}
	}

	/// The body whose surface (or ring's floor) is nearest a point
	private static CelestialBody NearestSurface(Vector3 point)
	{
		CelestialBody nearest = null;
		float best = float.MaxValue;
		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			if (!body)
			{
				continue;
			}
			float surface = body.TryGetComponent(out SpinHabitat ring) ? ring.floorRadius : body.radius;
			float off = Mathf.Abs(Vector3.Distance(body.transform.position, point) - surface);
			if (off < best)
			{
				best = off;
				nearest = body;
			}
		}
		return nearest;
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
