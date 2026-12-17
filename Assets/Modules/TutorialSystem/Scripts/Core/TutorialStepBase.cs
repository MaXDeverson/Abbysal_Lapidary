using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Everything a tutorial step has regardless of what it actually plays: identity, prerequisites, lifecycle state
    /// and the events the flow coordinator and the presentation listen to. Concrete steps add only their own
    /// playback — <see cref="TutorialStep"/> plays actions and tasks —
    /// so <see cref="TutorialManager"/> drives every kind of step through this single API and a
    /// <see cref="TutorialConfig"/> can mix them freely in one ordered list.
    /// </summary>
    [Serializable]
    public abstract class TutorialStepBase
    {
        [Title("$Id")]
        [BoxGroup("Info"), LabelText("Id")]
        [SerializeField]
        private string _id;

        [BoxGroup("Info"), LabelText("Required Steps")]
        [Tooltip("Ids of steps that must already be completed before this one is allowed to start.")]
        [SerializeField]
        private List<string> _requiredStepIds = new();

        [BoxGroup("Info"), LabelText("Skip If Already Completed")]
        [Tooltip("When checked (default), this step is skipped on resume if it was already completed in a previous " +
                 "playthrough (per ITutorialProgressStorage). Uncheck to always replay this step regardless of saved " +
                 "progress — handy while iterating on a single step.")]
        [SerializeField]
        private bool _skipIfCompleted = true;

        [BoxGroup("Info"), LabelText("Editor Auto Complete")]
        [Tooltip("Editor-only. When checked, this step completes itself immediately when played instead of waiting " +
                 "for its actions/tasks, so the tutorial can be fast-forwarded past it while iterating. Has no " +
                 "effect in a build.")]
        [SerializeField]
        private bool _editorAutoComplete;

        [NonSerialized]
        private int _editorIndex = -1;

        /// <summary>Stable identifier used for prerequisites, progress storage and resume.</summary>
        public string Id => _id;

        /// <summary>
        /// Read-only label drawn on this step's row in the <see cref="TutorialConfig"/> steps list, so a collapsed
        /// step shows its index and id instead of just its index. The id is edited inside the step, not here.
        /// </summary>
        internal string EditorListLabel
        {
            get
            {
                var index = _editorIndex >= 0 ? _editorIndex.ToString() : string.Empty;

                if (string.IsNullOrEmpty(_id))
                    return index;

                return string.IsNullOrEmpty(index) ? _id : $"{index}   {_id}";
            }
        }

        /// <summary>Editor-only: told by the owning config where this step sits in its list, for <see cref="EditorListLabel"/>.</summary>
        internal void SetEditorIndex(int index) => _editorIndex = index;

        /// <summary>When false, this step always replays on resume even if already marked completed in storage.</summary>
        public bool SkipIfCompleted => _skipIfCompleted;

        /// <summary>
        /// Editor-only shortcut: when true, the step completes itself immediately on <see cref="Play"/> instead of
        /// playing out its normal actions/tasks, so the tutorial can be fast-forwarded while iterating. No effect
        /// outside the editor.
        /// </summary>
        public bool EditorAutoComplete => _editorAutoComplete;

        /// <summary>
        /// When true, the step keeps watching its tasks after completion so undoing a revertible task's condition
        /// pulls the tutorial back to it. Only a step that owns tasks can offer this, so it is false by default.
        /// </summary>
        public virtual bool IsRevertable => false;

        /// <summary>Current lifecycle state of the step.</summary>
        [ShowInInspector, ReadOnly, PropertyOrder(-10), BoxGroup("Info")]
        public TutorialStepState State { get; protected set; } = TutorialStepState.NotStarted;

        /// <summary>Tasks the player must complete for this step to finish; empty for a step that has none.</summary>
        public abstract IReadOnlyList<TutorialTask> Tasks { get; }

        /// <summary>How many of <see cref="Tasks"/> have completed so far.</summary>
        public abstract int CompletedTaskCount { get; }

        /// <summary>Raised once, when everything this step waits for is done.</summary>
        public event Action OnCompleted;

        /// <summary>
        /// Raised when an already-completed step is walked back to <see cref="TutorialStepState.Active"/> because a
        /// revertible task's condition was undone (e.g. the cube was lifted off the button) before the step's
        /// completion was committed. Lets the flow coordinator abort a queued advance and keep the step running.
        /// </summary>
        public event Action OnUncompleted;

        /// <summary>
        /// Raised when what the step shows the player actually starts. Presentation listens to this instead of "step
        /// started", since a step may hold its content back behind a delay and a task list shown before that would
        /// advertise tasks that are not live yet.
        /// </summary>
        public event Action OnContentStarted;

        /// <summary>Raised whenever a task's progress changes, including when a task completes, before the step itself completes.</summary>
        public event Action OnProgressChanged;

        /// <summary>
        /// Assigned by <see cref="TutorialManager"/> before evaluating <see cref="CanStart"/>. Resolves whether a
        /// prerequisite step id has already been completed (typically <c>ITutorialProgressStorage.IsStepCompleted</c>).
        /// </summary>
        public Func<string, bool> CompletedStepIdsResolver { get; set; }

        /// <summary>True when the step has not finished yet and every required prerequisite step has been completed.</summary>
        public bool CanStart()
        {
            if (State == TutorialStepState.Skipped)
                return false;

            if (State == TutorialStepState.Completed && _skipIfCompleted)
                return false;

            if (_requiredStepIds == null || _requiredStepIds.Count == 0 || CompletedStepIdsResolver == null)
                return true;

            foreach (var requiredId in _requiredStepIds)
            {
                if (!CompletedStepIdsResolver(requiredId))
                    return false;
            }

            return true;
        }

        /// <summary>Activates the step and starts whatever it plays.</summary>
        public abstract void Play(ITutorialContext ctx);

        /// <summary>Stops everything the step started, unsubscribing from all of it. Must be safe to call more than once.</summary>
        public abstract void Stop(ITutorialContext ctx);

        /// <summary>
        /// Puts a completed <see cref="IsRevertable"/> step into background-watch mode: stops what it was showing but
        /// leaves its tasks subscribed and alive, keeping the state at <see cref="TutorialStepState.Completed"/>, so a
        /// task whose condition is later undone still raises <see cref="OnUncompleted"/> from here. Pair it with
        /// <see cref="ResumeFromRevertWatch"/> (on return) or <see cref="Stop"/> (teardown). A step that cannot revert
        /// is never asked to do this.
        /// </summary>
        public virtual void EnterRevertWatch(ITutorialContext ctx)
        {
        }

        /// <summary>
        /// Re-activates a step that was watching in the background (see <see cref="EnterRevertWatch"/>) after one of
        /// its revertible tasks walked it back to <see cref="TutorialStepState.Active"/>.
        /// </summary>
        public virtual void ResumeFromRevertWatch(ITutorialContext ctx)
        {
        }

        /// <summary>
        /// Returns a completed/stopped step to <see cref="TutorialStepState.NotStarted"/> so it can be played again
        /// from scratch. Used when the flow returns to an earlier revertible step and every step after it must be
        /// redone. Caller is responsible for calling <see cref="Stop"/> first.
        /// </summary>
        public virtual void ResetForReplay()
        {
            State = TutorialStepState.NotStarted;
        }

        /// <summary>Marks the step as skipped. Caller is responsible for calling <see cref="Stop"/> first.</summary>
        public void Skip()
        {
            State = TutorialStepState.Skipped;
        }

        /// <summary>
        /// Moves the step into <see cref="TutorialStepState.Completed"/> and announces it. Idempotent — only the first
        /// call on an uncompleted step raises <see cref="OnCompleted"/>.
        /// </summary>
        protected void Complete()
        {
            if (State == TutorialStepState.Completed)
                return;

            State = TutorialStepState.Completed;
            OnCompleted?.Invoke();
        }

        /// <summary>
        /// When <see cref="EditorAutoComplete"/> is enabled in the editor, marks the step active and immediately complete,
        /// skipping whatever it would normally play or wait for. Subclasses call this at the top of <see cref="Play"/>
        /// and return early if it reports true.
        /// </summary>
        protected bool TryPlayEditorAutoComplete()
        {
#if UNITY_EDITOR
            if (!_editorAutoComplete)
                return false;

            State = TutorialStepState.Active;
            Complete();
            return true;
#else
            return false;
#endif
        }

        /// <summary>Announces that a completed step has been walked back to active. Callers set <see cref="State"/> themselves,
        /// since progress usually has to be re-announced in between.</summary>
        protected void RaiseUncompleted() => OnUncompleted?.Invoke();

        /// <summary>Announces that what the step shows the player is now live.</summary>
        protected void RaiseContentStarted() => OnContentStarted?.Invoke();

        /// <summary>Announces that task progress inside the step changed.</summary>
        protected void RaiseProgressChanged() => OnProgressChanged?.Invoke();
    }
}
