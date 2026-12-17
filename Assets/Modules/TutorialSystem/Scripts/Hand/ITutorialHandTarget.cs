using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// A control on screen the tutorial hand (<see cref="ITutorialHandPointer"/>) can tap, found by its tutorial id: a
    /// button of the HUD, a button inside a window. See <see cref="TutorialHandTarget"/>.
    /// </summary>
    public interface ITutorialHandTarget
    {
        /// <summary>Whether the control is on screen and can be pressed right now: its window is open, it is not faded out.</summary>
        bool IsAvailable { get; }

        /// <summary>The control's rect, under a screen space canvas. The finger goes on its centre. Only read while <see cref="IsAvailable"/>.</summary>
        RectTransform Rect { get; }
    }
}
