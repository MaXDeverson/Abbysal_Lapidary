# Screenshot Tool Module

**Store screenshots for every device in one press.** `Tools > ScreenshotTool` opens a window that shoots the Game view
at each saved resolution, or the Scene view, into a folder. The module is editor only: nothing of it ends up in a build.

## The window

| Section | What it does |
| --- | --- |
| **Shoot from** | *Game view* or *Scene view*. The choice is remembered. |
| **Folder** | Where the shots go. *Browse* picks it, *Open* shows it in the file manager (and creates it if it is missing). Until you pick one, it is `Pictures/<product name> Screenshots`, outside the repository. |
| **Hotkey** | Click the button, press a key (with Ctrl / Shift / Alt if you like). *Esc* cancels, *Clear* removes the binding. Unbound by default. It works in every editor window, also with the Screenshot Tool closed, but not while you type in a text field. |
| **Resolutions** (Game view only) | The list of device sizes. The tick turns a size off without deleting it. *Generate Resolution Folders* creates a subfolder for each size. |
| **Shoot** | Takes the shots. The result, or what went wrong, is shown above the button and in the Console. |

## What a shot does

**Game view.** For each ticked resolution the tool switches the Game view to that size, waits until the view has
re-rendered (in Play Mode the UI lays itself out again), saves the image, and goes to the next size. At the end the Game
view is back on the size it had. It works in Edit Mode and Play Mode. The Game view is brought to the front while shooting:
a hidden tab does not render. With no resolution in the list, the Game view is shot at its current size.

**Scene view.** The Scene view's camera is rendered without gizmos and the grid, at the pixel size of the Scene view panel,
so a small panel gives a small image. There is no multisampling (URP cannot resolve it for the Scene camera), so edges are not smoothed.

Files are named `Game_2026-11-09_10-29-58_1170x2532.png` / `Scene_..._1094x720.png` (PNG, no alpha). A name that is taken gets `_2`, `_3`...

## Folders per resolution

*Generate Resolution Folders* makes `1170x2532` or, for a named size, `iPhone 14 (1170x2532)`. A shot goes into the folder
of its resolution **when that folder exists**, otherwise into the main folder (the size is in the file name either way).
So: add the sizes, press *Generate Resolution Folders* once, and the shots sort themselves. A new size needs the button again.

## Where the settings live

`Assets/Settings/EditorSettings/ScreenshotToolSettings.asset`, created the first time the window opens: source, folder,
hotkey and the resolutions. A folder inside the project is stored relative to it, any other as an absolute path.
The asset is meant to be committed; the folder and the hotkey are per machine, so expect to touch them when you share it.

## Notes

- It reaches the Game view through reflection (Unity has no public API for its size or its image). If a Unity upgrade
  renames something, the tool says so instead of failing half way through a batch.
- While a batch runs, the Game view's size list holds one temporary entry named `ScreenshotTool_<size>`. It is removed at
  the end of the batch, before a script reload, and, for a crash, the next time the editor starts.
