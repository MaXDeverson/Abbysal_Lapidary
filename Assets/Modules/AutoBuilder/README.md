# AutoBuilder Module

**One button for the store builds.** `Tools > AutoBuilder` (or the AutoBuilder button on the main toolbar) checks
the project, builds the Android App Bundle (or an APK) or the iOS Xcode project (on macOS also the IPA) into its own
named file or folder, and — only when the build succeeded — raises the game version and that platform's version code /
build number for the next upload. See [iOS](#ios) for what to do with the Xcode project. A failed or cancelled build leaves the project as it was.
The module is editor only: nothing of it ends up in a build.

```
 checks ──ok──> BuildPipeline (AAB, signed, symbols inside) ──succeeded──> 0.0.1 (1) → 0.0.2 (2) ──> history
   │                                                │
   └─ an error: nothing is built                    └─ failed / cancelled: version untouched, failure in history
```

---

## The window

| Section | What it does |
| --- | --- |
| Header | **Android / iOS** — the platform everything below is for. Product, the platform's bundle identifier, git branch @ commit and how many files are uncommitted. ↻ re-reads git. |
| **Version** | The version and the platform's counter (Android version code or iOS build number), editable in place (Enter applies). The other platform's counter is shown below; a build raises only its own. *Raise now* bumps by hand: + Patch / + Minor / + Major also raise the code, + Code raises only the code. *After a build* shows what the project will become. |
| **Build** | Android: AAB or APK. iOS: the Xcode project, plus *Archive and export the IPA* on macOS. *Release* (for the store) or *Development* (Development Build + script debugging, for our phones only). Which part of the version is raised after a build (Patch by default) or not raising at all. *Build & Run* installs and starts the build on the USB phone (on iOS through Xcode, macOS only). *Native symbols in the bundle* lets Play Console show native crash stacks. Output folder per kind of output (`build/aab`, `build/apk`, `build/ios`, all in .gitignore). |
| **Signing** | Android: the keystore and alias from Player Settings, and both passwords. iOS: automatic signing with the team ID, or the manual provisioning profile (read only, set in Player Settings). |
| **Release notes** | "What's new" text for Play Console / App Store Connect. *Copy* puts it on the clipboard; it is saved with the build. |
| **Checks** | Everything that is wrong, with a button to fix it where one exists (switch to Android, open Player Settings, open the scene list). Red stops the build, yellow does not. |
| **Build AAB** | Asks to save modified scenes, builds, beeps when done. |
| **Last build / History** | The last 30 builds on this machine: version, code, size, time, branch @ commit (`*` = built with uncommitted changes), the notes (*Notes* copies them) and the file (📁 shows it in Explorer). |

Files are named `MyGame_v0.0.1_c1_2026-10-03_1530.aab` (`_dev` after the code for development builds), so builds
never overwrite each other and the name says which upload it is.

### What is checked

Errors (no build): Play Mode or compiling; the active platform is not Android; the version is not `major.minor.patch`;
no scene enabled; the keystore file, the alias or a password is missing. For **Release** also: the backend is not
IL2CPP, ARM64 is off, or the bundle would be signed with Unity's debug key — Google Play takes none of those.
For Development these three are only warnings.

Warnings: unsaved scenes, uncommitted git changes, a version code not higher than the last successful build's (Google
Play rejects such an upload), a development build.

For **iOS** instead of the Android ones: iOS Build Support is not installed; the active platform is not iOS; the bundle
identifier is Unity's default; the build number is not a whole number; for Release, no app icon. With the IPA (macOS):
no team ID with automatic signing or no profile with manual signing (without the IPA these are warnings — Xcode asks).
Warnings: a release build number not higher than the last one built for the same version; built on Windows.

**Checks of other modules.** A module adds its own by implementing `IAutoBuilderCheck` (public, in this assembly) in an
editor assembly that references `Game.AutoBuilder.Editor`; the AutoBuilder finds it by type, so it never references the
module. Its errors stop the build like the ones above. The window reruns them every 2 s at most; a build always runs
them fresh. In this project: the ObfuscationModule's preflight (keys, rule files, every assembly of ours obfuscated) —
see its README; obfuscation turned off is an error for a release AAB.

---

## Versions

- The version is read as major.minor.patch; `1.4` is read as 1.4.0, so after a bump it is written as `1.4.1`.
- Patch → 0.0.**2**, Minor → 0.**1**.0, Major → **1**.0.0. The build's counter always goes +1.
- **One version, two counters.** `bundleVersion` is shared by Android and iOS; the Android version code and the iOS
  build number are each raised only by their own platform's builds. To ship the same version on both, build the
  first platform with *Raise version* off (or raise only after the second one).
- The new values are written both to Player Settings in memory and as exactly two lines of
  `ProjectSettings/ProjectSettings.asset` (`bundleVersion` plus `AndroidBundleVersionCode` or the `iPhone:` entry of
  `buildNumber:`). Unity has no call that saves
  only the player settings, and `AssetDatabase.SaveAssets` would also save every other unsaved asset in the editor.
- **Commit the bump yourself.** The module never runs git commands that change anything.
- *Build & Run*: if the install on the phone fails, Unity reports the whole build as failed, so the version is not
  raised even though the .aab is on disk. Install it again or build once more.

---

## iOS

Unity writes the Xcode project into `build/ios/<Product>_v<version>_b<build>[_dev]_<date>/` — on Windows too, with iOS
Build Support installed. What happens next depends on the machine:

- **Windows**: the folder is the result. Copy it to a Mac, run `pod install` in it (the ads and analytics SDKs come
  through CocoaPods, which the External Dependency Manager cannot run on Windows), open `Unity-iPhone.xcworkspace`,
  then Product > Archive and upload from the Organizer.
- **macOS** with *Archive and export the IPA*: after Unity's build `xcodebuild archive` and `xcodebuild -exportArchive`
  run (the `.xcworkspace` when CocoaPods made one), signed by the team ID or the manual profile from Player Settings,
  exported as `app-store-connect` (Release) or `debugging` (Development), method names of Xcode 15.3+. The IPA lands
  in `<project folder>/ipa/` and becomes the build's output; both steps log to `<project folder>/xcodebuild.log`.
  Upload it with Transporter or `xcrun altool`. If xcodebuild fails, the Xcode project stays and the version is not
  raised.

The obfuscation's symbol mapping lands next to the folder (`<folder name>.symbol-mapping.xml`).

---

## Settings and passwords

Everything the window remembers lives in `UserSettings/` — Unity's folder for per-user state, kept out of git by the
project's .gitignore:

- `UserSettings/AutoBuilderUserSettings.asset` — the window's choices, the release notes draft and both keystore
  passwords **in plain text** (Unity itself forgets them on every restart). Whoever can read this file and the keystore
  can sign as the game.
- `UserSettings/AutoBuilderHistory.asset` — the build history.

The build sets `buildAppBundle` and, with symbols on, the debug symbol level/format only for its own duration and puts
the previous values back afterwards, so plain `File > Build` keeps behaving as before.

---

## Code stripping

Managed code stripping cannot see that Zenject constructs the bound classes through reflection, so it strips their
constructors: the build succeeds and the game fails on the device at boot with
`MissingMethodException: Constructor on type '...' not found`. `GameAssembliesLinkXml` (an `IUnityLinkerProcessor`)
keeps the game's assemblies whole on **every** player build — this window, the command line and Unity's own
Build / Build And Run. It takes `Assembly-CSharp` and every player assembly whose .asmdef lies under
`Assets/Modules/` or `Assets/Gameplay/Scripts/`, so a new module needs no link.xml entry. The list of the last build
is in the Console and in `Library/AutoBuilder/GameAssemblies.link.xml`. Third-party code (Zenject included) stays
in `Assets/link.xml`.

---

## Command line

The same build without the window, e.g. for CI:

```
Unity.exe -batchmode -projectPath <project> -buildTarget Android -logFile -
  -executeMethod Game.AutoBuilder.AutoBuilderCommandLine.Build
  [-abKind Release|Development] [-abBump Patch|Minor|Major|None] [-abOutput <folder>]
```

The platform is `-abPlatform`, else the active one (`-buildTarget`), else the window's. Anything else not given comes
from this machine's window settings; the IPA is made only on macOS. Passwords come from `AUTOBUILDER_KEYSTORE_PASS` and
`AUTOBUILDER_KEYALIAS_PASS` when those environment variables are set. The editor exits with 0 when the bundle is
built, 1 otherwise. Build & Run is always off here.

---

## Contents

| File | What it is |
| --- | --- |
| `Editor/Window/AutoBuilderWindow.cs` | The window, its menu item and the main toolbar button. |
| `Editor/Build/AabBuilder.cs` | The build (Android and iOS): checks, BuildPipeline, the version raise, the history record. |
| `Editor/Build/BuildPreflight.cs` | The checks. |
| `Editor/Build/IAutoBuilderCheck.cs` | The door for other modules' checks. |
| `Editor/Build/AabBuildRequest.cs` | What to build (`AabBuildRequest`) and what came out (`AabBuildResult`). |
| `Editor/Build/AutoBuilderCommandLine.cs` | `-executeMethod` entry point. |
| `Editor/Build/GameAssembliesLinkXml.cs` | Keeps the game's assemblies out of code stripping on every player build. |
| `Editor/Versioning/AppVersion.cs` | major.minor.patch: parse and bump. |
| `Editor/Versioning/ProjectSettingsVersionFile.cs` | Reads and writes the version and each platform's counter in Player Settings and the settings file. |
| `Editor/Settings/*` | The window's settings and the history in `UserSettings/`. |
| `Editor/Git/GitInfo.cs` | Branch, commit and uncommitted files — read only. |
| `Editor/AutoBuilderPaths.cs` | Project root, output folder, the .aab / .apk / Xcode folder name. |

Assembly `Game.AutoBuilder.Editor` (namespace `Game.AutoBuilder`), editor only, auto-referenced, no dependencies.

The build itself is obfuscated by Obfuz on every player build, this window's included (ObfuscationModule): a release
build puts `<file name>.symbol-mapping.xml` next to the `.aab`/`.apk` (or the Xcode project folder) — keep it with the file to read its stack traces.
