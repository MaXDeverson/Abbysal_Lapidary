using System;

namespace Game.Orientation
{
    /// <summary>Tells which way the screen is turned, and when that changes.</summary>
    public interface IOrientationService
    {
        /// <summary>The shape of the screen now.</summary>
        ScreenLayout Current { get; }

        /// <summary>The screen has been turned, or the game's window resized past a square.</summary>
        event Action<ScreenLayout> Changed;
    }
}
