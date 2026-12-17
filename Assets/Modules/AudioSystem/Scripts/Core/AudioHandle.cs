using System;

namespace Game.Audio
{
    /// <summary>
    /// A ticket for one playing sound, returned by <c>Play</c>/<c>PlayLoop</c> and handed back to <c>Stop</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It is deliberately a value with no reference to the <c>AudioSource</c> behind it: gameplay code can hold one
    /// for as long as it likes without keeping a pooled source alive or being able to reconfigure it.
    /// </para>
    /// <para>
    /// Handles go stale on their own. A pooled voice takes a new version number every time it is reused, so a
    /// handle to a sound that has already finished matches nothing and a late <c>Stop</c> quietly does nothing
    /// rather than cutting off whatever is playing in that slot now.
    /// </para>
    /// </remarks>
    public readonly struct AudioHandle : IEquatable<AudioHandle>
    {
        internal AudioHandle(int index, int version)
        {
            Index = index;
            Version = version;
        }

        /// <summary>Slot in the pool. Meaningless on its own — always paired with <see cref="Version"/>.</summary>
        internal int Index { get; }

        /// <summary>Which use of that slot this handle refers to. Zero is the default, invalid, handle.</summary>
        internal int Version { get; }

        /// <summary>
        /// False for the handle returned when a sound was not started — an unknown id, a cooldown, an instance
        /// limit or a full pool. Nothing has to be done about it; it is safe to pass to <c>Stop</c>.
        /// </summary>
        public bool IsValid => Version > 0;

        public bool Equals(AudioHandle other) => Index == other.Index && Version == other.Version;

        public override bool Equals(object obj) => obj is AudioHandle other && Equals(other);

        public override int GetHashCode() => (Index * 397) ^ Version;

        public override string ToString() => IsValid ? $"AudioHandle({Index}:{Version})" : "AudioHandle(none)";
    }
}
