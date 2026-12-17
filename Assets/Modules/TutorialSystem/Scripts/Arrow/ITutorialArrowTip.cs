using System.Collections.Generic;

namespace Game.TutorialSystem
{
    /// <summary>
    /// The tutorial's arrow, found by its tutorial id: points at the first of the targets it is given that is available
    /// (<see cref="ITutorialArrowTarget.IsAvailable"/>). See <see cref="TutorialArrowTip"/> and <see cref="Actions.ShowArrowTipAction"/>.
    /// </summary>
    public interface ITutorialArrowTip
    {
        /// <summary>
        /// Points at <paramref name="targets"/>, in order of preference, until <see cref="Hide"/> is called with the same
        /// <paramref name="owner"/>. A later call, from any owner, takes over.
        /// </summary>
        void Show(object owner, IReadOnlyList<ITutorialArrowTarget> targets);

        /// <summary>Takes the arrow away, unless someone else has shown it since <paramref name="owner"/> did.</summary>
        void Hide(object owner);
    }
}
