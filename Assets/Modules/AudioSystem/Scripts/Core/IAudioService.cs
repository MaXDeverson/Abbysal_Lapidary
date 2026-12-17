using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// How the game asks for sound. Everything is addressed by <see cref="SoundId"/>, so no gameplay script ever
    /// holds an <c>AudioClip</c>, an <c>AudioSource</c> or a mixer reference, and re-authoring what a sound is
    /// never touches code.
    /// </summary>
    /// <remarks>
    /// Nothing here throws. A sound that cannot play — no definition for the id, still inside its cooldown, at its
    /// instance limit, or no free voice — returns an invalid <see cref="AudioHandle"/>, and the caller is free to
    /// ignore that. Audio is not worth an exception in the middle of gameplay.
    /// </remarks>
    public interface IAudioService
    {
        /// <summary>Plays the sound once, without a position. Use this for UI and for anything non-diegetic.</summary>
        AudioHandle Play(SoundId id);

        /// <summary>Plays the sound once at a fixed point in the world.</summary>
        AudioHandle Play(SoundId id, Vector3 position);

        /// <summary>
        /// Plays the sound once, moving with <paramref name="follow"/>. If that object is destroyed mid-sound the
        /// playback is stopped rather than left hanging at the last position.
        /// </summary>
        AudioHandle Play(SoundId id, Transform follow);

        /// <summary>
        /// Plays a clip once, without a position, on the given channel. For per-line content such as voice-over
        /// that is authored on its own data asset rather than as a <see cref="SoundDefinition"/>. It bypasses
        /// cooldowns and instance limits, so the caller owns the handle and stops the previous line itself.
        /// </summary>
        AudioHandle Play(AudioClip clip, AudioChannel channel);

        /// <summary>
        /// Starts the sound looping. It plays until it is stopped, so keep the handle — or give the definition a
        /// max instance count of 1, which makes a second request a no-op instead of a second layer.
        /// </summary>
        AudioHandle PlayLoop(SoundId id);

        /// <summary>Starts the sound looping at a fixed point in the world.</summary>
        AudioHandle PlayLoop(SoundId id, Vector3 position);

        /// <summary>Starts the sound looping, moving with <paramref name="follow"/>.</summary>
        AudioHandle PlayLoop(SoundId id, Transform follow);

        /// <summary>
        /// Stops one playing sound, fading it out over the definition's own fade-out time. A handle that has gone
        /// stale is ignored.
        /// </summary>
        void Stop(AudioHandle handle);

        /// <summary>Stops one playing sound over the given fade, overriding the definition. Zero cuts it instantly.</summary>
        void Stop(AudioHandle handle, float fadeOutSeconds);

        /// <summary>Stops every instance of a sound, using the definition's fade-out time.</summary>
        void Stop(SoundId id);

        /// <summary>Stops every instance of a sound over the given fade.</summary>
        void Stop(SoundId id, float fadeOutSeconds);

        /// <summary>Stops everything immediately. Meant for a scene change or a hard reset.</summary>
        void StopAll();

        /// <summary>Stops everything currently playing on one channel.</summary>
        void StopAll(AudioChannel channel);

        /// <summary>
        /// Scales one playing sound's volume, live: 0 is silent, 1 is the volume the definition gave this playback.
        /// For a sound that follows something moving — a blade's speed, an engine's load. It takes over from a
        /// fade-in still under way; a sound already fading out to a stop is left to finish. A stale handle is ignored.
        /// </summary>
        void SetVolume(AudioHandle handle, float volumeScale);

        /// <summary>
        /// Scales one playing sound's pitch, live: 1 is the pitch the definition gave this playback. A stale handle
        /// is ignored.
        /// </summary>
        void SetPitch(AudioHandle handle, float pitchScale);

        /// <summary>
        /// Moves one playing sound between the speakers, live: -1 is fully left, 0 the centre, 1 fully right. A
        /// stale handle is ignored.
        /// </summary>
        void SetPan(AudioHandle handle, float pan);

        /// <summary>True while the sound this handle was issued for is still playing.</summary>
        bool IsPlaying(AudioHandle handle);

        /// <summary>True while at least one instance of the sound is playing.</summary>
        bool IsPlaying(SoundId id);

        /// <summary>
        /// Sets a channel's volume, 0 to 1, on the exposed mixer parameter behind it. The scale is perceptual:
        /// the linear value is converted to decibels, so 0.5 sounds like half volume rather than measuring as it.
        /// </summary>
        void SetChannelVolume(AudioChannel channel, float volume);

        /// <summary>Reads a channel's volume back as 0 to 1. Returns 1 for a channel with no exposed parameter.</summary>
        float GetChannelVolume(AudioChannel channel);
    }
}
