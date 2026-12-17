# GameAnalytics implementation

The GameAnalytics backend of the [Analytics Module](../../../Modules/AnalyticsModule/README.md): one `IAnalyticsSink`
and its installer, in an assembly of their own (`Game.Analytics.GameAnalyticsImplementation`). It is the only code in
the game that calls the GameAnalytics SDK. Gameplay and the trackers report through `IAnalytics` as before and know
nothing of it, and the module itself stays free of the SDK.

```
trackers ─► IAnalytics ─► AnalyticsService ─┬─► ConsoleAnalyticsSink
                                            └─► GameAnalyticsSink ─► GameAnalytics SDK
```

---

## Setup

Done in the template: the `Analytics` child of `Assets/Resources/ProjectContext.prefab` carries `GameAnalyticsInstaller` next to the `AnalyticsInstaller`, and the installer is in the ProjectContext's **Mono
Installers** list. The same child holds the `GameAnalytics` object the SDK needs for error reporting, FPS and its
native callbacks.

Game keys and SDK options: `Window > GameAnalytics > Select Settings`
(`Assets/Resources/GameAnalytics/Settings.asset`). Empty in the template. Every platform the game ships on needs its keys there; a platform
without them initializes with a warning and sends nothing.

---

## Initialization

`GameAnalytics.Initialize()` runs in `GameAnalyticsSink.Initialize()`, which the analytics service calls when it
attaches the sink at the start of the ProjectContext — before any event is delivered, whatever scene the game started
from. It is not tied to `Game.Launched`: `game_launch` itself has to reach an SDK that is already up.

The player's consent (`IAnalyticsConsent`) goes to `SetEnabledEventSubmission` before `Initialize`, so a player who
refused has nothing sent, not even the session start. Every later change is forwarded the same way.

---

## Mapping

| Module event | GameAnalytics call |
| --- | --- |
| Progression: `game_launch_complete` | `NewProgressionEvent(status, Hierarchy[0..2], score = Value, fields)` |
| Design: `game_launch`, `ad_revenue` | `NewDesignEvent(HierarchyPath, value = Value, fields)` |
| Ad: `ad_show`, `ad_reward`, `ad_show_fail` | `NewAdEvent(Show / RewardReceived / FailedShow, type, network, placement[, NoFill / Unknown], fields)` |
| Parameters | Custom fields. Flags go as `1` / `0`: GameAnalytics takes text and numbers only. |

`game_launch` becomes `NewDesignEvent("Game:Launch", {launch, first_launch})` and, right after it, `game_launch_complete`
becomes `NewProgressionEvent(Complete, "Game_Launch", null, null, {launch, first_launch})`: the launch a progression funnel
can start from. List the game's own events here as they are added.

The ad SDK name is the ads provider's `Network`: `stub` while the ads come from `BaseAdsProvider`, so those impressions
are easy to filter out of the Ads dashboard once a real network reports under its own name. Ads are reported when they
close; `Clicked`, `Request` and `Loaded` are not sent — the ads module does not know them until a real network does.

GameAnalytics reports on the hierarchy and the value or score only; custom fields reach the raw export alone. That is
why the trackers put the level and the cause of a death in the hierarchy.

An event of a kind the sink has no mapping for (none today) throws: the service logs it and the Analytics Debugger shows
this sink failing on that event.

---

## In the editor

GameAnalytics sends nothing from the editor — it warns about an unsupported platform when it initializes — but it runs
every event through its own validator, and with `Info Log Editor` on it logs every call. Mapping mistakes therefore show
up in Play Mode; real delivery is checked on a device, in the GameAnalytics Realtime dashboard.

---

## Removing or switching

Removing `GameAnalyticsInstaller` from the ProjectContext stops everything going to GameAnalytics. Another backend is
another sink next to this one — see "Adding or switching a backend" in the module README.
