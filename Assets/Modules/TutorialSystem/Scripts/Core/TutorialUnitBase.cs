using System;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Base implementation of <see cref="ITutorialUnit"/> shared by <see cref="TutorialAction"/> and
    /// <see cref="TutorialTask"/>, so the completion event and state transitions are implemented exactly once
    /// instead of being duplicated in every concrete action/task.
    /// </summary>
    [Serializable]
    public abstract class TutorialUnitBase : ITutorialUnit
    {
        public event Action OnCompleted;

        public event Action OnReverted;

        public event Action OnProgressChanged;

        public TutorialUnitState State { get; private set; } = TutorialUnitState.NotStarted;

        /// <summary>Marks the unit active. Override to add behaviour, but call the base implementation first.</summary>
        public virtual void Play(ITutorialContext context)
        {
            State = TutorialUnitState.Active;
        }

        /// <summary>Resets an unfinished unit back to NotStarted. Override to add cleanup, calling the base implementation.</summary>
        public virtual void Stop(ITutorialContext ctx)
        {
            if (State == TutorialUnitState.Active)
                State = TutorialUnitState.NotStarted;
        }

        /// <summary>
        /// Call from a derived class once its completion condition is met. Idempotent while already completed — a
        /// call only raises <see cref="OnCompleted"/> on the transition into <see cref="TutorialUnitState.Completed"/>.
        /// After a <see cref="Revert"/> the unit is active again, so a later call completes (and raises) once more.
        /// </summary>
        protected void Complete()
        {
            if (State == TutorialUnitState.Completed)
                return;

            State = TutorialUnitState.Completed;
            OnCompleted?.Invoke();
        }

        /// <summary>
        /// Walks a completed unit back to <see cref="TutorialUnitState.Active"/> because the condition that completed
        /// it was undone (e.g. the cube was lifted back off the button). Idempotent — only a currently completed unit
        /// reverts, and only then is <see cref="OnReverted"/> raised. A unit that never completed is left untouched.
        /// </summary>
        protected void Revert()
        {
            if (State != TutorialUnitState.Completed)
                return;

            State = TutorialUnitState.Active;
            OnReverted?.Invoke();
        }

        /// <summary>Call from a derived class whenever its internal progress (e.g. a counter) changes but the unit has not completed yet.</summary>
        protected void RaiseProgressChanged() => OnProgressChanged?.Invoke();
    }
}
