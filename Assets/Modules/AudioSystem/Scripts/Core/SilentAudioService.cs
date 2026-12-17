using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// An <see cref="IAudioService"/> that accepts every request and plays nothing. It stands in for
    /// <see cref="AudioService"/> in contexts that must not make a sound — a benchmark, a test scene — while
    /// every script that asks for sound still resolves its dependency and runs unchanged.
    /// </summary>
    /// <remarks>
    /// It keeps the same contract as the real service: nothing throws, every play returns an invalid
    /// <see cref="AudioHandle"/>, and a channel's volume reads back as 1, as it does for a channel with no exposed
    /// parameter. No voices are pooled and no <c>AudioSource</c> is ever created.
    /// </remarks>
    public sealed class SilentAudioService : IAudioService
    {
        public AudioHandle Play(SoundId id) => default;

        public AudioHandle Play(SoundId id, Vector3 position) => default;

        public AudioHandle Play(SoundId id, Transform follow) => default;

        public AudioHandle Play(AudioClip clip, AudioChannel channel) => default;

        public AudioHandle PlayLoop(SoundId id) => default;

        public AudioHandle PlayLoop(SoundId id, Vector3 position) => default;

        public AudioHandle PlayLoop(SoundId id, Transform follow) => default;

        public void Stop(AudioHandle handle) { }

        public void Stop(AudioHandle handle, float fadeOutSeconds) { }

        public void Stop(SoundId id) { }

        public void Stop(SoundId id, float fadeOutSeconds) { }

        public void StopAll() { }

        public void StopAll(AudioChannel channel) { }

        public void SetVolume(AudioHandle handle, float volumeScale) { }

        public void SetPitch(AudioHandle handle, float pitchScale) { }

        public void SetPan(AudioHandle handle, float pan) { }

        public bool IsPlaying(AudioHandle handle) => false;

        public bool IsPlaying(SoundId id) => false;

        public void SetChannelVolume(AudioChannel channel, float volume) { }

        public float GetChannelVolume(AudioChannel channel) => 1f;
    }
}
