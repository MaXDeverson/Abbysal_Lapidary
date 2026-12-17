using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Something the tutorial arrow (<see cref="ITutorialArrowTip"/>) can point at, found by its tutorial id: a spot in
    /// the world (a table, the water) or a control on screen (a button). See <see cref="TutorialArrowTarget"/>.
    /// </summary>
    public interface ITutorialArrowTarget
    {
        /// <summary>
        /// Whether pointing here means anything right now: the object is there, and the game is where it can be reached
        /// (a spot in the world while the player walks, a button while its window is open).
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>True for a control on screen: <see cref="Point"/> is then in screen pixels, not in the world.</summary>
        bool IsOnScreen { get; }

        /// <summary>Where the arrow's tip goes: a world position, or a screen position for <see cref="IsOnScreen"/>.</summary>
        Vector3 Point { get; }

        /// <summary>
        /// For a spot in the world: the arrow is hidden while the camera is closer to it than this, in metres along the
        /// ground — the player has arrived. 0 keeps it shown however close.
        /// </summary>
        float HideWithin { get; }
    }
}
