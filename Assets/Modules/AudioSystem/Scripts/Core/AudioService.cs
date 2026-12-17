using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using Zenject;

// The service owns its generator rather than reaching for UnityEngine.Random, which is shared global state that
// anything in the game can reseed underneath it.
using Random = System.Random;

namespace Game.Audio
{
    /// <summary>
    /// The one thing that actually plays sound. It resolves a <see cref="SoundId"/> to its
    /// <see cref="SoundDefinition"/>, applies the cooldown and instance rules, takes a voice from the pool,
    /// configures it and starts it — and takes the voice back when the sound ends.
    /// </summary>
    /// <remarks>
    /// <para>
    /// There is no static state of any kind here, so two contexts can hold two independent services and neither
    /// survives a domain reload. Everything the service remembers between calls — cooldown times, the last clip a
    /// random bank used, which voices are live — lives on the instance.
    /// </para>
    /// <para>
    /// It ticks on the unscaled clock. Audio should not slow down with the game, and a sound started while the
    /// game is paused would otherwise never be cleaned up.
    /// </para>
    /// </remarks>
    public sealed class AudioService : IAudioService, IInitializable, ITickable, IDisposable
    {
        private const int DefaultInitialPoolSize = 16;
        private const int DefaultMaxPoolSize = 32;
        private const float MinimumAudibleVolume = 0.0001f;
        private const float SilenceDecibels = -80f;

        /// <summary>Sentinel for "no fade was asked for, use the definition's own". Never a real duration.</summary>
        private const float UseDefinitionFade = -1f;

        private readonly AudioSystemConfig _config;
        private readonly Transform _voicesRoot;
        private readonly Random _random = new Random();

        private readonly Dictionary<SoundId, SoundDefinition> _definitions = new Dictionary<SoundId, SoundDefinition>();
        private readonly Dictionary<SoundId, SoundPlaybackState> _states = new Dictionary<SoundId, SoundPlaybackState>();
        private readonly Dictionary<AudioChannel, AudioChannelSetup> _channels =
            new Dictionary<AudioChannel, AudioChannelSetup>();
        private readonly List<AudioVoice> _active = new List<AudioVoice>();

        // Diagnostics are reported once per offending id or channel: a sound that cannot play is usually asked for
        // every frame, and a warning per frame buries the console instead of pointing at the problem.
        private readonly HashSet<SoundId> _warnedSoundIds = new HashSet<SoundId>();
        private readonly HashSet<SoundId> _warnedUnplacedSpatialIds = new HashSet<SoundId>();
        private readonly HashSet<AudioChannel> _warnedChannels = new HashSet<AudioChannel>();
        private bool _warnedAboutFullPool;

        private AudioSourcePool _pool;

        public AudioService(AudioSystemConfig config, Transform voicesRoot)
        {
            _config = config;
            _voicesRoot = voicesRoot;
        }

        public void Initialize()
        {
            if (_config == null)
            {
                Debug.LogError("[AudioSystem] No AudioSystemConfig was supplied, so nothing will play. Assign one " +
                               "on the AudioSystemInstaller.", _voicesRoot);
            }

            int initialSize = _config != null ? _config.InitialPoolSize : DefaultInitialPoolSize;
            int maxSize = _config != null ? _config.MaxPoolSize : DefaultMaxPoolSize;
            _pool = new AudioSourcePool(_voicesRoot, initialSize, maxSize);

            BuildChannelTable();
            BuildDefinitionTable();
            ApplyDefaultChannelVolumes();
        }

        public void Tick()
        {
            if (_active.Count == 0)
                return;

            float deltaTime = Time.unscaledDeltaTime;
            bool listenerPaused = AudioListener.pause;

            // Backwards, because finishing a sound removes it from this list.
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                AudioVoice voice = _active[i];

                if (voice.HasFollowTarget)
                {
                    if (voice.FollowTarget == null)
                    {
                        // Whatever the sound belonged to is gone; a loop left running would never be stopped.
                        ReleaseVoiceAt(i);
                        continue;
                    }

                    voice.Source.transform.position = voice.FollowTarget.position;
                }

                if (voice.TickFade(deltaTime) && voice.StopWhenFadeEnds)
                {
                    ReleaseVoiceAt(i);
                    continue;
                }

                // A one-shot is finished when its source stops by itself. A paused source reports the same thing,
                // so voices affected by the pause are left alone until it lifts.
                bool heldByPause = listenerPaused && !voice.Source.ignoreListenerPause;
                if (!voice.IsLooping && !heldByPause && !voice.Source.isPlaying)
                    ReleaseVoiceAt(i);
            }
        }

        public AudioHandle Play(SoundId id) => PlayInternal(id, false, false, Vector3.zero, null);

        public AudioHandle Play(SoundId id, Vector3 position) => PlayInternal(id, false, true, position, null);

        public AudioHandle Play(SoundId id, Transform follow) => PlayInternal(id, false, false, Vector3.zero, follow);

        public AudioHandle Play(AudioClip clip, AudioChannel channel)
        {
            if (_pool == null || clip == null)
                return default;

            AudioVoice voice = _pool.Rent() ?? StealOldestOneShot();
            if (voice == null)
                return default;

            AudioSource source = voice.Source;
            source.clip = clip;
            source.loop = false;
            source.priority = 0;
            source.pitch = 1f;
            source.volume = 1f;
            source.panStereo = 0f;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.ignoreListenerPause = false;
            source.outputAudioMixerGroup = ResolveMixerGroup(channel);
            source.transform.localPosition = Vector3.zero;

            voice.Id = SoundId.None;
            voice.Channel = channel;
            voice.IsLooping = false;
            voice.StartedAt = Time.unscaledTime;
            voice.BaseVolume = 1f;
            voice.BasePitch = 1f;
            voice.FollowTarget = null;
            voice.HasFollowTarget = false;
            voice.CancelFade();

            source.Play();
            _active.Add(voice);
            return voice.Handle;
        }

        public AudioHandle PlayLoop(SoundId id) => PlayInternal(id, true, false, Vector3.zero, null);

        public AudioHandle PlayLoop(SoundId id, Vector3 position) => PlayInternal(id, true, true, position, null);

        public AudioHandle PlayLoop(SoundId id, Transform follow) => PlayInternal(id, true, false, Vector3.zero, follow);

        public void Stop(AudioHandle handle) => StopHandle(handle, UseDefinitionFade);

        public void Stop(AudioHandle handle, float fadeOutSeconds) => StopHandle(handle, Mathf.Max(0f, fadeOutSeconds));

        public void Stop(SoundId id) => StopById(id, UseDefinitionFade);

        public void Stop(SoundId id, float fadeOutSeconds) => StopById(id, Mathf.Max(0f, fadeOutSeconds));

        public void StopAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                ReleaseVoiceAt(i);
        }

        public void StopAll(AudioChannel channel)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i].Channel == channel)
                    ReleaseVoiceAt(i);
            }
        }

        public void SetVolume(AudioHandle handle, float volumeScale)
        {
            // A sound on its way out keeps its fade: whoever stopped it has the last word.
            if (_pool == null || !_pool.TryGet(handle, out AudioVoice voice) || voice.StopWhenFadeEnds)
                return;

            voice.CancelFade();
            voice.Source.volume = Mathf.Clamp01(voice.BaseVolume * Mathf.Max(0f, volumeScale));
        }

        public void SetPitch(AudioHandle handle, float pitchScale)
        {
            if (_pool == null || !_pool.TryGet(handle, out AudioVoice voice))
                return;

            voice.Source.pitch = voice.BasePitch * Mathf.Max(0f, pitchScale);
        }

        public void SetPan(AudioHandle handle, float pan)
        {
            if (_pool == null || !_pool.TryGet(handle, out AudioVoice voice))
                return;

            voice.Source.panStereo = Mathf.Clamp(pan, -1f, 1f);
        }

        public bool IsPlaying(AudioHandle handle) => _pool != null && _pool.TryGet(handle, out _);

        public bool IsPlaying(SoundId id)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].Id == id)
                    return true;
            }

            return false;
        }

        public void SetChannelVolume(AudioChannel channel, float volume)
        {
            if (!TryGetVolumeParameter(channel, out string parameter))
                return;

            _config.Mixer.SetFloat(parameter, LinearToDecibels(volume));
        }

        public float GetChannelVolume(AudioChannel channel)
        {
            if (!TryGetVolumeParameter(channel, out string parameter))
                return 1f;

            return _config.Mixer.GetFloat(parameter, out float decibels) ? DecibelsToLinear(decibels) : 1f;
        }

        public void Dispose()
        {
            StopAll();
            _pool?.StopAllSources();
            _definitions.Clear();
            _states.Clear();
            _channels.Clear();
        }

        private AudioHandle PlayInternal(SoundId id, bool loop, bool positioned, Vector3 position, Transform follow)
        {
            if (_pool == null || !TryGetDefinition(id, out SoundDefinition definition))
                return default;

            float now = Time.unscaledTime;
            SoundPlaybackState state = GetState(id);

            if (definition.CooldownSeconds > 0f && now - state.LastPlayTime < definition.CooldownSeconds)
                return default;

            if (!TryMakeRoomForInstance(id, definition))
                return default;

            AudioClip clip = definition.ResolveClip(_random, state.LastClipIndex, out int clipIndex);
            if (clip == null)
            {
                WarnOnce(_warnedSoundIds, id,
                    $"[AudioSystem] \"{definition.name}\" ({id}) has no clip assigned, so it plays nothing.");
                return default;
            }

            AudioVoice voice = _pool.Rent() ?? StealOldestOneShot();
            if (voice == null)
            {
                if (!_warnedAboutFullPool)
                {
                    _warnedAboutFullPool = true;
                    Debug.LogWarning(
                        $"[AudioSystem] All {_pool.MaxSize} voices are busy and none could be freed, so {id} was " +
                        "dropped. Raise Max Pool Size, or give the sounds that are hogging voices an instance limit.");
                }

                return default;
            }

            ConfigureVoice(voice, definition, clip, loop, positioned, position, follow, now);
            voice.Source.Play();

            // A loop that always opens on the same sample is recognised by its first half second.
            if (loop && definition.RandomLoopStart && clip.samples > 1)
                voice.Source.timeSamples = _random.Next(clip.samples);
            _active.Add(voice);

            state.LastPlayTime = now;
            state.LastClipIndex = clipIndex;
            return voice.Handle;
        }

        private void ConfigureVoice(AudioVoice voice, SoundDefinition definition, AudioClip clip, bool loop,
            bool positioned, Vector3 position, Transform follow, float now)
        {
            AudioSource source = voice.Source;
            source.clip = clip;
            source.loop = loop;
            source.priority = definition.Priority;
            float pitch = definition.ResolvePitch(_random);
            source.pitch = pitch;
            source.panStereo = 0f;
            source.spatialBlend = definition.SpatialBlend;
            source.dopplerLevel = definition.DopplerLevel;
            source.rolloffMode = definition.Rolloff;
            source.minDistance = definition.MinDistance;
            source.maxDistance = definition.MaxDistance;
            source.ignoreListenerPause = definition.IgnoreListenerPause;
            source.outputAudioMixerGroup = ResolveMixerGroup(definition.Channel);

            voice.Id = definition.Id;
            voice.Channel = definition.Channel;
            voice.IsLooping = loop;
            voice.StartedAt = now;
            voice.FollowTarget = follow;
            voice.HasFollowTarget = follow != null;

            if (follow != null)
            {
                source.transform.position = follow.position;
            }
            else if (positioned)
            {
                source.transform.position = position;
            }
            else
            {
                source.transform.localPosition = Vector3.zero;

                if (definition.Is3D)
                {
                    WarnOnce(_warnedUnplacedSpatialIds, definition.Id,
                        $"[AudioSystem] {definition.Id} is a 3D sound but was played without a position, so it " +
                        "will be heard from wherever the audio system object sits. Use the Vector3 or Transform " +
                        "overload, or turn 3D off on the definition.");
                }
            }

            float volume = definition.ResolveVolume(_random);
            voice.BaseVolume = volume;
            voice.BasePitch = pitch;
            if (definition.FadeInSeconds > 0f)
            {
                voice.BeginFade(0f, volume, definition.FadeInSeconds, false);
            }
            else
            {
                voice.CancelFade();
                source.volume = volume;
            }
        }

        /// <summary>
        /// Enforces the definition's instance limit, freeing a voice first if the policy says the newest sound
        /// wins. Returns false when the new sound should simply not play.
        /// </summary>
        private bool TryMakeRoomForInstance(SoundId id, SoundDefinition definition)
        {
            int maxInstances = definition.MaxInstances;
            if (maxInstances <= 0)
                return true;

            int count = 0;
            AudioVoice oldest = null;

            for (int i = 0; i < _active.Count; i++)
            {
                AudioVoice voice = _active[i];
                if (voice.Id != id)
                    continue;

                count++;
                if (oldest == null || voice.StartedAt < oldest.StartedAt)
                    oldest = voice;
            }

            if (count < maxInstances)
                return true;

            if (definition.LimitPolicy == SoundLimitPolicy.SkipNew)
                return false;

            ReleaseVoice(oldest);
            return true;
        }

        /// <summary>
        /// Last resort when every voice is busy: cut the one-shot that has been running longest. Looping sounds are
        /// never taken — music and ambience disappearing to make room for a footstep is far more noticeable than
        /// the footstep going missing.
        /// </summary>
        private AudioVoice StealOldestOneShot()
        {
            if (_config == null || !_config.StealOldestWhenPoolIsFull)
                return null;

            AudioVoice oldest = null;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioVoice voice = _active[i];
                if (voice.IsLooping)
                    continue;

                if (oldest == null || voice.StartedAt < oldest.StartedAt)
                    oldest = voice;
            }

            if (oldest == null)
                return null;

            ReleaseVoice(oldest);
            return _pool.Rent();
        }

        private void StopHandle(AudioHandle handle, float fadeOutSeconds)
        {
            if (_pool == null || !_pool.TryGet(handle, out AudioVoice voice))
                return;

            int index = _active.IndexOf(voice);
            if (index >= 0)
                StopVoiceAt(index, ResolveFadeOut(voice.Id, fadeOutSeconds));
        }

        private void StopById(SoundId id, float fadeOutSeconds)
        {
            float fade = ResolveFadeOut(id, fadeOutSeconds);

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i].Id == id)
                    StopVoiceAt(i, fade);
            }
        }

        private void StopVoiceAt(int index, float fadeOutSeconds)
        {
            if (fadeOutSeconds <= 0f)
            {
                ReleaseVoiceAt(index);
                return;
            }

            // The voice stays active and keeps its slot in the list; the tick finishes it off when the fade lands.
            AudioVoice voice = _active[index];
            voice.BeginFade(voice.Source.volume, 0f, fadeOutSeconds, true);
        }

        private float ResolveFadeOut(SoundId id, float requested)
        {
            if (requested >= 0f)
                return requested;

            return _definitions.TryGetValue(id, out SoundDefinition definition) ? definition.FadeOutSeconds : 0f;
        }

        private void ReleaseVoice(AudioVoice voice)
        {
            int index = _active.IndexOf(voice);
            if (index >= 0)
                ReleaseVoiceAt(index);
        }

        private void ReleaseVoiceAt(int index)
        {
            AudioVoice voice = _active[index];
            _active.RemoveAt(index);

            voice.Source.Stop();
            voice.Source.clip = null;
            voice.Source.outputAudioMixerGroup = null;
            _pool.Return(voice);
        }

        private bool TryGetDefinition(SoundId id, out SoundDefinition definition)
        {
            if (_definitions.TryGetValue(id, out definition))
                return true;

            WarnOnce(_warnedSoundIds, id,
                $"[AudioSystem] Nothing plays {id}: no SoundDefinition in the library claims that id.");
            return false;
        }

        private SoundPlaybackState GetState(SoundId id)
        {
            if (_states.TryGetValue(id, out SoundPlaybackState state))
                return state;

            state = new SoundPlaybackState();
            _states.Add(id, state);
            return state;
        }

        private AudioMixerGroup ResolveMixerGroup(AudioChannel channel) =>
            _channels.TryGetValue(channel, out AudioChannelSetup setup) ? setup.Group : null;

        private bool TryGetVolumeParameter(AudioChannel channel, out string parameter)
        {
            parameter = null;

            if (_config == null || _config.Mixer == null)
                return false;

            if (!_channels.TryGetValue(channel, out AudioChannelSetup setup) ||
                string.IsNullOrEmpty(setup.VolumeParameter))
            {
                if (_warnedChannels.Add(channel))
                {
                    Debug.LogWarning(
                        $"[AudioSystem] Channel {channel} has no exposed volume parameter in the config, so its " +
                        "volume cannot be changed from code. Expose the group's volume in the Audio Mixer window " +
                        "and name it on the config.", _config);
                }

                return false;
            }

            parameter = setup.VolumeParameter;
            return true;
        }

        private void BuildChannelTable()
        {
            _channels.Clear();

            if (_config == null)
                return;

            IReadOnlyList<AudioChannelSetup> setups = _config.Channels;
            for (int i = 0; i < setups.Count; i++)
            {
                AudioChannelSetup setup = setups[i];
                if (setup == null)
                    continue;

                _channels[setup.Channel] = setup;

                if (setup.Group == null)
                {
                    Debug.LogWarning(
                        $"[AudioSystem] Channel {setup.Channel} has no mixer group, so its sounds go straight to " +
                        "the mixer's default output and cannot be mixed separately.", _config);
                }
            }
        }

        private void BuildDefinitionTable()
        {
            _definitions.Clear();

            if (_config == null)
                return;

            IReadOnlyList<SoundsGroup> groups = _config.Groups;
            for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
            {
                SoundsGroup group = groups[groupIndex];
                if (group == null)
                    continue;

                IReadOnlyList<SoundDefinition> sounds = group.Sounds;
                for (int i = 0; i < sounds.Count; i++)
                {
                    SoundDefinition definition = sounds[i];
                    if (definition == null)
                        continue;

                    if (definition.Id == SoundId.None)
                    {
                        Debug.LogWarning(
                            $"[AudioSystem] \"{definition.name}\" in \"{group.name}\" has no Sound Id and was " +
                            "skipped.", definition);
                        continue;
                    }

                    if (_definitions.TryGetValue(definition.Id, out SoundDefinition existing))
                    {
                        Debug.LogError(
                            $"[AudioSystem] {definition.Id} is claimed by both \"{existing.name}\" and " +
                            $"\"{definition.name}\". Keeping the first; the second will never be heard.", definition);
                        continue;
                    }

                    _definitions.Add(definition.Id, definition);
                }
            }
        }

        private void ApplyDefaultChannelVolumes()
        {
            if (_config == null || _config.Mixer == null)
                return;

            foreach (KeyValuePair<AudioChannel, AudioChannelSetup> entry in _channels)
            {
                if (!string.IsNullOrEmpty(entry.Value.VolumeParameter))
                    SetChannelVolume(entry.Key, entry.Value.DefaultVolume);
            }
        }

        private void WarnOnce(HashSet<SoundId> alreadyWarned, SoundId id, string message)
        {
            if (alreadyWarned.Add(id))
                Debug.LogWarning(message);
        }

        /// <summary>
        /// Volume sliders are linear but hearing is not: a mixer works in decibels, so 0.5 on a slider has to
        /// become -6 dB rather than half the number, or the top of the slider does almost nothing and the bottom
        /// does everything.
        /// </summary>
        private float LinearToDecibels(float volume)
        {
            volume = Mathf.Clamp01(volume);
            return volume <= MinimumAudibleVolume ? SilenceDecibels : Mathf.Log10(volume) * 20f;
        }

        private float DecibelsToLinear(float decibels) =>
            decibels <= SilenceDecibels ? 0f : Mathf.Pow(10f, decibels / 20f);
    }
}
