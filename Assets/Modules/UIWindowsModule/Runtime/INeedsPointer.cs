namespace Game.UIWindows
{
    /// <summary>
    /// A window that stays up the whole game, like a HUD window, but now and then opens a part the player picks from
    /// with the pointer: the boosts list rolled out of its button. While <see cref="NeedsPointer"/> is true it counts as
    /// an open window, so on PC the mouse look lets the cursor go, as for any window that comes up.
    /// </summary>
    public interface INeedsPointer
    {
        /// <summary>True while the player has to point at something in the window.</summary>
        bool NeedsPointer { get; }
    }
}
