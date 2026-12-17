using System;
using System.Collections;
using System.Collections.Generic;
using Game.Events;
using Game.TutorialSystem.Events;
using UnityEngine;
using Zenject;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Thin flow coordinator: pulls steps from a <see cref="TutorialConfig"/>, plays them in order, restores
    /// progress via <see cref="ITutorialProgressStorage"/>, and broadcasts events. Deliberately knows nothing
    /// about <see cref="TutorialUI"/> or any other presentation — it only raises events.
    /// </summary>
    public class TutorialManager : MonoBehaviour
    {
        [SerializeField] private TutorialConfig _config;

        [Tooltip("Delay between a step completing and the next one starting, in unscaled seconds. Gives the UI time " +
                 "to show the last task's completion (checkmark animation) before the task list is rebuilt.")]
        [SerializeField] private float _stepCompletionDelay = 0.6f;

        [Inject] private ITutorialContext _context;
        [Inject] private IEventPublisher _events;
        [InjectOptional] private ITutorialProgressStorage _progressStorage;

        private List<TutorialStepBase> _steps = new();
        private int _currentIndex = -1;
        private Coroutine _advanceRoutine;

        // Completed revertible steps kept alive in the background: their tasks stay subscribed so undoing a
        // revertible task's condition (e.g. lifting the cube off the button) can pull the tutorial back to them.
        // The stored delegate is the per-step OnUncompleted handler, kept so it can be unsubscribed again.
        private readonly Dictionary<TutorialStepBase, Action> _revertWatches = new();

        // Whether this run announced Tutorial.Started, so Tutorial.Completed is only raised for a run that had
        // something to play: a tutorial finished in an earlier session resumes straight onto its end.
        private bool _runAnnounced;

        /// <summary>Raised when a new step starts playing.</summary>
        public event Action<TutorialStepBase> OnStepStarted;

        /// <summary>
        /// Raised when what the active step shows the player actually begins. For most steps that is the same frame
        /// as <see cref="OnStepStarted"/>, but a step can hold its content back behind a delay, so the UI waits for
        /// this instead of dropping a task list on the player before those tasks are live.
        /// </summary>
        public event Action<TutorialStepBase> OnStepContentStarted;

        /// <summary>Raised whenever a step finishes: every task in it completed, or its assistant line is over.</summary>
        public event Action<TutorialStepBase> OnStepCompleted;

        /// <summary>Raised whenever task progress inside the active step changes: (step, completedTasks, totalTasks).</summary>
        public event Action<TutorialStepBase, int, int> OnProgressUpdated;

        /// <summary>Raised once every step in the config has been completed or skipped.</summary>
        public event Action OnTutorialCompleted;

        /// <summary>The step playing now, or null while none is.</summary>
        public TutorialStepBase CurrentStep =>
            _currentIndex >= 0 && _currentIndex < _steps.Count ? _steps[_currentIndex] : null;

        /// <summary>Zero based index of the step playing now, or -1 while none is.</summary>
        public int CurrentStepIndex => CurrentStep != null ? _currentIndex : -1;

        /// <summary>How many steps the tutorial has in total.</summary>
        public int StepCount => _steps.Count;

        private string TutorialId => _config != null ? _config.Id : string.Empty;

        private void Awake()
        {
            if (_progressStorage == null)
                _progressStorage = new PlayerPrefsTutorialStorage();

            RebuildSteps();
        }

        /// <summary>
        /// Replaces the tutorial this manager plays. Steps are rebuilt from the given config; pass null to clear.
        /// Call before <see cref="StartTutorial()"/>, or use the <see cref="StartTutorial(TutorialConfig)"/> overload.
        /// </summary>
        public void SetConfig(TutorialConfig config)
        {
            _config = config;
            RebuildSteps();
        }

        private void RebuildSteps()
        {
            _steps = _config != null ? new List<TutorialStepBase>(_config.Steps) : new List<TutorialStepBase>();
        }

        private void OnDestroy()
        {
            StopTutorial();
        }

        /// <summary>Swaps in <paramref name="config"/> and starts (or resumes) it. Convenience for
        /// <see cref="SetConfig"/> followed by <see cref="StartTutorial()"/>.</summary>
        public void StartTutorial(TutorialConfig config)
        {
            SetConfig(config);
            StartTutorial();
        }

        /// <summary>Starts (or resumes, based on stored progress) the tutorial from the first incomplete step.</summary>
        public void StartTutorial()
        {
            if (_context == null)
            {
                Debug.LogError("[TutorialManager] ITutorialContext was not injected; cannot start.");
                return;
            }

            if (_steps.Count == 0)
                return;

            CancelPendingAdvance();
            ClearRevertWatches();

            _progressStorage.Load();
            foreach (var step in _steps)
                step.CompletedStepIdsResolver = _progressStorage.IsStepCompleted;

            var resumeIndex = ResolveResumeIndex();
            AnnounceRun(resumeIndex);
            PlayStepAt(resumeIndex);
        }

        /// <summary>
        /// Raises <see cref="TutorialStarted"/> when this run has something left to play. A tutorial finished in an
        /// earlier session resumes straight onto its end, and announcing that would count it as started again.
        /// </summary>
        private void AnnounceRun(int resumeIndex)
        {
            _runAnnounced = resumeIndex < _steps.Count;
            if (!_runAnnounced)
                return;

            _events.Publish(new TutorialStarted
            {
                TutorialId = TutorialId,
                StepCount = _steps.Count,
                FirstStepIndex = resumeIndex,
            });
        }

        /// <summary>Stops the current step, marks it skipped and advances to the next one.</summary>
        public void SkipStep()
        {
            var step = CurrentStep;
            if (step == null)
                return;

            CancelPendingAdvance();

            UnsubscribeFromStep(step);
            step.Stop(_context);
            step.Skip();

            _events.Publish(new TutorialStepSkipped
            {
                TutorialId = TutorialId,
                StepId = step.Id,
                StepIndex = _currentIndex,
                StepCount = _steps.Count,
            });

            PlayStepAt(_currentIndex + 1);
        }

        /// <summary>Stops the active step and halts progression. Call <see cref="StartTutorial"/> again to resume later.</summary>
        public void StopTutorial()
        {
            CancelPendingAdvance();
            ClearRevertWatches();

            var step = CurrentStep;
            if (step != null)
            {
                UnsubscribeFromStep(step);
                step.Stop(_context);
            }

            _currentIndex = -1;
        }

        /// <summary>
        /// Sends the tutorial back to the step <paramref name="stepId"/> and plays it again from scratch, with every
        /// step after it: what that step asked for was undone. The saved
        /// completion of all of them is walked back. Does nothing, and returns false, when no such step is in the
        /// config, the tutorial is not running, the step lies ahead of the current one, or it is the current one still
        /// waiting for its tasks.
        /// </summary>
        public bool RestartFromStep(string stepId)
        {
            var targetIndex = _steps.FindIndex(s => s != null && s.Id == stepId);
            if (targetIndex < 0 || CurrentStep == null || targetIndex > _currentIndex)
                return false;

            if (targetIndex == _currentIndex && CurrentStep.State != TutorialStepState.Completed)
                return false;

            CancelPendingAdvance();

            for (var i = targetIndex; i < _steps.Count; i++)
            {
                var step = _steps[i];
                if (step == null)
                    continue;

                RemoveRevertWatch(step);
                UnsubscribeFromStep(step);
                step.Stop(_context);
                step.ResetForReplay();
                _progressStorage.MarkStepIncomplete(step.Id);
            }

            _progressStorage.Save();
            PlayStepAt(targetIndex, true);
            return true;
        }

        /// <summary>Zero based index of the step <paramref name="stepId"/> in the config, or -1 when there is none.</summary>
        public int IndexOfStep(string stepId)
        {
            return _steps.FindIndex(s => s != null && s.Id == stepId);
        }

        private int ResolveResumeIndex()
        {
            // Resume at the first step that still has to play: either it was never completed, or it opted out of
            // being skipped. Steps are always scanned from the beginning so a step with SkipIfCompleted disabled
            // is replayed even when it sits before the latest recorded progress.
            for (var i = 0; i < _steps.Count; i++)
            {
                var step = _steps[i];
                if (!step.SkipIfCompleted || !_progressStorage.IsStepCompleted(step.Id))
                    return i;
            }

            return _steps.Count;
        }

        private void PlayStepAt(int index, bool isReturn = false)
        {
            _currentIndex = index;
            var step = CurrentStep;

            if (step == null)
            {
                CompleteRun();
                return;
            }

            if (!step.CanStart())
            {
                PlayStepAt(index + 1);
                return;
            }

            // Raised before Play() so subscribers always see "step started" even if the step completes
            // synchronously inside Play() (e.g. it has zero tasks).
            SubscribeAndAnnounce(step, isReturn);

            step.Play(_context);
        }

        private void CompleteRun()
        {
            // Published before the C# event: a listener of OnTutorialCompleted may start the next tutorial on this very
            // manager, and that run's Tutorial.Started must not overtake this one's completion.
            if (_runAnnounced)
            {
                _runAnnounced = false;
                _events.Publish(new TutorialCompleted { TutorialId = TutorialId, StepCount = _steps.Count });
            }

            OnTutorialCompleted?.Invoke();
        }

        private void HandleStepCompleted()
        {
            var step = CurrentStep;
            if (step == null)
                return;

            // The step is not torn down here. A revertible task (e.g. the cube being lifted back off the button) can
            // walk the step out of completion again during the completion delay below; only once that delay elapses
            // with the step still completed is it committed — see FinalizeCompletedStep. Stopping (and persisting)
            // now would make that reversal impossible.
            AdvanceToNextStep(_currentIndex + 1);
        }

        /// <summary>
        /// A revertible task undid the active step's completion (e.g. the cube was lifted off the button) before the
        /// queued advance fired. Cancel that advance so the step keeps waiting; the step already walked its own state
        /// back to Active and re-raised progress, so the UI un-checks the task on its own.
        /// </summary>
        private void HandleStepUncompleted()
        {
            CancelPendingAdvance();
        }

        /// <summary>Registers a completed revertible step for background watching, subscribing a per-step handler that
        /// pulls the tutorial back to it if one of its tasks reverts.</summary>
        private void BeginRevertWatch(TutorialStepBase step)
        {
            if (_revertWatches.ContainsKey(step))
                return;

            Action handler = () => HandleWatchedStepReverted(step);
            _revertWatches[step] = handler;
            step.OnUncompleted += handler;
        }

        /// <summary>Stops watching a step, unsubscribing its background handler. Does not stop the step itself.</summary>
        private void RemoveRevertWatch(TutorialStepBase step)
        {
            if (!_revertWatches.TryGetValue(step, out var handler))
                return;

            step.OnUncompleted -= handler;
            _revertWatches.Remove(step);
        }

        /// <summary>Stops watching and fully tears down every background-watched step.</summary>
        private void ClearRevertWatches()
        {
            if (_revertWatches.Count == 0)
                return;

            var watched = new List<TutorialStepBase>(_revertWatches.Keys);
            foreach (var step in watched)
            {
                RemoveRevertWatch(step);
                step.Stop(_context);
            }
        }

        /// <summary>
        /// A background-watched completed step's condition was undone (e.g. the cube was lifted off the button after
        /// the tutorial had moved on). Returns the tutorial to that step so the player must satisfy it again.
        /// </summary>
        private void HandleWatchedStepReverted(TutorialStepBase step)
        {
            ReturnToStep(step);
        }

        /// <summary>
        /// Rewinds the flow to <paramref name="step"/> (a revertible step whose condition was undone). Tears down and
        /// resets every step after it so they are replayed, walks their saved completion back, then resumes the target
        /// step — its tasks are still alive (the reverted one now incomplete), so it is resumed rather than replayed.
        /// </summary>
        private void ReturnToStep(TutorialStepBase step)
        {
            var targetIndex = _steps.IndexOf(step);
            if (targetIndex < 0)
                return;

            CancelPendingAdvance();

            // Every step after the target must be redone once the player re-completes it: drop any background watch,
            // stop it, reset its in-memory state and clear its saved completion. Covers the currently active step too.
            for (var i = targetIndex + 1; i < _steps.Count; i++)
            {
                var later = _steps[i];
                if (later == null)
                    continue;

                RemoveRevertWatch(later);
                UnsubscribeFromStep(later);
                later.Stop(_context);
                later.ResetForReplay();
                _progressStorage.MarkStepIncomplete(later.Id);
            }

            // The target itself: stop watching it and walk its saved completion back. Its in-memory state is already
            // Active with the reverted task unchecked (set by the step when the task reverted), so it is not reset.
            RemoveRevertWatch(step);
            _progressStorage.MarkStepIncomplete(step.Id);
            _progressStorage.Save();

            _currentIndex = targetIndex;
            ResumeStep(step);
        }

        /// <summary>
        /// Re-subscribes to and re-announces a step that is being returned to after a revert. Mirrors the subscription
        /// and event-raising of <see cref="PlayStepAt"/>, but calls <see cref="TutorialStepBase.ResumeFromRevertWatch"/>
        /// so the still-alive tasks are kept as-is instead of being replayed from scratch.
        /// </summary>
        private void ResumeStep(TutorialStepBase step)
        {
            SubscribeAndAnnounce(step, true);
            step.ResumeFromRevertWatch(_context);
        }

        /// <summary>
        /// Subscribes the manager to a step's lifecycle events and raises the "step started"/progress events. Shared
        /// by <see cref="PlayStepAt"/> (fresh play) and <see cref="ResumeStep"/> (return after a revert, which
        /// <paramref name="isReturn"/> tells listeners); the inverse is <see cref="UnsubscribeFromStep"/>.
        /// </summary>
        private void SubscribeAndAnnounce(TutorialStepBase step, bool isReturn)
        {
            step.OnCompleted += HandleStepCompleted;
            step.OnUncompleted += HandleStepUncompleted;
            step.OnProgressChanged += HandleStepProgressChanged;
            step.OnContentStarted += HandleStepContentStarted;

            OnStepStarted?.Invoke(step);
            _events.Publish(new TutorialStepStarted
            {
                TutorialId = TutorialId,
                StepId = step.Id,
                StepIndex = _currentIndex,
                StepCount = _steps.Count,
                IsReturn = isReturn,
            });
            OnProgressUpdated?.Invoke(step, step.CompletedTaskCount, step.Tasks.Count);
        }

        private void AdvanceToNextStep(int index)
        {
            CancelPendingAdvance();

            if (_stepCompletionDelay <= 0f || !isActiveAndEnabled)
            {
                FinalizeCompletedStep(index);
                return;
            }

            _advanceRoutine = StartCoroutine(PlayStepAfterDelay(index));
        }

        private IEnumerator PlayStepAfterDelay(int index)
        {
            yield return new WaitForSecondsRealtime(_stepCompletionDelay);

            _advanceRoutine = null;
            FinalizeCompletedStep(index);
        }

        /// <summary>
        /// Commits the current step's completion once the completion delay has passed with it still completed: stops
        /// it, persists progress, broadcasts <see cref="OnStepCompleted"/> and moves to the next step. Aborts if a
        /// revertible task walked the step back to Active in the meantime (belt-and-braces alongside
        /// <see cref="HandleStepUncompleted"/> cancelling the queued advance).
        /// </summary>
        private void FinalizeCompletedStep(int index)
        {
            var step = CurrentStep;

            if (step != null)
            {
                if (step.State != TutorialStepState.Completed)
                    return;

                UnsubscribeFromStep(step);

                if (step.IsRevertable)
                {
                    // Keep the step's tasks alive and watching in the background so undoing a revertible task's
                    // condition later can pull the tutorial back here; only its actions (visual guidance) are stopped.
                    step.EnterRevertWatch(_context);
                    BeginRevertWatch(step);
                }
                else
                {
                    step.Stop(_context);
                }

                _progressStorage.MarkStepCompleted(step.Id);
                _progressStorage.Save();

                OnStepCompleted?.Invoke(step);
                _events.Publish(new TutorialStepCompleted
                {
                    TutorialId = TutorialId,
                    StepId = step.Id,
                    StepIndex = _currentIndex,
                    StepCount = _steps.Count,
                });
            }

            PlayStepAt(index);
        }

        private void CancelPendingAdvance()
        {
            if (_advanceRoutine == null)
                return;

            StopCoroutine(_advanceRoutine);
            _advanceRoutine = null;
        }

        private void HandleStepContentStarted()
        {
            var step = CurrentStep;
            if (step == null)
                return;

            OnStepContentStarted?.Invoke(step);
            OnProgressUpdated?.Invoke(step, step.CompletedTaskCount, step.Tasks.Count);
        }

        private void HandleStepProgressChanged()
        {
            var step = CurrentStep;
            if (step == null)
                return;

            OnProgressUpdated?.Invoke(step, step.CompletedTaskCount, step.Tasks.Count);
        }

        private void UnsubscribeFromStep(TutorialStepBase step)
        {
            step.OnCompleted -= HandleStepCompleted;
            step.OnUncompleted -= HandleStepUncompleted;
            step.OnProgressChanged -= HandleStepProgressChanged;
            step.OnContentStarted -= HandleStepContentStarted;
        }
    }
}
