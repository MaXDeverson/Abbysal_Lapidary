namespace Game.Audio
{
    /// <summary>
    /// What the service remembers about one <see cref="SoundId"/> between plays: when it last started, so the
    /// cooldown can be enforced, and which clip it used, so a random bank does not repeat itself.
    /// </summary>
    /// <remarks>
    /// This lives here rather than on <see cref="SoundDefinition"/> because the definition is an asset: values
    /// written into it during play mode survive into the next session in the editor and would not exist at all in
    /// a build, which is the classic way a sound ends up behaving differently in the two.
    /// </remarks>
    internal sealed class SoundPlaybackState
    {
        /// <summary>
        /// Unscaled time of the last successful play. Starts at negative infinity so the very first request is
        /// never held back by a cooldown.
        /// </summary>
        public float LastPlayTime { get; set; } = float.NegativeInfinity;

        /// <summary>Index of the clip used last time, or -1 when the sound has not played yet.</summary>
        public int LastClipIndex { get; set; } = -1;
    }
}
