namespace Game.Audio
{
    /// <summary>
    /// Every sound the game can ask for. This is the <b>only</b> thing gameplay code names when it wants a sound:
    /// no <c>AudioClip</c>, no <c>AudioSource</c>, no file path. A <see cref="SoundDefinition"/> asset claims an id
    /// and decides what that id actually sounds like, so audio can be re-authored without touching a single script.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The values are written out explicitly and grouped in blocks of a thousand. That matters: an enum is
    /// serialised as its number, so reordering or deleting an entry with implicit values would silently re-point
    /// every field that already stores it. Add new sounds at the end of their block, never renumber an existing
    /// one, and if a sound is retired leave its value behind rather than reusing it.
    /// </para>
    /// <para>
    /// Only the sounds the game actually plays are listed. Add an id when a new sound goes in — an id with no
    /// definition behind it is harmless (the service logs it once and plays nothing).
    /// </para>
    /// </remarks>
    public enum SoundId
    {
        /// <summary>No sound. The default value, so a field nobody filled in stays silent instead of guessing.</summary>
        None = 0,

        // ---------------------------------------------------------------- UI (1000)
        /// <summary>Any UI button pressed. Played by <c>ButtonClickSound</c>, which sits on every button of the
        /// game's UI and listens to its <c>onClick</c>.</summary>
        UiButtonClick = 1001,

        /// <summary>Played once a <c>Game.TutorialSystem.TutorialTask</c> completes.</summary>
        UiTaskCompleted = 1008,

        // The blocks of the game's own sounds: player 2000, world 3000 and up, ambience 7000, music 8000.
    }
}
