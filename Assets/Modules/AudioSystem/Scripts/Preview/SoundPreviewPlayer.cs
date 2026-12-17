#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// Mirrors the alias the rest of the module uses: the generator is an instance of System.Random, never the shared
// global UnityEngine.Random that anything in the project may reseed.
using Random = System.Random;

namespace Game.Audio
{
    /// <summary>
    /// Auditions a <see cref="SoundDefinition"/> from the inspector the way <see cref="AudioService"/> would play
    /// it: the clip is drawn by the definition's own rules and the volume, pitch, spatialisation, priority, mixer
    /// routing and fade-in it authored are all applied.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Unity's own <c>AudioUtil.PlayPreviewClip</c> — what the buttons used before — takes nothing but a clip, so
    /// it can only ever play the raw file at the editor's volume. A real <c>AudioSource</c> does run outside play
    /// mode, so the preview uses one: a single hidden, unsaved object created on the first press and destroyed
    /// again as soon as the sound ends.
    /// </para>
    /// <para>
    /// Editor-only and deliberately static — this is inspector tooling, not part of the module's runtime, and it
    /// has to survive the inspector being closed and reopened between the two button presses. Nothing here is
    /// compiled into a build, and nothing the game plays goes through it.
    /// </para>
    /// <para>
    /// What is <b>not</b> reproduced: cooldown and the instance limit. Both are rules about a sound competing with
    /// itself across a session, and a button press that silently did nothing because the cooldown had not elapsed
    /// would read as a broken button. Each press restarts the preview instead.
    /// </para>
    /// </remarks>
    internal static class SoundPreviewPlayer
    {
        /// <summary>Name of the hidden host object, also how a copy orphaned by a domain reload is recognised.</summary>
        private const string HostName = "__AudioSystemPreviewVoice";

        private static readonly Random Random = new Random();

        private static AudioSource _source;
        private static SoundDefinition _definition;
        private static int _lastClipIndex = -1;

        private static double _lastTickTime;
        private static bool _isTicking;

        private static bool _isFading;
        private static float _fadeFrom;
        private static float _fadeTo;
        private static float _fadeDuration;
        private static float _fadeElapsed;
        private static bool _stopWhenFadeEnds;

        private static bool _warnedAboutMissingListener;

        /// <summary>
        /// Plays <paramref name="definition"/>. A preview already running is cut first, so pressing the button
        /// twice restarts rather than layers — and with randomised volume, pitch or a clip bank each press draws
        /// fresh values, which is the point of pressing it twice.
        /// </summary>
        public static void Play(SoundDefinition definition)
        {
            if (definition == null)
                return;

            // The bank never repeats the clip it played last, so previewing the same definition again walks
            // through the alternatives instead of getting stuck on one.
            int lastClipIndex = definition == _definition ? _lastClipIndex : -1;
            AudioClip clip = definition.ResolveClip(Random, lastClipIndex, out int clipIndex);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioSystem] \"{definition.name}\" has no clip to preview.", definition);
                return;
            }

            AudioSource source = GetOrCreateSource();
            source.Stop();
            _isFading = false;
            _stopWhenFadeEnds = false;

            source.clip = clip;
            source.loop = false;
            source.priority = definition.Priority;
            source.pitch = definition.ResolvePitch(Random);
            source.panStereo = 0f;
            source.dopplerLevel = definition.DopplerLevel;
            source.rolloffMode = definition.Rolloff;
            source.minDistance = definition.MinDistance;
            source.maxDistance = definition.MaxDistance;
            source.ignoreListenerPause = definition.IgnoreListenerPause;
            source.outputAudioMixerGroup = ResolveMixerGroup(definition);
            source.spatialBlend = ResolvePlacement(definition, source.transform);

            float volume = definition.ResolveVolume(Random);
            if (definition.FadeInSeconds > 0f)
                BeginFade(0f, volume, definition.FadeInSeconds, false);
            else
                source.volume = volume;

            _definition = definition;
            _lastClipIndex = clipIndex;

            source.Play();
            StartTicking();
        }

        /// <summary>
        /// Stops the preview, fading it out over the definition's own Fade Out the way <c>IAudioService.Stop</c>
        /// would. Safe to call when nothing is playing.
        /// </summary>
        public static void Stop(SoundDefinition definition)
        {
            if (_source == null || !_source.isPlaying)
            {
                Release();
                return;
            }

            float fadeOut = definition != null && definition == _definition ? definition.FadeOutSeconds : 0f;
            if (fadeOut <= 0f)
            {
                Release();
                return;
            }

            BeginFade(_source.volume, 0f, fadeOut, true);
            StartTicking();
        }

        private static AudioSource GetOrCreateSource()
        {
            if (_source != null)
                return _source;

            // HideAndDontSave keeps the object out of the hierarchy and out of the scene file, so auditioning a
            // sound never dirties whatever the level designer has open.
            GameObject host = EditorUtility.CreateGameObjectWithHideFlags(
                HostName, HideFlags.HideAndDontSave, typeof(AudioSource));

            _source = host.GetComponent<AudioSource>();
            _source.playOnAwake = false;
            return _source;
        }

        /// <summary>
        /// Places the preview source and returns the spatial blend to use. A 3D sound is put exactly on the
        /// listener so distance attenuation cannot swallow it — the preview is there to judge the sound, not to
        /// stand in for a position the game has not chosen yet. With no listener in the open scenes there is
        /// nothing for a positioned sound to be heard from, so it is played flat rather than not at all.
        /// </summary>
        private static float ResolvePlacement(SoundDefinition definition, Transform hostTransform)
        {
            if (!definition.Is3D)
            {
                hostTransform.position = Vector3.zero;
                return 0f;
            }

            AudioListener listener = FindActiveListener();
            if (listener == null)
            {
                if (!_warnedAboutMissingListener)
                {
                    _warnedAboutMissingListener = true;
                    Debug.LogWarning(
                        "[AudioSystem] No active AudioListener is loaded, so 3D sounds are previewed flat. Open a " +
                        "scene whose camera carries one to hear the spatialisation.", definition);
                }

                hostTransform.position = Vector3.zero;
                return 0f;
            }

            hostTransform.position = listener.transform.position;
            return definition.SpatialBlend;
        }

        private static AudioListener FindActiveListener()
        {
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null && listeners[i].isActiveAndEnabled)
                    return listeners[i];
            }

            return null;
        }

        /// <summary>
        /// The mixer group the definition's channel comes out of, so the preview is heard through the same bus —
        /// and the same group volume and effects — as the game. Null routes to the mixer's default output, which
        /// is exactly what the service does for an unconfigured channel.
        /// </summary>
        private static AudioMixerGroup ResolveMixerGroup(SoundDefinition definition)
        {
            AudioSystemConfig config = FindConfigFor(definition);
            if (config == null)
                return null;

            IReadOnlyList<AudioChannelSetup> channels = config.Channels;
            for (int i = 0; i < channels.Count; i++)
            {
                if (channels[i] != null && channels[i].Channel == definition.Channel)
                    return channels[i].Group;
            }

            return null;
        }

        /// <summary>
        /// The config whose library actually contains this definition. A project normally has one, but preferring
        /// the owning config means a definition previewed from a second, experimental library is routed by that
        /// library's channel table rather than by whichever asset happened to be found first.
        /// </summary>
        private static AudioSystemConfig FindConfigFor(SoundDefinition definition)
        {
            string[] guids = AssetDatabase.FindAssets("t:" + nameof(AudioSystemConfig));
            AudioSystemConfig fallback = null;

            for (int i = 0; i < guids.Length; i++)
            {
                var config = AssetDatabase.LoadAssetAtPath<AudioSystemConfig>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (config == null)
                    continue;

                if (fallback == null)
                    fallback = config;

                if (Contains(config, definition))
                    return config;
            }

            return fallback;
        }

        private static bool Contains(AudioSystemConfig config, SoundDefinition definition)
        {
            IReadOnlyList<SoundsGroup> groups = config.Groups;
            for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                SoundsGroup group = groups[groupIndex];
                if (group == null)
                    continue;

                IReadOnlyList<SoundDefinition> sounds = group.Sounds;
                for (int i = 0; i < sounds.Count; i++)
                {
                    if (sounds[i] == definition)
                        return true;
                }
            }

            return false;
        }

        private static void BeginFade(float from, float to, float duration, bool stopWhenDone)
        {
            _fadeFrom = from;
            _fadeTo = to;
            _fadeDuration = Mathf.Max(duration, 0.0001f);
            _fadeElapsed = 0f;
            _isFading = true;
            _stopWhenFadeEnds = stopWhenDone;
            _source.volume = from;
        }

        /// <summary>
        /// The editor has no <c>Update</c> and no <c>Time.deltaTime</c>, so the fade is advanced by hand off the
        /// editor's own clock. The callback is attached only while a preview is running.
        /// </summary>
        private static void StartTicking()
        {
            _lastTickTime = EditorApplication.timeSinceStartup;

            if (_isTicking)
                return;

            EditorApplication.update += Tick;
            _isTicking = true;
        }

        private static void StopTicking()
        {
            if (!_isTicking)
                return;

            EditorApplication.update -= Tick;
            _isTicking = false;
        }

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float deltaTime = (float)(now - _lastTickTime);
            _lastTickTime = now;

            if (_source == null)
            {
                Release();
                return;
            }

            if (_isFading)
            {
                _fadeElapsed += deltaTime;
                float progress = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
                _source.volume = Mathf.Lerp(_fadeFrom, _fadeTo, progress);

                if (progress >= 1f)
                {
                    _isFading = false;
                    if (_stopWhenFadeEnds)
                    {
                        Release();
                        return;
                    }
                }
            }

            if (!_source.isPlaying)
                Release();
        }

        /// <summary>
        /// Stops the sound and takes the hidden object back down. Which clip the bank played last is kept — that
        /// is bookkeeping about the asset, not about this playback.
        /// </summary>
        private static void Release()
        {
            StopTicking();
            _isFading = false;
            _stopWhenFadeEnds = false;

            if (_source == null)
                return;

            GameObject host = _source.gameObject;
            _source.Stop();
            _source.clip = null;
            _source = null;
            Object.DestroyImmediate(host);
        }

        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            // A DontSave object outlives a domain reload but the static field pointing at it does not, so a
            // recompile in the middle of a preview would otherwise leave a stuck, unreachable sound behind.
            AudioSource[] all = Resources.FindObjectsOfTypeAll<AudioSource>();
            for (int i = 0; i < all.Length; i++)
            {
                AudioSource source = all[i];
                if (source != null && source.gameObject.name == HostName && !EditorUtility.IsPersistent(source))
                    Object.DestroyImmediate(source.gameObject);
            }

            AssemblyReloadEvents.beforeAssemblyReload += Release;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            // Entering play mode is the game's turn to make noise; a preview carried across would be heard on top
            // of it and would never be cleaned up.
            if (change == PlayModeStateChange.ExitingEditMode || change == PlayModeStateChange.ExitingPlayMode)
                Release();
        }
    }
}
#endif
