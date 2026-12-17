using Game.Events;

namespace Game.TutorialSystem.Events
{
    // The tutorial system has its own assembly (Game.TutorialSystem), so analytics or any other module can listen to
    // these contracts by referencing it.

    /// <summary>
    /// A tutorial run began with something left to play. Raised by <c>TutorialManager.StartTutorial</c>, before its
    /// first step starts.
    /// </summary>
    /// <remarks>
    /// A run resumes where the saved progress left off, so <see cref="FirstStepIndex"/> is zero only for a tutorial
    /// played from its beginning. A tutorial finished in an earlier session raises nothing: there is nothing to play.
    /// </remarks>
    [EventPath("Tutorial.Started")]
    public struct TutorialStarted : IGameEvent
    {
        /// <summary>The tutorial's stable id — <c>TutorialConfig.Id</c>.</summary>
        public string TutorialId;

        /// <summary>How many steps the tutorial has in total.</summary>
        public int StepCount;

        /// <summary>Zero based index of the step this run starts from.</summary>
        public int FirstStepIndex;
    }

    /// <summary>
    /// A tutorial step started playing. Raised by <c>TutorialManager</c> alongside its <c>OnStepStarted</c>, before the
    /// step plays, so a listener sees the start even of a step that completes synchronously.
    /// </summary>
    [EventPath("Tutorial.StepStarted")]
    public struct TutorialStepStarted : IGameEvent
    {
        /// <summary>The tutorial's stable id — <c>TutorialConfig.Id</c>.</summary>
        public string TutorialId;

        /// <summary>The step's stable id, as set in the <c>TutorialConfig</c>.</summary>
        public string StepId;

        /// <summary>Zero based index of the step in its tutorial.</summary>
        public int StepIndex;

        /// <summary>How many steps the tutorial has in total.</summary>
        public int StepCount;

        /// <summary>
        /// The flow came back to this already completed step because one of its revertible tasks was undone — the
        /// cube was lifted off the button — rather than reaching it for the first time.
        /// </summary>
        public bool IsReturn;
    }

    /// <summary>
    /// A tutorial step's completion was committed. Raised by <c>TutorialManager</c> alongside its
    /// <c>OnStepCompleted</c>. A revertible step walked back to active by one of its own tasks never reaches this.
    /// </summary>
    [EventPath("Tutorial.StepCompleted")]
    public struct TutorialStepCompleted : IGameEvent
    {
        /// <summary>The tutorial's stable id — <c>TutorialConfig.Id</c>.</summary>
        public string TutorialId;

        /// <summary>The step's stable id, as set in the <c>TutorialConfig</c>.</summary>
        public string StepId;

        /// <summary>Zero based index of the step in its tutorial.</summary>
        public int StepIndex;

        /// <summary>How many steps the tutorial has in total.</summary>
        public int StepCount;
    }

    /// <summary>A tutorial step was skipped without being completed. Raised by <c>TutorialManager.SkipStep</c>.</summary>
    [EventPath("Tutorial.StepSkipped")]
    public struct TutorialStepSkipped : IGameEvent
    {
        /// <summary>The tutorial's stable id — <c>TutorialConfig.Id</c>.</summary>
        public string TutorialId;

        /// <summary>The step's stable id, as set in the <c>TutorialConfig</c>.</summary>
        public string StepId;

        /// <summary>Zero based index of the step in its tutorial.</summary>
        public int StepIndex;

        /// <summary>How many steps the tutorial has in total.</summary>
        public int StepCount;
    }

    /// <summary>
    /// A tutorial run reached its end. Raised by <c>TutorialManager</c> just before its <c>OnTutorialCompleted</c>,
    /// and only for a run that raised <see cref="TutorialStarted"/>.
    /// </summary>
    [EventPath("Tutorial.Completed")]
    public struct TutorialCompleted : IGameEvent
    {
        /// <summary>The tutorial's stable id — <c>TutorialConfig.Id</c>.</summary>
        public string TutorialId;

        /// <summary>How many steps the tutorial has in total.</summary>
        public int StepCount;
    }
}
