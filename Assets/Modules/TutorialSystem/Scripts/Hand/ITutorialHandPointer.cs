using System.Collections.Generic;

namespace Game.TutorialSystem
{
    /// <summary>
    /// The tutorial's hand, found by its tutorial id: taps the first of the controls it is given that is available
    /// (<see cref="ITutorialHandTarget.IsAvailable"/>). See <see cref="TutorialHandPointer"/> and
    /// <see cref="Actions.ShowHandPointerAction"/>.
    /// </summary>
    public interface ITutorialHandPointer
    {
        /// <summary>
        /// Taps <paramref name="targets"/>, in order of preference, until <see cref="Hide"/> is called with the same
        /// <paramref name="owner"/>. A later call, from any owner, takes over.
        /// </summary>
        void Show(object owner, IReadOnlyList<ITutorialHandTarget> targets);

        /// <summary>Takes the hand away, unless someone else has shown it since <paramref name="owner"/> did.</summary>
        void Hide(object owner);
    }
}
