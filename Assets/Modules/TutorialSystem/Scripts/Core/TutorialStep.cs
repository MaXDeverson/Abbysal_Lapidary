using System;
using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using Sirenix.Serialization;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// A single tutorial step: a set of <see cref="TutorialAction"/> (system → player) played alongside a set of
    /// <see cref="TutorialTask"/> (player → system) that gate completion. The step finishes once every task has
    /// completed; actions are accompaniment only and do not block completion.
    /// </summary>
    [Serializable]
    public class TutorialStep : TutorialStepBase
    {
        [BoxGroup("Info"), LabelText("Revertable")]
        [Tooltip("When checked, this step keeps watching its tasks in the background even after it has completed and " +
                 "the tutorial has moved on. If a revertible task's condition is later undone (e.g. the cube is lifted " +
                 "back off the button), the tutorial returns to this step and the player must satisfy it again. Leave " +
                 "off for ordinary one-shot steps.")]
        [SerializeField]
        private bool _isRevertable;

        [FoldoutGroup("Actions"), HideLabel]
        [OdinSerialize, TypeFilter(nameof(GetActionTypes))]
        [ListDrawerSettings(ShowIndexLabels = true)]
        private List<TutorialAction> _actions = new();

        [FoldoutGroup("Tasks"), HideLabel]
        [OdinSerialize, TypeFilter(nameof(GetTaskTypes))]
        [ListDrawerSettings(ShowIndexLabels = true)]
        private List<TutorialTask> _tasks = new();

        [FoldoutGroup("Tasks"), LabelText("Delay Before Tasks (s)"), MinValue(0)]
        [Tooltip("Pause between the actions of this step being played and its tasks starting, so the guidance the " +
                 "actions show lands before the task list appears. The task list is only shown once the tasks start.")]
        [SerializeField]
        private float _taskStartDelay;

        private int _completedTaskCount;
        private bool _contentStarted;
        private ITutorialContext _contentContext;
        private Tween _taskDelayTween;

        /// <inheritdoc/>
        public override bool IsRevertable => _isRevertable;

        /// <summary>Actions played alongside this step (visual guidance only, do not gate completion).</summary>
        public IReadOnlyList<TutorialAction> Actions => _actions;

        /// <inheritdoc/>
        public override IReadOnlyList<TutorialTask> Tasks => _tasks;

        /// <inheritdoc/>
        public override int CompletedTaskCount => _completedTaskCount;

        /// <summary>True once the actions/tasks of this step have actually started playing.</summary>
        public bool ContentStarted => _contentStarted;

        /// <summary>Activates the step and plays its actions and tasks.</summary>
        public override void Play(ITutorialContext ctx)
        {
            if (TryPlayEditorAutoComplete())
                return;

            State = TutorialStepState.Active;
            _completedTaskCount = 0;
            _contentStarted = false;

            PlayContent(ctx);
        }

        /// <summary>Plays every action and starts listening to every task's completion.</summary>
        private void PlayContent(ITutorialContext ctx)
        {
            if (_contentStarted || State != TutorialStepState.Active)
                return;

            _contentStarted = true;
            _contentContext = ctx;

            foreach (var action in _actions)
                action.Play(ctx);

            // Hold the tasks (and the task list they raise via OnContentStarted) back so the actions' guidance is
            // read first. Only meaningful when there is something to wait for, so an actions-only or empty step is
            // never made to pause. The step is plain serialized data with no MonoBehaviour, so the wait runs on a
            // tween rather than a coroutine — unscaled so a paused game still lets it through.
            if (_taskStartDelay > 0f && _tasks.Count > 0)
            {
                _taskDelayTween = DOVirtual.DelayedCall(_taskStartDelay, StartTasks, ignoreTimeScale: true);
                return;
            }

            StartTasks();
        }

        private void StartTasks()
        {
            _taskDelayTween = null;

            // Guards against a Stop() that landed while the delay was pending.
            if (!_contentStarted || State != TutorialStepState.Active)
                return;

            foreach (var task in _tasks)
            {
                task.OnCompleted += HandleTaskCompleted;
                task.OnReverted += HandleTaskReverted;
                task.OnProgressChanged += HandleTaskProgressChanged;
                task.Play(_contentContext);
            }

            RaiseContentStarted();

            // Covers a step with no tasks at all, and one whose tasks all completed synchronously inside Play().
            TryCompleteStep();
        }

        /// <summary>Stops every action and task, unsubscribing from all of their events. Safe to call more than once.</summary>
        public override void Stop(ITutorialContext ctx)
        {
            _taskDelayTween?.Kill();
            _taskDelayTween = null;

            foreach (var action in _actions)
                action.Stop(ctx);

            foreach (var task in _tasks)
            {
                task.OnCompleted -= HandleTaskCompleted;
                task.OnReverted -= HandleTaskReverted;
                task.OnProgressChanged -= HandleTaskProgressChanged;
                task.Stop(ctx);
            }

            _contentStarted = false;

            if (State == TutorialStepState.Active)
                State = TutorialStepState.NotStarted;
        }

        /// <summary>
        /// Stops this completed step's actions (visual guidance) but leaves its tasks subscribed and alive, so a
        /// revertible task whose condition is later undone can still pull the tutorial back here. See
        /// <see cref="TutorialStepBase.EnterRevertWatch"/>.
        /// </summary>
        public override void EnterRevertWatch(ITutorialContext ctx)
        {
            _taskDelayTween?.Kill();
            _taskDelayTween = null;

            foreach (var action in _actions)
                action.Stop(ctx);
        }

        /// <summary>
        /// Replays the actions and re-announces the content so the task list is shown again. The tasks are already
        /// live and keep their current per-task state (the reverted one incomplete, the rest complete), so they are
        /// not re-played. See <see cref="TutorialStepBase.ResumeFromRevertWatch"/>.
        /// </summary>
        public override void ResumeFromRevertWatch(ITutorialContext ctx)
        {
            if (State != TutorialStepState.Active)
                return;

            _contentContext = ctx;

            foreach (var action in _actions)
                action.Play(ctx);

            RaiseContentStarted();
        }

        /// <inheritdoc/>
        public override void ResetForReplay()
        {
            base.ResetForReplay();

            _completedTaskCount = 0;
            _contentStarted = false;
        }

        /// <summary>Completes the step once every task has finished. Idempotent.</summary>
        private void TryCompleteStep()
        {
            // A step whose content has not started yet must never complete, however empty it is: its tasks are
            // still waiting on a delay and have not had a chance to become incomplete.
            if (!_contentStarted)
                return;

            if (_completedTaskCount < _tasks.Count)
                return;

            if (State == TutorialStepState.Completed)
                return;

            // Actions hear about it first, in the same frame the last task was satisfied. The coordinator only
            // commits the completion after its completion delay, so an action that has to take a control back
            // (UnlockUIGroupAction re-locking its group) would otherwise leave it playable for that whole delay.
            foreach (var action in _actions)
                action.OnStepCompleted(_contentContext);

            Complete();
        }

        private void HandleTaskCompleted()
        {
            _completedTaskCount++;
            RaiseProgressChanged();

            TryCompleteStep();
        }

        /// <summary>
        /// A revertible task's condition was undone. Drops the completed-task count and, if the step had already
        /// reported completion (its advance is still pending on a completion delay), walks it back to Active and
        /// raises <see cref="TutorialStepBase.OnUncompleted"/> so the coordinator can abort that advance.
        /// </summary>
        private void HandleTaskReverted()
        {
            if (_completedTaskCount > 0)
                _completedTaskCount--;

            var wasCompleted = State == TutorialStepState.Completed;
            if (wasCompleted)
            {
                State = TutorialStepState.Active;

                // The step is running again and its actions were never stopped, so anything they took back on
                // completion has to be handed out again.
                foreach (var action in _actions)
                    action.OnStepUncompleted(_contentContext);
            }

            RaiseProgressChanged();

            if (wasCompleted)
                RaiseUncompleted();
        }

        private void HandleTaskProgressChanged() => RaiseProgressChanged();

        // Odin [TypeFilter] resolver methods: restrict the "add element" dropdown of each polymorphic list to
        // concrete subclasses of the corresponding base type.
        private static List<Type> GetActionTypes() => TutorialTypeUtility.GetConcreteSubTypes<TutorialAction>();
        private static List<Type> GetTaskTypes() => TutorialTypeUtility.GetConcreteSubTypes<TutorialTask>();
    }
}
