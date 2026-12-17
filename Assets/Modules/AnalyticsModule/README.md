# Analytics Module

A backend-agnostic analytics pipeline fed by the global event bus. Gameplay publishes its events on
`GlobalGameEvents` and knows nothing about analytics; small **trackers** turn the events worth reporting into
analytics events; the **service** stamps, validates and consent-gates them; **sinks** deliver them to backends. Today
the only sink writes to the console. A real backend is one more sink — no gameplay code, no tracker and nothing in the
service changes.

```
Gameplay ─Publish─► GlobalGameEvents ─Subscribe<T>─► Trackers (launch / level / death / tutorial / ads)
                                                          │ IAnalytics.Track(AnalyticsEvent)
                                                          ▼
               AnalyticsService: stamp → global parameters → validate → consent gate / queue
                                                          │ fan-out, every sink in its own try/catch
                              ┌───────────────────────────┼─────────────────────────┐
                    ConsoleAnalyticsSink          <your backend sink>        history → Analytics Debugger
```

---

## Contents

| Assembly | What it holds | References |
| --- | --- | --- |
| `Game.Analytics.Core` | The event model, `IAnalytics`, `IAnalyticsSink`, the service, consent, validator, formatter, history. Pure C#, `noEngineReferences`. | — |
| `Game.Analytics.Zenject` | `AnalyticsInstaller`, `AnalyticsConfig`, the console sink, PlayerPrefs storage, Unity clock and logger, pause/quit hooks. | Core, Zenject |
| `Game.Analytics.Gameplay` | This game's tracking plan: `TrackingPlan`, the trackers, `LevelAnalyticsCounters`, `GameplayAnalyticsInstaller`. The only assembly that knows gameplay events. | Core, GlobalGameEvents.Core, Game.Gameplay.Events, Zenject |
| `Game.Analytics.Editor` | `Window > Analytics Debugger`, the installer inspector. | Core, Zenject integration |
| `Game.Analytics.Tests` | EditMode suite: the pipeline on its own, the trackers on a real event bus, the installers in a real container. | all of the above |

Namespaces are `Game.Analytics` (core), `Game.Analytics.DI` (integration — not `.Zenject`, which would shadow the
`Zenject` namespace inside its own files), `Game.Analytics.Gameplay` and `Game.Analytics.EditorTools`.

Core, Zenject and Editor carry nothing specific to this game and can be copied to another project as they are.
`Gameplay/` is the part that is this game.

---

## Setup

Already done in this project: `Assets/Resources/ProjectContext.prefab` has an `Analytics` child with
`AnalyticsInstaller` (config: `Configs/AnalyticsConfig.asset`) and `GameplayAnalyticsInstaller`, both in the context's
**Mono Installers** list after the `GlobalGameEventsInstaller`.

It has to be the `ProjectContext`: every death reloads the gameplay scene, and the counters, the consent queue and the
tutorial timings must survive that. A second `AnalyticsInstaller` or `GameplayAnalyticsInstaller` in a child context is
skipped with a warning — two copies would report every event twice.

`Create > Game > Analytics > Analytics Config`:

| Setting | Meaning |
| --- | --- |
| `Enabled` | Master switch. Off, every event is dropped before any sink. |
| `Require Consent` | Hold events until the player grants consent. Off (default), events flow until the player opts out. |
| `Consent Queue Capacity` | How many events may wait for consent before the oldest are discarded. |
| `Console Output` | `Off`, `EditorAndDevelopmentBuilds` (default) or `Always`. |
| `Record History` | Keep the last events for the debugger. Never recorded outside the editor and development builds. |
| `History Capacity` | How many events the debugger can show. |

---

## What is tracked

| Gameplay event | Analytics event | Kind · hierarchy · value | Parameters |
| --- | --- | --- | --- |
| `Game.Launched` | `game_launch` | Design · `Game:Launch` | `launch`, `first_launch`, `reached_level` |
| `Game.Launched` | `game_launch_complete` | Progression Complete · `Game_Launch` | `launch`, `first_launch`, `reached_level` |
| `Level.Start` | `level_start` | Progression Start · `Level_003` | `attempt` |
| `Level.Completed` | `level_complete` | Progression Complete · `Level_003` · score = stars | `duration`, `stars`, `coins`, `level_deaths`, `attempt`, `first_completion`, `new_best_time` |
| `Level.Failed` | `level_fail` | Progression Fail · `Level_003` | `duration`, `attempt` |
| `Player.Died` | `player_death` | Design · `Death:Level_003:Acid` · value = seconds survived | `cause`, `level_deaths`, `total_deaths`, `pos_x`, `pos_y` |
| `Tutorial.Started` | `tutorial_start` | Progression Start · `Tutorial:move` | `tutorial_id`, `step_count`, `resume_step`, `run`, `replay` |
| `Tutorial.StepStarted` | `tutorial_step_start` | Progression Start · `Tutorial:move:03_jump_tutorial` | `tutorial_id`, `step_id`, `step_index`, `step_count`, `returned`, `replay` |
| `Tutorial.StepCompleted` | `tutorial_step_complete` | Progression Complete · `Tutorial:move:03_jump_tutorial` | `tutorial_id`, `step_id`, `step_index`, `step_count`, `replay`, `duration` |
| `Tutorial.StepSkipped` | `tutorial_step_skip` | Design · `Tutorial:move:03_jump_tutorial:Skip` | `tutorial_id`, `step_id`, `step_index`, `step_count`, `replay` |
| `Tutorial.Completed` | `tutorial_complete` | Progression Complete · `Tutorial:move` | `tutorial_id`, `step_count`, `run`, `replay`, `first_completion`, `duration` |
| `Ads.Shown` | `ad_show` | Ad Show · `Interstitial:level_fail` · network | — |
| `Ads.RewardEarned` | `ad_reward` | Ad RewardReceived · `Rewarded:double_coins` · network | — |
| `Ads.ShowFailed` | `ad_show_fail` | Ad FailedShow · `Rewarded:double_coins` · network, reason `NoFill` / `Unknown` | — |

While a level is being played, **every** event also carries the global parameters `level` (number shown to the
player) and `level_id` (prefab name). They are removed when the level's scene unloads, so a menu event never claims a
level.

* `launch` — launches of the game over its whole life, this one included; `first_launch` — it is the first one;
  `reached_level` — number of the furthest level reached (the one after the highest completed). The count survives
  restarts of the app (`IAnalyticsStorage`). `Game.Launched` comes from the Boot scene, so Play Mode entered from
  another scene reports no launch.
* A launch is reported twice, with the same count: the design event, and a progression complete on `Game_Launch` —
  GameAnalytics takes only progressions into a progression funnel, and a funnel starts with the launch. Complete, not
  start: the launch is over when it is reported, and a start nothing completes reads as an abandoned progression.
* `attempt` — starts of the level since it was last completed; `level_deaths` — deaths on it since then;
  `total_deaths` — over the whole game. All three survive restarts of the app (`LevelAnalyticsCounters` over
  `IAnalyticsStorage`), because players quit in the middle of the hard levels. A completion resets the level's two.
* The level and the cause of a death are in its hierarchy, not only in parameters, so deaths per level and per cause
  read straight off any backend's standard reports.
* Tutorial steps are progressions because a step can start more than once — a death reloads the level mid-tutorial, an
  undone revertible task sends the player back (`returned=true`) — and progression backends count attempts per step.
  Step segments carry the zero based index the tutorial config shows, so a funnel sorts in play order.
* Most tutorial steps replay every time their level is played (`Skip If Already Completed` is off on them). Every
  tutorial event therefore carries `replay`: whether that tutorial had been completed before the run started. The
  first-time funnel is `replay=false`; `run` counts the starts of the tutorial over the whole game. Both survive
  restarts of the app.
* Tutorial ids come from `TutorialConfig.Id` (`move`, `cube`, `gun`, `orange_gun`); an empty id falls back to the
  asset name. Change them before data collection starts, not after.
* Ads: full screen ads only, reported when they close. An ad event's hierarchy is its type and its **placement** — the
  name the call site gave `ShowInterstitial` / `ShowRewarded` (`level_fail` for the interstitial after a loss), or
  `interstitial` / `rewarded` when it gave none. The **network** is the ads provider's name: `stub` while the ads come
  from `BaseAdsProvider`, so those can be told from real impressions. `ad_show` is sent for a rewarded ad closed early
  too; `ad_reward` follows only one watched to the end. `ad_show_fail` is the network's failure — `NoFill` when it had
  nothing to show, `Unknown` when it failed to show it. An ad the ads manager's rules held back (the ad block, the level,
  the cooldown, another ad up) never reached a network and is not reported.

The console line of an event:

```
[Analytics] #12 level_complete  Progression:Complete  Level_003  score=3  {duration=42.5 stars=3 coins=30 level_deaths=2 attempt=3 first_completion=true new_best_time=false level=3 level_id="Level_3"}
[Analytics] #15 ad_show  Ad:Show  Interstitial:level_fail  network=stub  {level=9 level_id="Level_9"}
```

In the editor the line has a stack trace: the frames under it lead to the tracker's `Track` call and, for an event
that was published rather than queued (`Level.Start` and `Game.Launched` are queued), on to the gameplay code that
raised it. Device logs get the line alone.

Every name and key is spelled once, in `TrackingPlan`. Dashboards are built on those strings; renaming one renames it
in the data.

---

## Adding an event

A new area is a new tracker:

```csharp
public sealed class PortalAnalyticsTracker : AnalyticsTracker
{
    public PortalAnalyticsTracker(IEventSubscriber events, IAnalytics analytics) : base(events, analytics) { }

    protected override void Subscribe()
    {
        Listen<PortalPairLinked>(OnPairLinked);
    }

    private void OnPairLinked(PortalPairLinked gameEvent)
    {
        Track(AnalyticsEvent.Design("portal_pair_linked", "Portal", "PairLinked"));
    }
}
```

and one line in `GameplayAnalyticsInstaller`: `Container.BindInterfacesTo<PortalAnalyticsTracker>().AsSingle();`.
`Listen` subscribes typed (no boxing on the bus) and ties the subscription to the tracker's lifetime; `Track` stamps
the event with the gameplay event it came from, which the debugger shows as its source. Put the new names in
`TrackingPlan`.

Anything outside a tracker can report directly — inject `IAnalytics` and call `Track`; a builder converts to an event
implicitly, so `Build()` can be left off.

Forward only what a report needs. Subscribing a tracker to `"*"` and sending everything would couple the dashboards to
every field rename in the gameplay events and burn the backend's limits on `Portal.Fired`.

---

## Adding or switching a backend

A backend is an `IAnalyticsSink`:

| Method | When |
| --- | --- |
| `Initialize()` | Once, when the sink is attached. Bring the SDK up. |
| `Send(AnalyticsEvent)` | Every event that passed validation and consent. |
| `SetCollectionEnabled(bool)` | Right after `Initialize` and on every consent change. Forward it to the SDK's own switch. |
| `Flush()` | On application pause and quit. |
| `Shutdown()` | Once, when the sink is removed or the service is disposed. |

Put the sink and a small installer in an assembly of their own — next to the SDK, in the branch that brings the SDK in —
and add that installer to the `ProjectContext`:

```csharp
Container.Bind<IAnalyticsSink>().To<MyBackendSink>().AsSingle();
```

The `AnalyticsSinkBinder` attaches every bound sink; several run side by side, and one that throws is logged and
counted without the others missing the event. Removing a backend is removing its installer. Switch `Console Output` to
`Off` or leave it on next to the real backend as you like.

How the event maps onto the usual backends:

* **Structured (GameAnalytics style).** `Category` picks the call. Progression → status from `ProgressionStatus`,
  progression levels from `Hierarchy[0..2]`, score from `Value`. Design → the id is `HierarchyPath`
  (`Death:Level_003:Acid`), the value is `Value`. Ad → the backend's ad call, from `AdDetails`: action, type,
  placement, network and, for a failed show, the reason. Parameters → custom fields, `AnalyticsValue.ToObject()` gives
  string / long / double / bool.
* **Flat (Firebase style).** `Name` is the event name, the parameters are its parameters; add `HierarchyPath` as a
  parameter if the backend should see it. An ad event can go out as the backend's own ad event instead — Firebase's
  `ad_impression` from `AdDetails`.

Every event that reaches a sink already fits both: see `AnalyticsEventValidator` below. An SDK that comes up
asynchronously queues inside its sink until it is ready; the service never waits.

---

## Consent

`IAnalyticsConsent` holds the player's answer and remembers it across launches. The game's consent dialog calls
`Grant()`, `Deny()` or `Reset()`; nothing here shows UI.

* `Require Consent` off (default): events flow; `Deny()` is an opt-out.
* `Require Consent` on: events wait in a bounded queue and go out in order on `Grant()`; `Deny()` discards them.

Sinks hear every change through `SetCollectionEnabled`.

In this game `Configs/AnalyticsConfig.asset` has `Require Consent` on, and the answer comes from the privacy module:
`Assets/_Scripts/Privacy/PrivacyAnalyticsConsent.cs` (bound in `BootInstaller`) grants, resets or denies as the
player's privacy choices change — nothing goes out before the consent platform has answered, and nothing at all
where the player refused. On the SDK branch `GameAnalyticsSink` also starts the SDK only on the first
`SetCollectionEnabled(true)`.

---

## Storage, clock, logger

Bound with `IfNotBound`: an `IAnalyticsStorage`, `IAnalyticsClock`, `IAnalyticsLogger` or `IAnalyticsConsent` bound
**before** the `AnalyticsInstaller` (earlier in the Mono Installers list) replaces the default — for example to keep the
counters in the game's own save system instead of PlayerPrefs (keys are prefixed `Analytics.`).

---

## Debugging

**`Window > Analytics Debugger`** (Play Mode), also on the `AnalyticsInstaller` inspector. Like the Game Events
Debugger it finds the running `ProjectContext` and every `SceneContext` and resolves the service from each container. It
shows:

* counters: tracked, sent, queued, dropped, rejected;
* the consent state, with Grant / Deny / Reset buttons (saved like a real answer);
* the current global parameters;
* the last events, newest first: time, sequence, status, name, kind, hierarchy, value, parameters, source, and a note
  saying why an event was rejected or dropped or which sink failed on it;
* a name / hierarchy / source filter, a kind filter and a **Problems** toggle that hides everything sent cleanly;
* every sink with what it sent, how often it failed and its last error.

---

## The validation contract

`AnalyticsEventValidator` runs on every event before any sink and rejects — with an error in the console and a note in
the debugger — what some backend would refuse:

* names and parameter keys: 1-40 characters, lower case letters, digits and `_`, starting with a letter;
* at most 25 parameters, global ones included; text values at most 100 characters; numbers finite;
* hierarchy segments: 1-64 characters of letters, digits, space and `_-.()!?`; 1-3 for a progression, 1-5 for a
  design event; progression scores are whole numbers;
* ad events: an action and a type; the placement a valid segment; the network 1-32 lower case letters, digits and `_`
  (GameAnalytics' limit for an ad SDK name); a reason only on a failed show; no value.

Ids typed by designers go through `AnalyticsEventValidator.SanitizeSegment`, so a stray character cannot get a whole
event rejected. Numbers are formatted invariantly: a device set to a comma locale still logs `42.5`.

---

## Threading and errors

The service is a main thread component; in the editor and in development builds a call from another thread throws.
A sink that throws is logged and counted, and the other sinks still get the event. A sink that fails to initialize is
skipped from then on and shown as such in the debugger. An event tracked after the service was disposed — during a quit
— is discarded with a warning rather than an exception.

---

## Tests

`Window > General > Test Runner > EditMode`, assembly `Game.Analytics.Tests`. The pipeline tests build the service with
its constructor; the tracker tests publish real gameplay events on a real `GlobalGameEvents`; the installer tests go
through the real installers and a `DiContainer`, with a memory storage bound first so PlayerPrefs is never touched.

---

## Outside the module

* `Game.Launched` (`GameLaunched`, namespace `Game.Meta.Events`) is declared in
  `Assets/_Scripts/Events/Meta/GameSessionEvents.cs` and queued by `GameBoot` once the saved progress is loaded.
* The tutorial events moved from `TutorialSystem` (Assembly-CSharp, which no module can reference) to
  `Assets/_Scripts/Events/Gameplay/TutorialEvents.cs` (`Game.Gameplay.Events`), and gained the tutorial id, the step
  index and count, `IsReturn`, and three new events: `Tutorial.Started`, `Tutorial.StepSkipped`, `Tutorial.Completed`.
  `TutorialManager` raises them; a tutorial finished in an earlier session raises neither `Started` nor `Completed`.
* `TutorialConfig` has an `Id` field.
* `Ads.Shown`, `Ads.RewardEarned` and `Ads.ShowFailed` (namespace `Game.Meta.Events`) are declared in
  `Assets/_Scripts/Events/Meta/AdEvents.cs` and raised by `AdsEventsPublisher` (`Assets/_Scripts/Ads/`, bound in
  `BootInstaller`) off `IAdsManagerService.FullscreenAdFinished`. The ads module itself knows nothing of the event bus.
