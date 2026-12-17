# Orientation Module

One window, two layouts. The content of a window is made once; `OrientationLayout` keeps where its parts sit on a
landscape screen and where on a portrait one, and puts the right layout on when the window wakes up and whenever the
screen is turned. Scripts and their references see one window.

## Giving a window a second layout

1. Put `OrientationLayout` on the window's root (the canvas, next to the window script).
2. Game view in a landscape size, e.g. 1920×1080. Arrange the window, press **Save** next to *Landscape*.
3. Game view in a portrait size, e.g. 1080×1920. Arrange the window again, press **Save** next to *Portrait*.
4. **Show** puts either one back on to go on with it. Save again after every change: what is not saved is not kept.

Save the window in the layout most players see; the other is put on as the window wakes up.

A layout that was never saved is never put on, so a window without the second one stays as the prefab has it.

**Saved for every object under it:** the rect, `LayoutElement`, the layout group (padding, spacing, alignment, the grid's
cells and columns), `CanvasScaler`, the size and the alignment of a text. **Not saved:** whether an object is on (the
game's to decide), scale (`FitInParent` uses it), colours, sprites, the order of the children.

* A row that becomes a column: a `GridLayoutGroup` with a fixed column count, a different count in each layout.
* A part built differently, not only moved: two objects, one in **Landscape Only**, the other in **Portrait Only**.
* A part that places its own rect while the game runs (`SafeAreaFitter`) carries the marker `IOwnsRectLayout`, and its
  rect is left alone. What is under it is laid out as usual.
* A part with an `OrientationLayout` of its own is left to that one.

## The service

`IOrientationService` is in the project context (`OrientationInstaller.Install(Container)` in `BootInstaller`):

```csharp
[Inject] private IOrientationService _orientation;

_orientation.Current;                      // ScreenLayout.Landscape or Portrait
_orientation.Changed += layout => { ... };
```

It reads the size of the screen every frame, so it also works in a browser and a resized desktop window. A window
injected with nothing (a plain `Instantiate`) still gets the right layout as it is switched on, but does not follow a
turn after that: make it through the container.

## Turning the phone

Which ways the phone may be turned is in **Player Settings → Resolution and Presentation**. The template allows landscape
only: for a portrait game, or one that plays both ways, tick the portrait ones there.
