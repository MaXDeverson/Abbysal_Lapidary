# AudioSystem

Plays the game's sound. Gameplay code names a `SoundId` and nothing else — no `AudioClip`, no `AudioSource`, no
mixer reference — so what a sound *is* can be re-authored without touching a script.

```csharp
public class PortalGun : MonoBehaviour
{
    private IAudioService _audio;

    [Inject]
    private void Construct(IAudioService audio) => _audio = audio;

    private void Fire(Vector3 muzzle)
    {
        _audio.Play(SoundId.PortalFired, muzzle);
    }
}
```

## Setup

1. Put an **AudioSystemInstaller** on a child of the `ProjectContext` prefab and add it to that context's
   **Mono Installers** list. Project scope is what lets music survive a level load and keeps one pool for the whole
   session — on a `SceneContext` everything still works, but the pool is rebuilt and every sound is cut on each load.
2. Drop `Assets/Audio/Config/AudioSystemConfig.asset` into the installer's **Config** field.
3. Make sure the scene has an `AudioListener` (normally on the camera). Nothing is audible without one.

The config asset ships wired to `Assets/Audio/Settings/MainAudioMixer.mixer`, whose groups are `Master`, `Music`,
`SFX`, `UI` and `Voice`, with `MasterVolume`, `MusicVolume`, `SFXVolume`, `UIVolume` and `VoiceVolume` exposed for
`SetChannelVolume`.

## Adding a sound

1. Add an entry to the `SoundId` enum, in its block, with an explicit value. **Never renumber an existing entry** —
   the enum is serialised as a number, so moving one silently re-points every asset already holding it.
2. Open the matching `SoundsGroup` in `Assets/Audio/Sounds/` and press **Create Sound**. That makes a
   `SoundDefinition` as a child asset of the group and adds it to the list.
3. Assign the clip, pick the channel, and set the rules below. **Validate Library** on the config reports every
   duplicate id, empty slot, clipless definition and uncredited copyrighted sound at once.
4. If the sound is built from someone else's work, turn on **Contains copyrighted material** and fill in who to
   credit — see [Credits](#credits).

A definition's knobs:

| | |
|---|---|
| **Multiple clips** | Turn it on and a clip is drawn at random per play — never the one played last, which is what stops a bank sounding canned. |
| **Loops start at a random point** | `PlayLoop` opens somewhere inside the clip instead of at its first sample. |
| **Volume / Pitch** | A fixed value, or a range drawn from per play. |
| **3D** | Off for UI and anything non-diegetic. On gives spatial blend, min/max distance, rolloff and doppler. |
| **Cooldown** | Requests arriving sooner are dropped — the fix for a sound triggered every frame. |
| **Max Instances** | How many copies may overlap. On hitting the limit, either the new request is skipped or the oldest instance is replaced. `1` + *Skip New* is how you make "play the music, unless it is already playing". |
| **Fade In / Out** | Mostly for music and ambience. The fade-out is what a plain `Stop(handle)` uses. |
| **Ignore Listener Pause** | Leave on for UI clicks and menu music so they still answer while the game is paused. |
| **Contains copyrighted material** | On for a freesound download, a bought pack, a track. Shows the **Credits** list; off, the credits are neither drawn nor shown in the game. |

## Sounds that follow motion

A sound that has to track something live — a blade's speed, an engine's load — is started once and then steered
through its handle, still without ever touching an `AudioSource`:

```csharp
_scrape = _audio.PlayLoop(SoundId.PeelLoop);   // keep the handle
_audio.SetVolume(_scrape, intensity);          // 0..1, a scale of the definition's own volume
_audio.SetPitch(_scrape, 0.9f + speed * 0.3f); // a scale of the definition's own pitch
_audio.SetPan(_scrape, screenX);               // -1 left .. 1 right
```

`SetVolume` takes over from a fade-in still under way and leaves a sound that is already fading out to a stop
alone. Turn on **Loops start at a random point** on such a definition, so a loop restarted many times does not
always open on the same half second.

## Previewing

**Preview** on a definition plays it outside play mode the way the game would: the clip is drawn by the bank's own
rules, and the volume, pitch, spatial blend, distances, rolloff, doppler, priority, fade-in and mixer channel are
all applied — so what you hear is what ships, group volume and mixer effects included. Press it again for a fresh
draw when the volume, the pitch or the clip is randomised. **Stop Preview** fades out over the definition's *Fade
Out*, exactly as `Stop(handle)` does.

Two things it deliberately does not reproduce: **Cooldown** and **Max Instances**. Both govern a sound competing
with itself over a session, and a button that silently did nothing because the cooldown had not elapsed would read
as broken — each press just restarts the preview. A 3D sound is placed on the scene's `AudioListener` so distance
attenuation cannot swallow it; with no listener loaded it is previewed flat and says so once.

## Credits

A definition built from third-party material carries its attribution itself: turn on **Contains copyrighted
material** and add one credit per source — its title as the source's page gives it (rarely the clip's name here),
the author, the license and the author's page (**Freesound** fills that in from the author). A sound layered from
several recordings credits every one of them; a NonCommercial license is flagged right on the definition.

`CreditsUI` is the screen that lists them. It walks the `SoundsGroup` list it is given — keep it in step with the
config's groups — and spawns a `SoundCreditItemView` row per credit of every definition with the flag on. A
recording cut into several sounds is credited on each of them and listed once.

## What it guarantees

- **No `AudioSource` is ever created during play.** The pool builds sources up front and lazily up to its ceiling,
  then reuses them. When every voice is busy the longest-running *one-shot* is cut; looping sounds are never stolen,
  because music vanishing to make room for a footstep is far more noticeable than the footstep going missing.
- **A stale handle is harmless.** Each pooled voice takes a new version number on reuse, so a `Stop` for a sound
  that already finished matches nothing instead of cutting off whatever is in that slot now.
- **Nothing throws.** A sound that cannot play — unknown id, cooldown, instance limit, full pool — returns an
  invalid `AudioHandle`, and each distinct problem is logged once rather than once per frame.
- **No static state anywhere.** Two contexts can hold two independent services, and nothing survives a domain
  reload. The service owns its own `System.Random` rather than reaching for `UnityEngine.Random`.
- **Definitions stay pure data.** Cooldown times, the last clip a bank used and the live instance count are held by
  the service, not written back into the asset — a `ScriptableObject` keeps its fields between editor play sessions,
  so state stored there behaves differently in a build.

## Layout

```
Scripts/Data/    SoundId, AudioChannel, SoundLimitPolicy, SoundDefinition, SoundCredit,
                 SoundsGroup, AudioChannelSetup, AudioSystemConfig   — authored content
Scripts/Core/    IAudioService, AudioService, AudioHandle,
                 AudioVoice, AudioSourcePool, SoundPlaybackState   — runtime
Scripts/Preview/ SoundPreviewPlayer                        — editor-only, behind the Preview buttons
Scripts/DI/      AudioSystemInstaller                      — the only Zenject-aware file
Scripts/Credits/ CreditsUI, SoundCreditItemView            — the credits screen, its own assembly
```

The core references nothing in the game; it moves to another project by copying the folder. The credits screen is
the one exception: it derives from the game's `BaseUI` (`Game.UI.Core`), which is why it sits in its own assembly,
`Game.AudioSystem.Credits` — leave `Scripts/Credits/` behind when the destination has no `BaseUI`.
