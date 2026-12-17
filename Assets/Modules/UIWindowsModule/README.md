# UI Windows Module

The base of the game's UI windows: `BaseUIWindow`. A window comes and goes through its **Content**, a `CanvasGroup`
that holds everything on screen.

| Method             | What it does                                              |
|--------------------|-----------------------------------------------------------|
| `Show()`           | Switches the content on and fades it in.                  |
| `Hide()`           | Fades the content out and switches it off.                |
| `ShowImmediately()`| Switches the content on at alpha 1.                       |
| `HideImmediately()`| Switches the content off at alpha 0.                      |

Every method starts by killing the fade under way, so the last call wins. They are `virtual`: an override calls the
base method first. The fades run on unscaled time, an ad holds `Time.timeScale` at zero.

## Making a window

1. Inherit from `BaseUIWindow` and put the script on an object that stays on, usually the canvas.
2. Give the object under it that holds everything a `CanvasGroup`, and drag that into **Content**.

The window's script keeps working while it is hidden: only the content is switched off. Don't switch the script's own
object off in the scene, nothing would switch it back on.

## Back overlay

Every window with a dimmed background uses the **BackOverlay** prefab (`Prefabs/BackOverlay.prefab`, script
`BackOverlay`): the same look and behaviour everywhere, a tap on it closes the window. The window looks like this:

```
XxxUI            Canvas, CanvasScaler, GraphicRaycaster, the window script (stays on)
  BackOverlay    stretched over the whole canvas, past the safe area; drag it into Back Overlay
  Content        CanvasGroup + SafeAreaFitter; drag it into Content
    Panel ...
```

`BaseUIWindow` shows, fades and hides the overlay together with the content. The tap calls the virtual
`OnBackOverlayClicked()`, which hides the window; a window that has to do more overrides it (`NewFeatureUnlockedUI`
treats it as its Continue button, so the feature is marked seen). Close buttons stay in the window's own Close Buttons.

## HUD

`HudUIController` and `HudButton` are here for a HUD of buttons that open windows: `HudUIController` registers every
`HudButton` under it when it wakes up (`Register(button)` for one made later), and a tap on a button shows its
**Window**. `SetButtonsShown(window, bool)` fades the buttons of one window out and back in. Not used in the template
itself: the settings open with their own button.

## In the template

`SettingsUI` and `AdminPanelUI` (`Assets/Template/Prefabs/UI`) are windows made this way. Both hide themselves in their
Awake (`HideImmediately()`), so a window may be left on in the scene while working on it.

* **Sorting order** of the canvases, so that an open window is above everything the player touches: the game's HUD and a
  joystick below 40, `ResourcesUI` 40, `SettingsUI` 50, `AdminPanelUI` 60. Two canvases on one order are drawn, and take
  the touches, in no certain order: give every canvas its own. A canvas inside another needs **Override Sorting** on.
* `SafeAreaFitter` on the content keeps it clear of the notch and the ad banner; the back overlay stays outside of it.
* `FitInParent` on the panel shrinks it on a low screen.
* `OrientationLayout` on the root gives the window its landscape and portrait layouts (OrientationModule).
* A game with a mouse look lets the cursor go while a window with `HasBackOverlay` is shown, or one that implements
  `INeedsPointer` and says so.
