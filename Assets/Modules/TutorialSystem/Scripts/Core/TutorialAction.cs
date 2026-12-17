using System;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Something the tutorial system does <b>to</b> the player: highlight a button, show an arrow, play an
    /// animation. Completes immediately or after a timer — it never waits on player input. Concrete actions
    /// implement their behaviour purely through <see cref="ITutorialContext"/> facades, with no scene references
    /// of their own.
    /// </summary>
    [Serializable]
    public abstract class TutorialAction : TutorialUnitBase
    {
        /// <summary>
        /// Called on every action of a <see cref="TutorialStep"/> the moment its last task is satisfied — before the
        /// step announces its completion, and well before the coordinator's completion delay tears the step down and
        /// starts the next one. Lets an action that handed the player something take it back exactly when the task it
        /// was given for is done, instead of leaving a gap the width of that delay. No-op by default.
        /// </summary>
        public virtual void OnStepCompleted(ITutorialContext ctx)
        {
        }

        /// <summary>
        /// The counterpart of <see cref="OnStepCompleted"/>: the step was walked back to active because a revertible
        /// task's condition was undone before its completion was committed, so whatever an action took back is handed
        /// out again. No-op by default.
        /// </summary>
        public virtual void OnStepUncompleted(ITutorialContext ctx)
        {
        }
    }
}
